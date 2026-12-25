using System;
using System.ComponentModel;
using SysBot.Pokemon.Localization;

// ReSharper disable AutoPropertyCanBeMadeGetOnly.Global

namespace SysBot.Pokemon;

public enum FlexBiasMode
{
    Add,

    Multiply,
}

public enum FlexYieldMode
{
    LessCheatyFirst,

    Weighted,
}

public class QueueSettings
{
    private const string FeatureToggle = nameof(FeatureToggle);

    private const string QueueToggle = nameof(QueueToggle);

    private const string TimeBias = nameof(TimeBias);

    private const string UserBias = nameof(UserBias);

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PermiteLosUsuariosSalirDe_6ED1BF9A9C), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.PermitirUsuariosSalirDeLa_451CC01C0B)]
    public bool CanDequeueIfProcessing { get; set; } = true;

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AlternaSiLosUsuariosPueden_78B711FC1F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.PermitirLosUsuariosPonerseEn_BE15189B48)]
    public bool CanQueue { get; set; } = true;

    [Category(TimeBias), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MultiplicaLaCantidadDeUsuarios_E06AC9C480)]
    public float EstimatedDelayFactor { get; set; } = 1.2f;

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DeterminaMoElModoFlex_CACFF18670), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ModoFlex_ACAC736539)]
    public FlexYieldMode FlexMode { get; set; } = FlexYieldMode.Weighted;

    [Category(QueueToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ModoProgramadoSegundosDeCierre_7686873D01)]
    public int IntervalCloseFor { get; set; } = 15 * 60;

    [Category(QueueToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ModoProgramadoSegundosDeEstar_94D211A095)]
    public int IntervalOpenFor { get; set; } = 5 * 60;

    // General
    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EvitaAgregarUsuariosSiYa_D748D90116), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.NumeroMaximoDeUsuariosEn_E06E713167)]
    public int MaxQueueCount { get; set; } = 200;

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DeterminaCuNdoSeActiva_91F1FDBBA2), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ModoDeAlternanciaDeColas_3122F6E2AB)]
    public QueueOpening QueueToggleMode { get; set; } = QueueOpening.Threshold;

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstaHabilitadoEnviaUna_575C5CDEC0)]
    public bool NotifyOnQueueClose { get; set; } = true;

    [Category(QueueToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ModoDeUmbralRecuentoDe_EA4FC9409D)]
    public int ThresholdLock { get; set; } = 200;

    [Category(QueueToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ModoDeUmbralRecuentoDe_68363E67A6)]
    public int ThresholdUnlock { get; set; } = 0;

    [Category(UserBias), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SesgaElPesoDeLa_6F8DC8CF42)]
    public int YieldMultCountClone { get; set; } = 100;

    [Category(UserBias), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SesgaElPesoDeLa_4E3CFA4E16)]
    public int YieldMultCountDump { get; set; } = 100;

    [Category(UserBias), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SesgaElPesoDeLa_799C1E9331)]
    public int YieldMultCountFixOT { get; set; } = 100;

    [Category(UserBias), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SesgaElPesoDeLa_7094B0709C)]
    public int YieldMultCountSeedCheck { get; set; } = 100;

    [Category(UserBias), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SesgaElPesoDeLa_E82B1CA6CE)]
    public int YieldMultCountTrade { get; set; } = 100;

    [Category(TimeBias), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DeterminaSiElPesoDebe_FC726231A6)]
    public FlexBiasMode YieldMultWait { get; set; } = FlexBiasMode.Multiply;

    [Category(TimeBias), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CompruebaElTiempoTranscurridoDesde_B0BDD44C5A)]
    public int YieldMultWaitClone { get; set; } = 1;

    [Category(TimeBias), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CompruebaElTiempoTranscurridoDesde_54C19BA5B4)]
    public int YieldMultWaitDump { get; set; } = 1;

    [Category(TimeBias), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CompruebaElTiempoTranscurridoDesde_7500D74856)]
    public int YieldMultWaitFixOT { get; set; } = 1;

    [Category(TimeBias), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CompruebaElTiempoTranscurridoDesde_B9246D6594)]
    public int YieldMultWaitSeedCheck { get; set; } = 1;

    // Queue Toggle
    // Flex Users
    // Flex Time
    [Category(TimeBias), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CompruebaElTiempoTranscurridoDesde_1138082F75)]
    public int YieldMultWaitTrade { get; set; } = 1;

    /// <summary>
    /// Estimates the amount of time (minutes) until the user will be processed.
    /// </summary>
    /// <param name="position">Position in the queue</param>
    /// <param name="botct">Amount of bots processing requests</param>
    /// <returns>Estimated time in Minutes</returns>
    public float EstimateDelay(int position, int botct) => (EstimatedDelayFactor * position) / botct;

    /// <summary>
    /// Gets the weight of a <see cref="PokeTradeType"/> based on the count of users in the queue and time users have waited.
    /// </summary>
    /// <param name="count">Count of users for <see cref="type"/></param>
    /// <param name="time">Next-to-be-processed user's time joining the queue</param>
    /// <param name="type">Queue type</param>
    /// <returns>Effective weight for the trade type.</returns>
    public long GetWeight(int count, DateTime time, PokeTradeType type)
    {
        var now = DateTime.Now;
        var seconds = (now - time).Seconds;

        var cb = GetCountBias(type) * count;
        var tb = GetTimeBias(type) * seconds;

        return YieldMultWait switch
        {
            FlexBiasMode.Multiply => cb * tb,
            _ => cb + tb,
        };
    }

    public override string ToString() => "Configuración para unirse a la cola";

    private int GetCountBias(PokeTradeType type) => type switch
    {
        PokeTradeType.Seed => YieldMultCountSeedCheck,
        PokeTradeType.Clone => YieldMultCountClone,
        PokeTradeType.Dump => YieldMultCountDump,
        PokeTradeType.FixOT => YieldMultCountFixOT,
        _ => YieldMultCountTrade,
    };

    private int GetTimeBias(PokeTradeType type) => type switch
    {
        PokeTradeType.Seed => YieldMultWaitSeedCheck,
        PokeTradeType.Clone => YieldMultWaitClone,
        PokeTradeType.Dump => YieldMultWaitDump,
        PokeTradeType.FixOT => YieldMultWaitFixOT,
        _ => YieldMultWaitTrade,
    };
}

public enum QueueOpening
{
    Manual,

    Threshold,

    Interval,
}
