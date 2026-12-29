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
[assembly: AssemblyVersion("1.0.0.0")]

internal sealed partial class Studio : Form {
    const string AppName="HIF Assist for Canon";
    readonly Engine engine=new Engine();
    readonly CancellationTokenSource closing=new CancellationTokenSource();
    readonly Curve[] compareCurves=Model.Curves.Concat(new[]{Model.Windows,Model.Shell}).ToArray();
    readonly Dictionary<Curve,Preview> frames=new Dictionary<Curve,Preview>();
    readonly bool testing;
    readonly string[] args;
    readonly bool simulateMissing;
    string[] files=Array.Empty<string>();
    string[] saved=Array.Empty<string>(),failures=Array.Empty<string>();
    bool isManual,working,exporting,initialized,ending,fallback;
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
        guide.Click+=(s,e)=>MessageBox.Show(this,String.Join("\n\n",new[]{
            "照片仅在本机处理。转换需要 Windows 上可用的 HEVC 组件。可选的采样格式与硬件加速取决于本机编码器。",
            "导入 10 位 BT.2020 HDR PQ 照片。默认机型为 EOS R5 Mark II。自动模式逐张读取峰值，缺失时采用 721。手动模式可直接指定曲线。",
            "在对比视图中独立选择左右曲线，拖动分隔线查看差异。对比选择不影响导出。原始 PQ 展示未经色调映射的码值。",
            "Windows 模式直接调用系统。Direct2D 使用系统 HDR 色调映射，资源管理器使用 8 位缩略图颜色。导出为 10 位也不会增加缩略图的色彩精度。",
            "多张照片只加入队列。点击导出后逐张转换并直接写入目标目录。",
            "自动模式在本机试编码，选择速度最快的可用编码器。若不支持 10 位 4:2:2 且 GPU 支持 4:2:0，会自动改用 GPU 4:2:0。",
            "编码质量和色度采样可独立设置。并行度限制同时处理图块的线程数。",
            "自动并行度显示两个数，依次为解码与颜色转换的线程上限、编码的线程上限。",
            "保留原片元数据，包括可能的 GPS 定位"
        }.Select(k=>T(k))),T("使用说明"),MessageBoxButtons.OK,MessageBoxIcon.Information);
        choose.Click+=OpenFiles;other.Click+=OpenFiles;
        folder.Click+=OpenFolder;more.Click+=OpenFolder;
        DragEnter+=(s,e)=>{
            if(!working&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;
            canvas.Hover=e.Effect==DragDropEffects.Copy;canvas.Invalidate();
        };
        DragLeave+=(s,e)=>{canvas.Hover=false;canvas.Invalidate();};
        DragDrop+=(s,e)=>{
            canvas.Hover=false;canvas.Invalidate();
            if(!working && e.Data.GetData(DataFormats.FileDrop) is string[] paths) Import(paths);
        };
        clear.Click+=(s,e)=>ClearSelection();
        reset.Click+=(s,e)=>{
            binding=true;isManual=false;customFolder=null;
            camera.Restore(0);encoder.Restore(0);parallel.Restore(0);destination.Restore(0);chroma.Restore(0);
            type.SelectedIndex=0;preset.SelectedIndex=1;SetPeaks(721);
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
        foreach(var c in new[]{camera,peak})c.SelectedIndexChanged+=(s,e)=>Configure(false,true);
        foreach(var c in new[]{chroma,encoder,parallel,preset})
            c.SelectedIndexChanged+=(s,e)=>Configure(true,false,c==chroma||c==encoder);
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
        run.Click+=(s,e)=>{if(run.Enabled) Launch("正在导出",Export);};
        pause.Click+=(s,e)=>{
            if(resume==null)resume=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            else {resume.TrySetResult(true);resume=null;}
            UpdateState();
        };
        stop.Click+=(s,e)=>{batchCancel?.Cancel(); resume?.TrySetResult(true);};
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

    void Launch(string what,Func<Task> action) {
        if(!working)currentTask=Busy(what,action);
    }
    async Task Busy(string what,Func<Task> action) {
        if(working)return;
        var picker=ActiveControl as Picker;
        working=true;operation=what;message="";UpdateState();
        var interim=ActiveControl;
        try {await action();}
        catch(OperationCanceledException){message=T("已取消");}
        catch(Exception ex){message=Explain(ex);}
        finally {
            working=false;operation="";UpdateState();
            // Disabling the picker while rendering moves WinForms focus to the
            // first enabled control. Restore it unless the user moved elsewhere.
            if(!ending && picker!=null && ActiveControl==interim && picker.CanSelect)ActiveControl=picker;
            if(ending)BeginInvoke(new Action(Close));
        }
    }
    string Explain(Exception error) {
        var ex=error.GetBaseException();
        if(ex is UnauthorizedAccessException)return T("无法访问源文件夹");
        switch(ex.Message.Split(':')[0]){
            case "name":return T("文件名模板无效");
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
    string Target=>customFolder??(files.Length>0?Path.GetDirectoryName(files[0]):null);
    int Mode=>encoder.SelectedIndex==1?1:encoder.SelectedIndex==2?2:0;
    int Provider=>Math.Max(0,encoder.SelectedIndex-2);
    int Chroma=>formats[Math.Max(0,chroma.SelectedIndex)];
    int Lanes=>Math.Max(0,parallel.SelectedIndex);
    Curve ManualCurve() {
        int id=types[Math.Max(0,type.SelectedIndex)];
        if(id<1)return id==0?Model.Windows:Model.Shell;
        int code=int.TryParse(peak.Text,out int p)?p:721;
        return Model.Curves.First(c=>c.type==id&&c.peak==code);
    }
    Curve CurrentCurve()=>isManual?ManualCurve():Model.Select(Math.Max(0,camera.SelectedIndex),single?.source.peak??0);
    Curve Side(Picker box)=>box.SelectedIndex<1?Model.PQ:box.SelectedIndex==1?CurrentCurve():compareCurves[box.SelectedIndex-2];
    Curve LeftCurve=>canvas.view==1?Side(left):Model.PQ;
    Curve RightCurve=>canvas.view==1?Side(right):CurrentCurve();
    string CurveName(Curve c)=>c==Model.PQ?T("原始 PQ"):c==Model.Shell?T("Windows · 资源管理器"):
        c==Model.Windows?"Windows · Direct2D":"Type "+c.type+" · "+c.peak;
    OutputSettings Settings()=>new OutputSettings {
        camera=Math.Max(0,camera.SelectedIndex),manual=isManual?ManualCurve():null,
        template=template.Text,folder=destination.SelectedIndex==1?Target:null,chroma=Chroma,
        mode=Mode,provider=Provider,preset=preset.SelectedIndex,lanes=Lanes
    };
    void SetPeaks(int code) {
        var list=Model.Curves.Where(c=>c.type==types[Math.Max(0,type.SelectedIndex)]).Select(c=>c.peak).ToList();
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
        Choices(encoder,generic.Concat(engine.providers.Select(p=>((p.flags&56)!=0?"GPU":"CPU")+" · "+p.name)),encoder.SelectedIndex);
        string opt=choice==null?name:T("自动 · {0}",engine.threads+" / "+choice.lanes);
        Choices(parallel,new[]{opt}.Concat(Enumerable.Range(1,engine.threads).Select(i=>i.ToString())),parallel.SelectedIndex);
        tip.SetToolTip(encoder,ProviderName());
    }
    async Task Detect(bool resolve=true) {
        choice=null;
        if(resolve) {
            fallback=OutputSettings.Fallback(engine.enc,Chroma,Mode,Provider);
            if(fallback) {
                binding=true;chroma.Restore(2);encoder.Restore(2);binding=false;
            }
        }
        if(engine.enc==0){DeviceNames();return;}
        operation="正在测试编码速度…";UpdateState();
        Request request=Settings().Options();
        try {choice=await Task.Run(()=>engine.Tune(request));}
        catch(InvalidDataException ex) when(ex.Message=="encoder") {choice=null;}
        finally {DeviceNames();}
    }
    void Configure(bool tune,bool color,bool resolve=true) {
        if(binding||working)return;
        Launch(tune?"正在测试编码速度…":"正在生成预览",async()=>{
            if(files.Length>1)RefreshList();
            if(tune)await Detect(resolve);
            if(color && single!=null)await RenderPreview();
        });
    }

    void ReleaseImage() {
        canvas.LeftImage=canvas.RightImage=null;
        histL.values=histR.values=null;
        foreach(var preview in frames.Values)preview.Dispose();
        frames.Clear();single=null;engine.Clear();
    }
    void ClearSelection() {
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
        Launch("正在读取照片…",async()=>{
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
        if(single==null||working)return;
        canvas.view=view;Launch("正在生成预览",RenderPreview);
    }
    async Task RenderPreview() {
        operation="正在生成预览";UpdateState();
        var output=CurrentCurve();
        var needed=new[]{output,LeftCurve,RightCurve}.Distinct().ToArray();
        canvas.LeftImage=canvas.RightImage=null;
        foreach(var key in frames.Keys.Except(needed).ToArray()) {frames[key].Dispose();frames.Remove(key);}
        int lanes=Lanes;
        foreach(var curve in needed) {
            if(frames.ContainsKey(curve) && (curve!=output||single.rendered==curve))continue;
            var result=await Task.Run(()=>single.Render(engine,curve,lanes,curve==output,true));
            if(frames.TryGetValue(curve,out var old)) old.Dispose();
            frames[curve]=new Preview(result,single.w,single.h);
        }
        canvas.LeftImage=frames[LeftCurve];canvas.RightImage=frames[RightCurve];
        histL.values=canvas.LeftImage.bins;histR.values=canvas.RightImage.bins;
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

    void UpdateState() {
        bool many=files.Length>1,empty=files.Length==0;
        foreach(var c in lockable)c.Enabled=!working;
        lang.Enabled=theme.Enabled=initialized;
        auto.Selected=!isManual;manual.Selected=isManual;
        before.Selected=canvas.view==0;compare.Selected=canvas.view==1;after.Selected=canvas.view==2;
        expand.Text=T(full?"退出全屏":"全屏查看");
        expand.Symbol=full?Glyph.Collapse:Glyph.Expand;
        tip.SetToolTip(expand,expand.Text);
        pause.Text=T(resume==null?"暂停":"继续");
        pause.Symbol=resume==null?Glyph.Pause:Glyph.Play;
        var curve=CurrentCurve();
        curvePlot.values=curve==Model.Windows?engine.line:curve.line;
        hint.Text=curve==Model.Shell?T("资源管理器返回 8 位颜色，导出为 10 位"):
            curve==Model.Windows?T("由系统直接渲染，不使用模拟曲线"):
            isManual?T("所有照片使用所选曲线和峰值码值"):
            many?T("自动读取每张照片的峰值码值"):
            CurveName(curve)+"  ·  "+(single==null?T("从照片读取峰值码值，默认使用 721"):
            single.source.peak!=curve.peak?T("未读到支持的峰值码值，使用 721"):
            single.source.peak==769 && Model.Types[camera.SelectedIndex]==3?T("峰值 769，已切换至 Type 1"):
            T("已读取原片峰值码值 {0}",curve.peak));
        hint.ForeColor=Ink.Muted;
        if(canvas.Empty&&!empty)canvas.ReleaseSky();
        canvas.Empty=empty;
        canvas.Cursor=canvas.view==1&&!empty?Cursors.VSplit:Cursors.Default;
        histL.title=CurveName(LeftCurve);histR.title=CurveName(RightCurve);
        histL.unit=histR.unit="RGB";
        title.Text=many?T("批量转换 · {0} 张",files.Length):empty?"":Path.GetFileName(files[0]);
        resolution.Text=single==null?"":single.w+" × "+single.h;
        var name=Settings().FileName(0,files.FirstOrDefault()??"IMG_0001.HIF",single?.source);
        example.Text=name??T("文件名模板无效");
        example.ForeColor=name==null?Ink.Warn:Ink.Muted;
        tip.SetToolTip(example,example.Text);
        chooseDir.Text=Target==null?T("随首张照片"):Path.GetFileName(Target.TrimEnd('\\'));
        if(chooseDir.Text.Length==0||chooseDir.Text.EndsWith(":"))chooseDir.Text=Target;
        tip.SetToolTip(chooseDir,Target??chooseDir.Text);
        run.Text=T(exporting?"正在导出":many?"导出全部":"导出 HEIF");
        run.AccessibleName=run.Text;
        bool codec=(engine.dec&1)!=0,available=choice!=null&&codec;
        bool system=curve==Model.Windows?(engine.dec&2)!=0:curve!=Model.Shell||(engine.dec&4)!=0;
        run.Enabled=!working && initialized && available && system && name!=null && (many||single?.rendered==curve);
        status.Text=working?(resume!=null?T("已暂停"):T(operation))+(exporting&&many?"  "+meter.Value+" / "+files.Length:""):
            !codec?T("本机 HEVC 扩展不可用，无法确认授权或调用解码器"):
            !system?Availability.Curve(engine,curve.type,T):
            !available?(chroma.Reason(chroma.SelectedIndex)??encoder.Reason(encoder.SelectedIndex)??T("编码器不可用")):fallback?T("本机不支持 10 位 4:2:2，已自动选择 GPU 4:2:0"):
            T("本机 HEVC · {0} · {1} 线程",ProviderName(),choice.lanes);
        status.ForeColor=working?Ink.Pink:available&&system&&!fallback?Ink.Muted:Ink.Warn;
        tip.SetToolTip(status,status.Text);
        notice.Text=message.Length>0?message:T("保留原片元数据，包括可能的 GPS 定位");
        tip.SetToolTip(notice,notice.Text);
        canvas.note=canvas.LeftImage!=null?null:working||!codec?status.Text:message;
        Arrange();Invalidate(true);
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
