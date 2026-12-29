using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

// Compiled into Integration.exe only. Exercise the same event handlers, native
// codec and writer as the application. The caller supplies private input copies.
internal sealed partial class Studio {
    void Snapshot(string root,string name) {
        using(var frame=new Bitmap(Width,Height)) {
            DrawToBitmap(frame,new Rectangle(Point.Empty,Size));
            int w=Math.Min(frame.Width,1440);
            using(var small=new Bitmap(frame,w,frame.Height*w/frame.Width))
                small.Save(Path.Combine(root,name+".png"),ImageFormat.Png);
        }
    }

    void CheckReader(string folder) {
        var paths=Directory.GetFiles(folder,"*.HIF");
        Check(paths.Length==27,"synthetic BMFF fixture count");
        foreach(var path in paths.OrderBy(p=>p,StringComparer.Ordinal)) {
            string name=Path.GetFileNameWithoutExtension(path);
            int expected=int.Parse(name.Split('_')[0]);
            byte[] bytes=File.ReadAllBytes(path);
            Heif h;
            try {h=Heif.Read(bytes);}
            catch(InvalidDataException) when(expected==0) {
                Check(true,"reject malformed BMFF "+name);
                continue;
            }
            bool single=name=="6_2";
            int[] ids=single?new[]{77000}:new[]{80004,80001,80003,80002};
            Check(expected!=0&&h.orientation==expected&&h.tw==64&&h.th==64&&h.chroma==422&&
                h.width==(single?64:127)&&h.height==(single?64:119)&&h.full==!single&&
                h.tiles.Length==32*ids.Length&&ids.Select((id,i)=>h.tiles[32*i+31]==(byte)id).All(v=>v),
                "BMFF framing, range, item order and orientation "+name);
        }
    }

