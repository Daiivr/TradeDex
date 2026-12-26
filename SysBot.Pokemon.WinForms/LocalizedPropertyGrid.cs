using SysBot.Pokemon.Localization;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace SysBot.Pokemon.WinForms;

internal static class LocalizedPropertyGrid
{
    private static bool _registered;

    public static void Register()
    {
        if (_registered)
            return;

        _registered = true;
        var pokemonAssembly = typeof(PokeTradeHubConfig).Assembly;
        foreach (var type in pokemonAssembly.GetTypes().Where(ShouldLocalizeType))
        {
            var provider = TypeDescriptor.GetProvider(type);
            TypeDescriptor.AddProviderTransparent(new LocalizedTypeDescriptionProvider(provider), type);
        }
    }

    public static void RefreshObject(object? value)
    {
        if (value is null)
            return;

        TypeDescriptor.Refresh(value);
        TypeDescriptor.Refresh(value.GetType());
    }

    private static bool ShouldLocalizeType(Type type)
    {
        if (!type.IsClass && !type.IsValueType)
            return false;

        var ns = type.Namespace;
        return ns is not null && ns.StartsWith("SysBot.Pokemon", StringComparison.Ordinal);
    }

    internal static string LocalizeDisplayName(string value, string propertyName)
    {
        if (AppLocalization.Language == AppLanguage.Spanish)
            return LocalizeToSpanish(value, propertyName, splitPropertyNameFallback: true);

        return LocalizeToEnglish(value, propertyName, splitPropertyNameFallback: true);
    }

    internal static string LocalizeCategory(string value)
    {
        if (AppLocalization.Language == AppLanguage.Spanish)
            return LocalizeToSpanish(value, value, splitPropertyNameFallback: true);

        return LocalizeToEnglish(value, value, splitPropertyNameFallback: true);
    }

    internal static string LocalizeDescription(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return value;

        if (AppLocalization.Language == AppLanguage.Spanish)
            return EnglishToSpanishSettingsText.TryGetValue(value, out var spanish) ? spanish : value;

        if (SettingsText.TryGetValue(value, out var localized))
            return localized;

        var runtime = AppLocalization.LocalizeRuntimeMessage(value);
        return runtime == value ? TranslateSpanishSettingsTextToEnglish(value) : runtime;
    }

    internal static string LocalizeValueText(string value, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(value))
            return value;

        if (AppLocalization.Language == AppLanguage.Spanish)
            return EnglishToSpanishSettingsText.TryGetValue(value, out var spanish) ? spanish : value;

        if (SettingsText.TryGetValue(value, out var english))
            return english;

