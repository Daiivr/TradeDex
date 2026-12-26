using ControllerCommand = SysBot.Pokemon.WinForms.BotController.BotControlCommand;
using FontAwesome.Sharp;
using PKHeX.Core;
using SysBot.Base;
using SysBot.Pokemon.WinForms;
using SysBot.Pokemon.Discord;
using SysBot.Pokemon.Discord.Helpers;
using SysBot.Pokemon.Helpers;
using SysBot.Pokemon.Localization;
using SysBot.Pokemon.WinForms.Controls;
using SysBot.Pokemon.WinForms.Properties;
using SysBot.Pokemon.Z3;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using static SysBot.Pokemon.WinForms.BotController;
using WebApiCommand = SysBot.Pokemon.WinForms.WebApi.BotControlCommand;
using System.Net.Http;

namespace SysBot.Pokemon.WinForms
{
    public sealed partial class Main : Form
    {
        // Currently active child form
        private Form? activeForm = null;

        // Current running environment
        private IPokeBotRunner RunningEnvironment { get; set; } = null!;

        // Program configuration
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] // Do not serialize in the designer
        public static ProgramConfig Config { get; set; } = new();

        // Static properties for update state
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] // Do not serialize in the designer
        public static bool IsUpdating { get; set; } = false;

        // Singleton instance of Main form
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public static Main? Instance { get; private set; }

        // Update available flag
        internal bool hasUpdate = false;

        // Periodic background check for new GitHub releases so the
        // "NEW RELEASE" banner appears without requiring a restart.
        private System.Threading.Timer? _updateCheckTimer;
        private string _lastSeenUpdateVersion = string.Empty;
        private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(1);

        // Currently active button in the left panel, for setting Bots as default
        private IconButton currentBtn = null!;
        private Panel btnLanguage = null!;
        private Button lblLangEn = null!;
        private Button lblLangEs = null!;
        private ToolTip languageToolTip = null!;

        private readonly Dictionary<string, Image> embeddedResourceImages = new();

#pragma warning disable CS0414 // Field is assigned but never used
        private bool _isFormLoading = true;               // Flag to indicate if the form is still loading (reserved for future use)