    async Task Integration(string root,string[] inputs) {
        Check(inputs.Length==2 && files.SequenceEqual(inputs),"integration inputs");
        if(args.Length>4)CheckReader(args[4]);
        CheckAvailability();
        int supportedSampling=chroma.SelectedIndex;
        async Task ResetSettings() {
            reset.PerformClick();await currentTask;
            if(OutputSettings.Fallback(engine.enc,422,0,0)) {
                Check(Chroma==420&&Mode==2&&fallback&&choice?.mode==2,"automatic GPU fallback and notice");
            } else {
                Check(Chroma==422&&Mode==0,"preferred 4:2:2 sampling");
                if((engine.enc&18)==0) {
                    Check(!run.Enabled,"no silent quality change with software-only encoder");
                    chroma.SelectedIndex=supportedSampling;await currentTask;
                }
            }
        }
        var firstPass=saved.ToArray();
        var original=inputs.Select(File.ReadAllBytes).ToArray();
        for(int i=0;i<inputs.Length;i++)
            Check(Path.GetDirectoryName(firstPass[i])==Path.GetDirectoryName(inputs[i]) &&
                Path.GetFileName(firstPass[i])==Path.GetFileNameWithoutExtension(inputs[i])+"_SDR.heif",
                "source folder and default name "+i);
        Check(engine.output==null&&engine.path==null,"batch releases image memory");
        Check(Model.Select(0,769).type==1&&Model.Select(0,0).peak==721 &&
              Model.Select(0,721).type==3,"automatic peak rules");
        Check(OutputSettings.Fallback(8,422,0,0)&&!OutputSettings.Fallback(10,422,0,0)&&
              !OutputSettings.Fallback(24,422,0,0)&&!OutputSettings.Fallback(8,422,1,0)&&
              !OutputSettings.Fallback(8,444,0,0),"GPU fallback policy");
        foreach(string bad in new[]{"","..","CON","NUL.txt","../escape","{missing}","x:y",new string('x',231)}) {
            template.Text=bad;
            Check(!run.Enabled&&Settings().FileName(0,inputs[0],null)==null,"reject invalid template "+bad.Length);
        }
        template.Text="{name}_SDR";
        destination.SelectedIndex=1;
        Check(run.Enabled&&Settings().folder==Path.GetDirectoryName(inputs[0]),"first photo sets folder");
        clear.PerformClick();
        Check(files.Length==0&&!run.Enabled&&canvas.Empty,"clear queue");
        for(int i=1;i<Model.Languages.Length;i++) {
            lang.SelectedIndex=i;
            Check(locale==i-1&&heading.Text==Model.Words["转换设置"][locale],"language "+Model.Languages[i]);
        }
        lang.SelectedIndex=0;
        theme.SelectedIndex=1;
        Check(Ink.light&&BackColor==Ink.Base,"light theme");
        lang.SelectedIndex=1;
        Snapshot(root,"home");
        Check(brand.Text==AppName && Text==AppName && !brand.Bounds.IntersectsWith(subtitle.Bounds),
            "Window and logo use full app name");
        Check(choose.Symbol==Glyph.Photo&&run.Symbol==Glyph.Export&&lang.Symbol==Glyph.Language,
            "Native action and preference icons");
        Check(!nameFrame.Bounds.IntersectsWith(insert.Bounds) && nameFrame.Contains(template),"Filename in rounded field");
        ActiveControl=camera;
        camera.Step(1,1);await currentTask;
        Check(ActiveControl==camera && camera.SelectedIndex==1,"Keyboard focus stays in the camera picker");
        camera.Step(0,-1);await currentTask;
        Check(ActiveControl==camera && camera.SelectedIndex==0,"Repeated camera selection retains focus");
        theme.SelectedIndex=2;
        Snapshot(root,"dark");
        using(var probe=new Picker()) {
            probe.SetItems(new[]{"auto","cpu","gpu"},0);
            probe.Reason=i=>i==1?"disabled":null;
            probe.Step(1,1);Check(probe.SelectedIndex==2,"Keyboard skips disabled encoder forward");
            probe.Step(1,-1);Check(probe.SelectedIndex==0,"Keyboard skips disabled encoder backward");
        }
        foreach(Picker picker in new[]{chroma,encoder,type,lang}) {
            using(var menu=picker.CreateMenu()) {
                Check(menu.Items.Count==picker.Count,"Menu options for "+picker.AccessibleName);
                int initialIndex=picker.SelectedIndex;
                for(int i=0;i<picker.Count;i++) {
                    var row=(ChoiceMenu.Row)menu.Items[i];
                    var reason=picker.Reason?.Invoke(i);
                    if(reason!=null) {
                        row.PerformClick();
                        Check(!row.Enabled && !String.IsNullOrWhiteSpace(row.AccessibleDescription) &&
                            !picker.TrySelect(i)&&picker.SelectedIndex==initialIndex,
                            "Disabled menu row explains and rejects selection "+picker.AccessibleName+" "+i);
                    }
                }
                string id=picker==encoder?"encoder":picker==chroma?"sampling":picker==type?"curves":"languages";
                using(var frame=new Bitmap(menu.Width,menu.Height)) {
                    menu.DrawToBitmap(frame,new Rectangle(Point.Empty,menu.Size));
                    frame.Save(Path.Combine(root,id+".png"),ImageFormat.Png);
                }
            }
        }
        Check(!Ink.light&&BackColor==Ink.Base,"dark theme");
        Drop(new[]{inputs[1],inputs[0],inputs[0],Path.Combine(root,"ignore.jpg")});
        await currentTask;
        Check(files.SequenceEqual(inputs.Reverse())&&Target==Path.GetDirectoryName(inputs[1]),
            "drop order, duplicates, unrelated files and follow new first photo");
        Snapshot(root,"queue");
        await ResetSettings();
        int previousEncodes=encodes;
        Drop(new[]{inputs[0]});await currentTask;
        Check(single!=null&&run.Enabled&&single.rendered==CurrentCurve()&&encodes==previousEncodes,
            "single preview without encoding");
        Check(histL.values!=null&&histR.values!=null&&new[]{histL,histR}.All(h=>
            Enumerable.Range(0,3).All(c=>h.values.Skip(c*256).Take(256).Sum()==single.w*single.h)),
            "all image pixels in both RGB histograms");
        var initial=single.rendered;
        before.PerformClick();await currentTask;
        Check(canvas.view==0&&canvas.LeftImage==frames[Model.PQ],"original view");
        compare.PerformClick();await currentTask;
        Check(canvas.view==1&&LeftCurve==Model.PQ&&RightCurve==initial&&left.Visible&&right.Visible,
            "default split PQ versus current");
        Snapshot(root,"comparison");
        Check(!title.Bounds.IntersectsWith(resolution.Bounds) && !resolution.Bounds.IntersectsWith(other.Bounds) &&
            resolution.Width>Ink.Width(resolution.Text,resolution.Font),"Dimensions between filename and open buttons");
        Check(!after.Bounds.IntersectsWith(left.Bounds)&&!right.Bounds.IntersectsWith(expand.Bounds),
            "Split view controls do not overlap");
        var originalSize=Size;
        ClientSize=new Size(U(900),U(590));
        for(int i=1;i<Model.Languages.Length;i++) {
            lang.SelectedIndex=i;
            Check(!resolution.Bounds.IntersectsWith(other.Bounds) && !resolution.Bounds.IntersectsWith(title.Bounds)
                && !left.Bounds.IntersectsWith(after.Bounds) && !right.Bounds.IntersectsWith(expand.Bounds)
                && !after.Bounds.IntersectsWith(expand.Bounds) && !brand.Bounds.IntersectsWith(lang.Bounds),
                "Compact layout "+Model.Languages[i]);
            if(i==6)Snapshot(root,"compact");
        }
        lang.SelectedIndex=1;Size=originalSize;
        var output=engine.output;
        left.SelectedIndex=2;await currentTask;
        right.SelectedIndex=3;await currentTask;
        Check(LeftCurve==compareCurves[0]&&RightCurve==compareCurves[1]&&
              canvas.LeftImage==frames[LeftCurve]&&canvas.RightImage==frames[RightCurve]&&
              single.rendered==initial&&engine.output==output,"split selectors independent of export");
        output=null;
        after.PerformClick();await currentTask;
        Check(canvas.view==2&&!left.Visible&&!right.Visible&&canvas.RightImage==frames[initial],"after view");
        expand.PerformClick();
        Check(full&&!settings.Visible&&!top.Visible&&canvas.Visible,"fullscreen entry");
        expand.PerformClick();
        Check(!full&&settings.Visible&&top.Visible,"fullscreen exit");
        camera.SelectedIndex=Model.Cameras.IndexOf("EOS R5");await currentTask;
        Check(single.rendered.type==1&&single.rendered==CurrentCurve(),"select camera");
        manual.PerformClick();await currentTask;
        type.SelectedIndex=2;await currentTask;
        peak.SelectedIndex=0;await currentTask;
        Check(isManual&&single.rendered.type==2&&single.rendered.peak==613,"manual type and peak");
        foreach(var mode in new[]{Model.Windows,Model.Shell}) {
            if((engine.dec&(mode==Model.Windows?2:4))==0)continue;
            type.SelectedIndex=mode==Model.Windows?3:4;await currentTask;
            Check(single.rendered==mode&&canvas.RightImage==frames[mode]&&engine.output!=null&&run.Enabled,
                "system rendering "+mode.Name);
        }
        auto.PerformClick();await currentTask;
        Check(!isManual&&single.rendered.type==1&&engine.output!=null,"return to camera");
        if((engine.enc&36)==0) {
            chroma.SelectedIndex=1;await currentTask;
            Check(chroma.SelectedIndex==supportedSampling&&choice!=null&&run.Enabled,"unsupported 4:4:4 cannot replace valid selection");
            chroma.SelectedIndex=supportedSampling;await currentTask;
            Check(choice!=null&&run.Enabled,"recover supported sampling");
        }
        int providerId=choice.provider;
        int workers=Math.Min(2,engine.threads);
        parallel.SelectedIndex=workers;await currentTask;
        preset.SelectedIndex=2;await currentTask;
        encoder.SelectedIndex=providerId+2;await currentTask;
        Check(choice!=null&&choice.provider==providerId&&choice.lanes==workers&&Settings().preset==2,
            "specific encoder, quality and thread limit");
        string folderPath=Directory.CreateDirectory(Path.Combine(root,"导出 test")).FullName;
        customFolder=folderPath;
        destination.SelectedIndex=1;
        template.Text="{n}_{name}_{camera}_{curve}_{peak}.heif";
        string expected=Path.Combine(folderPath,"001_"+Path.GetFileNameWithoutExtension(inputs[0])+
            "_EOS R5_Type1_"+single.rendered.peak+".heif");
        run.PerformClick();await currentTask;
        Check(saved[0]==expected&&File.Exists(expected),"custom folder and all filename tokens");
        await ResetSettings();
        Check(!isManual&&camera.SelectedIndex==0&&destination.SelectedIndex==0&&customFolder==null&&
            template.Text=="{name}_SDR"&&preset.SelectedIndex==1&&Lanes==0&&Provider==0&&
            left.SelectedIndex==0&&right.SelectedIndex==1&&single.rendered==initial&&run.Enabled,
            "reset restores defaults");
        byte[] firstBytes=File.ReadAllBytes(firstPass[0]);
        run.PerformClick();await currentTask;
        Check(saved[0]==Path.ChangeExtension(firstPass[0],null)+"_2.heif"&&File.Exists(saved[0])&&
              File.ReadAllBytes(firstPass[0]).SequenceEqual(firstBytes),"collision preserves existing file");

        string badInput=Path.Combine(root,"invalid.HIF");
        File.WriteAllBytes(badInput,new byte[]{1,2,3});
        Drop(new[]{badInput,inputs[0]});await currentTask;
        run.PerformClick();await currentTask;
        Check(failures[0]!=null&&saved[0]==null&&failures[1]==null&&File.Exists(saved[1])&&run.Enabled,
            "bad source isolated from next file");
        string nested=Directory.CreateDirectory(Path.Combine(folderPath,"nested")).FullName;
        File.Copy(inputs[0],Path.Combine(nested,"first.HIF"));
        File.Copy(inputs[1],Path.Combine(nested,"second.heic"));
        File.WriteAllText(Path.Combine(nested,"skip.txt"),"");
        int previousReads=reads;
        Drop(new[]{nested});await currentTask;
        Check(files.Length==2&&reads==previousReads,"folder drop is lazy");
        bool paused=false;
        var checkpoint=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        written=(i,path)=>{
            if(i!=0)return;
            pause.PerformClick();
            checkpoint.TrySetResult(true);
        };
        run.PerformClick();
        if(await Task.WhenAny(checkpoint.Task,currentTask)==checkpoint.Task) {
            await Task.Delay(120);
            paused=resume!=null&&working&&reads==previousReads+1&&File.Exists(saved[0])&&saved[1]==null;
            if(resume!=null)pause.PerformClick();
        }
        await currentTask;
        Check(paused&&saved.All(File.Exists)&&reads==previousReads+2,"pause and resume at file boundary");
        previousReads=reads;
        written=(i,path)=>{if(i==0)stop.PerformClick();};
        run.PerformClick();await currentTask;
        written=null;
        Check(reads==previousReads+1&&File.Exists(saved[0])&&saved[1]==null&&run.Enabled&&!exporting,
            "cancel leaves finished files intact");
        run.PerformClick();await currentTask;
        Check(saved.All(File.Exists)&&failures.All(f=>f==null)&&meter.Value==meter.Maximum,"retry after cancel");
        Check(!Directory.EnumerateFiles(root,".pqs-*.tmp",SearchOption.AllDirectories).Any(),
            "no partial outputs");
        Check(Enumerable.Range(0,2).All(i=>File.ReadAllBytes(inputs[i]).SequenceEqual(original[i])),
            "source bytes unchanged");
    }
}
