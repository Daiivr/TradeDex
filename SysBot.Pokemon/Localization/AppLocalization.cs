using System;
using System.Collections.Generic;
using System.Globalization;
using SysBot.Base;

namespace SysBot.Pokemon.Localization;

public static class AppLocalization
{
    private static readonly object Sync = new();

    private static AppLanguage _language = AppLanguage.English;
    private static DiscordSettings.MessageIconSettings? _discordMessageIcons;
    private static Func<DiscordSettings.MessageIconSettings?>? _discordMessageIconsProvider;

    static AppLocalization()
    {
        LogUtil.MessageLocalizer = LocalizeLogMessage;
        BaseText.CultureProvider = () => Culture;
    }

    public static AppLanguage Language
    {
        get
        {
            lock (Sync)
                return _language;
        }
    }

    public static CultureInfo Culture => ResourceCatalog.CultureFor(Language);

    public static event EventHandler? LanguageChanged;

    public static void SetDiscordMessageIcons(DiscordSettings.MessageIconSettings? icons)
    {
        lock (Sync)
        {
            _discordMessageIcons = icons;
            _discordMessageIconsProvider = null;
        }
    }

    public static void SetDiscordSettings(DiscordSettings? settings)
    {
        lock (Sync)
        {
            _discordMessageIcons = settings?.MessageIcons;
            _discordMessageIconsProvider = settings is null ? null : () => settings.MessageIcons;
        }
    }

    public static void SetLanguage(AppLanguage language)
    {
        EventHandler? changed = null;

        lock (Sync)
        {
            var isChanged = _language != language;
            _language = language;
            CultureInfo.CurrentCulture = Culture;
            CultureInfo.CurrentUICulture = Culture;

            if (isChanged)
                changed = LanguageChanged;
        }

        changed?.Invoke(null, EventArgs.Empty);
    }

    public static string Get(string key) => Get(key, Language);

    public static string Format(string key, params object?[] args)
    {
        // Capture one language so a concurrent UI language switch cannot mix culture and template.
        var language = Language;
        return string.Format(ResourceCatalog.CultureFor(language), Get(key, language), args);
    }

    public static string GetCommandSummary(string? summary)
    {
        if (string.IsNullOrWhiteSpace(summary))
            return Get(LocalizationKeys.DiscordHelpNoDescription);

        if (Language == AppLanguage.Spanish && ResourceCatalog.TryGetCommandSummary(summary, out var value))
        {
            return value;
        }

        var runtime = LocalizeRuntimeMessage(summary);
        return runtime == summary ? summary : runtime;
    }

    public static string LocalizeLogMessage(string message)
    {
        return LocalizeRuntimeMessage(message);
    }

    public static string LocalizeRuntimeMessage(string message) => LocalizeRuntimeMessage(message, Language);

    private static string LocalizeRuntimeMessage(string message, AppLanguage language)
    {
        if (string.IsNullOrWhiteSpace(message))
            return message;

        if (IsKnownLocalizedValue(message, language))
            return ApplyDiscordMessageIcons(message);

        var exactTranslations = language is AppLanguage.Spanish
            ? LegacyTextRules.LogMessageTranslations
            : LegacyTextRules.ReverseLogMessageTranslations;

        if (exactTranslations.TryGetValue(message, out var exact))
            return ApplyRuntimeFragments(exact, language);

        var runtimeExactTranslations = language is AppLanguage.Spanish
            ? LegacyTextRules.RuntimeMessageTranslationsToSpanish
            : LegacyTextRules.RuntimeMessageTranslationsToEnglish;

        if (runtimeExactTranslations.TryGetValue(message, out exact))
            return ApplyRuntimeFragments(exact, language);

        var prefixTranslations = language is AppLanguage.Spanish
            ? LegacyTextRules.LogPrefixTranslations
            : LegacyTextRules.ReverseLogPrefixTranslations;

        foreach (var (prefix, replacement) in prefixTranslations)
        {
            if (message.StartsWith(prefix, StringComparison.Ordinal))
                return ApplyRuntimeFragments(replacement + message[prefix.Length..], language);
        }

        var runtimePrefixTranslations = language is AppLanguage.Spanish
            ? LegacyTextRules.RuntimePrefixTranslationsToSpanish
            : LegacyTextRules.RuntimePrefixTranslationsToEnglish;

        foreach (var (prefix, replacement) in runtimePrefixTranslations)
        {
            if (message.StartsWith(prefix, StringComparison.Ordinal))
                return ApplyRuntimeFragments(replacement + message[prefix.Length..], language);
        }

        return ApplyRuntimeFragments(ApplyRuntimeFallback(message, language), language);
    }