#pragma warning restore CS0414                            // Flag to indicate if the form is still loading
        private readonly List<PokeBotState> Bots = new(); // List of bots created in the program
        private BotsForm _botsForm = null!;                       // BotsForm instance to manage bot controls
        private LogsForm _logsForm = null!;                       // LogsForm instance to display logs
        private HubForm _hubForm = null!;                       // HubForm instance to manage hub settings

        public Panel PanelLeftSide => panelLeftSide;      // Expose panelLeftSide for other forms

        public Main()
        {
            // GLOBAL EXCEPTION HANDLERS — LOG BEFORE BOT DIES
            TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                var agg = e.Exception; // always AggregateException
                var ex = agg.InnerException ?? agg; // unwrap if possible

                // Ignore normal cancellations
                if (ex is OperationCanceledException)
                {
                    e.SetObserved();
                    return;
                }

                // Unwrap AGAIN if it's multiple nested levels (task > agg > inner)
                if (ex is AggregateException agg2 && agg2.InnerException != null)
                    ex = agg2.InnerException;

                // Ignore OperationAborted socket errors
                if (ex is SocketException se && se.SocketErrorCode == SocketError.OperationAborted)
                {
                    e.SetObserved();
                    return;
                }

                // LOG every real problem
                LogUtil.LogSafe(ex, "Unobserved Task Exception");
                e.SetObserved();
            };

            AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                    LogUtil.LogSafe(ex, "Unhandled Exception");
                else
                    LogUtil.LogGenericLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.NonExceptionUnhandledException_F69D111456, new object?[] { e.ExceptionObject }), global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.UnhandledException_F2774E37CE));
            };



            try
            {
                InitializeComponent();     // Initialize all the form components before program
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("Font Awesome") || ex.Message.Contains("font"))
            {
                // FontAwesome.Sharp library failed to load its embedded fonts
                // This is a critical error, but we'll log it and let Program.cs handle it
                Console.WriteLine(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CriticalFontawesomeSharpInitializationFailed_A83031211C, new object?[] { ex.Message }));
                Console.WriteLine(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CriticalStackTrace_25198FF1E8, new object?[] { ex.StackTrace }));
                throw; // Re-throw to let Program.cs catch and display user-friendly message
            }

            Instance = this;
            InitializeLanguageButton();
            InitializeDesktop();
            AppLocalization.LanguageChanged += OnDesktopLanguageChanged;

            // Wait for the form crap to load before initializing
            this.Load += async (s, e) =>
            {
                try
                {
                    await InitializeAsync();
                }
                catch (Exception ex)
                {
                    LogUtil.LogSafe(ex, "Main InitializeAsync");
                    WinFormsUtil.Error(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToInitializeFusionbotUi_FD0A2C9BA4, new object?[] { ex.Message }));
                }
            };

            HookDrag(panelTitleBar);
            HookDrag(panelImageLogo);

            // Title‑bar controls
            this.Text = ""; // Set the form title to empty

            this.ControlBox = false;                                           // Disable the default Minimize/Maximize/Close
            this.FormBorderStyle = FormBorderStyle.None;                       // Remove the default form border
            this.DoubleBuffered = true;                                        // Enable double buffering to reduce flickering
            this.SetStyle(ControlStyles.ResizeRedraw, true);                   // Redraw on resize
            this.MaximizedBounds = Screen.FromHandle(this.Handle).WorkingArea; // Set the maximized bounds to the working area of the screen
            this.AutoScaleMode = AutoScaleMode.None;


            // Handlers for the Close/Maximize/Minimize buttons
            btnClose.Click += BtnClose_Click;       // Close button
            btnMaximize.Click += BtnMaximize_Click; // Maximize button
            btnMinimize.Click += BtnMinimize_Click; // Minimize button
        }

        // Runs once when Main form first loads
        private async Task InitializeAsync()
        {
            if (IsUpdating)
                return;

            PokeTradeBotSWSH.SeedChecker = new Z3SeedSearchHandler<PK8>(); // Initialize the seed checker for SWSH mode

            _botsForm = new BotsForm();
            _botMonitor.Start();

            _logsForm = new LogsForm(); // Initialize the LogsForm instance
            LogUtil.Forwarders.Add(new LogTextBoxForwarder(_logsForm.LogsBox)); // Add a log forwarder to the LogsForm's LogsBox
            _logsForm.LogsBox.MaxLength = 32767; // Set the maximum length of the LogsBox to 32767 characters (why this number though?)

            // If it knows a config file exists in root folder then load that shit up
            if (File.Exists(Program.ConfigPath))
            {
                var lines = File.ReadAllText(Program.ConfigPath);
                Config = JsonSerializer.Deserialize<ProgramConfig>(lines) ?? new ProgramConfig();
                AppLocalization.SetLanguage(Config.Language);
                LogConfig.MaxArchiveFiles = Config.Hub.MaxArchiveFiles;
                LogConfig.LoggingEnabled = Config.Hub.LoggingEnabled;

                // Clean up bad bot entries
                Config.Bots = Config.Bots
                    .Where(b => b != null && b.IsValid() && !string.IsNullOrWhiteSpace(b.Connection?.IP))
                    .GroupBy(b => $"{b.Connection.IP}:{b.Connection.Port}")
                    .Select(g => g.First())
                    .ToArray();

                // Set the current game mode for BatchCommandNormalizer
                BatchCommandNormalizer.CurrentGameMode = Config.Mode;

                RunningEnvironment = GetRunner(Config);

                foreach (var bot in Config.Bots)
                {
                    if (!Bots.Any(b => b.Connection.Equals(bot.Connection)))
                    {
                        if (string.IsNullOrWhiteSpace(bot.Connection?.IP) || bot.Connection.Port <= 0) // Check if the bot has a valid IP and port
                        {
                            Console.WriteLine(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SkippingInvalidBotWithEmpty_03D4EACDAD));
                            continue;
                        }
                        bot.Initialize();
                        AddBot(bot);
                    }
                }
            }
            else
            {
                // config.json shits
                Config = new ProgramConfig();
                AppLocalization.SetLanguage(Config.Language);

                // Set the current game mode for BatchCommandNormalizer
                BatchCommandNormalizer.CurrentGameMode = Config.Mode;

                RunningEnvironment = GetRunner(Config); // What mode is this bitch on?
                Config.Hub.Folder.CreateDefaults(Program.WorkingDirectory); // Hubbabubba
            }
            // Load other form shit and/or save valuable shit to config
            _botsForm.SelectGame(Config.Mode);
            LoadControls();
            ApplyLocalization();
            Text = $"{(string.IsNullOrEmpty(Config.Hub.BotName) ? "TradeDex |" : Config.Hub.BotName)} {TradeBot.Version} | Mode: {Config.Mode}";
            UpdateBackgroundImage(Config.Mode);        // Call the method to update image in leftSidePanel

            LoadThemeOptions();

            CB_Themes.SelectedIndexChanged += CB_Themes_SelectedIndexChanged;

            LoadLogoImage(Config.Hub.BotLogoImage); // Load a URL image to replace logo
            InitUtil.InitializeStubs(Config.Mode);     // Stubby McStubbinson will set environment based on config mode
            OpenChildForm(_botsForm);

            // Activate the Bots button after everything is initialized
            ActivateButton(btnBots);

            SaveCurrentConfig();

            _botsForm.StartButton.Click += B_Start_Click;           // Start button... do any of these really need explaining?
            _botsForm.StopButton.Click += B_Stop_Click;             // Stop button
            _botsForm.RebootStopButton.Click += B_RebootStop_Click; // Reboot and Stop button
            _botsForm.UpdateButton.Click += Updater_Click;          // Update button
            _botsForm.AddBotButton.Click += B_New_Click;            // Add button

            _ = CheckForUpdatesInBackgroundAsync();
            StartPeriodicUpdateChecks();

            this.ActiveControl = null;
            LogUtil.LogInfo("System", AppLocalization.Get(LocalizationKeys.LogBotInitializationComplete));

            // Start web server async to avoid UI blocking
            _ = Task.Run(() =>
            {
                try
                {
                    this.InitWebServer();
                }
                catch (Exception ex)
                {
                    LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToInitializeWebServer_564E26FDEE, new object?[] { ex.Message }), "System");
                }
            });
        }

        private async Task CheckForUpdatesInBackgroundAsync()
        {
            try
            {
                var (updateAvailable, _, newVersion) = await UpdateChecker.CheckForUpdatesAsync(forceShow: false, showDialog: false);
                hasUpdate = updateAvailable;

                // Avoid pushing the same notification twice on subsequent polls.
                var versionKey = newVersion ?? string.Empty;
                if (versionKey == _lastSeenUpdateVersion)
                    return;
                _lastSeenUpdateVersion = versionKey;

                if (!IsDisposed && _botsForm != null)
                {
                    BeginInvoke(() => _botsForm.SetUpdateNotification(updateAvailable, newVersion));
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.UpdateCheckFailed_BC58ECC37F, new object?[] { ex.Message }), "System");
            }
        }

        private void StartPeriodicUpdateChecks()
        {
            // Run a background poll every UpdateCheckInterval. We dedupe by
            // version inside CheckForUpdatesInBackgroundAsync so the banner
            // only animates in once per new release detected at runtime.
            _updateCheckTimer?.Dispose();
            _updateCheckTimer = new System.Threading.Timer(_ =>
            {
                if (IsDisposed) return;
                _ = CheckForUpdatesInBackgroundAsync();
            }, null, UpdateCheckInterval, UpdateCheckInterval);

            // Stop polling when the main form goes away to avoid leaking the
            // timer or firing late callbacks against a disposed UI.
            FormClosed += (_, _) =>
            {
                _updateCheckTimer?.Dispose();
                _updateCheckTimer = null;
                (RunningEnvironment as IDisposable)?.Dispose();
            };
        }


        ///////////////////////////////////////////////////
        ///////// SET CURRENT RUNNING ENVIRONMENT /////////
        ///////////////////////////////////////////////////

        private static IPokeBotRunner GetRunner(ProgramConfig cfg) => cfg.Mode switch
        {
            ProgramMode.SWSH => new PokeBotRunnerImpl<PK8>(cfg.Hub, new BotFactory8SWSH()),
            ProgramMode.BDSP => new PokeBotRunnerImpl<PB8>(cfg.Hub, new BotFactory8BS()),
            ProgramMode.LA => new PokeBotRunnerImpl<PA8>(cfg.Hub, new BotFactory8LA()),
            ProgramMode.SV => new PokeBotRunnerImpl<PK9>(cfg.Hub, new BotFactory9SV()),
            ProgramMode.PLZA => new PokeBotRunnerImpl<PA9>(cfg.Hub, new BotFactory9PLZA()),
            ProgramMode.LGPE => new PokeBotRunnerImpl<PB7>(cfg.Hub, new BotFactory7LGPE()),
            _ => throw new IndexOutOfRangeException("Unsupported mode."), // A LIE
        };

        /// <summary>
        /// Switch game mode live without requiring a program reload
        /// </summary>
        /// <param name="newMode">The new ProgramMode to switch to</param>
        public void SwitchGameMode(ProgramMode newMode)
        {
            if (Config.Mode == newMode)
            {
                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.AlreadyInModeNoChange_A877B8D3A5, new object?[] { newMode }), "GameMode");
                return;
            }

            try
            {
                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SwitchingFromToMode_06C058639E, new object?[] { Config.Mode, newMode }), "GameMode");

                // Check if any bots are currently running
                var runningBots = _botsForm.BotPanel.Controls.OfType<BotController>()
                    .Where(c => c.GetBot()?.IsRunning == true)
                    .ToList();

                if (runningBots.Any())
                {
                    var result = SysBot.Pokemon.WinForms.Controls.ThemedMessageBox.Show(
                        AppLocalization.Format(LocalizationKeys.DesktopModePrompt, runningBots.Count),
                        global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.StopRunningBots_4BDDB0C179),
                        MessageBoxButtons.YesNo,
                        SysBot.Pokemon.WinForms.Controls.ThemedMessageIcon.Warning);

                    if (result != DialogResult.Yes)
                    {
                        LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.GameModeSwitchCancelledBy_4EA5C74CB4), "GameMode");
                        return;
                    }

                    // Stop all running bots
                    LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.StoppingAllRunningBotsBefore_3C2A6E0B75), "GameMode");
                    SendAll(WebApiCommand.Stop);

                    // Wait a moment for bots to stop
                    System.Threading.Thread.Sleep(500);
                }

                // Store old mode for logging
                var oldMode = Config.Mode;

                // Update the config mode
                Config.Mode = newMode;

                // Update BatchCommandNormalizer to use the new mode
                BatchCommandNormalizer.CurrentGameMode = newMode;

                // Stop integrations belonging to the old hub before switching modes.
                (RunningEnvironment as IDisposable)?.Dispose();
                RunningEnvironment = GetRunner(Config);
                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.RunningEnvironmentRecreatedFor_8F7A657109, new object?[] { newMode }), "GameMode");

                // Update UI elements
                if (InvokeRequired)
                {
                    Invoke((Action)(() =>
                    {
                        Text = $"{(string.IsNullOrEmpty(Config.Hub.BotName) ? "TradeDex |" : Config.Hub.BotName)} {TradeBot.Version} | Mode: {newMode}";
                        UpdateBackgroundImage(newMode);

                    }));
                }
                else
                {
                    Text = $"{(string.IsNullOrEmpty(Config.Hub.BotName) ? "TradeDex |" : Config.Hub.BotName)} {TradeBot.Version} | Mode: {newMode}";
                    UpdateBackgroundImage(newMode);

                }

                // Reinitialize sprite system for the new mode
                InitUtil.InitializeStubs(newMode);
                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SpriteSystemInitializedFor_69E6357194, new object?[] { newMode }), "GameMode");

                // Reload routine combobox with mode-specific routines
                LoadControls();
                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.RoutineOptionsUpdatedForNew_D882BC15DA), "GameMode");

                // Save the updated config to disk
                SaveCurrentConfig();
                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfigSavedWithNewMode_C16506E75A, new object?[] { newMode }), "GameMode");

                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SuccessfullySwitchedFromTo_9D74B34D5D, new object?[] { oldMode, newMode }), "GameMode");
                SysBot.Pokemon.WinForms.Controls.ThemedMessageBox.Show(
                    $"{AppLocalization.Format(LocalizationKeys.BotsModeSwitchSuccessChanged, newMode)}\n\n" +
                    AppLocalization.Get(LocalizationKeys.BotsModeSwitchSuccessReady),
                    AppLocalization.Get(LocalizationKeys.BotsModeSwitchSuccessTitle),
                    MessageBoxButtons.OK,
                    SysBot.Pokemon.WinForms.Controls.ThemedMessageIcon.Success);
            }
            catch (Exception ex)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToSwitchGameMode_9AB92D3E12, new object?[] { ex.Message }), "GameMode");
                SysBot.Pokemon.WinForms.Controls.ThemedMessageBox.Show(
                    $"{AppLocalization.Format(LocalizationKeys.BotsFailedSwitchMode, ex.Message)}\n\n{AppLocalization.Get(LocalizationKeys.BotsModeSwitchReloadProgram)}",
                    AppLocalization.Get(LocalizationKeys.BotsModeSwitchErrorTitle),
                    MessageBoxButtons.OK,
                    SysBot.Pokemon.WinForms.Controls.ThemedMessageIcon.Error);
            }
        }


        //////////////////////////////////////////////////////////////////
        /////// BOT CONTROL AND COMMAND LOGIC FOR UI AND WEBSERVER ///////
        //////////////////////////////////////////////////////////////////

        private void LoadControls()
        {
            // Routine Selection
            var routines = ((PokeRoutineType[])Enum.GetValues(typeof(PokeRoutineType))).Where(z => RunningEnvironment.SupportsRoutine(z)) // Get all routine types
                .Select(z => new { Text = z.ToString(), Value = (int)z }).ToList(); // Create a list of routine types with their text and value
            _botsForm.RoutineBox.DisplayMember = "Text";                            // Set the display text for the RoutineBox
            _botsForm.RoutineBox.ValueMember = "Value";                             // Set the value number for the RoutineBox (Flextrade, etc.)
            _botsForm.RoutineBox.DataSource = routines;                             // Bind the RoutineBox to the list of routine types (Dropdown list)
            _botsForm.RoutineBox.SelectedValue = (int)PokeRoutineType.FlexTrade;    // Set the default to FlexTrade in RoutineBox

            // Protocol Selection
            var protocols = ((SwitchProtocol[])Enum.GetValues(typeof(SwitchProtocol))) // Get all switch protocols
                .Select(z => new { Text = z.ToString(), Value = (int)z }).ToList();    // Create a list of protocols with their text and value
            _botsForm.ProtocolBox.DisplayMember = "Text";                              // Set the display text for the ProtocolBox
            _botsForm.ProtocolBox.ValueMember = "Value";                               // Set the value number for the ProtocolBox (WiFi/USB)
            _botsForm.ProtocolBox.DataSource = protocols;                              // Bind the ProtocolBox to the list of protocols (Dropdown list)
            _botsForm.ProtocolBox.SelectedValue = (int)SwitchProtocol.WiFi;            // Set the default to WiFi in ProtocolBox
            SaveCurrentConfig();                                                       // Save the current config for BotsForm data

            try
            {
                string? exePath = Application.ExecutablePath;
                if (!string.IsNullOrEmpty(exePath))
                {
                    string? dirPath = Path.GetDirectoryName(exePath);
                    if (!string.IsNullOrEmpty(dirPath))
                    {
                        string portInfoPath = Path.Combine(dirPath, $"TradeDex_{Environment.ProcessId}.port");
                        if (File.Exists(portInfoPath))
                            File.Delete(portInfoPath);
                    }
                }
            }
            catch { }
        }

        // Start the bot with the current config
        private void B_Start_Click(object? sender, EventArgs e) // Start all bots on Start button click
        {
            SaveCurrentConfig();                               // Save the current config before starting the bot

            LogUtil.LogInfo("Form", AppLocalization.Get(LocalizationKeys.LogStartingAllBots));   // Log the start action
            RunningEnvironment.InitializeStart();              // Initialize the bot runner
            SendAll(WebApi.BotControlCommand.Start);                  // Send the Start command to all bots present in the controller
            _logsForm.LogsBox.Select();                        // Select the logs box in the LogsForm to write to

            if (Bots.Count == 0)
                WinFormsUtil.Alert(AppLocalization.Get(LocalizationKeys.AlertNoBotsStart));
        }

        // Restart the bot and stop all consoles with current config
        private void B_RebootStop_Click(object? sender, EventArgs e) // Restart all bots and reboot the game on console
        {
            B_Stop_Click(sender, e); // Stop all bots first

            // Log the reboot and stop action
            Task.Run(async () =>
            {
                await Task.Delay(3_500).ConfigureAwait(false);             // Add 3.5 second delay before rebooting
                SaveCurrentConfig();                                       // Save the current config before rebooting
                LogUtil.LogInfo("Form", AppLocalization.Get(LocalizationKeys.LogRestartingAllConsoles)); // Log the restart bots action
                RunningEnvironment.InitializeStart();                      // Start up the bot runner again
                SendAll(WebApi.BotControlCommand.RebootAndStop);                  // Send the RebootAndStop command to all bots
                await Task.Delay(5_000).ConfigureAwait(false);             // Add a 5 second delay before restarting the bots
                SendAll(WebApi.BotControlCommand.Start);                          // Start the bot after the delay
                _logsForm.LogsBox.Select();                                // Select the logs box in the LogsForm to write to

                if (Bots.Count == 0)
                    WinFormsUtil.Alert(AppLocalization.Get(LocalizationKeys.AlertNoBotsReboot));
            });
        }

        // Sends command to all bots when them buttons be pushed
        private void SendAll(WebApiCommand cmd)
        {
            RunningEnvironment.InitializeStart();

            foreach (var c in _botsForm.BotPanel.Controls.OfType<BotController>())
            {
                var translated = TranslateCommand(cmd);
                c.SendCommand(translated);
                c.ReloadStatus();

                if (translated == BotController.BotControlCommand.Stop)
                    c.ResetProgress();
            }
        }
        private BotController.BotControlCommand TranslateCommand(WebApiCommand webCmd)
        {
            return webCmd switch
            {
                WebApiCommand.Start => BotController.BotControlCommand.Start,
                WebApiCommand.Stop => BotController.BotControlCommand.Stop,
                WebApiCommand.Idle => BotController.BotControlCommand.Idle,
                WebApiCommand.Resume => BotController.BotControlCommand.Resume,
                WebApiCommand.Restart => BotController.BotControlCommand.Restart,
                WebApiCommand.RebootAndStop => BotController.BotControlCommand.RebootAndStop,
                WebApiCommand.ScreenOnAll => BotController.BotControlCommand.ScreenOn,
                WebApiCommand.ScreenOffAll => BotController.BotControlCommand.ScreenOff,

                _ => BotController.BotControlCommand.None
            };
        }

        // Stop or Idle/Resume all bots
        private void B_Stop_Click(object? sender, EventArgs e)     // Stop all bots on Stop button click
        {
            var env = RunningEnvironment;                         // Get the current running environment
            if (!_botsForm.BotPanel.Controls.OfType<BotController>().Any(c => c.IsRunning()) && (ModifierKeys & Keys.Alt) == 0)
            // If not running and no Alt key pressed
            {
                WinFormsUtil.Alert(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.NothingRunningGenius_E30AE13CDD));
                return;
            }

            var cmd = WebApi.BotControlCommand.Stop; // Default command to stop all bots

            if ((ModifierKeys & Keys.Control) != 0 || (ModifierKeys & Keys.Shift) != 0) // If Control or Shift key is pressed (Honestly didn't know this ever existed. Cool shit)
            {
                if (env.IsRunning)
                {
                    WinFormsUtil.Alert(
                        global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.CommandingAllBotsToIdle_0FDAC4BA5F),
                        global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.PressStopWithoutModifierKey_14E0E7F095));
                    cmd = WebApi.BotControlCommand.Idle;
                }
                else
                {
                    WinFormsUtil.Alert(
                        global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.CommandingAllBotsToResume_A8F81467C0),
                        global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.PressStopWithoutModifierKey_9E32D30B0F));
                    cmd = WebApi.BotControlCommand.Resume;
                }
            }
            else
            {
                env.StopAll(); // Stop in the name of love. (All bots)
            }
            SendAll(cmd);
        }

        // Add a new bot with the current config
        private void B_New_Click(object? sender, EventArgs e) // Add a new bot on Add button click
        {
            var cfg = CreateNewBotConfig(); // Create a new bot config based on current settings in BotsForm

            // If the config is null or invalid, show an alert and return
            if (cfg == null)
                return;
            if (!AddBot(cfg))
            {
                WinFormsUtil.Alert(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.UnableToAddBotEnsure_E02953182E));
                return;
            }
            System.Media.SystemSounds.Asterisk.Play(); // Play a sound to indicate the bot was added successfully
        }

        // Update handling
        private async void Updater_Click(object? sender, EventArgs e)
        {
            await UpdateChecker.CheckForUpdatesAsync(forceShow: true); // Will auto-handle the UpdateForm without all the other crap
        }

        // Add a new bot to the environment and UI
        private bool AddBot(PokeBotState? cfg)
        {
            if (cfg == null || !cfg.IsValid()) // Ensure cfg is not null before calling IsValid()
                return false;

            if (Bots.Any(z => z.Connection.Equals(cfg.Connection)))
                return false;

            PokeRoutineExecutorBase newBot;
            try
            {
                newBot = RunningEnvironment.CreateBotFromConfig(cfg);
            }
            catch
            {
                return false;
            }

            try
            {
                RunningEnvironment.Add(newBot);
            }
            catch (ArgumentException ex)
            {
                WinFormsUtil.Error(ex.Message);
                return false;
            }

            AddBotControl(cfg);
            Bots.Add(cfg);
            Config.Bots = Bots.ToArray();
            SaveCurrentConfig();
            HookBotProgress(cfg, newBot);

            return true;
        }

        private void AddBotControl(PokeBotState cfg)
        {
            var row = new BotController { Width = _botsForm.BotPanel.Width };
            row.Initialize(RunningEnvironment, cfg);
            _botsForm.BotPanel.Controls.Add(row);
            _botsForm.BotPanel.SetFlowBreak(row, true);
            row.ReloadStatus();
            ProgressHelper.Initialize(row);

            row.Click += (s, e) =>
            {
                var details = cfg.Connection;
                _botsForm.IPBox.Text = details.IP;
                _botsForm.PortBox.Value = details.Port;
                _botsForm.ProtocolBox.SelectedIndex = (int)details.Protocol;
                _botsForm.RoutineBox.SelectedValue = (int)cfg.InitialRoutine;
            };

            row.Remove += (s, e) =>
            {
                Bots.RemoveAll(b => b.Connection.Equals(row.State.Connection));
                RunningEnvironment.Remove(row.State, !RunningEnvironment.Config.SkipConsoleBotCreation);
                _botsForm.BotPanel.Controls.Remove(row);
                row.Dispose();
                Config.Bots = Bots.ToArray();
                SaveCurrentConfig();
            };
        }


        ///////////////////////////////////////////////////
        ////// THEME MANAGEMENT FOR MAIN UI ELEMENTS //////
        ///////////////////////////////////////////////////


        // Update the method signature to explicitly allow nullability for the 'sender' parameter.
        private void CB_Themes_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (sender is not ComboBox comboBox)
                return;

            if (comboBox.SelectedItem is not string selected)
                return;

            Config.Theme = selected;
            SaveCurrentConfig();
            ThemeManager.ApplyTheme(this, selected);
        }

        private void LoadThemeOptions()
        {
            CB_Themes.Items.Clear();
            foreach (var key in ThemeManager.ThemePresets.Keys)
                CB_Themes.Items.Add(key);

            // New installations and unknown legacy presets follow the active game.
            if (!ThemeManager.ThemePresets.ContainsKey(Config.Theme ?? string.Empty))
                Config.Theme = "Game";

            CB_Themes.SelectedItem = Config.Theme;
            ThemeManager.ApplyTheme(this, Config.Theme);
        }

        /// <summary>
        /// Re-applies the current theme to the child forms (Bots/Hub/Logs) and their
        /// nested controls. Called by <see cref="ThemeManager.ApplyTheme(Main, string)"/>
        /// whenever the theme changes so the whole UI stays in sync.
        /// </summary>
        public void RefreshChildThemes()
        {
            _botsForm?.ApplyTheme();
            _logsForm?.ApplyTheme();
            if (_hubForm is { IsDisposed: false })
                _hubForm.ApplyTheme();
        }


        ///////////////////////////////////////////////////////////////////
        /////// BOT HANDLING FOR INITIATING A NEW BOT IN THE FORMS ////////
        /////// ALSO HOLDS RANDOM CALL TO STOP THE WEBSERVER AFTER ////////
        ///////////////////////////////////////////////////////////////////
        private PokeBotState? CreateNewBotConfig() // Create a new bot configuration based on the current settings in the BotsForm
        {
            var ip = _botsForm.IPBox.Text.Trim();    // Get the IP address from the IPBox and trim any whitespace
            var port = (int)_botsForm.PortBox.Value; // Get the port number from the PortBox
            if (string.IsNullOrWhiteSpace(ip))       // Check if the IP address is empty or whitespace
            {
                WinFormsUtil.Error(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.IpAddressCannotBeEmpty_8D50DA16BF));
                return null;
            }
            if (!System.Net.IPAddress.TryParse(ip, out _))
            {
                WinFormsUtil.Error(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.InvalidIpAddress_B39939046C, new object?[] { ip }));
                return null;
            }
            if (_botsForm.ProtocolBox.SelectedValue == null)
            {
                WinFormsUtil.Error(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.PleaseSelectProtocol_B4C0918D76));
                return null;
            }
            if (_botsForm.RoutineBox.SelectedValue == null)
            {
                WinFormsUtil.Error(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.PleaseSelectRoutine_84CAE4ADAD));
                return null;
            }
            this.StopWebServer(); // Stop the web server to free up resources before adding a new bot

            // Create a new SwitchConnectionConfig based on the IP and port
            var cfg = BotConfigUtil.GetConfig<SwitchConnectionConfig>(ip, port); // Get the connection config based on the IP and port
            cfg.Protocol = (SwitchProtocol)_botsForm.ProtocolBox.SelectedValue;  // Set the protocol from the ProtocolBox
            var pk = new PokeBotState { Connection = cfg };                      // Create a new PokeBotState with the connection config
            var type = (PokeRoutineType)_botsForm.RoutineBox.SelectedValue;      // Set the routine type from the RoutineBox
            pk.Initialize(type);                                                 // Initialize the PokeBotState with the selected routine type
            return pk;                                                           // Return the new PokeBotState configuration
        }


        ///////////////////////////////////////////////////
        ////////// IMAGES FOR THE MAIN UI FORMS ///////////
        ///////////////////////////////////////////////////

        private LinkLabel downloadFontsLink = null!;

        private void LoadLogoImage(string logoPath)
        {
            if (string.IsNullOrWhiteSpace(logoPath))
                return;

            try
            {
                if (Uri.IsWellFormedUriString(logoPath, UriKind.Absolute))
                {
                    using var httpClient = new HttpClient();
                    using var stream = httpClient.GetStreamAsync(logoPath).Result;
                    if (stream != null)
                    {
                        using var downloaded = Image.FromStream(stream);
                        pictureLogo.Image = _customLogo = new Bitmap(downloaded);
                    }
                }
                else
                {
                    string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                    string fullPath = Path.Combine(exeDir, logoPath);
                    if (File.Exists(fullPath))
                        pictureLogo.Image = _customLogo = Image.FromFile(fullPath);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.LogoLoadFailedToLoad_B97057C611, new object?[] { ex.Message }));
            }
        }

        private static bool IsCuteTheme
            => string.Equals(ThemeManager.CurrentThemeName, "Cute", StringComparison.OrdinalIgnoreCase);

        private Image? GetEmbeddedResourceImage(string resourceFile)
        {
            if (embeddedResourceImages.TryGetValue(resourceFile, out var cached))
                return cached;

            var resourceName = $"SysBot.Pokemon.WinForms.Resources.{resourceFile}";
            using var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
            if (stream == null)
                return null;

            using var source = Image.FromStream(stream);
            var image = new Bitmap(source);
            embeddedResourceImages[resourceFile] = image;
            return image;
        }

        private void HookBotProgress(PokeBotState cfg, PokeRoutineExecutorBase bot)
        {
            BotController? botControl = _botsForm.BotPanel.Controls
                .OfType<BotController>()
                .FirstOrDefault(c => c.State.Connection.Equals(cfg.Connection));

            if (botControl == null)
                return;

            ProgressHelper.Initialize(botControl); // Only if you're using this style

            void SetProgress(int percent)
            {
                if (botControl.IsDisposed || _botsForm.IsDisposed) return;
                if (_botsForm.InvokeRequired)
                    _botsForm.BeginInvoke((Action)(() => botControl.SetProgressValue(percent)));
                else
                    botControl.SetProgressValue(percent);
            }

            switch (bot)
            {
                case PokeTradeBotPLZA zaBot:
                    zaBot.TradeProgressChanged += SetProgress;
                    break;
                case PokeTradeBotSV svBot:
                    svBot.TradeProgressChanged += SetProgress;
                    break;
                case PokeTradeBotSWSH swshBot:
                    swshBot.TradeProgressChanged += SetProgress;
                    break;
                case PokeTradeBotBS bsBot:
                    bsBot.TradeProgressChanged += SetProgress;
                    break;
                case PokeTradeBotLA laBot:
                    laBot.TradeProgressChanged += SetProgress;
                    break;
                case PokeTradeBotLGPE lgpeBot:
                    lgpeBot.TradeProgressChanged += SetProgress;
                    break;
            }
        }


        ///////////////////////////////////////////////////
        //// FLP BOT AND PROTOCOL ADDITIONAL HANDLING /////
        ///////////////////////////////////////////////////

        // Resize the BotController controls when the panel is resized, focused on width
        private void HookDrag(Control parent)
        {
            parent.MouseDown += panelTitleBar_MouseDown;
            foreach (Control child in parent.Controls)
                HookDrag(child);
        }

        [DllImport("user32.DLL", EntryPoint = "ReleaseCapture")] // Release the mouse capture
        private extern static void ReleaseCapture();             // Release the mouse capture to allow dragging the window
        [DllImport("user32.DLL", EntryPoint = "SendMessage")]    // Send a message to the window
        private extern static void SendMessage(System.IntPtr hWnd, int wMsg, int wParam, int lParam); // Send a message to the window to allow dragging
        // Update the method signature to explicitly allow nullability for the 'sender' parameter.
        private void panelTitleBar_MouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            // Leave the window controls clickable.
            if (sender == btnClose || sender == btnMaximize || sender == btnMinimize || sender == btnLanguage)
                return;

            if (btnLanguage != null && sender is Control senderControl && senderControl.Parent == btnLanguage)
                return;

            if (btnLanguage != null && btnLanguage.Visible && sender == panelTitleBar)
            {
                var languageBounds = btnLanguage.Bounds;
                if (languageBounds.Contains(e.Location))
                    return;
            }

            ReleaseCapture();                           // Release the mouse capture
            SendMessage(this.Handle, 0x112, 0xf012, 0); // Send a message to the window to allow dragging
        }


        ///////////////////////////////////////////////////
        ////////// BOTS/HUB/LOGS BUTTON HANDLING //////////
        ////////// CLOSE/MAX/MIN BUTTON HANDLING //////////
        ///////////////////////////////////////////////////

        private sealed class DoubleBufferedPanel : Panel
        {
            public DoubleBufferedPanel()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer
                    | ControlStyles.UserPaint
                    | ControlStyles.SupportsTransparentBackColor, true);
                UpdateStyles();
            }
        }

        private void SetLanguage(AppLanguage next)
        {
            if (AppLocalization.Language == next)
                return;

            if (HasRunningBots())
            {
                WinFormsUtil.Alert(AppLocalization.Get(LocalizationKeys.LanguageChangeBlockedBotRunning));
                return;
            }

            Config.Language = next;
            AppLocalization.SetLanguage(next);
            SaveCurrentConfig();
            LogUtil.LogInfo("System", AppLocalization.Format(LocalizationKeys.LogLanguageChanged, next));
        }

        private bool HasRunningBots()
        {
            if (RunningEnvironment?.IsRunning == true)
                return true;

            return _botsForm?.BotPanel.Controls.OfType<BotController>().Any(c => c.IsRunning()) == true;
        }

        private void Bots_Click(object sender, EventArgs e)
        {
            if (sender is IconButton btn)
            {
                ActivateButton(btn);
                OpenChildForm(_botsForm);
            }
        }

        // Method to activate Hub button and load HubForm
        private void Hub_Click(object sender, EventArgs e)
        {
            if (sender is IconButton btn)
            {
                ActivateButton(btn);
                // Ensure HubForm exists
                if (_hubForm == null || _hubForm.IsDisposed)
                    _hubForm = new HubForm(Config.Hub);

                OpenChildForm(_hubForm);
            }
        }

        // Method to activate Logs button and load LogsForm
        private void Logs_Click(object sender, EventArgs e)
        {
            if (sender is IconButton btn)
            {
                ActivateButton(btn);
                OpenChildForm(_logsForm);
            }
        }

        // Close button
        private void BtnClose_Click(object? sender, EventArgs e)
        {
            Application.Exit(); // Exit program on Close button click
        }

        // Maximize and Restore button
        private void BtnMaximize_Click(object? sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Normal)   // If the window is in normal state, then...
                WindowState = FormWindowState.Maximized; // ...Maximize the window
            else
                WindowState = FormWindowState.Normal; // Restore the window to normal state if Maximized
        }

        // Minimize button
        private void BtnMinimize_Click(object sender, EventArgs e)
        {
            WindowState = FormWindowState.Minimized; // Minimize the window on Minimize button click
        }

        private void SetupTitleBarButtonHoverEffects()
        {
            foreach (var button in new[] { btnClose, btnMaximize, btnMinimize })
            {
                button.IconColor = ThemeManager.CurrentColors.Muted;
                button.MouseEnter += (_, _) => button.IconColor = button == btnClose
                    ? Color.FromArgb(255, 105, 123) : ThemeManager.GameAccent;
                button.MouseLeave += (_, _) => button.IconColor = ThemeManager.CurrentColors.Muted;
            }
        }

        // Initialize the Download Fonts link in the title bar
        private void InitializeFontsLink()
        {
            try
            {
                // Check if user has chosen to hide the fonts link
                if (Config.HideFontsLink)
                {
                    LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.FontsLinkIsHiddenPer_D5366ED644), "System");
                    return;
                }

                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.InitializingDownloadFontsLink_B203713BAC), "System");

                downloadFontsLink = new LinkLabel
                {
                    Text = AppLocalization.Get(LocalizationKeys.DownloadFonts),
                    AutoSize = true,
                    LinkColor = Color.FromArgb(51, 255, 255),
                    VisitedLinkColor = Color.FromArgb(51, 255, 255),
                    ActiveLinkColor = Color.FromArgb(51, 200, 200),
                    LinkBehavior = LinkBehavior.HoverUnderline,
                    Font = new Font("Segoe UI", 7.5F),
                    BackColor = Color.Transparent,
                    Cursor = Cursors.Hand
                };

                // Position below the Minimize/Maximize/Close buttons - custom XY positioning
                // Move significantly to the left and slightly down from the close button
                downloadFontsLink.Location = new Point(btnClose.Left - 76, btnClose.Bottom + 14);

                // Add click handlers - both Click and LinkClicked for compatibility
                downloadFontsLink.Click += DownloadFontsLink_Click;
                downloadFontsLink.LinkClicked += DownloadFontsLink_LinkClicked;

                // Add to title bar
                panelTitleBar.Controls.Add(downloadFontsLink);
                downloadFontsLink.BringToFront();

                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DownloadFontsLinkInitializedSuccessfully_7ED1E14CEC), "System");
            }
            catch (Exception ex)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToInitializeDownloadFonts_8CDCA20EDD, new object?[] { ex.Message }), "System");
            }
        }

        // Handle the Download Fonts link click (left-click)
        private void DownloadFontsLink_Click(object? sender, EventArgs e)
        {
            try
            {
                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DownloadFontsLinkClickedClick_FA438D234B), "System");

                // Show custom dialog
                using var dialog = new FontDownloadDialog();
                var result = dialog.ShowDialog(this);

                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DialogResult_8940DA39AD, new object?[] { result }), "System");

                if (result == DialogResult.Yes)
                {
                    // User clicked Yes, download the fonts
                    DownloadFonts();
                }

                // Check if user selected to hide the link
                if (dialog.DontShowAgain)
                {
                    Config.HideFontsLink = true;
                    SaveCurrentConfig();

                    // Hide the link
                    if (downloadFontsLink != null)
                    {
                        panelTitleBar.Controls.Remove(downloadFontsLink);
                        downloadFontsLink.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorInDownloadFontsLink_33491F305B, new object?[] { ex.Message }), "System");
                WinFormsUtil.Error(
                    global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorShowingFontDownloadDialog_31645FF9C7),
                    ex.Message,
                    "Stack trace:",
                    ex.StackTrace ?? string.Empty);
            }
        }

        // Handle the Download Fonts link click (right-click/LinkClicked event)
        private void DownloadFontsLink_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
        {
            try
            {
                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DownloadFontsLinkClicked_6FC8D63D66), "System");

                // Show custom dialog
                using var dialog = new FontDownloadDialog();
                var result = dialog.ShowDialog(this);

                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DialogResult_8940DA39AD, new object?[] { result }), "System");

                if (result == DialogResult.Yes)
                {
                    // User clicked Yes, download the fonts
                    DownloadFonts();
                }

                // Check if user selected to hide the link
                if (dialog.DontShowAgain)
                {
                    Config.HideFontsLink = true;
                    SaveCurrentConfig();

                    // Hide the link
                    if (downloadFontsLink != null)
                    {
                        panelTitleBar.Controls.Remove(downloadFontsLink);
                        downloadFontsLink.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorInDownloadFontsLink_33491F305B, new object?[] { ex.Message }), "System");
                WinFormsUtil.Error(
                    global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorShowingFontDownloadDialog_31645FF9C7),
                    ex.Message,
                    "Stack trace:",
                    ex.StackTrace ?? string.Empty);
            }
        }

        // Download the fonts file
        private async void DownloadFonts()
        {
            const string downloadUrl = "https://github.com/Secludedly/FusionBot/raw/refs/heads/main/.extra/Fonts.7z";

            try
            {
                // Let user choose download location
                using var folderDialog = new FolderBrowserDialog
                {
                    Description = "Select where to download Fonts.7z",
                    ShowNewFolderButton = true,
                    // Set default to Downloads folder
                    SelectedPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                        "Downloads"
                    )
                };

                var dialogResult = folderDialog.ShowDialog(this);
                if (dialogResult != DialogResult.OK || string.IsNullOrWhiteSpace(folderDialog.SelectedPath))
                {
                    LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.FontDownloadCancelledByUser_FB13217E51), "System");
                    return;
                }

                string filePath = Path.Combine(folderDialog.SelectedPath, "Fonts.7z");

                // Check if file already exists
                if (File.Exists(filePath))
                {
                    var overwriteResult = SysBot.Pokemon.WinForms.Controls.ThemedMessageBox.Show(
                        global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.TheFileFontsAlreadyExists_81190302F4),
                        global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.FileExists_6C6058F716),
                        MessageBoxButtons.YesNo,
                        SysBot.Pokemon.WinForms.Controls.ThemedMessageIcon.Question
                    );

                    if (overwriteResult != DialogResult.Yes)
                    {
                        LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.FontDownloadCancelledFileAlready_FD1B2D656A), "System");
                        return;
                    }
                }

                // Download the file
                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DownloadingFontsTo_898BB605DD, new object?[] { filePath }), "System");

                using var client = new HttpClient();
                client.Timeout = TimeSpan.FromMinutes(5);

                var response = await client.GetAsync(downloadUrl);
                response.EnsureSuccessStatusCode();

                var fileBytes = await response.Content.ReadAsByteArrayAsync();
                await File.WriteAllBytesAsync(filePath, fileBytes);

                LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FontsDownloadedSuccessfullyTo_99C75EB4BD, new object?[] { filePath }), "System");
                WinFormsUtil.Alert(
                    global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.FontsDownloadedSuccessfully_F5B7E4BEC3),
                    global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.Location_BF1DDA74C5, new object?[] { filePath }),
                    "Please install the fonts and restart the program.");
            }
            catch (Exception ex)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToDownloadFonts_39D74C1A13, new object?[] { ex.Message }), "System");
                WinFormsUtil.Error(
                    global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToDownloadFonts_B1526635F4),
                    ex.Message);
            }
        }


        ///////////////////////////////////////////////////
        //////////////// SAVING TO CONFIG /////////////////
        ///////////////////////////////////////////////////
        public void SaveCurrentConfig()
        {
            try
            {
                string json = JsonSerializer.Serialize(Config, new JsonSerializerOptions // Serialize the current config to json
                {
                    WriteIndented = true                     // Format the json with indentation for readability
                });
                File.WriteAllText(Program.ConfigPath, json); // Save the serialized json to the config file
            }
            catch (Exception ex)
            {
                WinFormsUtil.Error(
                    global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToSaveConfiguration_5E65B91AC1),
                    ex.Message);
            }
        }

        // WINFORMS JUNK THAT'S NEEDED
        private void panel6_Paint(object sender, PaintEventArgs e)
        {

        }

        private void panel5_Paint(object sender, PaintEventArgs e)
        {

        }

        private void panel3_Paint(object sender, PaintEventArgs e)
        {

        }
    }

    ///////////////////////////////////////////////////
    ///////// FONT DOWNLOAD DIALOG FORM ///////////////
    ///////////////////////////////////////////////////

    public class FontDownloadDialog : Form
    {
        private sealed class PreferenceBox : CheckBox
        {
            protected override void OnPaint(PaintEventArgs e)
            {
                var p = ThemeManager.CurrentColors;
                int side = DesktopPaint.Px(22);
                var box = new Rectangle(1, (Height - side) / 2, side, side);
                DesktopPaint.EntrySurface(e.Graphics, box, Checked ? p.Accent : p.PanelBase, Focused, false);
                if (Checked)
                {
                    // The vector tick's bounds share the field's center at every DPI.
                    float cx = box.Left + box.Width / 2f;
                    float cy = box.Top + box.Height / 2f;
                    float dx = side * (Main.Config.Mode == ProgramMode.SWSH ? .225f : .26f), dy = side * .19f;
                    using var tick = new Pen(p.Background, side * .115f)
                    {
                        StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
                    };
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.DrawLines(tick, new PointF[]
                    {
                        new(cx-dx,cy), new(cx-dx*.30f,cy+dy), new(cx+dx,cy-dy)
                    });
                }
                int start = side + DesktopPaint.Px(9);
                TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(start, 0, Width - start, Height),
                    ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }

        private CheckBox chkDontShowAgain = null!;
        private Button btnYes = null!;
        private Button btnNo = null!;
        private Label lblMessage = null!;

        public bool DontShowAgain => chkDontShowAgain?.Checked ?? false;

        public FontDownloadDialog()
        {
            try
            {
                InitializeDialog();
            }
            catch (Exception ex)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorInitializingFontdownloaddialog_1AE00B73CC, new object?[] { ex.Message }), "System");
                throw;
            }
        }

        private void InitializeDialog()
        {
            var palette = ThemeManager.CurrentColors;
            Text = AppLocalization.Get(UserMessageKeys.DownloadFonts_39AFB097A4);
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(DesktopPaint.Px(500), DesktopPaint.Px(260));
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = palette.Background;
            Controls.Add(SysBot.Pokemon.WinForms.Controls.DialogChrome.Header(this));

            // Message label
            lblMessage = new Label
            {
                Text = global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.WouldYouLikeToDownload_3E38E954A4),
                Location = new Point(DesktopPaint.Px(20), DesktopPaint.Px(58)),
                Size = new Size(DesktopPaint.Px(460), DesktopPaint.Px(84)),
                Font = new Font("Segoe UI", 9.75F),
                ForeColor = palette.ForeColor,
                AutoSize = false
            };

            // Checkbox
            chkDontShowAgain = new PreferenceBox
            {
                Text = global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DoNotDisplayLinkTo_D45F21E83E),
                Location = new Point(DesktopPaint.Px(20), DesktopPaint.Px(148)),
                Size = new Size(DesktopPaint.Px(458), DesktopPaint.Px(30)),
                Font = new Font("Segoe UI", 9F),
                ForeColor = palette.ForeColor,
                BackColor = Color.Transparent
            };

            // Yes button
            btnYes = new FancyButton
            {
                Primary = true,
                Text = AppLocalization.Get(LocalizationKeys.CommonYes),
                Location = new Point(DesktopPaint.Px(248), DesktopPaint.Px(198)),
                Size = new Size(DesktopPaint.Px(112), DesktopPaint.Px(40)),
                Font = new Font("Segoe UI", 9F),
                DialogResult = DialogResult.Yes,
                BackColor = palette.Accent,
                ForeColor = palette.ForeColor,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnYes.FlatAppearance.BorderSize = 0;

            // No button
            btnNo = new FancyButton
            {
                Text = global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.No_F2FEFF576B),
                Location = new Point(DesktopPaint.Px(368), DesktopPaint.Px(198)),
                Size = new Size(DesktopPaint.Px(112), DesktopPaint.Px(40)),
                Font = new Font("Segoe UI", 9F),
                DialogResult = DialogResult.No,
                BackColor = palette.PanelBase,
                ForeColor = palette.ForeColor,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnNo.FlatAppearance.BorderSize = 0;

            // Add controls to form
            this.Controls.Add(lblMessage);
            this.Controls.Add(chkDontShowAgain);
            this.Controls.Add(btnYes);
            this.Controls.Add(btnNo);

            // Set accept and cancel buttons
            this.AcceptButton = btnYes;
            this.CancelButton = btnNo;
        }

        private static string L(string message) => AppLocalization.LocalizeRuntimeMessage(message);
    }
}
