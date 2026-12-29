using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

// Operations are serialized at the photo boundary. Tiles inside each operation
// run on MTA threads, and previous previews never become the source of an export.
internal sealed class Request {
    public int index, width, height, tw, th, orientation, chroma, type, mode;
    public int lanes, provider, preset=1, bits=10;
    public bool full, preview, output, rawOrientation;
    public double shadowPower;
    public string lut;
    public byte[] table;
}

internal sealed class Engine {
    const string Dll = "PQ.Native.dll";
    [DllImport("mfplat.dll")] static extern int MFStartup(int version, int flags);
    [DllImport("mfplat.dll")] static extern int MFShutdown();
    [DllImport(Dll)] static extern int PQDecCaps();
    [DllImport(Dll)] static extern int PQCheckLicense();
    [DllImport(Dll)] static extern int PQEncCaps();
    [DllImport(Dll)] static extern void PQEncClose();
    [DllImport(Dll)] static extern int PQCurve(int mode, [Out] ushort[] dst);
    [DllImport(Dll)] static extern int PQDecode(IntPtr src, int size, int w, int h, int chroma, int mode, [Out] ushort[] dst);
    [DllImport(Dll, CharSet=CharSet.Unicode, ExactSpelling=true)] static extern int PQProvider(int index, StringBuilder name, int chars);
    [DllImport(Dll)] static extern int PQEncodeTile(ushort[] src, int w, int h, int chroma, int mode,
        [Out] byte[] dst, int cap, int quality, int provider, int bits);
    [DllImport(Dll)] static extern void PQTransformEx(ushort[] raw, int tw, int th, int chroma, int full,
        int width, int height, int orientation, int x0, int y0, int type, byte[] lut, [In,Out] ushort[] rgb, double shadowPower);
    [DllImport(Dll)] static extern void PQAnalyze(ushort[] rgb, int w, int h, int scale, int y0, int y1,
        [In,Out] byte[] rgba, [Out] int[] bins);
    [DllImport(Dll)] static extern void PQPack(ushort[] rgb, int w, int h, int x0, int y0, int tw, int th,
        int chroma, [Out] ushort[] dst);
    [DllImport(Dll)] static extern void PQPackOriented(ushort[] rgb,int w,int h,int x0,int y0,int tw,int th,
        int chroma,[Out] ushort[] dst,int orientation);

    internal readonly int threads = Math.Max(1, Math.Min(Environment.ProcessorCount,16));
    internal int dec, enc, enc8;
    internal int Flags(int bits) => bits==8?enc8:bits==10?enc:0;
    internal class Provider {
        public int id, flags, flags8;
        public string name;
        public int Flags(int bits) => bits==8?flags8:bits==10?flags:0;
    }
    internal class Choice { public int provider, mode, lanes; public double ms; }
    internal readonly List<Provider> providers = new List<Provider>();
    internal int[] line;
    readonly Dictionary<string,Choice> timings = new Dictionary<string,Choice>();
    int Workers(int lanes) => lanes>0 ? Math.Min(lanes,threads) : threads;
    bool active;
    internal bool missingMediaFoundation,missingNative;
    Request image;
    int w,h,columns;
    ushort[][] tiles;
    byte[] original;
    internal ushort[] output;
    internal string path;
    internal Action<int,int> progress = delegate {};
    internal CancellationToken token;

