using FontAwesome.Sharp;
using SysBot.Base;
using SysBot.Pokemon.Helpers;
using SysBot.Pokemon.Localization;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using static DesktopPaint;

namespace SysBot.Pokemon.WinForms;

public sealed partial class Main
{
    private readonly Timer _botMonitor = new() { Interval = 2000 };
    private readonly FancyButton _release = new() { Glyph = IconChar.Download, Font = new Font("Segoe UI Semibold", 9) };
    private readonly Font _pageFont = new("Segoe UI", 22, FontStyle.Bold);
    private readonly Font _headingFont = new("Segoe UI Semibold", 10.5f);
    private readonly Font _smallFont = new("Segoe UI Semibold", 9);
    private readonly Label _themeLabel = new() { AutoSize = true };
    private Image? _customLogo;
    private Image? _scene;
    private Image? _starter;
    private string _releaseName = string.Empty;
    private string _pageTitle = string.Empty;
    private string _gameTitle = string.Empty;
    private int _navigation;

    private void InitializeDesktop()
    {
        SuspendLayout();
        panelImageLogo.Dock = panel3.Dock = DockStyle.None;
        panel3.Visible = false;
        foreach (var button in new[] { btnBots, btnHub, btnLogs })
        {
            button.Dock = DockStyle.None;
            button.Padding = Padding.Empty;
            button.Font = _headingFont;
            button.UseVisualStyleBackColor = false;
            button.Cursor = Cursors.Hand;
        }
        btnBots.IconChar = IconChar.Robot;
        btnHub.IconChar = IconChar.Sliders;
        btnLogs.IconChar = IconChar.Terminal;
        btnMinimize.IconChar = IconChar.Minus;
        btnMaximize.IconChar = IconChar.WindowMaximize;
        btnClose.IconChar = IconChar.Xmark;
        foreach (var button in new[] { btnMinimize, btnMaximize, btnClose })
        {
            button.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            button.IconSize = Px(16);
        }
        SetupTitleBarButtonHoverEffects();
        _themeLabel.Font = _smallFont;
        lblTitle.Font = new Font("Segoe UI", 8.5F);
        lblTitle.AutoEllipsis = true;
        CB_Themes.ItemHeight = Px(34) - 6;
        _release.Click += (_, _) => Updater_Click(_release, EventArgs.Empty);
        _release.Visible = false;
        panelLeftSide.Controls.AddRange(new Control[] { _release, _themeLabel });
        pictureLogo.Image = null;
        pictureLogo.Paint += (_, e) =>
        {
            if (pictureLogo.Image == null) GameArtwork.DrawLogo(e.Graphics, pictureLogo.ClientRectangle);
        };
        panelTitleBar.Paint += PaintHeader;
        panelLeftSide.Paint += PaintPartner;
        panelTitleBar.DoubleClick += BtnMaximize_Click;
        panelTitleBar.Resize += (_, _) => LayoutTitleBar();
        panelLeftSide.Resize += (_, _) => LayoutSidebar();
        Resize += (_, _) => LayoutDesktop();
        _botMonitor.Tick += (_, _) =>
        {
            if (_botsForm is not { IsDisposed: false }) return;
            foreach (var row in _botsForm.BotPanel.Controls.OfType<BotController>().ToArray())
            {
                try { row.ReloadStatus(); }
                catch (Exception ex) { LogUtil.LogSafe(ex, "Bot monitor"); }
            }
        };

        var bounds = Screen.FromControl(this).WorkingArea;
        MinimumSize = new Size(Math.Min(Px(924), bounds.Width), Math.Min(Px(445), bounds.Height));
        ClientSize = new Size(Math.Min(Px(1100), bounds.Width), Math.Min(Px(706), bounds.Height));
        LayoutDesktop();
        ResumeLayout(true);
        LayoutTitleBar();
        LayoutSidebar();
        ApplyThemeArtwork();
    }

    private void LayoutDesktop()
    {
        if (WindowState == FormWindowState.Minimized) return;
        panelLeftSide.Width = ClientSize.Width < Px(1010) ? Math.Max(Px(162), ClientSize.Width - Px(730)) : Px(218);
        panelTitleBar.Height = ClientSize.Height < Px(540) ? Px(75) : Px(108);
    }

    private void LayoutTitleBar()
    {
        int end = panelTitleBar.ClientSize.Width;
        foreach (var control in new[] { btnClose, btnMaximize, btnMinimize })
        {
            end -= Px(34);
            control.SetBounds(end, Px(13), Px(20), Px(20));
        }
        btnLanguage.Location = new Point(end - btnLanguage.Width - Px(19), Px(10));
        panelTitleBar.Invalidate();
    }

