using System;
using System.Drawing;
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

        bool hasIcon = icon != ThemedMessageIcon.None;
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
        int left = Px(hasIcon ? 64 : 20);
        int width = Math.Clamp(TextRenderer.MeasureText(message, Font, new Size(Px(530), 0), flags).Width + left + Px(32),
            Px(440), Px(630));
        int wrap = width - left - Px(22) - SystemInformation.VerticalScrollBarWidth;
        int messageHeight = Math.Max(Px(32), TextRenderer.MeasureText(message, Font, new Size(wrap, 0), flags).Height + Px(4));
        body.Controls.Add(new Label
        {
            Text = message,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = theme.ForeColor,
            UseMnemonic = false,
            Location = new Point(left, Px(20)),
            Size = new Size(wrap, messageHeight),
        });
        body.AutoScrollMinSize = new Size(0, messageHeight + Px(40));
        int maxHeight = Screen.FromPoint(Cursor.Position).WorkingArea.Height - Px(40);
        ClientSize = new Size(width, Math.Min(maxHeight, titleBar.Height + messageHeight + Px(40) + footer.Height + 3));

        if (buttons is MessageBoxButtons.YesNo or MessageBoxButtons.YesNoCancel)
        {
            AddButton(AppLocalization.Get(LocalizationKeys.CommonYes), DialogResult.Yes, true);
            AddButton(AppLocalization.Get(LocalizationKeys.CommonNo), DialogResult.No);
        }
        else
            AddButton("OK", DialogResult.OK, true);
        if (buttons is MessageBoxButtons.OKCancel or MessageBoxButtons.YesNoCancel)
            AddButton(ResourceCatalog.GetExplicitCatalog("TradePortal", AppLocalization.Language)["cancel"], DialogResult.Cancel);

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
