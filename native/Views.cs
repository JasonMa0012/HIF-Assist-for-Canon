using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Ink {
    public static bool light;
    static Color Pair(int dark,int day)=>Color.FromArgb(unchecked((int)0xff000000) | (light?day:dark));
    public static Color Base=>Pair(0x101115,0xf3f4f8);
    public static Color Panel=>Pair(0x1b1c22,0xffffff);
    public static Color Field=>Pair(0x292b32,0xeff0f5);
    public static Color Well=>Pair(0x13141a,0xf8f8fb);
    public static Color Text=>Pair(0xf8f6fc,0x211d29);
    public static Color Muted=>Pair(0xbebdc9,0x635e70);
    public static Color Edge=>Pair(0x393b44,0xdcdce5);
    public static Color Pink=>Pair(0xff95c0,0xc51f68);
    public static Color Contrast=>Pair(0x3d0e23,0xffffff);
    public static Color Warn=>Pair(0xffc282,0x9e4508);
    public static Color Tint=>Pair(0x472738,0xffe5f0);
    public static Color Disabled=>Pair(0x90909d,0x777581);
    public static int Width(string text,Font font)=>TextRenderer.MeasureText(text,font,
        new Size(int.MaxValue,int.MaxValue),TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine).Width;
    public static void FillRound(Graphics g,Rectangle r,int radius,Color color) {
        if(r.Width<1||r.Height<1)return;
        var previous=g.SmoothingMode;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var brush=new SolidBrush(color))
        using(var path=Round(r,radius))g.FillPath(brush,path);
        g.SmoothingMode=previous;
    }
    public static void FieldBox(Graphics g,Rectangle r,bool focus,bool hot,Func<int,int> unit) {
        int line=Math.Max(1,unit(1));
        r.Inflate(-line,-line);
        if(r.Width<2||r.Height<2)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=Round(r,unit(7)))
        using(var brush=new SolidBrush(Field))
        using(var pen=new Pen(focus?Pink:hot?Muted:Edge,focus?line*1.5f:line)) {
            g.FillPath(brush,path);g.DrawPath(pen,path);
        }
    }
    public static void Label(Graphics g,string text,Font font,Rectangle rect,Color color,
                             TextFormatFlags align=TextFormatFlags.Left) {
        TextRenderer.DrawText(g,text,font,rect,color,align|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|
            TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
    }
    public static GraphicsPath Round(Rectangle r,int radius) {
        var p=new GraphicsPath();
        int d=Math.Max(1,Math.Min(2*radius,Math.Min(r.Width,r.Height)));
        p.AddArc(r.X,r.Y,d,d,180,90); p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.X,r.Bottom-d,d,d,90,90);
        p.CloseFigure();
        return p;
    }
}

internal class Surface : Panel {
    internal int Radius;
    public Surface() { DoubleBuffered=true; ResizeRedraw=true; }
    protected override void OnPaintBackground(PaintEventArgs e) {
        if(Radius==0||Parent==null) {base.OnPaintBackground(e);return;}
        e.Graphics.Clear(Parent.BackColor);
        Ink.FillRound(e.Graphics,ClientRectangle,Radius,BackColor);
    }
}

internal sealed class EntryFrame : Surface {
    internal readonly TextBox Edit=new TextBox { BorderStyle=BorderStyle.None };
    internal string Extension=".heif";
    internal EntryFrame() {
        Controls.Add(Edit);
        Edit.GotFocus+=(s,e)=>Invalidate();
        Edit.LostFocus+=(s,e)=>Invalidate();
        Click+=(s,e)=>Edit.Focus();
    }
    int U(int n)=>(int)Math.Round(Font.Size*n/14f);
    protected override void OnLayout(LayoutEventArgs e) {
        base.OnLayout(e);
        if(Edit==null)return;
        Edit.SetBounds(U(11),(Height-Edit.PreferredHeight)/2,Math.Max(1,Width-U(61)),Edit.PreferredHeight);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;
        g.Clear(Parent.BackColor);
        Ink.FieldBox(g,ClientRectangle,Edit.Focused,false,U);
        Ink.Label(g,Extension,Font,new Rectangle(Width-U(48),0,U(37),Height),Ink.Muted,TextFormatFlags.Right);
    }
}

