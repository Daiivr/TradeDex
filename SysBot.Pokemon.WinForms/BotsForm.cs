using FontAwesome.Sharp;
using SysBot.Base;
using SysBot.Pokemon.Localization;
using SysBot.Pokemon.WinForms.Controls;
using SysBot.Pokemon.WinForms.Helpers;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using static DesktopPaint;

namespace SysBot.Pokemon.WinForms
{
    public partial class BotsForm : Form
    {
        private bool _isInitializing = false;

        public PictureBox ImageOverlay = null!;
        public FlowLayoutPanel BotPanel => _FLP_Bots;

        public Button StartButton => _B_Start;
        public Button StopButton => _B_Stop;
        public Button RebootStopButton => _B_RebootStop;
        public Button UpdateButton => _updater;
        public Button AddBotButton => _B_New;
        public TextBox IPBox => _TB_IP.Inner;
        // FlatNumericUpDown now exposes Value/Minimum/Maximum directly, so callers that
        // used to talk to a NumericUpDown can talk to the wrapper unchanged.
        public FlatNumericUpDown PortBox => _NUD_Port;

        public ComboBox ProtocolBox => _CB_Protocol;
        public ComboBox RoutineBox => _CB_Routine;

        private readonly List<BotController> BotControls = new();

        private FancyButton _B_Start = null!;
        private FancyButton _B_Stop = null!;
        private FancyButton _B_RebootStop = null!;
        private FancyButton _updater = null!;
        private FancyButton _B_New = null!;
        private FancyButton _B_Reload = null!;
        private ToolTip _toolTips = null!;

        private FlatTextBox _TB_IP = null!;
        private FlatNumericUpDown _NUD_Port = null!;

        private ComboBox _CB_Protocol = null!;
        private ComboBox _CB_Routine = null!;
        private ComboBox _CB_GameMode = null!;

        private FlowLayoutPanel _FLP_Bots = null!;
        private readonly Label[] _captions = new Label[5];
        private readonly Label _roster = new() { AutoSize = true, Font = new Font("Segoe UI Semibold", 13F) };
        private readonly Label _total = new() { TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI Semibold", 9F) };
        private readonly Panel _rule = new();
        private readonly Panel _connection = new() { Padding = Padding.Empty };
        private readonly Panel _empty = new();
        private bool _sizingRows;

        public BotsForm()
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            DoubleBuffered = true;
            ClientSize = new Size(Px(860), Px(540));
            InitializeControls();
            SelectGame(Main.Config.Mode);
            _CB_Protocol.SelectedValue = (int)SwitchProtocol.WiFi;
            _CB_Routine.SelectedValue = (int)PokeRoutineType.FlexTrade;
        }

