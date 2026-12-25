using System;
using System.Text.Json;

namespace SysBot.Pokemon.Localization;

/// <summary>Produces the browser language tables from the same .NET resource catalogs.
/// These markers are replaced only when serving the bundled scripts; the templates are valid JS on their own.</summary>
public static class WebLocalization
{
    public const string PortalEnglishMarker = "/*__TRADE_PORTAL_EN__*/ {}";
    public const string PortalSpanishMarker = "/*__TRADE_PORTAL_ES__*/ {}";
    public const string ControlSpanishMarker = "/*__BOT_CONTROL_ES__*/ {}";

    public const string ControlEnglishKeysMarker = "/*__BOT_CONTROL_KEY_EN__*/ {}";
    public const string ControlSpanishKeysMarker = "/*__BOT_CONTROL_KEY_ES__*/ {}";
    private static readonly Lazy<string> ControlEnglishKeys = new(() => Serialize("BotControlPanel", AppLanguage.English));
    private static readonly Lazy<string> ControlSpanishKeys = new(() => Serialize("BotControlPanel", AppLanguage.Spanish));

    private static readonly Lazy<string> PortalEnglish = new(() => Serialize("TradePortal", AppLanguage.English));
    private static readonly Lazy<string> PortalSpanish = new(() => Serialize("TradePortal", AppLanguage.Spanish));
    private static readonly Lazy<string> ControlSpanish = new(() => JsonSerializer.Serialize(ResourceCatalog.ReadMap("BotControlPanel", "Text", AppLanguage.English, StringComparer.Ordinal)));

    public static string RenderTradePortal(string template) => Replace(Replace(template, PortalEnglishMarker, PortalEnglish.Value), PortalSpanishMarker, PortalSpanish.Value);
    public static string RenderBotControlPanel(string template)
    {
        var result = Replace(template, ControlSpanishMarker, ControlSpanish.Value);
        if (result.Contains(ControlEnglishKeysMarker, StringComparison.Ordinal))
        {
            result = Replace(result, ControlEnglishKeysMarker, ControlEnglishKeys.Value);
            result = Replace(result, ControlSpanishKeysMarker, ControlSpanishKeys.Value);
        }
        return result;
    }

    private static string Serialize(string catalog, AppLanguage language) => JsonSerializer.Serialize(ResourceCatalog.GetExplicitCatalog(catalog, language));
    private static string Replace(string template, string marker, string data)
    {
        var index = template.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0 || template.IndexOf(marker, index + marker.Length, StringComparison.Ordinal) >= 0)
            throw new InvalidOperationException($"Expected exactly one localization marker: {marker}");
        return string.Concat(template.AsSpan(0, index), data, template.AsSpan(index + marker.Length));
    }
}