internal class ActionButton : Button {
    public bool Primary,Selected,IconOnly;
    internal Glyph Symbol;
    internal ChoiceMenu Popup;
    protected bool Hot;
    internal int Unit(int size)=>(int)Math.Round(size*Math.Max(1,Font.Size/14f));
    public ActionButton() {
        FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0;
        Cursor=Cursors.Hand; UseVisualStyleBackColor=false;UseMnemonic=false;
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque|
            ControlStyles.ResizeRedraw|ControlStyles.SupportsTransparentBackColor,true);
        BackColor=Color.Transparent;
    }
    protected override void OnMouseEnter(EventArgs e) { Hot=true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hot=false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaintBackground(PaintEventArgs e) {
        // WinForms' flat Button suppresses background painting. Paint the actual
        // parent behind the antialiased corners, including the landscape.
        if(Parent is Canvas sky&&sky.Empty)sky.PaintSky(e.Graphics,Left,Top);
        else e.Graphics.Clear(Parent?.BackColor??Ink.Panel);
    }
    protected override void OnPaint(PaintEventArgs e) {
        if(Width<12||Height<12)return;
        var g=e.Graphics;
        OnPaintBackground(e);
        int unit=Unit(1),d=Unit(17);
        Color fill=Primary&&Enabled?Ink.Pink:Selected||Hot&&Enabled?Ink.Tint:Ink.Field;
        Color text=!Enabled?Ink.Disabled:Primary?Ink.Contrast:Selected||Hot?Ink.Pink:Ink.Text;
        var area=Rectangle.Inflate(ClientRectangle,-unit,-unit);
        Ink.FillRound(g,area,Unit(7),fill);
        if(Focused&&ShowFocusCues || Hot&&Enabled) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Ink.Round(area,Unit(7)))
            using(var pen=new Pen(Primary?Ink.Contrast:Ink.Pink,unit))g.DrawPath(pen,path);
        }
        if(IconOnly) {
            Glyphs.Draw(g,Symbol,new Rectangle((Width-d)/2,(Height-d)/2,d,d),text);
            return;
        }
        int room=Width-Unit(14),label=Ink.Width(Text,Font);
        bool withIcon=Symbol!=Glyph.None&&(label+Unit(23)<=room||Width>Unit(135));
        int space=withIcon?d+Unit(6):0;
        int x=Math.Max(Unit(7),(Width-label-space)/2);
        if(withIcon)Glyphs.Draw(g,Symbol,new Rectangle(x,(Height-d)/2,d,d),text);
        Ink.Label(g,Text,Font,new Rectangle(x+space,0,Math.Max(1,Width-x-space-unit),Height),text);
    }
}

internal sealed class ProgressLine : Surface {
    int count,total=1;
    internal int Value {get=>count;set{count=value;Invalidate();}}
    internal int Maximum {get=>total;set{total=Math.Max(1,value);Invalidate();}}
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Ink.Panel);
        Ink.FillRound(e.Graphics,ClientRectangle,Height/2,Ink.Field);
        if(Value>0)Ink.FillRound(e.Graphics,new Rectangle(0,0,(int)(Width*(double)Value/Maximum),Height),Height/2,Ink.Pink);
    }
}

internal sealed class PhotoList : ListView {
    public PhotoList() {
        DoubleBuffered=true; FullRowSelect=true; View=View.Details;
        BorderStyle=BorderStyle.None; HeaderStyle=ColumnHeaderStyle.Nonclickable;
        MultiSelect=false; HideSelection=false; OwnerDraw=true;
        for(int i=0;i<3;++i) Columns.Add("");
        DrawColumnHeader+=(s,e)=>{
            using(var b=new SolidBrush(Ink.Field)) e.Graphics.FillRectangle(b,e.Bounds);
            Ink.Label(e.Graphics,e.Header.Text,Font,Rectangle.Inflate(e.Bounds,-8,0),Ink.Muted);
        };
        DrawSubItem+=(s,e)=>{
            using(var b=new SolidBrush(e.Item.Selected?Ink.Tint:Ink.Panel)) e.Graphics.FillRectangle(b,e.Bounds);
            using(var pen=new Pen(Ink.Edge)) e.Graphics.DrawLine(pen,e.Bounds.Left,e.Bounds.Bottom-1,e.Bounds.Right,e.Bounds.Bottom-1);
            Color fg=e.ColumnIndex==2?e.SubItem.ForeColor:e.ColumnIndex==0?Ink.Text:Ink.Muted;
            Ink.Label(e.Graphics,e.SubItem.Text,Font,Rectangle.Inflate(e.Bounds,-8,0),fg);
        };
        ShowItemToolTips=true;
    }
}

