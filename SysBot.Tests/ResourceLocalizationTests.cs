using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using SysBot.Pokemon.Localization;
using SysBot.Base;
using System.Resources;
using Xunit;

namespace SysBot.Tests;

[Collection("Application language")]
public class ResourceLocalizationTests : IDisposable
{
    private readonly AppLanguage previous = AppLocalization.Language;
    public void Dispose() => AppLocalization.SetLanguage(previous);

    [Fact]
    public void AllPublishedKeysHaveExplicitTranslationsInBothLanguages()
    {
        var keys = typeof(LocalizationKeys).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Concat(typeof(TwitchLocalizationKeys).GetFields(BindingFlags.Public | BindingFlags.Static))
            .Concat(typeof(UserMessageKeys).GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var en = ResourceCatalog.GetAllMessages(AppLanguage.English);
        var es = ResourceCatalog.GetAllMessages(AppLanguage.Spanish);
        Assert.Equal(keys, en.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal(keys, es.Keys.OrderBy(k => k, StringComparer.Ordinal));
        foreach (var key in keys)
        {
            Assert.Equal(en[key], ResourceCatalog.GetMessage(key, AppLanguage.English));
            Assert.Equal(es[key], ResourceCatalog.GetMessage(key, AppLanguage.Spanish));
            // Translations may repeat/reorder an argument to satisfy grammar, but cannot require a new one or omit an old one.
            Assert.Equal(Placeholders(en[key], @"(?<!\{)\{(\d+)(?:[^{}]*?)\}(?!\})"), Placeholders(es[key], @"(?<!\{)\{(\d+)(?:[^{}]*?)\}(?!\})"));
        }
        Assert.Equal("unregistered.key", AppLocalization.Get("unregistered.key", AppLanguage.Spanish));
    }

    [Fact]
    public void BaseMessagesUseBothExplicitCultures()
    {
        var keys = typeof(BaseMessageKeys).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => (string)f.GetRawConstantValue()!).ToArray();
        var manager = new ResourceManager("SysBot.Base.Localization.Resources.Messages", typeof(BaseText).Assembly);
        var en = manager.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        var es = manager.GetResourceSet(CultureInfo.GetCultureInfo("es"), true, false)!;
        foreach (var key in keys)
        {
            Assert.NotNull(en.GetString(key));
            Assert.NotNull(es.GetString(key));
            AppLocalization.SetLanguage(AppLanguage.English);
            Assert.Equal(en.GetString(key), BaseText.Get(key));
            AppLocalization.SetLanguage(AppLanguage.Spanish);
            Assert.Equal(es.GetString(key), BaseText.Get(key));
            Assert.Equal(Placeholders(en.GetString(key)!, @"\{(\d+)(?:[^{}]*?)\}"), Placeholders(es.GetString(key)!, @"\{(\d+)(?:[^{}]*?)\}"));
        }
    }

    [Fact]
    public void ResourceAttributeValuesFollowSelectedLanguage()
    {
        var key = UserMessageKeys.Idioma_7B4691B522;
        var attribute = new ResourceDisplayNameAttribute(key);
        AppLocalization.SetLanguage(AppLanguage.English);
        Assert.Equal("Language:", attribute.DisplayName);
        AppLocalization.SetLanguage(AppLanguage.Spanish);
        Assert.Equal("Idioma:", attribute.DisplayName);
    }

    [Fact]
    public void ExplicitCultureAndFormattingPreserveUserData()
    {
        const string name = "Queue Bot / nature {1}";
        AppLocalization.SetLanguage(AppLanguage.Spanish);
        Assert.Contains(name, AppLocalization.Format(TwitchLocalizationKeys.PendingAdded, name));
        Assert.StartsWith("@" + name + ":", AppLocalization.Format(TwitchLocalizationKeys.PendingAdded, name));
        Assert.Contains("1,5", AppLocalization.Format(TwitchLocalizationKeys.EstimatedWait, 1.5));
        Assert.Equal("NEW RELEASE!", AppLocalization.Get(LocalizationKeys.BotsNewRelease, AppLanguage.English));
        AppLocalization.SetLanguage(AppLanguage.English);
        Assert.Contains("1.5", AppLocalization.Format(TwitchLocalizationKeys.EstimatedWait, 1.5));
        Assert.Contains(name, AppLocalization.Format(TwitchLocalizationKeys.PendingAdded, name));
    }

    [Fact]
    public void CaseSensitiveCommandSummaryKeysArePreserved()
    {
        AppLocalization.SetLanguage(AppLanguage.Spanish);
        Assert.Equal("Naturaleza", AppLocalization.GetCommandSummary("Nature"));
        Assert.Equal("naturaleza", AppLocalization.GetCommandSummary("nature"));
    }

    [Fact]
    public void PortalLanguageKeysAndNamedPlaceholdersMatch()
    {
        var en = ResourceCatalog.GetExplicitCatalog("TradePortal", AppLanguage.English);
        var es = ResourceCatalog.GetExplicitCatalog("TradePortal", AppLanguage.Spanish);
        Assert.Equal(en.Keys.OrderBy(k => k), es.Keys.OrderBy(k => k));
        foreach (var key in en.Keys) Assert.Equal(Placeholders(en[key], @"\{([A-Za-z_][A-Za-z_0-9]*)\}"), Placeholders(es[key], @"\{([A-Za-z_][A-Za-z_0-9]*)\}"));
        var script = WebLocalization.RenderTradePortal($"const ES = {WebLocalization.PortalSpanishMarker};\nconst EN = {WebLocalization.PortalEnglishMarker};");
        Assert.DoesNotContain(WebLocalization.PortalSpanishMarker, script);
        Assert.DoesNotContain(WebLocalization.PortalEnglishMarker, script);
        // The response is literal JSON, not interpolated code; original placeholders remain intact.
        var parts = script.Split(";\nconst EN = ", StringSplitOptions.None);
        using var spanish = JsonDocument.Parse(parts[0]["const ES = ".Length..]);
        using var english = JsonDocument.Parse(parts[1].TrimEnd(';'));
        Assert.Equal("Archivo seleccionado: {name}", spanish.RootElement.GetProperty("fileSelected").GetString());
        Assert.Equal("Selected file: {name}", english.RootElement.GetProperty("fileSelected").GetString());
        Assert.Equal(es.Count, spanish.RootElement.EnumerateObject().Count());
        Assert.Equal(en.Count, english.RootElement.EnumerateObject().Count());
    }

    [Fact]
    public void ControlPanelPreservesCaseSensitiveEnglishLabels()
    {
        var script = WebLocalization.RenderBotControlPanel($"const ES_TRANSLATIONS = {WebLocalization.ControlSpanishMarker};");
        using var json = JsonDocument.Parse(script["const ES_TRANSLATIONS = ".Length..].TrimEnd(';'));
        Assert.Equal("Actualizacion completada!", json.RootElement.GetProperty("Update complete!").GetString());
        Assert.Equal("Actualizacion completada!", json.RootElement.GetProperty("Update Complete!").GetString());
        Assert.Equal(ResourceCatalog.GetExplicitCatalog("BotControlPanel", AppLanguage.English).Count, json.RootElement.EnumerateObject().Count());
    }

    [Fact]
    public void SettingsAndLegacyRulesLoadInTheirOriginalDirection()
    {
        var settings = ResourceCatalog.ReadMap("Settings", "SettingsText", AppLanguage.Spanish, StringComparer.Ordinal);
        Assert.Equal("Twitch Integration Settings", settings["Configuración de integración de Twitch"]);
        var names = ResourceCatalog.ReadMap("Settings", "CuratedSpanishSettingNames", AppLanguage.English, StringComparer.Ordinal);
        Assert.Equal("Anti inactividad", names["Anti Idle"]);
        var pref = ResourceCatalog.ReadPairs("LegacyRules", "LogPrefixTranslations", AppLanguage.English);
        Assert.Equal("Opening DMs too fast when creating DM channel for user ", pref[0].Source);
        Assert.EndsWith(" ", pref[0].Replacement);
    }

    private static string[] Placeholders(string value, string pattern) => Regex.Matches(value, pattern).Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
}
