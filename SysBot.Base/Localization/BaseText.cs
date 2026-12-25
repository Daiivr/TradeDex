using System;
using System.Globalization;
using System.Resources;

namespace SysBot.Base;

/// <summary>Localized connection and console messages, independent of the Pokémon assembly.</summary>
public static class BaseText
{
    private static readonly ResourceManager Manager = new("SysBot.Base.Localization.Resources.Messages", typeof(BaseText).Assembly);
    public static Func<CultureInfo>? CultureProvider { get; set; }
    private static CultureInfo Culture => CultureProvider?.Invoke() ?? CultureInfo.CurrentUICulture;
    public static string Get(string key) => Manager.GetString(key, Culture) ?? key;
    public static string Format(string key, params object?[] values)
    {
        var culture = Culture;
        return string.Format(culture, Manager.GetString(key, culture) ?? key, values);
    }
}
