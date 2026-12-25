using System;
using System.Linq;
using PKHeX.Core;
using SysBot.Pokemon;
using SysBot.Pokemon.Helpers;
using Xunit;

namespace SysBot.Tests;

public class PortalTradeOptionsTests
{
    [Theory]
    [InlineData("specific", PokeRoutineType.LinkTrade, PokeTradeType.Specific, PortalTradePermission.Trade)]
    [InlineData("mystery", PokeRoutineType.LinkTrade, PokeTradeType.Specific, PortalTradePermission.Trade)]
    [InlineData("mysteryEgg", PokeRoutineType.LinkTrade, PokeTradeType.Specific, PortalTradePermission.Trade)]
    [InlineData("clone", PokeRoutineType.Clone, PokeTradeType.Clone, PortalTradePermission.Clone)]
    [InlineData("fixOt", PokeRoutineType.FixOT, PokeTradeType.FixOT, PortalTradePermission.FixOT)]
    [InlineData("batch", PokeRoutineType.Batch, PokeTradeType.Batch, PortalTradePermission.TradePlus)]
    public void OptionsMapToTheCorrectQueueAndPermission(string id, PokeRoutineType routine, PokeTradeType type, PortalTradePermission permission)
    {
        var option = Assert.IsType<PortalTradeOption>(PortalTradeOptions.Find(id));
        Assert.Equal(routine, option.Routine);
        Assert.Equal(type, option.TradeType);
        Assert.Equal(permission, option.Permission);
        Assert.True(PortalTradeOptions.CanService(PokeRoutineType.FlexTrade, routine));
        Assert.True(PortalTradeOptions.CanService(routine, routine));
        Assert.False(PortalTradeOptions.CanService(PokeRoutineType.Idle, routine));
    }

    [Fact]
    public void UnsupportedModesAndDisabledBatchAreNotOffered()
    {
        var settings = new TradeSettings.TradeSettingsCategory { AllowBatchTrades = false, MaxPkmsPerTrade = 999 };
        Assert.Null(PortalTradeOptions.Find("not-a-trade"));
        Assert.DoesNotContain(PortalTradeOptions.ForMode(ProgramMode.SV, settings), x => x.Id == "batch");
        settings.AllowBatchTrades = true;
        Assert.Equal(12, PortalTradeOptions.MaxWebBatch(settings));
        Assert.Contains(PortalTradeOptions.ForMode(ProgramMode.SV, settings), x => x.Id == "batch");
        Assert.DoesNotContain(PortalTradeOptions.ForMode(ProgramMode.LGPE, settings), x => x.Id is "batch" or "mystery" or "mysteryEgg" or "fixOt");
        Assert.DoesNotContain(PortalTradeOptions.ForMode(ProgramMode.PLZA, settings), x => x.Id is "mysteryEgg" or "fixOt");
        Assert.DoesNotContain(PortalTradeOptions.ForMode(ProgramMode.LA, settings), x => x.Id == "mysteryEgg");
    }

    [Fact]
    public void RolePolicyMatchesExistingDiscordSettings()
    {
        var settings = new DiscordSettings();
        Assert.Same(settings.RoleCanTrade, PortalTradeOptions.RoleList(settings, PortalTradePermission.Trade));
        Assert.Same(settings.RoleCanTradePlus, PortalTradeOptions.RoleList(settings, PortalTradePermission.TradePlus));
        Assert.Same(settings.RoleCanClone, PortalTradeOptions.RoleList(settings, PortalTradePermission.Clone));
        Assert.Same(settings.RoleCanFixOT, PortalTradeOptions.RoleList(settings, PortalTradePermission.FixOT));
    }

    [Theory]
    [InlineData(ProgramMode.SWSH)]
    [InlineData(ProgramMode.BDSP)]
    [InlineData(ProgramMode.LA)]
    [InlineData(ProgramMode.SV)]
    [InlineData(ProgramMode.LGPE)]
    [InlineData(ProgramMode.PLZA)]
    public void GameCatalogsContainGameSpecificRoundTrippablePokemon(ProgramMode mode)
    {
        var en = WebPokemonBuilderCatalog.Get(mode, spanish: false);
        var es = WebPokemonBuilderCatalog.Get(mode, spanish: true);
        Assert.True(en.Pokemon.Count > 50);
        Assert.Equal(en.Pokemon.Select(x => x.Value).Order(), es.Pokemon.Select(x => x.Value).Order());
        Assert.All(en.Pokemon, item =>
        {
            var set = new ShowdownSet(item.Value);
            Assert.Equal(item.Species, set.Species);
            Assert.Equal(item.Form, set.Form);
        });
        Assert.Contains(en.Natures, n => n.Value == "Adamant");
        Assert.Contains(es.Natures, n => n.Value == "Adamant" && n.Label != n.Value);
        if (mode is ProgramMode.LGPE or ProgramMode.LA or ProgramMode.PLZA)
            Assert.Empty(en.Abilities);
        if (mode is ProgramMode.LGPE or ProgramMode.LA)
            Assert.Empty(en.Items);
    }
    [Fact]
    public void BuilderCatalogExposesLocalizedTypesGenderStatsAbilitiesAndSprites()
    {
        var en = WebPokemonBuilderCatalog.Get(ProgramMode.SV, spanish: false);
        var es = WebPokemonBuilderCatalog.Get(ProgramMode.SV, spanish: true);
        var pikachu = Assert.Single(en.Pokemon.Where(p => p.Value == "Pikachu"));
        Assert.Equal(new int[] { 12 }, pikachu.Types);
        Assert.Equal(new int[] { 0, 1 }, pikachu.Genders);
        Assert.Equal(new[] { 35, 55, 40, 50, 50, 90 }, pikachu.BaseStats);
        Assert.Contains("Static", pikachu.Abilities);
        Assert.Contains("Lightning Rod", pikachu.Abilities);
        Assert.Equal(2, pikachu.Sprites.Length);
        Assert.All(pikachu.Sprites, sprite => {
            Assert.EndsWith("_n.png", sprite.Normal);
            Assert.EndsWith("_r.png", sprite.Shiny);
        });
        var magnemite = Assert.Single(en.Pokemon.Where(p => p.Value == "Magnemite"));
        Assert.Equal(new int[] { 2 }, magnemite.Genders);
        Assert.Equal(new int[] { 12, 8 }, magnemite.Types);
        Assert.Contains(es.Moves, move => move.Value == "Thunderbolt" && move.Label != move.Value && move.Type == 12);
        Assert.Contains(es.Types, type => type.Value == "Electric" && type.Label != type.Value && type.Type == 12);
        Assert.Contains(en.Types, type => type.Value == "Stellar" && type.Type == 18);
    }

