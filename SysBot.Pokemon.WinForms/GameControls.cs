using SysBot.Pokemon;
using SysBot.Pokemon.WinForms;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

// The same profile is used by buttons, input fields, menus and the console list.
// Keep paint geometry local to the control so native tab order and hit targets survive.
internal static partial class DesktopPaint
{
    private enum Shape { Command, Entry, Panel, Chip }
    private static ProgramMode Mode => Main.Config.Mode;

    private static GraphicsPath Profile(Rectangle rect, Shape kind)
    {
        int x = rect.Left, y = rect.Top, r = rect.Right, b = rect.Bottom;
        int cut = Math.Min(Math.Min(rect.Width, rect.Height) / 3, Px(kind switch {
            Shape.Panel => 13, Shape.Chip => 5, Shape.Entry when rect.Width == rect.Height => 4, Shape.Entry => 7, _ => 10 }));
        var path = new GraphicsPath();
        switch (Mode)
        {
            case ProgramMode.SWSH:
                if (kind == Shape.Panel)
                    path.AddPolygon(new Point[] { new(x+cut,y),new(r,y),new(r,b-cut),new(r-cut,b),new(x,b),new(x,y+cut) });
                else
                    path.AddPolygon(new Point[] { new(x+cut,y),new(r,y),new(r-cut,b),new(x,b) });
                break;
            case ProgramMode.PLZA:
                int c = cut / 2;
                path.AddPolygon(new Point[] { new(x+cut,y),new(r-c,y),new(r,y+c),new(r,b-cut),new(r-cut,b),new(x+c,b),new(x,b-c),new(x,y+cut) });
                break;
            case ProgramMode.LA:
                int d = Math.Min(cut, Px(4));
                path.AddPolygon(new Point[] { new(x,y+d),new(x+d,y),new(r-d,y),new(r,y+d),
                    new(r,b-d),new(r-d,b),new(x+d,b),new(x,b-d) });
                break;
            default:
                path.Dispose();
                int radius = Mode switch
                {
                    ProgramMode.LGPE => kind == Shape.Panel ? Px(20) : rect.Height/2,
                    ProgramMode.BDSP => Px(kind == Shape.Chip ? 5 : kind == Shape.Entry ? 10 : 13),
                    _ => Px(kind == Shape.Panel ? 10 : kind == Shape.Chip ? 4 : 6)
                };
                return Round(rect, radius);
        }
        return path;
    }