        private void InitializeControls()
        {
            SuspendLayout();
            _toolTips = new ToolTip { AutoPopDelay = 4500, InitialDelay = 450, ReshowDelay = 150, ShowAlways = true };
            _B_Start = new FancyButton { Glyph = IconChar.Play, Primary = true, TabIndex = 0 };
            _B_Stop = new FancyButton { Glyph = IconChar.Stop, GlowColor = Color.FromArgb(255, 126, 138), TabIndex = 1 };
            _B_RebootStop = new FancyButton { Glyph = IconChar.RotateRight, TabIndex = 2 };
            _updater = new FancyButton { Glyph = IconChar.CloudArrowDown, Quiet = true, TabIndex = 3 };
            _B_Reload = new FancyButton { Glyph = IconChar.ArrowsRotate, Quiet = true, TabIndex = 4 };
            _B_Reload.Click += (_, _) => RestartApplication();

            _TB_IP = new FlatTextBox { Text = "192.168.0.1", TabIndex = 0 };
            _NUD_Port = new FlatNumericUpDown { Maximum = 65535, Minimum = 0, Value = 6000, TabIndex = 1 };
            _CB_Protocol = Picker(2);
            _CB_Protocol.DataSource = Enum.GetValues<SwitchProtocol>().Select(z => new { Text = z.ToString(), Value = (int)z }).ToArray();
            _CB_Protocol.SelectedValue = (int)SwitchProtocol.WiFi;
            _CB_Routine = Picker(3);
            _CB_Routine.DropDownWidth = Px(218);
            _CB_Routine.DataSource = Enum.GetValues<PokeRoutineType>().Select(z => new { Text = z.ToString(), Value = (int)z }).ToArray();
            _CB_Routine.SelectedValue = (int)PokeRoutineType.FlexTrade;
            _CB_GameMode = Picker(4);
            _CB_GameMode.Items.AddRange(new object[] { "SWSH", "BDSP", "PLA", "SV", "LGPE", "PLZA" });
            _CB_GameMode.SelectedIndexChanged += CB_GameMode_SelectedIndexChanged;
            _B_New = new FancyButton { Glyph = IconChar.Plus, TabIndex = 5 };

            _connection.TabIndex = 5;
            _connection.Paint += (_, e) =>
            {
                var p = ThemeManager.CurrentColors;
                e.Graphics.Clear(p.Background);
                DesktopPaint.PanelSurface(e.Graphics, new Rectangle(0, 0, _connection.Width - 1, _connection.Height - 1), p.PanelBase, p.Shadow);
            };
            _connection.Resize += (_, _) => _connection.Invalidate();
            for (int i = 0; i < _captions.Length; i++)
            {
                _captions[i] = new Label { AutoSize = true, Font = new Font("Segoe UI Semibold", 9.5F) };
                _connection.Controls.Add(_captions[i]);
            }
            _connection.Controls.AddRange(new Control[] { _TB_IP, _NUD_Port, _CB_Protocol, _CB_Routine, _CB_GameMode, _B_New });
            _FLP_Bots = new FlowLayoutPanel
            {
                TabIndex = 6, AutoScroll = true, BorderStyle = BorderStyle.None, WrapContents = false,
                FlowDirection = FlowDirection.TopDown, Padding = Padding.Empty, Margin = Padding.Empty
            };
            DarkScrollHelper.Apply(_FLP_Bots);
            _FLP_Bots.Layout += (_, _) => SizeRows();
            _FLP_Bots.ClientSizeChanged += (_, _) => SizeRows();
            _FLP_Bots.ControlAdded += (_, _) => UpdateRoster();
            _FLP_Bots.ControlRemoved += (_, _) => UpdateRoster();
            _empty.Paint += PaintEmpty;
            _empty.Resize += (_, _) => _empty.Invalidate();
            _total.Paint += (_, e) =>
            {
                var p = ThemeManager.CurrentColors;
                var g = e.Graphics;
                var box = new Rectangle(0, 0, _total.Width - 1, _total.Height - 1);
                var tint = ThemeManager.Blend(p.Background, p.Accent, .13f);
                DesktopPaint.Chip(g, box, tint);
                TextRenderer.DrawText(g, _total.Text, _total.Font, box, p.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            Controls.AddRange(new Control[] { _B_Start, _B_Stop, _B_RebootStop, _updater, _B_Reload, _connection, _roster, _total, _rule, _empty, _FLP_Bots });
            ApplyLocalization();
            ApplyTheme();
            UpdateRoster();
            Resize += (_, _) => LayoutWorkspace();
            ResumeLayout();
            LayoutWorkspace();
        }

        private static FlatComboBox Picker(int index) => new()
        {
            DisplayMember = "Text", ValueMember = "Value", TabIndex = index,
            ItemHeight = Px(36) - 6, Font = new Font("Segoe UI", 9.5F)
        };

        private void LayoutWorkspace()
        {
            if (_FLP_Bots == null || ClientSize.Width < 50 || ClientSize.Height < 50) return;
            bool compact = ClientSize.Height < Px(425);
            int x = ClientSize.Width < Px(780) ? Px(16) : Px(24);
            int w = ClientSize.Width - x * 2, y = compact ? Px(9) : Px(18);
            int h = compact ? Px(37) : Px(42);
            int gap = Px(8);
            int unit = Math.Min(Px(133), (w - 4 * gap) / 5);
            _B_Start.SetBounds(x, y, unit, h);
            _B_Stop.SetBounds(_B_Start.Right + gap, y, unit, h);
            _B_RebootStop.SetBounds(_B_Stop.Right + gap, y, unit, h);
            _B_Reload.SetBounds(x + w - unit, y, unit, h);
            _updater.SetBounds(_B_Reload.Left - unit - gap, y, unit, h);

            int gutter = compact ? Px(10) : Px(15);
            int top = gutter + Px(22), fieldHeight = _CB_Protocol.Height;
            _connection.SetBounds(x, y + h + gutter, w, top + fieldHeight + gutter);
            int inner = w - gutter * 2;
            int space = w < Px(760) ? Px(8) : Px(12);
            int width = inner - 5 * space;
            int port = Math.Clamp(width * 13 / 100, Px(94), Px(110));
            int protocol = Math.Max(Px(91), width * 15 / 100);
            int game = Math.Max(Px(84), width * 13 / 100);
            int add = Math.Clamp(width / 5, Px(132), Px(176));
            int ip = (width - add - port - protocol - game) / 2;
            int routine = width - add - ip - port - protocol - game;
            int left = gutter;
            void Place(Control control, int index, int size)
            {
                _captions[index].Location = new Point(left + Px(1), gutter - Px(2));
                control.SetBounds(left, top, size, fieldHeight);
                left += size + space;
            }
            Place(_TB_IP, 0, ip);
            Place(_NUD_Port, 1, port);
            Place(_CB_Protocol, 2, protocol);
            Place(_CB_Routine, 3, routine);
            Place(_CB_GameMode, 4, game);
            _B_New.SetBounds(left - 1, top - 1, add + 2, fieldHeight + 2);
            y = _connection.Bottom + (compact ? Px(8) : Px(16));
            _roster.Location = new Point(x - 3, y);
            _total.SetBounds(_roster.Right + Px(8), y + (_roster.Height - Px(21)) / 2, Px(30), Px(21));
            _rule.SetBounds(_total.Right + Px(13), y + _roster.Height / 2, Math.Max(0, x + w - _total.Right - Px(13)), 1);
            int listTop = _roster.Bottom + (compact ? Px(7) : Px(12));
            _FLP_Bots.SetBounds(x, listTop, w, Math.Max(0, ClientSize.Height - listTop - Px(10)));
            _empty.Bounds = _FLP_Bots.Bounds;
            SizeRows();
        }

        private void PaintEmpty(object? sender, PaintEventArgs e)
        {
            var p = ThemeManager.CurrentColors;
            var g = e.Graphics;
            int w = _empty.Width, h = _empty.Height;
            int mid = h / 2 + (h > Px(138) ? Px(18) : 0);
            if (h > Px(138))
            {
                var tile = new Rectangle(w/2 - Px(34), mid - Px(73), Px(68), Px(43));
                DesktopPaint.PanelSurface(g, tile, p.PanelBase, p.Shadow);
                DesktopPaint.Icon(g, IconChar.Gamepad, Px(34), p.Accent, w/2 - Px(17), tile.Y + Px(5));
            }
            const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, _empty.AccessibleName, _roster.Font, new Rectangle(0, mid - Px(19), w, Px(26)), p.ForeColor, flags);
            TextRenderer.DrawText(g, _empty.AccessibleDescription, _B_New.Font, new Rectangle(0, mid + Px(10), w, Px(22)), p.Muted, flags);
        }

        private void SizeRows()
        {
            if (_sizingRows || _FLP_Bots.IsDisposed) return;
            _sizingRows = true;
            try
            {
                // Base the gutter on the full height so a newly inserted row cannot cause
                // the horizontal and vertical scroll bars to keep each other visible.
                int rowsHeight = _FLP_Bots.Controls.OfType<BotController>().Sum(c => c.Height + c.Margin.Vertical);
                int gutter = rowsHeight > _FLP_Bots.Height ? SystemInformation.VerticalScrollBarWidth + Px(5) : 0;
                int width = Math.Max(1, _FLP_Bots.Width - gutter - _FLP_Bots.Padding.Horizontal);
                foreach (var row in _FLP_Bots.Controls.OfType<BotController>())
                    row.Width = width - row.Margin.Horizontal;
            }
            finally { _sizingRows = false; }
        }

        private void UpdateRoster()
        {
            if (Disposing || IsDisposed) return;
            int count = _FLP_Bots.Controls.OfType<BotController>().Count();
            _total.Text = count.ToString();
            _empty.Visible = count == 0;
            _FLP_Bots.Visible = count > 0;
            _B_Start.Enabled = _B_Stop.Enabled = _B_RebootStop.Enabled = count > 0;
            _B_New.Primary = count == 0;
            _B_New.GlowColor = count == 0 ? Color.Empty : ThemeManager.CurrentColors.Accent;
            _B_New.Invalidate();
            SizeRows();
        }

        public void ApplyTheme()
        {
            var p = ThemeManager.CurrentColors;
            BackColor = _empty.BackColor = _FLP_Bots.BackColor = p.Background;
            _roster.ForeColor = p.ForeColor;
            _rule.BackColor = p.Shadow;
            _empty.ForeColor = p.Muted;
            _connection.BackColor = p.PanelBase;
            _B_New.GlowColor = _B_New.Primary ? Color.Empty : p.Accent;
            foreach (var label in _captions) label.ForeColor = p.Muted;
            foreach (var box in new Control[] { _TB_IP, _NUD_Port, _CB_Protocol, _CB_Routine, _CB_GameMode })
            {
                box.BackColor = p.Background;
                box.ForeColor = p.ForeColor;
            }
            _NUD_Port.PerformLayout();
            foreach (var row in _FLP_Bots.Controls.OfType<BotController>()) row.ApplyTheme();
            Invalidate(true);
        }

        public void ApplyLocalization()
        {
            Text = AppLocalization.Get(LocalizationKeys.NavBots);
            _roster.Text = AppLocalization.Get(LocalizationKeys.DesktopBotList);
            _empty.AccessibleName = AppLocalization.Get(LocalizationKeys.DesktopEmptyTitle);
            _empty.AccessibleDescription = AppLocalization.Get(LocalizationKeys.DesktopEmptyHelp);
            _empty.Invalidate();
            var keys = new[] { LocalizationKeys.DesktopAddress, LocalizationKeys.DesktopPort, LocalizationKeys.DesktopProtocol, LocalizationKeys.DesktopRoutine, LocalizationKeys.DesktopGame };
            Control[] fields = { _TB_IP.Inner, _NUD_Port.Inner, _CB_Protocol, _CB_Routine, _CB_GameMode };
            for (int i = 0; i < _captions.Length; i++)
                fields[i].AccessibleName = _captions[i].Text = AppLocalization.Get(keys[i]);

            void Set(Button button, string label, string help)
            {
                button.Text = AppLocalization.Get(label);
                button.AccessibleDescription = AppLocalization.Get(help);
                _toolTips.SetToolTip(button, button.AccessibleDescription);
            }
            Set(_B_Start, LocalizationKeys.BotsStart, LocalizationKeys.BotsStartTooltip);
            Set(_B_Stop, LocalizationKeys.BotsStop, LocalizationKeys.BotsStopTooltip);
            Set(_B_RebootStop, LocalizationKeys.BotsReboot, LocalizationKeys.BotsRebootTooltip);
            Set(_updater, LocalizationKeys.BotsUpdate, LocalizationKeys.BotsUpdateTooltip);
            Set(_B_Reload, LocalizationKeys.BotsReload, LocalizationKeys.BotsReloadTooltip);
            Set(_B_New, LocalizationKeys.DesktopAddBot, LocalizationKeys.BotsNewTooltip);
            LayoutWorkspace();
        }

        internal void SelectGame(ProgramMode mode)
        {
            _isInitializing = true;
            try { _CB_GameMode.SelectedItem = mode == ProgramMode.LA ? "PLA" : mode.ToString(); }
            finally { _isInitializing = false; }
        }

        private void CB_GameMode_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_isInitializing || _CB_GameMode.SelectedItem is not string code || Main.Instance == null) return;
            if (!Enum.TryParse<ProgramMode>(code == "PLA" ? "LA" : code, out var next)) return;
            try { Main.Instance.SwitchGameMode(next); }
            catch (Exception ex)
            {
                ThemedMessageBox.Show(AppLocalization.Format(LocalizationKeys.BotsFailedSwitchMode, ex.Message),
                    AppLocalization.Get(LocalizationKeys.DialogErrorTitle), MessageBoxButtons.OK, ThemedMessageIcon.Error);
            }
            finally { SelectGame(Main.Config.Mode); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _toolTips?.Dispose();
            base.Dispose(disposing);
        }

