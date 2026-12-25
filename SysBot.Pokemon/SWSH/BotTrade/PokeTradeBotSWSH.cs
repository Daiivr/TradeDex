using PKHeX.Core;
using PKHeX.Core.Searching;
using SysBot.Base;
using SysBot.Base.Util;
using SysBot.Pokemon.Helpers;
using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using static SysBot.Base.SwitchButton;
using static SysBot.Pokemon.PokeDataOffsetsSWSH;
using static SysBot.Pokemon.TradeHub.SpecialRequests;

namespace SysBot.Pokemon;

public class PokeTradeBotSWSH(PokeTradeHub<PK8> hub, PokeBotState config) : PokeRoutineExecutor8SWSH(config), ICountBot, ITradeBot
{
    public static ISeedSearchHandler<PK8> SeedChecker { get; set; } = new NoSeedSearchHandler<PK8>();

    private readonly TradeSettings TradeSettings = hub.Config.Trade;

    private readonly TradeAbuseSettings AbuseSettings = hub.Config.TradeAbuse;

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
    private readonly FolderSettings DumpSetting = hub.Config.Folder;

    /// <summary>
    /// Synchronized start for multiple bots.
    /// </summary>
    public bool ShouldWaitAtBarrier { get; private set; }

    /// <summary>
    /// Tracks failed synchronized starts to attempt to re-sync.
    /// </summary>
    public int FailedBarrier { get; private set; }

    // Cached offsets that stay the same per session.
    private ulong OverworldOffset;

    public override async Task MainLoop(CancellationToken token)
    {
        try
        {
            await InitializeHardware(hub.Config.Trade, token).ConfigureAwait(false);

            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.IdentificandoLosDatosDelEntrenador_43F70AC76B));
            var sav = await IdentifyTrainer(token).ConfigureAwait(false);

            RecentTrainerCache.SetRecentTrainer(sav);

            await InitializeSessionOffsets(token).ConfigureAwait(false);

