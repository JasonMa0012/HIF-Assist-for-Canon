using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("HIF Assist for Canon")]
[assembly: AssemblyProduct("HIF Assist for Canon")]
[assembly: AssemblyVersion("0.1.3.0")]
[assembly: AssemblyInformationalVersion("0.1.3")]

internal sealed partial class Studio : Form {
    const string AppName="HIF Assist for Canon";
    readonly Engine engine=new Engine();
    readonly CancellationTokenSource closing=new CancellationTokenSource();
    static readonly int[] compareTypes={1,2,3,0,-1};
    static readonly int[] pqLine=Enumerable.Range(0,1024).ToArray();
    Curve shownLeft,shownRight;
    readonly Dictionary<Curve,Preview> frames=new Dictionary<Curve,Preview>();
    readonly bool testing;
    readonly string[] args;
    readonly bool simulateMissing;
    string[] files=Array.Empty<string>();
    string[] saved=Array.Empty<string>(),failures=Array.Empty<string>();
    bool isManual,working,exporting,initialized,ending,fallback;
    bool adjusting,pendingTune,pendingResolve,pendingPreview;
    Action afterAdjustment;
    string customFolder,message="",operation="";
    Curve[] exportedCurves=Array.Empty<Curve>();
    Photo single;
    int reads,encodes;
    TaskCompletionSource<bool> resume;
    CancellationTokenSource batchCancel;
    Task currentTask=Task.CompletedTask;
    Engine.Choice choice;
    Action<int,string> written;

    [STAThread] public static int Main(string[] command) {
        if(IsTest(command))Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try {
            using(var app=new Studio(command))Application.Run(app);
        } catch(Exception ex) when(IsTest(command)) {
            // The test host must fail even for a repaint exception during Close.
            Console.Error.WriteLine(ex);
            return 1;
        }
        return Environment.ExitCode;
    }

    static bool IsTest(string[] command)=>
        command.Length>=2 && (command[0]=="--self-test"||command[0]=="--test-no-codec"
#if TEST
            ||command[0]=="--integration"
#endif
        );
    Studio(string[] command) {
        args=command;
        testing=IsTest(command);
        simulateMissing=testing&&command[0]=="--test-no-codec";
        if(testing) {Opacity=0;ShowInTaskbar=false;}
        engine.token=closing.Token;
        Setup();
        Shown+=async (s,e)=>{
            await Busy("正在检测本机 HEVC…",async()=>{
                if(!simulateMissing) await Task.Run(()=>engine.Caps());
                initialized=true;
                await Detect();
                if(!testing) GC.Collect(2,GCCollectionMode.Optimized,false);
            });
            if(testing) await SelfTest();
        };
        FormClosing+=(s,e)=>{
            if(ending) { e.Cancel=working; return; }
            if(working) {e.Cancel=true;ending=true;closing.Cancel();resume?.TrySetResult(true);return;}
            ending=true;
        };
        FormClosed+=(s,e)=>{
            ReleaseImage();
            Task.Run(()=>engine.Close()).GetAwaiter().GetResult();
            closing.Dispose();
        };
    }

