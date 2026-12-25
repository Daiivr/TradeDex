using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SysBot.Base;

namespace SysBot.Pokemon.WinForms.WebApi;

/// <summary>
/// Centralized restart management system that handles scheduled and manual restarts
/// with efficient timing and simplified state management.
/// </summary>
public static class RestartManager
{
    #region Private Fields
    private static readonly object _stateLock = new();
    private static RestartState _currentState = RestartState.Idle;
    private static System.Threading.Timer? _scheduleTimer;
    private static DateTime? _nextScheduledRestart;
    private static CancellationTokenSource? _restartCts;
    private static Main? _mainForm;
    private static int _tcpPort;

    // Consolidated file paths
    private static string WorkingDirectory => Path.GetDirectoryName(Application.ExecutablePath) ?? Environment.CurrentDirectory;
    private static string ScheduleConfigPath => Path.Combine(WorkingDirectory, "restart_schedule.json");
    private static string RestartFlagPath => Path.Combine(WorkingDirectory, "restart_in_progress.flag");
    private static string LastRestartPath => Path.Combine(WorkingDirectory, "last_restart.txt");
    private static string PreRestartPidsPath => Path.Combine(WorkingDirectory, "pre_restart_pids.json");
    #endregion

    #region Public Properties
    public static bool IsRestartInProgress
    {
        get { lock (_stateLock) return _currentState != RestartState.Idle; }
    }

    public static RestartState CurrentState
    {
        get { lock (_stateLock) return _currentState; }
    }

    public static DateTime? NextScheduledRestart
    {
        get { lock (_stateLock) return _nextScheduledRestart; }
    }
    #endregion

