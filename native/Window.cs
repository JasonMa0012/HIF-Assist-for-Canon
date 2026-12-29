using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed partial class Studio : Form {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int size);
    [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd,string app,string parts);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("kernel32.dll")] static extern ushort GetUserDefaultUILanguage();

    readonly Surface top=new Surface(),settings=new Surface(),options=new Surface(),stage=new Surface();
    readonly Canvas canvas=new Canvas();
    readonly Graph curvePlot=new Graph(),histL=new Graph{histogram=true},histR=new Graph{histogram=true};
    readonly PhotoList queue=new PhotoList();
    readonly EntryFrame nameFrame=new EntryFrame();
    TextBox template=>nameFrame.Edit;
    readonly ProgressLine meter=new ProgressLine();
    readonly ToolTip tip=new ToolTip {ShowAlways=true,AutoPopDelay=12000};
    readonly List<Control> lockable=new List<Control>();
    readonly Dictionary<Control,string> trans=new Dictionary<Control,string>();
    readonly Dictionary<Control,Label> fields=new Dictionary<Control,Label>();
    readonly List<Font> fonts=new List<Font>();
    readonly string prefs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),AppName,"native-preferences.txt");
    Picker lang,theme,camera,type,peak,algorithm,fileFormat,depth,chroma,encoder,preset,parallel,destination,left,right;
    ActionButton guide,codecGuide,reset,auto,manual,choose,folder,insert,run,clear,other,more,
                 before,after,compare,expand,pause,stop,chooseDir;
    Label brand,subtitle,assistMatch,brightnessTip,hero,intro,heading,hint,outputHeader,example,status,title,resolution;
    PictureBox logo;
    float scale=1;
    int locale;
    bool binding,full;
    Rectangle previousBounds;
    FormWindowState previousState;
    Font normal,small,bold,heroLarge,heroCompact;
    int U(int n)=>(int)Math.Round(scale*n);
    int Logical(int n)=>(int)Math.Round(n/scale);
    string T(string key,params object[] args) {
        string v=Model.Words.TryGetValue(key,out var cells)?cells[locale]:key;
        return args.Length==0?v:String.Format(v,args);
    }
    Font Face(int px,bool heavy=false) {
        var font=new Font("Segoe UI",U(px),heavy?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        fonts.Add(font);return font;
    }
    TControl Add<TControl>(Control parent,TControl c,string key=null,bool disable=false) where TControl:Control {
        parent.Controls.Add(c);
        if(key!=null) {trans[c]=key;c.Text=T(key);c.AccessibleName=c.Text;}
        if(disable) lockable.Add(c);
        return c;
    }
    Label TextLine(Control owner,string key=null,bool center=false) =>
        Add(owner,new Label{AutoEllipsis=true,UseMnemonic=false,BackColor=Color.Transparent,
            TextAlign=center?ContentAlignment.MiddleCenter:ContentAlignment.MiddleLeft},key);
    ActionButton Btn(Control owner,string key,Glyph symbol,bool primary=false,bool disable=true) =>
        Add(owner,new ActionButton{Primary=primary,Symbol=symbol},key,disable);
    Picker Pick(Control owner,string key=null,bool disable=true) {
        var box=Add(owner,new Picker(),null,disable);
        if(key!=null)fields[box]=TextLine(owner,key);
        return box;
    }
    void Choices(Picker box,IEnumerable<string> names,int selection)=>box.SetItems(names.ToArray(),selection);
    void AvailabilityRules() {
        depth.Reason=DepthReason;
        encoder.Reason=i=>Availability.Encoder(engine,Chroma,i,T,Bits);
        chroma.Reason=i=>Availability.Chroma(engine,formats[i],encoder.SelectedIndex,T,Bits);
        type.Reason=i=>Availability.Curve(engine,types[i],T);
        left.Reason=right.Reason=ComparisonReason;
        encoder.RowIcon=i=>i==0?Glyph.Sliders:i==1?Glyph.Cpu:i==2?Glyph.Gpu:
            ((engine.providers[i-3].flags|engine.providers[i-3].flags8)&56)!=0?Glyph.Gpu:Glyph.Cpu;
        theme.Symbol=Glyph.Theme;lang.Symbol=Glyph.Language;
        theme.RowIcon=i=>i==1?Glyph.Sun:i==2?Glyph.Moon:Glyph.Screen;
    }
    void Setup() {
        AutoScaleMode=AutoScaleMode.None;
        Text=AppName;Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen; AllowDrop=true; KeyPreview=true;
        DoubleBuffered=true;
        Add(this,top);Add(this,stage);Add(this,settings);Add(settings,options);
        options.AutoScroll=true;
        logo=Add(top,new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom});
        brand=TextLine(top,AppName);subtitle=TextLine(top);
        assistMatch=TextLine(top,"色彩以佳能机内「HDR 查看助手」为参考",true);
        brightnessTip=TextLine(top,"对比颜色时，请将相机屏幕亮度设为默认的中间值。",true);
        lang=Pick(top,null,false); theme=Pick(top,null,false); guide=Btn(top,"使用说明",Glyph.Help,false,false);
        heading=TextLine(settings,"转换设置");reset=Btn(settings,"重置",Glyph.Reset);
        auto=Btn(options,"按机型",Glyph.Camera);manual=Btn(options,"手动",Glyph.Sliders);
        camera=Pick(options,"佳能机型");type=Pick(options,"色彩转换");peak=Pick(options,"峰值码值");
        algorithm=Pick(options,"算法");
        algorithm.Description=i=>T(i==0?"保留佳能原厂色彩，提升暗部精度":"严格复现佳能原厂计算结果");
        hint=TextLine(options); Add(options,curvePlot);
        outputHeader=TextLine(options,"输出设置");
        codecGuide=Btn(options,"编码器安装指南",Glyph.Help,false,false);
        fileFormat=Pick(options,"文件格式");depth=Pick(options,"位深");
        chroma=Pick(options,"色度采样");encoder=Pick(options,"编码器");
        preset=Pick(options,"编码质量");parallel=Pick(options,"并行度");
        destination=Pick(options,"输出位置");chooseDir=Btn(options,null,Glyph.Folder);
        fields[template]=TextLine(options,"文件名模板");
        Add(options,nameFrame,null,true);insert=Btn(options,"＋",Glyph.Plus);insert.IconOnly=true;
        example=TextLine(options);status=TextLine(settings,null,true);
        run=Btn(settings,null,Glyph.Export,true,false);
        Add(stage,canvas);
        hero=TextLine(canvas,"请导入佳能 HDR PQ HEIF 照片",true);
        intro=TextLine(canvas,"拖入一张 .HIF 照片即可预览，多张照片将加入导出队列",true);
        choose=Btn(canvas,"选择照片",Glyph.Photo,true);folder=Btn(canvas,"选择文件夹",Glyph.Folder);
        title=TextLine(stage);resolution=TextLine(stage);
        clear=Btn(stage,"×",Glyph.Close);clear.IconOnly=true;other=Btn(stage,"选择照片",Glyph.Photo);more=Btn(stage,"选择文件夹",Glyph.Folder);
        before=Btn(stage,"原始 PQ",Glyph.Before);compare=Btn(stage,"对比",Glyph.Compare);after=Btn(stage,"转换后",Glyph.After);
        expand=Btn(stage,"全屏查看",Glyph.Expand);left=Pick(stage);right=Pick(stage);
        Add(stage,histL);Add(stage,histR);Add(stage,queue);Add(stage,meter);
        pause=Btn(stage,"暂停",Glyph.Pause,false,false);stop=Btn(stage,"取消",Glyph.Stop,false,false);
        AvailabilityRules();
        Choices(fileFormat,new[]{"HEIF","JPG","PNG"},0);
        Choices(depth,depths.Select(n=>n+" bit"),1);
        Choices(camera,Model.Cameras,0);
        Choices(chroma,new[]{"4:2:2","4:4:4","4:2:0"},0);
        Choices(lang,Model.Languages,0);Choices(theme,new[]{"System","Light","Dark"},0);
        if(!testing) try {
            string previous=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PQ Studio","native-preferences.txt");
            string[] lines=File.ReadAllLines(File.Exists(prefs)?prefs:previous);
            if(lines.Length==2) {
                lang.SelectedIndex=Math.Max(0,Math.Min(8,int.Parse(lines[0])));
                theme.SelectedIndex=Math.Max(0,Math.Min(2,int.Parse(lines[1])));
            }
        } catch(Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException || e is OverflowException) {}
        template.Text="{name}_SDR";
        template.SelectionStart=template.Text.Length;
        int dpi=(int)GetDpiForWindow(Handle);
        ApplyDpi(dpi);
        var area=Screen.FromHandle(Handle).WorkingArea;
        Size=new Size(Math.Min(U(1440),area.Width),Math.Min(U(940),area.Height));
        if(!testing && (area.Width<=U(1500)||area.Height<=U(950)))WindowState=FormWindowState.Maximized;
        Localize(); ApplyTheme();
        Resize+=(s,e)=>Arrange();
        DpiChanged+=(s,e)=>{ApplyDpi(e.DeviceDpiNew);Arrange();};
        SystemEvents.UserPreferenceChanged+=PreferenceChanged;
        FormClosed+=(s,e)=>SystemEvents.UserPreferenceChanged-=PreferenceChanged;
        // FormClosed may still pump WM_PAINT during Media Foundation shutdown.
        // Release shared GDI objects only after child windows have been destroyed.
        Disposed+=(s,e)=>{
            tip.Dispose(); logo.Image.Dispose();queue.SmallImageList?.Dispose();
            foreach(var f in fonts) f.Dispose();
        };
        Bind(); Arrange();
    }

    void ApplyDpi(int dpi) {
        scale=Math.Max(1,dpi/96f);
        var old=fonts.ToArray();fonts.Clear();
        normal=Face(14);small=Face(12);bold=Face(15,true);Font=normal;
        heroLarge=Face(30,true);heroCompact=Face(23,true);
        hero.Font=heroLarge;brand.Font=Face(20,true);intro.Font=Face(15);
        foreach(Control c in new Control[]{assistMatch,heading,outputHeader,run,title,choose}) c.Font=bold;
        foreach(Control c in fields.Values) c.Font=small;
        foreach(Control c in new Control[]{codecGuide,example,status,hint,subtitle,resolution,curvePlot,histL,histR})
            c.Font=small;
        stage.Radius=settings.Radius=U(13);
        canvas.ReleaseSky();
        var images=queue.SmallImageList;
        queue.SmallImageList=new ImageList {ImageSize=new Size(1,Math.Min(240,U(44)))};
        images?.Dispose();
        MinimumSize=new Size(U(880),U(590));
        foreach(var f in old) f.Dispose();
    }
    void PreferenceChanged(object sender,UserPreferenceChangedEventArgs e) {
        if(!IsDisposed&&IsHandleCreated) BeginInvoke(new Action(()=>{
            if(theme.SelectedIndex==0)ApplyTheme();
            if(lang.SelectedIndex==0 && e.Category==UserPreferenceCategory.Locale)Localize();
        }));
    }
    void Preferences() {
        if(binding) return;
        if(!testing)try {
            Directory.CreateDirectory(Path.GetDirectoryName(prefs));
            File.WriteAllLines(prefs,new[]{lang.SelectedIndex.ToString(),theme.SelectedIndex.ToString()});
        } catch(Exception e) when(e is IOException||e is UnauthorizedAccessException) {}
        Localize(); ApplyTheme();
    }
    void Localize() {
        binding=true;
        locale=lang.SelectedIndex==0?Model.Locale(CultureInfo.GetCultureInfo(GetUserDefaultUILanguage())):lang.SelectedIndex-1;
        foreach(var p in trans){ p.Key.Text=T(p.Value);p.Key.AccessibleName=p.Key.Text; }
        foreach(var p in fields) p.Key.AccessibleName=p.Value.Text;
        Choices(lang,new[]{T("跟随系统")}.Concat(Model.Languages.Skip(1)),lang.SelectedIndex);
        Choices(theme,new[]{T("跟随系统"),T("浅色"),T("深色")},theme.SelectedIndex);
        lang.AccessibleName=T("语言"); theme.AccessibleName=T("外观");
        FormatChoices();
        Choices(destination,new[]{T("源文件夹"),T("指定文件夹")},destination.SelectedIndex);
        Choices(type,new[]{"Type 3","Type 1","Type 2","Windows · Direct2D",T("Windows · 资源管理器")},type.SelectedIndex);
        Choices(algorithm,new[]{T("已优化"),T("准确")},algorithm.SelectedIndex);
        SetPeaks(peak.SelectedItem==null?721:int.Parse(peak.Text));
        DeviceNames();
        var list=new[]{T("原始 PQ"),T("当前输出")}.Concat(
            compareTypes.Select(id=>id>0?"Type "+id:CurveName(id==0?Model.Windows:Model.Shell))).ToArray();
        Choices(left,list,left.SelectedIndex);Choices(right,list,right.SelectedIndex<0?1:right.SelectedIndex);
        left.AccessibleName=T("左侧");right.AccessibleName=T("右侧");
        queue.Columns[0].Text=T("文件名");queue.Columns[1].Text=T("曲线");queue.Columns[2].Text=T("状态");
        curvePlot.title=T("色调曲线");curvePlot.unit="PQ → SDR";
        tip.SetToolTip(clear,clear.AccessibleName=T("清空"));
        tip.SetToolTip(insert,insert.AccessibleName=T("插入参数"));
        foreach(var c in new[]{other,more,reset,guide,expand,before,after,compare})tip.SetToolTip(c,c.Text);
        tip.SetToolTip(codecGuide,T("微软官方指南 · 安装 HEIF 和 HEVC 扩展后重新启动应用"));
        tip.SetToolTip(curvePlot,T("中性灰阶输入和输出的 10 位码值"));
        foreach(var hist in new[]{histL,histR})tip.SetToolTip(hist,T("横轴为码值，左轴为每组像素数（平方根刻度），右轴为曲线输出码值"));
        binding=false;
        if(!working)RefreshList();
        UpdateState();
    }
    void ApplyTheme() {
        Ink.light=theme.SelectedIndex==0 ? (int)(Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)??1)!=0
            : theme.SelectedIndex==1;
        int dark=Ink.light?0:1; DwmSetWindowAttribute(Handle,20,ref dark,4);
        string style=Ink.light?"Explorer":"DarkMode_Explorer";
        SetWindowTheme(options.Handle,style,null);
        SetWindowTheme(queue.Handle,style,null);
        BackColor=Ink.Base;ForeColor=Ink.Text;top.BackColor=Ink.Base;
        assistMatch.ForeColor=Ink.Pink;
        stage.BackColor=settings.BackColor=options.BackColor=queue.BackColor=Ink.Panel;
        queue.ForeColor=Ink.Text;
        foreach(var b in new[]{lang,theme,camera,type,peak,algorithm,fileFormat,depth,chroma,encoder,preset,parallel,destination,left,right}) {
            b.ForeColor=Ink.Text;
        }
        template.BackColor=Ink.Field;template.ForeColor=Ink.Text;
        foreach(var l in fields.Values)l.ForeColor=Ink.Muted;
        foreach(var l in new[]{intro,subtitle,resolution,status})l.ForeColor=Ink.Muted;
        if(!working)RefreshList();
        UpdateState(); Invalidate(true);
    }

    void Place(Control c,int x,int y,int w,int h,bool show=true) {
        c.Visible=show;
        if(show)c.SetBounds(U(x),U(y),Math.Max(1,U(w)),Math.Max(1,U(h)));
    }

    void Arrange() {
        if(!IsHandleCreated||hero==null||WindowState==FormWindowState.Minimized)return;
        int w=Logical(ClientSize.Width),h=Logical(ClientSize.Height);
        if(w<100||h<100)return;
        bool empty=files.Length==0,batch=files.Length>1,one=files.Length==1;
        int gap=w<1150?12:18,side=w<1080?310:356;
        bool showAssist=!isManual;
        int brandWidth=Logical(Ink.Width(AppName,brand.Font))+10;
        int langX=w-gap-433,assistX=gap+42+brandWidth+12,assistW=langX-assistX-12;
        // Move both lines below the toolbar when a translation needs more room.
        bool stacked=showAssist&&U(assistW)<Math.Max(assistMatch.PreferredWidth,brightnessTip.PreferredWidth);
        if(stacked){assistX=gap;assistW=w-2*gap;}
        int topHeight=stacked?110:60,contentY=topHeight+3;
        int sw=full?w:w-side-gap*3,sh=full?h:h-contentY-gap;
        SuspendLayout();stage.SuspendLayout();settings.SuspendLayout();
        Place(top,0,0,w,topHeight,!full);Place(logo,gap,14,32,32);
        Place(brand,gap+42,5,brandWidth,28);
        Place(subtitle,gap+42,34,brandWidth,20);
        Place(assistMatch,assistX,topHeight-53,assistW,23,showAssist);
        Place(brightnessTip,assistX,topHeight-29,assistW,22,showAssist);
        Place(guide,w-gap-110,13,110,34);Place(theme,w-gap-265,13,145,34);Place(lang,langX,13,158,34);
        Place(stage,full?0:gap,full?0:contentY,sw,sh);
        Place(settings,w-gap-side,contentY,side,sh,!full);
        Place(heading,17,0,side-144,48);Place(reset,side-121,8,105,32);
        bool showStatus=status.Text.Length>0;
        int viewport=sh-48-66-(showStatus?34:0);
        Place(options,0,48,side,viewport);
        bool plot=!batch && CurrentCurve()!=Model.Shell;
        int rowHeight=sh<735?57:62;
        int infoHeight=isManual?8:sh<735?26:30;
        bool canon=!isManual||type.SelectedIndex<3;
        int fixedHeight=41+56+infoHeight+(canon?42:0)+36+(IsHeif?4:3)*rowHeight+80;
        int graph=Math.Max(92,Math.Min(165,viewport-fixedHeight-8));
        int y=0,pad=16,all=side-2*pad;
        if(fixedHeight+(plot?graph+8:0)>viewport)all-=Logical(SystemInformation.VerticalScrollBarWidth)+2;
        int half=(all-10)/2;
        var scroll=options.AutoScrollPosition;
        void Set(Control c,int x,int yy,int width,int height,bool show=true) {
            if(!show){c.Visible=false;return;}
            c.SetBounds(U(pad+x)+scroll.X,U(yy)+scroll.Y,U(width),U(height));c.Visible=true;
        }
        void Field(Control c,int x,int width,bool show=true) {
            Set(fields[c],x,y,width,20,show);Set(c,x,y+21,width,34,show);
        }
        options.SuspendLayout();
        Set(auto,0,y,half,34);Set(manual,half+10,y,all-half-10,34);y+=41;
        Field(camera,0,all,!isManual);
        bool hasPeak=type.SelectedIndex<3;
        Field(type,0,hasPeak?all-105:all,isManual);Field(peak,all-96,96,isManual&&hasPeak);
        y+=56;
        Set(hint,0,y,all,infoHeight,!isManual);y+=infoHeight;
        int caption=Logical(Ink.Width(fields[algorithm].Text,small))+16;
        Set(fields[algorithm],0,y,caption,34,canon);
        Set(algorithm,caption,y,all-caption,34,canon);if(canon)y+=42;
        Set(curvePlot,0,y,all,graph,plot);if(plot)y+=graph+8;
        int helpWidth=Math.Min(all/2+20,Logical(Ink.Width(codecGuide.Text,small))+42);
        Set(outputHeader,0,y,all-helpWidth-4,30);Set(codecGuide,all-helpWidth,y,helpWidth,29);y+=36;
        Field(fileFormat,0,half);Field(depth,half+10,all-half-10);y+=rowHeight;
        int formatWidth=Math.Min(116,all*36/100);
        Field(chroma,0,formatWidth,IsHeif);Field(encoder,formatWidth+10,all-formatWidth-10,IsHeif);
        if(IsHeif)y+=rowHeight;
        Field(preset,0,half);Field(parallel,half+10,all-half-10);y+=rowHeight;
        bool dest=destination.SelectedIndex==1;
        Field(destination,0,dest?half:all);Set(chooseDir,half+10,y+21,all-half-10,34,dest);y+=rowHeight;
        Set(fields[template],0,y,all,20);
        Set(nameFrame,0,y+21,all-42,34);Set(insert,all-34,y+21,34,34);y+=56;
        Set(example,0,y,all,24);options.AutoScrollMinSize=new Size(0,U(y+24));options.ResumeLayout();
        Place(status,14,sh-100,side-28,34,showStatus);
        Place(run,15,sh-59,side-30,45);
        int center=Math.Max(0,sh/2-110);
        if(empty)hero.Font=TextRenderer.MeasureText(hero.Text,heroLarge).Width<=U(sw-32)?heroLarge:heroCompact;
        Place(hero,10,center+6,sw-20,54,empty);
        Place(intro,16,center+61,sw-32,38,empty);
        Place(choose,sw/2-184,center+119,178,48,empty);
        Place(folder,sw/2+6,center+119,178,48,empty);
        int otherW=Logical(Ink.Width(other.Text,normal))+52,moreW=Logical(Ink.Width(more.Text,normal))+52;
        bool compact=sw<otherW+moreW+420;
        other.IconOnly=more.IconOnly=compact;
        if(compact)otherW=moreW=35;
        int moreX=sw-53-moreW,otherX=moreX-6-otherW;
        int resolutionW=one?Math.Max(98,Logical(Ink.Width(resolution.Text,small))+12):0;
        int resolutionX=otherX-resolutionW-10;
        Place(title,15,4,resolutionX-23,44,!empty);
        Place(resolution,resolutionX,4,resolutionW,44,one);
        Place(other,otherX,9,otherW,34,!empty);
        Place(more,moreX,9,moreW,34,!empty);
        Place(clear,sw-47,9,34,34,!empty);
        int hist=Math.Max(110,Math.Min(164,sh/5+6));
        bool split=one&&canvas.view==1;
        int bw=Logical(Ink.Width(before.Text,normal))+43,cw=Logical(Ink.Width(compare.Text,normal))+43;
        int aw=Logical(Ink.Width(after.Text,normal))+43,ew=Logical(Ink.Width(expand.Text,normal))+47;
        expand.IconOnly=bw+cw+aw+ew+52>sw;
        if(expand.IconOnly)ew=36;
        before.IconOnly=compare.IconOnly=after.IconOnly=bw+cw+aw+ew+52>sw;
        if(before.IconOnly)bw=cw=aw=46;
        int x=bw+cw+aw+35;
        int bar=split&&sw-x-ew<344?92:51;
        int barY=sh-(full?0:hist)-bar-6;
        Place(canvas,0,empty?0:52,sw,empty?sh:barY-52,!batch);
        Place(before,12,barY+8,bw,35,one);Place(compare,bw+17,barY+8,cw,35,one);
        Place(after,bw+cw+22,barY+8,aw,35,one);Place(expand,sw-ew-12,barY+8,ew,35,one);
        if(bar>51)x=12;
        int len=(sw-x-(bar>51?20:ew+28))/2;
        Place(left,x,barY+bar-43,len,35,split);
        Place(right,x+len+8,barY+bar-43,len,35,split);
        Place(histL,12,sh-hist,sw/2-17,hist-12,one&&!full);
        Place(histR,sw/2+5,sh-hist,sw/2-17,hist-12,one&&!full);
        Place(meter,14,56,sw-28,5,batch);
        Place(queue,12,74,sw-24,sh-(exporting?133:88),batch);
        if(batch) {
            int usable=queue.ClientSize.Width;
            queue.Columns[0].Width=usable*38/100;
            queue.Columns[1].Width=usable*24/100;
            queue.Columns[2].Width=usable-queue.Columns[0].Width-queue.Columns[1].Width;
        }
        Place(pause,sw-241,sh-46,110,34,batch&&exporting);
        Place(stop,sw-122,sh-46,110,34,batch&&exporting);
        settings.ResumeLayout(); stage.ResumeLayout();ResumeLayout();
    }
}
