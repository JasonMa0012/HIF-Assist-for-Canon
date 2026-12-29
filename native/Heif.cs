using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

// The grid and tile bitstreams are rebuilt. Keep the camera's other items, their
// identifiers, properties and references. In particular never reserialize a
// MakerNote: some of its internal offsets are relative to the TIFF header.
internal sealed partial class Heif {
    internal int width, height, tw, th, orientation=1, chroma, peak;
    internal bool full;
    internal string model="";
    internal byte[] tiles;

    const int MaxBytes=512*1024*1024;
    // ISO BMFF fourCC bytes can include high-bit values in vendor extensions.
    static readonly Encoding FourCC=Encoding.GetEncoding(28591);
    static void Need(bool valid) {
        if(!valid) throw new InvalidDataException("format");
    }

    // A bounded cursor over a box body. Box size, offsets and item lengths are
    // counted independently; no access to adjacent boxes is permitted.
    sealed class Cursor {
        internal readonly byte[] bytes;
        internal readonly int start,end;
        internal int pos,flags;
        internal string tag;
        internal int Left => end-pos;
        internal Cursor(byte[] data) : this(data,0,data.Length) {}
        Cursor(byte[] data,int from,int to) {bytes=data; start=pos=from; end=to;}
        internal Cursor Copy() => new Cursor(bytes,start,end){tag=tag};
        internal int Num(int n) {
            Need(n>=0 && n<=8 && n<=Left);
            long v=0;
            while(n-->0) {v=(v<<8)+bytes[pos++]; Need(v<=Int32.MaxValue);}
            return (int)v;
        }
        internal int Little() {
            Need(Left>=4);
            int value=BitConverter.ToInt32(bytes,pos);
            pos+=4; Need(value>0); return value;
        }
        internal int Version(int max=0) {
            int v=Num(1); flags=Num(3); Need(v<=max); return v;
        }
        internal string Name() {
            Need(Left>=4); pos+=4; return FourCC.GetString(bytes,pos-4,4);
        }
        internal Cursor Take(int n) {
            Need(n>=0 && n<=Left);
            pos+=n; return new Cursor(bytes,pos-n,pos);
        }
        internal byte[] Data() {
            var copy=new byte[end-start];
            Buffer.BlockCopy(bytes,start,copy,0,copy.Length);
            return copy;
        }
        internal List<Cursor> Boxes() {
            var children=new List<Cursor>();
            while(Left>0) {
                int n=Num(4);
                string name=Name();
                int size=n==0?Left:n==1?Num(8)-16:n-8;
                var item=Take(size);
                item.tag=name;
                Need(children.Count<65535);
                children.Add(item);
            }
            return children;
        }
    }
    static Cursor Box(IEnumerable<Cursor> siblings,string tag) {
        Cursor c=siblings.FirstOrDefault(x=>x.tag==tag);
        Need(c!=null); return c.Copy();
    }

    sealed class BufferWriter : MemoryStream {
        internal void N(int n,int value) {
            Need(value>=0 && (n==4 || value<(1<<(n*8))));
            for(int i=n-1;i>=0;i--) WriteByte((byte)(value>>(8*i)));
        }
        internal void D(byte[] data) { Write(data,0,data.Length); }
        internal void Text(string text) { D(FourCC.GetBytes(text)); }
        internal void Emit(string tag,Action<BufferWriter> body) {
            long begin=Position;
            N(4,0); Text(tag); body(this);
            long end=Position;
            Position=begin; N(4,checked((int)(end-begin))); Position=end;
        }
        internal void Original(Cursor c) {
            N(4,c.end-c.start+8); Text(c.tag); Write(c.bytes,c.start,c.end-c.start);
        }
        internal void Slice(Cursor c) { Write(c.bytes,c.start,c.end-c.start); }
    }
    sealed class Property {
        internal Cursor box;
        internal bool required;
    }
    sealed class Item {
        internal int id;
        internal string type;
        internal Cursor info, payload;
        internal readonly List<Property> props=new List<Property>();
        internal IEnumerable<Cursor> Boxes => props.Select(p=>p.box);
    }
    sealed class Link {
        internal string kind;
        internal int from;
        internal List<int> to=new List<int>();
    }

