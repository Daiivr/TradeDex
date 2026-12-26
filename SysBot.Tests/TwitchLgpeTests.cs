using System;
using System.Collections.Generic;
using System.Linq;
using PKHeX.Core;
using SysBot.Pokemon;
using SysBot.Pokemon.Localization;
using SysBot.Pokemon.Twitch;
using Xunit;

namespace SysBot.Tests;

[Collection("Application language")]
public class TwitchLgpeTests : IDisposable
{
    private readonly AppLanguage previous = AppLocalization.Language;
    public TwitchLgpeTests() => AppLocalization.SetLanguage(AppLanguage.English);
    public void Dispose() => AppLocalization.SetLanguage(previous);

    private static PokeTradeHub<PB7> ReadyHub()
    {
        var hub = new PokeTradeHub<PB7>(new PokeTradeHubConfig());
        var state = new PokeBotState { InitialRoutine = PokeRoutineType.FlexTrade };
        state.Initialize();
        state.IterateNextRoutine();
        hub.Bots.Add(new PokeTradeBotLGPE(hub, state)); // No Switch connection.
        return hub;
    }

    [Theory]
    [InlineData(" Pikachu eevee BULBASAUR ")]
    [InlineData("Pikachu, Eevee, Bulbasaur")]
    [InlineData("Pikachu/Eevee / Bulbasaur")]
    public void ExactlyThreeNamesAreParsedInOrder(string input)
    {
        Assert.True(TwitchPictocode.TryParse(input, out var code));
        Assert.Equal(new[] { Pictocodes.Pikachu, Pictocodes.Eevee, Pictocodes.Bulbasaur }, code);
    }

    [Fact]
    public void AllTenNamesAndRepeatedPictogramsAreValid()
    {
        foreach (var pictogram in Enum.GetValues<Pictocodes>())
        {
            Assert.True(TwitchPictocode.TryParse($"{pictogram} {pictogram} {pictogram}", out var code));
            Assert.Equal(Enumerable.Repeat(pictogram, 3), code);
        }
    }

    [Theory]
    [InlineData("Pikachu")]
    [InlineData("Pikachu Eevee")]
    [InlineData("Pikachu Eevee Bulbasaur Charmander")]
    [InlineData("Pikachu Eevee Mew")]
    [InlineData("0 1 2")]
    [InlineData("Pikachu,1,Eevee")]
    [InlineData("Pikachu,, Eevee, Bulbasaur")]
    [InlineData("Pikachu Eevee Bulbasaur,")]
    [InlineData("$code Pikachu Eevee Bulbasaur")]
    [InlineData("0000 1234")]
    public void InvalidCodesAreNotAccepted(string input)
    {
        Assert.False(TwitchPictocode.TryParse(input, out var code));
        Assert.Null(code);
    }

    [Fact]
    public void RealShowdownRequestQueuesLgpeOnlyAfterMatchingPrivatePictograms()
    {
        var hub = ReadyHub();
        AutoLegalityWrapper.EnsureInitialized(hub.Config.Legality);
        using var bot = new TwitchBot<PB7>(hub);
        var viewer = new TwitchMessage(92, "viewer", "Viewer", "$trade Pikachu Level: 50 - Thunderbolt", false, false, false);
        Assert.Contains("three Let's Go trade pictograms", bot.HandleMessage(viewer));
        Assert.Contains("three Let's Go trade pictograms", bot.HandleMessage(viewer with { Text = "$queue" }));
        Assert.Contains("three Let's Go pictogram names", bot.HandleMessage(viewer with { Text = "1234 5678", Whisper = true }));
        const string privateCode = "Diglett Rattata Squirtle";
        Assert.Empty(bot.HandleMessage(viewer with { Text = privateCode }));
        Assert.Contains("No pending request", bot.HandleMessage(viewer with { UserId = 93, Text = privateCode, Whisper = true }));
        Assert.Equal(0, hub.Queues.Info.Count);
        var queued = bot.HandleMessage(viewer with { Text = privateCode, Whisper = true });
        Assert.Contains("Added to the trade queue", queued);
        Assert.DoesNotContain("Diglett", queued);
        Assert.DoesNotContain("Rattata", queued);
        Assert.DoesNotContain("Squirtle", queued);
        var entry = hub.Queues.Info.GetDetail(92);
        Assert.NotNull(entry);
        Assert.Equal(new[] { Pictocodes.Diglett, Pictocodes.Rattata, Pictocodes.Squirtle }, entry.Trade.LGPETradeCode);
        Assert.True(new LegalityAnalysis(entry.Trade.TradeData).Valid);
        Assert.Equal((ushort)25, entry.Trade.TradeData.Species);
        Assert.Equal("Your pictogram code is Diglett, Rattata, Squirtle.", bot.HandleMessage(viewer with { Text = "$code", Whisper = true }));
        Assert.Contains("privacy", bot.HandleMessage(viewer with { Text = "$code" }));
        Assert.Contains("No pending request", bot.HandleMessage(viewer with { Text = privateCode, Whisper = true }));
        Assert.Equal(1, hub.Queues.Info.Count);
        AppLocalization.SetLanguage(AppLanguage.Spanish);
        Assert.StartsWith("Posición:", bot.HandleMessage(viewer with { Text = "$cola" }));
        Assert.Equal("Tu código de pictogramas es Diglett, Rattata, Squirtle.", bot.HandleMessage(viewer with { Text = "$código", Whisper = true }));
        Assert.DoesNotContain("Diglett", bot.HandleMessage(viewer with { Text = "$código" }));
        Assert.Equal("Se eliminó tu solicitud de la cola.", bot.HandleMessage(viewer with { Text = "$cancelar" }));
        Assert.Equal(0, hub.Queues.Info.Count);
    }

