using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// A native button and a native popup share the same selection policy. The
// disabled rows remain readable and expose the reason to assistive technology.
internal sealed class Picker : ActionButton {
    internal Func<int,string> Reason;
    internal Func<int,string> Description;
    internal Func<int,Glyph> RowIcon;
    internal event EventHandler SelectedIndexChanged;
    int selectedIndex=-1;
    string[] items=Array.Empty<string>();
    internal int Count=>items.Length;
    internal string SelectedItem=>selectedIndex<0?null:items[selectedIndex];
    internal int SelectedIndex {
        get=>selectedIndex;
        set=>TrySelect(value);
    }

    internal Picker() {
        AccessibleRole=AccessibleRole.ComboBox;
        UseMnemonic=false;
    }

    internal void SetItems(string[] values,int index) {
        items=values;
        Restore(index);
    }

    // Defaults and the current value must still be representable on a machine
    // without an encoder, including before the first capability probe completes.
    internal void Restore(int index) {
        selectedIndex=Math.Min(Math.Max(index,0),items.Length-1);
        Text=SelectedItem??"";
        Invalidate();
    }

    internal bool TrySelect(int index) {
        if(index<0||index>=items.Length||Reason?.Invoke(index)!=null)return false;
        if(index!=selectedIndex) {
            Restore(index);
            SelectedIndexChanged?.Invoke(this,EventArgs.Empty);
            AccessibilityNotifyClients(AccessibleEvents.ValueChange,-1);
        }
        return true;
    }
    internal void Step(int start,int direction) {
        for(int i=start;i>=0&&i<items.Length;i+=direction)if(TrySelect(i))break;
    }
    protected override bool IsInputKey(Keys key) {
        switch(key&Keys.KeyCode) {
            case Keys.Up:case Keys.Down:case Keys.Home:case Keys.End:return true;
            default:return base.IsInputKey(key);
        }
    }
    protected override void OnKeyDown(KeyEventArgs e) {
        if(e.KeyData==Keys.F4 || e.KeyData==(Keys.Alt|Keys.Down))PerformClick();
        else if(e.KeyData==Keys.Up)Step(selectedIndex-1,-1);
        else if(e.KeyData==Keys.Down)Step(selectedIndex+1,1);
        else if(e.KeyData==Keys.Home)Step(0,1);
        else if(e.KeyData==Keys.End)Step(items.Length-1,-1);
        else {base.OnKeyDown(e);return;}
        e.Handled=true;e.SuppressKeyPress=true;
    }
    protected override void OnKeyPress(KeyPressEventArgs e) {
        if(!char.IsControl(e.KeyChar)&&!char.IsWhiteSpace(e.KeyChar)) {
            for(int n=1;n<=Count;n++) {
                int i=(selectedIndex+n)%Count;
                if(items[i].StartsWith(e.KeyChar.ToString(),StringComparison.CurrentCultureIgnoreCase)&&TrySelect(i))break;
            }
            e.Handled=true;
        }
        base.OnKeyPress(e);
    }
    internal ChoiceMenu CreateMenu() {
        var menu=new ChoiceMenu(this);
        for(int i=0;i<items.Length;i++) {
            int index=i;
            menu.AddRow(items[i],Reason?.Invoke(i),i==selectedIndex,RowIcon?.Invoke(i)??Glyph.None,
                        ()=>TrySelect(index),Description?.Invoke(i));
        }
        menu.Prepare();
        return menu;
    }
    protected override void OnClick(EventArgs e) {
        if(items.Length>0)CreateMenu().Open();
        base.OnClick(e);
    }
    protected override void OnPaint(PaintEventArgs e) {
        if(Width<8||Height<8)return;
        var g=e.Graphics;
        OnPaintBackground(e);
        bool allowed=selectedIndex>=0 && Reason?.Invoke(selectedIndex)==null;
        var color=Enabled&&allowed?Ink.Text:Ink.Disabled;
        Ink.FieldBox(g,ClientRectangle,Focused,Hot&&Enabled,Unit);
        int x=Unit(10),d=Unit(16);
        if(Symbol!=Glyph.None) {
            Glyphs.Draw(g,Symbol,new Rectangle(x,(Height-d)/2,d,d),Enabled?Ink.Muted:color);
            x+=d+Unit(7);
        }
        Glyphs.Draw(g,Glyph.Chevron,new Rectangle(Width-d-Unit(8),(Height-d)/2,d,d),Ink.Muted);
        Ink.Label(g,Text,Font,new Rectangle(x,0,Math.Max(0,Width-x-d-Unit(12)),Height),color);
    }
}