internal sealed class Preview : IDisposable {
    internal Bitmap bitmap;
    internal readonly int[] bins=new int[768];
    internal Preview(byte[] raw,int width,int height) {
        int scale=(Math.Max(width,height)+2399)/2400;
        int w=(width+scale-1)/scale,h=(height+scale-1)/scale,n=w*h*4;
        Buffer.BlockCopy(raw,n,bins,0,3072);
        for(int i=0;i<n;i+=4) { byte r=raw[i];raw[i]=raw[i+2]; raw[i+2]=r; }
        bitmap=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        var data=bitmap.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,bitmap.PixelFormat);
        try {Marshal.Copy(raw,0,data.Scan0,n);} finally { bitmap.UnlockBits(data); }
    }
    public void Dispose(){bitmap.Dispose();}
}

internal sealed class Canvas : Surface {
    public Preview LeftImage,RightImage;
    public int view=2;
    public float divider=.5f;
    Rectangle frame;
    public string note;
    public bool Empty=true,Hover;
    int bits=10;
    internal int OutputBits {
        get=>bits;
        set{if(bits!=value){bits=value;ReleaseSky();Invalidate();}}
    }
    bool dragging;
    int offset;
    int U(int n)=>(int)Math.Round(Font.Size*n/14f);
    bool Comparing=>view==1&&!Empty&&note==null&&LeftImage!=null&&RightImage!=null&&frame.Width>0;
    int DividerX=>frame.X+(int)Math.Round(divider*frame.Width);
    int RadiusPx=>U(16);
    Point Grip=>new Point(Math.Max(U(19),Math.Min(Width-U(19),DividerX)),Height/2);
    public Canvas() {
        SetStyle(ControlStyles.Selectable,true);
        TabStop=true;
        MouseDown+=(s,e)=>{
            if(e.Button!=MouseButtons.Left||!Comparing)return;
            int dx=e.X-Grip.X,dy=e.Y-Grip.Y;
            bool onGrip=dx*dx+dy*dy<=RadiusPx*RadiusPx;
            if(!onGrip&&!frame.Contains(e.Location))return;
            Focus();Capture=true;dragging=true;
            offset=onGrip?e.X-DividerX:0;
            Split(e.X-offset);
        };
        MouseMove+=(s,e)=>{if(dragging&&Comparing)Split(e.X-offset);};
        MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Left)Capture=false;};
        MouseCaptureChanged+=(s,e)=>{if(!Capture&&dragging){dragging=false;Invalidate();}};
        KeyDown+=(s,e)=>{
            if(!Comparing||(e.KeyCode!=Keys.Left&&e.KeyCode!=Keys.Right))return;
            Split(DividerX+(e.KeyCode==Keys.Left?-U(10):U(10)));
            e.Handled=true;
        };
    }
    protected override bool IsInputKey(Keys key) {
        if(Comparing&&(key==Keys.Left||key==Keys.Right))return true;
        return base.IsInputKey(key);
    }
    void Split(int x) {
        divider=Math.Max(0,Math.Min(1,(x-frame.Left)/(float)Math.Max(frame.Width,1))); Invalidate();
    }
    void DrawDivider(Graphics g) {
        int x=DividerX,r=RadiusPx;
        Point center=Grip;
        var circle=new Rectangle(center.X-r,center.Y-r,2*r,2*r);
        // Keep a contrasting edge on both the highlight and shadow ends of a photo.
        float scale=Math.Max(1,Font.Size/14f);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var edge=new Pen(Color.FromArgb(85,0,0,0),3*scale))
        using(var line=new Pen(Color.White,1.5f*scale)) {
            g.DrawLine(edge,x,frame.Top,x,frame.Bottom);
            g.DrawLine(line,x,frame.Top,x,frame.Bottom);
            var shadow=Rectangle.Inflate(circle,U(1),U(1));
            shadow.Offset(0,U(1));
            using(var shade=new SolidBrush(Color.FromArgb(70,0,0,0)))g.FillEllipse(shade,shadow);
            using(var fill=new SolidBrush(dragging?Ink.Pink:Color.FromArgb(37,36,44)))g.FillEllipse(fill,circle);
            g.DrawEllipse(line,circle);
        }
        Glyphs.Draw(g,Glyph.Drag,Rectangle.Inflate(circle,-U(5),-U(5)),dragging?Ink.Contrast:Color.White);
    }
    protected override void OnPaint(PaintEventArgs e) {
        if(Width<2||Height<2) return;
        var g=e.Graphics;
        if(Empty) { PaintSky(g,0,0); }
        else {
            g.Clear(Ink.Well); frame=Rectangle.Empty;
            if(note!=null) {Ink.Label(g,note,Font,ClientRectangle,Ink.Muted,TextFormatFlags.HorizontalCenter);return;}
            if(LeftImage==null || RightImage==null) return;
            Bitmap a=LeftImage.bitmap,b=RightImage.bitmap;
            double ratio=Math.Min(Width/(double)a.Width,Height/(double)a.Height);
            int w=(int)(a.Width*ratio),h=(int)(a.Height*ratio);
            frame=new Rectangle((Width-w)/2,(Height-h)/2,w,h);
            g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(view==0?a:b,frame);
            if(view==1) {
                var saved=g.Save();
                g.SetClip(new Rectangle(frame.X,frame.Y,DividerX-frame.X,h));
                g.DrawImage(a,frame);g.Restore(saved);
                DrawDivider(g);
            }
        }
        if(Hover) using(var p=new Pen(Ink.Pink,6))g.DrawRectangle(p,2,2,Width-5,Height-5);
    }

    Bitmap sky;
    bool lightSky;
    internal void PaintSky(Graphics g,int x,int y) {
        if(Width<2||Height<2)return;
        if(sky==null||sky.Size!=ClientSize||lightSky!=Ink.light) {
            sky?.Dispose();lightSky=Ink.light;
            sky=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb);
            using(var graphics=Graphics.FromImage(sky))Landscape(graphics);
        }
        g.DrawImageUnscaled(sky,-x,-y);
    }
    internal void ReleaseSky(){sky?.Dispose();sky=null;}
    protected override void Dispose(bool disposing) {
        if(disposing)ReleaseSky();
        base.Dispose(disposing);
    }
    void Landscape(Graphics g) {
        bool day=Ink.light;
        var sky=day ? new[]{"#d9dfef","#f8ebf2","#ffddd7","#eeabc1","#9e748d"} :
                     new[]{"#151624","#241f34","#503954","#bb6e87","#39263b"};
        using(var brush=new LinearGradientBrush(ClientRectangle,Color.Black,Color.White,90f)) {
            brush.InterpolationColors=new ColorBlend { Positions=new[]{0f,.38f,.6f,.84f,1f},
                Colors=sky.Select(ColorTranslator.FromHtml).ToArray() };
            g.FillRectangle(brush,ClientRectangle);
        }
        int w=Width,h=Height;
        var random=new Random(721);
        using(var b=new SolidBrush(Color.FromArgb(day?170:95,255,255,255))) {
            for(int i=0;i<300;++i) g.FillRectangle(b,random.Next(w),random.Next(h*2/3),1+random.Next(2),1);
        }
        int mid=w/3;
        using(var glow=new GraphicsPath()) {
            glow.AddEllipse(mid-w/2,h*4/5-h/3,w,h*2/3);
            using(var b=new PathGradientBrush(glow)) {
                b.CenterColor=Color.FromArgb(day?150:165,255,200,146);
                b.SurroundColors=new[]{Color.Transparent};
                g.FillPath(b,glow);
            }
        }
        var colors=day?new[]{"#dba5b6","#b988a9","#866888","#524663"}:
                       new[]{"#704058","#462b49","#261f36","#161522"};
        for(int k=0;k<4;k++) {
            var polygon=new Point[w+2];
            double noise=0;
            for(int x=0;x<w;x++) {
                double u=x/(double)w;
                noise=noise*.94+(random.NextDouble()-.5)*.006;
                double edge=.845+.055*k-Math.Abs(u-.32)*(.33-.024*k)+noise;
                for(int j=0;j<5;j++)edge+=.029/(j+1)*Math.Sin((19<<j)*u+4*k+j);
                polygon[x]=new Point(x,(int)(edge*h));
            }
            polygon[w]=new Point(w,h);polygon[w+1]=new Point(0,h);
            using(var b=new SolidBrush(ColorTranslator.FromHtml(colors[k])))g.FillPolygon(b,polygon);
        }
        int center=Math.Max(0,h/2-U(110));
        // Stack of prints above the drop target.
        int size=U(47);
        int cy=center-U(35);
        var save=g.Save();
        g.TranslateTransform(w/2-U(9),cy+U(2));
        g.RotateTransform(-13);
        Glyphs.Draw(g,Glyph.Photo,new Rectangle(-size/2,-size/2,size,size),Color.FromArgb(128,Ink.Pink));
        g.Restore(save);
        var iconRect=new Rectangle(w/2-size/2+U(6),cy-size/2,size,size);
        Ink.FillRound(g,Rectangle.Inflate(iconRect,-U(5),-U(5)),U(5),day?Color.FromArgb(248,235,242):Color.FromArgb(42,32,57));
        Glyphs.Draw(g,Glyph.Photo,iconRect,Ink.Pink);
        var caption=new Rectangle(U(20),h-U(46),w-U(40),U(32));
        Ink.Label(g,"BT.2020  /  PQ",Font,caption,Color.White);
        Ink.Label(g,OutputBits+" BIT  /  sRGB",Font,caption,Color.White,TextFormatFlags.Right);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var mask=Ink.Round(ClientRectangle,U(13)))
        using(var brush=new SolidBrush(Ink.Base)) {
            mask.AddRectangle(Rectangle.Inflate(ClientRectangle,1,1));
            g.FillPath(brush,mask);
        }
    }
}

