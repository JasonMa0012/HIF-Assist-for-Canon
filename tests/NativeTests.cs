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
            int w=Math.Min(ClientSize.Width,1440);
            var origin=PointToScreen(Point.Empty);
            using(var client=frame.Clone(new Rectangle(origin.X-Left,origin.Y-Top,ClientSize.Width,ClientSize.Height),frame.PixelFormat))
            using(var small=new Bitmap(client,w,client.Height*w/client.Width))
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

    async Task CheckFormats(string root) {
        customFolder=Directory.CreateDirectory(Path.Combine(root,"formats")).FullName;
        destination.SelectedIndex=1;
        async Task<long> Save(string stem,string extension) {
            template.Text=stem+".heif";
            string name=stem+"."+extension;
            Check(run.Enabled&&example.Text==name&&run.Text.Contains(extension.ToUpperInvariant())&&
                nameFrame.Extension=="."+extension,"UI target "+name);
            run.PerformClick();await currentTask;
            Check(saved[0]==Path.Combine(customFolder,name)&&File.Exists(saved[0]),"Export "+name);
            return new FileInfo(saved[0]).Length;
        }
        fileFormat.SelectedIndex=1;await currentTask;
        Check(Bits==8&&!depth.TrySelect(1)&&!depth.TrySelect(2)&&!encoder.Visible&&!chroma.Visible&&
            Settings().compression==92&&choice==null&&run.Enabled,"JPEG accepts 8 bits and bypasses HEVC encoding");
        long original=await Save("jpg8","jpg");
        preset.SelectedIndex=0;await currentTask;
        Check(await Save("compact","jpg")<original,"JPG quality changes output");
        run.PerformClick();await currentTask;
        Check(Path.GetFileName(saved[0])=="compact_2.jpg","JPG collision keeps its extension");
        fileFormat.SelectedIndex=2;await currentTask;
        Check(Bits==16&&!depth.TrySelect(1)&&Settings().compression==6,"PNG defaults to high precision");
        long standard=await Save("png16","png");
        var optimizedPng=File.ReadAllBytes(saved[0]);
        algorithm.SelectedIndex=1;await currentTask;
        await Save("accurate","png");
        Check(!single.rendered.Optimized&&single.rendered==Settings().Resolve(single.source)&&
            !optimizedPng.SequenceEqual(File.ReadAllBytes(saved[0])),"Accurate PNG uses the updated full-size render");
        algorithm.SelectedIndex=0;await currentTask;
        preset.SelectedIndex=0;await currentTask;
        Check(await Save("raw","png")>standard,"PNG compression size");
        preset.SelectedIndex=3;await currentTask;
        depth.SelectedIndex=0;await currentTask;
        Check(Bits==8&&Settings().compression==9,"PNG maximum compression and 8-bit selection");
        await Save("png8","png");
        fileFormat.SelectedIndex=1;await currentTask;
        Check(Settings().compression==10&&Bits==8,"Independent quality per format");
        fileFormat.SelectedIndex=0;await currentTask;
        Check(Bits==10&&!depth.TrySelect(2)&&Settings().preset==1&&choice!=null&&chroma.Visible&&encoder.Visible,
            "Return to 10-bit HEIF");
        if(engine.enc8!=0) {
            depth.SelectedIndex=0;await currentTask;
            if(!run.Enabled) {
                encoder.SelectedIndex=0;await currentTask;
                chroma.SelectedIndex=Enumerable.Range(0,chroma.Count).First(i=>chroma.Reason(i)==null);
                await currentTask;
            }
            Check(Bits==8&&Settings().Options().bits==8&&choice!=null,"Select 8-bit HEIF encoder");
            await Save("heif8","heif");
        } else Check(!depth.TrySelect(0),"8-bit HEIF unsupported on this machine");
    }

    async Task Integration(string root,string[] inputs) {
        Check(inputs.Length==2 && files.SequenceEqual(inputs),"integration inputs");
        if(args.Length>4)CheckReader(args[4]);
        CheckAvailability();
        void CheckAssistHeader() {
            bool Fits(Label line)=>line.Visible&&line.Text==Model.Words[trans[line]][locale]&&
                line.Width>=line.PreferredWidth&&line.Height>=line.PreferredHeight&&top.ClientRectangle.Contains(line.Bounds)&&
                !top.Controls.Cast<Control>().Any(c=>c!=line&&c.Visible&&c.Bounds.IntersectsWith(line.Bounds));
            Check(Fits(assistMatch)&&Fits(brightnessTip),"HDR View Assist and brightness tips fit "+lang.Text+" "+ClientSize);
        }
        int supportedSampling=chroma.SelectedIndex;
        async Task ResetSettings() {
            reset.PerformClick();await currentTask;
            Check(Optimized&&CurrentCurve().Optimized,"Reset restores optimized shadows");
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
        Check(Optimized&&exportedCurves.All(c=>c.Optimized)&&algorithm.Visible,"Optimized by default for batch exports");
        Check(Model.Curves.Count==40 && Model.Select(0,769,false).type==1 && !Model.Select(0,769,false).Optimized &&
            !Model.Select(0,0,false).Optimized && Model.Select(0,0).Optimized,"Algorithm survives peak fallback");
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
            CheckAssistHeader();
        }
        lang.SelectedIndex=0;destination.SelectedIndex=0;
        theme.SelectedIndex=1;
        Check(Ink.light&&BackColor==Ink.Base,"light theme");
        lang.SelectedIndex=1;
        Snapshot(root,"home");
        Check(assistMatch.Text=="色彩以佳能机内「HDR 查看助手」为参考"&&algorithm.Text=="已优化","Default conversion wording");
        Check(brand.Text==AppName && Text==AppName && !brand.Bounds.IntersectsWith(subtitle.Bounds),
            "Window and logo use full app name");
        Check(choose.Symbol==Glyph.Photo&&run.Symbol==Glyph.Export&&lang.Symbol==Glyph.Language&&
            theme.RowIcon(1)==Glyph.Sun&&theme.RowIcon(2)==Glyph.Moon,
            "Native action and preference icons");
        Check(codecGuide.Visible&&new Uri(CodecGuideUrl).Host=="support.microsoft.com"&&CodecGuideUrl.Contains("/zh-cn/"),
            "Microsoft installation guide follows the app language");
        Check(!status.Visible&&depth.Visible&&Bits==10&&fileFormat.Text=="HEIF"&&nameFrame.Extension==".heif",
            "Default HEIF source depth and uncluttered idle footer");
        Check(!nameFrame.Bounds.IntersectsWith(insert.Bounds) && nameFrame.Contains(template),"Filename in rounded field");
        ActiveControl=camera;
        camera.Step(1,1);await currentTask;
        Check(ActiveControl==camera && camera.SelectedIndex==1,"Keyboard focus stays in the camera picker");
        camera.Step(0,-1);await currentTask;
        Check(ActiveControl==camera && camera.SelectedIndex==0,"Repeated camera selection retains focus");
        theme.SelectedIndex=2;
        ActiveControl=null;
        Snapshot(root,"dark");
        lang.SelectedIndex=3;
        Snapshot(root,"home-en");
        var homeSize=Size;
        Size=MinimumSize;
        for(int i=1;i<Model.Languages.Length;i++) {
            lang.SelectedIndex=i;
            Check(hero.Text==Model.Words["请导入佳能 HDR PQ HEIF 照片"][locale]&&hero.Text.Contains("HDR PQ HEIF")&&
                intro.Text.Contains(".HIF")&&new[]{hero,intro}.All(c=>c.Visible&&c.Width>=c.PreferredWidth&&c.Height>=c.PreferredHeight),
                "Canon import prompt fits at minimum size "+lang.Text);
            if(i==4)Snapshot(root,"home-compact");
        }
        Size=homeSize;
        lang.SelectedIndex=1;
        using(var probe=new Picker()) {
            probe.SetItems(new[]{"auto","cpu","gpu"},0);
            probe.Reason=i=>i==1?"disabled":null;
            probe.Step(1,1);Check(probe.SelectedIndex==2,"Keyboard skips disabled encoder forward");
            probe.Step(1,-1);Check(probe.SelectedIndex==0,"Keyboard skips disabled encoder backward");
        }
        foreach(Picker picker in new[]{chroma,encoder,type,algorithm,lang,depth,right}) {
            using(var menu=picker.CreateMenu()) {
                Check(menu.Items.Count==picker.Count&&!menu.ShowItemToolTips,"Menu options for "+picker.AccessibleName);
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
                string id=picker==algorithm?"algorithm":picker==encoder?"encoder":picker==chroma?"sampling":picker==type?"curves":
                    picker==depth?"depth":picker==right?"compare-menu":"languages";
                if(picker==algorithm)
                    Check(picker.Count==2&&menu.Items[0].Text=="已优化"&&menu.Items[1].Text=="准确"&&
                        menu.Items.Cast<ChoiceMenu.Row>().All(r=>r.Enabled&&!String.IsNullOrEmpty(r.AccessibleDescription)),
                        "Algorithm menu describes both selectable modes");
                if(picker==right)
                    Check(picker.Count==7&&menu.Items[2].Text=="Type 1"&&menu.Items[4].Text=="Type 3",
                        "Comparison offers one row per type without peak permutations");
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
        var initialRgb=engine.output;
        Check(initial.Optimized&&initial.line[52]==33&&initial.line[53]==35,"Default Type 3 shadow contrast and precision");
        algorithm.SelectedIndex=1;await currentTask;
        var accurate=single.rendered;
        Check(run.Enabled&&!accurate.Optimized&&accurate==Settings().Resolve(single.source)&&
            accurate.line[52]==0&&accurate.line[53]==84&&curvePlot.values==accurate.line&&
            canvas.RightImage==frames[accurate]&&histR.curve==accurate.line&&!initialRgb.SequenceEqual(engine.output),
            "Accurate re-renders the original shadow step and all previews");
        algorithm.SelectedIndex=0;algorithm.SelectedIndex=1;algorithm.SelectedIndex=0;await currentTask;
        Check(single.rendered==initial&&initialRgb.SequenceEqual(engine.output)&&run.Enabled&&
            histR.curve==initial.line&&!frames.ContainsKey(accurate),"Rapid algorithm changes restore optimized pixels");
        initialRgb=null;
        before.PerformClick();await currentTask;
        Check(canvas.view==0&&canvas.LeftImage==frames[Model.PQ],"original view");
        compare.PerformClick();await currentTask;
        Check(canvas.view==1&&LeftCurve==Model.PQ&&RightCurve==initial&&left.Visible&&right.Visible,
            "default split PQ versus current");
        Snapshot(root,"comparison");
        Check(histL.identity&&histL.curve.SequenceEqual(Enumerable.Range(0,1024))&&
            !histR.identity&&histR.curve==initial.line,"PQ identity and output overlay");
        lang.SelectedIndex=3;
        Snapshot(root,"comparison-en");
        if(args.Length>5) {
            var listing=Directory.CreateDirectory(Path.Combine(root,"listing")).FullName;
            string[] locales={"zh-CN","zh-TW","en-US","ja-JP","ko-KR","de-DE","fr-FR","es-ES"};
            for(int i=0;i<locales.Length;i++) {
                lang.SelectedIndex=i+1;
                Snapshot(listing,locales[i]);
            }
        }
        lang.SelectedIndex=1;
        Check(!title.Bounds.IntersectsWith(resolution.Bounds) && !resolution.Bounds.IntersectsWith(other.Bounds) &&
            resolution.Width>Ink.Width(resolution.Text,resolution.Font),"Dimensions between filename and open buttons");
        Check(!after.Bounds.IntersectsWith(left.Bounds)&&!right.Bounds.IntersectsWith(expand.Bounds),
            "Split view controls do not overlap");
        var originalSize=Size;
        ClientSize=new Size(U(900),U(590));
        for(int i=1;i<Model.Languages.Length;i++) {
            lang.SelectedIndex=i;
            CheckAssistHeader();
            Check(algorithm.Visible&&algorithm.Text==T("已优化")&&fields[algorithm].Text==T("算法")
                && !algorithm.Bounds.IntersectsWith(curvePlot.Bounds) && !algorithm.Bounds.IntersectsWith(hint.Bounds)
                && !resolution.Bounds.IntersectsWith(other.Bounds) && !resolution.Bounds.IntersectsWith(title.Bounds)
                && !left.Bounds.IntersectsWith(after.Bounds) && !right.Bounds.IntersectsWith(expand.Bounds)
                && !after.Bounds.IntersectsWith(expand.Bounds) && !brand.Bounds.IntersectsWith(lang.Bounds),
                "Compact layout "+Model.Languages[i]);
            if(i==6)Snapshot(root,"compact");
        }
        lang.SelectedIndex=1;Size=originalSize;
        var output=engine.output;
        left.SelectedIndex=2;await currentTask;
        right.SelectedIndex=3;await currentTask;
        Check(LeftCurve.type==1&&RightCurve.type==2&&LeftCurve.peak==initial.peak&&RightCurve.peak==initial.peak&&
              canvas.LeftImage==frames[LeftCurve]&&canvas.RightImage==frames[RightCurve]&&
              single.rendered==initial&&engine.output==output,"split selectors independent of export");
        output=null;
        manual.PerformClick();await currentTask;
        Check(!assistMatch.Visible&&!brightnessTip.Visible,"Hide both default conversion tips on entering manual mode");
        algorithm.SelectedIndex=1;await currentTask;
        Check(algorithm.Visible&&peak.Count==6&&!LeftCurve.Optimized&&!RightCurve.Optimized&&
            histL.curve==LeftCurve.line&&histR.curve==RightCurve.line&&single.rendered==accurate&&
            Settings().Resolve(single.source)==accurate,"Manual algorithm applies to both sides and export");
        var prevLeft=canvas.LeftImage;
        var prevRight=canvas.RightImage;
        var prevHist=histR.values;
        int resizes=0,disabled=0;
        EventHandler resized=(s,e)=>resizes++;
        EventHandler enabled=(s,e)=>disabled++;
        options.SizeChanged+=resized;
        type.EnabledChanged+=enabled;
        peak.SelectedIndex=0;
        bool retained=canvas.LeftImage==prevLeft&&canvas.RightImage==prevRight&&histR.values==prevHist&&canvas.note==null;
        bool busyPreview=working;
        await currentTask;
        options.SizeChanged-=resized;
        type.EnabledChanged-=enabled;
        Check((!busyPreview||retained)&&resizes==0&&disabled==0,
            $"Peak change retains both previews and stable controls (retained={retained}, viewport resizes={resizes}, state toggles={disabled})");
        Check(!hint.Visible&&LeftCurve.peak==613&&RightCurve.peak==613&&CurrentCurve().peak==613&&
            LeftCurve.type==1&&RightCurve.type==2&&canvas.RightImage==frames[RightCurve],
            "Manual peak change updates both comparison types");
        Check(!assistMatch.Visible&&!brightnessTip.Visible,"Manual Canon curves keep the tips hidden");
        Snapshot(root,"manual");
        Check(histL.curve==LeftCurve.line&&histR.curve==RightCurve.line&&histL.curve!=histR.curve&&
            !histL.identity&&!histR.identity,"Per-side histogram overlays follow the current peak");
        peak.SelectedIndex=1;
        peak.SelectedIndex=2;
        peak.SelectedIndex=3;
        await currentTask;
        Check(!working&&run.Enabled&&single.rendered.peak==696&&histL.curve==LeftCurve.line&&
            histR.curve==RightCurve.line&&canvas.RightImage==frames[RightCurve]&&
            canvas.LeftImage==frames[LeftCurve],"Rapid changes commit only the newest pair of curves");
        left.SelectedIndex=4;await currentTask;
        type.SelectedIndex=1;await currentTask;
        peak.SelectedIndex=peak.Count-1;await currentTask;
        Check(CurrentCurve().peak==769&&left.SelectedIndex==1&&!left.TrySelect(4)&&
            RightCurve.peak==769&&LeftCurve==CurrentCurve(),"Unsupported Type 3 at peak 769 safely returns to current");
        await ResetSettings();
        CheckAssistHeader();
        await CheckFormats(root);
        await ResetSettings();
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
            Check(!assistMatch.Visible&&!brightnessTip.Visible&&!algorithm.Visible,"Hide Canon options for "+mode.Name);
            Check(single.rendered==mode&&canvas.RightImage==frames[mode]&&engine.output!=null&&run.Enabled,
                "system rendering "+mode.Name);
            Check(histR.curve==(mode==Model.Windows?engine.line:null),"System curve availability "+mode.Name);
        }
        auto.PerformClick();await currentTask;
        Check(!isManual&&single.rendered.type==1&&engine.output!=null,"return to camera");
        CheckAssistHeader();
        if((engine.enc&36)==0) {
            chroma.SelectedIndex=1;await currentTask;
            Check(chroma.SelectedIndex==supportedSampling&&choice!=null&&run.Enabled,"unsupported 4:4:4 cannot replace valid selection");
            chroma.SelectedIndex=supportedSampling;await currentTask;
            Check(choice!=null&&run.Enabled,"recover supported sampling");
        }
        int providerId=choice.provider;
        int workers=Math.Min(2,engine.threads);
        resizes=disabled=0;
        int repaints=0;
        InvalidateEventHandler repaint=(s,e)=>repaints++;
        canvas.Invalidated+=repaint;
        options.SizeChanged+=resized;
        preset.EnabledChanged+=enabled;
        parallel.SelectedIndex=workers;await currentTask;
        preset.SelectedIndex=2;await currentTask;
        encoder.SelectedIndex=providerId+2;await currentTask;
        canvas.Invalidated-=repaint;
        options.SizeChanged-=resized;
        preset.EnabledChanged-=enabled;
        Check(resizes==0&&disabled==0&&repaints==0,
            $"Encoder changes keep preview and layout stable (canvas invalidations={repaints}, viewport resizes={resizes}, state toggles={disabled})");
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
        int beforeClear=encodes;
        manual.PerformClick();await currentTask;
        peak.SelectedIndex=0;
        clear.PerformClick();
        run.PerformClick();
        await currentTask;
        Check(files.Length==0&&encodes==beforeClear,"Clear during preview cannot export the outgoing photo");
        await ResetSettings();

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
        algorithm.SelectedIndex=1;await currentTask;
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
        Check(exportedCurves.All(c=>!c.Optimized),"Accurate batch honors the selected algorithm for every photo");
        previousReads=reads;
        written=(i,path)=>{if(i==0)stop.PerformClick();};
        run.PerformClick();await currentTask;
        written=null;
        Check(reads==previousReads+1&&File.Exists(saved[0])&&saved[1]==null&&run.Enabled&&!exporting,
            "cancel leaves finished files intact");
        run.PerformClick();await currentTask;
        Check(saved.All(File.Exists)&&failures.All(f=>f==null)&&meter.Value==meter.Maximum,"retry after cancel");
        if(args.Length>5) {
            string[] extra=args.Skip(5).ToArray();
            int prev=reads;
            Drop(extra);await currentTask;
            customFolder=Directory.CreateDirectory(Path.Combine(root,"raster")).FullName;
            destination.SelectedIndex=1;
            template.Text="{n}";
            foreach(int format in new[]{1,2}) {
                fileFormat.SelectedIndex=format;await currentTask;
                Check(files.Length==extra.Length&&reads==prev&&run.Enabled,"Batch format switch is lazy "+format);
                run.PerformClick();await currentTask;
                prev+=extra.Length;
                Check(reads==prev&&saved.All(File.Exists)&&failures.All(f=>f==null),
                    "Real batch "+fileFormat.Text+" "+String.Join(" / ",failures));
            }
            await ResetSettings();
        }
        Check(!Directory.EnumerateFiles(root,".pqs-*.tmp",SearchOption.AllDirectories).Any(),
            "no partial outputs");
        Check(Enumerable.Range(0,2).All(i=>File.ReadAllBytes(inputs[i]).SequenceEqual(original[i])),
            "source bytes unchanged");
        await CheckSourceSnapshot(root,inputs);
    }
}