    private void LayoutSidebar()
    {
        int w = panelLeftSide.Width, h = panelLeftSide.Height;
        bool compact = h < Px(540);
        int x = Px(16);
        panelImageLogo.SetBounds(0, 0, w, compact ? Px(89) : Px(127));
        pictureLogo.SetBounds(x, Px(9), w - x * 2, panelImageLogo.Height - Px(16));
        int y = panelImageLogo.Bottom + Px(4);
        foreach (var button in new[] { btnBots, btnHub, btnLogs })
        {
            button.SetBounds(Px(12), y, w - Px(24), compact ? Px(38) : Px(46));
            y += button.Height + Px(5);
        }
        lblTitle.SetBounds(x, h - Px(38), w - x * 2, Px(24));
        CB_Themes.SetBounds(x, lblTitle.Top - Px(42), w - x * 2, Px(34));
        _themeLabel.Location = new Point(x - 2, CB_Themes.Top - Px(23));
        _release.SetBounds(x - 1, _themeLabel.Top - Px(49), w - x * 2 + 2, Px(36));
        panelLeftSide.Invalidate();
    }

    private void InitializeLanguageButton()
    {
        languageToolTip = new ToolTip { InitialDelay = 400, ReshowDelay = 150 };
        btnLanguage = new DoubleBufferedPanel { Name = "btnLanguage", Size = new Size(Px(88), Px(30)), BackColor = Color.Transparent };
        Button Option(string code, int x, AppLanguage value)
        {
            var button = new FancyButton
            {
                Name = "lblLang" + code, Text = code, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                Font = new Font("Segoe UI Semibold", 8.5f), TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(x, 0, Px(44), Px(30)), UseVisualStyleBackColor = false
            };
            button.FlatAppearance.BorderSize = 0;
            button.Click += (_, _) => SetLanguage(value);
            btnLanguage.Controls.Add(button);
            return button;
        }
        lblLangEn = Option("EN", 0, AppLanguage.English);
        lblLangEs = Option("ES", Px(44), AppLanguage.Spanish);
        panelTitleBar.Controls.Add(btnLanguage);
    }

    private void OnDesktopLanguageChanged(object? sender, EventArgs e) => ApplyLocalization();

    private void ApplyLocalization()
    {
        btnBots.Text = AppLocalization.Get(LocalizationKeys.NavBots);
        btnHub.Text = AppLocalization.Get(LocalizationKeys.NavHub);
        btnLogs.Text = AppLocalization.Get(LocalizationKeys.NavLogs);
        _themeLabel.Text = CB_Themes.AccessibleName = AppLocalization.Get(LocalizationKeys.DesktopTheme);
        if (downloadFontsLink != null) downloadFontsLink.Text = AppLocalization.Get(LocalizationKeys.DownloadFonts);
        if (_releaseName.Length != 0) _release.Text = AppLocalization.Format(LocalizationKeys.BotsUpdateNowTo, _releaseName);
        void Hint(Control target, string key)
        {
            target.AccessibleName = AppLocalization.Get(key);
            languageToolTip.SetToolTip(target, target.AccessibleName);
        }
        Hint(lblLangEn, LocalizationKeys.LanguageButtonTooltipEnglish);
        Hint(lblLangEs, LocalizationKeys.LanguageButtonTooltipSpanish);
        Hint(btnMinimize, LocalizationKeys.DesktopMinimize);
        Hint(btnMaximize, LocalizationKeys.DesktopMaximize);
        Hint(btnClose, LocalizationKeys.DesktopClose);
        Hint(_release, LocalizationKeys.BotsUpdateAvailableTooltip);
        _botsForm?.ApplyLocalization();
        _logsForm?.ApplyLocalization();
        _hubForm?.ApplyLocalization();
        UpdateHeader();
        SetupThemeAwareButtons();
    }

    private void UpdateHeader()
    {
        var key = currentBtn == btnHub ? LocalizationKeys.DesktopTitleHub :
            currentBtn == btnLogs ? LocalizationKeys.DesktopTitleLogs : LocalizationKeys.DesktopTitleBots;
        _pageTitle = AppLocalization.Get(key);
        var names = ResourceCatalog.GetExplicitCatalog("TradePortal", AppLocalization.Language);
        _gameTitle = names.TryGetValue("mode" + Config.Mode, out var title) ? title : Config.Mode.ToString();
        var brand = string.IsNullOrWhiteSpace(Config.Hub.BotName) ? "TradeDex" : Config.Hub.BotName;
        lblTitle.Text = $"{brand}   ·   {TradeBot.Version}";
        panelTitleBar.AccessibleName = $"{_pageTitle} — {_gameTitle}";
        panelTitleBar.Invalidate();
    }