    [Fact]
    public void SpanishHelpAndInvalidPendingWhisperRespectLanguageSelection()
    {
        AppLocalization.SetLanguage(AppLanguage.Spanish);
        var hub = ReadyHub();
        using var bot = new TwitchBot<PB7>(hub);
        bot.StorePending(new TwitchQueue<PB7>(new PB7 { Species = 25 }, new PokeTradeTrainerInfo("Viewer", 20), "viewer", false));
        var message = new TwitchMessage(20, "viewer", "Viewer", "$help", false, false, false);
        Assert.Contains("tres pictogramas", bot.HandleMessage(message));
        Assert.Contains("tres pictogramas", bot.HandleMessage(message with { Text = "$cola" }));
        Assert.Contains("exactamente tres nombres", bot.HandleMessage(message with { Text = "Pikachu Eevee", Whisper = true }));
        Assert.Contains("Solicitud añadida a la cola", bot.HandleMessage(message with { Text = "Caterpie Caterpie Pidgey", Whisper = true }));
        Assert.Equal("Tu código de pictogramas es Caterpie, Caterpie, Pidgey.", bot.HandleMessage(message with { Text = "$código", Whisper = true }));
    }

    [Theory]
    [InlineData(AppLanguage.English, "Your pictogram code is")]
    [InlineData(AppLanguage.Spanish, "Tu código de pictogramas es")]
    public void NotifierNeverPublishesCodeAndPrivateLifecycleUsesPictograms(AppLanguage language, string codeLabel)
    {
        AppLocalization.SetLanguage(language);
        var hub = ReadyHub();
        var settings = hub.Config.Twitch;
        settings.TradeStartDestination = TwitchMessageDestination.Channel;
        settings.TradeSearchDestination = TwitchMessageDestination.Channel;
        settings.NotifyDestination = TwitchMessageDestination.Channel;
        var sent = new List<(string Message, TwitchMessageDestination Destination)>();
        var trainer = new PokeTradeTrainerInfo("Viewer", 20);
        var pk = new PB7 { Species = 25 };
        var notifier = new TwitchTradeNotifier<PB7>(pk, trainer, settings, (text, dest) => sent.Add((text, dest)));
        var detail = new PokeTradeDetail<PB7>(pk, trainer, notifier, PokeTradeType.Specific, 0, lgcode: [Pictocodes.Diglett, Pictocodes.Rattata, Pictocodes.Squirtle]);
        var routine = Assert.IsType<PokeTradeBotLGPE>(hub.Bots.ToArray().Single());
        notifier.TradeInitialize(routine, detail);
        notifier.TradeSearching(routine, detail);
        notifier.SendNotification(null!, detail, "DIGLETT / rattata / Squirtle; Diglett → Rattata → Squirtle");
        Assert.All(sent, message =>
        {
            Assert.Equal(TwitchMessageDestination.Channel, message.Destination);
            Assert.DoesNotContain("Diglett", message.Message, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Rattata", message.Message, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Squirtle", message.Message, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("0000 0000", message.Message);
        });
        Assert.Contains("[***]", sent[2].Message);
        settings.TradeStartDestination = TwitchMessageDestination.Whisper;
        settings.TradeSearchDestination = TwitchMessageDestination.Whisper;
        notifier.TradeInitialize(routine, detail);
        notifier.TradeSearching(routine, detail);
        Assert.All(sent.Skip(3), message =>
        {
            Assert.Equal(TwitchMessageDestination.Whisper, message.Destination);
            Assert.Contains(codeLabel, message.Message);
            Assert.Contains("Diglett, Rattata, Squirtle", message.Message);
            Assert.DoesNotContain("0000 0000", message.Message);
        });
    }
}