    readonly Dictionary<int,Item> items=new Dictionary<int,Item>();
    readonly List<Link> links=new List<Link>();
    List<Cursor> extra, topExtra;
    Cursor handler;
    Item root;
    readonly HashSet<int> replaced=new HashSet<int>();

    void Info(Cursor c) {
        int count=c.Num(c.Version(1)==0?2:4);
        foreach(var box in c.Boxes().Where(b=>b.tag=="infe")) {
            var m=box.Copy();
            int version=m.Version(3);
            Need(version>=2);
            int id=m.Num(version==2?2:4);
            Need(id>0 && !items.ContainsKey(id) && m.Num(2)==0);
            items[id]=new Item{id=id,type=m.Name(),info=box};
        }
        Need(count==items.Count);
    }
    Item Find(int id) {
        Need(items.TryGetValue(id,out var item)); return item;
    }
    void References(Cursor c) {
        int size=c.Version(1)==0 ? 2:4;
        foreach(var b in c.Boxes()) {
            var link=new Link{kind=b.tag,from=b.Num(size)};
            for(int n=b.Num(2);n>0;n--) link.to.Add(b.Num(size));
            Need(b.Left==0);
            links.Add(link);
        }
    }
    void Properties(Cursor c) {
        var parts=c.Boxes();
        var tables=Box(parts,"ipco").Boxes();
        foreach(var a in parts.Where(b=>b.tag=="ipma")) {
            int idSize=a.Version(1)==0?2:4;
            bool wide=(a.flags&1)!=0;
            int mask=wide ? 0x8000:0x80;
            for(int n=a.Num(4);n>0;n--) {
                var item=Find(a.Num(idSize));
                for(int k=a.Num(1);k>0;k--) {
                    int refId=a.Num(wide?2:1), index=refId&(mask-1);
                    Need(index<=tables.Count);
                    if(index!=0) item.props.Add(new Property{box=tables[index-1],required=(refId&mask)!=0});
                }
            }
        }
    }
    void Locations(Cursor c,Cursor file,Cursor idat) {
        int v=c.Version(2), a=c.Num(1), b=c.Num(1);
        int idSize=v==2?4:2;
        long total=0;
        for(int n=c.Num(idSize);n>0;n--) {
            var item=Find(c.Num(idSize));
            int method=v==0?0:c.Num(2);
            var src=method==0?file:idat;
            Need(method<=1 && src!=null && c.Num(2)==0 && item.payload==null);
            int baseOffset=c.Num(b>>4), count=c.Num(2);
            BufferWriter parts=count>1?new BufferWriter():null;
            for(int k=0;k<count;k++) {
                if(v!=0) c.Num(b&15);
                long offset=(long)baseOffset+c.Num(a>>4)+src.start;
                int size=c.Num(a&15);
                Need(offset<=src.end);
                if(size==0) size=src.end-(int)offset;
                total+=size;
                Need(size<=src.end-offset && total<=MaxBytes);
                var reader=src.Copy();
                reader.pos=(int)offset;
                var piece=reader.Take(size);
                if(parts==null) item.payload=piece;
                else parts.Slice(piece);
            }
            if(parts!=null) item.payload=new Cursor(parts.ToArray());
            Need(item.payload!=null);
        }
    }
    static void Size(Item item,out int w,out int h) {
        var c=Box(item.Boxes,"ispe");
        c.Version(); w=c.Num(4); h=c.Num(4);
        Need(w>0 && h>0 && w<=32768 && h<=32768 && (long)w*h<=100000000);
    }
    static void Color(Item item,ref bool? range) {
        foreach(var p in item.Boxes) {
            if(p.tag=="colr") {
                var c=p.Copy();
                if(c.Name()!="nclx") continue;
                Need(c.Num(2)==9 && c.Num(2)==16 && c.Num(2)==9);
                int value=c.Num(1);
                Need((value==0 || value==128) && (!range.HasValue || range.Value==(value==128)));
                range=value==128;
            } else if(p.tag=="pixi") {
                var c=p.Copy();
                c.Version();
                Need(c.Num(1)==3 && c.Num(1)==10 && c.Num(1)==10 && c.Num(1)==10);
            }
        }
    }
    int[] ImageTiles() {
        Size(root,out width,out height);
        int rows=1,cols=1;
        int[] ids;
        if(root.type=="grid") {
            var g=root.payload.Copy();
            Need(g.Num(1)==0);
            int size=(g.Num(1)&1)==0?2:4;
            rows=g.Num(1)+1; cols=g.Num(1)+1;
            ids=links.Where(l=>l.kind=="dimg" && l.from==root.id).SelectMany(l=>l.to).ToArray();
            Need(ids.Length==rows*cols && g.Num(size)==width && g.Num(size)==height);
        } else ids=new[]{root.id};
        Need(ids.Length<=4096);
        Size(Find(ids[0]),out tw,out th);
        Need((cols-1)*tw<width && cols*tw>=width && (rows-1)*th<height && rows*th>=height);
        Need((long)tw*th*ids.Length<=150000000);
        return ids;
    }

