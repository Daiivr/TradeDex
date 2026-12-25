using System.ComponentModel;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

public class FossilSettings
{
    private const string Counts = nameof(Counts);

    private const string Fossil = nameof(Fossil);

    /// <summary>
    /// Toggle for injecting fossil pieces.
    /// </summary>
    [Category(Fossil), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AlternarParaInyectarPiezasSiles_1628A367FF)]
    public bool InjectWhenEmpty { get; set; }

    [Category(Fossil), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EspeciesDePokMonSiles_FA2ED024A5)]
    public FossilSpecies Species { get; set; } = FossilSpecies.Dracozolt;

    public override string ToString() => "Configuración del Bot fósil";
}