    [Fact]
    public void BuilderShowdownGenderTrainingAndTeraSyntaxRoundTrips()
    {
        var parsed = new ShowdownSet("Pikachu (F) @ Light Ball\nAbility: Static\nLevel: 50\nTera Type: Electric\nEVs: 4 HP / 252 SpA / 252 Spe\nIVs: 0 Atk / 31 Spe\nTimid Nature\n- Thunderbolt");
        Assert.Equal((byte)1, parsed.Gender);
        Assert.Equal(MoveType.Electric, parsed.TeraType);
        Assert.Equal(0, parsed.IVs[1]);
        Assert.Equal(508, parsed.EVs.Sum());
    }

    [Theory]
    [InlineData("Trainer found: **Dai_1.2**.\n **TID**: __000123__\n **SID**: __004321__", "Dai_1.2", "000123", "004321")]
    [InlineData("Entrenador encontrado: **Dai, TID**.\n **TID**: __000123__\n **SID**: __004321__", "Dai, TID", "000123", "004321")]
    [InlineData("Link trade trainer found: Dai_1.2, TID7: 000123, SID7: 004321", "Dai_1.2", "000123", "004321")]
    public void PartnerIdentifierIsNotChangedByLocalization(string text, string name, string tid, string sid)
    {
        Assert.True(PortalTrainerIdentity.TryParse(text, out var partner));
        Assert.Equal((name, tid, sid), partner);
    }
    [Fact]
    public void PortalCancellationTargetsOnlyTheExactPendingRequest()
    {
        var hub = new PokeTradeHub<PK9>(new PokeTradeHubConfig());
        var info = hub.Queues.Info;
        const ulong uid = 987651;
        var detail = new PokeTradeDetail<PK9>(new PK9(), new PokeTradeTrainerInfo("Trainer", uid),
            new PokeTradeLogNotifier<PK9>(), PokeTradeType.Clone, 12345678, uniqueTradeID: 101);
        var entry = new TradeEntry<PK9>(detail, uid, PokeRoutineType.Clone, "Trainer", 101);
        Assert.Equal(QueueResultAdd.Added, info.AddToTradeQueue(entry, uid));
        Assert.Equal(QueueResultRemove.NotInQueue, info.ClearTrade(uid, 102));
        Assert.True(info.IsUserInQueue(uid));
        Assert.Equal(QueueResultRemove.Removed, info.ClearTrade(uid, 101));
        Assert.False(info.IsUserInQueue(uid));
    }

    [Fact]
    public void ClaimedBatchPreventsSecondRequestEvenWhenContainerIsRemovedFromTracking()
    {
        var hub = new PokeTradeHub<PK9>(new PokeTradeHubConfig());
        var info = hub.Queues.Info;
        const ulong uid = 987652;
        var trader = new PokeTradeTrainerInfo("Trainer", uid);
        var candidate = new PK9 { Species = 25 };
        var detail = new PokeTradeDetail<PK9>(candidate, trader, new PokeTradeLogNotifier<PK9>(),
            PokeTradeType.Batch, 12345678, totalBatchTrades: 2, uniqueTradeID: 201)
        {
            BatchTrades = [candidate, new PK9 { Species = 133 }]
        };
        var entry = new TradeEntry<PK9>(detail, uid, PokeRoutineType.Batch, "Trainer", 201);
        Assert.Equal(QueueResultAdd.Added, info.AddToTradeQueue(entry, uid));
        Assert.True(hub.Queues.TryDequeue(PokeRoutineType.Batch, out var actual, out _, "Test bot"));
        Assert.Same(detail, actual);
        try
        {
            info.Remove(entry);
            Assert.True(info.IsUserInQueue(uid));
            var duplicate = new PokeTradeDetail<PK9>(candidate, trader, new PokeTradeLogNotifier<PK9>(),
                PokeTradeType.Specific, 12345678, uniqueTradeID: 202);
            Assert.Equal(QueueResultAdd.AlreadyInQueue,
                info.AddToTradeQueue(new TradeEntry<PK9>(duplicate, uid, PokeRoutineType.LinkTrade, "Trainer", 202), uid));
        }
        finally { hub.Queues.BatchTracker.ReleaseBatch(uid, 201); }
        Assert.False(info.IsUserInQueue(uid));
    }
}