    // Canon duplicates the HEIF transform in EXIF. Never apply both.
    static readonly int[][] transforms={
        new[]{0,8,5,6,7,4,1,2,3}, new[]{0,4,3,2,1,8,7,6,5}, new[]{0,2,1,4,3,6,5,8,7}
    };
    void Rotation() {
        int value=1;
        bool seen=false;
        foreach(var p in root.Boxes.Where(b=>b.tag=="irot"||b.tag=="imir")) {
            int n=p.Copy().Num(1);
            Need(p.Left==1 && n<(p.tag=="irot"?4:2));
            if(p.tag=="irot") {while(n-->0) value=transforms[0][value];}
            else value=transforms[1+n][value];
            seen=true;
        }
        if(seen) orientation=value;
    }
    void Exif(Cursor block, bool upright=false) {
        var c=block.Copy();
        c.Take(c.Num(4));
        int start=c.pos, size=c.Left;
        Need(size>=8);
        byte[] b=c.bytes;
        bool little=b[start]==73;
        int U16(int at) {
            Need(at>=0 && at<=size-2);
            return little?b[start+at]+(b[start+at+1]<<8):b[start+at+1]+(b[start+at]<<8);
        }
        int U32(int at) => little?U16(at)+(U16(at+2)<<16):U16(at+2)+(U16(at)<<16);
        int Entry(int offset,int tag,int type,int count=0) {
            if(offset==0) return 0;
            int n=U16(offset), end=offset+2+12*n;
            Need(end<=size);
            for(int p=offset+2;p<end;p+=12)
                if(U16(p)==tag && U16(p+2)==type && (count==0 || U32(p+4)==count)) return p+8;
            return 0;
        }
        Need(U16(0)==(little?0x4949:0x4d4d) && U16(2)==42);
        int dir=U32(4);
        string Field(int tag) {
            int p=Entry(dir,tag,2);
            if(p==0) return "";
            int n=U32(p-4), src=n>4?U32(p):p;
            Need(n>=0 && n<=1024 && src>=0 && src<=size-n);
            return Encoding.ASCII.GetString(b,start+src,n).Split('\0')[0].Trim();
        }
        int angle=Entry(dir,0x112,3,1), ptr=Entry(dir,0x8769,4,1), exif=ptr==0?0:U32(ptr);
        if(upright) {
            // Raster exports contain upright pixels. HEIF keeps the original
            // pixel arrangement and copies these fields unchanged.
            void Replace(int p,int n,int v) {
                if(p!=0) for(int i=0;i<n;i++) b[start+p+(little?i:n-1-i)]=(byte)(v>>(i*8));
            }
            Replace(angle,2,1);
            if(orientation>4) foreach(int type in new[]{3,4}) {
                int n=type==3?2:4;
                Replace(Entry(dir,0x100,type,1),n,height);
                Replace(Entry(dir,0x101,type,1),n,width);
                Replace(Entry(exif,0xa002,type,1),n,height);
                Replace(Entry(exif,0xa003,type,1),n,width);
            }
            return;
        }
        model=Field(0x110);
        if(angle!=0 && U16(angle)>=1 && U16(angle)<=8) orientation=U16(angle);
        if(!Field(0x10f).StartsWith("Canon",StringComparison.OrdinalIgnoreCase) &&
           !model.StartsWith("Canon",StringComparison.OrdinalIgnoreCase)) return;
        int note=Entry(exif,0x927c,7);
        if(note==0 || U32(note-4)<=4) return;
        int code=Entry(U32(note),0x404b,3,2);
        if(code!=0 && U16(code+2)==0 && U16(code)<1024) peak=U16(code);
    }

