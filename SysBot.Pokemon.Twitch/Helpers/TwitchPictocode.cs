using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using static SysBot.Pokemon.Localization.TwitchLocalizationKeys;
using static SysBot.Pokemon.Twitch.TwitchText;

namespace SysBot.Pokemon.Twitch;

/// <summary>Let's Go link codes are three ordered Pokémon pictograms, never an eight-digit code.</summary>
internal static class TwitchPictocode
{
    // The ten Pokémon have identical names in both supported languages. Accept familiar
    // separators, without Enum.TryParse's numeric or comma-separated enum coercions.
    private const string Separator = @"(?:\s*[,/]\s*|\s+)";
    private static readonly Regex Pattern = new(
        @"\A\s*([A-Za-z]+)" + Separator + @"([A-Za-z]+)" + Separator + @"([A-Za-z]+)\s*\z",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Dictionary<string, Pictocodes> Names =
        Enum.GetValues<Pictocodes>().ToDictionary(p => p.ToString(), StringComparer.OrdinalIgnoreCase);

    internal static bool TryParse(string text, out List<Pictocodes>? code)
    {
        code = null;
        if (text.Length > 100) return false;
        var match = Pattern.Match(text);
        if (!match.Success) return false;
        var result = new List<Pictocodes>(3);
        for (var i = 1; i <= 3; i++)
        {
            if (!Names.TryGetValue(match.Groups[i].Value, out var pictogram)) return false;
            result.Add(pictogram);
        }
        code = result;
        return true;
    }

    internal static bool IsValid(IReadOnlyList<Pictocodes>? code) =>
        code is { Count: 3 } && code.All(p => Enum.IsDefined(p));

    internal static string Describe(IReadOnlyList<Pictocodes>? code) =>
        IsValid(code) ? L(LgpeCode, string.Join(", ", code!)) : L(LgpeCodeUnavailable);

    internal static string Redact(string text, IReadOnlyList<Pictocodes>? code)
    {
        if (!IsValid(code)) return text;
        // Protect the ordered code in any generic notification regardless of case, common
        // display separators (including arrows) or a change to the application's language.
        var names = code!.Select(p => Regex.Escape(p.ToString()));
        return Regex.Replace(text, @"\b" + string.Join(@"[\s,;/|>→\-]+", names) + @"\b",
            "[***]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
