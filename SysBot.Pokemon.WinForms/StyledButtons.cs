using FontAwesome.Sharp;
using SysBot.Pokemon.WinForms.Helpers;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal static partial class DesktopPaint
{
    internal static int Px(int value) => DpiHelper.Scale(value);

    internal static GraphicsPath Round(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        int d = Math.Min(Math.Min(rect.Width, rect.Height), radius * 2);
        if (d <= 1) path.AddRectangle(rect);
        else
        {
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
        }
        return path;
    }

    internal static void Surface(Graphics g, Rectangle rect, int radius, Color fill, Color edge, int weight = 1)
    {
        if (rect.Width <= 1 || rect.Height <= 1) return;
        using var shape = Round(rect, Px(radius));
        using var bg = new SolidBrush(fill);
        using var stroke = new Pen(edge, weight);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.FillPath(bg, shape);
        g.DrawPath(stroke, shape);
    }

    internal static void Icon(Graphics g, IconChar glyph, int size, Color color, int x, int y)
    {
        using var icon = FormsIconHelper.ToBitmap(glyph, IconFont.Solid, size, color, 0, FlipOrientation.Normal);
        g.DrawImageUnscaled(icon, x, y);
    }
}

public class FancyButton : Button
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal IconChar Glyph { get; set; } = IconChar.None;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Primary { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Quiet { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color GlowColor { get; set; } = Color.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 8;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Point TextOffset { get; set; }

    private bool _pressed;
    private bool _hover;
    private float _highlight;
    private readonly Timer _fade = new() { Interval = 16 };

    public FancyButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Font = new Font("Segoe UI Semibold", 10);
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        _fade.Tick += (_, _) =>
        {
            _highlight = Math.Clamp(_highlight + (_hover ? .18f : -.14f), 0, 1);
            if (_highlight is 0 or 1) _fade.Stop();
            Invalidate();
        };
        MouseEnter += (_, _) => { _hover = true; _fade.Start(); };
        MouseLeave += (_, _) => { _hover = _pressed = false; _fade.Start(); };
        MouseDown += (_, e) => { _pressed = e.Button == MouseButtons.Left; Invalidate(); };
        MouseUp += (_, _) => { _pressed = false; Invalidate(); };
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Space) { _pressed = true; Invalidate(); } };
        KeyUp += (_, _) => { _pressed = false; Invalidate(); };
        LostFocus += (_, _) => { _pressed = false; Invalidate(); };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _fade.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = ThemeManager.CurrentColors;
        var g = e.Graphics;
        var canvas = Parent?.BackColor ?? p.Background;
        var normal = Primary && Enabled ? p.Accent : Quiet ? canvas : p.PanelBase;
        var fill = ThemeManager.Blend(normal, Primary ? Color.White : p.Hover, Enabled ? _highlight * (Primary ? .2f : 1) : 0);
        if (_pressed && Enabled) fill = ThemeManager.Shade(fill, -.12f);
        var fg = !Enabled ? p.Muted : Primary ? Color.FromArgb(12, 27, 35) : Quiet && !_hover ? p.Muted : p.ForeColor;
        var edge = Focused && ShowFocusCues ? (Primary ? Color.White : p.Accent) :
            Primary || Quiet ? fill : ThemeManager.Blend(p.Shadow, p.Muted, _highlight * .52f);
        if (canvas.A == 255) g.Clear(canvas);
        var rect = new Rectangle(1, 1, Width - 3, Height - 3);
        DesktopPaint.ButtonSurface(g, rect, fill, edge, Primary, Quiet, Focused && ShowFocusCues, Enabled);

        bool compact = Width < DesktopPaint.Px(70);
        var mode = SysBot.Pokemon.WinForms.Main.Config.Mode;
        bool stadium = mode == SysBot.Pokemon.ProgramMode.SWSH && !compact;
        var label = stadium ? Text.ToUpperInvariant() : Text;
        using var themedFont = compact ? null : mode switch
        {
            SysBot.Pokemon.ProgramMode.SWSH => new Font("Segoe UI", Math.Min(Font.Size, 9.75f), FontStyle.Bold | FontStyle.Italic),
            SysBot.Pokemon.ProgramMode.LA => new Font("Georgia", Math.Min(Font.Size, 9.5f), FontStyle.Bold),
            SysBot.Pokemon.ProgramMode.LGPE => new Font("Segoe UI", Font.Size, FontStyle.Bold),
            _ => null
        };
        var font = themedFont ?? Font;
        int size = DesktopPaint.Px(Width < DesktopPaint.Px(128) ? 16 : 18);
        int leading = Glyph != IconChar.None || Image != null ? size + (Text.Length == 0 ? 0 : DesktopPaint.Px(6)) : 0;
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        int inset = DesktopPaint.Px(compact ? 6 : stadium ? 28 : 20);
        int available = Math.Max(0, Width - leading - inset);
        int measured = TextRenderer.MeasureText(g, label, font, Size.Empty, flags).Width;
        using var smallFont = measured > available && themedFont != null
            ? new Font(font.FontFamily, Math.Max(8.5f, font.Size * available / measured), font.Style) : null;
        if (smallFont != null)
        {
            font = smallFont;
            measured = TextRenderer.MeasureText(g, label, font, Size.Empty, flags).Width;
            if (measured > available && stadium)
            {
                label = Text;
                measured = TextRenderer.MeasureText(g, label, font, Size.Empty, flags).Width;
            }
        }
        int textWidth = Math.Min(measured, available);
        int x = (Width - leading - textWidth) / 2 - (stadium ? DesktopPaint.Px(1) : 0);
        int y = _pressed ? 1 : 0;
        if (Glyph != IconChar.None)
            DesktopPaint.Icon(g, Glyph, size, GlowColor.IsEmpty || !Enabled ? fg : GlowColor, x, (Height - size) / 2 + y);
        else if (Image != null)
            g.DrawImage(Image, x, (Height - size) / 2 + y, size, size);
        if (Text.Length > 0)
            TextRenderer.DrawText(g, label, font, new Rectangle(x + leading + TextOffset.X, y + TextOffset.Y, textWidth + 2, Height),
                fg, flags | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
