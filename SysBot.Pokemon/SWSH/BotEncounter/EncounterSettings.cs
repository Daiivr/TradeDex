using SysBot.Base;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

public class EncounterSettings : IBotStateSettings, ICountSettings
{
    private const string Counts = nameof(Counts);

    private const string Encounter = nameof(Encounter);

    private const string Settings = nameof(Settings);

    private int _completedEggs;

    private int _completedFossils;

    private int _completedLegend;

    private int _completedWild;

    [Category(Counts), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.HuevosRecuperados_8A8AFE2A10)]
    public int CompletedEggs
    {
        get => _completedEggs;
        set => _completedEggs = value;
    }

    [Category(Counts), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PokMonSalvajesEncontrados_2D01309EBD)]
    public int CompletedEncounters
    {
        get => _completedWild;
        set => _completedWild = value;
    }

    [Category(Counts), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PokMonSilesRevividos_C7F9435868)]
    public int CompletedFossils
    {
        get => _completedFossils;
        set => _completedFossils = value;
    }

    [Category(Counts), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PokMonLegendariosEncontrados_48B40FC287)]
    public int CompletedLegends
    {
        get => _completedLegend;
        set => _completedLegend = value;
    }

    [Category(Encounter), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstHabilitadoElBot_6311477F98)]
    public ContinueAfterMatch ContinueAfterMatch { get; set; } = ContinueAfterMatch.StopExit;

    [Category(Counts), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstHabilitadoLosRecuentos_92C9C215D1)]
    public bool EmitCountsOnStatusCheck { get; set; }

    [Category(Encounter), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ElTodoUtilizadoPorLos_B7B8C0BFE9)]
    public EncounterMode EncounteringType { get; set; } = EncounterMode.VerticalLine;
    [Category(Settings)]
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public FossilSettings Fossil { get; set; } = new();

    [Category(Encounter), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstHabilitadoLaPantalla_18C39C75C0)]
    public bool ScreenOff { get; set; }

    public int AddCompletedEggs() => Interlocked.Increment(ref _completedEggs);

    public int AddCompletedEncounters() => Interlocked.Increment(ref _completedWild);

    public int AddCompletedFossils() => Interlocked.Increment(ref _completedFossils);

    public int AddCompletedLegends() => Interlocked.Increment(ref _completedLegend);

    public IEnumerable<string> GetNonZeroCounts()
    {
        if (!EmitCountsOnStatusCheck)
            yield break;
        if (CompletedEncounters != 0)
            yield return $"Encuentros salvajes: {CompletedEncounters}";
        if (CompletedLegends != 0)
            yield return $"Encuentros legendarios: {CompletedLegends}";
        if (CompletedEggs != 0)
            yield return $"Huevos recibidos: {CompletedEggs}";
        if (CompletedFossils != 0)
            yield return $"Fósiles completados: {CompletedFossils}";
    }

    public override string ToString() => "Configuración SWSH del robot de encuentro";
}
