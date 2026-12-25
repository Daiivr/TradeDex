using System;
using System.Linq;
using System.Text.RegularExpressions;
using PKHeX.Core;

namespace SysBot.Pokemon.Helpers;

/// <summary>Public image references only. Never expose Discord configuration or accept arbitrary image URLs.</summary>
public sealed record PortalIcon(string? Url, string? Fallback = null);
public sealed record PortalIcons(PortalIcon[] Types, PortalIcon[] Tera, PortalIcon[] Balls, PortalIcon[] Gender,
    PortalIcon Shiny, PortalIcon SquareShiny, PortalIcon Alpha, PortalIcon Gigantamax, PortalIcon PlusMove);

public static partial class PortalIconAssets
{
    // The same sprite collection used by the Discord integration for its embedded artwork.
    public const string SpriteRoot = "https://raw.githubusercontent.com/Secludedly/ZE-FusionBot-Sprite-Images/main/";
    public const string BallRoot = "https://raw.githubusercontent.com/hexbyt3/sprites/main/AltBallImg/";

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

    private static PortalIcon Resolve(string? configured, string? fallback = null)
    {
        var custom = DiscordImage(configured);
        return custom is null ? new PortalIcon(fallback) : new PortalIcon(custom, fallback);
    }

    public static PortalIcons Build(TradeSettings.TradeEmbedSettingsCategory? settings)
    {
        // TradeSettings.MoveType follows PKHeX's canonical 0–17 numbering,
        // plus index 18 for Stellar displayed by the portal (PKHeX uses 99 on PK9).
        var types = Enum.GetValues<TradeSettings.MoveType>();
        var moves = types.Select(type =>
        {
            var configured = settings?.MoveTypeEmojis == true
                ? settings.CustomTypeEmojis?.FirstOrDefault(x => x?.MoveType == type && DiscordImage(x.EmojiCode) is not null)?.EmojiCode
                : null;
            return Resolve(configured, SpriteRoot + "teraicons/icon1/" + type.ToString().ToLowerInvariant() + ".png");
        }).ToArray();
        var tera = types.Select(type =>
        {
            var configured = settings?.UseTeraEmojis == true
                ? settings.TeraTypeEmojis?.FirstOrDefault(x => x?.MoveType == type && DiscordImage(x.EmojiCode) is not null)?.EmojiCode
                : null;
            var filename = type == TradeSettings.MoveType.Stellar ? "stellar_type.png" : type.ToString().ToLowerInvariant() + "_tera.png";
            return Resolve(configured, SpriteRoot + "teraicons/icon2/" + filename);
        }).ToArray();

        return new PortalIcons(moves, tera,
            Enum.GetValues<Ball>().Select(ball => new PortalIcon(BallImage(ball))).ToArray(),
            [Resolve(settings?.GenderEmojis?.MaleEmoji?.EmojiString), Resolve(settings?.GenderEmojis?.FemaleEmoji?.EmojiString)],
            Resolve(settings?.ShinyEmojis?.ShinyNormalEmoji?.EmojiString),
            Resolve(settings?.ShinyEmojis?.ShinySquareEmoji?.EmojiString),
            Resolve(settings?.SpecialMarksEmojis?.AlphaPLAEmoji?.EmojiString, SpriteRoot + "alpha.png"),
            Resolve(settings?.SpecialMarksEmojis?.GigantamaxEmoji?.EmojiString),
            Resolve(settings?.UsePlusMoveEmoji?.EmojiString));
    }

    public static string? BallImage(Ball ball)
    {
        if (!Enum.IsDefined(ball) || ball == Ball.None) return null;
        // Hisui's Poké Ball does not exist at 28x28; the same source provides a 128x128 sprite.
        if (ball == Ball.LAPoke) return BallRoot + "128x128/lapokeball.png";
        var name = ball switch
        {
            Ball.LAFeather => "feather", Ball.LAWing => "wing", Ball.LAJet => "jet",
            Ball.LALeaden => "leaden", Ball.LAGigaton => "gigaton", Ball.LAOrigin => "origin",
            _ => ball.ToString().ToLowerInvariant()
        };
        return BallRoot + "28x28/" + name + "ball.png";
    }
}
