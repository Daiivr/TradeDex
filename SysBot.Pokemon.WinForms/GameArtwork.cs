using SysBot.Pokemon.Helpers;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static DesktopPaint;

namespace SysBot.Pokemon.WinForms;

internal static class GameArtwork
{
    // Draw at the current display scale, so the wordmark and arrow tips stay sharp.
    public static void DrawLogo(Graphics g, Rectangle bounds)
    {
        if (bounds.IsEmpty) return;
        var state = g.Save();
        float s = Math.Min(bounds.Width / 176f, bounds.Height / 101f);
        g.TranslateTransform(bounds.X + bounds.Width / 2f, bounds.Y + bounds.Height / 2f);
        g.ScaleTransform(s, s);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var primary = ThemeManager.GameAccent;
        var secondary = ThemeManager.GameDetail;
        using var top = new SolidBrush(primary);
        using var bottom = new SolidBrush(secondary);
        using var light = new SolidBrush(Color.FromArgb(249, 251, 255));
        using var shadow = new SolidBrush(Color.FromArgb(80, 0, 0, 0));

        // Two exchange arrows orbit a ball and share its horizontal seam.
        var mark = g.Save();
        g.TranslateTransform(0, -19);
        g.RotateTransform(-19);
        g.FillPie(light, -17, -17, 34, 34, 6, 168);
        g.FillPie(top, -17, -17, 34, 34, 186, 168);
        using var center = new SolidBrush(ThemeManager.CurrentColors.PanelBase);
        g.FillEllipse(center, -8, -8, 16, 16);
        g.FillEllipse(light, -4, -4, 8, 8);
        void Arrow(SolidBrush brush)
        {
            using var pen = new Pen(brush.Color, 6f) { StartCap = LineCap.Round };
            g.DrawArc(pen, -24, -24, 48, 48, 176, 144);
            g.FillPolygon(brush, new PointF[] { new(11, -12), new(21, -24), new(26, -7) });
        }
        Arrow(top);
        g.RotateTransform(180);
        Arrow(bottom);
        g.Restore(mark);
        Spark(g, -37, -32, 5, bottom);
        Spark(g, 35, -8, 4, top);
        Spark(g, 43, -17, 2, light);
        using var brand = new GraphicsPath();
        using var dex = new GraphicsPath();
        using var family = new FontFamily("Segoe UI");
        brand.AddString("Trade", family, (int)FontStyle.Bold, 36, Point.Empty, StringFormat.GenericTypographic);
        dex.AddString("Dex", family, (int)FontStyle.Bold, 36, new PointF(brand.GetBounds().Right - 1, 0), StringFormat.GenericTypographic);
        var rect = RectangleF.Union(brand.GetBounds(), dex.GetBounds());
        g.TranslateTransform(-rect.Width / 2 - rect.Left + 2, 14 - rect.Top);
        g.ScaleTransform(158f / rect.Width, 1);
        using var slant = new Matrix(1, 0, -.14f, 1, 2, 0);
        brand.Transform(slant);
        dex.Transform(slant);
        g.TranslateTransform(0, 2);
        g.FillPath(shadow, brand);
        g.FillPath(shadow, dex);
        g.TranslateTransform(0, -2);
        g.FillPath(light, brand);
        g.FillPath(top, dex);
        g.Restore(state);
    }

    private static void Spark(Graphics g, float x, float y, float r, Brush ink)
    {
        float t = r * .27f;
        g.FillPolygon(ink, new PointF[] { new(x, y-r), new(x+t, y-t), new(x+r, y), new(x+t, y+t),
            new(x, y+r), new(x-t,y+t), new(x-r, y), new(x-t,y-t) });
    }

