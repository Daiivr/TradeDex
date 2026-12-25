using System;
using System.ComponentModel;
using System.Linq;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

public class TwitchSettings
{
    private const string Messages = nameof(Messages);

    private const string Operation = nameof(Operation);

    private const string Startup = nameof(Startup);

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstHabilitadoElBot_E23C3F01D2)]
    public bool AllowCommandsViaChannel { get; set; } = true;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstHabilitadoElBot_2FFAC16E37)]
    public bool AllowCommandsViaWhisper { get; set; }

    [Category(Startup), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalAlQueEnviarMensajes_CF6C16EFA7)]
    public string Channel { get; set; } = string.Empty;

    [Category(Startup), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PrefijoDeComandoDeBot_240F9CFE75)]
    public char CommandPrefix { get; set; } = '$';

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EnlaceDelServidorDeDiscord_CDC05F9B5F)]
    public string DiscordLink { get; set; } = string.Empty;

    [Category(Messages), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AlternaSiLasOperacionesDe_3F5B699EAD)]
    public bool DistributionCountDown { get; set; } = true;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EnlaceDeDonaci_39A635F83A)]
    public string DonationLink { get; set; } = string.Empty;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MensajeEnviadoCuandoSeLibera_666CB43E56)]
    public string MessageStart { get; set; } = string.Empty;

    [Category(Messages), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DeterminaNdeSeEnvAn_428CCDC243)]
    public TwitchMessageDestination NotifyDestination { get; set; }

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.NombresDeUsuarioDeSudo_60256761E5)]
    public string SudoList { get; set; } = string.Empty;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EvitarQueElBotEnv_58BC550A8A)]
    public int ThrottleMessages { get; set; } = 100;

    // Messaging
    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LimiteElEnvDeMensajes_740094BAD7)]
    public double ThrottleSeconds { get; set; } = 30;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LimiteElEnvDeSusurros_4E599B180A)]
    public int ThrottleWhispers { get; set; } = 100;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LimiteElEnvDeSusurros_95CAC3FCE8)]
    public double ThrottleWhispersSeconds { get; set; } = 60;

    [Category(Startup), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TokenOauthDeUsuarioUser_B439F4BEAA)]
    public string Token { get; set; } = string.Empty;

    [Category(Messages), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DeterminaNdeSeEnvAn_51C0C0B99F)]
    public TwitchMessageDestination TradeCanceledDestination { get; set; } = TwitchMessageDestination.Channel;

    [Category(Messages), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DeterminaNdeSeEnvAn_FEFDD3ADE2)]
    public TwitchMessageDestination TradeFinishDestination { get; set; }

    [Category(Messages), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DeterminaNdeSeEnvAn_993E0ADF06)]
    public TwitchMessageDestination TradeSearchDestination { get; set; }

    // Message Destinations
    [Category(Messages), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DeterminaNdeSeEnvAn_868A54A536)]
    public TwitchMessageDestination TradeStartDestination { get; set; } = TwitchMessageDestination.Channel;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EnlaceAlTutorialDeUso_50D6508CA1)]
    public string TutorialLink { get; set; } = string.Empty;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TextoDelTutorialSobreEl_981263E84E)]
    public string TutorialText { get; set; } = string.Empty;

    // Operation
    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEstosNombres_5C8530FB61)]
    public string UserBlacklist { get; set; } = string.Empty;

    // Startup
    [Category(Startup), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.NombreDeUsuarioDelRobot_A1223D5206)]
    public string Username { get; set; } = string.Empty;

    public bool IsSudo(string username)
    {
        var sudos = SudoList.Split([',', ' ', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return sudos.Contains(username, StringComparer.OrdinalIgnoreCase);
    }

    public override string ToString() => AppLocalization.Language == AppLanguage.Spanish ? "Configuración de integración de Twitch" : "Twitch Integration Settings";
}

public enum TwitchMessageDestination
{
    Disabled,

    Channel,

    Whisper,
}
