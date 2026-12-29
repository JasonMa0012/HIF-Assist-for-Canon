using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

internal sealed class Curve {
    public readonly int type, peak;
    public readonly byte[] table;
    public readonly int[] line;
    public readonly double shadowPower;
    public bool Optimized=>shadowPower>0;
    public Curve(int type, int peak=0, byte[] table=null, int[] line=null, double shadowPower=0) {
        this.type=type; this.peak=peak; this.table=table; this.line=line;
        this.shadowPower=shadowPower;
    }
    public string Name => type==9 ? "PQ" : type==0 ? "Direct2D" : type==-1 ? "Explorer" : "Type"+type;
}

internal static class Model {
    internal static readonly List<string> Cameras=new List<string>();
    internal static readonly List<int> Types=new List<int>();
    internal static readonly List<Curve> Curves=new List<Curve>();
    internal static readonly Curve PQ=new Curve(9), Windows=new Curve(0), Shell=new Curve(-1);
    internal static readonly Dictionary<string,string[]> Words=new Dictionary<string,string[]>();
    internal static readonly string[] Languages={"","简体中文","繁體中文","English","日本語","한국어","Deutsch","Français","Español"};

    static Model() {
        using(var stream=typeof(Model).Assembly.GetManifestResourceStream("PQ.Model"))
        using(var reader=new BinaryReader(new GZipStream(stream,CompressionMode.Decompress))) {
            string text()=>Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
            int count=reader.ReadInt32();
            for(int i=0;i<count;i++){Cameras.Add(text());Types.Add(reader.ReadInt32());}
            var data=new byte[reader.ReadInt32()][];
            for(int i=0;i<data.Length;i++) data[i]=reader.ReadBytes(reader.ReadInt32());
            int curves=reader.ReadInt32();
            for(int i=0;i<curves;i++) {
                int type=reader.ReadInt32(), peak=reader.ReadInt32();
                var table=new byte[49244];
                int offset=0;
                for(int p=0;p<5;p++) {
                    var part=data[reader.ReadInt32()];
                    Buffer.BlockCopy(part,0,table,offset,part.Length);offset+=part.Length;
                }
                if(offset!=table.Length) throw new InvalidDataException("model");
                int[] readLine() {
                    var line=data[reader.ReadInt32()];
                    return Enumerable.Range(0,1024).Select(k=>(int)BitConverter.ToUInt16(line,k*2)).ToArray();
                }
                // Share calibration data, but keep distinct curve identities for the
                // preview cache, histogram overlays and full-resolution export.
                Curves.Add(new Curve(type,peak,table,readLine()));
                Curves.Add(new Curve(type,peak,table,readLine(),reader.ReadDouble()));
            }
            foreach(string row in text().Split('\n')) {
                string[] cells=row.Split('|');
                Words.Add(cells[0],cells);
            }
        }
    }
    internal static int Locale(CultureInfo info) {
        if(info.TwoLetterISOLanguageName=="zh")
            return Regex.IsMatch(info.Name,@"-(TW|Hant|HK|MO)\b",RegexOptions.IgnoreCase)?1:0;
        int pos=Array.IndexOf(new[]{"en","ja","ko","de","fr","es"},info.TwoLetterISOLanguageName);
        return Math.Max(0,pos)+2;
    }
    internal static Curve Find(int type,int peak,bool optimized) =>
        Curves.Find(c=>c.type==type&&c.peak==peak&&c.Optimized==optimized);
    internal static Curve Select(int camera,int peak,bool optimized=true) {
        int type=Types[camera];
        if(peak==769 && type==3) type=1;
        return Find(type,peak,optimized) ?? Find(type,721,optimized);
    }
}

internal sealed class OutputSettings {
    public string template="{name}_SDR", folder;
    public string format="heif";
    public int camera,chroma=422,preset=1,mode,provider,lanes,bits=10,compression;
    public bool optimized=true;
    public Curve manual;
    public Curve Resolve(Heif source)=>manual??Model.Select(camera,source?.peak??0,optimized);
    public Request Options()=>new Request { chroma=chroma,mode=mode,provider=provider,lanes=lanes,preset=preset,bits=bits,rawOrientation=true };
    internal static bool Fallback(int flags,int chroma,int mode,int provider) =>
        chroma==422 && mode!=1 && provider==0 && (flags&18)==0 && (flags&8)!=0;