    #region Initialization
    public static void Initialize(Main mainForm, int tcpPort)
    {
        _mainForm = mainForm ?? throw new ArgumentNullException(nameof(mainForm));
        _tcpPort = tcpPort;

        CheckPostRestartStartup();
        InitializeScheduledRestarts();

        LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.RestartmanagerInitializedSuccessfully_48D67F091E));
    }

    public static void Shutdown()
    {
        lock (_stateLock)
        {
            _scheduleTimer?.Dispose();
            _scheduleTimer = null;
            _restartCts?.Cancel();
            _restartCts = null;
            _currentState = RestartState.Idle;
        }

        LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.RestartmanagerShutdownCompleted_3EA26E8FA3));
    }
    #endregion

    #region Scheduled Restart Management
    public static void InitializeScheduledRestarts()
    {
        // Load existing config and set up timer if enabled
        var config = GetScheduleConfig();
        if (config.Enabled)
        {
            UpdateScheduleTimerWithConfig(config);
        }
    }

    public static RestartScheduleConfig GetScheduleConfig()
    {
        try
        {
            if (File.Exists(ScheduleConfigPath))
            {
                var json = File.ReadAllText(ScheduleConfigPath);
                var config = JsonSerializer.Deserialize<RestartScheduleConfig>(json);
                if (config != null)
                {
                    LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.LoadedRestartScheduleFromFile_0C5DB736A1, new object?[] { config.Enabled, config.Time }));
                    return config;
                }
            }
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToLoadRestartSchedule_4BA495FBAA, new object?[] { ex.Message }));
        }

        // No config file exists - create and save default config
        var defaultConfig = new RestartScheduleConfig();
        try
        {
            var json = JsonSerializer.Serialize(defaultConfig, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ScheduleConfigPath, json);
            LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.CreatedDefaultRestartScheduleConfig_FF6C3D2F7C));
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToSaveDefaultRestart_4965E28FCE, new object?[] { ex.Message }));
        }

        return defaultConfig;
    }

    public static void UpdateScheduleConfig(RestartScheduleConfig config)
    {
        try
        {
            // Save configuration first
            var json = JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ScheduleConfigPath, json);
            LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SavedRestartScheduleToFile_6BB98346DC, new object?[] { config.Enabled, config.Time }));

            // Clear any existing timer before updating
            lock (_stateLock)
            {
                if (_scheduleTimer != null)
                {
                    _scheduleTimer.Change(Timeout.Infinite, Timeout.Infinite);
                    _scheduleTimer.Dispose();
                    _scheduleTimer = null;
                }
                _nextScheduledRestart = null;
            }

            // Only update timer if enabled
            if (config.Enabled)
            {
                UpdateScheduleTimerWithConfig(config);
                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.RestartScheduleTimerActivatedFor_4D698B7619, new object?[] { config.Time }));
            }
            else
            {
                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.RestartScheduleDisabledTimerCleared_1088C3F37D));
            }
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToUpdateRestartSchedule_5379AF37AD, new object?[] { ex.Message }));
            throw;
        }
    }

    private static void UpdateScheduleTimer()
    {
        var config = GetScheduleConfig();
        UpdateScheduleTimerWithConfig(config);
    }

    private static void UpdateScheduleTimerWithConfig(RestartScheduleConfig config)
    {
        lock (_stateLock)
        {
            // Properly dispose of existing timer first
            if (_scheduleTimer != null)
            {
                _scheduleTimer.Change(Timeout.Infinite, Timeout.Infinite);
                _scheduleTimer.Dispose();
                _scheduleTimer = null;
            }
            _nextScheduledRestart = null;

            if (!config.Enabled)
            {
                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ScheduledRestartsAreDisabledTimer_F060657AEF));
                return;
            }

            if (!TimeSpan.TryParse(config.Time, out var scheduledTime))
            {
                LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.InvalidScheduleTimeFormat_F5B6CA04C3, new object?[] { config.Time }));
                return;
            }

            var nextRestart = CalculateNextRestartTime(scheduledTime);
            _nextScheduledRestart = nextRestart;

            var delay = nextRestart - DateTime.Now;
            if (delay.TotalMilliseconds > 0)
            {
                _scheduleTimer = new System.Threading.Timer(OnScheduledRestart, null, delay, Timeout.InfiniteTimeSpan);
                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.NextScheduledRestartYyyyMm_D352FD48CB, new object?[] { nextRestart, delay.TotalHours }));
            }
        }
    }

    private static DateTime CalculateNextRestartTime(TimeSpan scheduledTime)
    {
        var now = DateTime.Now;
        var today = now.Date.Add(scheduledTime);

        // If today's time has passed, schedule for tomorrow
        if (today <= now)
        {
            today = today.AddDays(1);
        }

        return today;
    }

    private static void OnScheduledRestart(object? state)
    {
        try
        {
            // Check if we already restarted today
            if (WasRestartedToday())
            {
                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.RestartAlreadyPerformedTodaySkipping_C304952FE1));
                UpdateScheduleTimer(); // Schedule next restart
                return;
            }

            LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ExecutingScheduledRestart_44CD3F03DB));

            // Start the restart process asynchronously
            _ = Task.Run(async () =>
            {
                try
                {
                    await ExecuteFullRestartAsync(RestartReason.Scheduled);
                }
                catch (Exception ex)
                {
                    LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ScheduledRestartFailed_F28E92AE32, new object?[] { ex.Message }));
                }
                finally
                {
                    UpdateScheduleTimer(); // Schedule next restart regardless of outcome
                }
            });
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorInScheduledRestart_F23B9D4AB8, new object?[] { ex.Message }));
            UpdateScheduleTimer(); // Ensure timer is rescheduled
        }
    }

    private static bool WasRestartedToday()
    {
        try
        {
            if (File.Exists(LastRestartPath))
            {
                var lastRestart = File.ReadAllText(LastRestartPath).Trim();
                return lastRestart == DateTime.Now.ToString("yyyy-MM-dd");
            }
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToCheckLastRestart_02699CEF66, new object?[] { ex.Message }));
        }
        return false;
    }

    private static void RecordRestartDate()
    {
        try
        {
            File.WriteAllText(LastRestartPath, DateTime.Now.ToString("yyyy-MM-dd"));
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToRecordRestartDate_208EE7F382, new object?[] { ex.Message }));
        }
    }
    #endregion

    #region Manual Restart Management
    public static async Task<RestartResult> TriggerManualRestartAsync()
    {
        return await ExecuteFullRestartAsync(RestartReason.Manual);
    }
    #endregion

    #region Core Restart Logic
    private static async Task<RestartResult> ExecuteFullRestartAsync(RestartReason reason)
    {
        if (_mainForm == null)
        {
            return new RestartResult { Success = false, Error = "Main form not initialized" };
        }

        lock (_stateLock)
        {
            if (_currentState != RestartState.Idle)
            {
                return new RestartResult { Success = false, Error = "Restart already in progress" };
            }
            _currentState = RestartState.Preparing;
            _restartCts = new CancellationTokenSource();
        }

        var result = new RestartResult { Reason = reason };

        try
        {
            LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.StartingRestartProcess_674E530852, new object?[] { reason.ToString().ToLower() }));

            // Phase 1: Discover all instances
            SetState(RestartState.DiscoveringInstances);
            var instances = DiscoverAllInstances();
            result.TotalInstances = instances.Count;

            LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FoundInstancesToRestart_491AE5772B, new object?[] { instances.Count }));

            // Phase 2: Idle all bots
            SetState(RestartState.IdlingBots);
            await IdleAllBotsAsync(instances);

            // Phase 3: Wait for bots to become idle
            SetState(RestartState.WaitingForIdle);
            var allIdle = await WaitForBotsIdleAsync(instances);
            if (!allIdle)
            {
                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.TimeoutWaitingForBotsTo_6F8A028501));
                await ForceStopAllBotsAsync(instances);
            }

            // Phase 4: Restart slave instances
            SetState(RestartState.RestartingSlaves);
            var slaves = instances.Where(i => i.ProcessId != Environment.ProcessId).ToList();
            await RestartSlaveInstancesAsync(slaves, result);

            // Phase 5: Restart master instance
            SetState(RestartState.RestartingMaster);
            var master = instances.FirstOrDefault(i => i.ProcessId == Environment.ProcessId);
            if (master != null)
            {
                await RestartMasterInstanceAsync(result);
            }

            // Record successful restart
            RecordRestartDate();
            result.Success = true;

            LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.RestartCompletedSuccessfully_F4CFDEA082, new object?[] { reason }));
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Error = ex.Message;
            LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.RestartFailed_2A9607008A, new object?[] { reason, ex.Message }));
        }
        finally
        {
            SetState(RestartState.Idle);
            _restartCts?.Dispose();
            _restartCts = null;
        }

        return result;
    }

    private static void SetState(RestartState newState)
    {
        lock (_stateLock)
        {
            _currentState = newState;
        }
        LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.RestartState_214D7BD0B4, new object?[] { newState }));
    }

    private static List<InstanceInfo> DiscoverAllInstances()
    {
        var instances = new List<InstanceInfo>
        {
            new InstanceInfo
            {
                ProcessId = Environment.ProcessId,
                Port = _tcpPort,
                IsMaster = true
            }
        };

        try
        {
            var processes = Process.GetProcessesByName("TradeDex")
                .Where(p => p.Id != Environment.ProcessId);

            foreach (var process in processes)
            {
                try
                {
                    var instance = CreateInstanceFromProcess(process);
                    if (instance != null)
                    {
                        instances.Add(instance);
                    }
                }
                catch (Exception ex)
                {
                    LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToCreateInstanceFrom_61F29CCB69, new object?[] { process.Id, ex.Message }));
                }
            }
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorDiscoveringInstances_0142355E6E, new object?[] { ex.Message }));
        }

        return instances;
    }

    private static InstanceInfo? CreateInstanceFromProcess(Process process)
    {
        try
        {
            var exePath = process.MainModule?.FileName;
            if (string.IsNullOrEmpty(exePath))
                return null;

            var portFile = Path.Combine(Path.GetDirectoryName(exePath)!, $"TradeDex_{process.Id}.port");
            if (!File.Exists(portFile))
                return null;

            var portText = File.ReadAllText(portFile).Trim();
            // Port file now contains TCP port on first line, web port on second line (for slaves)
            var lines = portText.Split('\n', '\r').Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();
            if (lines.Length == 0 || !int.TryParse(lines[0], out var port))
                return null;

            return new InstanceInfo
            {
                ProcessId = process.Id,
                Port = port,
                IsMaster = false
            };
        }
        catch
        {
            return null;
        }
    }

    private static async Task IdleAllBotsAsync(List<InstanceInfo> instances)
    {
        await ExecuteCommandOnAllInstancesAsync(instances, BotControlCommand.Idle, "idle");
    }

    private static async Task ExecuteCommandOnAllInstancesAsync(List<InstanceInfo> instances, BotControlCommand command, string commandName)
    {
        var tasks = instances.Select(instance => ExecuteCommandOnInstanceAsync(instance, command, commandName));
        await Task.WhenAll(tasks);
    }

    private static async Task ExecuteCommandOnInstanceAsync(InstanceInfo instance, BotControlCommand command, string commandName)
    {
        try
        {
            if (instance.IsMaster)
            {
                ExecuteLocalCommand(command);
                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SentCommandToLocalBots_45ADD53060, new object?[] { commandName }));
            }
            else
            {
                var response = await Task.Run(() => BotServer.QueryRemote(instance.Port, $"{commandName.ToUpper()}ALL"));
                if (response.StartsWith("ERROR"))
                {
                    LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToBotsOnPort_472D35364A, new object?[] { commandName, instance.Port, response }));
                }
                else
                {
                    LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SentCommandToPort_667D2001DD, new object?[] { commandName, instance.Port }));
                }
            }
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorIngInstanceOnPort_7E71775379, new object?[] { commandName, instance.ProcessId, instance.Port, ex.Message }));
        }
    }

    private static void ExecuteLocalCommand(BotControlCommand command)
    {
        _mainForm!.BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
        {
            var sendAllMethod = _mainForm.GetType().GetMethod("SendAll",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            sendAllMethod?.Invoke(_mainForm, new object[] { command });
        }));
    }

    private static async Task<bool> WaitForBotsIdleAsync(List<InstanceInfo> instances)
    {
        var timeout = DateTime.Now.AddMinutes(3);
        var lastLogTime = DateTime.Now;

        while (DateTime.Now < timeout)
        {
            var allIdle = await CheckAllBotsIdleAsync(instances);
            if (allIdle)
            {
                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.AllBotsAreNowIdle_D0D1AE8B71));
                return true;
            }

            // Log progress every 10 seconds
            if ((DateTime.Now - lastLogTime).TotalSeconds >= 10)
            {
                var remaining = (int)(timeout - DateTime.Now).TotalSeconds;
                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.StillWaitingForBotsTo_D5FC9979DB, new object?[] { remaining }));
                lastLogTime = DateTime.Now;
            }

            await Task.Delay(2000);
        }

        return false;
    }

    private static async Task<bool> CheckAllBotsIdleAsync(List<InstanceInfo> instances)
    {
        try
        {
            var tasks = instances.Select(instance => CheckInstanceBotsIdleAsync(instance));
            var results = await Task.WhenAll(tasks);
            return results.All(idle => idle);
        }
        catch
        {
            return false;
        }
    }

    private static async Task<bool> CheckInstanceBotsIdleAsync(InstanceInfo instance)
    {
        try
        {
            if (instance.IsMaster)
            {
                return CheckLocalBotsIdle();
            }
            else
            {
                return await CheckRemoteBotsIdleAsync(instance.Port);
            }
        }
        catch
        {
            return false;
        }
    }

    private static bool CheckLocalBotsIdle()
    {
        // Access _botsForm field to get BotPanel
        var botsFormField = _mainForm!.GetType().GetField("_botsForm",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        if (botsFormField?.GetValue(_mainForm) is Form botsForm)
        {
            var botPanelProperty = botsForm.GetType().GetProperty("BotPanel");
            if (botPanelProperty?.GetValue(botsForm) is FlowLayoutPanel flpBots)
            {
                var controllers = flpBots.Controls.OfType<BotController>().ToList();
                return controllers.All(c =>
                {
                    var state = c.ReadBotState();
                    return state == "IDLE" || state == "STOPPED";
                });
            }
        }
        return true;
    }

    private static async Task<bool> CheckRemoteBotsIdleAsync(int port)
    {
        return await Task.Run(() =>
        {
            var botsResponse = BotServer.QueryRemote(port, "LISTBOTS");
            if (!botsResponse.StartsWith("{") || !botsResponse.Contains("Bots"))
                return true;

            try
            {
                var botsData = JsonSerializer.Deserialize<Dictionary<string, List<Dictionary<string, object>>>>(botsResponse);
                if (botsData?.ContainsKey("Bots") == true)
                {
                    return botsData["Bots"].All(b =>
                    {
                        if (b.TryGetValue("Status", out var status))
                        {
                            var statusStr = status?.ToString()?.ToUpperInvariant() ?? "";
                            return statusStr == "IDLE" || statusStr == "STOPPED";
                        }
                        return true;
                    });
                }
            }
            catch
            {
                // If we can't parse the response, assume not idle
                return false;
            }
            return true;
        });
    }

    private static async Task ForceStopAllBotsAsync(List<InstanceInfo> instances)
    {
        LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ForceStoppingAllBotsDue_CDB37D0DB2));
        await ExecuteCommandOnAllInstancesAsync(instances, BotControlCommand.Stop, "stop");
    }

    private static async Task RestartSlaveInstancesAsync(List<InstanceInfo> slaves, RestartResult result)
    {
        foreach (var slave in slaves)
        {
            var instanceResult = new InstanceRestartResult
            {
                Port = slave.Port,
                ProcessId = slave.ProcessId
            };

            try
            {
                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.RestartingSlaveInstanceOnPort_D4C651FEAD, new object?[] { slave.Port }));

                // First ensure all bots are stopped on this instance
                var stopResponse = BotServer.QueryRemote(slave.Port, "STOPALL");
                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.StopCommandSentToPort_90CE99BD2B, new object?[] { slave.Port, stopResponse }));
                await Task.Delay(1000);

                var response = BotServer.QueryRemote(slave.Port, "SELFRESTARTALL");
                if (!response.StartsWith("ERROR"))
                {
                    instanceResult.Success = true;
                    LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.RestartCommandSentToPort_E716B1FB9F, new object?[] { slave.Port }));

                    // Wait for process termination
                    var terminated = await WaitForProcessTerminationAsync(slave.ProcessId, 30);
                    if (terminated)
                    {
                        LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ProcessTerminatedSuccessfully_9AA3CA4A81, new object?[] { slave.ProcessId }));

                        // Wait for instance to come back online
                        var backOnline = await WaitForInstanceOnlineAsync(slave.Port, 60);
                        if (backOnline)
                        {
                            LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.InstanceOnPortIsBack_D524FBA418, new object?[] { slave.Port }));
                        }
                        else
                        {
                            LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.InstanceOnPortDidNot_21A3B2B2A3, new object?[] { slave.Port }));
                        }
                    }
                    else
                    {
                        LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ProcessDidNotTerminateIn_84773F870B, new object?[] { slave.ProcessId }));
                    }
                }
                else
                {
                    instanceResult.Error = response;
                    LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToRestartPort_F424F60FF6, new object?[] { slave.Port, response }));
                }
            }
            catch (Exception ex)
            {
                instanceResult.Error = ex.Message;
                LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorRestartingPort_50A77A1C5B, new object?[] { slave.Port, ex.Message }));
            }

            result.InstanceResults.Add(instanceResult);
        }
    }

    private static async Task RestartMasterInstanceAsync(RestartResult result)
    {
        LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.PreparingToRestartMasterInstance_71D11DB25D));

        // Save current process IDs before restart
        SavePreRestartProcessIds();

        // Create restart flag for post-restart detection
        File.WriteAllText(RestartFlagPath, DateTime.Now.ToString());

        result.MasterRestarting = true;

        // Give a moment for any pending operations
        await Task.Delay(2000);

        // Restart the application
        _mainForm!.BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
        {
            Application.Restart();
        }));
    }

    private static void SavePreRestartProcessIds()
    {
        try
        {
            var pids = new List<int>();

            // Add current process ID
            pids.Add(Environment.ProcessId);

            // Add all PokeBot process IDs
            var processes = Process.GetProcessesByName("TradeDex");
            foreach (var process in processes)
            {
                try
                {
                    pids.Add(process.Id);
                }
                catch { }
            }

            var json = JsonSerializer.Serialize(pids);
            File.WriteAllText(PreRestartPidsPath, json);
            LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SavedProcessIdsBeforeRestart_CB564FF4EA, new object?[] { pids.Count }));
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToSavePreRestart_63B8495B34, new object?[] { ex.Message }));
        }
    }

    private static async Task<bool> WaitForProcessTerminationAsync(int processId, int timeoutSeconds)
    {
        var endTime = DateTime.Now.AddSeconds(timeoutSeconds);

        while (DateTime.Now < endTime)
        {
            try
            {
                var process = Process.GetProcessById(processId);
                if (process.HasExited)
                    return true;
            }
            catch (ArgumentException)
            {
                // Process not found = terminated
                return true;
            }

            await Task.Delay(500);
        }

        return false;
    }

    private static async Task<bool> WaitForInstanceOnlineAsync(int port, int timeoutSeconds)
    {
        var endTime = DateTime.Now.AddSeconds(timeoutSeconds);

        while (DateTime.Now < endTime)
        {
            if (IsPortOpen(port))
            {
                await Task.Delay(1000); // Give it a moment to fully initialize
                return true;
            }

            await Task.Delay(1000);
        }

        return false;
    }

    private static bool IsPortOpen(int port)
    {
        try
        {
            using var client = new System.Net.Sockets.TcpClient();
            var result = client.BeginConnect("127.0.0.1", port, null, null);
            var success = result.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(1));
            if (success)
            {
                client.EndConnect(result);
                return true;
            }
            return false;
        }
        catch
        {
            return false;
        }
    }
    #endregion

    #region Post-Restart Startup
    private static void CheckPostRestartStartup()
    {
        try
        {
            if (!File.Exists(RestartFlagPath))
                return;

            LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.PostRestartStartupDetectedInitiating_6F333A204C));
            File.Delete(RestartFlagPath);

            // Kill any lingering old processes
            KillOldProcesses();

            // Start the post-restart sequence asynchronously
            Task.Run(() => ExecutePostRestartSequenceAsync());
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorInPostRestartStartup_1372B36358, new object?[] { ex.Message }));
        }
    }

    private static void KillOldProcesses()
    {
        try
        {
            if (!File.Exists(PreRestartPidsPath))
                return;

            var json = File.ReadAllText(PreRestartPidsPath);
            var oldPids = JsonSerializer.Deserialize<List<int>>(json);
            File.Delete(PreRestartPidsPath); // Clean up the file

            if (oldPids == null || oldPids.Count == 0)
                return;

            LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CheckingForOldProcessIds_B3FCB5AAE6, new object?[] { oldPids.Count }));

            var currentPid = Environment.ProcessId;
            var killedCount = 0;

            foreach (var pid in oldPids)
            {
                // Don't kill the current process
                if (pid == currentPid)
                    continue;

                try
                {
                    var process = Process.GetProcessById(pid);
                    if (process != null && !process.HasExited)
                    {
                        LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.KillingLingeringOldProcess_2ACFC1E83A, new object?[] { pid, process.ProcessName }));
                        process.Kill();
                        process.WaitForExit(5000); // Wait up to 5 seconds for it to exit
                        killedCount++;
                    }
                }
                catch (ArgumentException)
                {
                    // Process doesn't exist, that's fine
                }
                catch (Exception ex)
                {
                    LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToKillOldProcess_78F97BCD05, new object?[] { pid, ex.Message }));
                }
            }

            if (killedCount > 0)
            {
                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.KilledLingeringOldProcesses_EECEC34048, new object?[] { killedCount }));
                // Give a moment for processes to fully terminate
                Thread.Sleep(1000);
            }
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorKillingOldProcesses_4E40FC1805, new object?[] { ex.Message }));
        }
    }

    private static async Task ExecutePostRestartSequenceAsync()
    {
        await Task.Delay(5000); // Give system time to stabilize

        const int maxAttempts = 12;
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            try
            {
                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.PostRestartStartupAttempt_1FC2A06660, new object?[] { attempt + 1, maxAttempts }));

                // Start all bots
                await StartAllBotsAsync();

                LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.PostRestartStartupSequenceCompleted_537683C756));
                break;
            }
            catch (Exception ex)
            {
                LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorDuringPostRestartStartup_7B05695806, new object?[] { attempt + 1, ex.Message }));
                if (attempt < maxAttempts - 1)
                    await Task.Delay(5000);
            }
        }
    }

    private static async Task StartAllBotsAsync()
    {
        // Start local bots
        ExecuteLocalCommand(BotControlCommand.Start);
        LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.StartCommandSentToLocal_F7946D1420));

        // Start remote instances
        var instances = GetAllRunningInstances();
        if (instances.Count > 0)
        {
            LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FoundRemoteInstancesSendingStart_21445F0A0A, new object?[] { instances.Count }));

            var tasks = instances.Select(async instance =>
            {
                try
                {
                    var response = await Task.Run(() => BotServer.QueryRemote(instance.Port, "STARTALL"));
                    LogUtil.LogInfoLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.StartCommandSentToPort_26DFB8F730, new object?[] { instance.Port, response }));
                }
                catch (Exception ex)
                {
                    LogUtil.LogErrorLocalized("RestartManager", global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToSendStartCommand_5658C68391, new object?[] { instance.Port, ex.Message }));
                }
            });

            await Task.WhenAll(tasks);
        }
    }

    private static List<(int Port, int ProcessId)> GetAllRunningInstances()
    {
        var instances = new List<(int, int)>();

        try
        {
            var processes = Process.GetProcessesByName("TradeDex")
                .Where(p => p.Id != Environment.ProcessId);

            foreach (var process in processes)
            {
                try
                {
                    var exePath = process.MainModule?.FileName;
                    if (string.IsNullOrEmpty(exePath))
                        continue;

                    var portFile = Path.Combine(Path.GetDirectoryName(exePath)!, $"TradeDex_{process.Id}.port");
                    if (!File.Exists(portFile))
                        continue;

                    var portText = File.ReadAllText(portFile).Trim();
                    // Port file now contains TCP port on first line, web port on second line (for slaves)
                    var lines = portText.Split('\n', '\r').Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();
                    if (lines.Length == 0 || !int.TryParse(lines[0], out var port))
                        continue;

                    if (IsPortOpen(port))
                    {
                        instances.Add((port, process.Id));
                    }
                }
                catch { }
            }
        }
        catch { }

        return instances;
    }
    #endregion
}

#region Data Classes
public enum RestartState
{
    Idle,
    Preparing,
    DiscoveringInstances,
    IdlingBots,
    WaitingForIdle,
    RestartingSlaves,
    RestartingMaster
}

public enum RestartReason
{
    Manual,
    Scheduled
}

public class RestartScheduleConfig
{
    public bool Enabled { get; set; } = false;
    public string Time { get; set; } = "00:00";
}

public class RestartResult
{
    public bool Success { get; set; }
    public RestartReason Reason { get; set; }
    public int TotalInstances { get; set; }
    public bool MasterRestarting { get; set; }
    public string? Error { get; set; }
    public List<InstanceRestartResult> InstanceResults { get; set; } = new();
}

public class InstanceRestartResult
{
    public int Port { get; set; }
    public int ProcessId { get; set; }
    public bool Success { get; set; }
    public string? Error { get; set; }
}

public class InstanceInfo
{
    public int ProcessId { get; set; }
    public int Port { get; set; }
    public bool IsMaster { get; set; }
}
#endregion
