using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

internal sealed partial class Studio {
    // The two charts have matching dimensions but different pixels. A file
    // replaced after import must not supply new pixels for the old metadata.
    async Task CheckSourceSnapshot(string root,string[] inputs) {
        if((engine.dec&1)==0)return;
        string folder=Directory.CreateDirectory(Path.Combine(root,"snapshot")).FullName;
        var stamp=new DateTime(2023,5,6,12,0,0,DateTimeKind.Utc);
        try {
            foreach(var curve in new[]{Model.Windows,Model.Shell,Model.Select(0,721)}) {
                if(curve==Model.Windows&&(engine.dec&2)==0)continue;
                if(curve==Model.Shell&&(engine.dec&4)==0)continue;
                string path=Path.Combine(folder,curve.Name+".HIF");
                File.Copy(inputs[0],path);
                File.SetCreationTimeUtc(path,stamp);
                File.SetLastWriteTimeUtc(path,stamp.AddHours(1));
                var photo=await Task.Run(()=>new Photo(engine,0,path,1));
                await Task.Run(()=>photo.Render(engine,curve,1,true,false));
                var expected=engine.output;
                File.Copy(inputs[1],path,true);
                File.SetCreationTimeUtc(path,stamp.AddDays(1));
                File.SetLastWriteTimeUtc(path,stamp.AddDays(2));
                var settings=new OutputSettings{format="jpg",bits=8,compression=92,manual=curve};
                string result=await Task.Run(()=>{
                    photo.Render(engine,curve,1,true,false);
                    return photo.Export(engine,settings);
                });
                Check(expected.SequenceEqual(engine.output),"Snapshot RGB10 "+curve.Name);
                Check(File.GetCreationTimeUtc(result)==stamp && File.GetLastWriteTimeUtc(result)==stamp.AddHours(1),
                    "Snapshot file times "+curve.Name);
            }
        } finally {engine.Clear();}
    }
}
