using FontAwesome.Sharp;
using SysBot.Base;
using SysBot.Pokemon.Localization;
using SysBot.Pokemon.WinForms.Controls;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SysBot.Pokemon.WinForms;

public partial class BotController : UserControl
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public PokeBotState State { get; private set; } = new();
    private IPokeBotRunner? Runner;
    public EventHandler? Remove;
    public List<BotController> BotControls { get; } = new();
    private string _status = "DISCONNECTED";
    private readonly Panel _progressBarContainer = new();
    private readonly Panel _progressFill = new();
    private readonly Timer _progressAnimationTimer;
    private readonly Timer _holdTimer;
    private int _targetProgress;
    private int _currentProgress;
    private int _sparkleX;
    private bool _hovered;
    private bool _holdAt100;
    private bool _unknownConnection = true;

    private PictureBox? _pikachu;
    private float _pikachuX;
    private const float PikachuFollowEasing = 0.22f;
    private const float PikachuMaxStepPixels = 4.5f;
    private const float PikachuSnapDistancePixels = 0.35f;

    public BotController()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        InitializeComponent();
        RCMenu.VisibleChanged += (_, _) => btnActions.Invalidate();

        _progressBarContainer.Visible = false;
        _progressBarContainer.Controls.Add(_progressFill);
        _progressFill.Paint += PaintProgress;
        _progressBarContainer.Paint += PaintProgress;
        Controls.Add(_progressBarContainer);
        InitializePikachu();

        _progressAnimationTimer = new Timer(components) { Interval = 20 };
        _progressAnimationTimer.Tick += (_, _) => AnimateProgress();
        _holdTimer = new Timer(components) { Interval = 6000 };
        _holdTimer.Tick += (_, _) =>
        {
            _holdTimer.Stop();
            _holdAt100 = false;
            _targetProgress = 0;
        };

        foreach (Control child in Controls)
        {
            child.MouseEnter += TrackHover;
            child.MouseLeave += TrackHover;
        }
        MouseEnter += TrackHover;
        MouseLeave += TrackHover;
        AppLocalization.LanguageChanged += OnLanguageChanged;
        ApplyTheme();
        PerformLayout();
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => ApplyLocalization();

    public void ApplyTheme()
    {
        var colors = ThemeManager.CurrentColors;
        BackColor = colors.PanelBase;
        ForeColor = colors.ForeColor;
        lblLastLogTime.ForeColor = lblBotMeta.ForeColor = colors.Muted;
        lblConnectionInfo.ForeColor = ThemeManager.Blend(colors.Muted, colors.ForeColor, .55f);
        _progressBarContainer.BackColor = colors.Shadow;
        _progressFill.BackColor = _holdAt100 ? Color.FromArgb(74, 222, 128) : colors.Accent;
        RCMenu.BackColor = colors.PanelBase;
        ApplyLocalization();
        Invalidate(true);
    }

    // Both halves of the meter share the same origin, so the game's pattern stays
    // aligned as the fill animates and the window is resized.
    private void PaintProgress(object? sender, PaintEventArgs e)
    {
        if (sender is not Panel meter || meter.Width <= 0) return;
        var g = e.Graphics;
        if (meter == _progressFill)
        {
            using var shine = new LinearGradientBrush(
                new Rectangle(_sparkleX, 0, S(50), meter.Height),
                Color.FromArgb(0, Color.White), Color.FromArgb(160, Color.White), 0f);
            g.FillRectangle(shine, _sparkleX, 0, S(50), meter.Height);
        }

        var mode = Main.Config.Mode;
        int step = mode switch
        {
            ProgramMode.SWSH => S(12),
            ProgramMode.BDSP => S(16),
            ProgramMode.PLZA => S(28),
            ProgramMode.LGPE => S(14),
            _ => Math.Max(S(18), _progressBarContainer.Width / 10),
        };
        var ink = ThemeManager.CurrentColors.PanelBase;
        using var gap = new SolidBrush(ink);
        using var pen = new Pen(ink, S(2));
        int h = meter.Height;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int x = step; x < meter.Width; x += step)
        {
            switch (mode)
            {
                case ProgramMode.SWSH:
                    g.DrawLine(pen, x, -1, x - h, h + 1);
                    break;
                case ProgramMode.BDSP:
                    g.FillRectangle(gap, x - S(2), 0, S(2), h);
                    break;
                case ProgramMode.LA:
                    g.FillPolygon(gap, new Point[] { new(x - S(9), 0), new(x, 0), new(x - S(2), h / 2) });
                    break;
                case ProgramMode.PLZA:
                    g.DrawLines(pen, new Point[] { new(x - h, -1), new(x, h / 2), new(x - h, h + 1) });
                    break;
                case ProgramMode.LGPE:
                    g.FillEllipse(gap, x - S(3), S(1), S(3), S(3));
                    break;
                default:
                    g.FillRectangle(gap, x - S(1), h / 2, S(1), h);
                    break;
            }
        }
    }

    public void SetTradeProgress(int percent)
    {
        if (percent is >= 0 and <= 100) SetProgressValue(percent);
    }

    public void SetProgressValue(int percent)
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => SetProgressValue(percent));
            return;
        }
        _targetProgress = Math.Clamp(percent, 0, 100);
        if (_targetProgress != _currentProgress)
            _progressAnimationTimer.Start();
    }

    public void ResetProgress() => SetProgressValue(0);

    private void AnimateProgress()
    {
        if (!_holdAt100)
        {
            _currentProgress += Math.Clamp(_targetProgress - _currentProgress, -2, 2);
            if (_currentProgress == 100)
            {
                _holdAt100 = true;
                _holdTimer.Start();
            }
        }

        _progressBarContainer.Visible = _currentProgress > 0;
        _progressFill.Width = _progressBarContainer.Width * _currentProgress / 100;
        _progressFill.BackColor = _holdAt100 ? Color.FromArgb(74, 222, 128) : ThemeManager.CurrentColors.Accent;
        _sparkleX = _sparkleX > _progressFill.Width ? -S(50) : _sparkleX + S(6);
        _progressFill.Invalidate();
        UpdatePikachuPosition();
        if (_currentProgress == 0)
            _progressAnimationTimer.Stop();
    }

    // Loads the embedded Pikachu running GIF (if present) and parents it to the card so
    // it animates over the progress bar. Failing silently if the resource isn't shipped
    // keeps the redesign backwards-compatible with builds where the user hasn't dropped
    // the GIF into Resources\ yet.
    //
    // Implementation detail: GDI+ requires the source stream to stay alive for the entire
    // lifetime of the Image. We copy the embedded resource into a MemoryStream that we
    // keep referenced as a class field — disposing it would invalidate the Image and the
    // PictureBox would render the standard "broken image" red X.
    private System.IO.MemoryStream? _pikachuStream;

    private void InitializePikachu()
    {
        try
        {
            var assembly = System.Reflection.Assembly.GetExecutingAssembly();
            const string resourceName = "SysBot.Pokemon.WinForms.Resources.pikachu_running.gif";
            using var source = assembly.GetManifestResourceStream(resourceName);
            if (source == null)
            {
                Debug.WriteLine($"[Pikachu] Embedded resource '{resourceName}' not found. Available: " +
                    string.Join(", ", assembly.GetManifestResourceNames()));
                return;
            }

            // Copy into a long-lived MemoryStream so the underlying buffer stays valid
            // for ImageAnimator.
            _pikachuStream = new System.IO.MemoryStream();
            source.CopyTo(_pikachuStream);
            _pikachuStream.Position = 0;

            var img = Image.FromStream(_pikachuStream);

            _pikachu = new PictureBox
            {
                Image = img,
                Size = new Size(S(22), S(22)),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Visible = false,
                TabStop = false,
            };
            Controls.Add(_pikachu);
            _pikachu.BringToFront();
            // Let mouse events fall through to the underlying card so clicking on Pikachu
            // still selects the row.
            _pikachu.Click += SelectRow;

            // PictureBox handles animated GIF frame updates itself. Avoid manually
            // driving ImageAnimator here because repeated invalidation can make the
            // sprite look like it is restarting while parked at the progress edge.
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Pikachu] Failed to initialize: {ex.Message}");
            _pikachu = null;
        }
    }

    private void UpdatePikachuPosition()
    {
        if (_pikachu == null || _progressBarContainer == null) return;

        int totalWidth = _progressBarContainer.Width;
        if (totalWidth <= 0)
        {
            SetPikachuVisible(false);
            return;
        }

        int fillWidth = (totalWidth * _currentProgress) / 100;
        float targetX = Math.Clamp(_progressBarContainer.Left + fillWidth - (_pikachu.Width / 2f), 0, Math.Max(0, Width - _pikachu.Width));

        if (_currentProgress <= 0 || !_pikachu.Visible)
        {
            _pikachuX = targetX;
        }
        else
        {
            float delta = targetX - _pikachuX;
            float distance = Math.Abs(delta);

            if (distance <= PikachuSnapDistancePixels)
            {
                _pikachuX = targetX;
            }
            else
            {
                float easedStep = Math.Min(distance * PikachuFollowEasing, PikachuMaxStepPixels);
                _pikachuX += Math.Sign(delta) * easedStep;
            }
        }

        int y = _progressBarContainer.Top - _pikachu.Height;
        SetPikachuVisible(_currentProgress > 0);
        _pikachu.Location = new Point((int)Math.Round(_pikachuX), y);
    }

    private void SetPikachuVisible(bool visible)
    {
        if (_pikachu != null && _pikachu.Visible != visible)
            _pikachu.Visible = visible;
    }

    private void ClearCommands()
    {
        while (RCMenu.Items.Count > 0)
        {
            var old = RCMenu.Items[0];
            RCMenu.Items.RemoveAt(0);
            var icon = old.Image;
            old.Image = null;
            old.Dispose();
            icon?.Dispose();
        }
    }

    private void ApplyLocalization()
    {
        btnActions.Text = AppLocalization.Get(LocalizationKeys.BotActions);
        btnActions.AccessibleName = btnActions.Text;
        if (_unknownConnection)
            lblConnectionName.Text = AppLocalization.Get(LocalizationKeys.BotUnknownConnection);
        UpdateStatusUI(_status);
        ClearCommands();
        AddMenuItem(LocalizationKeys.BotMenuStart, IconChar.Play, BotControlCommand.Start);
        AddMenuItem(LocalizationKeys.BotMenuStop, IconChar.Stop, BotControlCommand.Stop);
        AddMenuItem(LocalizationKeys.BotMenuIdle, IconChar.Pause, BotControlCommand.Idle);
        AddMenuItem(LocalizationKeys.BotMenuResume, IconChar.Forward, BotControlCommand.Resume);
        RCMenu.Items.Add(new ToolStripSeparator());
        AddMenuItem(LocalizationKeys.BotMenuRestart, IconChar.RotateRight, BotControlCommand.Restart);
        AddMenuItem(LocalizationKeys.BotMenuRebootStop, IconChar.PowerOff, BotControlCommand.RebootAndStop);
        RCMenu.Items.Add(new ToolStripSeparator());
        AddMenuItem(LocalizationKeys.BotMenuScreenOn, IconChar.Sun, BotControlCommand.ScreenOn);
        AddMenuItem(LocalizationKeys.BotMenuScreenOff, IconChar.Moon, BotControlCommand.ScreenOff);
        RCMenu.Items.Add(new ToolStripSeparator());
        AddMenuItem(LocalizationKeys.BotMenuRemove, IconChar.Trash, BotControlCommand.None);
    }

    private sealed class CommandMenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            => e.Graphics.Clear(ThemeManager.CurrentColors.PanelBase);

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var border = new Pen(ThemeManager.CurrentColors.Shadow);
            e.Graphics.DrawRectangle(border, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var border = new Pen(ThemeManager.CurrentColors.Shadow);
            e.Graphics.DrawLine(border, S(6), e.Item.Height / 2, e.Item.Width - S(6), e.Item.Height / 2);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var rect = new Rectangle(Point.Empty, e.Item.Size);
            using var surface = new SolidBrush(ThemeManager.CurrentColors.PanelBase);
            e.Graphics.FillRectangle(surface, rect);
            if (e.Item.Selected && e.Item.Enabled)
                DesktopPaint.MenuSelection(e.Graphics, Rectangle.Inflate(rect, -S(2), -S(1)));
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var colors = ThemeManager.CurrentColors;
            e.TextColor = !e.Item.Enabled ? colors.Muted : e.Item.Selected ? colors.ForeColor : e.Item.ForeColor;
            base.OnRenderItemText(e);
        }
    }

    private void AddMenuItem(string key, IconChar icon, BotControlCommand cmd)
    {
        var colors = ThemeManager.CurrentColors;
        Color color = cmd switch
        {
            BotControlCommand.Start => Color.FromArgb(102, 230, 183),
            BotControlCommand.Stop or BotControlCommand.None => Color.FromArgb(255, 137, 142),
            _ => colors.ForeColor,
        };
        var item = new ToolStripMenuItem(AppLocalization.Get(key))
        {
            Tag = cmd,
            ForeColor = color,
            Image = FormsIconHelper.ToBitmap(icon, IconFont.Solid, S(16), color, 0, FlipOrientation.Normal),
            Padding = new Padding(0, S(5), 0, S(5)),
        };
        if (cmd == BotControlCommand.None)
            item.Click += (_, _) => TryRemove();
        else
            item.Click += (_, _) => SendCommand(cmd);
        RCMenu.Items.Add(item);
    }

    public void Initialize(IPokeBotRunner runner, PokeBotState cfg)
    {
        Runner = runner;
        State = cfg;
        ReloadStatus();
    }

    public bool IsRunning()
    {
        return _status.Equals("RUNNING", StringComparison.OrdinalIgnoreCase);
    }

    public void UpdateLastLogTime(DateTime time)
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => UpdateLastLogTime(time));
            return;
        }
        lblLastLogTime.Text = time.ToString("t", CultureInfo.CurrentCulture);
    }

    public void ReloadStatus(BotSource<PokeBotState>? botSource = null)
    {
        if (Disposing || IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => ReloadStatus(botSource));
            return;
        }
        botSource ??= GetBotSafely();
        if (botSource?.Bot is not { } bot) return;

        string status = bot.Connection == null ? "DISCONNECTED"
                      : botSource.IsPaused ? "PAUSED"
                      : botSource.IsRunning ? "RUNNING"
                      : "STOPPED";
        UpdateStatusUI(status);
        var connection = State.Connection;
        string endpoint = connection.Protocol == SwitchProtocol.USB ? $"USB-{connection.Port}"
            : connection.IP?.Contains(':') == true ? $"[{connection.IP}]:{connection.Port}" : $"{connection.IP}:{connection.Port}";

        // When a trainer signs in, the runner replaces the address label with the trainer ID.
        var label = bot.Connection?.Label;
        _unknownConnection = string.IsNullOrWhiteSpace(label) && string.IsNullOrWhiteSpace(connection.IP) && connection.Protocol == SwitchProtocol.WiFi;
        lblConnectionName.Text = _unknownConnection ? AppLocalization.Get(LocalizationKeys.BotUnknownConnection)
            : string.IsNullOrWhiteSpace(label) || label == connection.IP || label == endpoint ? endpoint : $"{label}   ·   {endpoint}";
        lblConnectionInfo.Text = bot.LastLogged?.Trim() ?? string.Empty;
        SetBotMetaDisplay(State.InitialRoutine.ToString(), bot.LastTime);
    }

    private void SetBotMetaDisplay(string routine, DateTime lastTime)
    {
        lblBotMeta.Text = $"{State.Connection.Protocol}   ·   {routine}";
        UpdateLastLogTime(lastTime);
    }

    private void UpdateStatusUI(string status)
    {
        _status = status.ToUpperInvariant();
        var colors = ThemeManager.CurrentColors;
        var color = _status switch
        {
            "RUNNING" => Color.FromArgb(97, 225, 176),
            "PAUSED" or "REBOOTING" or "STOPPING" => Color.FromArgb(255, 202, 104),
            "STOPPED" or "DISCONNECTED" or "ERROR" => Color.FromArgb(255, 137, 142),
            _ => colors.Muted
        };
        lblStatus.Text = _status switch
        {
            "RUNNING" => AppLocalization.Get(LocalizationKeys.BotStatusRunning),
            "PAUSED" => AppLocalization.Get(LocalizationKeys.BotStatusPaused),
            "STOPPED" => AppLocalization.Get(LocalizationKeys.BotStatusStopped),
            "DISCONNECTED" => AppLocalization.Get(LocalizationKeys.BotStatusDisconnected),
            "STOPPING" => AppLocalization.Get(LocalizationKeys.BotStatusStopping),
            "IDLING" => AppLocalization.Get(LocalizationKeys.BotStatusIdling),
            "IDLE" => AppLocalization.Get(LocalizationKeys.BotStatusIdle),
            "REBOOTING" => AppLocalization.Get(LocalizationKeys.BotStatusRebooting),
            "ERROR" => AppLocalization.Get(LocalizationKeys.BotStatusError),
            _ => AppLocalization.Get(LocalizationKeys.BotStatusUnknown),
        };
        lblStatus.ForeColor = color;
        lblStatus.BackColor = ThemeManager.Blend(colors.PanelBase, color, .12f);
    }

    public void TryRemove()
    {
        GetBot().Stop();
        Remove?.Invoke(this, EventArgs.Empty);
    }

    public void SendCommand(BotControlCommand cmd)
    {
        if (Runner?.Config.SkipConsoleBotCreation != false)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.NoBotsWereCreatedBecause_0329668BFC), "Hub");
            return;
        }

        var bot = GetBot();
        switch (cmd)
        {
            case BotControlCommand.Idle: bot.Pause(); break;
            case BotControlCommand.Start: Runner.InitializeStart(); bot.Start(); break;
            case BotControlCommand.Stop: bot.Stop(); break;
            case BotControlCommand.Resume: bot.Resume(); break;
            case BotControlCommand.Restart:
                if (WinFormsUtil.Prompt(MessageBoxButtons.YesNo, AppLocalization.Get(LocalizationKeys.BotRestartConnectionPrompt)) != DialogResult.Yes)
                    return;
                Runner.InitializeStart(); bot.Restart(); break;
            case BotControlCommand.RebootAndStop: bot.RebootAndStop(); break;

            case BotControlCommand.ScreenOn:
                _ = Task.Run(() => BotControlCommandExtensions.SendScreenState(State.Connection.IP, true));
                break;
            case BotControlCommand.ScreenOff:
                _ = Task.Run(() => BotControlCommandExtensions.SendScreenState(State.Connection.IP, false));
                break;

            default:
                WinFormsUtil.Alert(AppLocalization.Get(LocalizationKeys.BotUnsupportedCommand));
                break;
        }
    }

    private void BtnActions_Click(object? sender, EventArgs e)
    {
        if (RCMenu.Items.Count > 0)
            RCMenu.Show(btnActions, new Point(btnActions.Width, btnActions.Height + S(4)), ToolStripDropDownDirection.BelowLeft);
    }

    private void RcMenuOnOpening(object? sender, CancelEventArgs e)
    {
        var bot = GetBotSafely();

        foreach (ToolStripItem item in RCMenu.Items)
        {
            if (item is ToolStripMenuItem mi && mi.Tag is BotControlCommand cmd && cmd != BotControlCommand.None)
            {
                mi.Enabled = cmd.IsUsable(bot?.IsRunning == true, bot?.IsPaused == true);
            }
        }
    }

    public BotSource<PokeBotState> GetBot()
    {
        if (Runner == null) throw new ArgumentNullException(nameof(Runner));
        var bot = Runner.GetBot(State) ?? throw new ArgumentNullException("bot");
        return bot;
    }

    private void ShowRecoveryStatus(object? sender, EventArgs e)
    {
        var bot = GetBot();
        if (bot is null)
        {
            SysBot.Pokemon.WinForms.Controls.ThemedMessageBox.Show(AppLocalization.Get(LocalizationKeys.BotNotFound), AppLocalization.Get(LocalizationKeys.BotRecoveryStatusTitle), MessageBoxButtons.OK, SysBot.Pokemon.WinForms.Controls.ThemedMessageIcon.Info);
            return;
        }

        var recoveryState = bot.GetRecoveryState();
        if (recoveryState is null)
        {
            SysBot.Pokemon.WinForms.Controls.ThemedMessageBox.Show(AppLocalization.Get(LocalizationKeys.BotRecoveryNotEnabled), AppLocalization.Get(LocalizationKeys.BotRecoveryStatusTitle), MessageBoxButtons.OK, SysBot.Pokemon.WinForms.Controls.ThemedMessageIcon.Info);
            return;
        }

        var status = AppLocalization.Format(LocalizationKeys.BotRecoveryStatusBody,
            bot.Bot.Connection.Name,
            bot.IsRunning ? AppLocalization.Get(LocalizationKeys.BotStatusRunning) : AppLocalization.Get(LocalizationKeys.BotStatusStopped),
            recoveryState.ConsecutiveFailures,
            recoveryState.CrashHistory.Count,
            recoveryState.IsRecovering ? AppLocalization.Get(LocalizationKeys.CommonYes) : AppLocalization.Get(LocalizationKeys.CommonNo));

        if (recoveryState.LastRecoveryAttempt is not null)
        {
            status += $"Last Recovery: {recoveryState.LastRecoveryAttempt.Value:yyyy-MM-dd HH:mm:ss}\n";
        }

        if (recoveryState.CrashHistory.Count > 0)
        {
            var lastCrash = recoveryState.CrashHistory.OrderByDescending(c => c).FirstOrDefault();
            if (lastCrash != default)
            {
                status += $"Last Crash: {lastCrash:yyyy-MM-dd HH:mm:ss}\n";
            }
        }

        SysBot.Pokemon.WinForms.Controls.ThemedMessageBox.Show(status, AppLocalization.Get(LocalizationKeys.BotRecoveryStatusTitle), MessageBoxButtons.OK, SysBot.Pokemon.WinForms.Controls.ThemedMessageIcon.Info);
    }

    public string ReadBotState()
    {
        try
        {
            var botSource = GetBot();
            if (botSource is null)
                return "ERROR";

            var bot = botSource.Bot;
            if (bot is null)
                return "ERROR";

            if (!botSource.IsRunning)
                return "STOPPED";

            if (botSource.IsStopping)
                return "STOPPING";

            if (botSource.IsPaused)
            {
                if (bot.Config?.CurrentRoutineType != PokeRoutineType.Idle)
                    return "IDLING";
                else
                    return "IDLE";
            }

            if (botSource.IsRunning && !bot.Connection.Connected)
                return "REBOOTING";

            var cfg = bot.Config;
            if (cfg == null)
                return "UNKNOWN";

            if (cfg.CurrentRoutineType == PokeRoutineType.Idle)
                return "IDLE";

            if (botSource.IsRunning && bot.Connection.Connected)
                return cfg.CurrentRoutineType.ToString();

            return "UNKNOWN";
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorReadingBotState_0D1ED9055E, new object?[] { ex.Message }), "BotController");
            return "ERROR";
        }
    }

    public void ReadAllBotStates()
    {
        foreach (var bot in BotControls)
            bot.ReloadStatus();
    }

    private BotSource<PokeBotState>? GetBotSafely()
    {
        try
        {
            return Runner != null ? Runner.GetBot(State) : null;
        }
        catch
        {
            return null;
        }
    }

    public enum BotControlCommand
    {
        None,
        Start,
        Stop,
        Idle,
        Resume,
        Restart,
        RebootAndStop,
        ScreenOn,
        ScreenOff
    }
}
