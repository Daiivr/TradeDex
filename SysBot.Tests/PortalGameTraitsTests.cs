using PKHeX.Core;
using SysBot.Pokemon;
using SysBot.Pokemon.Helpers;
using Xunit;

namespace SysBot.Tests;

public class PortalGameTraitsTests
{
    [Fact]
    public void HisuiEffortLevelsAccountForIVBiasAndRequireActualAlpha()
    {
        Assert.True(PortalGameTraits.TryParse("Pikachu\nAlpha: Yes\nEffort Levels: 10 HP / 7 Atk / 3 Spe", ProgramMode.LA, out var set, out var traits));
        Assert.Contains("Alpha: Yes", set);
        Assert.DoesNotContain("Effort Levels", set);
        var pk = new PA8 { Species = 25, IV_HP = 31, IV_ATK = 0, IV_SPE = 31, IsAlpha = true };
        Assert.True(traits.TryApply(pk));
        Assert.Equal(7, pk.GV_HP);
        Assert.Equal(7, pk.GV_ATK);
        Assert.Equal(0, pk.GV_SPE);
        Assert.Equal(10, PortalGameTraits.EffortLevels(pk)[0]);
        Assert.Equal(7, PortalGameTraits.EffortLevels(pk)[1]);
        pk.IsAlpha = false;
        Assert.False(traits.TryApply(pk));
        Assert.True(PortalGameTraits.TryParse("Pikachu\nEffort Levels: 2 HP", ProgramMode.LA, out _, out traits));
        Assert.False(traits.TryApply(pk)); // IV 31 already confers a starting level of 3.
        Assert.True(PortalGameTraits.TryParse("Pikachu\nAlpha: No", ProgramMode.LA, out _, out traits));
        Assert.True(traits.TryApply(pk));
    }

    [Fact]
    public void LetsGoAwakeningValuesAndFriendshipAreTyped()
    {
        Assert.True(PortalGameTraits.TryParse("Pikachu\nAwakening Values: 200 HP / 60 SpA\nPortal Friendship: 220", ProgramMode.LGPE, out var set, out var traits));
        Assert.Contains("Happiness: 220", set);
        Assert.DoesNotContain("Awakening Values:", set);
        var pk = new PB7 { Species = 25, IV_HP = 31 };
        Assert.True(traits.TryApply(pk));
        Assert.Equal(200, pk.AV_HP);
        Assert.Equal(60, pk.AV_SPA);
        Assert.Equal(220, pk.CurrentFriendship);
    }

    [Fact]
    public void GalarDynamaxAndGmaxAndPaldeaScaleAreApplied()
    {
        Assert.True(PortalGameTraits.TryParse("Pikachu\nGigantamax: Yes\nDynamax Level: 5", ProgramMode.SWSH, out var set, out var traits));
        Assert.Contains("Gigantamax: Yes", set);
        var pk = new PK8 { Species = 25 };
        Assert.True(traits.TryApply(pk));
        Assert.Equal(5, pk.DynamaxLevel);
        Assert.True(pk.CanGigantamax);
        Assert.True(PortalGameTraits.TryParse("Pikachu\nGigantamax: No\nDynamax Level: 0", ProgramMode.SWSH, out _, out traits));
        Assert.True(traits.TryApply(pk));
        Assert.False(pk.CanGigantamax);
        Assert.Equal(0, pk.DynamaxLevel);
        Assert.True(PortalGameTraits.TryParse("Pikachu\nPortal Scale: 255", ProgramMode.SV, out _, out traits));
        var sv = new PK9 { Species = 25 };
        Assert.True(traits.TryApply(sv));
        Assert.Equal(255, sv.Scale);
        Assert.True(PortalGameTraits.TryParse("Pikachu\nAlpha: No\nPortal Scale: 24", ProgramMode.PLZA, out _, out traits));
        var za = new PA9 { Species = 25 };
        Assert.True(traits.TryApply(za));
        Assert.Equal(24, za.Scale);
    }

