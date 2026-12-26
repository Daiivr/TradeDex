using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using FontAwesome.Sharp;
using SysBot.Pokemon.Localization;
using static DesktopPaint;

namespace SysBot.Pokemon.WinForms.Controls;

public enum ThemedMessageIcon { None, Info, Warning, Error, Question, Success }

// The header shares the same regional motif as the main title bar.
internal static class DialogChrome
{
    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    internal static Panel Header(Form dialog)
    {
        GameCursors.Apply(dialog);
        var theme = ThemeManager.CurrentColors;
        var bar = new Panel
        {
            Dock = DockStyle.Top,
            Height = Px(48),
            BackColor = theme.PanelBase,
        };
        var title = new Label
        {
            Text = dialog.Text,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false,
            ForeColor = theme.ForeColor,
            Font = new Font("Segoe UI Semibold", 11F),
        };
        var close = new FancyButton
        {
            Glyph = IconChar.Xmark,
            Quiet = true,
            AccessibleName = AppLocalization.Get(LocalizationKeys.DesktopClose),
            DialogResult = DialogResult.Cancel,
            TabStop = false,
        };
        bar.Controls.AddRange(new Control[] { title, close });
        dialog.CancelButton = close;
        dialog.TextChanged += (_, _) => title.Text = dialog.Text;
        bar.Resize += (_, _) =>
        {
            close.SetBounds(bar.Width - Px(44), Px(6), Px(36), Px(36));
            title.SetBounds(Px(20), 0, Math.Max(1, close.Left - Px(132)), bar.Height - 1);
            bar.Invalidate();
        };
        bar.Paint += (_, e) =>
        {
            GameArtwork.Decoration(e.Graphics, close.Left, bar.Height - 1);
            using var line = new Pen(theme.Shadow);
            e.Graphics.DrawLine(line, 0, bar.Height - 1, bar.Width, bar.Height - 1);
        };
        bar.MouseDown += Drag;
        title.MouseDown += Drag;
        return bar;

        void Drag(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(dialog.Handle, 0xA1, 0x2, 0);
        }
    }
}

public sealed class ThemedMessageBox : Form
{
    public static DialogResult Show(string message, string title = "TradeDex",
        MessageBoxButtons buttons = MessageBoxButtons.OK,
        ThemedMessageIcon icon = ThemedMessageIcon.Info,
        IWin32Window? owner = null)
    {
        using var dlg = new ThemedMessageBox(message, title, buttons, icon);
        return owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
    }

