using System.ComponentModel;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

/// <summary>
/// Settings for the Web Control Panel server
/// </summary>
public sealed class WebServerSettings
{
    private const string WebServer = nameof(WebServer);

    [Category(WebServer)]
    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ElMeroDePuertoPara_3A7C3D4E8C)]
    public int ControlPanelPort { get; set; } = 8080;

    [Category(WebServer)]
    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.HabilitarDeshabilitarElPanelDe_A893FE04CE)]
    public bool EnableWebServer { get; set; } = false;

    [Category(WebServer)]
    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PermitirConexionesExternasAlPanel_E73D76A9FA)]
    public bool AllowExternalConnections { get; set; } = false;

    [Category(WebServer)]
    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ClientIdDeLaAplicaci_8192D9A969)]
    public string DiscordOAuthClientId { get; set; } = string.Empty;

    [Category(WebServer)]
    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ClientSecretDeLaAplicaci_37871F4357)]
    public string DiscordOAuthClientSecret { get; set; } = string.Empty;

    [Category(WebServer)]
    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.UrlDeCallbackOauthDe_609DE5D602)]
    public string DiscordOAuthRedirectUri { get; set; } = string.Empty;

    [Category(WebServer)]
    [global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.AdminId_10101F5841)]
    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordIdDelUsuarioQue_B665068476)]
    public string AdminID { get; set; } = string.Empty;
}
