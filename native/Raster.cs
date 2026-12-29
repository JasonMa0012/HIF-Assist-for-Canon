using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// Reuse the HEIF reader's validated extents and TIFF offsets. JPEG and PNG
// store upright pixels, including in readers that ignore EXIF Orientation.
internal sealed partial class Heif {
    Item Metadata(Func<Item,bool> matches) {
        foreach(var link in links)
            if(link.kind=="cdsc" && link.to.Contains(root.id) &&
               items.TryGetValue(link.from,out var item) && matches(item)) return item;
        return items.Values.FirstOrDefault(matches);
    }

    internal byte[] RasterExif() {
        var item=Metadata(i=>i.type=="Exif");
        if(item==null) return null;
        var block=new Cursor(item.payload.Data());
        Exif(block,true); // Edit only the copy, keeping MakerNote offsets intact.
        block.Take(block.Num(4));
        return block.Take(block.Left).Data();
    }

    internal byte[] RasterXmp() {
        bool IsXmp(Item item) {
            if(item.type!="mime") return false;
            var c=item.info.Copy();
            c.Take(c.Version(3)==2?8:10);
            int p=Array.IndexOf(c.bytes,(byte)0,c.pos,c.Left);
            if(p<0) return false;
            int end=Array.IndexOf(c.bytes,(byte)0,p+1,c.end-p-1);
            return end-p-1==19 && (end+1==c.end || c.bytes[end+1]==0) &&
                String.Equals(FourCC.GetString(c.bytes,p+1,19),"application/rdf+xml",StringComparison.OrdinalIgnoreCase);
        }
        var payload=Metadata(IsXmp)?.payload ?? topExtra.FirstOrDefault(c=>c.tag=="XMP_");
        if(payload==null) return null;
        if(orientation==1) return payload.Data();
        // Keep unrelated XMP bytes (including UTF-8 text and padding) verbatim.
        var text=FourCC.GetString(payload.bytes,payload.start,payload.Left);
        text=Regex.Replace(text,@"(?:tiff:(?:Orientation|ImageWidth|ImageLength)|exif:Pixel[XY]Dimension)(?:\s*=\s*['""]|>\s*)[0-9]+",m=>{
            string key=m.Value;
            int n=key.Length;
            while(n>0 && Char.IsDigit(key[n-1])) --n;
            int value=key.StartsWith("tiff:Orientation")?1:
                (key.Contains("Width")||key.Contains("XDimension"))==(orientation>4)?height:width;
            return key.Substring(0,n)+value;
        });
        return FourCC.GetBytes(text);
    }
}

internal static class Raster {
    internal static byte[] Encode(ushort[] rgb,int width,int height,Heif source,string format,int bits,int compression) {
        if(width<=0 || height<=0 || width>32768 || height>32768 || (long)width*height*3!=rgb.Length)
            throw new InvalidDataException("format");
        if(format=="jpg" && bits==8 && compression>=1 && compression<=100)
            return Jpeg(rgb,width,height,source.RasterExif(),source.RasterXmp(),compression);
        if(format=="png" && (bits==8 || bits==16) && compression>=0 && compression<=9)
            return Png(rgb,width,height,source.RasterExif(),source.RasterXmp(),bits,compression);
        throw new InvalidDataException("format");
    }

    static byte Scale8(ushort n)=>(byte)((n*255+511)/1023);