    sealed class Config {
        internal int lengthSize,chroma;
        internal byte[] header;
        internal Config(Cursor c) {
            Need(c.Num(1)==1);
            c.Take(15);
            chroma=new[]{0,420,422,444}[c.Num(1)&3];
            Need(chroma!=0 && (c.Num(1)&7)==2 && (c.Num(1)&7)==2);
            c.Take(2); lengthSize=(c.Num(1)&3)+1;
            int found=0;
            var result=new BufferWriter();
            for(int n=c.Num(1);n>0;n--) {
                int type=c.Num(1)&63;
                for(int k=c.Num(2);k>0;k--) {
                    var nal=c.Take(c.Num(2));
                    Need(nal.Left>=2 && ((nal.bytes[nal.start]>>1)&63)==type);
                    if(type>=32 && type<=34) found|=1<<(type-32);
                    result.N(4,1); result.Slice(nal);
                }
            }
            Need(found==7);
            header=result.ToArray();
        }
    }
    void AnnexB(int[] ids,bool includeTiles) {
        bool? range=null;
        Color(root,ref range);
        bool? inherited=range;
        var configs=new Dictionary<int,Config>();
        var result=includeTiles?new BufferWriter():null;
        foreach(int id in ids) {
            Item item=Find(id);
            Need(item.type=="hvc1");
            Size(item,out int w,out int h);
            Need(w==tw && h==th);
            bool? current=inherited;
            Color(item,ref current);
            Need(current.HasValue && (!range.HasValue || range==current));
            range=current; full=current.Value;
            var record=Box(item.Boxes,"hvcC");
            if(!configs.TryGetValue(record.start,out var config))
                configs.Add(record.start,config=new Config(record));
            Need(chroma==0 || chroma==config.chroma);
            chroma=config.chroma;
            if(!includeTiles) continue;
            var c=item.payload.Copy();
            long pos=result.Position;
            Need(pos+4+config.header.Length<=MaxBytes);
            result.N(4,0); result.D(config.header);
            while(c.Left>0) {
                var nal=c.Take(c.Num(config.lengthSize));
                Need(nal.Left>=2 && result.Position+4+nal.Left<=MaxBytes);
                result.N(4,1); result.Slice(nal);
            }
            byte[] size=BitConverter.GetBytes((int)(result.Position-pos-4));
            Buffer.BlockCopy(size,0,result.GetBuffer(),(int)pos,4);
        }
        if(includeTiles) tiles=result.ToArray();
    }
    internal static Heif Read(byte[] data,bool includeTiles=true) {
        Need(data!=null && data.Length<=MaxBytes);
        var image=new Heif();
        var file=new Cursor(data);
        var top=file.Boxes();
        Box(top,"ftyp");
        var meta=Box(top,"meta"); meta.Version();
        var boxes=meta.Boxes();
        var primary=Box(boxes,"pitm");
        image.Info(Box(boxes,"iinf"));
        image.root=image.Find(primary.Num(primary.Version(1)==0?2:4));
        foreach(var box in boxes.Where(c=>c.tag=="iref")) image.References(box.Copy());
        image.Properties(Box(boxes,"iprp"));
        image.Locations(Box(boxes,"iloc"),file,boxes.FirstOrDefault(c=>c.tag=="idat"));
        Need(image.items.Values.All(i=>i.payload!=null));
        int[] ids=image.ImageTiles();
        foreach(int id in ids) image.replaced.Add(id);
        // A tile may also be used by a secondary grid. Preserve its payload
        // and ID in that case, so all unrelated item references remain valid.
        foreach(var reference in image.links) {
            if(reference.from==image.root.id && reference.kind=="dimg") continue;
            image.replaced.Remove(reference.from);
            image.replaced.ExceptWith(reference.to);
        }
        image.replaced.Add(image.root.id);
        var link=image.links.FirstOrDefault(l=>l.kind=="cdsc" && l.to.Contains(image.root.id)
            && image.items.TryGetValue(l.from,out var from) && from.type=="Exif");
        var exif=link!=null?image.Find(link.from):image.items.Values.FirstOrDefault(i=>i.type=="Exif");
        if(exif!=null) image.Exif(exif.payload);
        image.Rotation();
        image.AnnexB(ids,includeTiles);
        image.handler=boxes.FirstOrDefault(c=>c.tag=="hdlr");
        image.extra=boxes.Where(c=>!new[]{"pitm","iinf","iloc","idat","iref","iprp","hdlr","free","skip"}.Contains(c.tag)).ToList();
        image.topExtra=top.Where(c=>new[]{"uuid","XMP_","xml ","udta","Exif"}.Contains(c.tag)).ToList();
        return image;
    }