    public static void DrawSelection(Graphics g, Rectangle box, bool hover)
    {
        var p = ThemeManager.CurrentColors;
        var game = Main.Config.Mode;
        var a = ThemeManager.GameAccent;
        var b = ThemeManager.GameDetail;
        var tint = game == ProgramMode.SWSH ? ThemeManager.Blend(p.Hover,b,hover ? .22f : .1f) : ThemeManager.Blend(p.PanelBase, a, hover ? .25f : .16f);
        using var ink = new SolidBrush(b);
        using var shade = new SolidBrush(tint);
        using var line = new Pen(Color.FromArgb(145, a), 1.25f);
        int w = box.Right, h = box.Bottom;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        switch (game)
        {
            case ProgramMode.SWSH:
                g.FillPolygon(ink, new Point[] { new(10,1), new(w,1), new(w-12,h), new(0,h) });
                g.FillPolygon(shade, new Point[] { new(11,1), new(w-6,1), new(w-18,h), new(0,h) });
                break;
            case ProgramMode.PLZA:
                g.FillPolygon(shade, new Point[] { new(9,1), new(w,1), new(w-9,h), new(0,h) });
                for (int i=0; i<3; i++)
                {
                    int x = w - Px(8 + 5*i);
                    g.FillPolygon(ink, new Point[] {new(x,h-Px(9)),new(x+3,h-Px(9)),new(x-1,h),new(x-4,h)});
                }
                break;
            case ProgramMode.LA:
                g.FillPolygon(shade, new Point[] {new(1,4),new(w-6,1),new(w,6),new(w-4,h-3),new(2,h)});
                g.FillRectangle(ink, Px(3), Px(5), Px(4), h - Px(8));
                break;
            case ProgramMode.BDSP:
                DesktopPaint.Surface(g, box, 11, tint, a, 2);
                g.DrawLine(line, Px(14), Px(5), w - Px(14), Px(5));
                break;
            case ProgramMode.LGPE:
                DesktopPaint.Surface(g, box, h / 2, tint, tint);
                g.FillEllipse(ink, Px(5), h / 2 - Px(3), Px(6), Px(6));
                break;
            default:
                DesktopPaint.Surface(g, box, 6, tint, tint);
                g.FillPolygon(ink, new Point[] {new(0,h/2-Px(7)),new(Px(8),h/2),new(0,h/2+Px(7))});
                break;
        }
    }

