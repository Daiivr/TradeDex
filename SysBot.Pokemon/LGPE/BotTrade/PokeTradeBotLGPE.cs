using PKHeX.Core;
using PKHeX.Core.Searching;
using SysBot.Base;
using SysBot.Pokemon.Helpers;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using static SysBot.Base.SwitchButton;
using static SysBot.Pokemon.PokeDataOffsetsLGPE;

namespace SysBot.Pokemon;

public class PokeTradeBotLGPE(PokeTradeHub<PB7> Hub, PokeBotState Config) : PokeRoutineExecutor7LGPE(Config), ICountBot, ITradeBot
{
    private readonly TradeSettings TradeSettings = Hub.Config.Trade;

    public readonly TradeAbuseSettings AbuseSettings = Hub.Config.TradeAbuse;

    public event EventHandler<Exception>? ConnectionError;

    public event EventHandler? ConnectionSuccess;

    public event Action<int>? TradeProgressChanged;


    private void OnConnectionError(Exception ex)
    {
        ConnectionError?.Invoke(this, ex);
    }

    private void OnConnectionSuccess()
    {
        ConnectionSuccess?.Invoke(this, EventArgs.Empty);
    }

    public ICountSettings Counts => TradeSettings;

    /// <summary>
    /// Folder to dump received trade data to.
    /// </summary>
    /// <remarks>If null, will skip dumping.</remarks>
    private readonly IDumper DumpSetting = Hub.Config.Folder;

    /// <summary>
    /// Synchronized start for multiple bots.
    /// </summary>
    public bool ShouldWaitAtBarrier { get; private set; }

    /// <summary>
    /// Tracks failed synchronized starts to attempt to re-sync.
    /// </summary>
    public int FailedBarrier { get; private set; }

    public override async Task MainLoop(CancellationToken token)
    {
        try
        {
            await InitializeHardware(Hub.Config.Trade, token).ConfigureAwait(false);

            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.IdentificandoLosDatosDelEntrenador_3F024752EB));
            var sav = await IdentifyTrainer(token).ConfigureAwait(false);
            RecentTrainerCache.SetRecentTrainer(sav);

