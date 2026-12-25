using System.ComponentModel;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

public class SeedCheckSettings
{
    private const string FeatureToggle = nameof(FeatureToggle);

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PermiteDevolverSoloElCuadro_5D073ED76D)]
    public SeedCheckResults ResultDisplayMode { get; set; }

    [Category(FeatureToggle), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstHabilitadaLasComprobaciones_9C0E85FE86)]
    public bool ShowAllZ3Results { get; set; }

    public override string ToString() => "Configuración de verificación de semillas";
}

public enum SeedCheckResults
{
    ClosestOnly,            // Only gets the first shiny

    FirstStarAndSquare,     // Gets the first star shiny and first square shiny

    FirstThree,             // Gets the first three frames
}
