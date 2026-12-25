using PKHeX.Core;
using SysBot.Base;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

public class RaidSettings : IBotStateSettings, ICountSettings
{
    private const string Counts = nameof(Counts);

    private const string FeatureToggle = nameof(FeatureToggle);

    private const string Hosting = nameof(Hosting);

    private int _completedRaids;

    [Category(Counts), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RaidsIniciadas_A6197AAE44)]
    public int CompletedRaids
    {
        get => _completedRaids;
        set => _completedRaids = value;
    }

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.HaceEcoCadaMiembroDel_D358B16459)]
    public bool EchoPartyReady { get; set; }

    [Category(Counts), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstHabilitadoLosRecuentos_09504E9D22)]
    public bool EmitCountsOnStatusCheck { get; set; }

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PermiteQueElBotRepita_FB7433743E)]
    public string FriendCode { get; set; } = string.Empty;

    [Category(Hosting), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeIncursionesQueSe_37FD3EC0ED)]
    public int InitialRaidsToHost { get; set; }

    [Category(Hosting), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DigoDeEnlaceXimoPara_721B9159D8)]
    public int MaxRaidCode { get; set; } = 8199;

    [Category(Hosting), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DigoDeEnlaceNimoPara_55CC96B5FE)]
    public int MinRaidCode { get; set; } = 8180;

    [Category(Hosting), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeSolicitudesDeAmistad_0882E86F20)]
    public int NumberFriendsToAdd { get; set; }

    [Category(Hosting), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeAmigosParaEliminar_1D4878E5A6)]
    public int NumberFriendsToDelete { get; set; }

    [Category(Hosting), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ElPerfilDeNintendoSwitch_40F2F03FE0)]
    public int ProfileNumber { get; set; } = 1;

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DescripciOpcionalDeLaIncursi_E3BC8D1FB9)]
    public string RaidDescription { get; set; } = string.Empty;

    [Category(Hosting), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeIncursionesQueSe_F578901309)]
    public int RaidsBetweenAddFriends { get; set; }

    [Category(Hosting), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeRedadasRealizarEntre_F3CF60D402)]
    public int RaidsBetweenDeleteFriends { get; set; }

    [Category(Hosting), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeFilaParaEmpezar_01FBF8EDDC)]
    public int RowStartAddingFriends { get; set; } = 1;

    [Category(Hosting), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeFilaParaEmpezar_5A8171F4E6)]
    public int RowStartDeletingFriends { get; set; } = 1;

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstHabilitadoLaPantalla_18C39C75C0)]
    public bool ScreenOff { get; set; }

    [Category(Hosting), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeSegundosQueSe_0BAD0E3A08)]
    public int TimeToWait { get; set; } = 90;

    public int AddCompletedRaids() => Interlocked.Increment(ref _completedRaids);

    public IEnumerable<string> GetNonZeroCounts()
    {
        if (!EmitCountsOnStatusCheck)
            yield break;
        if (CompletedRaids != 0)
            yield return $"Incursiones iniciadas: {CompletedRaids}";
    }

    /// <summary>
    /// Gets a random trade code based on the range settings.
    /// </summary>
    public int GetRandomRaidCode() => Util.Rand.Next(MinRaidCode, MaxRaidCode + 1);

    public override string ToString() => "Configuración del Bot de incursión";
}
