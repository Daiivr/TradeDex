using System.Linq;
using PKHeX.Core;
using SysBot.Pokemon;
using SysBot.Pokemon.Helpers;
using Xunit;

namespace SysBot.Tests;

public class PortalIconAssetsTests
{
    [Fact]
    public void EveryCanonicalTypeHasTheOriginalMoveAndTeraArtwork()
    {
        var icons = PortalIconAssets.Build(null);
        Assert.Equal(19, icons.Types.Length);
        Assert.Equal(19, icons.Tera.Length);
        Assert.EndsWith("teraicons/icon1/electric.png", icons.Types[(int)MoveType.Electric].Url);
        Assert.EndsWith("teraicons/icon1/normal.png", icons.Types[0].Url);
        Assert.EndsWith("teraicons/icon1/stellar.png", icons.Types[18].Url);
        Assert.EndsWith("teraicons/icon2/electric_tera.png", icons.Tera[(int)MoveType.Electric].Url);
        Assert.EndsWith("teraicons/icon2/stellar_type.png", icons.Tera[18].Url);
        Assert.All(icons.Types.Concat(icons.Tera), icon => Assert.StartsWith(PortalIconAssets.SpriteRoot, icon.Url));
    }

    [Fact]
    public void ExactConfiguredDiscordEmojiOverridesOnlyItsOwnTypeAndRetainsOriginalArtworkFallback()
    {
        var settings = new TradeSettings.TradeEmbedSettingsCategory();
        var electric = settings.CustomTypeEmojis.First(x => x.MoveType == TradeSettings.MoveType.Electric);
        electric.EmojiCode = "<:electric:123456789012345678>";
        var tera = settings.TeraTypeEmojis.First(x => x.MoveType == TradeSettings.MoveType.Electric);
        tera.EmojiCode = "<a:tera_electric:987654321098765432>";
        settings.GenderEmojis.MaleEmoji.EmojiString = "<:male:123456789012345679>";
        settings.SpecialMarksEmojis.AlphaPLAEmoji.EmojiString = "<:alpha:123456789012345680>";
        var icons = PortalIconAssets.Build(settings);
        Assert.Equal("https://cdn.discordapp.com/emojis/123456789012345678.png?size=64&quality=lossless", icons.Types[12].Url);
        Assert.EndsWith("teraicons/icon1/electric.png", icons.Types[12].Fallback);
        Assert.Equal("https://cdn.discordapp.com/emojis/987654321098765432.gif?size=64&quality=lossless", icons.Tera[12].Url);
        Assert.EndsWith("teraicons/icon2/electric_tera.png", icons.Tera[12].Fallback);
        Assert.EndsWith("teraicons/icon1/fire.png", icons.Types[9].Url);
        Assert.Contains("123456789012345679.png", icons.Gender[0].Url);
        Assert.Contains("123456789012345680.png", icons.Alpha.Url);
        Assert.EndsWith("alpha.png", icons.Alpha.Fallback);
        settings.MoveTypeEmojis = false;
        Assert.EndsWith("teraicons/icon1/electric.png", PortalIconAssets.Build(settings).Types[12].Url);
    }

    [Theory]
    [InlineData("https://malicious.example/icon.png")]
    [InlineData("<:evil:1>")]
    [InlineData("<:valid:123456789012345678> <script>")]
    [InlineData("<img src=bad>")]
    [InlineData("⚡")]
    public void ArbitraryIconTextDoesNotBecomeAnImageUrl(string code) => Assert.Null(PortalIconAssets.DiscordImage(code));

    [Fact]
    public void CaptureBallUsesTheSameDiscordSpriteRepositoryIncludingDistinctHisuiBall()
    {
        Assert.EndsWith("28x28/pokeball.png", PortalIconAssets.BallImage(Ball.Poke));
        Assert.EndsWith("128x128/lapokeball.png", PortalIconAssets.BallImage(Ball.LAPoke));
        Assert.EndsWith("28x28/lagreatball.png", PortalIconAssets.BallImage(Ball.LAGreat));
        Assert.EndsWith("28x28/featherball.png", PortalIconAssets.BallImage(Ball.LAFeather));
        Assert.Null(PortalIconAssets.BallImage(Ball.None));
        Assert.Null(PortalIconAssets.BallImage((Ball)255));
    }
}
