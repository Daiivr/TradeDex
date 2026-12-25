using System.ComponentModel;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

public class TradeAbuseSettings
{
    private const string Monitoring = nameof(Monitoring);
    public override string ToString() => "Configuración de Monitoreo de Abuso de Intercambios";

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoUnaPersonaReapareceEn_6BA2D8ED85)]
    public double TradeCooldown { get; set; }

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoUnaPersonaIgnoraEl_412E72E3A9)]
    public bool EchoNintendoOnlineIDCooldown { get; set; } = true;

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SiNoEstVacLa_668BB3A087)]
    public string CooldownAbuseEchoMention { get; set; } = string.Empty;

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoUnaPersonaApareceCon_98101E0F29)]
    public double TradeAbuseExpiration { get; set; } = 120;

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoSeDetectaUnaPersona_0DC13A3170)]
    public bool EchoNintendoOnlineIDMulti { get; set; } = true;

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoSeDetectaUnaPersona_1219A043CD)]
    public bool EchoNintendoOnlineIDMultiRecipients { get; set; } = true;

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoSeDetectaUnaPersona_31E39DD274)]
    public TradeAbuseAction TradeAbuseAction { get; set; } = TradeAbuseAction.Quit;

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoUnaPersonaEsBloqueada_0F61DC02D8)]
    public bool BanIDWhenBlockingUser { get; set; } = true;

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SiNoEstVacLa_8A5965A2A2)]
    public string MultiAbuseEchoMention { get; set; } = string.Empty;

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SiNoEstVacLa_00F530DDFE)]
    public string MultiRecipientEchoMention { get; set; } = string.Empty;

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdsEnNeaBaneadosQue_42F02074D9), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.IdsBaneados_BABB99BE30)]
    public RemoteControlAccessList BannedIDs { get; set; } = new();

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoSeDetectaUnaPersona_7696EFD70B)]
    public bool BlockDetectedBannedUser { get; set; } = true;

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SiNoEstVacLa_AF015DB0EA)]
    public string BannedIDMatchEchoMention { get; set; } = string.Empty;

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoSeDetectaAbusoDe_A61D8594AD), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarIdDeNintendo_8857FE0AEE)]
    public bool EchoNintendoOnlineIDLedy { get; set; } = true;

    [Category(Monitoring), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SiNoEstVacLa_02D5E81137)]
    public string LedyAbuseEchoMention { get; set; } = string.Empty;
}
