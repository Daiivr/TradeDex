using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Resources;

namespace SysBot.Pokemon.Localization;

/// <summary>Native .NET resources shared by the desktop, integrations and web UI.</summary>
public static class ResourceCatalog
{
    private static readonly string[] MessageCatalogs = ["Common", "Desktop", "Logs", "Discord", "Twitch", "UserMessages"];
    private static readonly HashSet<string> CatalogNames = new([.. MessageCatalogs, "CommandSummaries", "LegacyRules", "Settings", "TradePortal", "BotControlPanel"], StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, ResourceManager> Managers = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<(string Catalog, AppLanguage Language), IReadOnlyDictionary<string, string>> ExactTables = new();
    private static readonly ConcurrentDictionary<AppLanguage, HashSet<string>> KnownValues = new();
    private static readonly Lazy<IReadOnlyDictionary<string, string>> Summaries = new(() => ReadMap("CommandSummaries", "Summary", AppLanguage.English, StringComparer.Ordinal));

    private static ResourceManager Manager(string catalog)
    {
        if (!CatalogNames.Contains(catalog)) throw new ArgumentException("Unknown localization catalog.", nameof(catalog));
        return Managers.GetOrAdd(catalog, static name => new ResourceManager($"SysBot.Pokemon.Localization.Resources.{name}", typeof(ResourceCatalog).Assembly));
    }

    public static CultureInfo CultureFor(AppLanguage language) => CultureInfo.GetCultureInfo(language == AppLanguage.Spanish ? "es" : "en");

    private static string CatalogFor(string key)
    {
        if (key.StartsWith("User.", StringComparison.Ordinal)) return "UserMessages";
        if (key.StartsWith("Discord", StringComparison.Ordinal)) return "Discord";
        if (key.StartsWith("Twitch.", StringComparison.Ordinal)) return "Twitch";
        if (key.StartsWith("Log", StringComparison.Ordinal) && !key.StartsWith("Logs", StringComparison.Ordinal)) return "Logs";
        if (key.StartsWith("Desktop", StringComparison.Ordinal) || key.StartsWith("Nav", StringComparison.Ordinal) || key.StartsWith("Language", StringComparison.Ordinal) || key.StartsWith("Bots", StringComparison.Ordinal) ||
            key.StartsWith("Hub", StringComparison.Ordinal) || key.StartsWith("Logs", StringComparison.Ordinal) || key.StartsWith("Context", StringComparison.Ordinal) ||
            key.StartsWith("Menu", StringComparison.Ordinal) || key.StartsWith("Dialog", StringComparison.Ordinal) || key.StartsWith("Hud", StringComparison.Ordinal) ||
            key.StartsWith("Window", StringComparison.Ordinal) || key.StartsWith("Theme", StringComparison.Ordinal) || key.StartsWith("Control", StringComparison.Ordinal) ||
            key.StartsWith("Form", StringComparison.Ordinal) || key.StartsWith("Label", StringComparison.Ordinal)) return "Desktop";
        return "Common";
    }

    public static string? GetMessage(string key, AppLanguage language) => Manager(CatalogFor(key)).GetString(key, CultureFor(language));

    /// <summary>Returns the actual language table, never a silently substituted English table.</summary>
    public static IReadOnlyDictionary<string, string> GetExplicitCatalog(string catalog, AppLanguage language) => ExactTables.GetOrAdd((catalog, language), static pair =>
    {
        var culture = pair.Language == AppLanguage.Spanish ? CultureInfo.GetCultureInfo("es") : CultureInfo.InvariantCulture;
        var set = Manager(pair.Catalog).GetResourceSet(culture, createIfNotExists: true, tryParents: false)
            ?? throw new MissingManifestResourceException($"Localization catalog '{pair.Catalog}' for '{pair.Language}' is missing.");
        var dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (DictionaryEntry entry in set)
        {
            if (entry.Key is string key && entry.Value is string value) dictionary.Add(key, value);
        }
        return new ReadOnlyDictionary<string, string>(dictionary);
    });

    public static IReadOnlyDictionary<string, string> GetAllMessages(AppLanguage language)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var catalog in MessageCatalogs)
            foreach (var pair in GetExplicitCatalog(catalog, language)) result.Add(pair.Key, pair.Value);
        return new ReadOnlyDictionary<string, string>(result);
    }

    internal static bool TryGetCommandSummary(string summary, out string value) => Summaries.Value.TryGetValue(summary, out value!);

    internal static bool IsKnownValue(string message, AppLanguage language) => KnownValues.GetOrAdd(language,
        static lng => new HashSet<string>(MessageCatalogs.SelectMany(catalog => GetExplicitCatalog(catalog, lng).Values), StringComparer.Ordinal)).Contains(message);

    /// <summary>Restores ordered compatibility rules. Both sides must exist; their order is encoded in the shared resource key.</summary>
    public static (string Source, string Replacement)[] ReadPairs(string catalog, string group, AppLanguage source)
    {
        var destination = source == AppLanguage.Spanish ? AppLanguage.English : AppLanguage.Spanish;
        var first = GetExplicitCatalog(catalog, source);
        var second = GetExplicitCatalog(catalog, destination);
        var prefix = group + ".";
        var keys = first.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(static k => k, StringComparer.Ordinal).ToArray();
        if (keys.Length == 0 || keys.Length != second.Keys.Count(k => k.StartsWith(prefix, StringComparison.Ordinal)))
            throw new MissingManifestResourceException($"Incomplete localization rule group '{catalog}/{group}'.");
        return keys.Select(key => (first[key], second[key])).ToArray();
    }

    public static Dictionary<string, string> ReadMap(string catalog, string group, AppLanguage source, StringComparer comparer) =>
        ReadPairs(catalog, group, source).ToDictionary(static pair => pair.Source, static pair => pair.Replacement, comparer);
}
