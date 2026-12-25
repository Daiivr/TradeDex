using System.ComponentModel;
using System.IO;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

public class FolderSettings : IDumper
{
    private const string FeatureToggle = nameof(FeatureToggle);

    private const string Files = nameof(Files);

    [Category(Files), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CarpetaDeOrigenDesdeDonde_96EE19B2D7), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.CarpetaDeDistribuci_29011333EE)]
    public string DistributeFolder { get; set; } = string.Empty;

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstHabilitadoVuelcaTodos_1FC2A9474E), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.HabilitarElVolcadoDeArchivos_99B99CA6A8)]
    public bool Dump { get; set; }

    [Category(Files), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CarpetaDeDestinoDondeSe_57B474B861), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.CarpetaDeVolcadoDump_D6388FBBE8)]
    public string DumpFolder { get; set; } = string.Empty;

    [Category(Files), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DirectorioDondeSeEncuentranTus_3D8FF7767D), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.CarpetaHomeReady_5B58966BCC)]
    public string HOMEReadyPKMFolder { get; set; } = string.Empty;

    [Category(Files), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PathToYourEventsFolder_F499529BE3), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EventsFolder_3CF7620819)]
    public string EventsFolder { get; set; } = string.Empty;

    [Category(Files), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PathToYourBattlereadyFolder_E5E5EF9737), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.BattleReadyFolder_3312D508FF)]
    public string BattleReadyPKMFolder { get; set; } = string.Empty;

    [Category(Files), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DirectorioDondeSeEncuentraTu_C360965C11), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.CarpetaDePkhex_92EA9EC3D7)]
    public string PKHeXDirectory { get; set; } = string.Empty;

    [Category(Files), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DirectorioDondeSeEncuentraSwitch_60A11131BB), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.UbicacionDeSwitchRemoteFor_1B08DF2B46)]
    public string SwitchRemoteForPC { get; set; } = string.Empty;

    public void CreateDefaults(string path)
    {
        var dump = Path.Combine(path, "dump");
        Directory.CreateDirectory(dump);
        DumpFolder = dump;
        Dump = true;

        var distribute = Path.Combine(path, "distribute");
        Directory.CreateDirectory(distribute);
        DistributeFolder = distribute;
    }

    public override string ToString() => "Configuración de carpeta/dump";
}