// Keep the full reason on the row itself. Disabled ToolStripMenuItems also
// participate in WinForms' built-in keyboard navigation and overflow scrolling.
internal sealed class ChoiceMenu : ContextMenuStrip,IMessageFilter {
    readonly ActionButton anchor;
    readonly Font detail;
    readonly float scale;
    int U(int n)=>(int)Math.Round(n*scale);
    internal ChoiceMenu(ActionButton anchor) {
        this.anchor=anchor;
        scale=Math.Max(1,anchor.Font.Size/14f);
        Font=anchor.Font;
        detail=new Font(Font.FontFamily,U(12),FontStyle.Regular,GraphicsUnit.Pixel);
        ShowImageMargin=false;ShowCheckMargin=false;ShowItemToolTips=false;
        BackColor=Ink.Panel;ForeColor=Ink.Text;
        Renderer=new Border();
        Padding=new Padding(U(5));
        AutoSize=false;
    }

    internal void AddRow(string name,string reason,bool current,Glyph symbol,Action action,string description=null) {
        var row=new Row(this,name,reason,current,symbol,description);
        row.Click+=(s,e)=>{if(row.Enabled)action();};
        Items.Add(row);
    }
    internal void Prepare() {
        var screen=Screen.FromControl(anchor).WorkingArea;
        int w=Math.Max(anchor.Width,U(160));
        foreach(Row row in Items) {
            int content=Ink.Width(row.Text,Font);
            if(row.Detail!=null)content=Math.Max(content,Ink.Width(row.Detail,detail));
            w=Math.Max(w,content+U(row.Symbol==Glyph.None?55:80));
        }
        w=Math.Min(Math.Min(U(500),screen.Width-U(20)),w);
        int h=Padding.Vertical;
        foreach(Row row in Items) {
            int extra=0;
            if(row.Detail!=null) {
                var area=new Size(w-U(row.Symbol==Glyph.None?52:76),int.MaxValue);
                extra=TextRenderer.MeasureText(row.Detail,detail,area,Row.Wrap).Height+U(3);
            }
            row.Size=new Size(w-Padding.Horizontal,U(33)+extra);
            h+=row.Height;
        }
        SizeTo(w,Math.Min(h,screen.Height-U(30)));
    }
    void SizeTo(int width,int height) {
        Size=new Size(width,height);
        using(var clip=Ink.Round(ClientRectangle,U(10)))Region=new Region(clip);
    }
    internal void Open() {
        var open=anchor.Popup;
        if(open!=null) {
            open.Close();
            if(open!=this)Dispose();
            return;
        }
        var screen=Screen.FromControl(anchor).WorkingArea;
        var origin=anchor.PointToScreen(Point.Empty);
        int x=Math.Max(screen.Left+U(4),Math.Min(origin.X,screen.Right-Width-U(4)));
        // Long lists scroll on the roomier side without covering the button.
        int gap=U(5);
        int above=origin.Y-screen.Top-2*gap,below=screen.Bottom-origin.Y-anchor.Height-2*gap;
        if(Height>Math.Max(above,below))SizeTo(Width,Math.Max(above,below));
        int y=Height<=below?origin.Y+anchor.Height+gap:origin.Y-gap-Height;
        Closed+=(s,e)=>{
            Detach();
            if(!anchor.IsDisposed&&anchor.IsHandleCreated)anchor.BeginInvoke(new Action(Dispose));
            else Dispose();
        };
        anchor.Popup=this;
        Application.AddMessageFilter(this);
        try {Show(new Point(x,y));}
        finally {if(!Visible)Dispose();}
        if(!Visible)return;
        var current=Items.Cast<Row>().FirstOrDefault(r=>r.Current&&r.Enabled);
        if(current==null)return;
        if(current.Bounds.Bottom<=DisplayRectangle.Bottom)current.Select();
        else {
            // Select() alone can leave the check mark below the visible list.
            // Native navigation also scrolls and skips disabled options.
            var previous=Items.Cast<Row>().TakeWhile(r=>r!=current).LastOrDefault(r=>r.Enabled);
            previous?.Select();
            ProcessDialogKey(previous==null?Keys.Home:Keys.Down);
        }
    }
    // WinForms dismisses the popup before dispatching an outside press.
    // Consume only the press on this menu's own button in the same dispatch.
    bool IMessageFilter.PreFilterMessage(ref Message m) {
        const int WM_LBUTTONDOWN=0x201,WM_LBUTTONDBLCLK=0x203;
        if((m.Msg!=WM_LBUTTONDOWN&&m.Msg!=WM_LBUTTONDBLCLK)||
           !anchor.IsHandleCreated||m.HWnd!=anchor.Handle)return false;
        if(Visible)Close();
        return true;
    }
    void Detach() {
        if(anchor.Popup!=this)return;
        Application.RemoveMessageFilter(this);
        anchor.Popup=null;
    }
    protected override void Dispose(bool disposing) {
        if(disposing) {
            Detach();
            detail.Dispose();
        }
        base.Dispose(disposing);
    }