    private static void Face(Graphics g, GraphicsPath path, Color fill, Color edge, bool focused = false)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var ink = new SolidBrush(fill);
        using var pen = new Pen(edge, focused ? Px(2) : 1f);
        g.FillPath(ink, path);
        g.DrawPath(pen, path);
    }

    internal static void PanelSurface(Graphics g, Rectangle rect, Color fill, Color edge, bool decorate = true)
    {
        if (rect.Width < 3 || rect.Height < 3) return;
        using var path = Profile(rect, Shape.Panel);
        Face(g, path, fill, edge);
        if (!decorate || rect.Width < Px(128) || rect.Height < Px(42)) return;
        int x = rect.Right, y = rect.Top;
        using var pen = new Pen(Color.FromArgb(172, ThemeManager.GameDetail), Px(2));
        switch (Mode)
        {
            case ProgramMode.SWSH:
                for (int i = 0; i < 3; i++, x -= Px(6))
                    g.DrawLine(pen, x-Px(5), y+Px(2), x-Px(8), y+Px(9));
                break;
            case ProgramMode.PLZA:
                g.DrawLine(pen, x-Px(35),y+Px(1), x-Px(8),y+Px(1));
                g.DrawLine(pen, x-Px(8),y+Px(1), x-Px(1),y+Px(8));
                break;
            case ProgramMode.LA:
                g.DrawRectangle(pen, x-Px(13),y+Px(5),Px(7),Px(7));
                break;
            case ProgramMode.BDSP:
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawLine(pen, x-Px(32),y+Px(4), x-Px(17),y+Px(4));
                break;
            case ProgramMode.LGPE:
                g.DrawArc(pen, x-Px(33), y+Px(5), Px(27), Px(27), 286, 52);
                break;
            default:
                g.DrawLine(pen,x-Px(28),y+Px(1),x-Px(13),y+Px(1));
                break;
        }
    }

    internal static void Chip(Graphics g, Rectangle rect, Color fill)
    {
        if (rect.Width < 3 || rect.Height < 3) return;
        using var path = Profile(rect, Shape.Chip);
        Face(g, path, fill, fill);
    }

    internal static void ButtonSurface(Graphics g, Rectangle rect, Color fill, Color edge, bool primary, bool quiet, bool focused, bool enabled)
    {
        if (rect.Width < 3 || rect.Height < 3) return;
        using var path = Profile(rect, Shape.Command);
        var p = ThemeManager.CurrentColors;
        var a = p.Accent;
        var detail = ThemeManager.GameDetail;
        bool active = enabled && primary;
        if (!active && !focused && enabled)
        {
            fill = ThemeManager.Blend(fill, p.Hover, quiet ? .22f : .34f);
            edge = ThemeManager.Blend(quiet ? p.Shadow : edge, p.Muted, quiet ? .015f : .16f);
        }
        Face(g, path, fill, edge, focused);
        if (rect.Width < Px(57) || rect.Height < Px(20)) return;
        int x = rect.Left, y = rect.Top, r = rect.Right, b = rect.Bottom;
        using var marker = new SolidBrush(enabled ? Color.FromArgb(quiet ? 88 : active || focused ? 255 : 170, detail) : p.Shadow);
        using var line = new Pen(active ? Color.FromArgb(100, p.Background) :
            Color.FromArgb(!enabled ? 52 : quiet ? 65 : 112, a), Math.Max(1, Px(1)));
        var state = g.Save();
        g.SetClip(path, CombineMode.Intersect);
        switch (Mode)
        {
            case ProgramMode.SWSH:
                int slant = Math.Min(Px(10), rect.Height/3);
                int stripe = Px(quiet ? 2 : active ? 5 : 3);
                g.FillPolygon(marker, new Point[] { new(r-stripe,y),new(r,y),new(r-slant,b),new(r-slant-stripe,b) });
                if (active)
                {
                    using var cut = new Pen(p.Background, Px(2));
                    g.DrawLine(cut, r-stripe-Px(2),y,r-slant-stripe-Px(2),b);
                }
                break;
            case ProgramMode.PLZA:
                for (int i = 0; i < 2; i++, r -= Px(5))
                    g.FillPolygon(marker, new Point[] { new(r-Px(11),b-Px(8)),new(r-Px(8),b-Px(8)),new(r-Px(12),b),new(r-Px(15),b) });
                if (active) g.DrawLine(line,x+Px(11),y+Px(3),x+Px(29),y+Px(3));
                break;
            case ProgramMode.LA:
                g.FillRectangle(marker, x+Px(3),y+Px(4),Px(3),rect.Height-Px(8));
                g.DrawLine(line,x+Px(10),b-Px(3),r-Px(5),b-Px(4));
                break;
            case ProgramMode.BDSP:
                line.StartCap = line.EndCap = LineCap.Round;
                g.DrawLine(line,x+Px(11),y+Px(4),r-Px(11),y+Px(4));
                if (active || focused) g.FillEllipse(marker,r-Px(11), y+rect.Height/2-Px(2),Px(4),Px(4));
                break;
            case ProgramMode.LGPE:
                line.Width = Px(2);
                g.DrawArc(line, x+Px(5),y+Px(5),rect.Height-Px(10),rect.Height-Px(10),198,53);
                if (active) g.FillEllipse(marker, r-Px(14),y+rect.Height/2-Px(3),Px(6),Px(6));
                break;
            default:
                int mid = y+rect.Height/2;
                if (active)
                    g.FillPolygon(marker, new Point[] { new(x,mid-Px(7)),new(x+Px(8),mid),new(x,mid+Px(7)) });
                else
                    g.DrawLine(line, x+Px(8),b-Px(3),x+Px(23),b-Px(3));
                break;
        }
        g.Restore(state);
    }

    internal static void EntrySurface(Graphics g, Rectangle rect, Color fill, bool focus, bool hover)
    {
        if (rect.Width < 3 || rect.Height < 3) return;
        using var shape = Profile(rect, Shape.Entry);
        Face(g, shape, fill, EntryBorder(focus, hover), focus);
    }

    internal enum FieldButtons { None, Dropdown, Stepper }

    private static Rectangle FieldBounds(Size size) => new(1, 1, size.Width - 3, size.Height - 3);
    private static int Slant(Rectangle rect) => Mode == ProgramMode.SWSH ? Math.Min(Px(7), Math.Min(rect.Width,rect.Height)/3) : 0;
    private static int SegmentWidth => Px(23);
    private static int StepperWidth => Px(28);
    internal static int FieldButtonInset => SegmentWidth + Px(Mode == ProgramMode.SWSH ? 7 : 3);

    private static float StepperDividerX(Rectangle bounds, float y) =>
        bounds.Right - StepperWidth - Slant(bounds) * (y - bounds.Top) / bounds.Height;

    internal static Rectangle NumberBounds(Size size, int height)
    {
        var rect = FieldBounds(size);
        int inset = Math.Max(Px(6), Slant(rect) + Px(1));
        // A parallelogram loses equal space at opposite ends. The midpoint
        // of the remaining text area stays fixed when the mode changes.
        int width = Math.Max(0, rect.Width - StepperWidth - 2 * inset);
        return new Rectangle(rect.Left + inset, Math.Max(0, (size.Height - height) / 2), width, height);
    }

    // Use the painted outline and the same sloping divider for the hit test.
    internal static int StepAt(Size size, Point pt)
    {
        var bounds = FieldBounds(size);
        if (bounds.Height < 4 || !bounds.Contains(pt) || pt.X < StepperDividerX(bounds, pt.Y)) return 0;
        using var outline = Profile(bounds, Shape.Entry);
        if (!outline.IsVisible(pt)) return 0;
        return pt.Y < bounds.Top + bounds.Height / 2f ? 1 : -1;
    }

    internal static void Field(Graphics g, System.Windows.Forms.Control control, bool focus, bool hover,
        FieldButtons buttons = FieldButtons.None, int hotStep = 0, bool expanded = false, bool pressed = false)
    {
        var p = ThemeManager.CurrentColors;
        // WM_PRINT can share a DC with the whole form. Limit the fill to the field.
        using var canvas = new SolidBrush(control.Parent?.BackColor ?? p.PanelBase);
        g.FillRectangle(canvas, control.ClientRectangle);
        var rect = FieldBounds(control.ClientSize);
        if (buttons == FieldButtons.None || rect.Width < FieldButtonInset + 2 || rect.Height < 8)
        {
            EntrySurface(g, rect, control.BackColor, focus, hover);
            return;
        }

        bool stepper = buttons == FieldButtons.Stepper;
        var ink = !control.Enabled ? p.Muted : stepper && ThemeManager.CurrentThemeName != "Game" ? p.Accent : Mode switch
        {
            ProgramMode.SWSH when !stepper => Color.FromArgb(255, 105, 139),
            ProgramMode.BDSP or ProgramMode.PLZA => ThemeManager.GameDetail,
            _ => p.Accent
        };
        var edge = EntryBorder(focus, hover);
        int middle = rect.Top + (rect.Height + 1) / 2;
        int divider = rect.Right - (stepper ? StepperWidth : SegmentWidth);
        int cut = Slant(rect);
        using var outline = Profile(rect, Shape.Entry);
        using var surface = new SolidBrush(control.BackColor);
        using var key = new SolidBrush(ThemeManager.Blend(p.Hover, ink, .055f));
        using var selected = new SolidBrush(pressed ? ink : ThemeManager.Blend(p.Hover, ink, .25f));
        using var join = new Pen(ThemeManager.Blend(p.Hover, edge, .55f), Math.Max(1, Px(1)));
        using var border = new Pen(edge, focus ? Px(2) : 1f);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Both arrows occupy one continuous cap. Only its interior is divided.
        // Painting through the field's path keeps curved and angled edges identical.
        g.FillPath(stepper || !hover && !expanded ? key : selected, outline);
        if (stepper && hotStep != 0)
        {
            var previous = g.Save();
            int top = hotStep > 0 ? 0 : middle;
            g.SetClip(new Rectangle(0, top, control.Width, hotStep > 0 ? middle : control.Height), CombineMode.Intersect);
            g.FillPath(selected, outline);
            g.Restore(previous);
        }
        var state = g.Save();
        using (var body = new GraphicsPath())
        {
            body.AddPolygon(new Point[] { new(0,0),new(divider,rect.Top),new(divider-cut,rect.Bottom),new(0,control.Height) });
            g.SetClip(body, CombineMode.Intersect);
            g.FillPath(surface, outline);
        }
        g.Restore(state);
        g.DrawLine(join, divider, rect.Top, divider-cut, rect.Bottom);
        if (stepper)
        {
            float start = StepperDividerX(rect, middle);
            g.DrawLine(join, start, middle, start + StepperWidth, middle);
        }
        g.DrawPath(border, outline);

        if (stepper)
            StepperArrows(g, rect, ink, hotStep, pressed);
        else
            Caret(g, rect.Right - (SegmentWidth + cut) / 2, middle, ink, expanded, 5);
    }

    // The arrows share a vertical axis even on the sloped Galar key.
    // Mirror the paths about the divider, including at fractional display scales.
    private static void StepperArrows(Graphics g, Rectangle rect, Color ink, int hotStep, bool pressed)
    {
        float x = rect.Right - (StepperWidth + Slant(rect)) / 2f;
        if (Mode == ProgramMode.LGPE) x -= Px(1);
        float center = rect.Top + rect.Height / 2f;
        float unit = rect.Height / 33f;
        bool solid = Mode is ProgramMode.SWSH or ProgramMode.SV or ProgramMode.LA;
        for (int direction = 1; direction >= -1; direction -= 2)
        {
            bool hot = direction == hotStep;
            var color = hot ? pressed ? ThemeManager.CurrentColors.Background : ThemeManager.CurrentColors.ForeColor : ink;
            float y = center - direction * rect.Height / 4f;
            float half = (hot && pressed ? 3.7f : 4.3f) * unit;
            float offset = 2.1f * unit * direction;
            if (solid)
            {
                using var brush = new SolidBrush(color);
                g.FillPolygon(brush, new PointF[] {
                    new(x-half, y+offset), new(x, y-1.45f*offset), new(x+half, y+offset)
                });
            }
            else
            {
                using var line = new Pen(color, 1.85f * unit)
                {
                    StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
                };
                g.DrawLines(line, new PointF[] {
                    new(x-half, y+offset), new(x, y-offset), new(x+half, y+offset)
                });
            }
        }
    }

    private static Color EntryBorder(bool focus, bool hover)
    {
        var p = ThemeManager.CurrentColors;
        return focus ? p.Accent : hover ? ThemeManager.Blend(p.Shadow, p.Accent, .66f)
            : ThemeManager.Blend(p.Shadow, p.Muted, .19f);
    }

    internal static void Caret(Graphics g, int cx, int cy, Color color, bool up, int radius)
    {
        int w = Px(radius), h = Math.Max(1, Px(radius/2)) * (up ? -1 : 1);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (Mode is ProgramMode.SWSH or ProgramMode.SV or ProgramMode.LA)
        {
            using var brush = new SolidBrush(color);
            g.FillPolygon(brush, new Point[] { new(cx-w,cy-h),new(cx+w,cy-h),new(cx,cy+h+(up ? -1 : 1)) });
        }
        else
        {
            using var pen = new Pen(color, Math.Max(1.6f, Px(2))) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLines(pen, new Point[] { new(cx-w,cy-h),new(cx,cy+h),new(cx+w,cy-h) });
        }
    }

    internal static void MenuSelection(Graphics g, Rectangle rect)
    {
        rect.Inflate(-Px(2), -Px(1));
        if (rect.Width < 4 || rect.Height < 4) return;
        var p = ThemeManager.CurrentColors;
        using var shape = Profile(rect, Shape.Entry);
        var accent = Mode == ProgramMode.SWSH ? ThemeManager.GameDetail : p.Accent;
        Face(g, shape, ThemeManager.Blend(p.PanelBase,accent,.19f), ThemeManager.Blend(p.Shadow,accent,.43f));
        using var marker = new SolidBrush(ThemeManager.GameDetail);
        int x = rect.Left + Px(7), y = rect.Top + rect.Height/2;
        if (Mode is ProgramMode.LGPE or ProgramMode.BDSP)
            g.FillEllipse(marker,x-Px(1),y-Px(2),Px(5),Px(5));
        else
            g.FillPolygon(marker, new Point[] { new(x,y-Px(4)),new(x+Px(4),y),new(x,y+Px(4)) });
    }
}
