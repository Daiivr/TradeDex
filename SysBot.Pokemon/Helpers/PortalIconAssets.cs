using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using PKHeX.Core;

namespace SysBot.Pokemon.Helpers;

/// <summary>Public image references only. Never expose Discord configuration or accept arbitrary image URLs.</summary>
public sealed record PortalIcon(string? Url, string? Fallback = null);
public sealed record PortalIcons(PortalIcon[] Types, PortalIcon[] Tera, PortalIcon[] Balls, PortalIcon[] Gender,
    PortalIcon Shiny, PortalIcon SquareShiny, PortalIcon Alpha, PortalIcon Gigantamax, PortalIcon PlusMove);

public static partial class PortalIconAssets
{
    // Versioned same-origin artwork, generated from the bundled PKHeX sprite DLL
    // and the matching PKHeX release's type and gender resources.
    public const string ImageRoot = "/trade-icons/pkhex-25.12.21/";
    private const string ResourceName = "SysBot.Pokemon.Resources.PortalIcons.pkhex-25.12.21.json";

    private static readonly Lazy<Dictionary<string, byte[]>> Images = new(() =>
    {
        using var stream = typeof(PortalIconAssets).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing embedded resource: {ResourceName}");
        return JsonSerializer.Deserialize<Dictionary<string, byte[]>>(stream)
            ?? throw new InvalidOperationException($"Invalid embedded resource: {ResourceName}");
    });

    // No disk paths, network requests, or user-controlled resource names.
    public static bool TryGetImage(string path, out byte[]? image)
    {
        image = null;
        if (!path.StartsWith(ImageRoot, StringComparison.Ordinal) || !path.EndsWith(".png", StringComparison.Ordinal))
            return false;
        return Images.Value.TryGetValue(path[ImageRoot.Length..^4], out image);
    }

    [GeneratedRegex(@"^<(?<animated>a?):[A-Za-z0-9_]{2,32}:(?<id>[0-9]{17,20})>$", RegexOptions.CultureInvariant)]
    private static partial Regex DiscordEmojiPattern();

    public static string? DiscordImage(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var match = DiscordEmojiPattern().Match(code.Trim());
        if (!match.Success) return null;
        var extension = match.Groups["animated"].Value == "a" ? "gif" : "png";
        return $"https://cdn.discordapp.com/emojis/{match.Groups["id"].Value}.{extension}?size=64&quality=lossless";
    }

    private static PortalIcon Resolve(string? configured, string? key = null)
    {
        var custom = DiscordImage(configured);
        // PKHeX is the portal's preferred visual style; Discord itself keeps its configured emojis.
        return key is null ? new PortalIcon(custom) : new PortalIcon(ImageRoot + key + ".png", custom);
    }

    private static string TypeKey(TradeSettings.MoveType type) =>
        (type == TradeSettings.MoveType.Stellar ? 99 : (int)type).ToString("D2", System.Globalization.CultureInfo.InvariantCulture);

    public static PortalIcons Build(TradeSettings.TradeEmbedSettingsCategory? settings)
    {
        // TradeSettings.MoveType follows canonical 0–17 numbering, plus index 18
        // for Stellar in the manifest (PKHeX uses 99 for Stellar).
        var types = Enum.GetValues<TradeSettings.MoveType>();
        var moves = types.Select(type =>
        {
            var configured = settings?.MoveTypeEmojis == true
                ? settings.CustomTypeEmojis?.FirstOrDefault(x => x?.MoveType == type && DiscordImage(x.EmojiCode) is not null)?.EmojiCode
                : null;
            return Resolve(configured, "type-" + TypeKey(type));
        }).ToArray();
        var tera = types.Select(type =>
        {
            var configured = settings?.UseTeraEmojis == true
                ? settings.TeraTypeEmojis?.FirstOrDefault(x => x?.MoveType == type && DiscordImage(x.EmojiCode) is not null)?.EmojiCode
                : null;
            return Resolve(configured, "tera-" + TypeKey(type));
        }).ToArray();

        return new PortalIcons(moves, tera,
            Enum.GetValues<Ball>().Select(ball => new PortalIcon(BallImage(ball))).ToArray(),
            [Resolve(settings?.GenderEmojis?.MaleEmoji?.EmojiString, "gender-0"),
             Resolve(settings?.GenderEmojis?.FemaleEmoji?.EmojiString, "gender-1"),
             Resolve(null, "gender-2")],
            Resolve(settings?.ShinyEmojis?.ShinyNormalEmoji?.EmojiString, "shiny"),
            Resolve(settings?.ShinyEmojis?.ShinySquareEmoji?.EmojiString, "square-shiny"),
            Resolve(settings?.SpecialMarksEmojis?.AlphaPLAEmoji?.EmojiString, "alpha"),
            Resolve(settings?.SpecialMarksEmojis?.GigantamaxEmoji?.EmojiString, "gigantamax"),
            Resolve(settings?.UsePlusMoveEmoji?.EmojiString));
    }

    public static string? BallImage(Ball ball)
    {
        if (!Enum.IsDefined(ball) || ball == Ball.None) return null;
        return ImageRoot + "ball-" + ((int)ball).ToString(System.Globalization.CultureInfo.InvariantCulture) + ".png";
    }
}