    internal object Caps() {
        try {
            if (!active) active = MFStartup(0x20070,0) >= 0;
            if (active)return Probe();
        } catch(Exception e) when(e is DllNotFoundException || e is BadImageFormatException || e is EntryPointNotFoundException) {
            // No Media Foundation on some Windows N installations. A partial
            // portable extraction instead fails on the first PQ.Native call.
        }
        missingMediaFoundation=!active;
        missingNative=active;
        dec=enc=enc8=0;
        providers.Clear();
        return new {dec,enc,enc8,threads,line,providers};
    }
    object Probe() {
        dec = active && PQCheckLicense()==1 ? PQDecCaps() : 0;
        int caps = (dec&1) != 0 ? PQEncCaps() : 0;
        enc = caps&63;
        enc8 = (caps>>8)&63;
        providers.Clear();
        timings.Clear();
        for (int id=1;caps!=0 && id<=64;id++) {
            var title=new StringBuilder(512);
            int flags=PQProvider(id,title,title.Capacity);
            if (flags==0) break;
            providers.Add(new Provider {id=id,flags=flags&63,flags8=(flags>>8)&63,name=title.ToString()});
        }
        line = null;
        if ((dec & 2) != 0) {
            var ramp = new ushort[1024];
            if (PQCurve(1,ramp) == 0) line=Array.ConvertAll(ramp,x=>(int)x);
        }
        return new { dec, enc, enc8, threads, line, providers };
    }

    // Compare warm, independent IDRs including RGB packing. Quality, depth and
    // sampling stay fixed. Never include a user's photo or write a benchmark file.
    Choice Measure(Request r,int mode,int provider) {
        // Typical grid tile for an 8192 x 5464 still, also large enough to
        // exercise the RGB packing threads and not just encoder launch overhead.
        const int width=1024, height=960, n=width*height;
        var src=new ushort[3*n];
        for (int k=0;k<n;k++) {
            int x=k%width, y=k/width, noise=((x*131+y*251) ^ (x*y))%35;
            src[3*k]=(ushort)(x*.9+noise);
            src[3*k+1]=(ushort)(y*.9+noise);
            src[3*k+2]=(ushort)(32+(x+y)*.42+noise);
        }
        int max=Workers(r.lanes);
        int[] choices=r.lanes>0 ? new[]{max} :
            new[]{1,2,4,8,16}.Where(v=>v<=max).Concat(new[]{max}).Distinct().ToArray();
        var yuv=new ushort[max][];
        var dst=new byte[max][];
        for(int i=0;i<max;i++) {yuv[i]=new ushort[3*n]; dst[i]=new byte[8*n+65536];}
        Action<int> test=i=>{
            PQPack(src,width,height,0,0,width,height,r.chroma,yuv[i]);
            int result=PQEncodeTile(yuv[i],width,height,r.chroma,mode,dst[i],dst[i].Length,r.preset,provider,r.bits);
            Require(result>0,"encoder");
        };
        test(0);
        var elapsed=Stopwatch.StartNew();
        Choice best=null;
        foreach (int workers in choices) {
            // Bound the probe on slow software encoders, while always testing
            // the selected degree of parallelism when it is set explicitly.
            int repeat=Math.Max(1,(8+workers-1)/workers);
            var timer=Stopwatch.StartNew();
            try {
                For(workers,workers,i=>{ for(int k=0;k<repeat;k++) test(i); });
            } catch(AggregateException e) when(e.Flatten().InnerExceptions.All(x=>x is InvalidDataException)) {
                continue;
            }
            double ms=timer.Elapsed.TotalMilliseconds/(workers*repeat);
            if (best==null || ms<best.ms)
                best=new Choice {provider=provider,mode=mode,lanes=workers,ms=ms};
            if (elapsed.ElapsedMilliseconds>1000) break;
        }
        return best;
    }
    Choice Select(Request r) {
        int flag=r.chroma==420?1:r.chroma==422?2:r.chroma==444?4:0;
        Require(flag!=0 && r.mode>=0 && r.mode<=2 && r.preset>=0 && r.preset<=2 &&
                r.lanes>=0 && r.lanes<=threads,"encoder");
        Choice best=null;
        foreach (var provider in providers) foreach(int mode in new[]{2,1}) {
            if (r.provider!=0 && r.provider!=provider.id || r.mode!=0 && r.mode!=mode ||
                (provider.Flags(r.bits)&(mode==2?flag<<3:flag))==0) continue;
            string key=String.Join("/",provider.id,mode,r.chroma,r.bits,r.preset,r.lanes);
            if(!timings.TryGetValue(key,out var result)) {
                try { result=Measure(r,mode,provider.id); }
                catch(InvalidDataException) { continue; }
                if(result!=null) timings[key]=result;
            }
            if (result!=null && (best==null || result.ms<best.ms)) best=result;
        }
        Require(best!=null,"encoder");
        return best;
    }
    internal Choice Tune(Request r) {
        Require((dec&1)!=0 && PQCheckLicense()==1,"codec");
        return Select(r);
    }
    internal void Close() {
        Clear();
        if (active) {
            try {if(!missingNative)PQEncClose();}
            finally {MFShutdown();active=false;}
        }
    }
    internal void Clear() { image=null; tiles=null; original=null; output=null; path=null; }
    static void Require(bool ok, string reason="format") {
        if (!ok) throw new InvalidDataException(reason);
    }
    static int Div(int a,int b) { return (a+b-1)/b; }
    void For(int n, int limit, Action<int> action, bool report = false) {
        int done=0;
        var opts = new ParallelOptions { MaxDegreeOfParallelism=limit, CancellationToken=token };
        Parallel.For(0,n,opts,i => {
            action(i);
            if (report) progress(Interlocked.Increment(ref done),n);
        });
    }