    void Bind() {
        lang.SelectedIndexChanged+=(s,e)=>Preferences();
        theme.SelectedIndexChanged+=(s,e)=>Preferences();
        codecGuide.Click+=(s,e)=>OpenCodecGuide();
        guide.Click+=(s,e)=>MessageBox.Show(this,String.Join("\n\n",new[]{
            "照片仅在本机处理。转换需要 Windows 上可用的 HEVC 组件。可选的采样格式与硬件加速取决于本机编码器。",
            "导入 10 位 BT.2020 HDR PQ 照片。默认机型为 EOS R5 Mark II。自动模式逐张读取峰值，缺失时采用 721。手动模式可直接指定曲线。",
            "默认使用「已优化」提升暗部精度。选择「准确」可复现佳能原厂计算结果。",
            "在对比视图中独立选择左右曲线，拖动分隔线查看差异。对比选择不影响导出。原始 PQ 展示未经色调映射的码值。",
            "Windows 模式直接调用系统。Direct2D 使用系统 HDR 色调映射，资源管理器使用 8 位缩略图颜色。导出为 10 位也不会增加缩略图的色彩精度。",
            "多张照片只加入队列。点击导出后逐张转换并直接写入目标目录。",
            "HEIF 默认与原片同为 10 位。JPG 使用 8 位。PNG 默认以 16 位保留精度，压缩等级不影响画质。",
            "自动模式在本机试编码，选择速度最快的可用编码器。若不支持 10 位 4:2:2 且 GPU 支持 4:2:0，会自动改用 GPU 4:2:0。",
            "编码质量和色度采样可独立设置。并行度限制同时处理图块的线程数。",
            "自动并行度显示两个数，依次为解码与颜色转换的线程上限、编码的线程上限。",
            "保留原片元数据，包括可能的 GPS 定位"
        }.Select(k=>T(k))),T("使用说明"),MessageBoxButtons.OK,MessageBoxIcon.Information);
        choose.Click+=OpenFiles;other.Click+=OpenFiles;
        folder.Click+=OpenFolder;more.Click+=OpenFolder;
        DragEnter+=(s,e)=>{
            if((!working||adjusting)&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;
            canvas.Hover=e.Effect==DragDropEffects.Copy;canvas.Invalidate();
        };
        DragLeave+=(s,e)=>{canvas.Hover=false;canvas.Invalidate();};
        DragDrop+=(s,e)=>{
            canvas.Hover=false;canvas.Invalidate();
            if((!working||adjusting) && e.Data.GetData(DataFormats.FileDrop) is string[] paths) Import(paths);
        };
        clear.Click+=(s,e)=>ClearSelection();
        reset.Click+=(s,e)=>{
            binding=true;isManual=false;customFolder=null;
            camera.Restore(0);encoder.Restore(0);parallel.Restore(0);destination.Restore(0);chroma.Restore(0);
            algorithm.Restore(0);type.SelectedIndex=0;SetPeaks(721);
            fileFormat.Restore(0);
            depthSelections=DefaultDepths();
            qualitySelections=DefaultQuality();
            FormatChoices();
            template.Text="{name}_SDR";left.SelectedIndex=0;right.SelectedIndex=1;
            binding=false;Configure(true,true);
        };
        auto.Click+=(s,e)=>{if(isManual){isManual=false;Configure(false,true);}};
        manual.Click+=(s,e)=>{
            if(isManual)return;
            Curve value=CurrentCurve();
            binding=true;type.SelectedIndex=Array.IndexOf(types,value.type);
            SetPeaks(value.peak);isManual=true;binding=false;Configure(false,true);
        };
        type.SelectedIndexChanged+=(s,e)=>{
            if(binding)return;
            SetPeaks(int.TryParse(peak.Text,out int p)?p:721);Configure(false,true);
        };
        foreach(var c in new[]{camera,peak,algorithm})c.SelectedIndexChanged+=(s,e)=>Configure(false,true);
        fileFormat.SelectedIndexChanged+=(s,e)=>{
            if(binding)return;
            FormatChoices();
            Configure(true,false,false);
        };
        depth.SelectedIndexChanged+=(s,e)=>{
            if(binding)return;
            depthSelections[fileFormat.SelectedIndex]=depth.SelectedIndex;
            if(IsHeif) {
                // A pinned device or sampling may not be present at the new depth.
                if(fallback) {encoder.Restore(0);chroma.Restore(0);}
                if(encoder.Reason(encoder.SelectedIndex)!=null)encoder.Restore(0);
                if(chroma.Reason(chroma.SelectedIndex)!=null)chroma.Restore(0);
            }
            Configure(true,false);
        };
        foreach(var c in new[]{chroma,encoder,parallel,preset})
            c.SelectedIndexChanged+=(s,e)=>{
                if(binding)return;
                qualitySelections[fileFormat.SelectedIndex]=preset.SelectedIndex;
                Configure(true,false,c==chroma||c==encoder);
            };
        destination.SelectedIndexChanged+=(s,e)=>{if(!binding){message="";UpdateState();}};
        template.TextChanged+=(s,e)=>{if(!binding){message="";UpdateState();}};
        chooseDir.Click+=(s,e)=>{
            using(var dialog=new FolderBrowserDialog{SelectedPath=Target??"",Description=T("选择输出文件夹")}) {
                if(dialog.ShowDialog(this)==DialogResult.OK) {customFolder=dialog.SelectedPath;message=""; UpdateState();}
            }
        };
        insert.Click+=(s,e)=>{
            var menu=new ChoiceMenu(insert);
            foreach(var pair in new[]{("name","原文件名"),("curve","曲线"),("camera","佳能机型"),("peak","峰值码值"),("n","序号")}) {
                string token="{"+pair.Item1+"}";
                menu.AddRow(T(pair.Item2)+"     "+token,null,false,Glyph.None,()=>{template.SelectedText=token;template.Focus();});
            }
            menu.Prepare();menu.Open();
        };
        before.Click+=(s,e)=>SwitchView(0);compare.Click+=(s,e)=>SwitchView(1);after.Click+=(s,e)=>SwitchView(2);
        left.SelectedIndexChanged+=(s,e)=>{if(!binding)SwitchView(1);};
        right.SelectedIndexChanged+=(s,e)=>{if(!binding)SwitchView(1);};
        expand.Click+=(s,e)=>Fullscreen();
        KeyDown+=(s,e)=>{
            if(e.KeyCode==Keys.Escape && full) Fullscreen();
            if(e.KeyCode==Keys.F11 && files.Length==1) Fullscreen();
            if(e.Control && e.KeyCode==Keys.O && choose.Enabled) OpenFiles(this,e);
        };
        run.Click+=(s,e)=>StartExport();
        pause.Click+=(s,e)=>{
            if(resume==null)resume=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            else {resume.TrySetResult(true);resume=null;}
            UpdateState();
        };
        stop.Click+=(s,e)=>{batchCancel?.Cancel(); resume?.TrySetResult(true);};
    }

    string CodecGuideUrl=>"https://support.microsoft.com/"+
        new[]{"zh-cn","zh-tw","en-us","ja-jp","ko-kr","de-de","fr-fr","es-es"}[locale]+
        (engine.missingMediaFoundation?"/windows/experience/platform-variants/media-feature-pack-for-windows-10-11-n-february-2023":
        "/windows/apps/photos/photos-app-video-editor-error-can-t-view-this-file-type");
    void OpenCodecGuide() {
        try {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(CodecGuideUrl){UseShellExecute=true});
        } catch(Exception e) when(e is System.ComponentModel.Win32Exception||e is InvalidOperationException) {
            MessageBox.Show(this,CodecGuideUrl,T("编码器安装指南"));
        }
    }