    [Fact]
    public void SinnohContestAndCaptureBallUseExplicitValues()
    {
        Assert.True(PortalGameTraits.TryParse("Pikachu\nContest Stats: 100 Cool / 90 Beauty / 55 Sheen\nCapture Ball: Poke", ProgramMode.BDSP, out var set, out var traits));
        Assert.Contains("Ball: Poke", set);
        var pk = new PB8 { Species = 25, Ball = (byte)Ball.Poke };
        Assert.True(traits.TryApply(pk));
        Assert.Equal(100, pk.ContestCool);
        Assert.Equal(90, pk.ContestBeauty);
        Assert.Equal(55, pk.ContestSheen);
        pk.Ball = (byte)Ball.Great;
        Assert.True(traits.TryApply(pk));
        Assert.Equal((byte)Ball.Poke, pk.Ball);
    }

    [Theory]
    [InlineData(ProgramMode.SV, "Effort Levels: 10 HP")]
    [InlineData(ProgramMode.LA, "Effort Levels: 11 HP")]
    [InlineData(ProgramMode.LA, "Effort Levels: 5 HP / 6 HP")]
    [InlineData(ProgramMode.LGPE, "Awakening Values: 201 HP")]
    [InlineData(ProgramMode.BDSP, "Contest Stats: 256 Cool")]
    [InlineData(ProgramMode.SV, "Portal Scale: -1")]
    [InlineData(ProgramMode.LA, "Capture Ball: Poke")]
    [InlineData(ProgramMode.LA, "Alpha: Maybe")]
    [InlineData(ProgramMode.SWSH, "Dynamax Level: 11")]
    [InlineData(ProgramMode.SV, "Portal Friendship: 256")]
    public void InvalidOrCrossGameTypedFeaturesAreRejected(ProgramMode mode, string value) =>
        Assert.False(PortalGameTraits.TryParse("Pikachu\n" + value, mode, out _, out _));

    [Fact]
    public void BallCatalogUsesNativeHisuiBallsAndLocalizedLabels()
    {
        var hisui = WebPokemonBuilderCatalog.Get(ProgramMode.LA, true);
        Assert.Contains(hisui.Balls, b => b.Value == "LAFeather" && b.Label == "Pluma Ball");
        Assert.DoesNotContain(hisui.Balls, b => b.Value == "Poke");
        Assert.Contains(WebPokemonBuilderCatalog.Get(ProgramMode.SV, true).Balls, b => b.Value == "Great" && b.Label == "Super Ball");
    }
    [Fact]
    public void GeneratedHisuiAlphaCanReceiveLegalEffortLevels()
    {
        Assert.True(PortalGameTraits.TryParse("Pikachu\nLevel: 60\nAlpha: Yes\nEffort Levels: 10 HP / 10 Atk / 10 Def / 10 SpA / 10 SpD / 10 Spe", ProgramMode.LA, out var text, out var traits));
        AutoLegalityWrapper.EnsureInitialized(new Pokemon.LegalitySettings());
        var sav = AutoLegalityWrapper.GetTrainerInfo<PA8>();
        var pk = Assert.IsType<PA8>(sav.GetLegal(AutoLegalityWrapper.GetTemplate(new ShowdownSet(text)), out var result));
        Assert.Equal("Regenerated",result);
        Assert.True(traits.TryApply(pk));
        pk.RefreshChecksum();
        Assert.True(new LegalityAnalysis(pk).Valid, new LegalityAnalysis(pk).Report());
        Assert.True(pk.IsAlpha);
        Assert.All(PortalGameTraits.EffortLevels(pk), value => Assert.Equal(10,value));
    }

    [Fact]
    public void GeneratedLetsGoPokemonCanReceiveLegalAwakeningValues()
    {
        Assert.True(PortalGameTraits.TryParse("Pikachu\nLevel: 50\nAwakening Values: 200 HP / 200 Atk / 200 Def / 200 SpA / 200 SpD / 200 Spe", ProgramMode.LGPE, out var text, out var traits));
        AutoLegalityWrapper.EnsureInitialized(new Pokemon.LegalitySettings());
        var sav = AutoLegalityWrapper.GetTrainerInfo<PB7>();
        var pk = Assert.IsType<PB7>(sav.GetLegal(AutoLegalityWrapper.GetTemplate(new ShowdownSet(text)), out var result));
        Assert.Equal("Regenerated",result);
        Assert.True(traits.TryApply(pk));
        pk.RefreshChecksum();
        Assert.True(new LegalityAnalysis(pk).Valid, new LegalityAnalysis(pk).Report());
        Assert.All(PortalGameTraits.AwakeningValues(pk), value => Assert.Equal(200,value));
    }
}