    // Convert independent IDRs from Media Foundation to HEIF length prefixes.
    static IEnumerable<Cursor> Nals(Cursor c) {
        int begin=-1;
        for(int i=c.pos+2;i<c.end;i++) {
            if(c.bytes[i]!=1 || c.bytes[i-1]!=0 || c.bytes[i-2]!=0) continue;
            int end=i-(i>=c.start+3 && c.bytes[i-3]==0?3:2);
            if(begin>=0) {
                c.pos=begin; yield return c.Take(end-begin);
            } else for(int p=c.start;p<end;p++) Need(c.bytes[p]==0);
            begin=i+1;
        }
        Need(begin>=0);
        c.pos=begin; yield return c.Take(c.Left);
    }

    static byte[] Configuration(Cursor[] nal,int tileWidth,int tileHeight,int sampling,int bits) {
        Need(nal.All(c=>c!=null && c.Left<=65535));
        var sps=nal[1].Data();
        var rbsp=new byte[sps.Length];
        int end=0,bit=0;
        for(int i=2;i<sps.Length;i++) {
            if(sps[i]==3 && sps[i-1]==0 && sps[i-2]==0) continue;
            rbsp[end++]=sps[i];
        }
        int Bits(int n) {
            Need(bit+n<=end*8);
            int value=0;
            for(int j=0;j<n;j++,bit++) value=(value<<1)|((rbsp[bit/8]>>(7-bit%8))&1);
            return value;
        }
        int UE() {
            int k=0;
            while(Bits(1)==0) Need(++k<=24);
            return (1<<k)-1+Bits(k);
        }
        Bits(4);
        int layers=Bits(3), nested=Bits(1);
        bit+=96;
        if(layers>0) {
            int skip=0;
            for(int i=0;i<layers;i++) skip+=Bits(1)*88+Bits(1)*8;
            bit+=16-2*layers+skip;
        }
        UE();
        int format=UE();
        Need(format>=1 && format<=3 && new[]{0,420,422,444}[format]==sampling);
        if(format==3) Need(Bits(1)==0);
        int w=UE(),h=UE();
        if(Bits(1)==1) {
            w-=(UE()+UE())*(format==3?1:2);
            h-=(UE()+UE())*(format==1?2:1);
        }
        Need(w==tileWidth && h==tileHeight && UE()+8==bits && UE()+8==bits);
        byte depth=(byte)(0xf8|(bits-8));
        var data=new BufferWriter();
        data.WriteByte(1);
        data.Write(rbsp,1,12);
        data.D(new byte[]{0xf0,0,0xfc,(byte)(0xfc|format),depth,depth,0,0,
            (byte)(((layers+1)<<3)|(nested<<2)|3),3});
        for(int i=0;i<3;i++) {
            data.WriteByte((byte)(0xa0+i));data.N(2,1);data.N(2,nal[i].Left);data.Slice(nal[i]);
        }
        return data.ToArray();
    }

    static Cursor Picture(Cursor source,int tw,int th,int sampling,int bits,ref byte[] config) {
        var nal=new Cursor[3];
        bool idr=false;
        var result=new BufferWriter();
        foreach(var chunk in Nals(source)) {
            int p=chunk.start;
            Need(chunk.Left>=3 && (chunk.bytes[p]&128)==0 && (chunk.bytes[p+1]&7)!=0);
            int kind=chunk.bytes[p]>>1;
            if(kind>=32 && kind<=34) {
                Need(nal[kind-32]==null);
                nal[kind-32]=chunk;
                continue;
            }
            if(kind<32) {
                Need(kind==19 || kind==20);
                if((chunk.bytes[p+2]&128)!=0) {Need(!idr); idr=true;}
            } else if(kind!=39 && kind!=40) continue;
            result.N(4,chunk.Left); result.Slice(chunk);
        }
        Need(idr);
        if(config==null || nal.Any(q=>q!=null)) {
            byte[] got=Configuration(nal,tw,th,sampling,bits);
            Need(config==null || config.SequenceEqual(got));
            config=got;
        }
        return new Cursor(result.ToArray());
    }