    sealed class Border : ToolStripProfessionalRenderer {
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Ink.Round(new Rectangle(0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1),
                (int)Math.Round(e.ToolStrip.Font.Size*.7)))
            using(var pen=new Pen(Ink.Edge,Math.Max(1,e.ToolStrip.Font.Size/12f)))g.DrawPath(pen,path);
        }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
            e.Graphics.Clear(Ink.Panel);
        }
    }
    internal sealed class Row : ToolStripMenuItem {
        internal const TextFormatFlags Wrap=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
        internal readonly string Detail;
        internal readonly bool Current;
        internal readonly Glyph Symbol;
        readonly ChoiceMenu menu;
        int U(int n)=>menu.U(n);
        internal Row(ChoiceMenu menu,string text,string reason,bool current,Glyph symbol,string description) {
            this.menu=menu;Detail=reason??description;Current=current;Symbol=symbol;
            AutoSize=false;Margin=Padding.Empty;Padding=Padding.Empty;
            Enabled=reason==null;Text=text;AccessibleName=text;
            AccessibleDescription=Detail;
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            var fg=!Enabled?Ink.Disabled:Current?Ink.Pink:Ink.Text;
            if(Enabled && (Selected||Current)) {
                var area=Rectangle.Inflate(new Rectangle(0,0,Width-1,Height-1),-U(3),-U(1));
                Ink.FillRound(g,area,U(6),Current?Ink.Tint:Ink.Field);
            }
            int x=U(10),d=U(16),line=U(32);
            if(Symbol!=Glyph.None) {
                Glyphs.Draw(g,Symbol,new Rectangle(x,(line-d)/2,d,d),fg);
                x+=d+U(7);
            }
            Ink.Label(g,Text,menu.Font,new Rectangle(x,0,Width-x-U(30),line),fg);
            if(Current&&Enabled)Glyphs.Draw(g,Glyph.Check,new Rectangle(Width-U(26),(line-d)/2,d,d),Ink.Pink);
            if(Detail!=null) {
                var rect=new Rectangle(x,U(27),Width-x-U(26),Height-U(28));
                TextRenderer.DrawText(g,Detail,menu.detail,rect,Ink.Muted,Wrap);
            }
        }
    }
}
