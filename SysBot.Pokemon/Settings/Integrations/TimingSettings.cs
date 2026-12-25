using System.ComponentModel;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

public class TimingSettings
{
    private const string TimingsCategory = "Tiempos";

    private const string CloseGame = nameof(CloseGame);

    private const string Misc = nameof(Misc);

    private const string OpenGame = nameof(OpenGame);

    private const string Raid = nameof(Raid);

    [Category(TimingsCategory), TypeConverter(typeof(ExpandableObjectConverter))]
    public MiscellaneousSettingsCategory MiscellaneousSettings { get; set; } = new();

    [Category(TimingsCategory), TypeConverter(typeof(ExpandableObjectConverter))]
    public OpeningGameSettingsCategory OpeningGameSettings { get; set; } = new();

    [Category(TimingsCategory), TypeConverter(typeof(ExpandableObjectConverter))]
    public RaidSettingsCategory RaidSettings { get; set; } = new();

    [Category(TimingsCategory), TypeConverter(typeof(ExpandableObjectConverter))]
    public ClosingGameSettingsCategory ClosingGameSettings { get; set; } = new();

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ActivaEstoParaRechazarActualizaciones_9443CC77DF)]
    public bool AvoidSystemUpdate { get; set; } = true;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_4EA268AF2F)]
    public int ExtraReconnectDelay { get; set; }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RaidbotTiempoExtraEnMilisegundos_B8A60E4B18)]
    public int ExtraTimeAddFriend { get; set; }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_143F6E08C0)]
    public int ExtraTimeCloseGame { get; set; }

    // Miscellaneous settings.

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SwshSvTiempoExtraEn_5698ABA6DD)]
    public int ExtraTimeConnectOnline { get; set; }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RaidbotTiempoExtraEnMilisegundos_EACD6CCB54)]
    public int ExtraTimeDeleteFriend { get; set; }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RaidbotTiempoExtraEnMilisegundos_318A76B6F5)]
    public int ExtraTimeEndRaid { get; set; }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.BdspTiempoExtraEnMilisegundos_D1A6255FA6)]
    public int ExtraTimeJoinUnionRoom { get; set; } = 500;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.BdspTiempoExtraEnMilisegundos_732DB0030A)]
    public int ExtraTimeLeaveUnionRoom { get; set; } = 1000;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_AC49CD9EF5)]
    public int ExtraTimeLoadGame { get; set; } = 5000;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_DCD3BF6CAE)]
    public int ExtraTimeLoadOverworld { get; set; } = 3000;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SvTiempoExtraEnMilisegundos_6AF86815C8)]
    public int ExtraTimeLoadPortal { get; set; } = 1000;

    // Opening the game.

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ActivaEstoSiNecesitasSeleccionar_AF3E8F3E48)]
    public bool ProfileSelectionRequired { get; set; } = false;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_740411111A)]
    public int ExtraTimeLoadProfile { get; set; }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ActivaEstoParaAgregarUn_B58C8B6F38)]
    public bool CheckGameDelay { get; set; } = false;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraDeEsperaPara_BF2A05AE1E)]
    public int ExtraTimeCheckGame { get; set; } = 200;

    // Raid-specific timings.

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RaidbotTiempoExtraEnMilisegundos_1C4C71F253)]
    public int ExtraTimeLoadRaid { get; set; }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_890FC4CFFD)]
    public int ExtraTimeOpenBox { get; set; } = 1000;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoDeEsperaDespuDe_61045F95B0)]
    public int ExtraTimeOpenCodeEntry { get; set; } = 1000;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RaidbotTiempoExtraEnMilisegundos_7B963FD77C)]
    public int ExtraTimeOpenRaid { get; set; }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.BdspTiempoExtraEnMilisegundos_1CD95AF18F)]
    public int ExtraTimeOpenYMenu { get; set; } = 500;

    // Closing the game.

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_88E0EAD529)]
    public int ExtraTimeReturnHome { get; set; }

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoDeEsperaDespuDe_A2798D486F)]
    public int KeypressTime { get; set; } = 200;

        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeIntentosParaReconectar_0584B8EF77)]
    public int ReconnectAttempts { get; set; } = 30;
    public override string ToString() => "Configuración de Tiempos";
}

public class MiscellaneousSettingsCategory
{
    public override string ToString() => "Configuración Variada";

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ActivaEstoParaRechazarActualizaciones_9443CC77DF)]
    public bool AvoidSystemUpdate { get; set; }

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_4EA268AF2F)]
    public int ExtraReconnectDelay { get; set; }

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SwshSvPlzaTiempoExtra_8542F20328)]
    public int ExtraTimeConnectOnline { get; set; }

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.BdspTiempoExtraEnMilisegundos_D1A6255FA6)]
    public int ExtraTimeJoinUnionRoom { get; set; } = 500;

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.BdspTiempoExtraEnMilisegundos_732DB0030A)]
    public int ExtraTimeLeaveUnionRoom { get; set; } = 1000;

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SvTiempoExtraEnMilisegundos_6AF86815C8)]
    public int ExtraTimeLoadPortal { get; set; } = 1000;

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_890FC4CFFD)]
    public int ExtraTimeOpenBox { get; set; } = 1000;

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoDeEsperaDespuDe_61045F95B0)]
    public int ExtraTimeOpenCodeEntry { get; set; } = 1000;

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.BdspTiempoExtraEnMilisegundos_1CD95AF18F)]
    public int ExtraTimeOpenYMenu { get; set; } = 500;

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoDeEsperaDespuDe_A2798D486F)]
    public int KeypressTime { get; set; } = 200;

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeIntentosParaReconectar_0584B8EF77)]
    public int ReconnectAttempts { get; set; } = 30;
}

public class OpeningGameSettingsCategory
{
    public override string ToString() => "Apertura del Juego";

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_AC49CD9EF5)]
    public int ExtraTimeLoadGame { get; set; } = 5000;

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_DCD3BF6CAE)]
    public int ExtraTimeLoadOverworld { get; set; } = 3000;

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ActivaEstoSiNecesitasSeleccionar_AF3E8F3E48)]
    public bool ProfileSelectionRequired { get; set; } = true;

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_740411111A)]
    public int ExtraTimeLoadProfile { get; set; }

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ActivaEstoParaAgregarUn_B58C8B6F38)]
    public bool CheckGameDelay { get; set; } = false;

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraDeEsperaPara_BF2A05AE1E)]
    public int ExtraTimeCheckGame { get; set; } = 200;
}

public class RaidSettingsCategory
{
    public override string ToString() => "Tiempos Específicos de Incursiones";

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RaidbotTiempoExtraEnMilisegundos_B8A60E4B18)]
    public int ExtraTimeAddFriend { get; set; }

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RaidbotTiempoExtraEnMilisegundos_EACD6CCB54)]
    public int ExtraTimeDeleteFriend { get; set; }

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RaidbotTiempoExtraEnMilisegundos_318A76B6F5)]
    public int ExtraTimeEndRaid { get; set; }

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RaidbotTiempoExtraEnMilisegundos_1C4C71F253)]
    public int ExtraTimeLoadRaid { get; set; }

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RaidbotTiempoExtraEnMilisegundos_7B963FD77C)]
    public int ExtraTimeOpenRaid { get; set; }
}

public class ClosingGameSettingsCategory
{
    public override string ToString() => "Cierre del Juego";

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_143F6E08C0)]
    public int ExtraTimeCloseGame { get; set; }

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoExtraEnMilisegundosPara_88E0EAD529)]
    public int ExtraTimeReturnHome { get; set; }
}
