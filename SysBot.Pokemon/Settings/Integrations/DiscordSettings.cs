using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.Json.Serialization;
using static SysBot.Pokemon.TradeSettings;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

public class DiscordSettings
{
    private const string Bot = nameof(Bot);

    private const string Channels = nameof(Channels);

    private const string Operation = nameof(Operation);

    private const string Roles = nameof(Roles);

    private const string Servers = nameof(Servers);

    private const string Startup = nameof(Startup);

    private const string Users = nameof(Users);

    private const string Appearance = nameof(Appearance);

    private const string Emojis = nameof(Emojis);

    private const string Moderation = nameof(Moderation);

    public enum EmbedColorOption
    {
        Blue,

        Green,

        Red,

        Gold,

        Purple,

        Teal,

        Orange,

        Magenta,

        LightGrey,

        DarkGrey
    }

    public enum ThumbnailOption
    {
        Gengar,

        Pikachu,

        Umbreon,

        Sylveon,

        Charmander,

        Jigglypuff,

        Flareon,

        Custom
    }

    [Category(Bot), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Bot_6FF6863018), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AjustesPrincipalesDelBotDe_49AA8998E8)]
    [JsonIgnore]
    public BotSettingsCategory BotSettings => new(this);

    [Category(Roles), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Roles_FBE9356DB3), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AjustesDeRolesQueControlan_3786DA7DE3)]
    [JsonIgnore]
    public RoleSettingsCategory RoleSettings => new(this);

    [Category(Channels), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Canales_64AFEEAB08), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AjustesDeCanalesUsadosPor_9A6FBCB60C)]
    [JsonIgnore]
    public ChannelSettingsCategory ChannelSettings => new(this);

    [Category(Emojis), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Emojis_1EF0AA91B1), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AjustesDeEmojisUsadosPor_77B39F3C45)]
    [JsonIgnore]
    public EmojiSettingsCategory EmojiSettings => new(this);

    [Category(Moderation), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Moderacion_0F5C2895D4), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AjustesDeListasNegrasSudo_5773625E5F)]
    [JsonIgnore]
    public ModerationSettingsCategory ModerationSettings => new(this);

    [Browsable(false), Category(Bot), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TokenDeInicioDeSesi_324086AE3E)]
    public string Token { get; set; } = string.Empty;

    [Browsable(false), Category(Moderation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TextoAdicionalParaAgregarAl_C8CC65001D), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.TextoAdicionalDelEmbed_1E15E86AAB)]
    public string[] AdditionalEmbedText { get; set; } = [];

    [Browsable(false), Category(Moderation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DeshabilitarEstoEliminarLaCompatibilidad_8514125A77)]
    public bool AllowGlobalSudo { get; set; } = true;

    [Browsable(false), Category(Channels), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalesQueRegistrarMensajesEspeciales_D1C820CF4B), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalesDeAnuncios_3870EB72EA)]
    public RemoteControlAccessList AnnouncementChannels { get; set; } = new();

    [Browsable(false), Category(Channels), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalesDeRegistroDeAbusos_E6A8FB404E), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalesQueRegistrarLosMensajes_20B75D556B)]
    public RemoteControlAccessList AbuseLogChannels { get; set; } = new();

    [Browsable(false), Category(Channels), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.AjustesDeLosAnuncios_7C88B35B31)]
    public AnnouncementSettingsCategory AnnouncementSettings { get; set; } = new();

    [Browsable(false), Category(Bot), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IndicaElColorDelEstado_3C6A3EC4F6)]
    public bool BotColorStatusTradeOnly { get; set; } = true;

    [Browsable(false), Category(Bot), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EnviarUnEstadoEmbedPara_656E707209)]
    public bool BotEmbedStatus { get; set; } = true;

    [Browsable(false), Category(Bot), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguracionesRelacionadasConElEstado_5787309260)]
    public ChannelStatusSettings ChannelStatusConfig { get; set; } = new();

    [Browsable(false), Category(Bot), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TextoQueSeMostraraComo_45736CB203), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EstadoPersonalizadoDelBot_1D5FAC5B90)]
    public string BotGameStatus { get; set; } = "Trading Pokémon";

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.HabilitaDeshabilitaElSistemaDe_4298009F1D), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.SistemaDeXp_12236D13F8)]
    public bool EnableXPSystem { get; set; } = false;

    [Browsable(false), Category(Emojis), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisQueSeUsanEn_F37F5FCCA6), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.IconosDeMensajes_7F7D40D9A3)]
    public MessageIconSettings MessageIcons { get; set; } = new();

    private List<Badge> _customBadgeEmojis = GetDefaultBadgeEmojis();
    private List<LeagueEmoji> _leagueEmojis = GetDefaultLeagueEmojis();

    [Browsable(false), Category(Emojis), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ListaDeEmojisPersonalizadosPara_7C1A62BA48), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Insignias_794EFF993F)]
    public List<Badge> CustomBadgeEmojis
    {
        get
        {
            EnsureDefaultBadges(_customBadgeEmojis);
            return _customBadgeEmojis;
        }
        set
        {
            _customBadgeEmojis = value ?? [];
            EnsureDefaultBadges(_customBadgeEmojis);
        }
    }

    [Browsable(false), Category(Emojis), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ListaDeLigasDelPerfil_ACA3589B52), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Ligas_16444D63C5)]
    public List<LeagueEmoji> LeagueEmojis
    {
        get
        {
            EnsureDefaultLeagues(_leagueEmojis);
            return _leagueEmojis;
        }
        set
        {
            _leagueEmojis = value ?? [];
            EnsureDefaultLeagues(_leagueEmojis);
        }
    }

    private static List<Badge> GetDefaultBadgeEmojis() =>
    [
        new(1, "🏅"),
        new(50, "🎖️"),
        new(100, "🥉"),
        new(150, "🥈"),
        new(200, "🥇"),
        new(250, "🏆"),
        new(300, "👑"),
        new(350, "💎"),
        new(400, "🔥"),
        new(450, "🌟"),
        new(500, "💠"),
        new(550, "🔶"),
        new(600, "🛡️"),
        new(650, "🪙"),
        new(700, "⚔️"),
    ];

    private static void EnsureDefaultBadges(List<Badge> badges)
    {
        foreach (var defaultBadge in GetDefaultBadgeEmojis())
        {
            if (badges.All(b => b.TradeCount != defaultBadge.TradeCount))
                badges.Add(defaultBadge);
        }

        badges.Sort((left, right) => left.TradeCount.CompareTo(right.TradeCount));
    }

    private static List<LeagueEmoji> GetDefaultLeagueEmojis() =>
    [
        new("Bronze", 1, "🥉"),
        new("Silver", 5, "🥈"),
        new("Gold", 10, "🛡️"),
        new("Pearl", 20, "🔮"),
        new("Ruby", 35, "♦️"),
        new("Diamond", 50, "💎"),
        new("Master", 75, "🏆"),
    ];

    private static void EnsureDefaultLeagues(List<LeagueEmoji> leagues)
    {
        foreach (var defaultLeague in GetDefaultLeagueEmojis())
        {
            if (leagues.All(l => !string.Equals(l.Key, defaultLeague.Key, StringComparison.OrdinalIgnoreCase)))
                leagues.Add(defaultLeague);
        }

        foreach (var league in leagues)
        {
            if (league.RequiredLevel <= 0)
                league.RequiredLevel = GetDefaultLeagueEmojis().FirstOrDefault(l => string.Equals(l.Key, league.Key, StringComparison.OrdinalIgnoreCase))?.RequiredLevel ?? 1;
            if (string.IsNullOrWhiteSpace(league.Emoji))
                league.Emoji = GetDefaultLeagueEmojis().FirstOrDefault(l => string.Equals(l.Key, league.Key, StringComparison.OrdinalIgnoreCase))?.Emoji ?? "🏆";
        }

        leagues.Sort((left, right) =>
        {
            var order = GetLeagueProgressionOrder(left.Key).CompareTo(GetLeagueProgressionOrder(right.Key));
            return order != 0 ? order : left.RequiredLevel.CompareTo(right.RequiredLevel);
        });
    }

    private static int GetLeagueProgressionOrder(string? key)
    {
        var value = key?.Trim() ?? string.Empty;
        if (value.Contains("bronze", StringComparison.OrdinalIgnoreCase) || value.Contains("bronce", StringComparison.OrdinalIgnoreCase))
            return 0;
        if (value.Contains("silver", StringComparison.OrdinalIgnoreCase) || value.Contains("plata", StringComparison.OrdinalIgnoreCase))
            return 1;
        if (value.Contains("gold", StringComparison.OrdinalIgnoreCase) || value.Contains("oro", StringComparison.OrdinalIgnoreCase))
            return 2;
        if (value.Contains("pearl", StringComparison.OrdinalIgnoreCase) || value.Contains("perla", StringComparison.OrdinalIgnoreCase))
            return 3;
        if (value.Contains("ruby", StringComparison.OrdinalIgnoreCase) || value.Contains("rubi", StringComparison.OrdinalIgnoreCase))
            return 4;
        if (value.Contains("diamond", StringComparison.OrdinalIgnoreCase) || value.Contains("diamante", StringComparison.OrdinalIgnoreCase))
            return 5;
        if (value.Contains("master", StringComparison.OrdinalIgnoreCase))
            return 6;
        return 99;
    }

    [Browsable(false), Category(Bot), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AgregaraUnEmojiOnlineOffline_31202DC9A2), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EstadoDelCanal_A8D08909FA)]
    public bool ChannelStatus { get; set; } = true;

    [Browsable(false), Category(Channels), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosCanalesConEstosId_FC315B044F)]
    public RemoteControlAccessList ChannelWhitelist { get; set; } = new();

    [Browsable(false), Category(Bot), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PrefijoDeComandoDelBot_39E93D3D1B)]
    public string CommandPrefix { get; set; } = "$";

    [Browsable(false), Category(Bot), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstaEnTruePermite_D14EC4A56F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.PermitirCualquierPrefijo_39444A6F92)]
    public bool AllowAnyPrefix { get; set; } = false;

    [Category(Bot), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdOpcionalDelServidorPara_19C1FE5B5C), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ServidorDeComandosSlash_2534856D9F)]
    public string SlashCommandGuildId { get; set; } = string.Empty;

    [Category(Bot), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PermiteComandosConUnaMenci_15B36BEEA7), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.PermitirPrefijoDeMenci_15F54C74A1)]
    public bool AllowMentionPrefix { get; set; } = false;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ElBotPuedeResponderCon_172D6C303E)]
    public bool ConvertPKMReplyAnyChannel { get; set; } = false;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ElBotEscuchaLosMensajes_2D3868A561)]
    public bool ConvertPKMToShowdownSet { get; set; } = true;

    [Browsable(false), Category(Channels), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdDeUsuarioDeCanal_BF649286CF), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ReenviarDms_9EA3C4D97D)]
    public string UserDMsToBotForwarder { get; set; } = string.Empty;

    [Browsable(false), Category(Moderation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdDeUsuarioDeDiscord_783571F4E0), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ListaDeSudosGlobales_DBC225D945)]
    public RemoteControlAccessList GlobalSudoList { get; set; } = new();

    [Browsable(false), Category(Moderation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MensajePersonalizadoConElQue_8640091828)]
    public string HelloResponse { get; set; } = "Hi {0}!";

    [Browsable(false), Category(Channels), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdDeCanalQueHar_077CED6F7A), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalesDeRegistros_4518CFDC43)]
    public RemoteControlAccessList LoggingChannels { get; set; } = new();

    [Category(Operation), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.OpcionesExtrasSobreElStream_42FF0AC728), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.OpcionesDelStream_541ACE95EE)]
    public StreamOptions Stream { get; set; } = new();

    [Category(Operation), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguracionDeDonaciones_5A9F78C473), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.OpcionesDeDonacion_2C3733D9BD)]
    public DonationOptions Donation { get; set; } = new();

    [Browsable(false), Category(Moderation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ListaDeDulosQueNo_C336714865)]
    public string ModuleBlacklist { get; set; } = string.Empty;

    [Browsable(false), Category(Emojis), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiPersonalizadoParaUsarCuando_238F94FE03)]
    public string OfflineEmoji { get; set; } = "❌";

    [Browsable(false), Category(Emojis), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiPersonalizadoParaUsarCuando_1515567A0C)]
    public string OnlineEmoji { get; set; } = "✅";

    [Browsable(false), Category(Moderation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RespondeLosUsuariosSiNo_74E813A242)]
    public bool ReplyCannotUseCommandInChannel { get; set; } = true;

    [Browsable(false), Category(Moderation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EnviarUnaRespuestaAleatoriaUn_B015213B21)]
    public bool ReplyToThanks { get; set; } = false;

    [Browsable(false), Category(Moderation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DevuelveAlUsuarioLosArchivos_6FD4CA7DE9)]
    public bool ReturnPKMs { get; set; } = true;

    [Browsable(false), Category(Moderation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstaHabilitadoElBot_2C0AC02FA7), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EliminacionDeMensajes_F1224F1C92)]
    public bool MessageDeletionEnabled { get; set; } = true;

    [Browsable(false), Category(Moderation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.NumeroDeSegundosEsperarAntes_A492D10185), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.RetrasoParaEliminarMensajes_38D7F4FD7C)]
    public int ErrorMessageDeleteDelaySeconds { get; set; } = 10;

    [Browsable(false), Category(Moderation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstaHabilitadoLosMensajes_DF760BBA75), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EliminarComandosDeUsuario_CE1BBD04B5)]
    public bool DeleteUserCommandMessages { get; set; } = true;

    [Browsable(false), Category(Roles), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_101D734256)]
    public RemoteControlAccessList RoleCanClone { get; set; } = new() { AllowIfEmpty = true };

    [Browsable(false), Category(Roles), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEstaFunci_0783BE30A1)]
    public RemoteControlAccessList RoleCanDump { get; set; } = new() { AllowIfEmpty = true };

    [Browsable(false), Category(Roles), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_5AF45DECD5)]
    public RemoteControlAccessList RoleCanFixOT { get; set; } = new() { AllowIfEmpty = true };

    [Browsable(false), Category(Roles), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_C5EF41D906)]
    public RemoteControlAccessList RoleCanSeedCheckorSpecialRequest { get; set; } = new() { AllowIfEmpty = true };

    [Browsable(false), Category(Roles), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_36ABE71641)]
    public RemoteControlAccessList RoleCanTrade { get; set; } = new() { AllowIfEmpty = true };

    [Browsable(false), Category(Roles), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_A5CBAE53E3)]
    public RemoteControlAccessList RoleCanTradePlus { get; set; } = new() { AllowIfEmpty = true };

    [Browsable(false), Category(Roles), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_13F89D8651)]
    public RemoteControlAccessList RoleFavored { get; set; } = new() { AllowIfEmpty = false };

    // Whitelists
    [Browsable(false), Category(Roles), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_F02E018A6A)]
    public RemoteControlAccessList RoleRemoteControl { get; set; } = new() { AllowIfEmpty = false };

    [Browsable(false), Category(Roles), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_AF46D88E56)]
    public RemoteControlAccessList RoleSudo { get; set; } = new() { AllowIfEmpty = false };

    // Operation
    [Browsable(false), Category(Moderation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosServidoresConEstosId_DD3AF777DB)]
    public RemoteControlAccessList ServerBlacklist { get; set; } = new() { AllowIfEmpty = false };

    [Browsable(false), Category(Channels), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalesDeRegistroQueRegistrar_D8147B28A4)]
    public RemoteControlAccessList TradeStartingChannels { get; set; } = new();

    [Browsable(false), Category(Channels), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalQueRegistraraInformacionDetallada_B71D7EB5BF), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalDeLogCompletoDe_F0E753F0CD)]
    public RemoteControlAccessList FullTradeErrorLogChannels { get; set; } = new();

    // Startup
    [Browsable(false), Category(Moderation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEstosId_377B1E3046)]
    public RemoteControlAccessList UserBlacklist { get; set; } = new();

    public override string ToString() => "Configuración de integración de Discord";

    public sealed class BotSettingsCategory(DiscordSettings settings)
    {
        public override string ToString() => "Ajustes del bot";

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TokenDeInicioDeSesi_324086AE3E)]
        public string Token
        {
            get => settings.Token;
            set => settings.Token = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PrefijoDeComandoDelBot_39E93D3D1B)]
        public string CommandPrefix
        {
            get => settings.CommandPrefix;
            set => settings.CommandPrefix = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstaEnTruePermite_D14EC4A56F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.PermitirCualquierPrefijo_39444A6F92)]
        public bool AllowAnyPrefix
        {
            get => settings.AllowAnyPrefix;
            set => settings.AllowAnyPrefix = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TextoQueSeMostraraComo_45736CB203), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EstadoPersonalizadoDelBot_1D5FAC5B90)]
        public string BotGameStatus
        {
            get => settings.BotGameStatus;
            set => settings.BotGameStatus = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EnviarUnEstadoEmbedPara_656E707209)]
        public bool BotEmbedStatus
        {
            get => settings.BotEmbedStatus;
            set => settings.BotEmbedStatus = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IndicaElColorDelEstado_3C6A3EC4F6)]
        public bool BotColorStatusTradeOnly
        {
            get => settings.BotColorStatusTradeOnly;
            set => settings.BotColorStatusTradeOnly = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AgregaraUnEmojiOnlineOffline_31202DC9A2), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EstadoDelCanal_A8D08909FA)]
        public bool ChannelStatus
        {
            get => settings.ChannelStatus;
            set => settings.ChannelStatus = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguracionesRelacionadasConElEstado_5787309260)]
        public ChannelStatusSettings ChannelStatusConfig
        {
            get => settings.ChannelStatusConfig;
            set => settings.ChannelStatusConfig = value;
        }

    }

    public sealed class RoleSettingsCategory(DiscordSettings settings)
    {
        public override string ToString() => "Ajustes de roles";

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_101D734256)]
        public RemoteControlAccessList RoleCanClone
        {
            get => settings.RoleCanClone;
            set => settings.RoleCanClone = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEstaFunci_0783BE30A1)]
        public RemoteControlAccessList RoleCanDump
        {
            get => settings.RoleCanDump;
            set => settings.RoleCanDump = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_5AF45DECD5)]
        public RemoteControlAccessList RoleCanFixOT
        {
            get => settings.RoleCanFixOT;
            set => settings.RoleCanFixOT = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_C5EF41D906)]
        public RemoteControlAccessList RoleCanSeedCheckorSpecialRequest
        {
            get => settings.RoleCanSeedCheckorSpecialRequest;
            set => settings.RoleCanSeedCheckorSpecialRequest = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_36ABE71641)]
        public RemoteControlAccessList RoleCanTrade
        {
            get => settings.RoleCanTrade;
            set => settings.RoleCanTrade = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_A5CBAE53E3)]
        public RemoteControlAccessList RoleCanTradePlus
        {
            get => settings.RoleCanTradePlus;
            set => settings.RoleCanTradePlus = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_13F89D8651)]
        public RemoteControlAccessList RoleFavored
        {
            get => settings.RoleFavored;
            set => settings.RoleFavored = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_F02E018A6A)]
        public RemoteControlAccessList RoleRemoteControl
        {
            get => settings.RoleRemoteControl;
            set => settings.RoleRemoteControl = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEsteRol_AF46D88E56)]
        public RemoteControlAccessList RoleSudo
        {
            get => settings.RoleSudo;
            set => settings.RoleSudo = value;
        }
    }

    public sealed class ChannelSettingsCategory(DiscordSettings settings)
    {
        public override string ToString() => "Ajustes de canales";

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalesQueRegistrarMensajesEspeciales_D1C820CF4B), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalesDeAnuncios_3870EB72EA)]
        public RemoteControlAccessList AnnouncementChannels
        {
            get => settings.AnnouncementChannels;
            set => settings.AnnouncementChannels = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalesDeRegistroDeAbusos_E6A8FB404E), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalesQueRegistrarLosMensajes_20B75D556B)]
        public RemoteControlAccessList AbuseLogChannels
        {
            get => settings.AbuseLogChannels;
            set => settings.AbuseLogChannels = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.AjustesDeLosAnuncios_7C88B35B31)]
        public AnnouncementSettingsCategory AnnouncementSettings
        {
            get => settings.AnnouncementSettings;
            set => settings.AnnouncementSettings = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosCanalesConEstosId_FC315B044F)]
        public RemoteControlAccessList ChannelWhitelist
        {
            get => settings.ChannelWhitelist;
            set => settings.ChannelWhitelist = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdDeUsuarioDeCanal_BF649286CF), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ReenviarDms_9EA3C4D97D)]
        public string UserDMsToBotForwarder
        {
            get => settings.UserDMsToBotForwarder;
            set => settings.UserDMsToBotForwarder = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdDeCanalQueHar_077CED6F7A), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalesDeRegistros_4518CFDC43)]
        public RemoteControlAccessList LoggingChannels
        {
            get => settings.LoggingChannels;
            set => settings.LoggingChannels = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalesDeRegistroQueRegistrar_D8147B28A4)]
        public RemoteControlAccessList TradeStartingChannels
        {
            get => settings.TradeStartingChannels;
            set => settings.TradeStartingChannels = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalQueRegistraraInformacionDetallada_B71D7EB5BF), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.CanalDeLogCompletoDe_F0E753F0CD)]
        public RemoteControlAccessList FullTradeErrorLogChannels
        {
            get => settings.FullTradeErrorLogChannels;
            set => settings.FullTradeErrorLogChannels = value;
        }
    }

    public sealed class EmojiSettingsCategory(DiscordSettings settings)
    {
        public override string ToString() => "Ajustes de emojis";

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisQueSeUsanEn_F37F5FCCA6), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.IconosDeMensajes_7F7D40D9A3)]
        public MessageIconSettings MessageIcons
        {
            get => settings.MessageIcons;
            set => settings.MessageIcons = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ListaDeEmojisPersonalizadosPara_7C1A62BA48), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Insignias_794EFF993F)]
        public List<Badge> CustomBadgeEmojis
        {
            get => settings.CustomBadgeEmojis;
            set => settings.CustomBadgeEmojis = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ListaDeLigasDelPerfil_ACA3589B52), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Ligas_16444D63C5)]
        public List<LeagueEmoji> LeagueEmojis
        {
            get => settings.LeagueEmojis;
            set => settings.LeagueEmojis = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiPersonalizadoParaUsarCuando_238F94FE03)]
        public string OfflineEmoji
        {
            get => settings.OfflineEmoji;
            set => settings.OfflineEmoji = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiPersonalizadoParaUsarCuando_1515567A0C)]
        public string OnlineEmoji
        {
            get => settings.OnlineEmoji;
            set => settings.OnlineEmoji = value;
        }
    }

    public sealed class ModerationSettingsCategory(DiscordSettings settings)
    {
        public override string ToString() => "Ajustes de moderacion";

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosServidoresConEstosId_DD3AF777DB)]
        public RemoteControlAccessList ServerBlacklist
        {
            get => settings.ServerBlacklist;
            set => settings.ServerBlacklist = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LosUsuariosConEstosId_377B1E3046)]
        public RemoteControlAccessList UserBlacklist
        {
            get => settings.UserBlacklist;
            set => settings.UserBlacklist = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ListaDeDulosQueNo_C336714865)]
        public string ModuleBlacklist
        {
            get => settings.ModuleBlacklist;
            set => settings.ModuleBlacklist = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DeshabilitarEstoEliminarLaCompatibilidad_8514125A77)]
        public bool AllowGlobalSudo
        {
            get => settings.AllowGlobalSudo;
            set => settings.AllowGlobalSudo = value;
        }

        [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdDeUsuarioDeDiscord_783571F4E0), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ListaDeSudosGlobales_DBC225D945)]
        public RemoteControlAccessList GlobalSudoList
        {
            get => settings.GlobalSudoList;
            set => settings.GlobalSudoList = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TextoAdicionalParaAgregarAl_C8CC65001D), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.TextoAdicionalDelEmbed_1E15E86AAB)]
        public string[] AdditionalEmbedText
        {
            get => settings.AdditionalEmbedText;
            set => settings.AdditionalEmbedText = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MensajePersonalizadoConElQue_8640091828)]
        public string HelloResponse
        {
            get => settings.HelloResponse;
            set => settings.HelloResponse = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RespondeLosUsuariosSiNo_74E813A242)]
        public bool ReplyCannotUseCommandInChannel
        {
            get => settings.ReplyCannotUseCommandInChannel;
            set => settings.ReplyCannotUseCommandInChannel = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EnviarUnaRespuestaAleatoriaUn_B015213B21)]
        public bool ReplyToThanks
        {
            get => settings.ReplyToThanks;
            set => settings.ReplyToThanks = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DevuelveAlUsuarioLosArchivos_6FD4CA7DE9)]
        public bool ReturnPKMs
        {
            get => settings.ReturnPKMs;
            set => settings.ReturnPKMs = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstaHabilitadoElBot_2C0AC02FA7), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EliminacionDeMensajes_F1224F1C92)]
        public bool MessageDeletionEnabled
        {
            get => settings.MessageDeletionEnabled;
            set => settings.MessageDeletionEnabled = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.NumeroDeSegundosEsperarAntes_A492D10185), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.RetrasoParaEliminarMensajes_38D7F4FD7C)]
        public int ErrorMessageDeleteDelaySeconds
        {
            get => settings.ErrorMessageDeleteDelaySeconds;
            set => settings.ErrorMessageDeleteDelaySeconds = value;
        }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstaHabilitadoLosMensajes_DF760BBA75), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EliminarComandosDeUsuario_CE1BBD04B5)]
        public bool DeleteUserCommandMessages
        {
            get => settings.DeleteUserCommandMessages;
            set => settings.DeleteUserCommandMessages = value;
        }
    }

    public class ChannelStatusSettings
    {
        public override string ToString() => "Configuraciones relacionadas con el estado del canal.";

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AdeEmojiOnlineOfflineAl_83CC98F6D7), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ActivarElEstadoDelCanal_BD94ED68C7)]
        public bool EnableChannelStatus { get; set; } = false;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiPersonalizadoParaUsarCuando_8636E66D02)]
        public string OnlineEmoji { get; set; } = "✅";

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiPersonalizadoParaUsarCuando_A27CF4D9BD)]
        public string OfflineEmoji { get; set; } = "❌";
    }

    public class MessageIconSettings
    {
        public const string DefaultWarning = "⚠️";
        public const string DefaultSuccess = "✅";
        public const string DefaultError = "❌";
        public const string DefaultDirectMessage = "📩";
        public const string DefaultWaiting = "⌛";

        public override string ToString() => "Iconos de mensajes";

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiUsadoParaAvisosAdvertencias_2A90BD2F24)]
        public string Warning { get; set; } = DefaultWarning;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiUsadoParaAccionesExitosas_783B686365)]
        public string Success { get; set; } = DefaultSuccess;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiUsadoParaErroresAcciones_4A0241C055)]
        public string Error { get; set; } = DefaultError;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiUsadoCuandoSeEnvia_14A5AF67D4)]
        public string DirectMessage { get; set; } = DefaultDirectMessage;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiUsadoParaEsperasExpiraciones_5A00E1B4D0)]
        public string Waiting { get; set; } = DefaultWaiting;

        [JsonIgnore, Browsable(false)]
        public string WarningOrDefault => GetOrDefault(Warning, DefaultWarning);

        [JsonIgnore, Browsable(false)]
        public string SuccessOrDefault => GetOrDefault(Success, DefaultSuccess);

        [JsonIgnore, Browsable(false)]
        public string ErrorOrDefault => GetOrDefault(Error, DefaultError);

        [JsonIgnore, Browsable(false)]
        public string DirectMessageOrDefault => GetOrDefault(DirectMessage, DefaultDirectMessage);

        [JsonIgnore, Browsable(false)]
        public string WaitingOrDefault => GetOrDefault(Waiting, DefaultWaiting);

        private static string GetOrDefault(string? value, string fallback) =>
            string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }

    public class StreamOptions
    {
        public override string ToString() => "(Collection)";

        [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EnlaceDeTransmision_E2F5003668), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.LinkAlStream_575F80000C)]
        public string StreamLink { get; set; } = string.Empty;

        [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.OpcionDeIconoParaLa_FA28BA2929), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.IconoDeLaPlataformaDe_4905F4D1E9)]
        public StreamIconOption StreamIcon { get; set; } = StreamIconOption.Twitch;

        public static readonly Dictionary<StreamIconOption, string> StreamIconUrls = new()
        {
            { StreamIconOption.Twitch, "https://i.imgur.com/zD95Rzy.png" },
            { StreamIconOption.Youtube, "https://i.imgur.com/VzFGPdo.png" },
            { StreamIconOption.Facebook, "https://i.imgur.com/YYkD2fe.png" },
            { StreamIconOption.Kick, "https://i.imgur.com/HH8AAJY.jpg" },
            { StreamIconOption.TikTok, "https://i.imgur.com/Jm89lHP.png" },
        };
    }

    public class DonationOptions
    {
        public override string ToString() => "(Collection)";

        [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EnlaceDeDonacion_5608239CEC), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.LinkParaDonaciones_3315615082)]
        public string DonationLink { get; set; } = string.Empty;

        [Category(Operation), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguracionDeLaBarraDe_8B59BCEB34), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguracionExtra_0C211C6BBF)]
        public ProgressBarSettings ProgressBar { get; set; } = new();

        public class ProgressBarSettings
        {
            public override string ToString() => "(Configuracion de Barra de Donaciones)";

            [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ActivaDesactivaLaBarraDe_5E3EC01B9E), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarBarraDeProgreso_F12FE1B54E)]
            public bool ShowProgressBar { get; set; } = false;

            [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MetaDeDonacion_43B18B885B), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MetaDeDonaciones_363EF2E52A)]
            public string DonationGoal { get; set; } = string.Empty;

            [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DonacionesActuales_F9A09933CB), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.DonacionesActuales_E03279A891)]
            public string DonationCurrent { get; set; } = string.Empty;
        }
    }

    [Category(Operation), TypeConverter(typeof(CategoryConverter<AnnouncementSettingsCategory>))]
    public class AnnouncementSettingsCategory
    {
        public EmbedColorOption AnnouncementEmbedColor { get; set; } = EmbedColorOption.Purple;

        [Category("Embed Settings"), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.OpciDeMiniaturaParaAnuncios_C0C1FA4E5C)]
        public ThumbnailOption AnnouncementThumbnailOption { get; set; } = ThumbnailOption.Gengar;

        [Category("Embed Settings"), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.UrlEnMiniaturaPersonalizadaPara_09E6AA7593)]
        public string CustomAnnouncementThumbnailUrl { get; set; } = string.Empty;

        [Category("Embed Settings"), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.HabiliteLaSelecciAleatoriaDe_DE8E1F195A)]
        public bool RandomAnnouncementColor { get; set; } = false;

        [Category("Embed Settings"), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.HabiliteLaSelecciAleatoriaDe_A26018A107)]
        public bool RandomAnnouncementThumbnail { get; set; } = false;

        public override string ToString() => "Configuración de anuncios";
    }
}

public enum StreamIconOption
{
    Twitch,
    Youtube,
    Facebook,
    Kick,
    TikTok,
}

public class Badge(int tradeCount, string emoji)
{
    public int TradeCount { get; } = tradeCount;
    public string Emoji { get; set; } = emoji;

    public override string ToString() => Emoji;
}

public class LeagueEmoji
{
    public LeagueEmoji() { }

    public LeagueEmoji(string key, int requiredLevel, string emoji)
    {
        Key = key;
        RequiredLevel = requiredLevel;
        Emoji = emoji;
    }

    public string Key { get; set; } = string.Empty;
    public int RequiredLevel { get; set; }
    public string Emoji { get; set; } = string.Empty;

    public override string ToString() => $"{Emoji} {Key} (Level {RequiredLevel}+)";
}