    private ThemedMessageBox(string message, string title, MessageBoxButtons buttons, ThemedMessageIcon icon)
    {
        var theme = ThemeManager.CurrentColors;
        Text = title;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = theme.Shadow;
        ForeColor = theme.ForeColor;
        Font = new Font("Segoe UI", 10F);
        Padding = new Padding(1);
        var titleBar = DialogChrome.Header(this);
        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = Px(64),
            Padding = new Padding(Px(18), Px(12), Px(18), Px(12)),
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = theme.PanelBase,
            WrapContents = false,
        };
        var body = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = theme.Background,
            AutoScroll = true,
        };

        bool warning = icon == ThemedMessageIcon.Warning;
        bool hasIcon = !warning && icon != ThemedMessageIcon.None;
        if (hasIcon)
        {
            body.Controls.Add(new IconPictureBox
            {
                IconColor = GetIconColor(icon, theme),
                IconChar = GetIconChar(icon),
                Size = new Size(Px(30), Px(30)),
                IconSize = Px(27),
                BackColor = theme.Background,
                Location = new Point(Px(20), Px(22)),
                TabStop = false,
            });
        }

        // Measure again at the actual wrap width so lengthy errors stay readable.
        const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
        int left = Px(hasIcon ? 64 : warning ? 30 : 20);
        int width = Math.Clamp(TextRenderer.MeasureText(message, Font, new Size(Px(530), 0), flags).Width + left + Px(32),
            Px(440), Px(630));
        int top = Px(warning ? 104 : 20);
        int wrap = warning ? width - 2 * left : width - left - Px(22) - SystemInformation.VerticalScrollBarWidth;
        if (warning)
        {
            var symbol = new PictureBox
            {
                Size = new Size(Px(200), Px(76)),
                Location = new Point((width - 2 - Px(200)) / 2, Px(18)),
                BackColor = theme.Background,
                TabStop = false,
                AccessibleRole = AccessibleRole.Graphic,
                AccessibleName = title,
            };
            symbol.Paint += (_, e) => DrawWarning(e.Graphics, symbol.ClientRectangle);
            body.Controls.Add(symbol);
        }
        int messageHeight = Math.Max(Px(32), TextRenderer.MeasureText(message, Font, new Size(wrap, 0), flags).Height + Px(4));
        int maxHeight = Screen.FromPoint(Cursor.Position).WorkingArea.Height - Px(40);
        if (warning && titleBar.Height + top + messageHeight + Px(20) + footer.Height + 3 > maxHeight)
        {
            wrap -= SystemInformation.VerticalScrollBarWidth;
            messageHeight = TextRenderer.MeasureText(message, Font, new Size(wrap, 0), flags).Height + Px(4);
        }
        body.Controls.Add(new Label
        {
            Text = message,
            TextAlign = warning ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft,
            ForeColor = theme.ForeColor,
            UseMnemonic = false,
            Location = new Point(left, top),
            Size = new Size(wrap, messageHeight),
        });
        int contentHeight = top + messageHeight + Px(20);
        body.AutoScrollMinSize = new Size(0, contentHeight);
        ClientSize = new Size(width, Math.Min(maxHeight, titleBar.Height + contentHeight + footer.Height + 3));

        if (buttons is MessageBoxButtons.YesNo or MessageBoxButtons.YesNoCancel)
        {
            AddButton(AppLocalization.Get(LocalizationKeys.CommonYes), DialogResult.Yes, true);
            AddButton(AppLocalization.Get(LocalizationKeys.CommonNo), DialogResult.No);
        }
        else
            AddButton("OK", DialogResult.OK, true);
        if (buttons is MessageBoxButtons.OKCancel or MessageBoxButtons.YesNoCancel)
            AddButton(ResourceCatalog.GetExplicitCatalog("TradePortal", AppLocalization.Language)["cancel"], DialogResult.Cancel);

        if (warning)
        {
            int groupWidth = footer.Controls.Count * (Px(112) + Px(6));
            int pad = Math.Max(0, (ClientSize.Width - 2 - groupWidth) / 2 + Px(3));
            footer.Padding = new Padding(0, Px(12), pad, Px(12));
        }
        Controls.Add(body);
        Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = theme.Shadow });
        Controls.Add(footer);
        Controls.Add(titleBar);
        AcceptButton = (Button)footer.Controls[0];
        ActiveControl = footer.Controls[0];

        void AddButton(string text, DialogResult result, bool primary = false)
        {
            footer.Controls.Add(new FancyButton
            {
                Text = text,
                Primary = primary,
                DialogResult = result,
                Size = new Size(Px(112), Px(40)),
                Margin = new Padding(Px(6), 0, 0, 0),
                TabIndex = footer.Controls.Count,
            });
        }
    }

    private static void DrawWarning(Graphics g, Rectangle box)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float scale = Math.Min(box.Width / 200f, box.Height / 76f);
        g.TranslateTransform(box.Left + box.Width / 2f, box.Top + box.Height / 2f);
        g.ScaleTransform(scale, scale);

        var theme = ThemeManager.CurrentColors;
        using var ink = new SolidBrush(theme.Background);
        using var detail = new SolidBrush(ThemeManager.GameDetail);
        using var outline = new Pen(Color.FromArgb(118, ThemeManager.GameAccent), 1.6f);
        using var glint = new SolidBrush(ThemeManager.GameAccent);
        // Mirrored details frame the alert without shifting the triangle's center.
        for (int side = -1; side <= 1; side += 2)
        {
            var wing = g.Save();
            g.ScaleTransform(side, 1);
            switch (Main.Config.Mode)
            {
                case ProgramMode.SWSH:
                    for (int i = 0; i < 3; i++)
                    {
                        int x = 46 + i*12;
                        g.FillPolygon(i == 2 ? glint : detail, new Point[] { new(x,-5),new(x+6,-5),new(x+13,13),new(x+7,13) });
                    }
                    break;
                case ProgramMode.BDSP:
                    g.DrawPolygon(outline,new Point[] {new(46,4),new(56,-6),new(66,4),new(56,14)});
                    g.FillPolygon(detail,new Point[] {new(68,4),new(73,-1),new(78,4),new(73,9)});
                    break;
                case ProgramMode.LA:
                    g.FillPolygon(detail, new Point[] {new(43,2),new(83,4),new(46,6)});
                    g.DrawLine(outline,50,10,70,10);
                    break;
                case ProgramMode.LGPE:
                    g.DrawEllipse(outline,46,-7,16,16);
                    g.FillEllipse(detail,67,5,8,8);
                    break;
                case ProgramMode.PLZA:
                    g.DrawPolygon(outline, new Point[]{new(46,4),new(51,-5),new(61,-5),new(66,4),new(61,13),new(51,13)});
                    g.FillRectangle(detail,71,1,6,6);
                    break;
                default:
                    g.FillPolygon(glint,new Point[]{new(55,-8),new(58,1),new(67,4),new(58,7),new(55,16),new(52,7),new(43,4),new(52,1)});
                    g.FillEllipse(detail,72,-5,5,5);
                    break;
            }
            g.Restore(wing);
        }

        using var triangle = new GraphicsPath();
        triangle.AddLine(-32,18,-7,-26);
        triangle.AddBezier(-7,-26,-4,-32,4,-32,7,-26);
        triangle.AddLine(7,-26,32,18);
        triangle.AddBezier(32,18,36,25,32,30,25,30);
        triangle.AddLine(25,30,-25,30);
        triangle.AddBezier(-25,30,-32,30,-36,25,-32,18);
        triangle.CloseFigure();
        using var yellow = new LinearGradientBrush(new Point(0,-31), new Point(0,31),
            Color.FromArgb(255, 231, 100), Color.FromArgb(255, 187, 41));
        using var edge = new Pen(Color.FromArgb(255, 229, 124), 1.5f);
        g.FillPath(yellow, triangle);
        g.DrawPath(edge, triangle);
        using var stem = new Pen(theme.Background, 7.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(stem,0,-10,0,6);
        g.FillEllipse(ink,-4,13,8,8);
        g.Restore(state);
    }

    private static IconChar GetIconChar(ThemedMessageIcon icon) => icon switch
    {
        ThemedMessageIcon.Info => IconChar.InfoCircle,
        ThemedMessageIcon.Warning => IconChar.ExclamationTriangle,
        ThemedMessageIcon.Error => IconChar.TimesCircle,
        ThemedMessageIcon.Question => IconChar.QuestionCircle,
        ThemedMessageIcon.Success => IconChar.CheckCircle,
        _ => IconChar.None,
    };

    private static Color GetIconColor(ThemedMessageIcon icon, ThemeColors theme) => icon switch
    {
        ThemedMessageIcon.Info => theme.Accent,
        ThemedMessageIcon.Warning => Color.FromArgb(251, 191, 36),
        ThemedMessageIcon.Error => Color.FromArgb(248, 113, 113),
        ThemedMessageIcon.Question => theme.Accent,
        ThemedMessageIcon.Success => Color.FromArgb(74, 222, 128),
        _ => theme.Muted,
    };
}
