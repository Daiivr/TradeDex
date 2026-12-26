using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using SysBot.Pokemon.WinForms.Helpers;

namespace SysBot.Pokemon.WinForms;

partial class BotController
{
    private static int S(int value) => DpiHelper.Scale(value);

    private void TrackHover(object? sender, EventArgs e)
    {
        bool hovered = ClientRectangle.Contains(PointToClient(Cursor.Position));
        if (hovered == _hovered) return;
        _hovered = hovered;
        Invalidate();
    }

    private void SelectRow(object? sender, EventArgs e)
    {
        Focus();
        OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            e.SuppressKeyPress = true;
            OnClick(e);
        }
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (btnActions is null || Width <= 0 || (_pikachu is not null && e.AffectedControl == _pikachu)) return;

        int Measured(Label label) => TextRenderer.MeasureText(label.Text, label.Font).Width + S(2);
        int x = S(109);
        int actionWidth = S(129);
        btnActions.SetBounds(Width - actionWidth - S(18), (Height - S(36)) / 2, actionWidth, S(36));
        int right = btnActions.Left - S(16);
        int statusWidth = Measured(lblStatus);
        int titleWidth = Math.Clamp(Measured(lblConnectionName), 0, Math.Max(0, right - x - statusWidth - S(42)));
        int metaWidth = Math.Min(Measured(lblBotMeta), Math.Max(0, right - x - S(125)));
        int timeWidth = Measured(lblLastLogTime);
        int lastX = x + S(20) + metaWidth + S(30) + timeWidth + S(18);
        // Give long activity text its own line before truncating it.
        bool stack = Measured(lblConnectionInfo) > right - lastX;
        int top = stack ? S(36) : S(51), height = S(22);
        lblConnectionName.SetBounds(x, S(stack ? 9 : 20), titleWidth, S(27));
        lblStatus.SetBounds(lblConnectionName.Right + S(27), S(stack ? 13 : 24), statusWidth, S(19));
        lblBotMeta.SetBounds(x + S(20), top, metaWidth, height);
        lblLastLogTime.SetBounds(lblBotMeta.Right + S(30), top, timeWidth, height);
        if (stack) lastX = x;
        lblConnectionInfo.SetBounds(lastX, stack ? S(57) : top, Math.Max(0, right - lastX), height);