    // Logical 200-unit canvas. Each game has its own frame for the partner art.
    public static void DrawPartner(Graphics g, Rectangle box, Image starter)
    {
        var before = g.Save();
        g.TranslateTransform(box.X + box.Width / 2f, box.Y + box.Height / 2f);
        g.ScaleTransform(box.Width / 200f, box.Height / 200f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        var a = ThemeManager.GameAccent;
        var b = ThemeManager.GameDetail;
        var ground = ThemeManager.CurrentColors.PanelBase;
        using var tint = new SolidBrush(ThemeManager.Blend(ground, a, .085f));
        using var line = new Pen(ThemeManager.Blend(ground, a, .39f), 1.15f);
        using var marks = new Pen(b, 2);
        using var detail = new SolidBrush(b);
        using var accent = new SolidBrush(a);
        using var dust = new SolidBrush(Color.FromArgb(72, a));
        var art = new Rectangle(-96, -96, 192, 192);
        switch (Main.Config.Mode)
        {
            case ProgramMode.SWSH:
                // Racing stripes and the white-ringed circular league badge.
                for (int i = 0; i < 6; i++)
                {
                    int x = -92 + i * 32;
                    using var stripe = new SolidBrush(Color.FromArgb(26,b));
                    g.FillPolygon(stripe, new Point[] { new(x-12,65), new(x+39,-65), new(x+57,-65), new(x+6,65) });
                }
                using (var ink = new SolidBrush(ground))
                    g.FillEllipse(ink, -75, -75, 150, 150);
                using (var ring = new Pen(Color.FromArgb(115, Color.White), 4))
                    g.DrawEllipse(ring, -72, -72, 144, 144);
                g.DrawArc(marks, -80, -80, 160, 160, 105, 87);
                for (int i=0; i<3; i++)
                {
                    int x = 46+i*10;
                    g.FillPolygon(i == 2 ? accent : detail, new Point[] {new(x,68),new(x+15,43),new(x+22,43),new(x+7,68)});
                }
                break;
            case ProgramMode.BDSP:
                // Pokétch casing with a recessed screen, a side rocker and speaker vents.
                using (var housing = new SolidBrush(ThemeManager.Blend(ground,b,.42f)))
                    g.FillRoundedRectangle(housing, new Rectangle(-81,-84,158,168), new Size(48,48));
                g.FillRoundedRectangle(detail, new Rectangle(77,-38,10,31), new Size(8,8));
                g.FillRoundedRectangle(detail, new Rectangle(77,3,10,31), new Size(8,8));
                g.FillRoundedRectangle(tint, new Rectangle(-72,-69,140,135), new Size(28,28));
                g.DrawRoundedRectangle(line, new Rectangle(-72,-69,140,135), new Size(28,28));
                using (var cut = new SolidBrush(ground))
                    for (int i=-2; i<=2; i++)
                        g.FillRoundedRectangle(cut,new Rectangle(i*9-3,70,4,9),new Size(4,4));
                art = new Rectangle(-75,-80,146,146);
                Spark(g, -74, -66, 11, accent);
                Spark(g, -55, -81, 5, detail);
                break;
            case ProgramMode.LA:
                // Imperfect brush rings and a red seal for the field journal.
                g.FillEllipse(tint, -76, -82, 152, 164);
                for (int i=0; i<6; i++)
                    g.DrawArc(line, -82+i, -82+i/2, 162-i/2, 163-i, -80+14*i, 321-9*i);
                g.FillRectangle(detail, 48, 42, 29, 40);
                using (var edge = new Pen(ground,2))
                {
                    g.DrawRectangle(edge, 51, 45, 23, 34);
                    g.DrawPolygon(edge, new Point[]{new(62,49),new(71,62),new(62,75),new(54,62)});
                }
                Spark(g,62,62,5,accent);
                art = new Rectangle(-93,-94,178,178);
                break;
            case ProgramMode.LGPE:
                // A trail of paw prints around the partner.
                g.FillEllipse(tint,-77,-77,154,154);
                g.DrawArc(line,-84,-84,168,168,28,215);
                void Paw(int x, int y, float tilt)
                {
                    var local = g.Save();
                    g.TranslateTransform(x,y);
                    g.RotateTransform(tilt);
                    g.FillEllipse(detail,-8,-3,16,12);
                    for(int i=-1;i<=1;i++)
                        g.FillEllipse(detail, i*8-3,-15+Math.Abs(i)*4,6,8);
                    g.Restore(local);
                }
                Paw(70,-48,28);
                Paw(49,-77,-14);
                Paw(-70,58,-23);
                break;
            case ProgramMode.PLZA:
                // Staggered hexagons and a broken neon outline.
                for (int i=0; i<3; i++)
                {
                    int r = 88-13*i;
                    var hex = new Point[] {new(-r,0),new(-r/2,-r+10),new(r/2,-r+10),new(r,0),new(r/2,r-10),new(-r/2,r-10)};
                    if (i==1)g.FillPolygon(tint,hex);
                    g.DrawPolygon(line,hex);
                }
                g.DrawLines(marks, new Point[] { new(72,28),new(44,78),new(12,78) });
                g.DrawLines(marks, new Point[] { new(-82,-9),new(-44,-78),new(-24,-78) });
                for (int i=0; i<4; i++)g.FillRectangle(i==2?detail:dust, 52+i*9, -50+i*7, 6, 6);
                break;
            default:
                // Poké Portal globe, meridians and pinpoint stars.
                g.FillEllipse(tint,-83,-83,166,166);
                g.DrawEllipse(line,-83,-83,166,166);
                g.DrawEllipse(line,-58,-83,116,166);
                g.DrawEllipse(line,-83,-45,166,90);
                g.DrawLine(line,-83,0,83,0);
                g.DrawLine(line,0,-83,0,83);
                g.DrawArc(marks,-90,-90,180,180,100,36);
                Spark(g,-62,-64,10,detail);
                Spark(g,-50,-76,4,accent);
                Spark(g,82,26,8,detail);
                break;
        }
        g.DrawImage(starter, art);
        g.Restore(before);
    }

    // Place the seam beyond both localized title lines. The artwork can use
    // a wider crop on a maximized window without covering the caption buttons.
    public static void DrawScene(Graphics g, Image scene, int w, int h, int titleEnd)
    {
        var mode = Main.Config.Mode;
        var ground = ThemeManager.CurrentColors.PanelBase;
        var a = ThemeManager.GameAccent;
        var b = ThemeManager.GameDetail;
        var state = g.Save();
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int seam = Math.Clamp(titleEnd + Px(44), w * 32 / 100, w * 57 / 100);
        int left = Math.Max(seam - Px(92), w - Px(mode == ProgramMode.SV ? 730 : 960));
        int width = w - left;
        if (width < 3) { g.Restore(state); return; }
        int height = Math.Max(h, width * scene.Height / scene.Width);
        int crop = mode switch { ProgramMode.SV => 55, ProgramMode.SWSH => 41, ProgramMode.BDSP => 42, _ => 48 };
        g.DrawImage(scene, left, (h-height) * crop / 100, width, height);
        var frame = new Rectangle(left-1, -2, width+2, h+4);
        using var fade = new LinearGradientBrush(frame, ground, ground, 0f);
        bool sharp = mode == ProgramMode.SWSH;
        fade.InterpolationColors = new ColorBlend
        {
            Positions = new[] { 0f, .13f, .36f, .56f, .80f, 1f },
            Colors = new[] { ground, Color.FromArgb(sharp ? 95 : 240, ground), Color.FromArgb(42, ground),
                Color.FromArgb(7, ground), Color.FromArgb(188, ground), ground }
        };
        g.FillRectangle(fade, frame);
        using var wash = new SolidBrush(ground);
        using var front = new SolidBrush(a);
        using var detail = new SolidBrush(b);
        using var hair = new Pen(Color.FromArgb(62,a), Math.Max(1,Px(1)));
        int x = left + Px(90);
        int step = Px(7);
        switch (mode)
        {
            case ProgramMode.SWSH:
                int slash = h / 3;
                g.FillPolygon(wash, new Point[] { new(left-1,-2),new(x+slash+1,-2),new(x-1,h+2),new(left-1,h+2) });
                void Band(Brush brush, int offset, int thickness)
                {
                    int end=x+Px(offset);
                    g.FillPolygon(brush, new Point[] { new(end+slash,0),new(end+slash+Px(thickness),0),
                        new(end+Px(thickness),h),new(end,h) });
                }
                Band(detail,-1,5);
                Band(front,-8,3);
                for (int y=0; y<h; y+=step)
                {
                    int end=x+(h-y)/3-Px(15);
                    for (int i=0;i<9;i++)
                    {
                        float size = Px(3) * (10-i)/10f;
                        using var dot = new SolidBrush(Color.FromArgb(54-i*5,a));
                        g.FillEllipse(dot,end-step*i,y,size,size);
                    }
                }
                break;
            case ProgramMode.BDSP:
                for (int k = -1; k < 3; k++)
                {
                    int cy=h/2 + k*Px(46);
                    int r=Px(22);
                    g.DrawPolygon(hair,new Point[]{new(x-r,cy),new(x,cy-r),new(x+r,cy),new(x,cy+r)});
                    g.DrawPolygon(hair,new Point[]{new(x,cy+r),new(x+r,cy),new(x+2*r,cy+r),new(x+r,cy+2*r)});
                }
                Spark(g,x,h/2,Px(8),front);
                Spark(g,x+Px(27),h/2+Px(23),Px(5),detail);
                break;
            case ProgramMode.LA:
                using (var paper = new SolidBrush(Color.FromArgb(104,ground)))
                {
                    for (int i=0;i<9;i++)
                    {
                        int top=x+Px(i*6), len=h*(8-i%3)/7;
                        g.FillPolygon(paper,new Point[]{new(top,0),new(top+Px(5),0),new(top-Px(36),len)});
                    }
                }
                using (var sun = new SolidBrush(Color.FromArgb(137,b)))
                    g.FillEllipse(sun,x-Px(6),h/2-Px(18),Px(36),Px(36));
                for(int i=0;i<3;i++)
                    g.DrawArc(hair,x-Px(12+i), h/2-Px(24+i),Px(48+2*i),Px(48+2*i),-30+i*20,260);
                break;
            case ProgramMode.LGPE:
                for(int i=0;i<3;i++)
                {
                    int r=Px(62+i*10);
                    g.DrawArc(hair,x-Px(60)-r,h/2-r,2*r,2*r,-72,144);
                }
                Spark(g,x+Px(23),h/2-Px(14),Px(7),detail);
                Spark(g,x+Px(12),h/2+Px(7),Px(4),front);
                break;
            case ProgramMode.PLZA:
                int sizeX=Px(19), sizeY=Px(16);
                for (int i=0;i<3;i++)
                    for (int j=-2;j<3;j++)
                    {
                        int cx=x+i*sizeX*3/2, cy=h/2 + j*sizeY*2+(i%2)*sizeY;
                        var hex=new Point[]{new(cx-sizeX,cy),new(cx-sizeX/2,cy-sizeY),new(cx+sizeX/2,cy-sizeY),
                            new(cx+sizeX,cy),new(cx+sizeX/2,cy+sizeY),new(cx-sizeX/2,cy+sizeY)};
                        if (i==1 && j==0)
                        {
                            using var cell = new SolidBrush(Color.FromArgb(55,b));
                            g.FillPolygon(cell,hex);
                        }
                        g.DrawPolygon(hair,hex);
                    }
                break;
            default:
                int radius=Px(90);
                for(int i=0;i<3;i++)
                {
                    int rx=radius-i*Px(15);
                    g.DrawArc(hair,x-Px(67)-rx,h/2-radius,2*rx,2*radius,-72,144);
                }
                Spark(g,x+Px(19),h/2-Px(27),Px(8),detail);
                Spark(g,x+Px(2),h/2+Px(22),Px(5),front);
                break;
        }
        g.Restore(state);
    }

    public static void Decoration(Graphics g, int width, int height)
    {
        var detail = ThemeManager.GameDetail;
        var accent = ThemeManager.GameAccent;
        int x = width - Px(27), y = height - Px(18);
        using var ink = new SolidBrush(detail);
        using var mint = new SolidBrush(accent);
        using var outline = new Pen(detail, Px(2));
        using var trace = new Pen(Color.FromArgb(104, accent), 1.5f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        switch (Main.Config.Mode)
        {
            case ProgramMode.LGPE:
                for (int i=0; i<4; i++)
                {
                    int r = Px(5 + 2*i);
                    g.DrawEllipse(trace, x - i*Px(24)-r, y-r, 2*r, 2*r);
                }
                Spark(g, x-Px(14), y-Px(9), Px(6), ink);
                break;
            case ProgramMode.BDSP:
                for (int i=0; i<3; i++)
                {
                    int d = Px(i==1 ? 9 : 6);
                    g.DrawPolygon(i==1 ? outline : trace, new Point[] {new(x-d,y),new(x,y-d),new(x+d,y),new(x,y+d)});
                    x -= Px(20);
                }
                break;
            case ProgramMode.LA:
                g.FillRectangle(ink, x - Px(24), y - Px(13), Px(37), Px(25));
                using (var frame = new Pen(Color.FromArgb(210, 255, 236, 188)))
                    g.DrawRectangle(frame, x - Px(21), y - Px(10), Px(31), Px(19));
                Spark(g, x-Px(5), y, Px(8), mint);
                break;
            case ProgramMode.SWSH:
            case ProgramMode.PLZA:
                using (var slash = new Pen(detail, Px(6)))
                    for (int i=0; i<3; i++)
                        g.DrawLine(slash, x-i*Px(12), height, x-i*Px(12)+Px(9), height-Px(17));
                break;
            default:
                for (int i=0; i<3; i++) Spark(g, x - i * Px(19), y, Px(i==1 ? 9 : 4), i==1 ? ink : mint);
                break;
        }
    }
}
