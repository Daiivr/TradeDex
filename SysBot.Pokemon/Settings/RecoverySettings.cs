using System.ComponentModel;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

/// <summary>
/// Configuracion para la recuperacion automatica de bots despues de cierres o cancelaciones.
/// </summary>
public class RecoverySettings
{
    private const string Recovery = nameof(Recovery);

    [Category(Recovery), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.HabilitaIntentosDeRecuperacionAutomatica_81B0ABFC3B)]
    public bool EnableRecovery { get; set; } = true;

    [Category(Recovery), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.NumeroMaximoDeIntentosConsecutivos_C82A0E6545)]
    public int MaxRecoveryAttempts { get; set; } = 3;

    [Category(Recovery), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RetrasoInicialEnSegundosAntes_0C6AA07725)]
    public int InitialRecoveryDelaySeconds { get; set; } = 5;

    [Category(Recovery), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RetrasoMaximoEnSegundosEntre_AE8E783B0E)]
    public int MaxRecoveryDelaySeconds { get; set; } = 300; // 5 minutes

    [Category(Recovery), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MultiplicadorParaLaEsperaExponencial_AA9FF8BB78)]
    public double BackoffMultiplier { get; set; } = 2.0;

    [Category(Recovery), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.VentanaDeTiempoEnMinutos_3990371FAD)]
    public int CrashHistoryWindowMinutes { get; set; } = 60; // 1 hour

    [Category(Recovery), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.NumeroMaximoDeFallosPermitidos_F4C48A29A8)]
    public int MaxCrashesInWindow { get; set; } = 5;

    [Category(Recovery), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.HabilitaRecuperacionParaBotsDetenidos_1D8538726E)]
    public bool RecoverIntentionalStops { get; set; } = false;

    [Category(Recovery), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RetrasoEnSegundosDespuesDe_A1F849F0D9)]
    public int SuccessfulRecoveryResetDelaySeconds { get; set; } = 300; // 5 minutes

    [Category(Recovery), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EnviarNotificacionesCuandoUnBot_20E795254C)]
    public bool NotifyOnRecoveryAttempt { get; set; } = true;

    [Category(Recovery), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EnviarNotificacionesCuandoUnBot_6AB2DF1A94)]
    public bool NotifyOnRecoveryFailure { get; set; } = true;

    [Category(Recovery), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoMinimoActivoEnSegundos_C25FFE0718)]
    public int MinimumStableUptimeSeconds { get; set; } = 600; // 10 minutes

    public override string ToString() => "Configuracion de recuperacion de bots";
}
