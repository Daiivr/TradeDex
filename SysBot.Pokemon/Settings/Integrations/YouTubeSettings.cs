using System;
using System.ComponentModel;
using System.Linq;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

public class YouTubeSettings
{
    private const string Messages = nameof(Messages);

    private const string Operation = nameof(Operation);

    private const string Startup = nameof(Startup);

    [Category(Startup), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdDelCanalAlQue_3EBCD912C8)]
    public string ChannelID { get; set; } = string.Empty;

    [Category(Startup), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdDeClienteDelBot_27BB90C32A)]
    public string ClientID { get; set; } = string.Empty;

    // Startup
    [Category(Startup), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ClienteSecretoDelBot_82B4D6086A)]
    public string ClientSecret { get; set; } = string.Empty;

    [Category(Startup), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PrefijoDeComandoDeBot_240F9CFE75)]
    public char CommandPrefix { get; set; } = '$';

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MensajeEnviadoCuandoSeLibera_666CB43E56)]
    public string MessageStart { get; set; } = string.Empty;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.NombresDeUsuarioDeSudo_60256761E5)]
    public string SudoList { get; set; } = string.Empty;

    // Operation
    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEstosNombres_93F998B54B)]
    public string UserBlacklist { get; set; } = string.Empty;

    public bool IsSudo(string username)
    {
        var sudos = SudoList.Split([",", ", ", " "], StringSplitOptions.RemoveEmptyEntries);
        return sudos.Contains(username);
    }

    public override string ToString() => "Configuración de integración de YouTube";
}

public enum YouTubeMessageDestination
{
    Disabled,

    Channel,
}
