using System;
using System.Collections.Generic;
using System.Linq;

namespace SysBot.Pokemon.Helpers;

public enum PortalTradePermission { Trade, TradePlus, Clone, FixOT }

public sealed record PortalTradeOption(string Id, PokeRoutineType Routine, PokeTradeType TradeType, PortalTradePermission Permission,
    bool RequiresSet, bool Mystery = false, bool Egg = false)
{
    public bool Batch => TradeType == PokeTradeType.Batch;
}

public static class PortalTradeOptions
{
    private static readonly PortalTradeOption[] Options =
    [
        new("specific", PokeRoutineType.LinkTrade, PokeTradeType.Specific, PortalTradePermission.Trade, true),
        new("mystery", PokeRoutineType.LinkTrade, PokeTradeType.Specific, PortalTradePermission.Trade, false, true),
        new("mysteryEgg", PokeRoutineType.LinkTrade, PokeTradeType.Specific, PortalTradePermission.Trade, false, true, true),
        new("clone", PokeRoutineType.Clone, PokeTradeType.Clone, PortalTradePermission.Clone, false),
        new("fixOt", PokeRoutineType.FixOT, PokeTradeType.FixOT, PortalTradePermission.FixOT, false),
        new("batch", PokeRoutineType.Batch, PokeTradeType.Batch, PortalTradePermission.TradePlus, true),
    ];

    public static PortalTradeOption? Find(string? id) =>
        Options.FirstOrDefault(option => option.Id.Equals(id, StringComparison.Ordinal));

    public static bool SupportsMode(PortalTradeOption option, ProgramMode mode) => option.Id switch
    {
        "specific" or "clone" => mode is ProgramMode.SWSH or ProgramMode.BDSP or ProgramMode.LA or ProgramMode.SV or ProgramMode.LGPE or ProgramMode.PLZA,
        "mystery" or "batch" => mode is ProgramMode.SWSH or ProgramMode.BDSP or ProgramMode.LA or ProgramMode.SV or ProgramMode.PLZA,
        "mysteryEgg" => mode is ProgramMode.SWSH or ProgramMode.BDSP or ProgramMode.SV,
        // The current LGPE and PLZA routines do not implement FixOT's special trade handler.
        "fixOt" => mode is ProgramMode.SWSH or ProgramMode.BDSP or ProgramMode.LA or ProgramMode.SV,
        _ => false
    };

    public static bool IsEnabled(PortalTradeOption option, ProgramMode mode, TradeSettings.TradeSettingsCategory config) =>
        SupportsMode(option, mode) && (!option.Batch || (config.AllowBatchTrades && MaxWebBatch(config) >= 2));

    public static IReadOnlyList<PortalTradeOption> ForMode(ProgramMode mode, TradeSettings.TradeSettingsCategory config) =>
        Options.Where(option => IsEnabled(option, mode, config)).ToArray();

    // Bound each single HTTP generation request even when the bot permits larger Discord batches.
    public static int MaxWebBatch(TradeSettings.TradeSettingsCategory config) =>
        Math.Clamp(config.MaxPkmsPerTrade > 0 ? config.MaxPkmsPerTrade : 4, 1, 12);

    public static bool CanService(PokeRoutineType running, PokeRoutineType requested) =>
        running == PokeRoutineType.FlexTrade || running == requested;

    public static RemoteControlAccessList RoleList(DiscordSettings config, PortalTradePermission permission) => permission switch
    {
        PortalTradePermission.Trade => config.RoleCanTrade,
        PortalTradePermission.TradePlus => config.RoleCanTradePlus,
        PortalTradePermission.Clone => config.RoleCanClone,
        PortalTradePermission.FixOT => config.RoleCanFixOT,
        _ => throw new ArgumentOutOfRangeException(nameof(permission))
    };
}
