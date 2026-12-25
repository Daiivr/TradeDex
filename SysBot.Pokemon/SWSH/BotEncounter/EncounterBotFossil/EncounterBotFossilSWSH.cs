using PKHeX.Core;
using System.Threading;
using System.Threading.Tasks;
using static SysBot.Base.SwitchButton;
using static SysBot.Pokemon.PokeDataOffsetsSWSH;

namespace SysBot.Pokemon;

public class EncounterBotFossilSWSH : EncounterBotSWSH
{
    private static readonly PK8 Blank = new();

    private readonly IDumper DumpSetting;

    private readonly FossilSettings Settings;

    public EncounterBotFossilSWSH(PokeBotState Config, PokeTradeHub<PK8> hub) : base(Config, hub)
    {
        Settings = Hub.Config.EncounterSWSH.Fossil;
        DumpSetting = Hub.Config.Folder;
    }

    public override async Task RebootAndStop(CancellationToken t)
    {
        await ReOpenGame(new PokeTradeHubConfig(), t).ConfigureAwait(false);
        await HardStop().ConfigureAwait(false);
    }

    protected override async Task EncounterLoop(SAV8SWSH sav, CancellationToken token)
    {
        await SetupBoxState(DumpSetting, token).ConfigureAwait(false);

        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ComprobandoElRecuentoDeItems_A852E85CE4));
        var pouchData = await Connection.ReadBytesAsync(ItemTreasureAddress, 80, token).ConfigureAwait(false);
        var counts = FossilCount.GetFossilCounts(pouchData);
        int reviveCount = counts.PossibleRevives(Settings.Species);
        if (reviveCount == 0)
        {
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.PiezasSilesInsuficientesPrimeroObtenga_645862EA50));
            return;
        }
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.HaySuficientesPiezasSilesDisponibles_98C216E0AD, new object?[] { reviveCount, Settings.Species }));

        while (!token.IsCancellationRequested)
        {
            if (encounterCount != 0 && encounterCount % reviveCount == 0)
            {
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.SeQuedaronSinSilesPara_5D52D81305, new object?[] { Settings.Species }));
                if (Settings.InjectWhenEmpty)
                {
                    LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.RestaurandoLosDatosOriginalesDe_11972F42B5));
                    await Connection.WriteBytesAsync(pouchData, ItemTreasureAddress, token).ConfigureAwait(false);
                    await Task.Delay(500, token).ConfigureAwait(false);
                }
                else
                {
                    LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.LosRestosSilesSeHan_E212AD63BE));
                    await CloseGame(Hub.Config, token).ConfigureAwait(false);
                    await StartGame(Hub.Config, token).ConfigureAwait(false);
                    await SetupBoxState(DumpSetting, token).ConfigureAwait(false);
                }
            }

            await ReviveFossil(counts, token).ConfigureAwait(false);
            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.SilReviviComprobandoDetalles_089A6968BB));

            var pk = await ReadBoxPokemon(0, 0, token).ConfigureAwait(false);
            if (pk.Species == 0 || !pk.ChecksumValid)
            {
                LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.NoSeEncontrNingSil_EC502EF3EF));
                continue;
            }

            if (await HandleEncounter(pk, token).ConfigureAwait(false))
                return;

            LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.BorrandoLaRanuraDeDestino_E151C73CC9));
            await SetBoxPokemon(Blank, 0, 0, token).ConfigureAwait(false);
        }
    }

    private async Task ReviveFossil(FossilCount count, CancellationToken token)
    {
        LogLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.IniciandoRutinaDeRecuperaciDe_3241E0A5C2));
        if (GameLang == LanguageID.Spanish)
            await Click(A, 0_900, token).ConfigureAwait(false);

        await Click(A, 1_100, token).ConfigureAwait(false);

        // French is slightly slower.
        if (GameLang == LanguageID.French)
            await Task.Delay(0_200, token).ConfigureAwait(false);

        await Click(A, 1_300, token).ConfigureAwait(false);

        // Selecting first fossil.
        if (count.UseSecondOption1(Settings.Species))
            await Click(DDOWN, 0_300, token).ConfigureAwait(false);
        await Click(A, 1_300, token).ConfigureAwait(false);

        // Selecting second fossil.
        if (count.UseSecondOption2(Settings.Species))
            await Click(DDOWN, 300, token).ConfigureAwait(false);

        // A spam through accepting the fossil and agreeing to revive.
        for (int i = 0; i < 16; i++)
            await Click(A, 0_200, token).ConfigureAwait(false);

        // Safe to mash B from here until we get out of all menus.
        while (!await IsOnOverworld(OverworldOffset, token).ConfigureAwait(false))
            await Click(B, 0_200, token).ConfigureAwait(false);
    }
}