    // Read a single version of the source. Keep the read handle open while
    // recording file times so that a writer can't replace it between reads.
    internal static byte[] ReadSource(string path,out DateTime createdUtc,out DateTime modifiedUtc) {
        using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var reader=new BinaryReader(stream)) {
            long size=stream.Length;
            Require(size>0 && size<=512*1024*1024);
            createdUtc=File.GetCreationTimeUtc(path);
            modifiedUtc=File.GetLastWriteTimeUtc(path);
            var data=reader.ReadBytes((int)size);
            Require(data.Length==size);
            return data;
        }
    }

    // Input table: [little endian byte count, independent Annex B tile] repeated.
    // Validate all offsets before a worker can see a pointer.
    internal void Load(Request r, string source, byte[] bytes, byte[] originalFile=null) {
        Clear();
        Require((dec&1)!=0 && PQCheckLicense()==1,"codec");
        // EngineCheck supplies raw tiles without an enclosing Heif object.
        if(originalFile==null && r.type<=0) originalFile=ReadSource(source,out _,out _);
        int tw=r.tw, th=r.th, a=r.width, b=r.height, c=r.chroma;
        Require(new[]{tw,th,a,b}.All(x=>x>0 && x<=32768) && (long)a*b<=100000000 &&
            (long)tw*th<=100000000 && r.orientation>=1 && r.orientation<=8);
        Require(c==444 || ((tw&1)==0 && (c==422 || (c==420 && (th&1)==0))));
        columns=Div(a,tw);
        long count=(long)columns*Div(b,th);
        Require(count<=4096 && count*tw*th<=150000000);
        int n=(int)count;
        var sizes=new int[n];
        var offsets=new int[n];
        int pos=0;
        for (int i=0;i<n;i++) {
            Require(pos<=bytes.Length-4);
            int size=BitConverter.ToInt32(bytes,pos);
            pos+=4;
            Require(size>0 && size<=bytes.Length-pos);
            sizes[i]=size; offsets[i]=pos; pos+=size;
        }
        Require(pos==bytes.Length);
        w=r.orientation>4?b:a; h=r.orientation>4?a:b;
        var planes=new ushort[n][];
        int length=tw*th*(c==444?6:c==422?4:3)/2;
        var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
        try {
            IntPtr ptr=pin.AddrOfPinnedObject();
            For(n,Workers(r.lanes),i=>{
                planes[i]=new ushort[length];
                int hr=PQDecode(ptr+offsets[i],sizes[i],tw,th,c,0,planes[i]);
                Require(hr==0,"decode:"+hr.ToString("X8"));
            },true);
        } finally { pin.Free(); }
        tiles=planes; path=source; image=r; original=originalFile;
    }

    internal byte[] Render(Request r) {
        Require(image!=null && image.index==r.index && r.type>=-1 && (r.type<=3 || r.type==9));
        if (r.output) { Require(r.type!=9); output=null; }
        var rgb = new ushort[w*h*3];
        if (r.type<=0) {
            int mode=1-r.type;
            // Windows and Canon must render the same file that owns the EXIF.
            Require((dec&(1<<mode))!=0 && original!=null,"windows");
            var pin=GCHandle.Alloc(original,GCHandleType.Pinned);
            try {
                int hr=PQDecode(pin.AddrOfPinnedObject(),original.Length,w,h,image.chroma,mode,rgb);
                Require(hr==0,"windows:"+hr.ToString("X8"));
            } finally { pin.Free(); }
        } else {
            var data = r.type==9 ? null : r.table ?? Convert.FromBase64String(r.lut);
            Require(r.type==9 || data.Length==49244);
            var m=image;
            For(tiles.Length,Workers(r.lanes),i=>PQTransformEx(tiles[i],m.tw,m.th,m.chroma,m.full?1:0,
                m.width,m.height,m.orientation,(i%columns)*m.tw,(i/columns)*m.th,r.type==9?0:r.type,data,rgb,r.shadowPower));
        }
        token.ThrowIfCancellationRequested();
        if (r.output) output=rgb;
        return r.preview ? Preview(rgb,Workers(r.lanes)) : null;
    }
    byte[] Preview(ushort[] rgb,int workers) {
        int scale=Div(Math.Max(w,h),2400), sx=Div(w,scale), sy=Div(h,scale);
        int groups=Math.Min(workers,sy);
        var bins=new int[groups][];
        var pixels=new byte[4*sx*sy+768*4];
        For(groups,threads,i=>{
            bins[i]=new int[768];
            PQAnalyze(rgb,w,h,scale,i*sy/groups,(i+1)*sy/groups,pixels,bins[i]);
        });
        for (int i=1;i<groups;i++)
            for (int j=0;j<768;j++) bins[0][j]+=bins[i][j];
        Buffer.BlockCopy(bins[0],0,pixels,4*sx*sy,768*4);
        return pixels;
    }

    internal byte[] Encode(Request r) {
        Require((dec&1)!=0 && PQCheckLicense()==1,"codec");
        Require(image!=null && r.index==image.index && output!=null);
        var plan=Select(r);
        int c=r.chroma;
        int width=r.rawOrientation ? image.width : w, height=r.rawOrientation ? image.height : h;
        int nx=Div(width,1024), ny=Div(height,1024);
        int tw=Math.Max(256,Div(width,nx*64)*64), th=Math.Max(256,Div(height,ny*64)*64);
        var parts=new byte[nx*ny][];
        int jobs=Math.Min(parts.Length,plan.lanes), done=0;
        For(jobs,jobs,lane=>{
            var yuv=new ushort[tw*th*3];
            var dst=new byte[tw*th*8+65536];
            for(int i=lane;i<parts.Length;i+=jobs) {
                token.ThrowIfCancellationRequested();
                PQPackOriented(output,w,h,(i%nx)*tw,(i/nx)*th,tw,th,c,yuv,r.rawOrientation?image.orientation:1);
                int n=PQEncodeTile(yuv,tw,th,c,plan.mode,dst,dst.Length,r.preset,plan.provider,r.bits);
                Require(n>0 && n<=dst.Length,"encode:"+n);
                parts[i]=new byte[n];
                Buffer.BlockCopy(dst,0,parts[i],0,n);
                progress(Interlocked.Increment(ref done),parts.Length);
            }
        });
        int size=8+parts.Sum(p=>p.Length+4);
        var buffer=new byte[size];
        using (var writer=new BinaryWriter(new MemoryStream(buffer))) {
            writer.Write(tw); writer.Write(th);
            foreach (var part in parts) { writer.Write(part.Length); writer.Write(part); }
        }
        return buffer;
    }
}