        private void RestartApplication()
        {
            string exePath = Application.ExecutablePath;

            try
            {
                // Start a new instance
                System.Diagnostics.Process.Start(exePath);
            }
            catch (Exception ex)
            {
                SysBot.Pokemon.WinForms.Controls.ThemedMessageBox.Show(AppLocalization.Format(LocalizationKeys.BotsFailedRestart, ex.Message), icon: SysBot.Pokemon.WinForms.Controls.ThemedMessageIcon.Error);
                return;
            }

            // Kill current one
            Application.Exit();
        }

        public void AddNewBot(IPokeBotRunner runner, PokeBotState cfg)
        {
            if (cfg == null)
                return;

            var controller = new BotController();
            controller.Initialize(runner, cfg);
            controller.Remove += (_, _) => RemoveBot(controller);
            controller.Click += (_, _) => LoadBotSettingsToUI(cfg);

            // Add and finalize
            _FLP_Bots.Controls.Add(controller);
            _FLP_Bots.SetFlowBreak(controller, true);
            BotControls.Add(controller);

            _FLP_Bots.PerformLayout();
            _FLP_Bots.Update();

            var source = runner.GetBot(cfg);
            if (source?.Bot?.Connection != null)
            {
                BotControllerManager.RegisterController(source.Bot.Connection.Label, controller);
            }
            else
            {
                Debug.WriteLine("Warning: could not register controller – missing bot or connection info.");
            }
        }

        private void RemoveBot(BotController controller)
        {
            _FLP_Bots.Controls.Remove(controller);
            BotControls.Remove(controller);
            controller.Dispose();
        }

        public void ReadAllBotStates()
        {
            foreach (var bot in BotControls)
                bot.ReloadStatus();
        }

        private void LoadBotSettingsToUI(PokeBotState cfg)
        {
            var details = cfg.Connection;
            _TB_IP.Text = details.IP;
            _NUD_Port.Value = details.Port;
            _CB_Protocol.SelectedValue = (int)details.Protocol;
            _CB_Routine.SelectedValue = (int)cfg.InitialRoutine;
        }

        public void SetUpdateNotification(bool isUpdateAvailable, string newVersion = "")
            => Main.Instance?.SetUpdateNotification(isUpdateAvailable, newVersion);
    }
}
