// Test-only entry point for the independent JS model and raw engine checks.
using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Web.Script.Serialization;
using System.Security.Cryptography;

class EngineCheck {
    static void Main(string[] args) {
        var engine=new Engine();
        var json=new JavaScriptSerializer();
        try {
            var request=json.Deserialize<Request>(File.ReadAllText(Path.Combine(args[0],"request.json")));
            var data=File.ReadAllBytes(Path.Combine(args[0],"tiles.bin"));
            var caps=engine.Caps();
            Console.WriteLine("Decoder {0}, encoder {1}, workers {2}",engine.dec,engine.enc,engine.threads);
            int mode=engine.enc&7 | engine.enc>>3;
            int chroma=(mode&2)!=0?422:(mode&1)!=0?420:(mode&4)!=0?444:0;
            if(chroma!=0) Console.WriteLine("Tuned "+json.Serialize(engine.Tune(new Request{chroma=chroma})));
            if ((engine.dec&1)==0) throw new Exception("HEVC unavailable");
            int pixels=request.width*request.height;
            for (int i=0;i<2;i++) {
                var clock=Stopwatch.StartNew();
                engine.Load(request,args[1],data);
                long decode=clock.ElapsedMilliseconds;
                var pq=engine.Render(new Request {type=9,preview=true});
                var frame=engine.Render(request);
                long render=clock.ElapsedMilliseconds;
                foreach (var b in new[]{pq,frame}) for(int c=0;c<3;c++) {
                    if(Enumerable.Range(0,256).Sum(j=>BitConverter.ToInt32(b,b.Length-3072+4*(j+256*c)))!=pixels)
                        throw new Exception("histogram");
                }
                if (i==0) try {
                    engine.Encode(new Request{chroma=422,mode=0});
                    if ((mode&2)==0) throw new Exception("Chroma changed");
                } catch(InvalidDataException) when ((mode&2)==0) {}
                if(chroma!=0) {
                    byte[] packet=engine.Encode(new Request{chroma=chroma,mode=0});
                    File.WriteAllBytes(Path.Combine(args[0],chroma+".bin"),packet);
                }
                Console.WriteLine("Decode {0} ms, PQ + Canon + preview {1} ms, encode {2} ms ({3})",
                    decode,render-decode,clock.ElapsedMilliseconds-render,chroma);
                var bytes=new byte[engine.output.Length*2];
                Buffer.BlockCopy(engine.output,0,bytes,0,bytes.Length);
                string hash=String.Concat(SHA256.Create().ComputeHash(bytes).Select(x=>x.ToString("x2")));
                Console.WriteLine("RGB10 "+hash);
                if(args.Length>2 && args[2]!=hash) throw new Exception("RGB differs");
            }
        } finally { engine.Close(); }
    }
}
