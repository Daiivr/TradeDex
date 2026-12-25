using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using PKHeX.Core;
using SysBot.Pokemon;
using SysBot.Pokemon.Localization;
using SysBot.Pokemon.Twitch;
using Xunit;

namespace SysBot.Tests;

[CollectionDefinition("Application language", DisableParallelization = true)]
public class ApplicationLanguageCollection { }

[Collection("Application language")]
public class TwitchLocalizationTests : IDisposable
{
    private readonly AppLanguage previous = AppLocalization.Language;
    public void Dispose() => AppLocalization.SetLanguage(previous);

    private static PokeTradeHub<PK9> ReadyHub()
    {
        var hub = new PokeTradeHub<PK9>(new PokeTradeHubConfig());
        var state = new PokeBotState { InitialRoutine = PokeRoutineType.FlexTrade };
        state.Initialize();
        state.IterateNextRoutine();
        hub.Bots.Add(new PokeTradeBotSV(hub, state));
        return hub;
    }

    [Fact]
    public void SelectedLanguageIsUsedForWholeQueueFlowAndChangesWithoutRestart()
    {
        var hub = ReadyHub();
        hub.Config.Twitch.SudoList = "viewer";
        using var bot = new TwitchBot<PK9>(hub);
        var msg = new TwitchMessage(20, "viewer", "Viewer", "$help", false, false, false);
        AppLocalization.SetLanguage(AppLanguage.English);
        Assert.StartsWith("Use $trade", bot.HandleMessage(msg));
        Assert.Equal("You are not currently in the queue.", bot.HandleMessage(msg with { Text = "$queue" }));
        Assert.Equal("@viewer: Invalid or empty Pokémon Showdown set.", bot.HandleMessage(msg with { Text = "$trade" }));
        AppLocalization.SetLanguage(AppLanguage.Spanish);
        Assert.StartsWith("Usa $trade", bot.HandleMessage(msg));
        Assert.Equal("Actualmente no estás en la cola.", bot.HandleMessage(msg with { Text = "$cola" }));
        Assert.Equal("@viewer: El set de Pokémon Showdown está vacío o no es válido.", bot.HandleMessage(msg with { Text = "$trade" }));
        bot.StorePending(new TwitchQueue<PK9>(new PK9 { Species = 25 }, new PokeTradeTrainerInfo("Viewer", 20), "viewer", false));
        Assert.Contains("Envía exactamente ocho dígitos", bot.HandleMessage(msg with { Text = "12", Whisper = true }));
        var queued = bot.HandleMessage(msg with { Text = "0012 3456", Whisper = true });
        Assert.StartsWith("Solicitud añadida a la cola de intercambios. Posición:", queued);
        Assert.DoesNotContain("0012 3456", queued);
        Assert.NotNull(hub.Queues.Info.GetDetail(20));
        Assert.True(hub.Queues.Info.GetDetail(20)!.Trade.IsFavored); // upstream sudo preference
        Assert.StartsWith("Posición:", bot.HandleMessage(msg with { Text = "$cola" }));
        Assert.Equal("Tu código de intercambio es 0012 3456.", bot.HandleMessage(msg with { Text = "$código", Whisper = true }));
        Assert.DoesNotContain("0012 3456", bot.HandleMessage(msg with { Text = "$código" }));
        AppLocalization.SetLanguage(AppLanguage.English);
        Assert.StartsWith("Position:", bot.HandleMessage(msg with { Text = "$queue" }));
        Assert.DoesNotContain("Posición", bot.HandleMessage(msg with { Text = "$queue" }));
        Assert.Equal("Your trade code is 0012 3456.", bot.HandleMessage(msg with { Text = "$code", Whisper = true }));
        Assert.Equal("Removed you from the queue.", bot.HandleMessage(msg with { Text = "$cancel" }));
        Assert.Equal(0, hub.Queues.Info.Count);
    }

    [Fact]
    public void ValidShowdownTradeActuallyGeneratesAndQueuesPokemon()
    {
        AppLocalization.SetLanguage(AppLanguage.English);
        var hub = ReadyHub();
        AutoLegalityWrapper.EnsureInitialized(hub.Config.Legality);
        using var bot = new TwitchBot<PK9>(hub);
        var message = new TwitchMessage(45, "viewer", "Viewer", "$trade Pikachu Ability: Static Level: 50 - Thunderbolt", false, false, false);
        var pending = bot.HandleMessage(message);
        Assert.Contains("Added to the waiting list", pending);
        // Upstream permits replacing a pending request with a newly valid set.
        Assert.Contains("Added to the waiting list", bot.HandleMessage(message with { Text = "$trade Eevee Ability: Run Away Level: 50 - Tackle" }));
        Assert.Contains("Added to the trade queue", bot.HandleMessage(message with { Text = "1234 5678", Whisper = true }));
        var trade = hub.Queues.Info.GetDetail(45);
        Assert.NotNull(trade);
        Assert.Equal((ushort)133, trade.Trade.TradeData.Species);
        Assert.True(new LegalityAnalysis(trade.Trade.TradeData).Valid);
        Assert.Equal(12345678, trade.Trade.Code);
    }

