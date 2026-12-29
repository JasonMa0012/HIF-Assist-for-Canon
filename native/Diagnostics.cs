using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal sealed partial class Studio {
    readonly List<string> checks=new List<string>();
    void Check(bool condition,string key) {
        if(!condition)throw new InvalidOperationException(key+" · "+message+" · "+status.Text);
        checks.Add(key);
    }
    void Drop(string[] paths) {
        var data=new DataObject(DataFormats.FileDrop,paths);
        OnDragDrop(new DragEventArgs(data,0,0,0,DragDropEffects.Copy,DragDropEffects.Copy));
    }
    async Task SelfTest() {
        string error=null,folder=null;
        string[] outputs=Array.Empty<string>();
        bool converted=false;
        try {
            var target=Path.GetFullPath(args[1]);
            if(File.Exists(target))throw new IOException("Report already exists");
            folder=Path.Combine(Path.GetDirectoryName(target),"run-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            Check(initialized&&!working&&!run.Enabled,"Startup with empty queue");
            Check(Model.Curves.Count>0&&Model.Languages.Length==9,"Embedded resources");
            Check(!OutputSettings.Fallback(18,422,0,0)&&OutputSettings.Fallback(8,422,0,0)&&
                !OutputSettings.Fallback(8,422,1,0),"Sampling fallback policy");
            var sources=args.Skip(2).Take(args[0]=="--integration"?2:int.MaxValue).ToArray();
            if(sources.Length==1)sources=new[]{sources[0],sources[0]};
            bool provided=sources.Length>0;
            if(!provided)sources=new[]{"unread-a.HIF","unread-b.HIF"};
            var inputs=new string[sources.Length];
            for(int i=0;i<inputs.Length;i++){
                var dest=Directory.CreateDirectory(Path.Combine(folder,i==0?"a":i==1?"b":i.ToString()));
                inputs[i]=Path.Combine(dest.FullName,Path.GetFileName(sources[i]));
                if(provided) {
                    if(!Collect(sources[i]).Take(1).Any()||!File.Exists(sources[i]))throw new InvalidDataException();
                    File.Copy(sources[i],inputs[i]);
                }
            }
            Drop(inputs);await currentTask;
            Check(files.Length==inputs.Length && reads==0 && encodes==0 && queue.Items.Count==files.Length &&
                !Directory.EnumerateFiles(folder,"*_SDR.heif",SearchOption.AllDirectories).Any(),"Drag/drop queues without opening files");
            Check(Target==Path.GetDirectoryName(inputs[0])&&Settings().folder==null,"Source path default and first destination");
            if((engine.dec&1)==0||engine.enc==0) {
                Check(!run.Enabled && status.Text.Length>0,"No usable codec blocks export");
                Check(!encoder.TrySelect(1)&&!encoder.TrySelect(2)&&!chroma.TrySelect(2) &&
                    !String.IsNullOrEmpty(encoder.Reason(1))&&!String.IsNullOrEmpty(chroma.Reason(2)),
                    "Unavailable encoding options explain why they are disabled");
                if((engine.dec&1)==0)Check(!type.TrySelect(3)&&!type.TrySelect(4)&&
                    !left.TrySelect(left.Count-1)&&!right.TrySelect(right.Count-2),
                    "Windows rendering and comparison entries disabled without HEVC");
            } else if(provided) {
                // Machines with only a CPU 4:2:0 encoder need an explicit choice.
                if(!run.Enabled && Chroma==422 && (engine.enc&18)==0) {
                    chroma.SelectedIndex=(engine.enc&9)!=0?2:1; await currentTask;
                }
                Check(run.Enabled&&choice!=null,"Detected encoder can be selected");
                bool immediate=true;
                written=(i,p)=>immediate&=File.Exists(p)&&new FileInfo(p).Length>64&&reads==i+1&&engine.output==null;
                run.PerformClick();await currentTask;written=null;
                Check(encodes==inputs.Length&&saved.All(File.Exists)&&immediate,
                      "One immediate export per input"+(failures.Any(s=>s!=null)?" · "+String.Join(" / ",failures):""));
                Check(inputs.Select((path,i)=>File.GetCreationTimeUtc(path)==File.GetCreationTimeUtc(saved[i]) &&
                      File.GetLastWriteTimeUtc(path)==File.GetLastWriteTimeUtc(saved[i])).All(v=>v),
                      "File creation and modification dates");
                Check(inputs.Select((path,i)=>saved[i]==Path.Combine(Path.GetDirectoryName(path),
                    Path.GetFileNameWithoutExtension(path)+"_SDR.heif")).All(v=>v),"Per-photo destination and suffix");
                outputs=saved.ToArray();converted=true;
            }
#if TEST
            if(args[0]=="--integration") {
                Check(converted,"Integration requires working HEVC");
                await Integration(folder,inputs);
            }
#endif
        } catch(Exception ex) {error=ex.ToString();}
        Environment.ExitCode=error==null?0:1;
        try {
            var report=new {passed=error==null,decoder=engine.dec,encoder=engine.enc,encoder8=engine.enc8,
                            engine.missingMediaFoundation,engine.missingNative,converted,checks,error,folder,
                            outputs,reads,encodes,provider=ProviderName(),chroma=Chroma,lanes=choice?.lanes};
            using(var stream=new FileStream(args[1],FileMode.CreateNew,FileAccess.Write))
            using(var writer=new StreamWriter(stream)) writer.Write(new JavaScriptSerializer().Serialize(report));
        } catch(Exception) {Environment.ExitCode=2;}
        Close();
    }
}