    static Property Prop(string name,byte[] bytes,bool required=false) =>
        new Property{box=new Cursor(bytes){tag=name},required=required};
    static Property SizeProperty(int w,int h) {
        var dims=new BufferWriter();
        dims.N(4,0); dims.N(4,w); dims.N(4,h); return Prop("ispe",dims.ToArray());
    }
    static void Attributes(BufferWriter b,List<Item> all,int size) {
        var table=new Dictionary<Cursor,int>();
        foreach(var item in all) foreach(var attr in item.props)
            if(!table.ContainsKey(attr.box)) table.Add(attr.box,table.Count+1);
        Need(table.Count<=32767);
        bool wide=table.Count>127;
        b.Emit("ipco",box=>{
            foreach(var pair in table.OrderBy(p=>p.Value)) box.Original(pair.Key);
        });
        b.Emit("ipma",box=>{
            box.N(1,size==2?0:1); box.N(3,wide?1:0);
            var associated=all.Where(i=>i.props.Count>0).OrderBy(i=>i.id).ToArray();
            box.N(4,associated.Length);
            foreach(var item in associated) {
                box.N(size,item.id); box.N(1,item.props.Count);
                foreach(var attr in item.props) {
                    int index=table[attr.box];
                    if(attr.required) index|=wide?32768:128;
                    box.N(wide?2:1,index);
                }
            }
        });
    }
    static void Descriptor(BufferWriter writer,Item item,int size) {
        if(item.info!=null) {writer.Original(item.info); return;}
        writer.Emit("infe",box=>{
            box.N(1,size==2?2:3); box.N(3,item.type=="hvc1"?1:0);
            box.N(size,item.id);box.N(2,0);box.Text(item.type);box.WriteByte(0);
        });
    }