        _progressBarContainer.SetBounds(S(19), Height - S(9), Math.Max(0, Width - S(38)), S(5));
        _progressFill.SetBounds(0, 0, _progressBarContainer.Width * _currentProgress / 100, _progressBarContainer.Height);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < S(100) || Height < S(60)) return;

        var theme = ThemeManager.CurrentColors;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? theme.Background);
        Color edge = Focused ? theme.Accent : _hovered
            ? ThemeManager.Blend(theme.Shadow, theme.Accent, .55f) : theme.Shadow;
        bool running = _status == "RUNNING";
        if (running && !_hovered && !Focused) edge = ThemeManager.Blend(edge, theme.Accent, .26f);
        DesktopPaint.PanelSurface(g, new Rectangle(0, 0, Width - 1, Height - 1), theme.PanelBase, edge, running);
        DrawConsoleBacking(g, theme, running);

        var chip = Rectangle.FromLTRB(lblStatus.Left - S(19), lblStatus.Top - S(3), lblStatus.Right + S(9), lblStatus.Bottom + S(3));
        DesktopPaint.Chip(g, chip, lblStatus.BackColor);
        using var dot = new SolidBrush(lblStatus.ForeColor);
        int centerX = lblStatus.Left - S(7), centerY = chip.Top + chip.Height / 2;
        int r = S(4);
        if (Main.Config.Mode is ProgramMode.BDSP or ProgramMode.LA)
            g.FillPolygon(dot, new Point[] { new(centerX, centerY - r), new(centerX + r, centerY), new(centerX, centerY + r), new(centerX - r, centerY) });
        else if (Main.Config.Mode is ProgramMode.SWSH or ProgramMode.PLZA)
            g.FillPolygon(dot, new Point[] { new(centerX, centerY - r), new(centerX + r, centerY - r), new(centerX, centerY + r), new(centerX - r, centerY + r) });
        else
            g.FillEllipse(dot, centerX - r, centerY - r, r * 2, r * 2);
        DrawConsole(g);

        float y = lblBotMeta.Top + lblBotMeta.Height / 2f;
        using var rule = new Pen(ThemeManager.Blend(theme.Shadow, theme.Muted, .3f));
        if (lblConnectionInfo.Top == lblBotMeta.Top)
            g.DrawLine(rule, lblLastLogTime.Right + S(8), y - S(6), lblLastLogTime.Right + S(8), y + S(6));
        using var detail = new Pen(theme.Muted, 1.4f * DpiHelper.DpiScale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float clockX = lblLastLogTime.Left - S(10);
        g.DrawEllipse(detail, clockX - S(6), y - S(6), S(12), S(12));
        g.DrawLine(detail, clockX, y - S(3), clockX, y);
        g.DrawLine(detail, clockX, y, clockX + S(2), y + S(1));

        float signalX = lblBotMeta.Left - S(10);
        if (State.Connection.Protocol == SysBot.Base.SwitchProtocol.WiFi)
        {
            for (int radius = 5; radius <= 11; radius += 3)
                g.DrawArc(detail, signalX - S(radius), y + S(5) - S(radius), S(radius * 2), S(radius * 2), 230, 80);
            using var center = new SolidBrush(theme.Muted);
            g.FillEllipse(center, signalX - S(1), y + S(3), S(2), S(2));
        }
        else
        {
            g.DrawRectangle(detail, signalX - S(4), y - S(3), S(8), S(6));
            g.DrawLine(detail, signalX, y + S(3), signalX, y + S(6));
            foreach (int dx in new[] { -2, 2 })
                g.DrawLine(detail, signalX + S(dx), y - S(3), signalX + S(dx), y - S(6));
        }
    }

    private void DrawConsoleBacking(Graphics g, ThemeColors theme, bool running)
    {
        var before = g.Save();
        g.TranslateTransform(S(52), Height/2f-S(2));
        g.ScaleTransform(DpiHelper.DpiScale, DpiHelper.DpiScale);
        using var ink = new SolidBrush(Color.FromArgb(running ? 17 : 10, running ? theme.Accent : theme.Muted));
        using var hair = new Pen(Color.FromArgb(running ? 67 : 33, running ? theme.Accent : theme.Muted), 1);
        switch (Main.Config.Mode)
        {
            case ProgramMode.SWSH:
                for (int x=-40; x<25; x+=17)
                    g.FillPolygon(ink, new Point[]{new(x,31),new(x+21,-31),new(x+31,-31),new(x+10,31)});
                break;
            case ProgramMode.LA:
                for (int i=0; i<3; i++) g.DrawArc(hair,-33+i,-32+i,66-i,65-i,30+i*60,215);
                break;
            case ProgramMode.LGPE:
                g.FillEllipse(ink,-33,-33,66,66);
                g.DrawEllipse(hair,21,-30,11,11);
                g.DrawEllipse(hair,-37,18,8,8);
                break;
            case ProgramMode.BDSP:
                g.FillPolygon(ink,new Point[]{new(-37,0),new(0,-35),new(37,0),new(0,35)});
                g.DrawPolygon(hair,new Point[]{new(-37,0),new(0,-35),new(37,0),new(0,35)});
                break;
            case ProgramMode.PLZA:
                g.DrawPolygon(hair,new Point[]{new(-40,0),new(-19,-30),new(19,-30),new(40,0),new(19,30),new(-19,30)});
                break;
            default:
                g.FillEllipse(ink,-31,-31,62,62);
                g.DrawEllipse(hair,-32,-32,64,64);
                g.DrawEllipse(hair,-15,-32,30,64);
                break;
        }
        g.Restore(before);
    }

    // The handheld is drawn in logical pixels so its small controls stay crisp at high DPI.
    private void DrawConsole(Graphics g)
    {
        var state = g.Save();
        g.TranslateTransform(S(18), (Height - S(36)) / 2f - S(2));
        g.ScaleTransform(DpiHelper.DpiScale, DpiHelper.DpiScale);
        using var ink = new SolidBrush(Color.FromArgb(12, 18, 30));
        using var rim = new SolidBrush(Color.FromArgb(91, 109, 136));
        using var mint = new SolidBrush(ThemeManager.GameAccent);
        using var coral = new SolidBrush(ThemeManager.GameDetail);
        using var pearl = new SolidBrush(Color.FromArgb(235, 248, 255));
        using var glass = new LinearGradientBrush(new Rectangle(15, 4, 39, 28),
            Color.FromArgb(49, 81, 105), Color.FromArgb(27, 40, 68), 40f);
        var radius = new Size(9, 9);
        g.FillRoundedRectangle(ink, new Rectangle(0, 2, 69, 36), radius);
        g.FillRoundedRectangle(mint, new Rectangle(0, 0, 26, 36), radius);
        g.FillRoundedRectangle(coral, new Rectangle(43, 0, 26, 36), radius);
        g.FillRectangle(rim, 11, 0, 47, 36);
        g.FillRectangle(ink, 12, 1, 45, 34);
        g.FillRectangle(glass, 15, 4, 39, 28);
        g.FillEllipse(ink, 2, 7, 7, 7);
        g.FillEllipse(ink, 60, 20, 7, 7);
        foreach (var p in new[] { new Point(5, 23), new Point(63, 11) })
        {
            g.FillEllipse(ink, p.X - 1, p.Y - 4, 2, 2);
            g.FillEllipse(ink, p.X - 1, p.Y + 2, 2, 2);
            g.FillEllipse(ink, p.X - 4, p.Y - 1, 2, 2);
            g.FillEllipse(ink, p.X + 2, p.Y - 1, 2, 2);
        }
        g.FillRectangle(ink, 6, 3, 3, 1);
        g.FillRectangle(ink, 60, 3, 3, 1);
        g.FillRectangle(ink, 61, 2, 1, 3);
        g.FillEllipse(pearl, 26, 10, 16, 16);
        g.FillPie(coral, 26, 10, 16, 16, 180, 180);
        g.FillRectangle(ink, 26, 17, 16, 2);
        g.FillEllipse(ink, 30, 14, 8, 8);
        g.FillEllipse(pearl, 32, 16, 4, 4);
        g.Restore(state);
    }

    private sealed class ActionButton : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            var theme = ThemeManager.CurrentColors;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(theme.PanelBase);
            bool hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
            bool down = Capture && hover;
            bool focused = Focused && ShowFocusCues;
            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            bool open = Parent?.ContextMenuStrip?.Visible == true;
            Color fill = hover || open
                ? ThemeManager.Blend(theme.Hover, theme.Accent, down ? .24f : .10f) : theme.Hover;
            Color edge = hover || focused || open ? theme.Accent : ThemeManager.Blend(theme.Shadow, theme.Muted, .22f);
            DesktopPaint.ButtonSurface(g, rect, fill, edge, false, false, focused, Enabled);
            int y = Height / 2 + (down ? S(1) : 0);
            using var icon = new Pen(theme.ForeColor, 1.5f * DpiHelper.DpiScale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            int x = S(17);
            for (int i = 0; i < 3; i++)
            {
                int lineY = y + S((i - 1) * 5);
                int knobX = x + S(i == 1 ? 9 : 3);
                g.DrawLine(icon, x, lineY, x + S(12), lineY);
                g.DrawLine(icon, knobX, lineY - S(1), knobX, lineY + S(1));
            }
            DesktopPaint.Caret(g, Width - S(22), y, open ? theme.Accent : theme.ForeColor, open, 4);
            var textBounds = new Rectangle(S(31), y - Height / 2, Width - S(60), Height);
            bool stadium = Main.Config.Mode == ProgramMode.SWSH;
            using var labelFont = stadium ? new Font("Segoe UI", 8.5f, FontStyle.Bold | FontStyle.Italic) :
                Main.Config.Mode == ProgramMode.LA ? new Font("Georgia", 9f, FontStyle.Bold) : null;
            TextRenderer.DrawText(g, stadium ? Text.ToUpperInvariant() : Text, labelFont ?? Font, textBounds, theme.ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }
}
