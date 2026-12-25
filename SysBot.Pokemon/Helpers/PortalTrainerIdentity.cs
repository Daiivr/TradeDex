using System;
using System.Text.RegularExpressions;

namespace SysBot.Pokemon.Helpers;

/// <summary>Compatibility parser for existing bilingual partner-found messages. Never translate trainer identifiers.</summary>
public static partial class PortalTrainerIdentity
{
    [GeneratedRegex(@"(?:Link trade trainer found|Trainer found|Trainer commercial link found|Entrenador(?:\s+\p{L}+){0,4}\s+encontrado):\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Marker();
    [GeneratedRegex(@",\s*\**TID7?\**\s*:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TidSeparator();
    [GeneratedRegex(@"(?:^|[\r\n,])\s*\**TID7?\**\s*:\s*_*(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Tid();
    [GeneratedRegex(@"(?:^|[\r\n,])\s*\**(?:SID|ASI)7?\**\s*:\s*_*(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Sid();

    public static bool TryParse(string? message, out (string Name, string Tid, string Sid) partner)
    {
        partner = default;
        if (string.IsNullOrWhiteSpace(message)) return false;
        var marker = Marker().Match(message);
        if (!marker.Success) return false;
        var after = message[(marker.Index + marker.Length)..];
        string name, labels;
        if (after.StartsWith("**", StringComparison.Ordinal))
        {
            var closing = after.IndexOf("**", 2, StringComparison.Ordinal);
            if (closing < 2) return false;
            name = after[2..closing].Trim();
            labels = after[(closing + 2)..];
        }
        else
        {
            var separator = TidSeparator().Match(after);
            var newline = after.IndexOfAny(['\r', '\n']);
            var end = separator.Success ? separator.Index : newline >= 0 ? newline : after.Length;
            name = after[..end].Trim();
            if (!separator.Success) name = name.TrimEnd('.');
            labels = after[end..];
        }
        if (string.IsNullOrWhiteSpace(name)) return false;
        partner = (name, Tid().Match(labels).Groups[1].Value, Sid().Match(labels).Groups[1].Value);
        return true;
    }
}