    private static bool IsKnownLocalizedValue(string message, AppLanguage language) =>
        ResourceCatalog.IsKnownValue(message, language);

    private static string ApplyRuntimeFallback(string message, AppLanguage language)
    {
        if (string.IsNullOrWhiteSpace(message))
            return message;

        var original = message;
        var phraseFallbacks = language is AppLanguage.Spanish
            ? LegacyTextRules.RuntimeEnglishToSpanishPhraseFallbacks
            : LegacyTextRules.RuntimeSpanishToEnglishPhraseFallbacks;

        foreach (var (source, replacement) in phraseFallbacks)
            message = message.Replace(source, replacement, StringComparison.OrdinalIgnoreCase);

        if (!string.Equals(message, original, StringComparison.Ordinal))
            return message;

        var wordFallbacks = language is AppLanguage.Spanish
            ? LegacyTextRules.RuntimeEnglishToSpanishWordFallbacks
            : LegacyTextRules.RuntimeSpanishToEnglishWordFallbacks;

        return TranslateRuntimeWords(message, wordFallbacks);
    }

    private static string TranslateRuntimeWords(string message, IReadOnlyDictionary<string, string> wordFallbacks)
    {
        var parts = message.Split(' ');
        for (var i = 0; i < parts.Length; i++)
        {
            var token = parts[i];
            var leading = string.Empty;
            var trailing = string.Empty;

            while (token.Length > 0 && char.IsPunctuation(token[0]) && token[0] is not '@' and not '#' and not '$')
            {
                leading += token[0];
                token = token[1..];
            }

            while (token.Length > 0 && char.IsPunctuation(token[^1]) && token[^1] is not ')' and not ']')
            {
                trailing = token[^1] + trailing;
                token = token[..^1];
            }

            if (wordFallbacks.TryGetValue(token, out var translated))
                parts[i] = leading + translated + trailing;
        }

        return string.Join(' ', parts);
    }

    private static string ApplyRuntimeFragments(string message, AppLanguage language)
    {
        var fragmentTranslations = language is AppLanguage.Spanish
            ? LegacyTextRules.RuntimeFragmentTranslationsToSpanish
            : LegacyTextRules.RuntimeSpanishFragmentTranslationsToEnglish;

        foreach (var (source, replacement) in fragmentTranslations)
            message = message.Replace(source, replacement, StringComparison.Ordinal);

        return ApplyDiscordMessageIcons(message);
    }

    public static string Get(string key, AppLanguage language) =>
        ApplyDiscordMessageIcons(ResourceCatalog.GetMessage(key, language) ?? key);

    private static string ApplyDiscordMessageIcons(string value)
    {
        DiscordSettings.MessageIconSettings? icons;
        lock (Sync)
            icons = _discordMessageIconsProvider?.Invoke() ?? _discordMessageIcons;

        if (icons is null || string.IsNullOrEmpty(value))
            return value;

        const string warningToken = "\uE000";
        const string successToken = "\uE001";
        const string errorToken = "\uE002";
        const string directMessageToken = "\uE003";
        const string waitingToken = "\uE004";

        return value
            .Replace(DiscordSettings.MessageIconSettings.DefaultWarning, warningToken, StringComparison.Ordinal)
            .Replace(DiscordSettings.MessageIconSettings.DefaultSuccess, successToken, StringComparison.Ordinal)
            .Replace(DiscordSettings.MessageIconSettings.DefaultError, errorToken, StringComparison.Ordinal)
            .Replace(DiscordSettings.MessageIconSettings.DefaultDirectMessage, directMessageToken, StringComparison.Ordinal)
            .Replace(DiscordSettings.MessageIconSettings.DefaultWaiting, waitingToken, StringComparison.Ordinal)
            .Replace(warningToken, icons.WarningOrDefault, StringComparison.Ordinal)
            .Replace(successToken, icons.SuccessOrDefault, StringComparison.Ordinal)
            .Replace(errorToken, icons.ErrorOrDefault, StringComparison.Ordinal)
            .Replace(directMessageToken, icons.DirectMessageOrDefault, StringComparison.Ordinal)
            .Replace(waitingToken, icons.WaitingOrDefault, StringComparison.Ordinal);
    }

}
