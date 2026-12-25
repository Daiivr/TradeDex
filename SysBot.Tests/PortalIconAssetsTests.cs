using System;
using System.Linq;
using PKHeX.Core;
using SysBot.Pokemon;
using SysBot.Pokemon.Helpers;
using Xunit;

namespace SysBot.Tests;

public class PortalIconAssetsTests
{
    [Fact]
    public void EveryCanonicalTypeHasAnEmbeddedPKHeXMoveAndTeraImage()
    {
        var icons = PortalIconAssets.Build(null);
        Assert.Equal(19, icons.Types.Length);
        Assert.Equal(19, icons.Tera.Length);
        Assert.EndsWith("type-12.png", icons.Types[(int)MoveType.Electric].Url);
        Assert.EndsWith("type-00.png", icons.Types[0].Url);
        Assert.EndsWith("type-99.png", icons.Types[18].Url);
        Assert.EndsWith("tera-12.png", icons.Tera[(int)MoveType.Electric].Url);
        Assert.EndsWith("tera-99.png", icons.Tera[18].Url);
        Assert.All(icons.Types.Concat(icons.Tera), AssertOriginalPng);
    }

    [Fact]
    public void ConfiguredDiscordImagesRemainFallbacksWithoutChangingPKHeXArtwork()
    {
        var settings = new TradeSettings.TradeEmbedSettingsCategory();
        var electric = settings.CustomTypeEmojis.First(x => x.MoveType == TradeSettings.MoveType.Electric);
        electric.EmojiCode = "<:electric:123456789012345678>";
        var tera = settings.TeraTypeEmojis.First(x => x.MoveType == TradeSettings.MoveType.Electric);
        tera.EmojiCode = "<a:tera_electric:987654321098765432>";
        settings.GenderEmojis.MaleEmoji.EmojiString = "<:male:123456789012345679>";
        settings.SpecialMarksEmojis.AlphaPLAEmoji.EmojiString = "<:alpha:123456789012345680>";
        var icons = PortalIconAssets.Build(settings);
        Assert.EndsWith("type-12.png", icons.Types[12].Url);
        Assert.Equal("https://cdn.discordapp.com/emojis/123456789012345678.png?size=64&quality=lossless", icons.Types[12].Fallback);
        Assert.EndsWith("tera-12.png", icons.Tera[12].Url);
        Assert.Equal("https://cdn.discordapp.com/emojis/987654321098765432.gif?size=64&quality=lossless", icons.Tera[12].Fallback);
        Assert.EndsWith("gender-0.png", icons.Gender[0].Url);
        Assert.Contains("123456789012345679.png", icons.Gender[0].Fallback);
        Assert.EndsWith("alpha.png", icons.Alpha.Url);
        Assert.Contains("123456789012345680.png", icons.Alpha.Fallback);
        settings.MoveTypeEmojis = false;
        Assert.Null(PortalIconAssets.Build(settings).Types[12].Fallback);
    }

    [Theory]
    [InlineData("https://malicious.example/icon.png")]
    [InlineData("<:evil:1>")]
    [InlineData("<:valid:123456789012345678> <script>")]
    [InlineData("<img src=bad>")]
    [InlineData("⚡")]
    public void ArbitraryIconTextDoesNotBecomeAnImageUrl(string code) => Assert.Null(PortalIconAssets.DiscordImage(code));

    [Fact]
    public void AllCaptureBallsUseDistinctEmbeddedSpritesIncludingHisui()
    {
        Assert.EndsWith("ball-4.png", PortalIconAssets.BallImage(Ball.Poke));
        Assert.EndsWith("ball-28.png", PortalIconAssets.BallImage(Ball.LAPoke));
        Assert.EndsWith("ball-29.png", PortalIconAssets.BallImage(Ball.LAGreat));
        Assert.EndsWith("ball-31.png", PortalIconAssets.BallImage(Ball.LAFeather));
        Assert.Null(PortalIconAssets.BallImage(Ball.None));
        Assert.Null(PortalIconAssets.BallImage((Ball)255));
        var icons = PortalIconAssets.Build(null);
        Assert.All(icons.Balls.Skip(1), AssertOriginalPng);
        Assert.True(PortalIconAssets.TryGetImage(icons.Balls[(int)Ball.Poke].Url!, out var kanto));
        Assert.True(PortalIconAssets.TryGetImage(icons.Balls[(int)Ball.LAPoke].Url!, out var hisui));
        Assert.False(kanto!.SequenceEqual(hisui!));
    }

    [Fact]
    public void GenderAndSpecialMarksAreAvailableWithoutDiscordConfiguration()
    {
        var icons = PortalIconAssets.Build(null);
        Assert.Equal(3, icons.Gender.Length);
        Assert.All(icons.Gender, AssertOriginalPng);
        Assert.All(new[] { icons.Shiny, icons.SquareShiny, icons.Alpha, icons.Gigantamax }, AssertOriginalPng);
        Assert.Null(icons.PlusMove.Url);
    }

    [Theory]
    [InlineData("/trade-icons/pkhex-25.12.21/../type-12.png")]
    [InlineData("/trade-icons/pkhex-25.12.21/unknown.png")]
    [InlineData("/trade-icons/pkhex-25.12.21/type-18.png")]
    [InlineData("/trade-icons/pkhex-25.12.21/type-12.svg")]
    [InlineData("https://example.com/type-12.png")]
    public void AssetLookupOnlyServesExactEmbeddedImages(string path)
    {
        Assert.False(PortalIconAssets.TryGetImage(path, out var image));
        Assert.Null(image);
    }

    private static void AssertOriginalPng(PortalIcon icon)
    {
        Assert.StartsWith(PortalIconAssets.ImageRoot, icon.Url);
        Assert.True(PortalIconAssets.TryGetImage(icon.Url!, out var image));
        Assert.NotNull(image);
        Assert.True(image!.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }));
    }
}