    private void UpdateBackgroundImage(ProgramMode mode)
    {
        var (region, starter) = mode switch
        {
            ProgramMode.SWSH => ("galar", 813),
            ProgramMode.BDSP => ("sinnoh", 393),
            ProgramMode.LA => ("hisui", 722),
            ProgramMode.LGPE => ("kanto", 133),
            ProgramMode.PLZA => ("lumiose", 152),
            _ => ("paldea", 906)
        };
        _scene = GetEmbeddedResourceImage($"PortalScenes.{region}.jpg");
        _starter = GetEmbeddedResourceImage($"PortalScenes.{starter}.png");
        _botsForm?.SelectGame(mode);
        ThemeManager.ApplyTheme(this, ThemeManager.CurrentThemeName);
    }

    public void SetUpdateNotification(bool isUpdateAvailable, string newVersion = "")
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => SetUpdateNotification(isUpdateAvailable, newVersion)));
            return;
        }
        _releaseName = isUpdateAvailable ? newVersion.Trim() : string.Empty;
        _release.Visible = _releaseName.Length != 0;
        if (_releaseName.Length != 0) _release.Text = AppLocalization.Format(LocalizationKeys.BotsUpdateNowTo, _releaseName);
        LayoutSidebar();
    }

    public void ApplyThemeArtwork()
    {
        pictureLogo.Image = _customLogo ?? (IsCuteTheme ? GetEmbeddedResourceImage("cute_logo.png") : null);
        pictureLogo.Invalidate();
        var p = ThemeManager.CurrentColors;
        CB_Themes.BackColor = p.Background;
        CB_Themes.ForeColor = p.ForeColor;
        _themeLabel.ForeColor = lblTitle.ForeColor = p.Muted;
        _release.GlowColor = p.Accent;
        btnClose.IconColor = btnMaximize.IconColor = btnMinimize.IconColor = p.Muted;
        UpdateHeader();
        SetupThemeAwareButtons();
        Invalidate(true);
    }

    public void SetupThemeAwareButtons()
    {
        var p = ThemeManager.CurrentColors;
        foreach (SectionButton button in new[] { btnBots, btnHub, btnLogs })
        {
            button.Selected = currentBtn == button;
            button.AccessibleDescription = button.Selected ? _pageTitle : null;
            button.Invalidate();
        }
        bool english = AppLocalization.Language == AppLanguage.English;
        foreach (var option in new[] { lblLangEn, lblLangEs })
        {
            bool selected = (option == lblLangEn) == english;
            if (option is FancyButton segment) segment.Primary = selected;
            option.ForeColor = selected ? p.Background : p.ForeColor;
            option.BackColor = selected ? p.Accent : p.Hover;
            option.FlatAppearance.MouseOverBackColor = ThemeManager.Shade(option.BackColor, .12f);
        }
    }

    private void ActivateButton(IconButton btn)
    {
        currentBtn = btn;
        UpdateHeader();
        SetupThemeAwareButtons();
    }

    // Small, interruptible slide. Child forms cannot use top-level opacity.
    private async void OpenChildForm(Form childForm)
    {
        if (activeForm == childForm && childForm.Visible) return;
        int visit = ++_navigation;
        bool animate = activeForm != null && SystemInformation.IsMenuAnimationEnabled;
        activeForm?.Hide();
        activeForm = childForm;
        if (childForm.Parent != panelMain)
        {
            childForm.TopLevel = false;
            childForm.FormBorderStyle = FormBorderStyle.None;
            panelMain.Controls.Add(childForm);
        }
        childForm.Dock = DockStyle.None;
        childForm.Bounds = panelMain.ClientRectangle;
        childForm.Left = animate ? Px(14) : 0;
        childForm.Show();
        childForm.BringToFront();
        if (animate)
        {
            var time = Stopwatch.StartNew();
            while (childForm.Left > 0)
            {
                await System.Threading.Tasks.Task.Delay(15);
                if (visit != _navigation || IsDisposed || childForm.IsDisposed) return;
                double remaining = 1 - Math.Min(1, time.Elapsed.TotalMilliseconds / 145);
                childForm.Left = (int)Math.Round(Px(14) * remaining * remaining * remaining);
            }
        }
        childForm.Dock = DockStyle.Fill;
    }

    private void DisposeDesktop()
    {
        _navigation++;
        AppLocalization.LanguageChanged -= OnDesktopLanguageChanged;
        _botMonitor.Dispose();
        languageToolTip?.Dispose();
        _customLogo?.Dispose();
        foreach (var image in embeddedResourceImages.Values) image.Dispose();
        embeddedResourceImages.Clear();
        _pageFont.Dispose();
        _headingFont.Dispose();
        _smallFont.Dispose();
    }

    private void PaintHeader(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = ThemeManager.CurrentColors;
        int w = panelTitleBar.ClientSize.Width, h = panelTitleBar.ClientSize.Height;
        if (w < 2 || h < 2) return;
        g.Clear(p.PanelBase);
        int left = Px(26), mid = h / 2;
        bool stadium = Config.Mode == ProgramMode.SWSH;
        string title = stadium ? _pageTitle.ToUpperInvariant() : _pageTitle;
        using var face = Config.Mode switch
        {
            ProgramMode.SWSH => new Font("Segoe UI", 20.5f, FontStyle.Bold | FontStyle.Italic),
            ProgramMode.LA => new Font("Georgia", 19.5f, FontStyle.Bold),
            ProgramMode.LGPE => new Font("Segoe UI", 22f, FontStyle.Bold),
            ProgramMode.PLZA => new Font("Bahnschrift", 22f, FontStyle.Bold),
            _ => null
        };
        var font = face ?? _pageFont;
        int maxTitle = Math.Max(Px(110), w - Px(242));
        int end = Math.Max(TextRenderer.MeasureText(g, title, font).Width, TextRenderer.MeasureText(g, _gameTitle, _headingFont).Width + Px(24));
        if (_scene != null)
            GameArtwork.DrawScene(g, _scene, w, h, left + Math.Min(maxTitle, end));
        var titleBox = new Rectangle(left - Px(2), mid - Px(34), maxTitle, Px(44));
        var old = g.TextRenderingHint;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var titleInk = new SolidBrush(p.ForeColor);
        using var format = new StringFormat(StringFormat.GenericTypographic)
        {
            LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };
        g.DrawString(title, font, titleInk, titleBox, format);
        g.TextRenderingHint = old;
        int d = Px(16), cy = mid + Px(20);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var accent = new SolidBrush(ThemeManager.GameAccent);
        using var ink = new SolidBrush(p.PanelBase);
        g.FillEllipse(accent, left, cy - d / 2, d, d);
        g.FillRectangle(ink, left, cy - 1, d, 2);
        g.FillEllipse(ink, left + d / 4, cy - d / 4, d / 2, d / 2);
        g.FillEllipse(accent, left + d * 3 / 8, cy - d / 8, d / 4, d / 4);
        TextRenderer.DrawText(g, _gameTitle, _headingFont, new Rectangle(left + d + Px(8), cy - Px(12), maxTitle, Px(24)),
            ThemeManager.GameAccent, TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

        GameArtwork.Decoration(g, w, h);
    }

    private void PaintPartner(object? sender, PaintEventArgs e)
    {
        if (_starter == null) return;
        int w = panelLeftSide.Width;
        int top = btnLogs.Bottom + Px(3);
        int bottom = (_releaseName.Length > 0 ? _release.Top : _themeLabel.Top) - Px(7);
        int size = Math.Min(Math.Min(w - Px(12), bottom - top), Px(204));
        if (size < Px(44)) return;
        GameArtwork.DrawPartner(e.Graphics, new Rectangle((w-size)/2, (top+bottom-size)/2, size, size), _starter);
    }

    private sealed class SectionButton : IconButton
    {
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal bool Selected { get; set; }
        private bool _hovering;

        public SectionButton()
        {
            DoubleBuffered = true;
            MouseEnter += (_, _) => { _hovering = true; Invalidate(); };
            MouseLeave += (_, _) => { _hovering = false; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = ThemeManager.CurrentColors;
            var g = e.Graphics;
            g.Clear(p.PanelBase);
            var fg = Selected ? ThemeManager.GameAccent : _hovering ? p.ForeColor : p.Muted;
            var bg = Selected ? ThemeManager.Blend(p.PanelBase, p.Accent, _hovering ? .2f : .13f) :
                _hovering ? p.Hover : p.PanelBase;
            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            if (Selected) GameArtwork.DrawSelection(g, rect, _hovering);
            else if (_hovering || (Focused && ShowFocusCues)) DesktopPaint.EntrySurface(g, rect, bg, Focused && ShowFocusCues, _hovering);
            int size = Px(22);
            DesktopPaint.Icon(g, IconChar, size, fg, Px(16), (Height - size) / 2);
            using var face = Config.Mode switch
            {
                ProgramMode.SWSH => new Font("Segoe UI", 10f, FontStyle.Bold | FontStyle.Italic),
                ProgramMode.LA => new Font("Georgia", 10f, FontStyle.Bold),
                _ => null
            };
            var text = Config.Mode == ProgramMode.SWSH ? Text.ToUpperInvariant() : Text;
            TextRenderer.DrawText(g, text, face ?? Font, new Rectangle(Px(49), 0, Width - Px(61), Height), fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            if (Selected && Config.Mode is ProgramMode.BDSP or ProgramMode.LGPE or ProgramMode.LA)
            {
                using var brush = new SolidBrush(ThemeManager.GameAccent);
                int end = Width - Px(16), mid = Height / 2;
                g.FillPolygon(brush, new[] { new Point(end - Px(7), mid - Px(5)), new Point(end, mid), new Point(end - Px(7), mid + Px(5)) });
            }
        }
    }
}
