using System;
using System.Collections.Generic;
using System.Linq;

namespace SysBot.Pokemon.Localization;

/// <summary>Compatibility for older unkeyed log and user messages. New messages should use explicit resource keys.
/// Lazy initialization keeps this historical translator out of the normal keyed lookup path.</summary>
internal static class LegacyTextRules
{
    private const string Catalog = "LegacyRules";
    private const AppLanguage En = AppLanguage.English;
    private const AppLanguage Es = AppLanguage.Spanish;

    internal static readonly IReadOnlyDictionary<string, string> LogMessageTranslations = ResourceCatalog.ReadMap(Catalog, nameof(LogMessageTranslations), En, StringComparer.Ordinal);
    internal static readonly (string Prefix, string Replacement)[] LogPrefixTranslations = ResourceCatalog.ReadPairs(Catalog, nameof(LogPrefixTranslations), En);
    internal static readonly IReadOnlyDictionary<string, string> ReverseLogMessageTranslations = LogMessageTranslations.ToDictionary(static x => x.Value, static x => x.Key, StringComparer.Ordinal);
    internal static readonly (string Prefix, string Replacement)[] ReverseLogPrefixTranslations = LogPrefixTranslations.Select(static x => (x.Replacement, x.Prefix)).ToArray();
    internal static readonly IReadOnlyDictionary<string, string> RuntimeMessageTranslationsToEnglish = ResourceCatalog.ReadMap(Catalog, nameof(RuntimeMessageTranslationsToEnglish), Es, StringComparer.Ordinal);
    internal static readonly IReadOnlyDictionary<string, string> RuntimeMessageTranslationsToSpanish = RuntimeMessageTranslationsToEnglish.GroupBy(static x => x.Value, StringComparer.Ordinal).ToDictionary(static x => x.Key, static x => x.First().Key, StringComparer.Ordinal);
    internal static readonly (string Prefix, string Replacement)[] RuntimePrefixTranslationsToEnglish = ResourceCatalog.ReadPairs(Catalog, nameof(RuntimePrefixTranslationsToEnglish), Es);
    internal static readonly (string Source, string Replacement)[] RuntimeFragmentTranslationsToEnglish = ResourceCatalog.ReadPairs(Catalog, nameof(RuntimeFragmentTranslationsToEnglish), Es);
    internal static readonly (string Source, string Replacement)[] RuntimeEnglishFragmentTranslationsToSpanish = ResourceCatalog.ReadPairs(Catalog, nameof(RuntimeEnglishFragmentTranslationsToSpanish), En);
    internal static readonly (string Source, string Replacement)[] RuntimeSpanishFragmentTranslationsToEnglish = RuntimeFragmentTranslationsToEnglish.Where(static x => !RuntimeEnglishFragmentTranslationsToSpanish.Any(y => string.Equals(y.Source, x.Source, StringComparison.Ordinal))).ToArray();
    internal static readonly (string Source, string Replacement)[] RuntimeFragmentTranslationsToSpanish = RuntimeSpanishFragmentTranslationsToEnglish.Select(static x => (x.Replacement, x.Source)).Concat(RuntimeEnglishFragmentTranslationsToSpanish).ToArray();
    internal static readonly (string Prefix, string Replacement)[] RuntimePrefixTranslationsToSpanish = RuntimePrefixTranslationsToEnglish.Select(static x => (x.Replacement, x.Prefix)).ToArray();
    internal static readonly (string Source, string Replacement)[] RuntimeEnglishToSpanishPhraseFallbacks = ResourceCatalog.ReadPairs(Catalog, nameof(RuntimeEnglishToSpanishPhraseFallbacks), En);
    internal static readonly (string Source, string Replacement)[] RuntimeSpanishToEnglishPhraseFallbacks = ResourceCatalog.ReadPairs(Catalog, nameof(RuntimeSpanishToEnglishPhraseFallbacks), Es);
    internal static readonly IReadOnlyDictionary<string, string> RuntimeEnglishToSpanishWordFallbacks = ResourceCatalog.ReadMap(Catalog, nameof(RuntimeEnglishToSpanishWordFallbacks), En, StringComparer.OrdinalIgnoreCase);
    internal static readonly IReadOnlyDictionary<string, string> RuntimeSpanishToEnglishWordFallbacks = ResourceCatalog.ReadMap(Catalog, nameof(RuntimeSpanishToEnglishWordFallbacks), Es, StringComparer.OrdinalIgnoreCase);
}
