using PKHeX.Core;
using SysBot.Base;
using System.ComponentModel;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

public class DistributionSettings : ISynchronizationSetting
{
    private const string Distribute = nameof(Distribute);

    private const string Synchronize = nameof(Synchronize);

    [Category(Distribute), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstHabilitadoLosBots_7CE8BBFA6D), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.DistribuirMientasElBotEsta_290B7C784B)]
    public bool DistributeWhileIdle { get; set; } = true;

    [Category(Distribute), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SiSeEstableceEnTrue_53F4711D5E)]
    public bool LedyQuitIfNoMatch { get; set; }

    [Category(Distribute), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoSeEstableceEnAlgo_8D38DB849B)]
    public Species LedySpecies { get; set; } = Species.None;

    [Category(Distribute), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ElDigoDeEnlaceComercial_2D8BD3091F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.UsarUnCodigoAleatorioPara_5C0846EB9B)]
    public bool RandomCode { get; set; }

    [Category(Distribute), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ParaBdspElRobotDe_94289913B3), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.PermanecerEnLaSalaUni_2EB988E464)]
    public bool RemainInUnionRoomBDSP { get; set; } = true;

    // Distribute
    [Category(Distribute), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstActivadaLaDistributionfolder_C941FAA7CF), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.AleatorizarLosArchivosDeDistribuci_07186A991C)]
    public bool Shuffled { get; set; }

    [Category(Synchronize), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LinkTradeUsandoLtiplesBots_748607D697), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.SincronizarBots_E575EB6090)]
    public BotSyncOption SynchronizeBots { get; set; } = BotSyncOption.LocalSync;

    // Synchronize
    [Category(Synchronize), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LinkTradeUsandoLtiplesBots_20178B29EC), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.SincronizarElRetrasoDeLa_CFFA5CA4C3)]
    public int SynchronizeDelayBarrier { get; set; }

    [Category(Synchronize), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LinkTradeUsandoLtiplesBots_F423320E12), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoDeEsperaDeSincronizaci_222B398DB2)]
    public double SynchronizeTimeout { get; set; } = 90;

    [Category(Distribute), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DigoDeEnlaceComercialUsar_BB83654E54), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.CodigoDeDistribuci_73C3426CE9)]
    public int TradeCode { get; set; } = 7196;

    public override string ToString() => "Configuración comercial de distribución";
}