            OnConnectionSuccess();

            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.IniciandoElBuclePrincipalDe_338954FEE0, new object?[] { nameof(PokeTradeBotSWSH) }));
            await InnerLoop(sav, token).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            OnConnectionError(e);
            throw;
        }

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FinalizandoElCicloDe_0CF74CD318, new object?[] { nameof(PokeTradeBotSWSH) }));
        await HardStop().ConfigureAwait(false);
    }

    public override Task HardStop()
    {
        UpdateBarrier(false);
        return CleanExit(CancellationToken.None);
    }

    public override async Task RebootAndStop(CancellationToken t)
    {
        hub.Queues.Info.CleanStuckTrades();
        await Task.Delay(2_000, t).ConfigureAwait(false);
        await ReOpenGame(hub.Config, t).ConfigureAwait(false);
        await HardStop().ConfigureAwait(false);
        await Task.Delay(2_000, t).ConfigureAwait(false);
        if (!t.IsCancellationRequested)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ReiniciandoElCicloPrincipal_B06735297C));
            await MainLoop(t).ConfigureAwait(false);
        }
    }

    private async Task InnerLoop(SAV8SWSH sav, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            Config.IterateNextRoutine();
            var task = Config.CurrentRoutineType switch
            {
                PokeRoutineType.Idle => DoNothing(token),
                PokeRoutineType.SurpriseTrade => DoSurpriseTrades(sav, token),
                _ => DoTrades(sav, token),
            };
            try
            {
                await task.ConfigureAwait(false);
            }
            catch (SocketException e)
            {
                if (e.StackTrace != null)
                    Connection.LogError(e.StackTrace);
                var attempts = hub.Config.Timings.ReconnectAttempts;
                var delay = hub.Config.Timings.ExtraReconnectDelay;
                var protocol = Config.Connection.Protocol;
                if (!await TryReconnect(attempts, delay, protocol, token).ConfigureAwait(false))
                    return;
            }
        }
    }

    private async Task DoNothing(CancellationToken token)
    {
        int waitCounter = 0;
        while (!token.IsCancellationRequested && Config.NextRoutineType == PokeRoutineType.Idle)
        {
            if (waitCounter == 0)
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.NingunaTareaAsignadaEsperandoLa_E98A2CA6DA));

            waitCounter++;

            if (waitCounter % 10 == 0 && hub.Config.AntiIdle)
                await Click(B, 1_000, token).ConfigureAwait(false);
            else
                await Task.Delay(1_000, token).ConfigureAwait(false);
        }
    }

    private async Task DoTrades(SAV8SWSH sav, CancellationToken token)
    {
        var type = Config.CurrentRoutineType;
        int waitCounter = 0;
        await SetCurrentBox(0, token).ConfigureAwait(false);
        while (!token.IsCancellationRequested && Config.NextRoutineType == type)
        {
            var (detail, priority) = GetTradeData(type);
            if (detail is null)
            {
                await WaitForQueueStep(waitCounter++, token).ConfigureAwait(false);
                continue;
            }
            waitCounter = 0;

            detail.IsProcessing = true;
            string tradetype = $" ({detail.Type})";
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.IniciandoElSiguienteIntercambioDel_F5D22109C7, new object?[] { type, tradetype }));
            TradeProgressChanged?.Invoke(12);

            hub.Config.Stream.StartTrade(this, detail, hub);
            hub.Queues.StartTrade(this, detail);

            await PerformTrade(sav, detail, type, priority, token).ConfigureAwait(false);
        }
    }

    private Task WaitForQueueStep(int waitCounter, CancellationToken token)
    {
        if (waitCounter == 0)
        {
            // Actualiza los recursos.
            hub.Config.Stream.IdleAssets(this);
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.NadaQueRevisarEsperandoNuevos_49A30A6F65));
            TradeProgressChanged?.Invoke(0);
        }

        const int interval = 10;
        if (waitCounter % interval == interval - 1 && hub.Config.AntiIdle)
            return Click(B, 1_000, token);
        return Task.Delay(1_000, token);
    }

    protected virtual (PokeTradeDetail<PK8>? detail, uint priority) GetTradeData(PokeRoutineType type)
    {
        string botName = Connection.Name;

        // First check the specific type's queue
        if (hub.Queues.TryDequeue(type, out var detail, out var priority, botName))
        {
            return (detail, priority);
        }

        // If we're doing FlexTrade, also check the Batch queue
        if (type == PokeRoutineType.FlexTrade)
        {
            if (hub.Queues.TryDequeue(PokeRoutineType.Batch, out detail, out priority, botName))
            {
                return (detail, priority);
            }
        }

        if (hub.Queues.TryDequeueLedy(out detail))
        {
            return (detail, PokeTradePriorities.TierFree);
        }
        return (null, PokeTradePriorities.TierFree);
    }

    private async Task<PokeTradeResult> PerformBatchTrade(SAV8SWSH sav, PokeTradeDetail<PK8> poke, CancellationToken token)
    {
        int completedTrades = 0;
        var startingDetail = poke;
        var originalTrainerID = startingDetail.Trainer.ID;
        _ = new byte[8]; // Track the last offered Pokemon between trades

        var tradesToProcess = poke.BatchTrades ?? [poke.TradeData];
        var totalBatchTrades = tradesToProcess.Count;

        // Helper method to send collected Pokémon back to the user before early return
        void SendCollectedPokemonAndCleanup()
        {
            var allReceived = BatchTracker.GetReceivedPokemon(originalTrainerID);
            if (allReceived.Count > 0)
            {
                poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.EnviNdoteLosPokMon_0FB4578FA5, new object?[] { allReceived.Count }));

                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DevolviendoPokMonAlEntrenador_DD1E5FEF82, new object?[] { allReceived.Count, originalTrainerID }));

                for (int j = 0; j < allReceived.Count; j++)
                {
                    var pokemon = allReceived[j];
                    var speciesName = SpeciesName.GetSpeciesName(pokemon.Species, 2);
                    LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DevolviendoChecksum_F8B48F8AD4, new object?[] { speciesName, pokemon.Checksum }));

                    poke.SendLocalizedNotification(this, pokemon, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.PokMonQueMeIntercambiaste_69CC2547C7, new object?[] { speciesName }));
                    Thread.Sleep(500);
                }
            }
            else
            {
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.NoSeEncontraronPokMon_0235444D2C, new object?[] { originalTrainerID }));
            }

            BatchTracker.ClearReceivedPokemon(originalTrainerID);
            BatchTracker.ReleaseBatch(originalTrainerID, startingDetail.UniqueTradeID);
            poke.IsProcessing = false;
            hub.Queues.Info.Remove(new TradeEntry<PK8>(poke, originalTrainerID, PokeRoutineType.Batch, poke.Trainer.TrainerName, poke.UniqueTradeID));
        }

        UpdateBarrier(poke.IsSynchronized);
        poke.TradeInitialize(this);
        hub.Config.Stream.EndEnterCode(this);

        await EnsureConnectedToYComm(OverworldOffset, hub.Config, token).ConfigureAwait(false);
        if (await CheckIfSoftBanned(token).ConfigureAwait(false))
            await UnSoftBan(token).ConfigureAwait(false);

        if (!await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
        {
            SendCollectedPokemonAndCleanup();
            await ExitTrade(true, token).ConfigureAwait(false);
            return PokeTradeResult.RecoverStart;
        }

        while (await CheckIfSearchingForLinkTradePartner(token).ConfigureAwait(false))
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.BuscandoRestableciendoLaPosiciDel_9555C81BAF));
            await ResetTradePosition(token).ConfigureAwait(false);
        }

        // Configuración inicial de la conexión (solo se hace una vez)
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.AbriendoElMenComm_233D0AF06B));
        TradeProgressChanged?.Invoke(24);

        await Click(Y, 2_000, token).ConfigureAwait(false);

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeleccionandoIntercambioPorEnlace_E0387227EB));
        TradeProgressChanged?.Invoke(36);

        await Click(A, 1_500, token).ConfigureAwait(false);

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeleccionandoDigoDeIntercambioPor_D2D691C7B7));
        TradeProgressChanged?.Invoke(48);

        await Click(DDOWN, 500, token).ConfigureAwait(false);

        for (int i = 0; i < 2; i++)
            await Click(A, 1_500, token).ConfigureAwait(false);

        if (GameLang != LanguageID.English && GameLang != LanguageID.Spanish)
            await Click(A, 1_500, token).ConfigureAwait(false);

        if (poke.Type != PokeTradeType.Random)
            hub.Config.Stream.StartEnterCode(this);

        await Task.Delay(hub.Config.Timings.ExtraTimeOpenCodeEntry, token).ConfigureAwait(false);

        var code = poke.Code;
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.IngresandoElDigoDeIntercambio_EB722456AE, new object?[] { code }));
        TradeProgressChanged?.Invoke(64);

        await EnterLinkCode(code, hub.Config, token).ConfigureAwait(false);

        WaitAtBarrierIfApplicable(token);
        await Click(PLUS, 1_000, token).ConfigureAwait(false);

        hub.Config.Stream.EndEnterCode(this);

        // Wait for initial connection
        var delay_count = 0;
        while (!await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
        {
            if (delay_count++ >= 5)
            {
                SendCollectedPokemonAndCleanup();
                await ExitTrade(true, token).ConfigureAwait(false);
                return PokeTradeResult.RecoverPostLinkCode;
            }

            for (int i = 0; i < 5; i++)
                await Click(A, 0_800, token).ConfigureAwait(false);
        }

        // Esperar y encontrar compañero de intercambio
        poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.PorFavorOfreceTuPok_A9584E8D96, new object?[] { totalBatchTrades }));
        poke.TradeSearching(this);
        await Task.Delay(0_500, token).ConfigureAwait(false);

        var partnerFound = await WaitForTradePartnerOffer(token).ConfigureAwait(false);
        if (!partnerFound || token.IsCancellationRequested)
        {
            SendCollectedPokemonAndCleanup();
            await ResetTradePosition(token).ConfigureAwait(false);
            return PokeTradeResult.NoTrainerFound;
        }

        await Task.Delay(5_500 + hub.Config.Timings.ExtraTimeOpenBox, token).ConfigureAwait(false);

        // Obtener y almacenar información del compañero de intercambio
        var trainerName = await GetTradePartnerName(TradeMethod.LinkTrade, token).ConfigureAwait(false);
        var trainerTID = await GetTradePartnerTID7(TradeMethod.LinkTrade, token).ConfigureAwait(false);
        var trainerSID = await GetTradePartnerSID7(TradeMethod.LinkTrade, token).ConfigureAwait(false);
        var trainerNID = await GetTradePartnerNID(token).ConfigureAwait(false);

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CompaEroDeIntercambioPor_FDAB93C158, new object?[] { trainerName, trainerTID, trainerNID }));
        TradeProgressChanged?.Invoke(86);

        poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.EntrenadorEncontradoAquiEstaTu_A1EF871BDC, new object?[] { trainerName, trainerTID, trainerSID }));

        // Inicializar estado de último Pokémon ofrecido para seguimiento entre intercambios
        _ = await Connection.ReadBytesAsync(LinkTradePartnerPokemonOffset, 8, token).ConfigureAwait(false);

        // Verificación de reputación del compañero
        var partnerCheck = CheckPartnerReputation(this, poke, trainerNID, trainerName, AbuseSettings, token);
        if (partnerCheck != PokeTradeResult.Success)
        {
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ActividadSospechosaDetectadaCancelandoLos_95198B5F08));
            TradeProgressChanged?.Invoke(0);

            SendCollectedPokemonAndCleanup();
            await ExitTrade(false, token).ConfigureAwait(false);
            return partnerCheck;
        }

        // Update trade code storage
        var tradeCodeStorage = new TradeCodeStorage();
        var existingTradeDetails = tradeCodeStorage.GetTradeDetails(poke.Trainer.ID);
        bool shouldUpdateOT = existingTradeDetails?.OT != trainerName;
        bool shouldUpdateTID = existingTradeDetails?.TID != int.Parse(trainerTID);
        bool shouldUpdateSID = existingTradeDetails?.SID != int.Parse(trainerSID);

        if (shouldUpdateOT || shouldUpdateTID || shouldUpdateSID)
        {
            string? ot = shouldUpdateOT ? trainerName : existingTradeDetails?.OT;
            int? tid = shouldUpdateTID ? int.Parse(trainerTID) : existingTradeDetails?.TID;
            int? sid = shouldUpdateSID ? int.Parse(trainerSID) : existingTradeDetails?.SID;

            if (ot != null && tid.HasValue && sid.HasValue)
            {
                tradeCodeStorage.UpdateTradeDetails(poke.Trainer.ID, ot, tid.Value, sid.Value);
            }
        }

        // Main batch trade loop
        for (int i = 0; i < totalBatchTrades; i++)
        {
            var currentTradeIndex = i;
            var toSend = tradesToProcess[currentTradeIndex];
            poke.TradeData = toSend;
            poke.Notifier.UpdateBatchProgress(currentTradeIndex + 1, toSend, poke.UniqueTradeID);

            // Apply AutoOT if needed
            if (hub.Config.Legality.UseTradePartnerInfo && !poke.IgnoreAutoOT)
            {
                toSend = await ApplyAutoOT(toSend, trainerName, sav, token);
                tradesToProcess[currentTradeIndex] = toSend;
            }

            // Prepare the Pokémon
            if (toSend.Species != 0)
                await SetBoxPokemon(toSend, 0, 0, token, sav).ConfigureAwait(false);

            // For subsequent trades, we need to wait for the previous trade to complete
            if (currentTradeIndex > 0)
            {
                // Wait for the trade animation to complete and return to the trade screen
                await Task.Delay(8_000, token).ConfigureAwait(false);

                // Check if we're still connected
                if (await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
                {
                    poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ConexiPerdidaElOtroEntrenador_67C5B3279A));
                    SendCollectedPokemonAndCleanup();
                    return PokeTradeResult.TrainerLeft;
                }

                poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ListoAhoraPuedesOfrecerTu_0E6180F024, new object?[] { currentTradeIndex + 1, totalBatchTrades }));
            }

            // Ensure we're in the box
            if (!await IsInBox(token).ConfigureAwait(false))
            {
                // Try to get back to box
                for (int retry = 0; retry < 3; retry++)
                {
                    await Click(A, 1_000, token).ConfigureAwait(false);
                    if (await IsInBox(token).ConfigureAwait(false))
                        break;
                }

                if (!await IsInBox(token).ConfigureAwait(false))
                {
                    poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.NoSePudoEntrarLas_32B6612262, new object?[] { completedTrades + 1, totalBatchTrades }));
                    TradeProgressChanged?.Invoke(0);

                    SendCollectedPokemonAndCleanup();
                    await ExitTrade(true, token).ConfigureAwait(false);
                    return PokeTradeResult.RecoverOpenBox;
                }
            }

            // Read the offered Pokémon
            var offered = await ReadUntilPresent(LinkTradePartnerPokemonOffset, 25_000, 1_000, BoxFormatSlotSize, token).ConfigureAwait(false);
            var oldEC = await Connection.ReadBytesAsync(LinkTradePartnerPokemonOffset, 4, token).ConfigureAwait(false);

            if (offered == null)
            {
                poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.NoSeOfreciNingPok_DE1BD76B80, new object?[] { currentTradeIndex + 1, totalBatchTrades }));
                TradeProgressChanged?.Invoke(0);

                SendCollectedPokemonAndCleanup();
                await ExitTrade(false, token).ConfigureAwait(false);
                return PokeTradeResult.TrainerTooSlow;
            }

            // Validar el intercambio
            var trainer = new PartnerDataHolder(0, trainerName, "");
            var update = await GetEntityToSend(sav, poke, offered, oldEC, toSend, trainer, null, token).ConfigureAwait(false);
            if (update.check != PokeTradeResult.Success)
            {
                poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.LaVerificaciFallParaEl_A76FF8E71B, new object?[] { currentTradeIndex + 1, totalBatchTrades }));
                TradeProgressChanged?.Invoke(0);

                SendCollectedPokemonAndCleanup();
                await ExitTrade(false, token).ConfigureAwait(false);
                return update.check;
            }
            toSend = update.toSend;

            // Confirm and execute the trade
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfirmingTrade_4E374E2757, new object?[] { currentTradeIndex + 1, totalBatchTrades }));
            Log(PokeTradeBotUtil.FormatFinalTrainerInfo(toSend));
            TradeProgressChanged?.Invoke(89);

            var tradeResult = await ConfirmAndStartTrading(poke, token).ConfigureAwait(false);
            if (tradeResult != PokeTradeResult.Success)
            {
                poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.LaConfirmaciDelIntercambioFall_80FF3D1749, new object?[] { currentTradeIndex + 1, totalBatchTrades }));
                TradeProgressChanged?.Invoke(0);

                SendCollectedPokemonAndCleanup();
                await ExitTrade(false, token).ConfigureAwait(false);
                return tradeResult;
            }

            if (token.IsCancellationRequested)
            {
                SendCollectedPokemonAndCleanup();
                await ExitTrade(false, token).ConfigureAwait(false);
                return PokeTradeResult.RoutineCancel;
            }

            // Leer el Pokémon recibido
            var received = await ReadBoxPokemon(0, 0, token).ConfigureAwait(false);
            if (SearchUtil.HashByDetails(received) == SearchUtil.HashByDetails(toSend) && received.Checksum == toSend.Checksum)
            {
                poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ElCompaEroNoComplet_7A7676700A, new object?[] { currentTradeIndex + 1, totalBatchTrades }));
                TradeProgressChanged?.Invoke(0);

                SendCollectedPokemonAndCleanup();
                await ExitTrade(false, token).ConfigureAwait(false);
                return PokeTradeResult.TrainerTooSlow;
            }

            // ¡El intercambio fue exitoso!
            UpdateCountsAndExport(poke, received, toSend);
            LogSuccessfulTrades(poke, 0, trainerName);

            BatchTracker.AddReceivedPokemon(originalTrainerID, received);
            completedTrades = currentTradeIndex + 1;
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.PokMonRecibidoChecksumAdido_FE96C92AF2, new object?[] { received.Species, received.Checksum, originalTrainerID, completedTrades, totalBatchTrades }));

            // Guardar el estado del último Pokémon ofrecido para el siguiente intercambio
            if (completedTrades < totalBatchTrades)
            {
                _ = await Connection.ReadBytesAsync(LinkTradePartnerPokemonOffset, 8, token).ConfigureAwait(false);
            }

            // Check if all trades are complete
            if (completedTrades == totalBatchTrades)
            {
                var allReceived = BatchTracker.GetReceivedPokemon(originalTrainerID);
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.IntercambiosEnLoteCompletadosSe_7AC572FCC5, new object?[] { allReceived.Count, originalTrainerID }));
                TradeProgressChanged?.Invoke(100);

                poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.TodosLosIntercambiosEnLote_09F24BAB9D));

                if (hub.Config.Discord.ReturnPKMs && allReceived.Count > 0)
                {
                    poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.AquEstLosPokMon_C535B529D5, new object?[] { allReceived.Count }));

                    for (int j = 0; j < allReceived.Count; j++)
                    {
                        var pokemon = allReceived[j];
                        var speciesName = SpeciesName.GetSpeciesName(pokemon.Species, 2);
                        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DevolviendoChecksum_F8B48F8AD4, new object?[] { speciesName, pokemon.Checksum }));

                        poke.SendLocalizedNotification(this, pokemon, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.PokMonQueMeIntercambiaste_69CC2547C7, new object?[] { speciesName }));
                        await Task.Delay(500, token).ConfigureAwait(false);
                    }
                }

                if (allReceived.Count > 0)
                {
                    poke.TradeFinished(this, allReceived[^1]);
                }
                else
                {
                    poke.TradeFinished(this, received);
                }

                hub.Queues.CompleteTrade(this, startingDetail);
                BatchTracker.ClearReceivedPokemon(originalTrainerID);
                break;
            }
            else
            {
                // Notificar sobre el siguiente intercambio
                poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.IntercambioCompletadoPreparandoElIntercambio_890FCF128A, new object?[] { completedTrades, completedTrades + 1, totalBatchTrades }));
            }
        }

        // Only exit the trade after all trades are complete
        await ExitTrade(false, token).ConfigureAwait(false);
        poke.IsProcessing = false;
        return PokeTradeResult.Success;
    }

    private async Task PerformTrade(SAV8SWSH sav, PokeTradeDetail<PK8> detail, PokeRoutineType type, uint priority, CancellationToken token)
    {
        PokeTradeResult result;
        try
        {
            if (detail.Type == PokeTradeType.Batch)
                result = await PerformBatchTrade(sav, detail, token).ConfigureAwait(false);
            else
                result = await PerformLinkCodeTrade(sav, detail, token).ConfigureAwait(false);

            if (result != PokeTradeResult.Success)
            {
                if (detail.Type == PokeTradeType.Batch)
                    await HandleAbortedBatchTrade(detail, type, priority, result, token).ConfigureAwait(false);
                else
                    HandleAbortedTrade(detail, type, priority, result);
            }
        }
        catch (SocketException socket)
        {
            Log(socket.Message);
            result = PokeTradeResult.ExceptionConnection;
            if (detail.Type == PokeTradeType.Batch)
                await HandleAbortedBatchTrade(detail, type, priority, result, token).ConfigureAwait(false);
            else
                HandleAbortedTrade(detail, type, priority, result);
            throw;
        }
        catch (Exception e)
        {
            Log(e.Message);
            result = PokeTradeResult.ExceptionInternal;
            if (detail.Type == PokeTradeType.Batch)
                await HandleAbortedBatchTrade(detail, type, priority, result, token).ConfigureAwait(false);
            else
                HandleAbortedTrade(detail, type, priority, result);
        }
    }

    private async Task HandleAbortedBatchTrade(PokeTradeDetail<PK8> detail, PokeRoutineType type, uint priority, PokeTradeResult result, CancellationToken token)
    {
        detail.IsProcessing = false;

        // Always remove from UsersInQueue on abort
        hub.Queues.Info.Remove(new TradeEntry<PK8>(detail, detail.Trainer.ID, type, detail.Trainer.TrainerName, detail.UniqueTradeID));

        if (detail.TotalBatchTrades > 1)
        {
            // Release the batch claim on failure
            BatchTracker.ReleaseBatch(detail.Trainer.ID, detail.UniqueTradeID);

            if (result.ShouldAttemptRetry() && detail.Type != PokeTradeType.Random && !detail.IsRetry)
            {
                detail.IsRetry = true;
                hub.Queues.Enqueue(type, detail, Math.Min(priority, PokeTradePriorities.Tier2));
                detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.UpsAlgoOcurriDuranteTu_8932F2457B));
            }
            else
            {
                detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ElIntercambioEnLoteFall_E626B74A4A, new object?[] { result }));
                TradeProgressChanged?.Invoke(0);

                detail.TradeCanceled(this, result);
                await ExitTrade(false, token).ConfigureAwait(false);
            }
        }
        else
        {
            HandleAbortedTrade(detail, type, priority, result);
        }
    }

    private void HandleAbortedTrade(PokeTradeDetail<PK8> detail, PokeRoutineType type, uint priority, PokeTradeResult result)
    {
        detail.IsProcessing = false;
        if (result.ShouldAttemptRetry() && detail.Type != PokeTradeType.Random && !detail.IsRetry)
        {
            detail.IsRetry = true;
            hub.Queues.Enqueue(type, detail, Math.Min(priority, PokeTradePriorities.Tier2));
            detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.UpsAlgoOcurriTeVolver_95A424ABFC));
        }
        else
        {
            detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.UpsAlgoOcurriCancelandoEl_9D72E18F2D, new object?[] { result.GetDescription() }));
            TradeProgressChanged?.Invoke(0);

            detail.TradeCanceled(this, result);
        }
    }

    private async Task DoSurpriseTrades(SAV8SWSH sav, CancellationToken token)
    {
        await SetCurrentBox(0, token).ConfigureAwait(false);
        while (!token.IsCancellationRequested && Config.NextRoutineType == PokeRoutineType.SurpriseTrade)
        {
            var pkm = hub.Ledy.Pool.GetRandomSurprise();
            await EnsureConnectedToYComm(OverworldOffset, hub.Config, token).ConfigureAwait(false);
            var _ = await PerformSurpriseTrade(sav, pkm, token).ConfigureAwait(false);
        }
    }

    private async Task<PokeTradeResult> PerformLinkCodeTrade(SAV8SWSH sav, PokeTradeDetail<PK8> poke, CancellationToken token)
    {
        // Update Barrier Settings
        UpdateBarrier(poke.IsSynchronized);
        poke.TradeInitialize(this);
        await EnsureConnectedToYComm(OverworldOffset, hub.Config, token).ConfigureAwait(false);
        hub.Config.Stream.EndEnterCode(this);

        if (await CheckIfSoftBanned(token).ConfigureAwait(false))
            await UnSoftBan(token).ConfigureAwait(false);

        var toSend = poke.TradeData;
        if (toSend.Species != 0)
            await SetBoxPokemon(toSend, 0, 0, token, sav).ConfigureAwait(false);

        if (!await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
        {
            await ExitTrade(true, token).ConfigureAwait(false);
            return PokeTradeResult.RecoverStart;
        }

        while (await CheckIfSearchingForLinkTradePartner(token).ConfigureAwait(false))
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.BuscandoRestableciendoLaPosiciDel_9555C81BAF));
            await ResetTradePosition(token).ConfigureAwait(false);
        }

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.AbriendoElMenComm_233D0AF06B));

        await Click(Y, 2_000, token).ConfigureAwait(false);

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeleccionandoIntercambioPorEnlace_E0387227EB));

        await Click(A, 1_500, token).ConfigureAwait(false);

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeleccionandoDigoDeIntercambioPor_D2D691C7B7));

        await Click(DDOWN, 500, token).ConfigureAwait(false);

        for (int i = 0; i < 2; i++)
            await Click(A, 1_500, token).ConfigureAwait(false);

        // Todos los demás idiomas requieren un A adicional en este menú.
        if (GameLang != LanguageID.English && GameLang != LanguageID.Spanish)
            await Click(A, 1_500, token).ConfigureAwait(false);

        // Pantalla de carga
        if (poke.Type != PokeTradeType.Random)
            hub.Config.Stream.StartEnterCode(this);
        await Task.Delay(hub.Config.Timings.ExtraTimeOpenCodeEntry, token).ConfigureAwait(false);

        var code = poke.Code;
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.IngresandoElDigoDeIntercambio_EB722456AE, new object?[] { code }));

        await EnterLinkCode(code, hub.Config, token).ConfigureAwait(false);

        // Esperar la barrera para activar todos los bots simultáneamente.
        WaitAtBarrierIfApplicable(token);
        await Click(PLUS, 1_000, token).ConfigureAwait(false);

        hub.Config.Stream.EndEnterCode(this);

        // Confirmando y regresando al overworld.
        var delay_count = 0;
        while (!await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
        {
            if (delay_count++ >= 5)
            {
                // Too many attempts, recover out of the trade.
                await ExitTrade(true, token).ConfigureAwait(false);
                return PokeTradeResult.RecoverPostLinkCode;
            }

            for (int i = 0; i < 5; i++)
                await Click(A, 0_800, token).ConfigureAwait(false);
        }

        poke.TradeSearching(this);
        await Task.Delay(0_500, token).ConfigureAwait(false);

        // Wait for a Trainer...
        var partnerFound = await WaitForTradePartnerOffer(token).ConfigureAwait(false);

        if (token.IsCancellationRequested)
        {
            return PokeTradeResult.RoutineCancel;
        }
        if (!partnerFound)
        {
            await ResetTradePosition(token).ConfigureAwait(false);
            return PokeTradeResult.NoTrainerFound;
        }

        // Select Pokémon
        // pkm already injected to b1s1
        await Task.Delay(5_500 + hub.Config.Timings.ExtraTimeOpenBox, token).ConfigureAwait(false); // necessary delay to get to the box properly

        var trainerName = await GetTradePartnerName(TradeMethod.LinkTrade, token).ConfigureAwait(false);
        var trainerTID = await GetTradePartnerTID7(TradeMethod.LinkTrade, token).ConfigureAwait(false);
        var trainerSID = await GetTradePartnerSID7(TradeMethod.LinkTrade, token).ConfigureAwait(false);
        var trainerNID = await GetTradePartnerNID(token).ConfigureAwait(false);
        RecordUtil<PokeTradeBotSWSH>.Record($"Iniciando\t{trainerNID:X16}\t{trainerName}\t{poke.Trainer.TrainerName}\t{poke.Trainer.ID}\t{poke.ID}\t{toSend.EncryptionConstant:X8}");
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CompaEroDeIntercambioPor_CD5D70E876, new object?[] { trainerName, trainerTID, trainerSID }));
        TradeProgressChanged?.Invoke(86);


        var tradeCodeStorage = new TradeCodeStorage();
        var existingTradeDetails = tradeCodeStorage.GetTradeDetails(poke.Trainer.ID);

        bool shouldUpdateOT = existingTradeDetails?.OT != trainerName;
        bool shouldUpdateTID = existingTradeDetails?.TID != int.Parse(trainerTID);
        bool shouldUpdateSID = existingTradeDetails?.SID != int.Parse(trainerSID);

        if (shouldUpdateOT || shouldUpdateTID || shouldUpdateSID)
        {
#pragma warning disable CS8604 // Possible null reference argument.
#pragma warning disable CS8602 // Dereference of a possibly null reference.
            tradeCodeStorage.UpdateTradeDetails(poke.Trainer.ID, shouldUpdateOT ? trainerName : existingTradeDetails.OT, shouldUpdateTID ? int.Parse(trainerTID) : existingTradeDetails.TID, shouldUpdateSID ? int.Parse(trainerSID) : existingTradeDetails.SID);
#pragma warning restore CS8602 // Dereference of a possibly null reference.
#pragma warning restore CS8604 // Possible null reference argument.
        }

        var partnerCheck = CheckPartnerReputation(this, poke, trainerNID, trainerName, AbuseSettings, token);
        if (partnerCheck != PokeTradeResult.Success)
        {
            await ExitSeedCheckTrade(token).ConfigureAwait(false);
            return partnerCheck;
        }

        if (!await IsInBox(token).ConfigureAwait(false))
        {
            await ExitTrade(true, token).ConfigureAwait(false);
            return PokeTradeResult.RecoverOpenBox;
        }

        if (hub.Config.Legality.UseTradePartnerInfo && !poke.IgnoreAutoOT)
        {
            toSend = await ApplyAutoOT(toSend, trainerName, sav, token);
        }

        // Confirm Box 1 Slot 1
        if (poke.Type == PokeTradeType.Specific)
        {
            for (int i = 0; i < 5; i++)
                await Click(A, 0_500, token).ConfigureAwait(false);
        }

        poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.EntrenadorEncontradoAquiEstaTu_A1EF871BDC, new object?[] { trainerName, trainerTID, trainerSID }));

        if (poke.Type == PokeTradeType.Dump)
            return await ProcessDumpTradeAsync(poke, token).ConfigureAwait(false);

        // After reading the offered Pokemon:
        var offered = await ReadUntilPresent(LinkTradePartnerPokemonOffset, 25_000, 1_000, BoxFormatSlotSize, token).ConfigureAwait(false);
        var oldEC = await Connection.ReadBytesAsync(LinkTradePartnerPokemonOffset, 4, token).ConfigureAwait(false);
        if (offered is null)
        {
            await ExitSeedCheckTrade(token).ConfigureAwait(false);
            return PokeTradeResult.TrainerTooSlow;
        }

        SpecialTradeType itemReq = SpecialTradeType.None;
        if (poke.Type == PokeTradeType.Seed)
            itemReq = CheckItemRequest(ref offered, this, poke, trainerName, sav);
        if (itemReq == SpecialTradeType.FailReturn)
        {
            await ExitTrade(false, token).ConfigureAwait(false);
            return PokeTradeResult.IllegalTrade;
        }

        if (poke.Type == PokeTradeType.Seed && itemReq == SpecialTradeType.None)
        {
            // Salir inmediatamente, no vamos a intercambiar nada.
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SinObjetoEquipadoSolicitudLida_1BEFFAA194));
            TradeProgressChanged?.Invoke(0);

            await ExitTrade(false, token).ConfigureAwait(false);
            return PokeTradeResult.TrainerRequestBad;
        }

        var trainer = new PartnerDataHolder(trainerNID, trainerName, trainerTID);
        (toSend, PokeTradeResult update) = await GetEntityToSend(
            sav, poke, offered, oldEC, toSend, trainer,
            poke.Type == PokeTradeType.Seed ? itemReq : null,
            token
        ).ConfigureAwait(false);

        if (update != PokeTradeResult.Success)
        {
            if (itemReq != SpecialTradeType.None)
            {
                poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.TuSolicitudNoEsLegal_195A07A4AD));
            }
            await ExitTrade(false, token).ConfigureAwait(false);
            return update;
        }

        // Check if partner offered a Pokemon that will evolve
        if (hub.Config.Trade.TradeConfiguration.DisallowTradeEvolve && TradeEvolutions.WillTradeEvolve(offered.Species, offered.Form, offered.HeldItem, toSend.Species))
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.IntercambioCanceladoPorqueElEntrenador_D7B2E1A200));
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.IntercambioCanceladoNoPuedesIntercambiar_D156488174));
            await ExitTrade(false, token).ConfigureAwait(false);
            return PokeTradeResult.TradeEvolveNotAllowed;
        }

        Log(PokeTradeBotUtil.FormatFinalTrainerInfo(toSend));
        var tradeResult = await ConfirmAndStartTrading(poke, token).ConfigureAwait(false);
        if (tradeResult != PokeTradeResult.Success)
        {
            await ExitTrade(false, token).ConfigureAwait(false);
            return tradeResult;
        }

        if (token.IsCancellationRequested)
        {
            await ExitTrade(false, token).ConfigureAwait(false);
            return PokeTradeResult.RoutineCancel;
        }

        // Trade was Successful! Now we can send the success notifications
        var received = await ReadBoxPokemon(0, 0, token).ConfigureAwait(false);
        if (SearchUtil.HashByDetails(received) == SearchUtil.HashByDetails(toSend) && received.Checksum == toSend.Checksum)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.IntercambioNoCompletadoElUsuario_EBB49D5AE7));
            TradeProgressChanged?.Invoke(0);

            RecordUtil<PokeTradeBotSWSH>.Record($"Cancelado\t{trainerNID:X16}\t{trainerName}\t{poke.Trainer.TrainerName}\t{poke.ID}\t{toSend.Species}\t{toSend.EncryptionConstant:X8}\t{offered.Species}\t{offered.EncryptionConstant:X8}");
            await ExitTrade(false, token).ConfigureAwait(false);
            return PokeTradeResult.TrainerTooSlow;
        }

        // Ahora que confirmamos que el intercambio fue exitoso, enviamos la notificación correspondiente
        if (itemReq == SpecialTradeType.WonderCard)
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DistribuciExitosa_39AD1C3098));
        else if (itemReq != SpecialTradeType.None && itemReq != SpecialTradeType.Shinify)
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SolicitudEspecialCompletada_996033C47E));
        else if (itemReq == SpecialTradeType.Shinify)
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ShinifyCompletadoGraciasPorSer_E6D94CA7DC));

        // Continuar con el resto de la lógica del intercambio exitoso
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ElUsuarioHaCompletadoEl_387F80AB0A));
        TradeProgressChanged?.Invoke(100);


        poke.TradeFinished(this, received);
        RecordUtil<PokeTradeBotSWSH>.Record($"Finalizado\t{trainerNID:X16}\t{trainerName}\t{poke.Trainer.TrainerName}\t{poke.ID}\t{toSend.Species}\t{toSend.EncryptionConstant:X8}\t{received.Species}\t{received.EncryptionConstant:X8}");

        // Only log if we completed the trade.
        UpdateCountsAndExport(poke, received, toSend);

        // Log for Trade Abuse tracking.
        LogSuccessfulTrades(poke, trainerNID, trainerName);

        await ExitTrade(false, token).ConfigureAwait(false);
        return PokeTradeResult.Success;
    }

    protected virtual Task<bool> WaitForTradePartnerOffer(CancellationToken token)
    {
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.EsperandoAlEntrenador_3D313E6114));
        TradeProgressChanged?.Invoke(72);

        return WaitForPokemonChanged(
            LinkTradePartnerPokemonOffset,
            hub.Config.Trade.TradeConfiguration.TradeWaitTime * 1_000,
            0_200,
            token
        );
    }

    private void UpdateCountsAndExport(PokeTradeDetail<PK8> poke, PK8 received, PK8 toSend)
    {
        var counts = TradeSettings;
        if (poke.Type == PokeTradeType.Random)
            counts.CountStatsSettings.AddCompletedDistribution();
        else if (poke.Type == PokeTradeType.FixOT)
            counts.CountStatsSettings.AddCompletedFixOTs();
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
            if (poke.Type is PokeTradeType.Specific or PokeTradeType.Clone or PokeTradeType.FixOT)
                DumpPokemon(DumpSetting.DumpFolder, tradedFolder, toSend); // sent to partner
        }
    }

    private async Task<PokeTradeResult> ConfirmAndStartTrading(PokeTradeDetail<PK8> detail, CancellationToken token)
    {
        // We'll keep watching B1S1 for a change to indicate a trade started -> should try quitting at that point.
        var oldEC = await Connection.ReadBytesAsync(BoxStartOffset, 8, token).ConfigureAwait(false);

        await Click(A, 3_000, token).ConfigureAwait(false);
        for (int i = 0; i < hub.Config.Trade.TradeConfiguration.MaxTradeConfirmTime; i++)
        {
            // If we are in a Trade Evolution/Pokédex Entry and the Trade Partner quits, we land on the Overworld
            if (await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
                return PokeTradeResult.TrainerLeft;
            if (await IsUserBeingShifty(detail, token).ConfigureAwait(false))
                return PokeTradeResult.SuspiciousActivity;
            await Click(A, 1_000, token).ConfigureAwait(false);

            // EC is detectable at the start of the animation.
            var newEC = await Connection.ReadBytesAsync(BoxStartOffset, 8, token).ConfigureAwait(false);
            if (!newEC.SequenceEqual(oldEC))
            {
                await Task.Delay(25_000, token).ConfigureAwait(false);
                return PokeTradeResult.Success;
            }
        }

        if (await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
            return PokeTradeResult.TrainerLeft;

        return PokeTradeResult.Success;
    }

    protected virtual async Task<(PK8 toSend, PokeTradeResult check)> GetEntityToSend(SAV8SWSH sav, PokeTradeDetail<PK8> poke, PK8 offered, byte[] oldEC, PK8 toSend, PartnerDataHolder partnerID, SpecialTradeType? stt, CancellationToken token)
    {
        return poke.Type switch
        {
            PokeTradeType.Random => await HandleRandomLedy(sav, poke, offered, toSend, partnerID, token).ConfigureAwait(false),
            PokeTradeType.Clone => await HandleClone(sav, poke, offered, oldEC, token).ConfigureAwait(false),
            PokeTradeType.FixOT => await HandleFixOT(sav, poke, offered, partnerID, token).ConfigureAwait(false),
            PokeTradeType.Seed when stt is not SpecialTradeType.WonderCard => await HandleClone(sav, poke, offered, oldEC, token).ConfigureAwait(false),
            PokeTradeType.Seed when stt is SpecialTradeType.WonderCard => await JustInject(sav, offered, token).ConfigureAwait(false),
            _ => (toSend, PokeTradeResult.Success),
        };
    }

    private async Task<(PK8 toSend, PokeTradeResult check)> JustInject(SAV8SWSH sav, PK8 offered, CancellationToken token)
    {
        await Click(A, 0_800, token).ConfigureAwait(false);
        await SetBoxPokemon(offered, 0, 0, token, sav).ConfigureAwait(false);

        for (int i = 0; i < 5; i++)
            await Click(A, 0_500, token).ConfigureAwait(false);

        return (offered, PokeTradeResult.Success);
    }

    private async Task<(PK8 toSend, PokeTradeResult check)> HandleClone(SAV8SWSH sav, PokeTradeDetail<PK8> poke, PK8 offered, byte[] oldEC, CancellationToken token)
    {
        if (hub.Config.Discord.ReturnPKMs)
            poke.SendLocalizedNotification(this, offered, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.EstoEsLoQueMe_C1743286C9, new object?[] { GameInfo.GetStrings("en").Species[offered.Species] }));

        var la = new LegalityAnalysis(offered);
        if (!la.Valid)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.LaSolicitudDeClonaciDe_EC5E158737, new object?[] { poke.Trainer.TrainerName, GameInfo.GetStrings("en").Species[offered.Species] }));
            if (DumpSetting.Dump)
                DumpPokemon(DumpSetting.DumpFolder, "hacked", offered);

            var report = la.Report();
            Log(report);
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.EstePokMonNoEs_CAEFE302EA));
            TradeProgressChanged?.Invoke(0);

            poke.SendNotification(this, report);

            return (offered, PokeTradeResult.IllegalTrade);
        }

        var clone = offered.Clone();
        if (hub.Config.Legality.ResetHOMETracker)
            clone.Tracker = 0;

        poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ClonTuAhoraPresionaPara_D2415AF49E, new object?[] { GameInfo.GetStrings("en").Species[clone.Species] }));
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SeClonUnEsperandoQue_0F23ACD7C0, new object?[] { GameInfo.GetStrings("en").Species[clone.Species] }));
        TradeProgressChanged?.Invoke(92);


        // Separado de WaitForPokemonChanged ya que comparamos con el EC antiguo de la lectura original.
        var partnerFound = await ReadUntilChanged(
            LinkTradePartnerPokemonOffset,
            oldEC,
            15_000,
            0_200,
            false,
            token
        ).ConfigureAwait(false);

        if (!partnerFound)
        {
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.HeyMbialoAhoraMeVoy_1B4BAF6942));

            // Tienen una oportunidad más.
            partnerFound = await ReadUntilChanged(
                LinkTradePartnerPokemonOffset,
                oldEC,
                15_000,
                0_200,
                false,
                token
            ).ConfigureAwait(false);
        }

        var pk2 = await ReadUntilPresent(
            LinkTradePartnerPokemonOffset,
            3_000,
            1_000,
            BoxFormatSlotSize,
            token
        ).ConfigureAwait(false);

        if (!partnerFound || pk2 == null || SearchUtil.HashByDetails(pk2) == SearchUtil.HashByDetails(offered))
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ElCompaEroDeIntercambio_FF5A3D6C6A));
            TradeProgressChanged?.Invoke(0);

            return (offered, PokeTradeResult.TrainerTooSlow);
        }

        await Click(A, 0_800, token).ConfigureAwait(false);
        await SetBoxPokemon(clone, 0, 0, token, sav).ConfigureAwait(false);

        for (int i = 0; i < 5; i++)
            await Click(A, 0_500, token).ConfigureAwait(false);

        return (clone, PokeTradeResult.Success);
    }

    private async Task<(PK8 toSend, PokeTradeResult check)> HandleRandomLedy(SAV8SWSH sav, PokeTradeDetail<PK8> poke, PK8 offered, PK8 toSend, PartnerDataHolder partner, CancellationToken token)
    {
        // Allow the trade partner to do a Ledy swap.
        var config = hub.Config.Distribution;
        var trade = hub.Ledy.GetLedyTrade(offered, partner.TrainerOnlineID, config.LedySpecies);
        if (trade != null)
        {
            if (trade.Type == LedyResponseType.AbuseDetected)
            {
                var msg = global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SeHaDetectadoQueEst_2ECE00B1EC, new object?[] { partner.TrainerName });
                if (AbuseSettings.EchoNintendoOnlineIDLedy)
                    msg += $"\nID: {partner.TrainerOnlineID}";
                if (!string.IsNullOrWhiteSpace(AbuseSettings.LedyAbuseEchoMention))
                    msg = $"{AbuseSettings.LedyAbuseEchoMention} {msg}";
                EchoUtil.Echo(msg);

                return (toSend, PokeTradeResult.SuspiciousActivity);
            }

            toSend = trade.Receive;
            poke.TradeData = toSend;

            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.InyectandoElPokMonSolicitado_5BA5928702));
            await Click(A, 0_800, token).ConfigureAwait(false);
            await SetBoxPokemon(toSend, 0, 0, token, sav).ConfigureAwait(false);
            await Task.Delay(2_500, token).ConfigureAwait(false);
        }
        else if (config.LedyQuitIfNoMatch)
        {
            var nickname = offered.IsNicknamed ? $" (Apodo: \"{offered.Nickname}\")" : string.Empty;
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.NoSeEncontrCoincidenciaPara_F3DFD1306F, new object?[] { GameInfo.GetStrings("en").Species[offered.Species], nickname }));
            return (toSend, PokeTradeResult.TrainerRequestBad);
        }

        for (int i = 0; i < 5; i++)
        {
            if (await IsUserBeingShifty(poke, token).ConfigureAwait(false))
                return (toSend, PokeTradeResult.SuspiciousActivity);
            await Click(A, 0_500, token).ConfigureAwait(false);
        }

        return (toSend, PokeTradeResult.Success);
    }

    // For pointer offsets that don't change per session are accessed frequently, so set these each time we start.
    private async Task InitializeSessionOffsets(CancellationToken token)
    {
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.AlmacenandoEnCachLosOffsets_8508B2D9B9));
        OverworldOffset = await SwitchConnection.PointerAll(Offsets.OverworldPointer, token).ConfigureAwait(false);
    }

    protected virtual async Task<bool> IsUserBeingShifty(PokeTradeDetail<PK8> detail, CancellationToken token)
    {
        await Task.CompletedTask.ConfigureAwait(false);
        return false;
    }

    private async Task RestartGameSWSH(CancellationToken token)
    {
        await ReOpenGame(hub.Config, token).ConfigureAwait(false);
        await InitializeSessionOffsets(token).ConfigureAwait(false);
    }

    private async Task<PokeTradeResult> ProcessDumpTradeAsync(PokeTradeDetail<PK8> detail, CancellationToken token)
    {
        int ctr = 0;
        var time = TimeSpan.FromSeconds(hub.Config.Trade.TradeConfiguration.MaxDumpTradeTime);
        var start = DateTime.Now;
        var pkprev = new PK8();
        var bctr = 0;
        while (ctr < hub.Config.Trade.TradeConfiguration.MaxDumpsPerTrade && DateTime.Now - start < time)
        {
            if (await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
                break;
            if (bctr++ % 3 == 0)
                await Click(B, 0_100, token).ConfigureAwait(false);

            var pk = await ReadUntilPresent(LinkTradePartnerPokemonOffset, 3_000, 0_500, BoxFormatSlotSize, token).ConfigureAwait(false);
            if (pk == null || pk.Species == 0 || !pk.ChecksumValid || SearchUtil.HashByDetails(pk) == SearchUtil.HashByDetails(pkprev))
                continue;

            // Save the new Pokémon for comparison next round.
            pkprev = pk;

            // Send results from separate thread; the bot doesn't need to wait for things to be calculated.
            if (DumpSetting.Dump)
            {
                var subfolder = detail.Type.ToString().ToLower();
                DumpPokemon(DumpSetting.DumpFolder, subfolder, pk); // received
            }

            var la = new LegalityAnalysis(pk);
            var verbose = $"```{la.Report(true)}```";
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ElPokMonMostradoEs_428FB81536, new object?[] { (la.Valid ? "Válido" : "Inválido") }));

            ctr++;
            var msg = hub.Config.Trade.TradeConfiguration.DumpTradeLegalityCheck ? verbose : $"Archivo {ctr}";

            // Información extra sobre los datos del entrenador para quienes solicitan usando sus propios datos.
            var ot = pk.OriginalTrainerName;
            var ot_gender = pk.OriginalTrainerGender == 0 ? "Masculino" : "Femenino";
            var tid = pk.GetDisplayTID().ToString(pk.GetTrainerIDFormat().GetTrainerIDFormatStringTID());
            var sid = pk.GetDisplaySID().ToString(pk.GetTrainerIDFormat().GetTrainerIDFormatStringSID());
            msg += $"\n**Datos del Entrenador**\n```OT: {ot}\nGéneroOT: {ot_gender}\nTID: {tid}\nSID: {sid}```";

            // Información extra para huevos shiny, debido a gente que los muestra para evitar eclosionar.
            var eggstring = pk.IsEgg ? "Huevo " : string.Empty;
            msg += pk.IsShiny ? $"\n**¡Este Pokémon {eggstring}es shiny!**" : string.Empty;

            detail.SendNotification(this, pk, msg);

        }

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FinalizElCicloDeVolcado_51EA768F59, new object?[] { ctr }));
        TradeProgressChanged?.Invoke(100);

        await ExitSeedCheckTrade(token).ConfigureAwait(false);
        if (ctr == 0)
            return PokeTradeResult.TrainerTooSlow;

        TradeSettings.CountStatsSettings.AddCompletedDumps();
        detail.Notifier.SendLocalizedNotification(this, detail, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SeVolcaronPokMon_9F8250EC54, new object?[] { ctr }));
        detail.Notifier.TradeFinished(this, detail, detail.TradeData); // pk8 en blanco
        return PokeTradeResult.Success;
    }

    private async Task<PokeTradeResult> PerformSurpriseTrade(SAV8SWSH sav, PK8 pkm, CancellationToken token)
    {
        // General Bot Strategy:
        // 1. Inject to b1s1
        // 2. Send out Trade
        // 3. Clear received PKM to skip the trade animation
        // 4. Repeat

        // Inject to b1s1
        if (await CheckIfSoftBanned(token).ConfigureAwait(false))
            await UnSoftBan(token).ConfigureAwait(false);

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.IniciandoElSiguienteIntercambioSorpresa_572F730107));
        await SetBoxPokemon(pkm, 0, 0, token, sav).ConfigureAwait(false);

        if (!await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
        {
            await ExitTrade(true, token).ConfigureAwait(false);
            return PokeTradeResult.RecoverStart;
        }

        if (await CheckIfSearchingForSurprisePartner(token).ConfigureAwait(false))
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.BuscandoRestableciendoLaPosiciDel_9555C81BAF));
            await ResetTradePosition(token).ConfigureAwait(false);
        }

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.AbriendoElMenComm_233D0AF06B));
        await Click(Y, 1_500, token).ConfigureAwait(false);

        if (token.IsCancellationRequested)
            return PokeTradeResult.RoutineCancel;

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeleccionandoIntercambioSorpresa_6B71331868));
        await Click(DDOWN, 0_500, token).ConfigureAwait(false);
        await Click(A, 2_000, token).ConfigureAwait(false);

        if (token.IsCancellationRequested)
            return PokeTradeResult.RoutineCancel;

        await Task.Delay(0_750, token).ConfigureAwait(false);

        if (!await IsInBox(token).ConfigureAwait(false))
        {
            await ExitTrade(true, token).ConfigureAwait(false);
            return PokeTradeResult.RecoverPostLinkCode;
        }

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SeleccionandoPokMon_87AA2A9FEE, new object?[] { pkm.FileName }));

        // Caja 1, Casilla 1; no se requiere movimiento.
        await Click(A, 0_700, token).ConfigureAwait(false);

        if (token.IsCancellationRequested)
            return PokeTradeResult.RoutineCancel;

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.Confirmando_C08D16753D));
        while (!await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
            await Click(A, 0_800, token).ConfigureAwait(false);

        if (token.IsCancellationRequested)
            return PokeTradeResult.RoutineCancel;

        // Let Surprise Trade be sent out before checking if we're back to the Overworld.
        await Task.Delay(3_000, token).ConfigureAwait(false);

        if (!await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
        {
            await ExitTrade(true, token).ConfigureAwait(false);
            return PokeTradeResult.RecoverReturnOverworld;
        }

        // Wait 30 Seconds for Trainer...
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.EsperandoAlCompaEroDe_B8A2C8782B));

        // Wait for an offer...
        var oldEC = await Connection.ReadBytesAsync(SurpriseTradeSearchOffset, 4, token).ConfigureAwait(false);
        var partnerFound = await ReadUntilChanged(SurpriseTradeSearchOffset, oldEC, hub.Config.Trade.TradeConfiguration.TradeWaitTime * 1_000, 0_200, false, token).ConfigureAwait(false);

        if (token.IsCancellationRequested)
            return PokeTradeResult.RoutineCancel;

        if (!partnerFound)
        {
            await ResetTradePosition(token).ConfigureAwait(false);
            return PokeTradeResult.NoTrainerFound;
        }

        // Let the game flush the results and de-register from the online surprise trade queue.
        await Task.Delay(7_000, token).ConfigureAwait(false);

        var TrainerName = await GetTradePartnerName(TradeMethod.SurpriseTrade, token).ConfigureAwait(false);
        var TrainerTID = await GetTradePartnerTID7(TradeMethod.SurpriseTrade, token).ConfigureAwait(false);
        var SurprisePoke = await ReadSurpriseTradePokemon(token).ConfigureAwait(false);

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SeEncontrUnCompaEro_0B0956CE59, new object?[] { TrainerName, TrainerTID, GameInfo.GetStrings("en").Species[SurprisePoke.Species] }));

        // Clear out the received trade data; we want to skip the trade animation.
        // The box slot locks have been removed prior to searching.

        await Connection.WriteBytesAsync(BitConverter.GetBytes(SurpriseTradeSearch_Empty), SurpriseTradeSearchOffset, token).ConfigureAwait(false);
        await Connection.WriteBytesAsync(PokeTradeBotUtil.EMPTY_SLOT, SurpriseTradePartnerPokemonOffset, token).ConfigureAwait(false);

        // Let the game recognize our modifications before finishing this loop.
        await Task.Delay(5_000, token).ConfigureAwait(false);

        // Clear the Surprise Trade slot locks! We'll skip the trade animation and reuse the slot on later loops.
        // Write 8 bytes of FF to set both Int32's to -1. Regular locks are [Box32][Slot32]

        await Connection.WriteBytesAsync(BitConverter.GetBytes(ulong.MaxValue), SurpriseTradeLockBox, token).ConfigureAwait(false);

        if (token.IsCancellationRequested)
            return PokeTradeResult.RoutineCancel;

        if (await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.IntercambioCompletado_2B1D125188));
        else
            await ExitTrade(true, token).ConfigureAwait(false);

        if (DumpSetting.Dump && !string.IsNullOrEmpty(DumpSetting.DumpFolder))
            DumpPokemon(DumpSetting.DumpFolder, "surprise", SurprisePoke);
        TradeSettings.CountStatsSettings.AddCompletedSurprise();

        return PokeTradeResult.Success;
    }

    private async Task<PokeTradeResult> EndSeedCheckTradeAsync(PokeTradeDetail<PK8> detail, PK8 pk, CancellationToken token)
    {
        await ExitSeedCheckTrade(token).ConfigureAwait(false);

        detail.TradeFinished(this, pk);

        if (DumpSetting.Dump && !string.IsNullOrEmpty(DumpSetting.DumpFolder))
            DumpPokemon(DumpSetting.DumpFolder, "seed", pk);

        // Send results from separate thread; the bot doesn't need to wait for things to be calculated.
#pragma warning disable 4014
        Task.Run(() =>
        {
            try
            {
                ReplyWithSeedCheckResults(detail, pk);
            }
            catch (Exception ex)
            {
                detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.NoSePudieronCalcularLas_D2A8E0ABBA, new object?[] { ex.Message, ex.StackTrace }));
            }
        }, token);
