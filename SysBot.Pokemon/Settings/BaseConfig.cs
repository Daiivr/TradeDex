using System.ComponentModel;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

/// <summary>
/// Console agnostic settings
/// </summary>
public abstract class BaseConfig
{
    protected const string FeatureToggle = nameof(FeatureToggle);

    protected const string Operation = nameof(Operation);

    [Browsable(false)]
    private const string Debug = nameof(Debug);

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstHabilitadoElBot_FE60AFADE2), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ModoAntiSuspenso_9183D691B2)]
    public bool AntiIdle { get; set; } = true;
    [Category(Operation)]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public FolderSettings Folder { get; set; } = new();
    [Category(Operation)]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public LegalitySettings Legality { get; set; } = new();

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.HabilitaRegistrosDeTextoReinicie_78BB25A32E), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.HabilitarRegistros_6043D447FB)]
    public bool LoggingEnabled { get; set; } = true;

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroXimoDeArchivosDe_383C3F34B0), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MaximoDeArchivosDeRegistro_8C7F97EACF)]
    public int MaxArchiveFiles { get; set; } = 10;

    public abstract bool Shuffled { get; }

    [Browsable(false)]
    [Category(Debug), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.OmiteLaCreaciDeBots_A238B7B874)]
    public bool SkipConsoleBotCreation { get; set; }

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstHabilitadoElBot_C02E201DFA), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.UsarTeclado_0FE0F67EBF)]
    public bool UseKeyboard { get; set; } = true;
}