internal sealed class Graph : Surface {
    public int[] values,curve;
    public bool histogram,identity;
    public string title,unit;
    static readonly int[] codes={0,256,512,768,1023};
    static readonly Color[] colors={Color.FromArgb(240,66,87),Color.FromArgb(27,197,118),Color.FromArgb(75,132,255)};
    Color LineColor=>identity?Ink.Text:Ink.Pink;
    float Stroke=>Math.Max(1.6f,Font.Size*.12f);

    static string CountLabel(int n) {
        if(n<1000)return n.ToString();
        return n<999500?(n/1000d).ToString("0.#")+"K":(n/1000000d).ToString("0.##")+"M";
    }
    void DrawHeader(Graphics g,int pad,bool overlay) {
        int end=Width-pad,h=Font.Height+1;
        if(overlay) {
            int label=Ink.Width("10 bit",Font)+1;
            end-=label;
            Ink.Label(g,"10 bit",Font,new Rectangle(end,pad,label,h),LineColor);
            using(var pen=new Pen(LineColor,Stroke))
                g.DrawLine(pen,end-2*pad,pad+h/2,end-pad/2,pad+h/2);
            end-=3*pad;
        }
        string legend=histogram?unit+" · px":unit;
        int width=Ink.Width(legend,Font)+1;
        Ink.Label(g,legend,Font,new Rectangle(end-width,pad,width,h),Ink.Muted,TextFormatFlags.Right);
        Ink.Label(g,title,Font,new Rectangle(pad,pad,Math.Max(1,end-width-2*pad),h),Ink.Text);
    }
    void DrawHistogram(Graphics g,Rectangle plot,int peak) {
        var pts=new PointF[258];
        pts[0]=new Point(plot.Left,plot.Bottom);pts[257]=new Point(plot.Right,plot.Bottom);
        for(int c=0;c<3;c++) {
            for(int i=0;i<256;i++) {
                // Each PQAnalyze bucket spans four adjacent 10-bit codes.
                float x=plot.Left+(4*i+1.5f)*plot.Width/1023f;
                float y=plot.Bottom-plot.Height*(float)Math.Sqrt(values[c*256+i]/(double)peak);
                pts[i+1]=new PointF(x,y);
            }
            using(var b=new SolidBrush(Color.FromArgb(78,colors[c])))g.FillPolygon(b,pts);
            using(var p=new Pen(Color.FromArgb(210,colors[c]),Math.Max(1,Font.Size/16f)))g.DrawLines(p,pts);
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;g.Clear(Ink.Panel);
        int pad=Math.Max(7,Font.Height/2);
        if(Width<2*pad+2||Height<Font.Height+3*pad)return;
        Ink.FillRound(g,ClientRectangle,Font.Height/2,Ink.Well);
        bool overlay=histogram&&curve!=null;
        DrawHeader(g,pad,overlay);
        if(histogram&&values==null)return;
        int peak=histogram?Math.Max(1,values.Max()):1023;
        using(var font=new Font(Font.FontFamily,Font.Size*.88f,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var grid=new Pen(Ink.Edge,Math.Max(1,Font.Size/16f))) {
            int label=Ink.Width("1023",font)+2;
            // Counts use a square-root scale to show sparse bins. Invert it
            // for the left labels. The right curve axis always stays linear.
            // A fixed gutter keeps the plotted area still when curves change.
            int left=histogram?Ink.Width("99.99M",font)+2:label;
            int x0=pad+left+pad/2,x1=Width-pad-(overlay?label+pad/2:label/2);
            int y0=Height-pad/2-font.Height-font.Height/2,y1=pad+Font.Height+font.Height/2+2;
            if(x1<=x0||y0<=y1)return;
            float X(float code)=>x0+code*(x1-x0)/1023f;
            float Y(float code)=>y0-code*(y0-y1)/1023f;
            int every=y0-y1>=4*(font.Height+1)?1:y0-y1>=2*(font.Height+1)?2:4;
            for(int i=0;i<codes.Length;i++) {
                int x=(int)Math.Round(X(codes[i])),y=(int)Math.Round(Y(codes[i]));
                g.DrawLine(grid,x,y0,x,y1);g.DrawLine(grid,x0,y,x1,y);
                string code=codes[i].ToString();
                Ink.Label(g,code,font,new Rectangle(x-label/2,y0+font.Height/2,label,font.Height),
                          Ink.Muted,TextFormatFlags.HorizontalCenter);
                if(i%every!=0)continue;
                double fraction=codes[i]/1023d;
                int count=(int)Math.Round(peak*fraction*fraction);
                if(!histogram||i==0||i==codes.Length-1||count>0&&count<peak)
                    Ink.Label(g,histogram?CountLabel(count):code,font,new Rectangle(pad,y-font.Height/2,left,font.Height),
                              Ink.Muted,TextFormatFlags.Right);
                if(overlay)Ink.Label(g,code,font,new Rectangle(x1+pad/2,y-font.Height/2,label,font.Height),LineColor);
            }
            if(!histogram){grid.DashStyle=DashStyle.Dash;g.DrawLine(grid,x0,y0,x1,y1);}
            g.SmoothingMode=SmoothingMode.AntiAlias;
            if(histogram)DrawHistogram(g,Rectangle.FromLTRB(x0,y1,x1,y0),peak);
            var line=histogram?curve:values;
            if(line==null||line.Length<2)return;
            var pts=new PointF[line.Length];
            for(int i=0;i<pts.Length;i++)pts[i]=new PointF(X(i*1023f/(pts.Length-1)),Y(line[i]));
            if(overlay)using(var edge=new Pen(Color.FromArgb(180,Ink.Well),Stroke*2))g.DrawLines(edge,pts);
            using(var pen=new Pen(LineColor,Stroke))g.DrawLines(pen,pts);
        }
    }
}