    [Theory]
    [InlineData(AppLanguage.English, "Trade finished", "Trade canceled", "Initializing your trade")]
    [InlineData(AppLanguage.Spanish, "Intercambio completado", "Intercambio cancelado", "Preparando tu intercambio")]
    public void LifecycleNotificationsAreBilingualAndPrivateCodesStayPrivate(AppLanguage language, string finished, string canceled, string initializing)
    {
        AppLocalization.SetLanguage(language);
        var hub = ReadyHub();
        var settings = hub.Config.Twitch;
        settings.TradeFinishDestination = TwitchMessageDestination.Channel;
        settings.TradeStartDestination = TwitchMessageDestination.Channel;
        settings.NotifyDestination = TwitchMessageDestination.Channel;
        var sent = new List<(string Message, TwitchMessageDestination Destination)>();
        var trainer = new PokeTradeTrainerInfo("SomeUser", 20);
        var pk = new PK9 { Species = 25 };
        var notifier = new TwitchTradeNotifier<PK9>(pk, trainer, settings, (text, dest) => sent.Add((text, dest)));
        var detail = new PokeTradeDetail<PK9>(pk, trainer, notifier, PokeTradeType.Specific, 12345678);
        notifier.TradeInitialize(null!, detail);
        Assert.Contains(initializing, sent[0].Message);
        Assert.DoesNotContain("1234 5678", sent[0].Message);
        notifier.SendNotification(null!, detail, "Code 12345678 / 1234 5678");
        Assert.DoesNotContain("12345678", sent[1].Message);
        Assert.DoesNotContain("1234 5678", sent[1].Message);
        settings.TradeStartDestination = TwitchMessageDestination.Whisper;
        notifier.TradeInitialize(null!, detail);
        Assert.Contains("1234 5678", sent[2].Message);
        Assert.Equal(TwitchMessageDestination.Whisper, sent[2].Destination);
        notifier.TradeCanceled(null!, detail, PokeTradeResult.TrainerTooSlow);
        Assert.Contains(canceled, sent[3].Message);
        Assert.DoesNotContain("TrainerTooSlow", sent[3].Message);
        notifier.TradeFinished(null!, detail, pk);
        Assert.Contains(finished, sent[4].Message);
    }

    [Fact]
    public void EveryTwitchKeyHasBothTranslations()
    {
        foreach (var field in typeof(TwitchLocalizationKeys).GetFields())
        {
            var key = (string)field.GetRawConstantValue()!;
            AppLocalization.SetLanguage(AppLanguage.English);
            var en = AppLocalization.Get(key);
            AppLocalization.SetLanguage(AppLanguage.Spanish);
            var es = AppLocalization.Get(key);
            Assert.NotEqual(key, en);
            Assert.NotEqual(key, es);
            Assert.NotEqual(en, es);
        }
    }

    [Fact]
    public void SingleLineSetSupportsUpstreamFriendshipField()
    {
        var set = ShowdownUtil.ConvertToShowdown("Pikachu Ability: Static Level: 50 Friendship: 200 - Thunderbolt");
        Assert.NotNull(set);
        Assert.Equal((ushort)25, set.Species);
        Assert.Equal(50, set.Level);
        Assert.Empty(set.InvalidLines);
    }

    [Fact]
    public async Task CurrentTwitchApiSubscribesAndRoutesWhispersPrivately()
    {
        AppLocalization.SetLanguage(AppLanguage.English);
        var paths = new List<string>();
        using var transport = new TwitchTransport(new TwitchSettings { Username = "bot", Channel = "channel", Token = "oauth:test-token" }, new MockHandler(async (request, ct) =>
        {
            var uri = request.RequestUri!;
            paths.Add(uri.PathAndQuery);
            if (uri.Host == "id.twitch.tv")
            {
                Assert.Equal("OAuth", request.Headers.Authorization!.Scheme);
                return Json("""{"login":"bot","client_id":"client","user_id":"10","scopes":["user:read:chat","user:write:chat","user:manage:whispers"]}""");
            }
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal("test-token", request.Headers.Authorization.Parameter);
            Assert.Contains("client", request.Headers.GetValues("Client-Id"));
            if (uri.AbsolutePath == "/helix/users") return Json("""{"data":[{"id":"30"}]}""");
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            if (uri.AbsolutePath == "/helix/eventsub/subscriptions")
            {
                Assert.Equal("websocket", body.RootElement.GetProperty("transport").GetProperty("method").GetString());
                Assert.Equal("10", body.RootElement.GetProperty("condition").GetProperty("user_id").GetString());
                return new HttpResponseMessage(HttpStatusCode.Accepted);
            }
            if (uri.AbsolutePath == "/helix/whispers")
            {
                Assert.Equal("?from_user_id=10&to_user_id=20", uri.Query);
                Assert.Equal("1234 5678", body.RootElement.GetProperty("message").GetString());
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
            Assert.Equal("/helix/chat/messages", uri.AbsolutePath);
            Assert.Equal("30", body.RootElement.GetProperty("broadcaster_id").GetString());
            Assert.Equal("10", body.RootElement.GetProperty("sender_id").GetString());
            Assert.Equal("Connected!", body.RootElement.GetProperty("message").GetString());
            return Json("""{"data":[{"is_sent":true}]}""");
        }));
        await transport.ValidateAsync(CancellationToken.None);
        await transport.ResolveChannelAsync(CancellationToken.None);
        await transport.SubscribeAsync("channel.chat.message", new { broadcaster_user_id = "30", user_id = "10" }, "session", CancellationToken.None);
        await transport.SubscribeAsync("user.whisper.message", new { user_id = "10" }, "session", CancellationToken.None);
        await transport.SendAsync("1234 5678", 20, CancellationToken.None);
        await transport.SendAsync("Connected!", null, CancellationToken.None);
        Assert.Equal(6, paths.Count);
        Assert.Equal("/helix/whispers?from_user_id=10&to_user_id=20", paths[4]);
    }

    private static HttpResponseMessage Json(string content) => new(HttpStatusCode.OK) { Content = new StringContent(content) };
    private sealed class MockHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
    }
}