#pragma warning restore 4014

        TradeSettings.CountStatsSettings.AddCompletedSeedCheck();

        return PokeTradeResult.Success;
    }

    private void ReplyWithSeedCheckResults(PokeTradeDetail<PK8> detail, PK8 result)
    {
        detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.CalculandoTusSemillas_1C9BC8928A));

        if (result.IsShiny)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ElPokMonYaEs_3BF74E351E)); // No vale la pena buscar el siguiente frame shiny

            detail.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.EstePokMonYaEs_E6D3746BE5));

            if (DumpSetting.Dump && !string.IsNullOrEmpty(DumpSetting.DumpFolder))
                DumpPokemon(DumpSetting.DumpFolder, "seed", result);

            detail.TradeFinished(this, result);
            return;
        }

        SeedChecker.CalculateAndNotify(result, detail, hub.Config.SeedCheckSWSH, this);
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.LculoDeSemillasCompletado_3A97A22338));
        TradeProgressChanged?.Invoke(100);
    }

    private void WaitAtBarrierIfApplicable(CancellationToken token)
    {
        if (!ShouldWaitAtBarrier)
            return;
        var opt = hub.Config.Distribution.SynchronizeBots;
        if (opt == BotSyncOption.NoSync)
            return;

        var timeoutAfter = hub.Config.Distribution.SynchronizeTimeout;
        if (FailedBarrier == 1) // failed last iteration
            timeoutAfter *= 2; // try to re-sync in the event things are too slow.

        var result = hub.BotSync.Barrier.SignalAndWait(TimeSpan.FromSeconds(timeoutAfter), token);

        if (result)
        {
            FailedBarrier = 0;
            return;
        }

        FailedBarrier++;
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.LaSincronizaciDeBarreraAgot_A99A039868, new object?[] { timeoutAfter }));

    }

    /// <summary>
    /// Checks if the barrier needs to get updated to consider this bot.
    /// If it should be considered, it adds it to the barrier if it is not already added.
    /// If it should not be considered, it removes it from the barrier if not already removed.
    /// </summary>
    private void UpdateBarrier(bool shouldWait)
    {
        if (ShouldWaitAtBarrier == shouldWait)
            return; // no change required

        ShouldWaitAtBarrier = shouldWait;
        if (shouldWait)
        {
            hub.BotSync.Barrier.AddParticipant();
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SeUniLaBarreraConteo_573FB7899E, new object?[] { hub.BotSync.Barrier.ParticipantCount }));
        }
        else
        {
            hub.BotSync.Barrier.RemoveParticipant();
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SaliDeLaBarreraConteo_5E34C75C09, new object?[] { hub.BotSync.Barrier.ParticipantCount }));
        }
    }

    private async Task<bool> WaitForPokemonChanged(uint offset, int waitms, int waitInterval, CancellationToken token)
    {
        // check EC and checksum; some pkm may have same EC if shown sequentially
        var oldEC = await Connection.ReadBytesAsync(offset, 8, token).ConfigureAwait(false);
        return await ReadUntilChanged(offset, oldEC, waitms, waitInterval, false, token).ConfigureAwait(false);
    }

    private async Task ExitTrade(bool unexpected, CancellationToken token)
    {
        if (unexpected)
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ComportamientoInesperadoRecuperandoPosici_D08C5F544D));

        int attempts = 0;
        int softBanAttempts = 0;
        while (!await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
        {
            var screenID = await GetCurrentScreen(token).ConfigureAwait(false);
            if (screenID == CurrentScreen_Softban)
            {
                softBanAttempts++;
                if (softBanAttempts > 10)
                    await RestartGameSWSH(token).ConfigureAwait(false);
            }

            attempts++;
            if (attempts >= 15)
                break;

            await Click(B, 1_000, token).ConfigureAwait(false);
            await Click(B, 1_000, token).ConfigureAwait(false);
            await Click(A, 1_000, token).ConfigureAwait(false);
        }
    }

    private async Task ExitSeedCheckTrade(CancellationToken token)
    {
        // Seed Check Bot doesn't show anything, so it can skip the first B press.
        int attempts = 0;
        while (!await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
        {
            attempts++;
            if (attempts >= 15)
                break;

            await Click(B, 1_000, token).ConfigureAwait(false);
            await Click(A, 1_000, token).ConfigureAwait(false);
        }

        await Task.Delay(3_000, token).ConfigureAwait(false);
    }

    private async Task ResetTradePosition(CancellationToken token)
    {
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.RestableciendoLaPosiciDelBot_4EFB835B54));


        // Shouldn't ever be used while not on overworld.
        if (!await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
            await ExitTrade(true, token).ConfigureAwait(false);

        // Ensure we're searching before we try to reset a search.
        if (!await CheckIfSearchingForLinkTradePartner(token).ConfigureAwait(false))
            return;

        await Click(Y, 2_000, token).ConfigureAwait(false);
        for (int i = 0; i < 5; i++)
            await Click(A, 1_500, token).ConfigureAwait(false);

        // Extra A press for Japanese.
        if (GameLang == LanguageID.Japanese)
            await Click(A, 1_500, token).ConfigureAwait(false);
        await Click(B, 1_500, token).ConfigureAwait(false);
        await Click(B, 1_500, token).ConfigureAwait(false);
    }

    private async Task<bool> CheckIfSearchingForLinkTradePartner(CancellationToken token)
    {
        var data = await Connection.ReadBytesAsync(LinkTradeSearchingOffset, 1, token).ConfigureAwait(false);
        return data[0] == 1; // changes to 0 when found
    }

    private async Task<bool> CheckIfSearchingForSurprisePartner(CancellationToken token)
    {
        var data = await Connection.ReadBytesAsync(SurpriseTradeSearchOffset, 8, token).ConfigureAwait(false);
        return BitConverter.ToUInt32(data, 0) == SurpriseTradeSearch_Searching;
    }

    private async Task<string> GetTradePartnerName(TradeMethod tradeMethod, CancellationToken token)
    {
        var ofs = GetTrainerNameOffset(tradeMethod);
        var data = await Connection.ReadBytesAsync(ofs, 26, token).ConfigureAwait(false);
        return StringConverter8.GetString(data);
    }

    private async Task<string> GetTradePartnerTID7(TradeMethod tradeMethod, CancellationToken token)
    {
        var ofs = GetTrainerTIDSIDOffset(tradeMethod);
        var data = await Connection.ReadBytesAsync(ofs, 8, token).ConfigureAwait(false);

        var tidsid = BitConverter.ToUInt32(data, 0);
        return $"{tidsid % 1_000_000:000000}";
    }

    private async Task<string> GetTradePartnerSID7(TradeMethod tradeMethod, CancellationToken token)
    {
        var ofs = GetTrainerTIDSIDOffset(tradeMethod);
        var data = await Connection.ReadBytesAsync(ofs, 8, token).ConfigureAwait(false);

        var tidsid = BitConverter.ToUInt32(data, 0);
        return $"{tidsid / 1_000_000:0000}";
    }

    public async Task<ulong> GetTradePartnerNID(CancellationToken token)
    {
        var data = await Connection.ReadBytesAsync(LinkTradePartnerNIDOffset, 8, token).ConfigureAwait(false);
        return BitConverter.ToUInt64(data, 0);
    }

    private async Task<(PK8 toSend, PokeTradeResult check)> HandleFixOT(SAV8SWSH sav, PokeTradeDetail<PK8> poke, PK8 offered, PartnerDataHolder partner, CancellationToken token)
    {
        if (hub.Config.Discord.ReturnPKMs)
            poke.SendLocalizedNotification(this, offered, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.AquEstLoQueMe_1273D44A73, new object?[] { GameInfo.GetStrings("en").Species[offered.Species] }));

        var adOT = TradeExtensions<PK8>.HasAdName(offered, out _);
        var laInit = new LegalityAnalysis(offered);
        if (!adOT && laInit.Valid)
        {
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.NoSeDetectAnuncioEn_EE53C7BCF9));
            TradeProgressChanged?.Invoke(0);

            return (offered, PokeTradeResult.TrainerRequestBad);
        }

        var clone = offered.Clone();
        if (hub.Config.Legality.ResetHOMETracker)
            clone.Tracker = 0;

        string shiny = string.Empty;
        if (!TradeExtensions<PK8>.ShinyLockCheck(offered.Species, TradeExtensions<PK8>.FormOutput(offered.Species, offered.Form, out _), $"{(Ball)offered.Ball}"))
            shiny = $"\nShiny: {(offered.ShinyXor == 0 ? "Square" : offered.IsShiny ? "Star" : "No")}";
        else shiny = "\nShiny: No";

        var name = partner.TrainerName;
        var ball = $"\n{(Ball)offered.Ball}";
        var extraInfo = $"OT: {name}{ball}{shiny}";
        var set = ShowdownParsing.GetShowdownText(offered).Split('\n').ToList();
        var shinyRes = set.Find(x => x.Contains("Shiny"));
        if (shinyRes != null)
            set.Remove(shinyRes);
        set.InsertRange(1, extraInfo.Split('\n'));

        if (!laInit.Valid)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.LaSolicitudFixotHaDetectado_D72CE109DA, new object?[] { name, GameInfo.GetStrings("en").Species[offered.Species] }));
            var report = laInit.Report();
            Log(laInit.Report());
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ElPokMonMostradoNo_5FA12C9C94, new object?[] { report }));
            if (DumpSetting.Dump)
                DumpPokemon(DumpSetting.DumpFolder, "hacked", offered);
        }

        if (clone.FatefulEncounter)
        {
            clone.SetDefaultNickname(laInit);
            var info = new SimpleTrainerInfo { Gender = clone.OriginalTrainerGender, Language = clone.Language, OT = name, TID16 = clone.TID16, SID16 = clone.SID16, Generation = 8 };
            var mg = EncounterEvent.GetAllEvents().Where(x => x.Species == clone.Species && x.Form == clone.Form && x.IsShiny == clone.IsShiny && x.OriginalTrainerName == clone.OriginalTrainerName).ToList();
            if (mg.Count > 0)
                clone = TradeExtensions<PK8>.CherishHandler(mg.First(), info);
            else clone = (PK8)sav.GetLegal(AutoLegalityWrapper.GetTemplate(new ShowdownSet(string.Join("\n", set))), out _);
        }
        else
        {
            clone = (PK8)sav.GetLegal(AutoLegalityWrapper.GetTemplate(new ShowdownSet(string.Join("\n", set))), out _);
        }
        var la = new LegalityAnalysis(clone);
        clone = (PK8)TradeExtensions<PK8>.TrashBytes(clone, la);
        clone.ResetPartyStats();

        la = new LegalityAnalysis(clone);
        if (!la.Valid)
        {
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.EstePokMonNoEs_D92ABFD019));

            return (clone, PokeTradeResult.IllegalTrade);
        }

        TradeExtensions<PK8>.HasAdName(offered, out string detectedAd);
        poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.AnuncioEncontradoAhoraConfirmaEl_3B8E4B343B, new object?[] { (!laInit.Valid ? "**Legalizado" : "**Apodo/OT corregido para"), (Species)clone.Species, detectedAd }));
        Log($"{(!laInit.Valid ? "Legalizado" : "Apodo/OT corregido para")} {GameInfo.GetStrings("en").Species[clone.Species]}!");
        TradeProgressChanged?.Invoke(92);

        await Click(A, 0_800, token).ConfigureAwait(false);
        await SetBoxPokemon(clone, 0, 0, token, sav).ConfigureAwait(false);
        await Click(A, 0_500, token).ConfigureAwait(false);
        poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.AhoraConfirmaElIntercambio_1247D8C972));

        await Task.Delay(6_000, token).ConfigureAwait(false);
        var pk2 = await ReadUntilPresent(LinkTradePartnerPokemonOffset, 1_000, 0_500, BoxFormatSlotSize, token).ConfigureAwait(false);
        bool changed = pk2 == null || clone.Species != pk2.Species || offered.OriginalTrainerName != pk2.OriginalTrainerName;
        if (changed)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CambiElPokMonMostrado_3EB9670BEE, new object?[] { name, GameInfo.GetStrings("en").Species[clone.Species], (pk2 != null ? $" a {GameInfo.GetStrings("en").Species[pk2.Species]}" : "") }));
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.PorFavorEnvElPok_51132C6407));
            var timer = 10_000;
            while (changed)
            {
                pk2 = await ReadUntilPresent(LinkTradePartnerPokemonOffset, 2_000, 0_500, BoxFormatSlotSize, token).ConfigureAwait(false);
                changed = pk2 == null || clone.Species != pk2.Species || offered.OriginalTrainerName != pk2.OriginalTrainerName;
                await Task.Delay(1_000, token).ConfigureAwait(false);
                timer -= 1_000;
                if (timer <= 0)
                    break;
            }
        }

        if (changed)
        {
            poke.SendLocalizedNotification(this, global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ElPokMonFueCambiado_B186461F48));
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ElCompaEroDeIntercambio_2BB538EAB4));
            TradeProgressChanged?.Invoke(0);

            return (offered, PokeTradeResult.TrainerTooSlow);
        }

        await Click(A, 0_500, token).ConfigureAwait(false);
        for (int i = 0; i < 5; i++)
            await Click(A, 0_500, token).ConfigureAwait(false);

        return (clone, PokeTradeResult.Success);
    }

    private async Task<PK8> ApplyAutoOT(PK8 toSend, string trainerName, SAV8SWSH sav, CancellationToken token)
    {
        // Special handling for Pokémon GO
        if (toSend.Version == GameVersion.GO)
        {
            var goClone = toSend.Clone();
            goClone.OriginalTrainerName = trainerName;

            // Actualizar el OT trash para que coincida con el nuevo nombre de OT
            ClearOTTrash(goClone, trainerName);

            if (!toSend.ChecksumValid)
                goClone.RefreshChecksum();

            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeAplicNicamenteElNombre_DF85116D63));
            await SetBoxPokemon(goClone, 0, 0, token, sav).ConfigureAwait(false);
            return goClone;
        }

        if (toSend is IHomeTrack pk && pk.HasTracker)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeDetectUnHomeTracker_887E105AD5));
            return toSend;
        }

        // Check if the Pokémon is from a Mystery Gift
        bool isMysteryGift = toSend.FatefulEncounter;

        // Check if Mystery Gift has legitimate preset OT/TID/SID (not configured defaults or ALM's defaults)
        // Use the actual configured values from LegalitySettings, not hardcoded defaults
        var legalitySettings = hub.Config.Legality;
        bool hasConfiguredDefaults = toSend.OriginalTrainerName.Equals(legalitySettings.GenerateOT, StringComparison.OrdinalIgnoreCase) &&
                                     toSend.TID16 == legalitySettings.GenerateTID16 &&
                                     toSend.SID16 == legalitySettings.GenerateSID16;

        // ALM's NET10 defaults can be identified by the OT name alone
        bool hasALMDefaults = toSend.OriginalTrainerName.Equals("ALM", StringComparison.OrdinalIgnoreCase);

        bool hasDefaultTrainerInfo = hasConfiguredDefaults || hasALMDefaults;

        if (isMysteryGift && !hasDefaultTrainerInfo)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeDetectUnRegaloMisterioso_B92AB9F1B9));
            return toSend;
        }

        var data = await Connection.ReadBytesAsync(LinkTradePartnerNameOffset - 0x8, 8, token).ConfigureAwait(false);
        var tidsid = BitConverter.ToUInt32(data, 0);
        var cln = toSend.Clone();

        if (isMysteryGift)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeDetectUnRegaloMisterioso_478D31A9ED));
            // Solo establecer información relacionada al OT para Regalos Misteriosos sin OT/TID/SID preestablecidos
            cln.OriginalTrainerGender = data[6];
            cln.TrainerTID7 = tidsid % 1_000_000;
            cln.TrainerSID7 = tidsid / 1_000_000;
            cln.OriginalTrainerName = trainerName;
        }
        else
        {
            // Aplicar todos los detalles del compañero de intercambio para Pokémon que no son Regalos Misteriosos
            cln.OriginalTrainerGender = data[6];
            cln.TrainerTID7 = tidsid % 1_000_000;
            cln.TrainerSID7 = tidsid / 1_000_000;

            // Solo sobrescribir el idioma si el Pokémon tiene idioma por defecto/configuración
            // Si el usuario solicitó explícitamente otro idioma, se preserva
            var configLanguage = (int)legalitySettings.GenerateLanguage;
            if (toSend.Language != configLanguage && toSend.Language >= 1 && toSend.Language <= 12)
            {
                cln.Language = toSend.Language; // Preservar idioma solicitado explícitamente
            }
            else
            {
                cln.Language = data[5]; // Usar el idioma del compañero de intercambio
            }

            cln.OriginalTrainerName = trainerName;
        }

        ClearOTTrash(cln, trainerName);

        if (!toSend.IsNicknamed)
            cln.ClearNickname();

        var languages = cln.Language == data[5]
            ? new[] { cln.Language }
            : new[] { cln.Language, (int)data[5] };
        var shinyTypes = toSend.IsShiny && toSend.ShinyXor != 0
            ? new uint[] { toSend.ShinyXor, 0 }
            : new uint[] { toSend.ShinyXor };
        uint pidLow = toSend.PID & 0xFFFF;
        PK8? chosen = null;
        foreach (var language in languages)
        {
            foreach (var shinyXor in shinyTypes)
            {
                var candidate = cln.Clone();
                candidate.Language = language;
                if (!toSend.IsNicknamed)
                    candidate.ClearNickname();
                if (toSend.IsShiny)
                    candidate.PID = (uint)((candidate.TID16 ^ candidate.SID16 ^ pidLow ^ shinyXor) << 16) | pidLow;
                if (!toSend.ChecksumValid)
                    candidate.RefreshChecksum();
                if (!new LegalityAnalysis(candidate).Valid)
                    continue;
                if (language != cln.Language)
                    LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ElIdiomaSolicitadoNoPermite_56A3BD1622, new object?[] { (LanguageID)language }));
                if (toSend.IsShiny && shinyXor != toSend.ShinyXor)
                    LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ElShinyEstrellaRompiLa_014AB389D5));
                chosen = candidate;
                break;
            }
            if (chosen is not null)
                break;
        }

        if (chosen is not null)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ElPokMonEsLido_702FC3DF46));
            await SetBoxPokemon(chosen, 0, 0, token, sav).ConfigureAwait(false);
            return chosen;
        }
        else
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ElPokMonNoEs_B6EFA605EE));
            return toSend;
        }
    }

    private static void ClearOTTrash(PK8 pokemon, string trainerName)
    {
        Span<byte> trash = pokemon.OriginalTrainerTrash;
        trash.Clear();
        int maxLength = trash.Length / 2;
        int actualLength = Math.Min(trainerName.Length, maxLength);
        for (int i = 0; i < actualLength; i++)
        {
            char value = trainerName[i];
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