    // GDI+ encodes the pixels. Write APP1 separately to avoid reserializing
    // nested EXIF/MakerNote directories through lossy PropertyItem objects.
    static byte[] Jpeg(ushort[] rgb,int w,int h,byte[] exif,byte[] xmp,int quality) {
        using(var output=new MemoryStream())
        using(var encoded=new MemoryStream())
        using(var bitmap=new Bitmap(w,h,PixelFormat.Format24bppRgb))
        using(var options=new EncoderParameters(1)) {
            void App1(string prefix,byte[] payload) {
                if(payload==null) return;
                int size=2+prefix.Length+payload.Length;
                if(size>65535) throw new InvalidDataException("jpegmeta");
                output.WriteByte(255);output.WriteByte(225);
                output.WriteByte((byte)(size>>8));output.WriteByte((byte)size);
                output.Write(Encoding.ASCII.GetBytes(prefix),0,prefix.Length);
                output.Write(payload,0,payload.Length);
            }
            output.WriteByte(255);output.WriteByte(216);
            App1("Exif\0\0",exif);
            App1("http://ns.adobe.com/xap/1.0/\0",xmp);

            var data=bitmap.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,bitmap.PixelFormat);
            try {
                var row=new byte[3*w];
                int k=0;
                for(int y=0;y<h;y++) {
                    for(int x=0;x<row.Length;x+=3) {
                        row[x+2]=Scale8(rgb[k++]);
                        row[x+1]=Scale8(rgb[k++]);
                        row[x]=Scale8(rgb[k++]);
                    }
                    Marshal.Copy(row,0,data.Scan0+y*data.Stride,row.Length);
                }
            } finally {bitmap.UnlockBits(data);}
            options.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,(long)quality);
            var codec=ImageCodecInfo.GetImageEncoders().First(c=>c.FormatID==ImageFormat.Jpeg.Guid);
            bitmap.Save(encoded,codec,options);
            output.Write(encoded.GetBuffer(),2,(int)encoded.Length-2);
            return output.ToArray();
        }
    }

    static readonly uint[] CrcTable=Enumerable.Range(0,256).Select(i=>{
        uint value=(uint)i;
        for(int n=0;n<8;n++) value=(value>>1)^((value&1)==1?0xedb88320u:0u);
        return value;
    }).ToArray();

    // Stream scanlines directly to DeflateStream. GDI+ would reduce a 16-bit
    // RGB PNG to 8 bits per channel. No intermediate full-size RGB copy.
    static byte[] Png(ushort[] rgb,int w,int h,byte[] exif,byte[] xmp,int bits,int level) {
        int stride=w*3*(bits/8)+1;
        using(var output=new MemoryStream(stride*h+stride*h/100+65536+(exif?.Length??0)+(xmp?.Length??0))) {
            void U32(uint n) {
                for(int shift=24;shift>=0;shift-=8) output.WriteByte((byte)(n>>shift));
            }
            void Write(byte[] bytes)=>output.Write(bytes,0,bytes.Length);
            void Chunk(string tag,Action body) {
                int start=(int)output.Position;
                U32(0);
                Write(Encoding.ASCII.GetBytes(tag));
                body();
                int end=(int)output.Position;
                output.Position=start;
                U32((uint)(end-start-8));
                output.Position=end;
                byte[] data=output.GetBuffer();
                uint crc=UInt32.MaxValue;
                for(int j=start+4;j<end;j++) crc=(crc>>8)^CrcTable[(crc^data[j])&255];
                U32(~crc);
            }
            Write(new byte[]{137,80,78,71,13,10,26,10});
            Chunk("IHDR",()=>{U32((uint)w);U32((uint)h);Write(new byte[]{(byte)bits,2,0,0,0});});
            Chunk("sRGB",()=>output.WriteByte(0));
            if(exif!=null) Chunk("eXIf",()=>Write(exif));
            if(xmp!=null) Chunk("iTXt",()=>{
                Write(Encoding.ASCII.GetBytes("XML:com.adobe.xmp\0\0\0\0\0"));
                Write(xmp);
            });
            Chunk("IDAT",()=>Compress(output,rgb,w,h,bits,level,U32));
            Chunk("IEND",()=>{});
            return output.ToArray();
        }
    }

    // PNG effort presets combine DEFLATE speed with different row predictors.
    // The zlib envelope carries Adler-32 of the uncompressed filtered bytes.
    static void Compress(Stream output,ushort[] rgb,int w,int h,int bits,int level,Action<uint> u32) {
        var speed=level==0?CompressionLevel.NoCompression:
            level<=6?CompressionLevel.Fastest:CompressionLevel.Optimal;
        output.WriteByte(0x78);
        output.WriteByte((byte)(level<=6?0x01:0x9c));
        int bpp=3*(bits/8),stride=bpp*w;
        var current=new byte[stride+bpp];
        var previous=new byte[stride+bpp];
        var row=new byte[stride+1];
        uint a=1,b=0;
        using(var z=new DeflateStream(output,speed,true)) {
            int k=0;
            for(int y=0;y<h;y++) {
                if(bits==8) {
                    for(int j=bpp;j<current.Length;j++) current[j]=Scale8(rgb[k++]);
                } else {
                    for(int j=bpp;j<current.Length;j+=2) {
                        int v=(rgb[k++]*65535+511)/1023;
                        current[j]=(byte)(v>>8);current[j+1]=(byte)v;
                    }
                }
                if(level==0) Buffer.BlockCopy(current,bpp,row,1,stride);
                else {
                    int filter=level<=3 || y==0?1:BestFilter(current,previous,bpp,level<=6?13:1);
                    row[0]=(byte)filter;
                    for(int j=bpp;j<current.Length;j++) {
                        int left=current[j-bpp],up=previous[j];
                        int delta=filter==1?left:filter==2?up:(left+up)>>1;
                        row[1+j-bpp]=(byte)(current[j]-delta);
                    }
                }
                z.Write(row,0,row.Length);
                // 5552 bytes is the largest Adler block with no uint overflow.
                for(int j=0;j<row.Length;) {
                    int end=Math.Min(row.Length,j+5552);
                    while(j<end) {a+=row[j++];b+=a;}
                    a%=65521;b%=65521;
                }
                var temp=previous;previous=current;current=temp;
            }
        }
        u32((b<<16)|a);
    }

    // Step 13 samples all channels for either 3 or 6 bytes per pixel.
    static int BestFilter(byte[] row,byte[] previous,int bpp,int step) {
        int sub=0,up=0,avg=0;
        for(int j=bpp;j<row.Length;j+=step) {
            int value=row[j],left=row[j-bpp],above=previous[j];
            sub+=Math.Abs((int)(sbyte)(value-left));
            up+=Math.Abs((int)(sbyte)(value-above));
            avg+=Math.Abs((int)(sbyte)(value-((left+above)>>1)));
        }
        return avg<=Math.Min(sub,up)?3:sub<=up?1:2;
    }
}