    void OpenFiles(object sender,EventArgs e) {
        using(var dlg=new OpenFileDialog{Filter="HDR PQ|*.hif;*.heic;*.heif",Multiselect=true,Title=T("选择照片")})
            if(dlg.ShowDialog(this)==DialogResult.OK)Import(dlg.FileNames);
    }
    void OpenFolder(object sender,EventArgs e) {
        using(var dlg=new FolderBrowserDialog{ShowNewFolderButton=false,Description=T("选择文件夹")})
            if(dlg.ShowDialog(this)==DialogResult.OK) Import(new[]{dlg.SelectedPath});
    }
    static IEnumerable<string> Collect(string path) {
        if(Directory.Exists(path)) {
            foreach(var item in Directory.EnumerateFileSystemEntries(path).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)) {
                if((File.GetAttributes(item)&FileAttributes.ReparsePoint)!=0)continue;
                foreach(var f in Collect(item)) yield return f;
            }
        } else if(new[]{".hif",".heic",".heif"}.Contains(Path.GetExtension(path).ToLowerInvariant()))
            yield return Path.GetFullPath(path);
    }

    void StartExport() {
        if(adjusting){
            // Never replace a pending import/clear with an export of the old photo.
            if(afterAdjustment==null)afterAdjustment=StartExport;
            return;
        }
        if(run.Enabled&&!working)currentTask=Busy("正在导出",Export);
    }
    async Task Busy(string what,Func<Task> action) {
        if(working)return;
        working=true;operation=what;message="";UpdateState();
        try {await action();}
        catch(OperationCanceledException){message=T("已取消");}
        catch(Exception ex){message=Explain(ex);}
        finally {
            working=adjusting=false;operation="";UpdateState();
            var next=afterAdjustment;afterAdjustment=null;
            if(ending)BeginInvoke(new Action(Close));
            else next?.Invoke();
        }
    }
    string Explain(Exception error) {
        var ex=error.GetBaseException();
        if(ex is UnauthorizedAccessException)return T("无法访问源文件夹");
        switch(ex.Message.Split(':')[0]){
            case "name":return T("文件名模板无效");
            case "jpegmeta":return T("元数据过大，请改用 PNG 或 HEIF");
            case "format":return T("照片格式或尺寸不受支持");
            case "encoder":return T("编码器不可用");
            case "codec":return T("本机 HEVC 扩展不可用，无法确认授权或调用解码器");
            case "decode":return T("HEVC 解码失败");
            case "encode":return T("HEVC 编码失败");
            case "windows":return T("系统渲染失败");
            default:return T("处理失败")+" · "+ex.Message;
        }
    }

    static readonly int[] types={3,1,2,0,-1},formats={422,444,420};
    static readonly int[] depths={8,10,16},jpegQuality={10,25,40,50,60,70,75,80,85,90,92,95,98,100},pngLevels={0,1,6,9};
    // Heif.Read accepts 10-bit PQ sources only. Preserve that depth on HEIF,
    // choose the smallest lossless container on PNG and use baseline JPEG.
    static int[] DefaultDepths()=>new[]{1,0,2};
    static int[] DefaultQuality()=>new[]{1,Array.IndexOf(jpegQuality,92),2};
    int[] depthSelections=DefaultDepths(),qualitySelections=DefaultQuality();
    bool IsHeif=>fileFormat.SelectedIndex==0;
    bool IsJpeg=>fileFormat.SelectedIndex==1;
    int Bits=>depths[Math.Max(0,depth.SelectedIndex)];
    string DepthReason(int i) {
        if(IsHeif)return i==2?T("HEIF 仅支持 8 或 10 位"):Availability.Depth(engine,depths[i],T);
        if(IsJpeg)return i==0?null:T("JPG 仅支持 8 位");
        return i==1?T("PNG 仅支持 8 或 16 位"):null;
    }
    void FormatChoices() {
        int index=fileFormat.SelectedIndex;
        depth.Restore(depthSelections[index]);
        fields[preset].Text=preset.AccessibleName=T(IsHeif?"编码质量":IsJpeg?"JPG 质量":"无损压缩等级");
        string[] choices=IsHeif?new[]{T("紧凑")+" · QP 18",T("标准")+" · QP 12",T("高质量")+" · QP 6"}:
            IsJpeg?jpegQuality.Select(p=>p+"%").ToArray():
            new[]{"0 · "+T("无压缩"),"1 · "+T("快速"),"6 · "+T("标准"),"9 · "+T("高压缩")};
        Choices(preset,choices,qualitySelections[index]);
        tip.SetToolTip(parallel,T(IsHeif?"自动并行度显示两个数，依次为解码与颜色转换的线程上限、编码的线程上限。":
            "限制解码与颜色转换的线程数"));
    }
    string Target=>customFolder??(files.Length>0?Path.GetDirectoryName(files[0]):null);
    int Mode=>encoder.SelectedIndex==1?1:encoder.SelectedIndex==2?2:0;
    int Provider=>Math.Max(0,encoder.SelectedIndex-2);
    int Chroma=>formats[Math.Max(0,chroma.SelectedIndex)];
    int Lanes=>Math.Max(0,parallel.SelectedIndex);
    bool Optimized=>algorithm.SelectedIndex==0;
    Curve ManualCurve() {
        int id=types[Math.Max(0,type.SelectedIndex)];
        if(id<1)return id==0?Model.Windows:Model.Shell;
        int code=int.TryParse(peak.Text,out int p)?p:721;
        return Model.Find(id,code,Optimized);
    }
    Curve CurrentCurve()=>isManual?ManualCurve():Model.Select(Math.Max(0,camera.SelectedIndex),single?.source.peak??0,Optimized);
    int ComparisonPeak {
        get {
            int code=CurrentCurve().peak;
            return code>0?code:Model.Select(camera.SelectedIndex,single?.source.peak??0).peak;
        }
    }
    string ComparisonReason(int i) {
        int id=i==0?9:i==1?CurrentCurve().type:compareTypes[i-2];
        if(id==3&&ComparisonPeak==769)return T("Type 3 不支持峰值 769");
        return Availability.Curve(engine,id,T);
    }
    Curve Side(Picker box) {
        int i=box.SelectedIndex;
        if(i<1)return Model.PQ;
        if(i==1)return CurrentCurve();
        int id=compareTypes[i-2];
        if(id<=0)return id==0?Model.Windows:Model.Shell;
        int code=ComparisonPeak;
        return Model.Find(id,code,Optimized)??CurrentCurve();
    }
    Curve LeftCurve=>canvas.view==1?Side(left):Model.PQ;
    Curve RightCurve=>canvas.view==1?Side(right):CurrentCurve();
    string CurveName(Curve c)=>c==Model.PQ?T("原始 PQ"):c==Model.Shell?T("Windows · 资源管理器"):
        c==Model.Windows?"Windows · Direct2D":"Type "+c.type+" · "+c.peak;
    OutputSettings Settings()=>new OutputSettings {
        camera=Math.Max(0,camera.SelectedIndex),manual=isManual?ManualCurve():null,optimized=Optimized,
        template=template.Text,folder=destination.SelectedIndex==1?Target:null,chroma=Chroma,
        mode=Mode,provider=Provider,preset=IsHeif?preset.SelectedIndex:1,lanes=Lanes,
        format=fileFormat.Text.ToLowerInvariant(),bits=Bits,
        compression=IsHeif?0:(IsJpeg?jpegQuality:pngLevels)[preset.SelectedIndex]
    };
    void SetPeaks(int code) {
        var list=Model.Curves.Where(c=>c.type==types[Math.Max(0,type.SelectedIndex)]).Select(c=>c.peak).Distinct().ToList();
        Choices(peak,list.Select(p=>p.ToString()),list.IndexOf(code)>=0?list.IndexOf(code):list.IndexOf(721));
    }
    string ProviderName() {
        if(choice==null)return "";
        var p=engine.providers.FirstOrDefault(x=>x.id==choice.provider);
        return (choice.mode==2?"GPU":"CPU")+" · "+p?.name;
    }
    void DeviceNames() {
        string name=T("自动");
        var generic=new[]{name+(choice==null||encoder.SelectedIndex>0?"":choice.mode==1?" · CPU":" · GPU"),"CPU","GPU"};
        Choices(encoder,generic.Concat(engine.providers.Select(p=>(((p.flags|p.flags8)&56)!=0?"GPU":"CPU")+" · "+p.name)),encoder.SelectedIndex);
        string opt=!IsHeif?T("自动 · {0}",engine.threads):choice==null?name:T("自动 · {0}",engine.threads+" / "+choice.lanes);
        Choices(parallel,new[]{opt}.Concat(Enumerable.Range(1,engine.threads).Select(i=>i.ToString())),parallel.SelectedIndex);
        tip.SetToolTip(encoder,ProviderName());
    }
    async Task Detect(bool resolve=true) {
        if(!IsHeif){choice=null;DeviceNames();return;}
        int flags=engine.Flags(Bits);
        if(resolve) {
            fallback=OutputSettings.Fallback(flags,Chroma,Mode,Provider);
            if(fallback) {
                binding=true;chroma.Restore(2);encoder.Restore(2);binding=false;
            }
        }
        if(flags==0){choice=null;DeviceNames();return;}
        if(!adjusting){operation="正在测试编码速度…";UpdateState();}
        Request request=Settings().Options();
        Engine.Choice measured;
        try {measured=await Task.Run(()=>engine.Tune(request));}
        catch(InvalidDataException ex) when(ex.Message=="encoder") {measured=null;}
        if(!pendingTune){choice=measured;DeviceNames();}
    }
    void Configure(bool tune,bool color,bool resolve=true) {
        if(binding||working&&!adjusting)return;
        pendingTune|=tune;
        pendingResolve|=tune&&resolve;
        pendingPreview|=color&&single!=null;
        if(adjusting){UpdateState();return;}
        adjusting=true;
        currentTask=Busy("",ApplyChanges);
    }
    // The native engine owns a single output buffer. Serialize renders and fold
    // rapid changes into the latest settings without locking the controls.
    async Task ApplyChanges() {
        try {
            while(!ending&&(pendingTune||pendingPreview)) {
                if(pendingTune) {
                    bool resolve=pendingResolve;
                    pendingTune=pendingResolve=false;
                    await Detect(resolve);
                } else {
                    pendingPreview=false;
                    await RenderPreview();
                }
            }
        } finally {pendingTune=pendingResolve=pendingPreview=false;}
    }

    void ReleaseImage() {
        canvas.LeftImage=canvas.RightImage=null;
        shownLeft=shownRight=null;
        histL.values=histR.values=null;
        foreach(var preview in frames.Values)preview.Dispose();
        frames.Clear();single=null;engine.Clear();
    }
    void ClearSelection() {
        if(adjusting){run.Enabled=false;afterAdjustment=ClearSelection;return;}
        if(working)return;
        if(full)Fullscreen();
        files=Array.Empty<string>(); saved=failures=Array.Empty<string>();
        ReleaseImage();RefreshList();message="";UpdateState();
    }
    void RefreshList() {
        queue.BeginUpdate();
        queue.Items.Clear();
        if(files.Length>1)for(int i=0;i<files.Length;i++){
            string state=saved[i]!=null?T("已导出")+" · "+Path.GetFileName(saved[i]):failures[i]??T("等待导出");
            var row=new ListViewItem(new[]{Path.GetFileName(files[i]),exportedCurves[i]==null?"—":CurveName(exportedCurves[i]),state}) {
                UseItemStyleForSubItems=false,ToolTipText=saved[i]??files[i]
            };
            row.SubItems[2].ForeColor=saved[i]!=null?Ink.Pink:failures[i]!=null?Ink.Warn:Ink.Muted;
            queue.Items.Add(row);
        }
        queue.EndUpdate();
    }
    // Importing a batch touches directory entries only. There is no per-file
    // metadata read, bitmap, decoder or pending output blob at this point.
    void Import(IEnumerable<string> paths) {
        if(adjusting){run.Enabled=false;afterAdjustment=()=>Import(paths);return;}
        if(working)return;
        currentTask=Busy("正在读取照片…",async()=>{
            var list=await Task.Run(()=>paths.SelectMany(Collect).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
            if(list.Length==0){message=T("仅支持 HDR PQ 的 HIF、HEIF 或 HEIC 照片");return;}
            ReleaseImage();files=list; saved=new string[list.Length];failures=new string[list.Length];
            exportedCurves=new Curve[files.Length];
            if(full && list.Length>1)Fullscreen();
            binding=true;left.SelectedIndex=0;right.SelectedIndex=1;binding=false;
            canvas.view=2;canvas.divider=.5f;RefreshList();meter.Value=0;UpdateState();
            if(list.Length!=1||(engine.dec&1)==0)return;
            int lanes=Lanes;
            single=await Task.Run(()=>Read(0,lanes));
            await RenderPreview();
        });
    }
    Photo Read(int index,int lanes) {++reads;return new Photo(engine,index,files[index],lanes);}
    void SwitchView(int view) {
        if(single==null||working&&!adjusting)return;
        if(canvas.view!=view){canvas.view=view;canvas.Invalidate();}
        Configure(false,true);
    }
    async Task RenderPreview() {
        if(!adjusting){operation="正在生成预览";UpdateState();}
        var output=CurrentCurve();
        var a=LeftCurve;
        var b=RightCurve;
        var needed=new[]{output,a,b}.Distinct().ToArray();
        var fresh=new Dictionary<Curve,Preview>();
        int lanes=Lanes;
        try {
            foreach(var curve in needed) {
                if(frames.ContainsKey(curve) && (curve!=output||single.rendered==curve))continue;
                var result=await Task.Run(()=>single.Render(engine,curve,lanes,curve==output,true));
                if(pendingPreview||ending)return;
                fresh[curve]=new Preview(result,single.w,single.h);
            }
            // Publish bitmaps, histograms and labels together on the UI thread.
            // Neither a failed render nor an obsolete one can blank the canvas.
            foreach(var key in frames.Keys.Where(k=>!needed.Contains(k)||fresh.ContainsKey(k)).ToArray()) {
                frames[key].Dispose();frames.Remove(key);
            }
            foreach(var pair in fresh)frames.Add(pair.Key,pair.Value);
            fresh.Clear();
            shownLeft=a;shownRight=b;
            if(canvas.LeftImage!=frames[a]||canvas.RightImage!=frames[b]) {
                canvas.LeftImage=frames[a];canvas.RightImage=frames[b];
                canvas.Invalidate();
            }
        } catch(InvalidDataException) when(pendingPreview) {
            // A newer curve is already queued, so report only its outcome.
        } finally {foreach(var image in fresh.Values)image.Dispose();}
    }

    void Fullscreen() {
        full=!full;
        if(full) {
            previousState=WindowState;previousBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
            var bounds=Screen.FromControl(this).Bounds;
            WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;Bounds=bounds;
        } else {
            FormBorderStyle=FormBorderStyle.Sizable;Bounds=previousBounds;WindowState=previousState;
        }
        UpdateState();
    }

    int[] CurveLine(Curve c)=>c==Model.PQ?pqLine:c==Model.Windows?engine.line:c?.line;
    void Plot(Graph graph,Curve curve,Preview frame) {
        var title=curve==null?"":CurveName(curve);
        var line=CurveLine(curve);
        if(graph.values==frame?.bins&&graph.curve==line&&graph.title==title)return;
        graph.title=title;graph.unit="RGB";
        graph.identity=curve==Model.PQ;
        graph.values=frame?.bins;graph.curve=line;
        graph.Invalidate();
    }
    void UpdateState() {
        bool many=files.Length>1,empty=files.Length==0;
        bool locked=working&&!adjusting;
        foreach(var c in lockable)c.Enabled=!locked;
        lang.Enabled=theme.Enabled=initialized;
        void SelectButton(ActionButton c,bool value) {
            if(c.Selected!=value){c.Selected=value;c.Invalidate();}
        }
        SelectButton(auto,!isManual);SelectButton(manual,isManual);
        SelectButton(before,canvas.view==0);SelectButton(compare,canvas.view==1);SelectButton(after,canvas.view==2);
        expand.Text=T(full?"退出全屏":"全屏查看");
        expand.Symbol=full?Glyph.Collapse:Glyph.Expand;
        tip.SetToolTip(expand,expand.Text);
        pause.Text=T(resume==null?"暂停":"继续");
        pause.Symbol=resume==null?Glyph.Pause:Glyph.Play;
        var curve=CurrentCurve();
        var line=CurveLine(curve);
        algorithm.AccessibleDescription=algorithm.Description(algorithm.SelectedIndex);
        tip.SetToolTip(algorithm,algorithm.AccessibleDescription);
        if(curvePlot.values!=line){curvePlot.values=line;curvePlot.Invalidate();}
        hint.Text=isManual?"":many?T("自动读取每张照片的峰值码值"):
            CurveName(curve)+"  ·  "+(single==null?T("从照片读取峰值码值，默认使用 721"):
            single.source.peak!=curve.peak?T("未读到支持的峰值码值，使用 721"):
            single.source.peak==769 && Model.Types[camera.SelectedIndex]==3?T("峰值 769，已切换至 Type 1"):
            T("已读取原片峰值码值 {0}",curve.peak));
        hint.ForeColor=Ink.Muted;
        foreach(var side in new[]{left,right})
            if(side.SelectedIndex>=2&&compareTypes[side.SelectedIndex-2]==3&&ComparisonPeak==769)side.Restore(1);
        string format=fileFormat.Text;
        string suffix="."+format.ToLowerInvariant();
        if(nameFrame.Extension!=suffix){nameFrame.Extension=suffix;nameFrame.Invalidate();}
        subtitle.Text="HDR PQ    →    SDR "+format;
        canvas.OutputBits=Bits;
        if(canvas.Empty&&!empty)canvas.ReleaseSky();
        if(canvas.Empty!=empty){canvas.Empty=empty;canvas.Invalidate();}
        canvas.Cursor=canvas.view==1&&!empty?Cursors.VSplit:Cursors.Default;
        Plot(histL,shownLeft,canvas.LeftImage);
        Plot(histR,shownRight,canvas.RightImage);
        title.Text=many?T("批量转换 · {0} 张",files.Length):empty?"":Path.GetFileName(files[0]);
        resolution.Text=single==null?"":single.w+" × "+single.h;
        var name=Settings().FileName(0,files.FirstOrDefault()??"IMG_0001.HIF",single?.source);
        example.Text=name??T("文件名模板无效");
        example.ForeColor=name==null?Ink.Warn:Ink.Muted;
        tip.SetToolTip(example,example.Text);
        chooseDir.Text=Target==null?T("随首张照片"):Path.GetFileName(Target.TrimEnd('\\'));
        if(chooseDir.Text.Length==0||chooseDir.Text.EndsWith(":"))chooseDir.Text=Target;
        tip.SetToolTip(chooseDir,Target??chooseDir.Text);
        run.Text=exporting?T("正在导出"):many?T("导出全部"):T("导出 {0}",format);
        run.AccessibleName=run.Text;
        bool codec=(engine.dec&1)!=0,available=(!IsHeif||choice!=null)&&codec;
        bool system=curve==Model.Windows?(engine.dec&2)!=0:curve!=Model.Shell||(engine.dec&4)!=0;
        if(!adjusting)run.Enabled=!locked && initialized && available && system && name!=null && (many||single?.rendered==curve);
        status.Text=locked?(resume!=null?T("已暂停"):T(operation))+(exporting&&many?"  "+meter.Value+" / "+files.Length:""):
            adjusting?status.Text:
            engine.missingMediaFoundation?T("缺少媒体组件，请查看 Windows N 安装指南"):
            engine.missingNative?T("无法加载 PQ.Native.dll，请完整解压或重新安装"):
            !codec?T("本机 HEVC 扩展不可用，无法确认授权或调用解码器"):
            !system?Availability.Curve(engine,curve.type,T):
            !available?(chroma.Reason(chroma.SelectedIndex)??encoder.Reason(encoder.SelectedIndex)??T("编码器不可用")):message;
        status.ForeColor=locked?Ink.Pink:available&&system?Ink.Muted:Ink.Warn;
        tip.SetToolTip(status,status.Text);
        bool adjusted=IsHeif&&fallback&&Chroma==420;
        fields[chroma].Text=T(adjusted?"色度采样 · 自动":"色度采样");
        string why=adjusted?T("本机不支持 {0} 位 4:2:2，已自动选择 GPU 4:2:0",Bits):null;
        tip.SetToolTip(fields[chroma],why);
        tip.SetToolTip(chroma,why);
        chroma.AccessibleDescription=why;
        string note=canvas.LeftImage!=null?null:locked||!codec?status.Text:message;
        if(canvas.note!=note){canvas.note=note;canvas.Invalidate();}
        Arrange();
    }

    async Task Export() {
        var settings=Settings();
        bool batch=files.Length>1;
        saved=new string[files.Length];failures=new string[files.Length];
        exportedCurves=new Curve[files.Length];
        meter.Value=0;meter.Maximum=files.Length;
        using(batchCancel=CancellationTokenSource.CreateLinkedTokenSource(closing.Token)) {
            exporting=true;engine.token=batchCancel.Token;
            try {
                RefreshList();UpdateState();
                for(int i=0;i<files.Length;++i) {
                    if(resume!=null) await resume.Task;
                    engine.token.ThrowIfCancellationRequested();
                    var row=batch?queue.Items[i]:null;
                    if(batch) {row.SubItems[2].Text=T("转换中");row.EnsureVisible();}
                    Curve used=null;
                    try {
                        saved[i]=await Task.Run(()=>{
                            try {
                                var photo=batch?Read(i,settings.lanes):single;
                                used=settings.Resolve(photo.source);
                                var path=photo.Export(engine,settings);
                                ++encodes;return path;
                            } finally {if(batch)engine.Clear();}
                        });
                    } catch(Exception ex) when(!engine.token.IsCancellationRequested) {
                        failures[i]=Explain(ex);
                    }
                    if(batch) {
                        exportedCurves[i]=used;
                        row.SubItems[1].Text=used==null?"—":CurveName(used);
                        row.SubItems[2].Text=failures[i]??T("已导出")+" · "+Path.GetFileName(saved[i]);
                        row.SubItems[2].ForeColor=saved[i]==null?Ink.Warn:Ink.Pink;
                        row.ToolTipText=saved[i]??failures[i];
                    }
                    meter.Value=i+1;
                    if(saved[i]!=null)written?.Invoke(i,saved[i]);
                    UpdateState();
                }
                message=batch?T("完成 {0} 张，失败 {1} 张",encodesForBatch(),failures.Count(s=>s!=null)):
                    failures[0]??(T("已导出")+" · "+Path.GetFileName(saved[0]));
            } catch(Exception) when(engine.token.IsCancellationRequested) {
                if(batch&&meter.Value<files.Length)queue.Items[meter.Value].SubItems[2].Text=T("已取消");
                message=T("已取消")+" · "+encodesForBatch()+" / "+files.Length;
            } finally {
                engine.token=closing.Token;exporting=false;resume=null;batchCancel=null;
            }
        }
        int encodesForBatch()=>saved.Count(s=>s!=null);
    }
}