    static readonly Regex Parameters=new Regex(@"\{(name|camera|curve|peak|n)\}");
    static readonly Regex Reserved=new Regex(@"^(CON|NUL|AUX|PRN|COM[0-9¹²³]|LPT[0-9¹²³])(\.|$)",RegexOptions.IgnoreCase);
    public string FileName(int index,string path,Heif source) {
        Curve curve=Resolve(source);
        string model=manual!=null&&!String.IsNullOrWhiteSpace(source?.model)?
            Regex.Replace(source.model,@"^Canon\s+","",RegexOptions.IgnoreCase):Model.Cameras[camera];
        string stem=Regex.Replace(template.Trim(),@"\.(heif|jpe?g|png)$","",RegexOptions.IgnoreCase);
        if(Parameters.Replace(stem,"").IndexOfAny(new[]{'{','}'})>=0) return null;
        stem=Parameters.Replace(stem,m=>{
            switch(m.Groups[1].Value) {
                case "name": return Path.GetFileNameWithoutExtension(path);
                case "camera":return Regex.Replace(model,@"[\\/:*?""<>|\x00-\x1f]","_");
                case "curve":return curve.Name;
                case "peak":return curve.peak==0?"NA":curve.peak.ToString(CultureInfo.InvariantCulture);
                default:return (index+1).ToString("D3",CultureInfo.InvariantCulture);
            }
        }).Trim();
        if(stem.Length==0||stem.Length>230||stem.EndsWith(".")||Reserved.IsMatch(stem)||
           stem.IndexOfAny(Path.GetInvalidFileNameChars())>=0) return null;
        return stem+"."+format;
    }

    public string Write(Photo photo,byte[] encoded) {
        string dir=folder??Path.GetDirectoryName(photo.path);
        string name=FileName(photo.index,photo.path,photo.source);
        if(name==null) throw new InvalidDataException("name");
        string stem=Path.GetFileNameWithoutExtension(name);
        byte[] file=format=="heif"?photo.source.Write(encoded,chroma,true,bits):encoded;
        if(file.Length<12 || (format=="heif"&&BitConverter.ToUInt32(file,4)!=0x70797466))
            throw new InvalidDataException("format");
        string temp=Path.Combine(dir,".pqs-"+Guid.NewGuid().ToString("N")+".tmp");
        bool created=false;
        try {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                created=true; stream.Write(file,0,file.Length);
            }
            File.SetCreationTimeUtc(temp,photo.createdUtc);
            File.SetLastWriteTimeUtc(temp,photo.modifiedUtc);
            for(int n=1;n<=10000;++n) {
                string target=Path.Combine(dir,n==1?name:stem+"_"+n+"."+format);
                if(Directory.Exists(target)) continue;
                try {File.Move(temp,target);created=false;return target;}
                catch(IOException) when(File.Exists(target)) {}
            }
            throw new IOException();
        } finally { if(created) File.Delete(temp); }
    }
}

internal sealed class Photo {
    internal readonly string path;
    internal readonly DateTime createdUtc,modifiedUtc;
    internal readonly Heif source;
    internal readonly int index,w,h;
    internal Curve rendered;
    internal Photo(Engine engine,int index,string path,int lanes) {
        this.path=path; this.index=index;
        var original=Engine.ReadSource(path,out createdUtc,out modifiedUtc);
        source=Heif.Read(original);
        w=source.orientation>4?source.height:source.width;
        h=source.orientation>4?source.width:source.height;
        var load=new Request {index=index,width=source.width,height=source.height,orientation=source.orientation,
            tw=source.tw,th=source.th,chroma=source.chroma,full=source.full,lanes=lanes};
        engine.Load(load,path,source.tiles,original);
        source.tiles=null; // The decoder now owns the planes, not the Annex B copy.
    }
    internal byte[] Render(Engine engine,Curve curve,int lanes,bool output,bool preview) {
        if(output) rendered=null;
        var result=engine.Render(new Request {index=index,type=curve.type,lanes=lanes,table=curve.table,shadowPower=curve.shadowPower,
                                              output=output,preview=preview});
        if(output) rendered=curve;
        return result;
    }
    internal string Export(Engine engine, OutputSettings settings) {
        Curve curve=settings.Resolve(source);
        if(rendered!=curve) Render(engine,curve,settings.lanes,true,false);
        var request=settings.Options();
        request.index=index;
        byte[] encoded=settings.format=="heif" ? engine.Encode(request) :
            Raster.Encode(engine.output,w,h,source,settings.format,settings.bits,settings.compression);
        engine.token.ThrowIfCancellationRequested();
        return settings.Write(this,encoded);
    }
}