        var runtime = AppLocalization.LocalizeRuntimeMessage(value);
        return runtime == value ? TranslateSpanishSettingsTextToEnglish(value) : runtime;
    }

    private static string LocalizeToEnglish(string value, string propertyName, bool splitPropertyNameFallback)
    {
        if (SettingsText.TryGetValue(value, out var localized))
            return localized;

        if (SettingsText.TryGetValue(propertyName, out localized))
            return localized;

        var splitPropertyName = SplitPascalCase(propertyName);
        if (SettingsText.TryGetValue(splitPropertyName, out localized))
            return localized;

        return splitPropertyNameFallback ? splitPropertyName : value;
    }

    private static string LocalizeToSpanish(string value, string propertyName, bool splitPropertyNameFallback)
    {
        if (EnglishToSpanishSettingsText.TryGetValue(value, out var localized))
            return localized;

        if (EnglishToSpanishSettingsText.TryGetValue(propertyName, out localized))
            return localized;

        var splitPropertyName = SplitPascalCase(propertyName);
        if (EnglishToSpanishSettingsText.TryGetValue(splitPropertyName, out localized))
            return localized;

        return splitPropertyNameFallback ? TranslateEnglishSettingNameToSpanish(SplitPascalCase(propertyName)) : value;
    }

    private static string TranslateEnglishSettingNameToSpanish(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return value;

        if (EnglishToSpanishSettingsText.TryGetValue(value, out var exact))
            return exact;

        foreach (var (source, replacement) in SpanishPhraseFallbacks)
            value = value.Replace(source, replacement, StringComparison.Ordinal);

        var words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
        {
            var suffix = string.Empty;
            var word = words[i];
            while (word.Length > 0 && char.IsPunctuation(word[^1]))
            {
                suffix = word[^1] + suffix;
                word = word[..^1];
            }

            if (EnglishToSpanishWordFallbacks.TryGetValue(word, out var translated))
                words[i] = translated + suffix;
        }

        return string.Join(' ', words);
    }

    private static string TranslateSpanishSettingsTextToEnglish(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return value;

        if (SettingsText.TryGetValue(value, out var exact))
            return exact;

        foreach (var (source, replacement) in SpanishSettingsPhraseFallbacks)
            value = value.Replace(source, replacement, StringComparison.OrdinalIgnoreCase);

        var words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
        {
            var prefix = string.Empty;
            var suffix = string.Empty;
            var word = words[i];

            while (word.Length > 0 && char.IsPunctuation(word[0]) && word[0] is not '[' and not '(' and not '{')
            {
                prefix += word[0];
                word = word[1..];
            }

            while (word.Length > 0 && char.IsPunctuation(word[^1]) && word[^1] is not ']' and not ')' and not '}')
            {
                suffix = word[^1] + suffix;
                word = word[..^1];
            }

            if (SpanishToEnglishSettingsWordFallbacks.TryGetValue(word, out var translated))
                words[i] = prefix + translated + suffix;
        }

        return string.Join(' ', words);
    }

    private static string SplitPascalCase(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return value;

        var chars = new List<char>(value.Length + 8) { value[0] };
        for (int i = 1; i < value.Length; i++)
        {
            var previous = value[i - 1];
            var current = value[i];
            var next = i + 1 < value.Length ? value[i + 1] : '\0';

            if (char.IsUpper(current) && (char.IsLower(previous) || (next != '\0' && char.IsLower(next))))
                chars.Add(' ');

            chars.Add(current);
        }

        return NormalizeSettingAcronyms(new string(chars.ToArray()));
    }

    private static string NormalizeSettingAcronyms(string value) =>
        value
            .Replace("I Vs", "IVs", StringComparison.Ordinal)
            .Replace("E Vs", "EVs", StringComparison.Ordinal)
            .Replace("G Vs", "GVs", StringComparison.Ordinal)
            .Replace("A Vs", "AVs", StringComparison.Ordinal)
            .Replace("P K Ms", "PKMs", StringComparison.Ordinal)
            .Replace("PK Ms", "PKMs", StringComparison.Ordinal)
            .Replace("P K M", "PKM", StringComparison.Ordinal)
            .Replace("PKHe X", "PKHeX", StringComparison.Ordinal)
            .Replace("PK He X", "PKHeX", StringComparison.Ordinal)
            .Replace("U R L", "URL", StringComparison.Ordinal)
            .Replace("I D", "ID", StringComparison.Ordinal);

    // The original rule order and override precedence are retained in Settings.resx / Settings.es.resx.
    private const string SettingsCatalog = "Settings";
    private static readonly Dictionary<string, string> SettingsText = ResourceCatalog.ReadMap(SettingsCatalog, nameof(SettingsText), AppLanguage.Spanish, StringComparer.Ordinal);
    private static readonly Dictionary<string, string> CuratedSpanishSettingNames = ResourceCatalog.ReadMap(SettingsCatalog, nameof(CuratedSpanishSettingNames), AppLanguage.English, StringComparer.Ordinal);
    private static readonly Dictionary<string, string> EnglishToSpanishSettingsText = BuildEnglishToSpanishSettingsText();
    private static readonly (string Source, string Replacement)[] SpanishSettingsPhraseFallbacks = ResourceCatalog.ReadPairs(SettingsCatalog, nameof(SpanishSettingsPhraseFallbacks), AppLanguage.Spanish);
    private static readonly Dictionary<string, string> SpanishToEnglishSettingsWordFallbacks = ResourceCatalog.ReadMap(SettingsCatalog, nameof(SpanishToEnglishSettingsWordFallbacks), AppLanguage.Spanish, StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> SpanishPhraseFallbacks = ResourceCatalog.ReadMap(SettingsCatalog, nameof(SpanishPhraseFallbacks), AppLanguage.English, StringComparer.Ordinal);
    private static readonly Dictionary<string, string> EnglishToSpanishWordFallbacks = ResourceCatalog.ReadMap(SettingsCatalog, nameof(EnglishToSpanishWordFallbacks), AppLanguage.English, StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, string> BuildEnglishToSpanishSettingsText()
    {
        var result = ResourceCatalog.ReadMap(SettingsCatalog, "Overrides", AppLanguage.English, StringComparer.Ordinal);
        foreach (var (spanish, english) in SettingsText) result.TryAdd(english, spanish);
        foreach (var (english, spanish) in CuratedSpanishSettingNames) result[english] = spanish;
        return result;
    }

    private sealed class LocalizedTypeDescriptionProvider(TypeDescriptionProvider parent) : TypeDescriptionProvider(parent)
    {
        public override ICustomTypeDescriptor GetTypeDescriptor(Type objectType, object? instance)
        {
            return new LocalizedTypeDescriptor(base.GetTypeDescriptor(objectType, instance)!);
        }
    }

    private sealed class LocalizedTypeDescriptor(ICustomTypeDescriptor parent) : CustomTypeDescriptor(parent)
    {
        public override PropertyDescriptorCollection GetProperties() => Localize(base.GetProperties());

        public override PropertyDescriptorCollection GetProperties(Attribute[]? attributes) => Localize(base.GetProperties(attributes));

        private static PropertyDescriptorCollection Localize(PropertyDescriptorCollection properties)
        {
            var localized = properties.Cast<PropertyDescriptor>()
                .Select(p => new LocalizedPropertyDescriptor(p))
                .ToArray<PropertyDescriptor>();

            return new PropertyDescriptorCollection(localized, true);
        }
    }

    private sealed class LocalizedPropertyDescriptor(PropertyDescriptor parent) : PropertyDescriptor(parent)
    {
        public override string DisplayName => parent.Attributes[typeof(ResourceDisplayNameAttribute)] is ResourceDisplayNameAttribute resource ? resource.DisplayName : LocalizeDisplayName(parent.DisplayName, parent.Name);

        public override string Description => parent.Attributes[typeof(ResourceDescriptionAttribute)] is ResourceDescriptionAttribute resource ? resource.Description : LocalizeDescription(parent.Description);

        public override string Category => LocalizeCategory(parent.Category);

        public override TypeConverter Converter => new LocalizedValueTypeConverter(parent.Converter, parent.Name);

        public override bool CanResetValue(object component) => parent.CanResetValue(component);

        public override Type ComponentType => parent.ComponentType;

        public override object? GetValue(object? component) => parent.GetValue(component);

        public override bool IsReadOnly => parent.IsReadOnly;

        public override Type PropertyType => parent.PropertyType;

        public override void ResetValue(object component) => parent.ResetValue(component);

        public override void SetValue(object? component, object? value) => parent.SetValue(component, value);

        public override bool ShouldSerializeValue(object component) => parent.ShouldSerializeValue(component);
    }

    private sealed class LocalizedValueTypeConverter(TypeConverter parent, string propertyName) : TypeConverter
    {
        public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) =>
            parent.CanConvertFrom(context, sourceType);

        public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType) =>
            parent.CanConvertTo(context, destinationType);

        public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) =>
            parent.ConvertFrom(context, culture, value);

        public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType)
        {
            // These expandable settings return legacy Spanish descriptions from ToString.
            // Resolve their compact captions directly so switching language works both ways.
            if (destinationType == typeof(string))
            {
                string? key = value switch
                {
                    TradeSettings => "SettingsText.0000",
                    DistributionSettings => "SettingsText.0036",
                    TradeAbuseSettings => "SettingsText.0051",
                    _ => null
                };
                if (key != null && ResourceCatalog.GetExplicitCatalog(SettingsCatalog, AppLocalization.Language).TryGetValue(key, out var title))
                    return title;
            }

            var converted = parent.ConvertTo(context, culture, value, destinationType);
            return destinationType == typeof(string) && converted is string text
                ? LocalizeValueText(text, propertyName)
                : converted;
        }

        public override object? CreateInstance(ITypeDescriptorContext? context, IDictionary propertyValues) =>
            parent.CreateInstance(context, propertyValues)!;

        public override bool GetCreateInstanceSupported(ITypeDescriptorContext? context) =>
            parent.GetCreateInstanceSupported(context);

        public override PropertyDescriptorCollection? GetProperties(ITypeDescriptorContext? context, object value, Attribute[]? attributes) =>
            parent.GetProperties(context, value, attributes);

        public override bool GetPropertiesSupported(ITypeDescriptorContext? context) =>
            parent.GetPropertiesSupported(context);

        public override StandardValuesCollection? GetStandardValues(ITypeDescriptorContext? context) =>
            parent.GetStandardValues(context);

        public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context) =>
            parent.GetStandardValuesExclusive(context);

        public override bool GetStandardValuesSupported(ITypeDescriptorContext? context) =>
            parent.GetStandardValuesSupported(context);

        public override bool IsValid(ITypeDescriptorContext? context, object? value) =>
            parent.IsValid(context, value);
    }
}
