using PKHeX.Core;
using SysBot.Base;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using static SysBot.Base.SwitchButton;
using static SysBot.Pokemon.BasePokeDataOffsetsBS;

namespace SysBot.Pokemon;

public abstract class PokeRoutineExecutor8BS : PokeRoutineExecutor<PB8>
{
    protected PokeRoutineExecutor8BS(PokeBotState Config) : base(Config)
    {
    }

    protected IPokeDataOffsetsBS Offsets { get; private set; } = new PokeDataOffsetsBS_BD();

    public async Task<bool> CheckIfSoftBanned(ulong offset, CancellationToken token)
    {
        var data = await SwitchConnection.ReadBytesAbsoluteAsync(offset, 4, token).ConfigureAwait(false);
        return BitConverter.ToUInt32(data, 0) != 0;
    }

    public async Task CleanExit(CancellationToken token)
    {
        await SetScreen(ScreenState.On, token).ConfigureAwait(false);
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DetachingControllersOnRoutineExit_AAD7955B40));
        await DetachController(token).ConfigureAwait(false);
    }

    public async Task CloseGame(PokeTradeHubConfig config, CancellationToken token)
    {
        var timing = config.Timings;

        // Close out of the game
        await Click(B, 0_500, token).ConfigureAwait(false);
        await Click(HOME, 2_000 + timing.ExtraTimeReturnHome, token).ConfigureAwait(false);
        await Click(X, 1_000, token).ConfigureAwait(false);
        await Click(A, 5_000 + timing.ExtraTimeCloseGame, token).ConfigureAwait(false);
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ClosedOutOfTheGame_41CD9AE69B));
    }

    public async Task<SAV8BS> GetFakeTrainerSAV(CancellationToken token)
    {
        var sav = new SAV8BS();
        var info = sav.MyStatus;

        // Set the OT.
        var name = await SwitchConnection.PointerPeek(TradePartnerBS.MaxByteLengthStringObject, Offsets.MyStatusTrainerPointer, token).ConfigureAwait(false);
        info.OT = TradePartnerBS.ReadStringFromRAMObject(name);

        // Set the TID, SID, and Language
        var offset = await SwitchConnection.PointerAll(Offsets.MyStatusTIDPointer, token).ConfigureAwait(false);
        var tid = await SwitchConnection.ReadBytesAbsoluteAsync(offset, 2, token).ConfigureAwait(false);
        var sid = await SwitchConnection.ReadBytesAbsoluteAsync(offset + 2, 2, token).ConfigureAwait(false);

        info.TID16 = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(tid);
        info.SID16 = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(sid);

        var lang = await SwitchConnection.PointerPeek(1, Offsets.ConfigLanguagePointer, token).ConfigureAwait(false);
        sav.Language = lang[0];
        return sav;
    }

    public async Task<TextSpeedOption> GetTextSpeed(CancellationToken token)
    {
        var data = await SwitchConnection.PointerPeek(1, Offsets.ConfigTextSpeedPointer, token).ConfigureAwait(false);
        return (TextSpeedOption)data[0];
    }

    public async Task<ulong> GetTradePartnerNID(CancellationToken token) => BitConverter.ToUInt64(await SwitchConnection.PointerPeek(sizeof(ulong), Offsets.LinkTradePartnerNIDPointer, token).ConfigureAwait(false), 0);

    public async Task<SAV8BS> IdentifyTrainer(CancellationToken token)
    {
        // Check if botbase is on the correct version or later.
        await VerifyBotbaseVersion(token).ConfigureAwait(false);

        // Pull title so we know which set of offsets to use.
        string title = await SwitchConnection.GetTitleID(token).ConfigureAwait(false);
        Offsets = title switch
        {
            BrilliantDiamondID => new PokeDataOffsetsBS_BD(),
            ShiningPearlID => new PokeDataOffsetsBS_SP(),
            _ => throw new Exception($"{title} no es un título válido de Pokémon BDSP. ¿Tu modo es correcto?"),
        };

        // Verify the game version.
        var game_version = await SwitchConnection.GetGameInfo("version", token).ConfigureAwait(false);
        if (!game_version.SequenceEqual(BSGameVersion))
            throw new Exception($"La versión del juego no es compatible. Se esperaba la versión {BSGameVersion}, y la versión actual del juego es {game_version}.");

        var sav = await GetFakeTrainerSAV(token).ConfigureAwait(false);
        InitSaveData(sav);

        if (!IsValidTrainerData())
        {
            await CheckForRAMShiftingApps(token).ConfigureAwait(false);
            throw new Exception("Consulta la wiki de SysBot.NET (https://github.com/kwsch/SysBot.NET/wiki/Troubleshooting) para más información.");
        }

        if (await GetTextSpeed(token).ConfigureAwait(false) < TextSpeedOption.Fast)
            throw new Exception("La velocidad de texto debe estar configurada en RÁPIDO. Corrige esto para un funcionamiento adecuado.");

        return sav;
    }

    public async Task InitializeHardware(IBotStateSettings settings, CancellationToken token)
    {
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DesacoplandoAlIniciar_3EF7C0C6A3));
        await DetachController(token).ConfigureAwait(false);
        if (settings.ScreenOff)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ApagandoLaPantalla_BFDCAF06DA));
            await SetScreen(ScreenState.Off, token).ConfigureAwait(false);
        }
        await SetController(ControllerType.ProController, token);
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfigurandoEsperasHidEspecFicas_272F923994));
        await Connection.SendAsync(SwitchCommand.Configure(SwitchConfigureParameter.keySleepTime, 50), token).ConfigureAwait(false);
        await Connection.SendAsync(SwitchCommand.Configure(SwitchConfigureParameter.pollRate, 50), token).ConfigureAwait(false);
    }

    // Whenever we're in a trade, this pointer will be loaded, otherwise 0
    public async Task<bool> IsPartnerParamLoaded(CancellationToken token)
    {
        var byt = await SwitchConnection.PointerPeek(8, Offsets.LinkTradePartnerParamPointer, token).ConfigureAwait(false);
        return BitConverter.ToUInt64(byt, 0) != 0;
    }

    // Uses absolute offset which is set each session. Checks for IsGaming or IsTalking.
    public async Task<bool> IsUnionWork(ulong offset, CancellationToken token)
    {
        var data = await SwitchConnection.ReadBytesAbsoluteAsync(offset, 1, token).ConfigureAwait(false);
        return data[0] == 1;
    }

    public override Task<PB8> ReadBoxPokemon(int box, int slot, CancellationToken token)
    {
        // Shouldn't be reading anything but box1slot1 here. Slots are not consecutive.
        var jumps = Offsets.BoxStartPokemonPointer.ToArray();
        return ReadPokemonPointer(jumps, BoxFormatSlotSize, token);
    }

    public async Task<bool> ReadIsChanged(uint offset, byte[] original, CancellationToken token)
    {
        var result = await Connection.ReadBytesAsync(offset, original.Length, token).ConfigureAwait(false);
        return !result.SequenceEqual(original);
    }

    public override Task<PB8> ReadPokemon(ulong offset, CancellationToken token) => ReadPokemon(offset, BoxFormatSlotSize, token);

    public override async Task<PB8> ReadPokemon(ulong offset, int size, CancellationToken token)
    {
        var data = await SwitchConnection.ReadBytesAbsoluteAsync(offset, size, token).ConfigureAwait(false);
        return new PB8(data);
    }

    public override async Task<PB8> ReadPokemonPointer(IEnumerable<long> jumps, int size, CancellationToken token)
    {
        var (valid, offset) = await ValidatePointerAll(jumps, token).ConfigureAwait(false);
        if (!valid)
            return new PB8();
        return await ReadPokemon(offset, token).ConfigureAwait(false);
    }

    public async Task ReOpenGame(PokeTradeHubConfig config, CancellationToken token)
    {
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorDetectadoReiniciandoElJuego_6E280970C9));
        await CloseGame(config, token).ConfigureAwait(false);
        await StartGame(config, token).ConfigureAwait(false);
    }

    public Task SetBoxPokemonAbsolute(ulong offset, PB8 pkm, CancellationToken token, ITrainerInfo? sav = null)
    {
        if (sav != null)
        {
            pkm.UpdateHandler(sav);
            pkm.RefreshChecksum();
        }

        pkm.ResetPartyStats();
        var data = new byte[pkm.SIZE_PARTY];
        pkm.WriteEncryptedDataParty(data);
        return SwitchConnection.WriteBytesAbsoluteAsync(data, offset, token);
    }

    public async Task StartGame(PokeTradeHubConfig config, CancellationToken token)
    {

        // Open game.
        var timing = config.Timings;
        var loadPro = timing.ProfileSelectionRequired ? timing.ExtraTimeLoadProfile : 0;

        await Click(A, 1_000 + loadPro, token).ConfigureAwait(false); // Initial "A" Press to start the Game + a delay if needed for profiles to load

        // Menus here can go in the order: Update Prompt -> Profile -> DLC check -> Unable to use DLC.
        //  The user can optionally turn on the setting if they know of a breaking system update incoming.
        if (timing.AvoidSystemUpdate)
        {
            await Click(DUP, 0_600, token).ConfigureAwait(false);
            await Click(A, 1_000 + timing.ExtraTimeLoadProfile, token).ConfigureAwait(false);
        }

        // Only send extra Presses if we need to
        if (timing.ProfileSelectionRequired)
        {
            await Click(A, 1_000, token).ConfigureAwait(false); // Now we are on the Profile Screen
            await Click(A, 1_000, token).ConfigureAwait(false); // Select the profile
        }

        // Digital game copies take longer to load
        if (timing.CheckGameDelay)
        {
            await Task.Delay(2_000 + timing.ExtraTimeCheckGame, token).ConfigureAwait(false);
        }

        await Click(A, 0_600, token).ConfigureAwait(false);

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ReiniciandoElJuego_A8883B3921));

        // Wait for game to load
        await Task.Delay(22_000 + timing.ExtraTimeLoadGame, token).ConfigureAwait(false);

        for (int i = 0; i < 10; i++)
        {
            await Click(A, 1_000, token).ConfigureAwait(false);
            if (token.IsCancellationRequested) return;
        }

        var totalWaitTime = 0;
        var maxWaitTime = 60_000; // 1 minute
        while (!await IsSceneID(SceneID_Field, token).ConfigureAwait(false))
        {
            if (token.IsCancellationRequested) return;

            await Task.Delay(1_000, token).ConfigureAwait(false);
            totalWaitTime += 1_000;

            if (totalWaitTime >= maxWaitTime)
            {
                if (!timing.AvoidSystemUpdate)
                {
                    LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.NoEstamosEnElJuego_95EFBAC468));
                    int retries = 0;
                    int maxRetries = 10;
                    while (!await IsSceneID(SceneID_Field, token).ConfigureAwait(false))
                    {
                        if (token.IsCancellationRequested) return;
                        if (retries >= maxRetries)
                        {
                            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeAlcanzElMeroXimo_825EE32F80));
                            throw new Exception("No se pudo iniciar el juego después de múltiples intentos.");
                        }
                        await Click(A, 6_000, token).ConfigureAwait(false);
                        retries++;
                    }
                }
                break;
            }
        }

        await Task.Delay(timing.ExtraTimeLoadOverworld, token).ConfigureAwait(false);
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DeVueltaEnElOverworld_C2D7DA47F4));
    }

    public Task UnSoftBan(CancellationToken token)
    {
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SeDetectUnSoftBan_7A1CB9A5C3));

        // Write the float value to 0.
        var data = BitConverter.GetBytes(0);
        return SwitchConnection.PointerPoke(data, Offsets.UnionWorkPenaltyPointer, token);
    }

    protected virtual async Task EnterLinkCode(int code, PokeTradeHubConfig config, CancellationToken token)
    {
        // Default implementation to just press directional arrows. Can do via Hid keys, but users are slower than bots at even the default code entry.
        foreach (var key in TradeUtil.GetPresses(code))
        {
            int delay = config.Timings.KeypressTime;
            await Click(key, delay, token).ConfigureAwait(false);
        }

        // Confirm Code outside of this method (allow synchronization)
    }

    private async Task<bool> IsSceneID(uint expected, CancellationToken token)
    {
        var byt = await SwitchConnection.PointerPeek(1, Offsets.SceneIDPointer, token).ConfigureAwait(false);
        return byt[0] == expected;
    }
}