    // Select rawOrientation for application exports. The exact original EXIF
    // block, dimensions, orientation and camera thumbnail references then agree.
    internal byte[] Write(byte[] encoded,int chroma,bool rawOrientation=false,int bits=10) {
        Need(bits==8 || bits==10);
        int w=rawOrientation || orientation<=4 ? width:height;
        int h=rawOrientation || orientation<=4 ? height:width;
        var source=new Cursor(encoded);
        int tileWidth=source.Little(),tileHeight=source.Little();
        Need(tileWidth<=32768 && tileHeight<=32768);
        int cols=(w+tileWidth-1)/tileWidth, rows=(h+tileHeight-1)/tileHeight;
        Need(cols<=256 && rows<=256 && cols*rows<=4096);
        var grid=new BufferWriter();
        grid.N(2,0); grid.N(1,rows-1); grid.N(1,cols-1); grid.N(2,w); grid.N(2,h);
        var main=new Item{id=root.id,type="grid",payload=new Cursor(grid.ToArray())};
        if(root.type=="grid") main.info=root.info;
        var color=Prop("colr",new byte[]{110,99,108,120,0,1,0,13,0,1,128});
        var depth=Prop("pixi",new byte[]{0,0,0,0,3,(byte)bits,(byte)bits,(byte)bits},true);
        main.props.Add(SizeProperty(w,h)); main.props.Add(depth); main.props.Add(color);
        foreach(var p in root.props) {
            switch(p.box.tag) {
                case "ispe":case "pixi":case "hvcC":case "colr":case "clli":case "mdcv":
                case "amve":case "lsel":case "a1lx":case "a1op": continue;
                case "clap":case "irot":case "imir": if(!rawOrientation) continue; break;
            }
            main.props.Add(p);
        }
        if(rawOrientation && orientation!=1 && !main.Boxes.Any(c=>c.tag=="irot"||c.tag=="imir")) {
            // Exif-only transforms must also be explicit for HEIF-only viewers.
            int angle=new[]{0,0,0,2,0,1,3,1,1}[orientation];
            if(angle!=0) main.props.Add(Prop("irot",new[]{(byte)angle},true));
            if(orientation==2 || orientation==4 || orientation==5 || orientation==7)
                main.props.Add(Prop("imir",new[]{(byte)(orientation==2 || orientation==7?1:0)},true));
        }
        var all=new List<Item>{main};
        var refs=new List<Link>();
        var dimg=new Link{kind="dimg",from=root.id};
        refs.Add(dimg);
        int next=2;
        byte[] config=null;
        var space=SizeProperty(tileWidth,tileHeight);
        Property hvcc=null;
        for(int i=0;i<cols*rows;i++) {
            while(items.ContainsKey(next)) next++;
            var tile=new Item{id=next++,type="hvc1"};
            tile.payload=Picture(source.Take(source.Little()),tileWidth,tileHeight,chroma,bits,ref config);
            if(hvcc==null) hvcc=Prop("hvcC",config,true);
            tile.props.Add(hvcc);tile.props.Add(color);tile.props.Add(space);tile.props.Add(depth);
            all.Add(tile);dimg.to.Add(tile.id);
        }
        Need(source.Left==0);
        // Keep non-primary items opaque, including all Exif, MIME (XMP/IPTC),
        // thumbnail, auxiliary and vendor-specific payloads. Only the old tile
        // group and the primary image's HDR signaling are replaced.
        foreach(var item in items.Values.Where(i=>!replaced.Contains(i.id))) {
            if(!rawOrientation && orientation!=1 && item.type=="Exif") {
                var copy=new Item{id=item.id,type=item.type,info=item.info,payload=new Cursor(item.payload.Data())};
                copy.props.AddRange(item.props);
                Exif(copy.payload,true);
                all.Add(copy);
            } else all.Add(item);
        }
        refs.AddRange(links.Where(link=>link.from!=root.id || link.kind!="dimg"));
        int size=all.Count>65535 || all.Any(i=>i.id>65535)?4:2;
        var output=new BufferWriter();
        // Retained Canon thumbnails can be Main 10 even for an 8-bit grid.
        // Only claim Main-profile compatibility if all coded items qualify.
        string brand=bits==8 && chroma==420 && all.Where(i=>i.type=="hvc1").All(i=>
            i.Boxes.Any(p=>p.tag=="hvcC" && p.Left>=19 && (p.bytes[p.start+1]&31)==1))?"heic":"heix";
        output.Emit("ftyp",b=>{b.Text(brand);b.N(4,0);b.Text("mif1"+brand+"miaf");});
        foreach(var b in topExtra) output.Original(b);
        long fix=0;
        output.Emit("meta",meta=>{
            meta.N(4,0);
            if(handler!=null) meta.Original(handler);
            else meta.Emit("hdlr",b=>{b.N(4,0);b.N(4,0);b.Text("pict");b.D(new byte[13]);});
            foreach(var c in extra) meta.Original(c);
            meta.Emit("pitm",b=>{b.N(1,size==2?0:1);b.N(3,0);b.N(size,main.id);});
            meta.Emit("iinf",b=>{
                b.N(1,size==2?0:1);b.N(3,0);b.N(size,all.Count);
                // New grid tiles may have higher IDs than retained XMP/Exif
                // items. Keep the item-info table ordered independently of mdat.
                foreach(var item in all.OrderBy(i=>i.id)) Descriptor(b,item,size);
            });
            meta.Emit("iref",b=>{
                b.N(1,size==2?0:1);b.N(3,0);
                foreach(var link in refs) b.Emit(link.kind,f=>{
                    f.N(size,link.from);f.N(2,link.to.Count);
                    foreach(int id in link.to) f.N(size,id);
                });
            });
            meta.Emit("iprp",b=>Attributes(b,all,size));
            meta.Emit("idat",b=>b.Slice(main.payload));
            meta.Emit("iloc",b=>{
                b.N(1,size==2?1:2);b.N(3,0);b.N(2,0x4400);b.N(size,all.Count);
                foreach(var item in all) {
                    b.N(size,item.id);b.N(2,item==main?1:0);b.N(2,0);b.N(2,1);
                    if(item==main) fix=b.Position+size+14;
                    b.N(4,0);b.N(4,item.payload.Left);
                }
            });
        });
        output.Emit("mdat",b=>{
            for(int i=1;i<all.Count;i++) {
                int offset=checked((int)b.Position);
                b.Position=fix;b.N(4,offset);
                fix+=size+14;b.Position=offset;
                b.Slice(all[i].payload);
            }
        });
        return output.ToArray();
    }
}
