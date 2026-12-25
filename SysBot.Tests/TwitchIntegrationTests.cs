using System;
using System.Text.Json;
using SysBot.Pokemon.Localization;
using PKHeX.Core;
using SysBot.Pokemon;
using SysBot.Pokemon.Twitch;
using Xunit;

namespace SysBot.Tests;

[Collection("Application language")]
public class TwitchIntegrationTests : IDisposable
{
    private readonly AppLanguage previous = AppLocalization.Language;
    public TwitchIntegrationTests() => AppLocalization.SetLanguage(AppLanguage.English);
    public void Dispose() => AppLocalization.SetLanguage(previous);

    [Theory]
    [InlineData("12345678", 12345678)]
    [InlineData("0000 0123", 123)]
    [InlineData("00000000", 0)]
    public void ParsesExactNumericCodes(string text, int expected)
    {
        Assert.True(TwitchBot<PK9>.TryParseCode(text, out var code));
        Assert.Equal(expected, code);
    }

    [Theory]
    [InlineData("1234567")]
    [InlineData("123456789")]
    [InlineData("1234-5678")]
    [InlineData("１２３４５６７８")]
    [InlineData("$code 12345678")]
    public void RejectsMalformedCodes(string text) => Assert.False(TwitchBot<PK9>.TryParseCode(text, out _));

    [Fact]
    public void UnconfiguredTwitchDoesNotStart()
    {
        Assert.Null(TwitchBot<PK9>.StartConfigured(new PokeTradeHub<PK9>(new PokeTradeHubConfig())));
    }

    [Fact]
    public void PrivateCodeAndPublicChatAreSeparate()
    {
        using var bot = new TwitchBot<PK9>(new PokeTradeHub<PK9>(new PokeTradeHubConfig()));
        var msg = new TwitchMessage(10, "viewer", "Viewer", "12345678", false, false, false);
        Assert.Empty(bot.HandleMessage(msg));
        Assert.Contains("No pending request", bot.HandleMessage(msg with { Whisper = true }));
        Assert.Contains("privacy", bot.HandleMessage(msg with { Text = "$code" }));
        Assert.Contains("sudo", bot.HandleMessage(msg with { Text = "$tca" }));
    }

    [Fact]
    public void OnlyMatchingWhisperMovesPendingRequestToRealQueue()
    {
        var hub = new PokeTradeHub<PK9>(new PokeTradeHubConfig());
        var state = new PokeBotState { InitialRoutine = PokeRoutineType.FlexTrade };
        state.Initialize();
        state.IterateNextRoutine();
        hub.Bots.Add(new PokeTradeBotSV(hub, state)); // construction only; no Switch connection
        using var bot = new TwitchBot<PK9>(hub);
        bot.StorePending(new TwitchQueue<PK9>(new PK9 { Species = 25 }, new PokeTradeTrainerInfo("Viewer", 20), "viewer", true));
        var message = new TwitchMessage(20, "viewer", "Viewer", "0000 1234", false, false, true);
        Assert.Empty(bot.HandleMessage(message));
        Assert.Contains("No pending request", bot.HandleMessage(message with { UserId = 21, Whisper = true }));
        Assert.Equal(0, hub.Queues.Info.Count);
        Assert.Contains("Added", bot.HandleMessage(message with { Whisper = true }));
        var entry = hub.Queues.Info.GetDetail(20);
        Assert.NotNull(entry);
        Assert.Equal(1234, entry.Trade.Code);
        Assert.Equal(entry.UniqueTradeID, entry.Trade.UniqueTradeID);
        Assert.True(entry.Trade.IsFavored);
        Assert.Equal(1, hub.Queues.Info.Count);
        Assert.Contains("No pending request", bot.HandleMessage(message with { Whisper = true }));
        Assert.Equal(1, hub.Queues.Info.Count);
    }

    [Fact]
    public void ParsesWhispersOnlyAddressedToTheBot()
    {
        using var doc = JsonDocument.Parse("""
        {"payload":{"subscription":{"type":"user.whisper.message"},"event":{"from_user_id":"20","from_user_login":"viewer","from_user_name":"Viewer","to_user_id":"10","whisper":{"text":"0000 1234"}}}}
        """);
        var message = TwitchTransport.ParseMessage(doc.RootElement, "10", "30");
        Assert.NotNull(message);
        Assert.True(message.Whisper);
        Assert.Equal(20UL, message.UserId);
        Assert.Equal("0000 1234", message.Text);
        Assert.Null(TwitchTransport.ParseMessage(doc.RootElement, "11", "30"));
    }

    [Fact]
    public void ParsesChatIdentityAndSubscriberBadge()
    {
        using var doc = JsonDocument.Parse("""
        {"payload":{"subscription":{"type":"channel.chat.message"},"event":{"broadcaster_user_id":"30","chatter_user_id":"20","chatter_user_login":"viewer","chatter_user_name":"Viewer","message":{"text":"$trade Pikachu"},"badges":[{"set_id":"subscriber"}]}}}
        """);
        var message = TwitchTransport.ParseMessage(doc.RootElement, "10", "30");
        Assert.NotNull(message);
        Assert.False(message.Whisper);
        Assert.True(message.Subscriber);
        Assert.False(message.Broadcaster);
        Assert.Equal("$trade Pikachu", message.Text);
        Assert.Null(TwitchTransport.ParseMessage(doc.RootElement, "20", "30"));
        Assert.Null(TwitchTransport.ParseMessage(doc.RootElement, "10", "31"));
    }

    [Fact]
    public void IgnoresCrossChannelSharedChat()
    {
        using var doc = JsonDocument.Parse("""
        {"payload":{"subscription":{"type":"channel.chat.message"},"event":{"broadcaster_user_id":"30","source_broadcaster_user_id":"31","chatter_user_id":"20","chatter_user_login":"viewer","chatter_user_name":"Viewer","message":{"text":"$tca"},"badges":[{"set_id":"broadcaster"}]}}}
        """);
        Assert.Null(TwitchTransport.ParseMessage(doc.RootElement, "10", "30"));
    }
}
