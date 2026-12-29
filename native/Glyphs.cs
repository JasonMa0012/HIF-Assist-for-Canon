using System;
using System.Drawing;
using System.Drawing.Drawing2D;

internal enum Glyph {
    None, Photo, Folder, Help, Reset, Close, Plus, Export, Camera, Sliders,
    Before, Compare, After, Expand, Collapse, Pause, Play, Stop, Language, Theme,
    Chevron, Check, Settings, Info, File, Cpu, Gpu, Warn, Curve, Screen, Sun, Moon, Drag
}

internal static class Glyphs {
    // All geometry uses a 24-unit square. Leave the caller's clip, DPI transform
    // and rendering modes intact, including when drawing a disabled menu row.
    internal static void Draw(Graphics g, Glyph glyph, Rectangle bounds, Color color) {
        int size=Math.Min(bounds.Width,bounds.Height);
        if(glyph==Glyph.None || size<=0)return;
        if(glyph==Glyph.Theme)glyph=Ink.light?Glyph.Sun:Glyph.Moon;
        var state=g.Save();
        try {
            g.TranslateTransform(bounds.X+(bounds.Width-size)/2f,bounds.Y+(bounds.Height-size)/2f);
            g.ScaleTransform(size/24f,size/24f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            float weight=size<18?2.05f:1.85f;
            using(var pen=new Pen(color,weight){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round})
            using(var brush=new SolidBrush(color)) {
                void Line(float x1,float y1,float x2,float y2)=>g.DrawLine(pen,x1,y1,x2,y2);
                void Path(params float[] coords) {
                    var points=new PointF[coords.Length/2];
                    for(int i=0;i<points.Length;i++)points[i]=new PointF(coords[i*2],coords[i*2+1]);
                    g.DrawLines(pen,points);
                }
                void Box(int x,int y,int w,int h,int radius=2) {
                    using(var rect=Ink.Round(new Rectangle(x,y,w,h),radius))g.DrawPath(pen,rect);
                }
                void Ring(float x,float y,float r)=>g.DrawEllipse(pen,x-r,y-r,r*2,r*2);
                void Dot(float x,float y)=>g.FillEllipse(brush,x-1.25f,y-1.25f,2.5f,2.5f);
                switch(glyph) {
                    case Glyph.Photo:
                        Box(3,3,18,18,3);
                        Ring(8.5f,8.5f,1.5f);
                        Path(4,19,9,14,11,16,16,11,21,16);
                        break;
                    case Glyph.Folder:
                        Path(2,8,2,6,4,4,9,4,12,7,20,7,22,9,22,18,20,20,4,20,2,18,2,8);
                        Line(2,10,22,10);
                        break;
                    case Glyph.Help:
                        Ring(12,12,9.5f);
                        g.DrawBezier(pen,9,9,9.2f,5.1f,15,5.5f,15,9);
                        g.DrawBezier(pen,15,9,15,11.7f,12,11.1f,12,14);
                        Dot(12,17.5f);
                        break;
                    case Glyph.Reset:
                        g.DrawArc(pen,3.5f,3.5f,17,17,200,295);
                        Path(3.5f,4,3.5f,9.5f,9,9.5f);
                        break;
                    case Glyph.Close:
                        Line(5.5f,5.5f,18.5f,18.5f);Line(5.5f,18.5f,18.5f,5.5f);
                        break;
                    case Glyph.Plus:
                        Line(4,12,20,12);Line(12,4,12,20);
                        break;
                    case Glyph.Export:
                        Path(7,8,12,3,17,8);Line(12,3,12,15);
                        Path(3,14,3,19,4.5f,20.5f,19.5f,20.5f,21,19,21,14);
                        break;
                    case Glyph.Camera:
                        Path(2,10,2,8,4,6,7,6,9,3,15,3,17,6,20,6,22,8,22,18,20,20,4,20,2,18,2,10);
                        Ring(12,12.75f,4);
                        break;
                    case Glyph.Sliders:
                        for(int y=5;y<=19;y+=7) {
                            int x=y==5?8:y==12?16:10;
                            Line(3,y,x-2.5f,y);Ring(x,y,2.5f);Line(x+2.5f,y,21,y);
                        }
                        break;
                    case Glyph.Before:
                    case Glyph.After:
                        Box(3,4,18,16);
                        g.FillRectangle(brush,glyph==Glyph.Before?6:13,7,5,10);
                        break;
                    case Glyph.Compare:
                        Line(12,2.5f,12,21.5f);
                        Path(6,8,2,12,6,16);Line(2,12,8.5f,12);
                        Path(18,8,22,12,18,16);Line(22,12,15.5f,12);
                        break;
                    case Glyph.Drag:
                        pen.Width=2.5f;
                        Path(8.5f,6.5f,3,12,8.5f,17.5f);
                        Path(15.5f,6.5f,21,12,15.5f,17.5f);
                        break;
                    case Glyph.Expand:
                        Path(9,3,3,3,3,9);Path(15,3,21,3,21,9);
                        Path(9,21,3,21,3,15);Path(15,21,21,21,21,15);
                        break;
                    case Glyph.Collapse:
                        Path(3,9,9,9,9,3);Path(21,9,15,9,15,3);
                        Path(3,15,9,15,9,21);Path(21,15,15,15,15,21);
                        break;
                    case Glyph.Pause:
                        pen.Width=3;Line(8,5,8,19);Line(16,5,16,19);
                        break;
                    case Glyph.Play:
                        Path(6,4,20,12,6,20,6,4);
                        break;
                    case Glyph.Stop:
                        Box(5,5,14,14);
                        break;
                    case Glyph.Language:
                        // A / 文 as strokes so the icon also works without CJK fonts.
                        Path(1.5f,14,6,2.5f,10.5f,14);Line(3.2f,10,8.8f,10);
                        Line(16.5f,6,16.5f,9);Line(11.5f,9,22.5f,9);
                        g.DrawBezier(pen,20,9,19,15,16,19,11.5f,21.5f);
                        g.DrawBezier(pen,13,12.5f,14.5f,17,18.5f,20,22,21.5f);
                        break;
                    case Glyph.Sun:
                        Ring(12,12,5);
                        for(int i=0;i<8;i++) {
                            float x=(float)Math.Cos(i*Math.PI/4),y=(float)Math.Sin(i*Math.PI/4);
                            Line(12+8*x,12+8*y,12+10.5f*x,12+10.5f*y);
                        }
                        break;
                    case Glyph.Moon:
                        using(var moon=new GraphicsPath()) {
                            moon.AddBezier(11,2.5f,6,3,2.5f,7,2.5f,12);
                            moon.AddBezier(2.5f,12,2.5f,17.25f,6.75f,21.5f,12,21.5f);
                            moon.AddBezier(12,21.5f,17,21.5f,21,18,21.5f,13);
                            moon.AddBezier(21.5f,13,14.5f,15.5f,8.5f,9.5f,11,2.5f);
                            moon.CloseFigure();
                            g.DrawPath(pen,moon);
                        }
                        break;
                    case Glyph.Chevron:
                        pen.Width=2;Path(5.5f,9,12,15.5f,18.5f,9);
                        break;
                    case Glyph.Check:
                        pen.Width=2.2f;Path(4,12,9.5f,17.5f,20,6.5f);
                        break;
                    case Glyph.Settings:
                        Ring(12,12,3.25f);
                        Path(10,2,14,2,15,5,18,5,20.5f,9,18.5f,12,20.5f,15,18,19,15,19,
                             14,22,10,22,9,19,6,19,3.5f,15,5.5f,12,3.5f,9,6,5,9,5,10,2);
                        break;
                    case Glyph.Info:
                        Ring(12,12,9.5f);Dot(12,7.5f);Line(12,11.5f,12,17);
                        break;
                    case Glyph.File:
                        Path(5,4,7,2,13,2,19,8,19,20,17,22,7,22,5,20,5,4);
                        Path(13,2,13,8,19,8);Line(9,13,15,13);Line(9,17,13,17);
                        break;
                    case Glyph.Cpu:
                        Box(5,5,14,14);Box(9,9,6,6,1);
                        for(int i=8;i<=16;i+=4) {
                            Line(i,2,i,5);Line(i,19,i,22);Line(2,i,5,i);Line(19,i,22,i);
                        }
                        break;
                    case Glyph.Gpu:
                        Box(2,5,20,13);Ring(9,11.5f,3.25f);
                        Line(16,10,18,10);Line(16,13,18,13);
                        Path(6,18,6,21,14,21,14,18);
                        break;
                    case Glyph.Warn:
                        Path(12,3,22,21,2,21,12,3);Line(12,10,12,14);Dot(12,17.5f);
                        break;
                    case Glyph.Curve:
                        Path(3,3,3,21,21,21);
                        g.DrawBezier(pen,6.5f,17,16,17,10,5,21,5);
                        break;
                    case Glyph.Screen:
                        Box(2,4,20,13);Line(12,17,12,21);Line(8,21,16,21);
                        break;
                }
            }
        } finally {g.Restore(state);}
    }
}