            OnConnectionSuccess();
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.IniciandoElBuclePrincipalDe_338954FEE0, new object?[] { nameof(PokeTradeBotLGPE) }));
            await InnerLoop(sav, token).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            OnConnectionError(e);
            throw;
        }

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FinalizandoElBucleDe_95B33411F8, new object?[] { nameof(PokeTradeBotLGPE) }));

        await HardStop().ConfigureAwait(false);
    }

    public override async Task HardStop()
    {
        UpdateBarrier(false);
        await CleanExit(TradeSettings, CancellationToken.None).ConfigureAwait(false);
    }

    public override async Task RebootAndStop(CancellationToken t)
    {
        await ReOpenGame(Hub.Config, t).ConfigureAwait(false);
        await HardStop().ConfigureAwait(false);
        await Task.Delay(2_000, t).ConfigureAwait(false);
        if (!t.IsCancellationRequested)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ReiniciandoElBuclePrincipal_3DE4AC3787));
            await MainLoop(t).ConfigureAwait(false);
        }
    }

    public async Task ReOpenGame(PokeTradeHubConfig config, CancellationToken token)
    {
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorDetectadoReiniciandoElJuego_6E280970C9));

        await CloseGame(config, token).ConfigureAwait(false);
        await StartGame(config, token).ConfigureAwait(false);
    }

    private async Task InnerLoop(SAV7b sav, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            Config.IterateNextRoutine();
            var task = Config.CurrentRoutineType switch
            {
                PokeRoutineType.Idle => DoNothing(token),
                _ => DoTrades(sav, token),
            };
            try
            {
                await task.ConfigureAwait(false);
            }
            catch (SocketException e)
            {
                Log(e.Message);
                break;
            }
        }
    }

    private async Task DoNothing(CancellationToken token)
    {
        int waitCounter = 0;
        while (!token.IsCancellationRequested && Config.NextRoutineType == PokeRoutineType.Idle)
        {
            if (waitCounter == 0)
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.NoHayTareaAsignadaEsperando_82ED62175B));
            waitCounter++;
            if (waitCounter % 10 == 0 && Hub.Config.AntiIdle)
                await Click(B, 1_000, token).ConfigureAwait(false);
            else
                await Task.Delay(1_000, token).ConfigureAwait(false);
        }
    }

    private async Task DoTrades(SAV7b sav, CancellationToken token)
    {
        var type = Config.CurrentRoutineType;
        int waitCounter = 0;
        while (!token.IsCancellationRequested && Config.NextRoutineType == type)
        {
            var (detail, priority) = GetTradeData(type);
            if (detail is null)
            {
                await WaitForQueueStep(waitCounter++, token).ConfigureAwait(false);
                continue;
            }
            waitCounter = 0;

            string tradetype = $" ({detail.Type})";
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.IniciandoElSiguienteIntercambioObteniendo_246E21B5FC, new object?[] { type, tradetype }));
            TradeProgressChanged?.Invoke(2);

            Hub.Config.Stream.StartTrade(this, detail, Hub);
            Hub.Queues.StartTrade(this, detail);

            await PerformTrade(sav, detail, type, priority, token).ConfigureAwait(false);
        }
    }

    private async Task WaitForQueueStep(int waitCounter, CancellationToken token)
    {
        if (waitCounter == 0)
        {
            // Updates the assets.
            Hub.Config.Stream.IdleAssets(this);
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.NadaQueRevisarEsperandoNuevos_49A30A6F65));
            TradeProgressChanged?.Invoke(0);

        }

        const int interval = 10;
        if (waitCounter % interval == interval - 1 && Hub.Config.AntiIdle)
            await Click(B, 1_000, token).ConfigureAwait(false);
        else
            await Task.Delay(1_000, token).ConfigureAwait(false);
    }

    protected virtual (PokeTradeDetail<PB7>? detail, uint priority) GetTradeData(PokeRoutineType type)
    {
        string botName = Connection.Name;
        if (Hub.Queues.TryDequeue(type, out var detail, out var priority, botName))
            return (detail, priority);
        if (Hub.Queues.TryDequeueLedy(out detail))
            return (detail, PokeTradePriorities.TierFree);
        return (null, PokeTradePriorities.TierFree);
    }

    private async Task PerformTrade(SAV7b sav, PokeTradeDetail<PB7> detail, PokeRoutineType type, uint priority, CancellationToken token)
    {
        PokeTradeResult result;
        try
        {
            detail.IsProcessing = true;

            result = await PerformLinkCodeTrade(sav, detail, token).ConfigureAwait(false);
            if (result == PokeTradeResult.Success)
                return;
        }
        catch (SocketException socket)
        {
            Log(socket.Message);
            result = PokeTradeResult.ExceptionConnection;
            HandleAbortedTrade(detail, type, priority, result);
            throw; // let this interrupt the trade loop. re-entering the trade loop will recheck the connection.
        }
        catch (Exception e)
        {
            Log(e.Message);
            result = PokeTradeResult.ExceptionInternal;
        }

        HandleAbortedTrade(detail, type, priority, result);
    }

    private void HandleAbortedTrade(PokeTradeDetail<PB7> detail, PokeRoutineType type, uint priority, PokeTradeResult result)
    {
        detail.IsProcessing = false;
        if (result.ShouldAttemptRetry() && detail.Type != PokeTradeType.Random && !detail.IsRetry)
        {
            detail.IsRetry = true;
            Hub.Queues.Enqueue(type, detail, Math.Min(priority, PokeTradePriorities.Tier2));
            detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.UpsAlgoOcurriTeVolver_95A424ABFC));
        }
        else
        {
            detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.UpsAlgoOcurriCancelandoEl_9D72E18F2D, new object?[] { result.GetDescription() }));
            TradeProgressChanged?.Invoke(0);

            detail.TradeCanceled(this, result);
        }
    }

    private async Task<PokeTradeResult> PerformLinkCodeTrade(SAV7b sav, PokeTradeDetail<PB7> poke, CancellationToken token)
    {
        UpdateBarrier(poke.IsSynchronized);
        poke.TradeInitialize(this);
        Hub.Config.Stream.EndEnterCode(this);
        var toSend = poke.TradeData;
        if (Hub.Config.Legality.UseTradePartnerInfo && !poke.IgnoreAutoOT)
        {
            var trainerID = poke.Trainer.ID;
            var tradeCodeStorage1 = new TradeCodeStorage();
            var tradeDetails = tradeCodeStorage1.GetTradeDetails(trainerID);
            if (tradeDetails != null && tradeDetails.TID != 0 && tradeDetails.SID != 0)
            {
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.AplicandoAutootAlPokMon_71F5EA847B, new object?[] { tradeDetails.OT, tradeDetails.TID, tradeDetails.SID }));
                var updatedToSend = await ApplyAutoOT(toSend, trainerID);
                if (updatedToSend != null)
                {
                    toSend = updatedToSend;
                    poke.TradeData = updatedToSend;
                }
            }
        }
        if (toSend.Species != 0)
            await WriteBoxPokemon(toSend, 0, 0, token);
        if (!await IsOnOverworldStandard(token))
        {
            await ExitTrade(true, token).ConfigureAwait(false);
            return PokeTradeResult.RecoverStart;
        }
        await Click(X, 2000, token).ConfigureAwait(false);
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.AbriendoElMen_17B5277D04));
        TradeProgressChanged?.Invoke(5);

        while (BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 4, token), 0) != menuscreen)
        {
            await Click(B, 2000, token);
            await Click(X, 2000, token);
        }

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeleccionandoComunicar_D8EF22898B));
        TradeProgressChanged?.Invoke(11);

        await SetStick(SwitchStick.RIGHT, 30000, 0, 0, token).ConfigureAwait(false);
        await SetStick(SwitchStick.RIGHT, 0, 0, 0, token).ConfigureAwait(false);
        while (BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 2, token), 0) == menuscreen || BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 4, token), 0) == waitingtotradescreen)
        {
            await Click(A, 1000, token);
            if (BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 2, token), 0) == savescreen || BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 2, token), 0) == savescreen2)
            {
                while (!await IsOnOverworldStandard(token))
                {
                    await Click(B, 1000, token);
                }
                await Click(X, 2000, token).ConfigureAwait(false);
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.AbriendoElMen_17B5277D04));
                TradeProgressChanged?.Invoke(5);

                while (BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 4, token), 0) != menuscreen)
                {
                    await Click(B, 2000, token);
                    await Click(X, 2000, token);
                }
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeleccionandoComunicar_D8EF22898B));
                TradeProgressChanged?.Invoke(11);

                await SetStick(SwitchStick.RIGHT, 30000, 0, 0, token).ConfigureAwait(false);
                await SetStick(SwitchStick.RIGHT, 0, 0, 0, token).ConfigureAwait(false);
            }
        }
        await Task.Delay(2000, token).ConfigureAwait(false);
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeleccionandoConexiLejana_FFDC431562));
        TradeProgressChanged?.Invoke(16);


        await SetStick(SwitchStick.RIGHT, 0, -30000, 0, token).ConfigureAwait(false);
        await SetStick(SwitchStick.RIGHT, 0, 0, 0, token).ConfigureAwait(false);
        await Click(A, 10000, token).ConfigureAwait(false);

        await Click(A, 1000, token).ConfigureAwait(false);
        await EnterLinkCodeLG(poke, token);
        poke.TradeSearching(this);
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.BuscandoAlUsuario_BFBFA0184E, new object?[] { poke.Trainer.TrainerName }));
        TradeProgressChanged?.Invoke(48);

        await Task.Delay(3000, token).ConfigureAwait(false);
        var btimeout = new Stopwatch();
        btimeout.Restart();

        while (await LGIsinwaitingScreen(token))
        {
            await Task.Delay(100, token);
            if (btimeout.ElapsedMilliseconds >= 45_000)
            {
                poke.TradeCanceled(this, PokeTradeResult.NoTrainerFound);
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.NoEncontrado_12247F874B, new object?[] { poke.Trainer.TrainerName }));

                await ExitTrade(false, token);
                Hub.Config.Stream.EndEnterCode(this);
                return PokeTradeResult.NoTrainerFound;
            }
        }
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.Encontrado_3D96081335, new object?[] { poke.Trainer.TrainerName }));
        TradeProgressChanged?.Invoke(53);

        await Task.Delay(10000, token).ConfigureAwait(false);
        var tradepartnersav = new SAV7b();
        var tradepartnersav2 = new SAV7b();
        var tpsarray = await SwitchConnection.ReadBytesAsync(TradePartnerData, 0x168, token);
        tpsarray.CopyTo(tradepartnersav.Blocks.Status.Data);
        var tpsarray2 = await SwitchConnection.ReadBytesAsync(TradePartnerData2, 0x168, token);
        tpsarray2.CopyTo(tradepartnersav2.Blocks.Status.Data);

        var tradeCodeStorage = new TradeCodeStorage();

        if (tradepartnersav.OT != sav.OT)
        {
            uint displaySID = BinaryPrimitives.ReadUInt32LittleEndian(tradepartnersav.Blocks.Status.Data[0..4]) / 1_000_000;
            uint displayTID = BinaryPrimitives.ReadUInt32LittleEndian(tradepartnersav.Blocks.Status.Data[0..4]) % 1_000_000;
            string tid7 = displayTID.ToString("D6");
            string sid7 = displaySID.ToString("D4");
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SeEncontrAlCompaEro_3622DFD23F, new object?[] { tradepartnersav.OT, tid7, sid7, tradepartnersav.Version }));
            TradeProgressChanged?.Invoke(60);

            // Save the OT, TID7, and SID7 information in the TradeCodeStorage for tradepartnersav
            tradeCodeStorage.UpdateTradeDetails(poke.Trainer.ID, tradepartnersav.OT, int.Parse(tid7), int.Parse(sid7));

            // Send notification with trainer details
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.EntrenadorComercialDeEnlaceEncontrado_079EB39715, new object?[] { tradepartnersav2.OT, tid7, sid7 }));
        }

        if (tradepartnersav2.OT != sav.OT)
        {
            uint displaySID = BinaryPrimitives.ReadUInt32LittleEndian(tradepartnersav2.Blocks.Status.Data[0..4]) / 1_000_000;
            uint displayTID = BinaryPrimitives.ReadUInt32LittleEndian(tradepartnersav2.Blocks.Status.Data[0..4]) % 1_000_000;
            string tid7 = displayTID.ToString("D6");
            string sid7 = displaySID.ToString("D4");
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SeEncontrAlCompaEro_7878E58C03, new object?[] { tradepartnersav2.OT, tid7, sid7 }));
            TradeProgressChanged?.Invoke(60);


            // Save the OT, TID7, and SID7 information in the TradeCodeStorage for tradepartnersav2
            tradeCodeStorage.UpdateTradeDetails(poke.Trainer.ID, tradepartnersav2.OT, int.Parse(tid7), int.Parse(sid7));

            // Send notification with trainer details
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.EntrenadorComercialDeEnlaceEncontrado_079EB39715, new object?[] { tradepartnersav2.OT, tid7, sid7 }));
        }


        if (poke.Type == PokeTradeType.Dump)
        {
            var result = await ProcessDumpTradeAsync(poke, token).ConfigureAwait(false);
            await ExitTrade(false, token).ConfigureAwait(false);
            return result;
        }
        if (poke.Type == PokeTradeType.Clone)
        {
            var result = await ProcessCloneTradeAsync(poke, sav, token);
            await ExitTrade(false, token);
            return result;
        }
        while (BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 2, token), 0) == Boxscreen)
        {
            await Click(A, 1000, token);
        }
        poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.TienesSegundosParaSeleccionarTu_EC733D0792));
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.EsperandoEnLaPantallaDe_39A2E5FB71));

        await Task.Delay(5_000, token).ConfigureAwait(false);
        Log(PokeTradeBotUtil.FormatFinalTrainerInfo(toSend));
        var tradeResult = await ConfirmAndStartTrading(poke, 0, token);
        if (tradeResult != PokeTradeResult.Success)
        {
            if (tradeResult == PokeTradeResult.TrainerLeft)
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.IntercambioCanceladoPorqueElEntrenador_022F57418A));
            TradeProgressChanged?.Invoke(0);

            await ExitTrade(false, token).ConfigureAwait(false);
            return tradeResult;
        }

        if (token.IsCancellationRequested)
        {
            await ExitTrade(false, token).ConfigureAwait(false);
            return PokeTradeResult.ExceptionInternal;
        }

        //trade was successful
        var received = await ReadPokemon(GetSlotOffset(0, 0), token);

        // Pokémon in b1s1 is same as the one they were supposed to receive (was never sent).
        if (SearchUtil.HashByDetails(received) == SearchUtil.HashByDetails(toSend) && received.Checksum == toSend.Checksum)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ElUsuarioNoCompletEl_E090E617B8));
            TradeProgressChanged?.Invoke(0);

            await ExitTrade(false, token).ConfigureAwait(false);
            return PokeTradeResult.TrainerTooSlow;
        }

        // As long as we got rid of our inject in b1s1, assume the trade went through.
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ElUsuarioCompletElIntercambio_FBF6E24442));
        TradeProgressChanged?.Invoke(100);


        UpdateCountsAndExport(poke, received, toSend);
        poke.TradeFinished(this, received);

        // Still need to wait out the trade animation.
        await Task.Delay(10_000, token).ConfigureAwait(false);

        await ExitTrade(false, token).ConfigureAwait(false);
        return PokeTradeResult.Success;
    }

    private void UpdateCountsAndExport(PokeTradeDetail<PB7> poke, PB7 received, PB7 toSend)
    {
        var counts = TradeSettings;
        if (poke.Type == PokeTradeType.Random)
            counts.CountStatsSettings.AddCompletedDistribution();
        else if (poke.Type == PokeTradeType.Clone)
            counts.CountStatsSettings.AddCompletedClones();
        else
            counts.CountStatsSettings.AddCompletedTrade();

        if (DumpSetting.Dump && !string.IsNullOrEmpty(DumpSetting.DumpFolder))
        {
            var subfolder = poke.Type.ToString().ToLower();
            var service = poke.Notifier.GetType().ToString().ToLower();
            var tradedFolder = service.Contains("twitch") ? Path.Combine("traded", "twitch") : service.Contains("discord") ? Path.Combine("traded", "discord") : "traded";
            DumpPokemon(DumpSetting.DumpFolder, subfolder, received); // received by bot
            if (poke.Type is PokeTradeType.Specific or PokeTradeType.Clone)
                DumpPokemon(DumpSetting.DumpFolder, tradedFolder, toSend); // sent to partner
        }
    }

    private async Task<PokeTradeResult> ConfirmAndStartTrading(PokeTradeDetail<PB7> detail, int slot, CancellationToken token)
    {
        // We'll keep watching B1S1 for a change to indicate a trade started -> should try quitting at that point.
        var oldEC = await Connection.ReadBytesAsync((uint)GetSlotOffset(0, slot), 8, token).ConfigureAwait(false);
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfirmandoIniciandoElIntercambio_E8741DC3BC));
        TradeProgressChanged?.Invoke(76);

        await Click(A, 3_000, token).ConfigureAwait(false);
        for (int i = 0; i < 10; i++)
        {
            if (BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 2, token), 0) == Boxscreen
                || BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 2, token), 0) == menuscreen)
                return PokeTradeResult.TrainerLeft;

            await Click(A, 1_500, token).ConfigureAwait(false);
        }

        var tradeCounter = 0;
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.RevisandoSiSeRecibiUn_F28AC78FBE));
        TradeProgressChanged?.Invoke(85);

        while (true)
        {
            var newEC = await Connection.ReadBytesAsync((uint)GetSlotOffset(0, slot), 8, token).ConfigureAwait(false);
            if (!newEC.SequenceEqual(oldEC))
            {
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.CambioDetectadoEnLaRanura_C6E76AF187));
                TradeProgressChanged?.Invoke(92);

                await Task.Delay(15_000, token).ConfigureAwait(false);
                return PokeTradeResult.Success;
            }

            tradeCounter++;

            if (tradeCounter >= Hub.Config.Trade.TradeConfiguration.TradeAnimationMaxDelaySeconds)
            {
                // If we don't detect a B1S1 change, the trade didn't go through in that time.
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.NoSeDetectUnCambio_7A8D08B99D));
                TradeProgressChanged?.Invoke(0);

                await Click(B, 1_000, token).ConfigureAwait(false);
                return PokeTradeResult.TrainerTooSlow;
            }

            if (await IsOnOverworldStandard(token))
                return PokeTradeResult.TrainerLeft;

            await Task.Delay(1000, token);
        }
    }

    private async Task<PokeTradeResult> ProcessCloneTradeAsync(PokeTradeDetail<PB7> detail, SAV7b sav, CancellationToken token)
    {
        detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ResaltaElPokMonEn_73C25842E6));
        await Task.Delay(10_000, token);
        var offereddatac = await SwitchConnection.ReadBytesAsync(OfferedPokemon, 0x104, token);
        var offeredpbmc = new PB7(offereddatac);
        List<PB7> clonelist = new();
        clonelist.Add(offeredpbmc);
        detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.AgregasteLaListaDeClonaci_8661BB4844, new object?[] { (Species)offeredpbmc.Species }));

        for (int i = 0; i < 6; i++)
        {
            await Task.Delay(5_000, token);
            var newoffereddata = await SwitchConnection.ReadBytesAsync(OfferedPokemon, 0x104, token);
            var newofferedpbm = new PB7(newoffereddata);
            if (clonelist.Any(z => SearchUtil.HashByDetails(z) == SearchUtil.HashByDetails(newofferedpbm)))
            {
                continue;
            }
            else
            {
                clonelist.Add(newofferedpbm);
                offeredpbmc = newofferedpbm;
                detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.AgregasteLaListaDeClonaci_8661BB4844, new object?[] { (Species)offeredpbmc.Species }));
            }
        }

        var clonestring = new StringBuilder();
        foreach (var k in clonelist)
            clonestring.AppendLine($"{(Species)k.Species}");
        detail.SendNotification(this, clonestring.ToString());

        detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SaliendoDelIntercambioParaInyectar_9839AAE1F5));

        await ExitTrade(false, token);
        foreach (var g in clonelist)
        {
            await WriteBoxPokemon(g, 0, clonelist.IndexOf(g), token);
            await Task.Delay(1000, token);
        }
        await Click(X, 2000, token).ConfigureAwait(false);
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.AbriendoElMen_17B5277D04));
        TradeProgressChanged?.Invoke(5);

        while (BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 4, token), 0) != menuscreen)
        {
            await Click(B, 2000, token);
            await Click(X, 2000, token);
        }

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeleccionandoComunicar_D8EF22898B));
        TradeProgressChanged?.Invoke(11);

        await SetStick(SwitchStick.RIGHT, 30000, 0, 0, token).ConfigureAwait(false);
        await SetStick(SwitchStick.RIGHT, 0, 0, 0, token).ConfigureAwait(false);
        while (BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 2, token), 0) == menuscreen || BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 4, token), 0) == waitingtotradescreen)
        {
            await Click(A, 1000, token);
            if (BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 2, token), 0) == savescreen || BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 2, token), 0) == savescreen2)
            {
                while (!await IsOnOverworldStandard(token))
                {
                    await Click(B, 1000, token);
                }
                await Click(X, 2000, token).ConfigureAwait(false);
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.AbriendoElMen_17B5277D04));
                TradeProgressChanged?.Invoke(5);

                while (BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 4, token), 0) != menuscreen)
                {
                    await Click(B, 2000, token);
                    await Click(X, 2000, token);
                }
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeleccionandoComunicar_D8EF22898B));
                TradeProgressChanged?.Invoke(11);

                await SetStick(SwitchStick.RIGHT, 30000, 0, 0, token).ConfigureAwait(false);
                await SetStick(SwitchStick.RIGHT, 0, 0, 0, token).ConfigureAwait(false);
            }
        }
        await Task.Delay(2000, token);
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeleccionandoConexiLejana_FFDC431562));
        TradeProgressChanged?.Invoke(16);


        await SetStick(SwitchStick.RIGHT, 0, -30000, 0, token).ConfigureAwait(false);
        await SetStick(SwitchStick.RIGHT, 0, 0, 0, token).ConfigureAwait(false);
        await Click(A, 10000, token).ConfigureAwait(false);

        await Click(A, 1000, token).ConfigureAwait(false);
        await EnterLinkCodeLG(detail, token);
        detail.TradeSearching(this);
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.BuscandoAlUsuario_BFBFA0184E, new object?[] { detail.Trainer.TrainerName }));
        TradeProgressChanged?.Invoke(48);

        var btimeout = new Stopwatch();
        while (await LGIsinwaitingScreen(token))
        {
            await Task.Delay(100, token);
            if (btimeout.ElapsedMilliseconds >= 45_000)
            {
                detail.TradeCanceled(this, PokeTradeResult.NoTrainerFound);
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.NoEncontrado_12247F874B, new object?[] { detail.Trainer.TrainerName }));
                TradeProgressChanged?.Invoke(0);

                await ExitTrade(false, token);
                Hub.Config.Stream.EndEnterCode(this);
                return PokeTradeResult.NoTrainerFound;
            }
        }

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.Encontrado_3D96081335, new object?[] { detail.Trainer.TrainerName }));
        TradeProgressChanged?.Invoke(53);

        await Task.Delay(10000, token);
        var tradepartnersav = new SAV7b();
        var tradepartnersav2 = new SAV7b();
        var tpsarray = await SwitchConnection.ReadBytesAsync(TradePartnerData, 0x168, token);
        tpsarray.CopyTo(tradepartnersav.Blocks.Status.Data);
        var tpsarray2 = await SwitchConnection.ReadBytesAsync(TradePartnerData2, 0x168, token);
        tpsarray2.CopyTo(tradepartnersav2.Blocks.Status.Data);
        if (tradepartnersav.OT != sav.OT)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SeEncontrAlCompaEro_7713871E0F, new object?[] { tradepartnersav.OT, tradepartnersav.DisplayTID, tradepartnersav.DisplaySID, tradepartnersav.Version }));
            TradeProgressChanged?.Invoke(60);
            detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.EntrenadorEncontradoAquiEstaTu_2ECE1C379A, new object?[] { tradepartnersav.OT, tradepartnersav.DisplayTID, tradepartnersav.DisplaySID, tradepartnersav.Version }));
        }

        if (tradepartnersav2.OT != sav.OT)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SeEncontrAlCompaEro_2466994772, new object?[] { tradepartnersav2.OT, tradepartnersav2.DisplayTID, tradepartnersav2.DisplaySID }));
            TradeProgressChanged?.Invoke(60);
            detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.EntrenadorEncontradoAquiEstaTu_2ECE1C379A, new object?[] { tradepartnersav2.OT, tradepartnersav2.DisplayTID, tradepartnersav2.DisplaySID, tradepartnersav.Version }));
        }
        foreach (var t in clonelist)
        {
            for (int q = 0; q < clonelist.IndexOf(t); q++)
            {
                await SetStick(SwitchStick.RIGHT, 30000, 0, 0, token);
                await SetStick(SwitchStick.RIGHT, 0, 0, 1000, token).ConfigureAwait(false);
            }

            while (BitConverter.ToUInt16(await SwitchConnection.ReadBytesMainAsync(ScreenOff, 2, token), 0) == Boxscreen)
            {
                await Click(A, 1000, token);
            }

            detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.EnviandoTienesSegundosParaSeleccionar_5ABC0FCEDB, new object?[] { (Species)t.Species }));
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.EsperandoEnLaPantallaDe_39A2E5FB71));
            TradeProgressChanged?.Invoke(70);

            await Task.Delay(10_000, token).ConfigureAwait(false);
            detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.TeQuedanSegundosParaLlegar_7D22837802));
            await Task.Delay(5_000, token);

            var tradeResult = await ConfirmAndStartTrading(detail, clonelist.IndexOf(t), token);
            if (tradeResult != PokeTradeResult.Success)
            {
                if (tradeResult == PokeTradeResult.TrainerLeft)
                    LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.IntercambioCanceladoPorqueElEntrenador_022F57418A));
                TradeProgressChanged?.Invoke(0);

                await ExitTrade(false, token).ConfigureAwait(false);
                return tradeResult;
            }

            if (token.IsCancellationRequested)
            {
                await ExitTrade(false, token).ConfigureAwait(false);
                return PokeTradeResult.RoutineCancel;
            }

            await Task.Delay(30_000, token);
        }

        await ExitTrade(false, token);
        return PokeTradeResult.Success;
    }

    private async Task<PokeTradeResult> ProcessDumpTradeAsync(PokeTradeDetail<PB7> detail, CancellationToken token)
    {
        detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ResaltaElPokMonEn_AE8342E6F0));
        var offereddata = await SwitchConnection.ReadBytesAsync(OfferedPokemon, 0x104, token);
        var offeredpbm = new PB7(offereddata);

        detail.SendLocalizedNotification(this, offeredpbm, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.AquEstElPokMon_608D6CBA2A));

        var quicktime = new Stopwatch();
        quicktime.Restart();
        while (quicktime.ElapsedMilliseconds <= 30_000)
        {
            var newoffereddata = await SwitchConnection.ReadBytesAsync(OfferedPokemon, 0x104, token);
            var newofferedpbm = new PB7(newoffereddata);
            if (SearchUtil.HashByDetails(offeredpbm) != SearchUtil.HashByDetails(newofferedpbm))
            {
                detail.SendLocalizedNotification(this, newofferedpbm, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.AquEstElPokMon_608D6CBA2A));

                offeredpbm = newofferedpbm;
            }
        }

        detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ElTiempoSeAcab_F25A58C2A7));
        return PokeTradeResult.Success;
    }

    private async Task EnterLinkCodeLG(PokeTradeDetail<PB7> poke, CancellationToken token)
    {
        if (poke.LGPETradeCode == null || !poke.LGPETradeCode.Any())
        {
            poke.LGPETradeCode = new List<Pictocodes> { Pictocodes.Pikachu, Pictocodes.Pikachu, Pictocodes.Pikachu };
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.UsandoElDigoDeIntercambio_7C2DF09DDB, new object?[] { string.Join(", ", poke.LGPETradeCode) }));
        }
        else
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.IngresandoElDigoDeIntercambio_06401DBCBB, new object?[] { string.Join(", ", poke.LGPETradeCode) }));
            TradeProgressChanged?.Invoke(22);
        }

        Hub.Config.Stream.StartEnterCode(this);
        var codePosition = 1;

        foreach (Pictocodes pc in poke.LGPETradeCode)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.IngresandoPictograma_52C3E8A6B2, new object?[] { codePosition, pc }));
            TradeProgressChanged?.Invoke(38);

            if ((int)pc > 4)
            {
                await SetStick(SwitchStick.RIGHT, 0, -30000, 0, token).ConfigureAwait(false);
                await SetStick(SwitchStick.RIGHT, 0, 0, 0, token).ConfigureAwait(false);
            }

            if ((int)pc <= 4)
            {
                for (int i = (int)pc; i > 0; i--)
                {
                    await SetStick(SwitchStick.RIGHT, 30000, 0, 0, token).ConfigureAwait(false);
                    await SetStick(SwitchStick.RIGHT, 0, 0, 0, token).ConfigureAwait(false);
                    await Task.Delay(500, token).ConfigureAwait(false);
                }
            }
            else
            {
                for (int i = (int)pc - 5; i > 0; i--)
                {
                    await SetStick(SwitchStick.RIGHT, 30000, 0, 0, token).ConfigureAwait(false);
                    await SetStick(SwitchStick.RIGHT, 0, 0, 0, token).ConfigureAwait(false);
                    await Task.Delay(500, token).ConfigureAwait(false);
                }
            }

            await Click(A, 200, token).ConfigureAwait(false);
            await Task.Delay(500, token).ConfigureAwait(false);

            if ((int)pc <= 4)
            {
                for (int i = (int)pc; i > 0; i--)
                {
                    await SetStick(SwitchStick.RIGHT, -30000, 0, 0, token).ConfigureAwait(false);
                    await SetStick(SwitchStick.RIGHT, 0, 0, 0, token).ConfigureAwait(false);
                    await Task.Delay(500, token).ConfigureAwait(false);
                }
            }
            else
            {
                for (int i = (int)pc - 5; i > 0; i--)
                {
                    await SetStick(SwitchStick.RIGHT, -30000, 0, 0, token).ConfigureAwait(false);
                    await SetStick(SwitchStick.RIGHT, 0, 0, 0, token).ConfigureAwait(false);
                    await Task.Delay(500, token).ConfigureAwait(false);
                }
            }

            if ((int)pc > 4)
            {
                await SetStick(SwitchStick.RIGHT, 0, 30000, 0, token).ConfigureAwait(false);
                await SetStick(SwitchStick.RIGHT, 0, 0, 0, token).ConfigureAwait(false);
            }

            codePosition++;
        }

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.FinalizadoElIngresoDelDigo_BFE0D35489));
        TradeProgressChanged?.Invoke(43);
    }

    private void UpdateBarrier(bool shouldWait)
    {
        if (ShouldWaitAtBarrier == shouldWait)
            return; // no change required

        ShouldWaitAtBarrier = shouldWait;
        if (shouldWait)
        {
            Hub.BotSync.Barrier.AddParticipant();
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SeUniLaBarreraConteo_573FB7899E, new object?[] { Hub.BotSync.Barrier.ParticipantCount }));
        }
        else
        {
            Hub.BotSync.Barrier.RemoveParticipant();
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SaliDeLaBarreraConteo_5E34C75C09, new object?[] { Hub.BotSync.Barrier.ParticipantCount }));
        }
    }

    private async Task ExitTrade(bool unexpected, CancellationToken token)
    {
        if (unexpected)
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ComportamientoInesperadoRecuperandoPosici_D08C5F544D));

        // Track number of attempts to exit to overworld
        int attempts = 0;
        const int MAX_ATTEMPTS = 3; // After this many attempts, restart the game

        while (!await IsOnOverworldStandard(token))
        {
            attempts++;
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.IntentoDeSalida_B45954CB1A, new object?[] { attempts }));

            // Check if we've exceeded max attempts
            if (attempts > MAX_ATTEMPTS)
            {
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.NoSePudoRegresarAl_30E99653FA));
                TradeProgressChanged?.Invoke(0);

                await RestartGameLGPE(Hub.Config, token).ConfigureAwait(false);
                return;
            }

            // Basic exit sequence
            // Press B to bring up the exit screen
            await Click(B, 1_000, token).ConfigureAwait(false);
            await Click(B, 1_000, token).ConfigureAwait(false);
            await Task.Delay(6_000, token);
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SaliendoDelIntercambio_3B2911651B));
            await Click(B, 1_000, token).ConfigureAwait(false);

            // Press A to confirm the exit
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.PresionandoParaSalir_7D6C75A024));
            await Click(A, 1_000, token).ConfigureAwait(false);

            // Wait for the exit animation/transition
            await Task.Delay(10_000, token);

            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.PresionandoParaRetrocederCompletamente_82303BE591));
            await Click(B, 1_000, token).ConfigureAwait(false);
            await Click(B, 1_000, token).ConfigureAwait(false);
            await Click(B, 1_000, token).ConfigureAwait(false);

            if (await IsOnOverworldStandard(token))
            {
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.CorrectamenteEnElOverworld_5B9F2938DD));
                return;
            }

            await Task.Delay(2_000, token);
        }

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.RegresCorrectamenteAlOverworld_F39F429A9A));
    }

    private Task<PB7?> ApplyAutoOT(PB7 toSend, ulong trainerID)
    {
        var tradeCodeStorage = new TradeCodeStorage();
        var tradeDetails = tradeCodeStorage.GetTradeDetails(trainerID);
        if (tradeDetails != null)
        {
            var cln = toSend.Clone();
#pragma warning disable CS8601 // Possible null reference assignment.
            cln.OriginalTrainerName = tradeDetails.OT;
#pragma warning restore CS8601 // Possible null reference assignment.
            cln.SetDisplayTID((uint)tradeDetails.TID);
            cln.SetDisplaySID((uint)tradeDetails.SID);

            // Only override language if Pokemon has default/config language
            // If user explicitly requested a different language, preserve it
            var configLanguage = (int)Hub.Config.Legality.GenerateLanguage;
            if (tradeDetails.Language.HasValue && tradeDetails.Language.Value >= 1 && tradeDetails.Language.Value <= 12)
            {
                // Use cached trade partner's language if available and valid
                if (toSend.Language != configLanguage && toSend.Language >= 1 && toSend.Language <= 12)
                {
                    cln.Language = toSend.Language; // Preserve explicitly requested language
                }
                else
                {
                    cln.Language = tradeDetails.Language.Value; // Use cached language
                }
            }
            else if (toSend.Language != configLanguage && toSend.Language >= 1 && toSend.Language <= 12)
            {
                cln.Language = toSend.Language; // Preserve explicitly requested language
            }
            else
            {
                cln.Language = (int)LanguageID.English; // Default to English
            }

            ClearOTTrash(cln, tradeDetails);

            if (!toSend.IsNicknamed)
                cln.ClearNickname();

            if (toSend.IsShiny)
                cln.PID = (uint)((cln.TID16 ^ cln.SID16 ^ (cln.PID & 0xFFFF) ^ toSend.ShinyXor) << 16) | (cln.PID & 0xFFFF);

            if (!toSend.ChecksumValid)
                cln.RefreshChecksum();

            var tradelgpe = new LegalityAnalysis(cln);
            if (tradelgpe.Valid)
            {
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ElPokMonEsLido_262C518AA9));
                return Task.FromResult<PB7?>(cln);
            }
            else
            {
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ElPokMonNoEs_A1471E95BD));
                Log(tradelgpe.Report());
                return Task.FromResult<PB7?>(null);
            }
        }
        else
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.NoSeEncontraronDetallesDe_2212EAE355));
            return Task.FromResult<PB7?>(null);
        }
    }

    private static void ClearOTTrash(PB7 pokemon, TradeCodeStorage.TradeCodeDetails? tradeDetails)
    {
        if (tradeDetails?.OT == null)
        {
            LogUtil.LogInfoLocalized("AutoOT", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.LosDetallesDelIntercambioEl_3378081BE3));
            return;
        }

        Span<byte> trash = pokemon.OriginalTrainerTrash;
        trash.Clear();
        string name = tradeDetails.OT;
        int maxLength = trash.Length / 2;
        int actualLength = Math.Min(name.Length, maxLength);

        for (int i = 0; i < actualLength; i++)
        {
            char value = name[i];
            trash[i * 2] = (byte)value;
            trash[(i * 2) + 1] = (byte)(value >> 8);
        }

        if (actualLength < maxLength)
        {
            trash[actualLength * 2] = 0x00;
            trash[(actualLength * 2) + 1] = 0x00;
        }
    }
}
