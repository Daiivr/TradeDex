using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using SysBot.Pokemon.Helpers;
using SysBot.Pokemon;
using Xunit;

namespace SysBot.Tests;

public sealed class TradePortalReliabilityTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "tradedex-portal-tests-" + Guid.NewGuid().ToString("N"));
    private string StorePath => Path.Combine(folder, "tradecodes.json");

    public TradePortalReliabilityTests() => Directory.CreateDirectory(folder);
    public void Dispose() => Directory.Delete(folder, true);

    [Fact]
    public void DeletingCodePreservesTrainerHistoryAndDownloads()
    {
        var store = new TradeCodeStorage(StorePath);
        const ulong id = 123;
        Assert.True(store.SetTradeCode(id, 24681357));
        store.UpdateTradeDetails(id, "Trainer", 12, 34, "Bio");
        store.RecordCompletedWebTrade(id, "Pikachu", "test.pk9", "Eevee", [1, 2, 3]);

        Assert.True(store.DeleteTradeCode(id));
        var details = new TradeCodeStorage(StorePath).GetTradeDetails(id)!;
        Assert.Equal("", details.Code);
        Assert.Equal("Trainer", details.OT);
        Assert.Equal("Bio", details.Quote);
        Assert.Equal("Pikachu", details.LastTrade);
        Assert.Equal(1, details.TradeCount);
        Assert.Single(details.RecentTradeFiles);
        Assert.True(store.SetTradeCode(id, 98765432));
        Assert.Equal("98765432", store.GetTradeDetails(id)!.Code);
        Assert.Equal(1, store.GetTradeCount(id));
    }

    [Fact]
    public async Task IndependentInstancesDoNotLoseConcurrentUpdates()
    {
        const int count = 30;
        await Task.WhenAll(Enumerable.Range(1, count).Select(i => Task.Run(() =>
        {
            var store = new TradeCodeStorage(StorePath);
            store.SetTradeCode((ulong)i, 24681357);
            store.RecordCompletedWebTrade((ulong)i, "Pikachu", "file.pk9", "Eevee", [1]);
        })));
        var profiles = new TradeCodeStorage(StorePath).GetAllTradeDetails();
        Assert.Equal(count, profiles.Count);
        Assert.All(profiles.Values, details =>
        {
            Assert.Equal(1, details.TradeCount);
            Assert.Single(details.RecentTradeFiles);
        });
    }

    [Fact]
    public void InvalidStorageIsNotSilentlyOverwritten()
    {
        const string corrupt = "{not valid json";
        File.WriteAllText(StorePath, corrupt);
        var store = new TradeCodeStorage(StorePath);
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => { store.DeleteTradeCode(1); });
        Assert.Equal(corrupt, File.ReadAllText(StorePath));
    }

    [Fact]
    public void ReservingWebCodeDoesNotCountAsACompletedTrade()
    {
        var store = new TradeCodeStorage(StorePath);
        var code = store.GetOrCreateTradeCode(1);
        Assert.Equal(code, store.GetOrCreateTradeCode(1));
        Assert.Equal(0, store.GetTradeCount(1));
        store.RecordCompletedWebTrade(1, "Eevee", "", "", []);
        Assert.Equal(1, store.GetTradeCount(1));
    }

    [Fact]
    public void HistoryRetainsMetadataBeyondDownloadLimitAndRemainsPrivate()
    {
        var store = new TradeCodeStorage(StorePath);
        for (int i = 0; i < 105; i++)
            store.RecordCompletedWebTrade(1, $"Sent{i}", $"file{i}.pk9", "Eevee", [1], "SV");
        var details = store.GetTradeDetails(1)!;
        Assert.Equal(100, details.TradeHistory.Count);
        Assert.Equal(25, details.RecentTradeFiles.Count);
        Assert.Equal(105, details.TradeCount);
        Assert.Equal("Sent104", details.TradeHistory[0].SentPokemon);
        Assert.Equal("SV", details.TradeHistory[0].GameMode);
        Assert.NotNull(store.GetRecentTradeFile(1, details.TradeHistory[0].ReceivedFileId));
        Assert.Null(store.GetRecentTradeFile(2, details.TradeHistory[0].ReceivedFileId));
        Assert.Null(store.GetRecentTradeFile(1, details.TradeHistory[^1].ReceivedFileId));
        store.SetTradeCode(1, 24681357);
        store.DeleteTradeCode(1);
        Assert.Equal(100, store.GetTradeDetails(1)!.TradeHistory.Count);
    }

    [Fact]
    public void CompletedBatchRecordsEveryReceivedFileInOneTransaction()
    {
        var store = new TradeCodeStorage(StorePath);
        store.RecordCompletedWebBatch(82, [
            new("Pikachu", "first.pk9", "Eevee", [1]),
            new("Charmander", "second.pk9", "Bulbasaur", [2])
        ], "SV", "batch");
        var profile = store.GetTradeDetails(82)!;
        Assert.Equal(2, profile.TradeCount);
        Assert.Equal(2, profile.TradeHistory.Count);
        Assert.Equal(2, profile.RecentTradeFiles.Count);
        Assert.All(profile.TradeHistory, entry => Assert.Equal("batch", entry.TradeType));
        Assert.Equal("Charmander", profile.LastTrade);
    }

    [Theory]
    [InlineData("/", true)]
    [InlineData("/api/bot/instances", true)]
    [InlineData("/api/bot/update/clear", true)]
    [InlineData("/api/bot/instances/8081/remote/button", true)]
    [InlineData("/api/bot/localization", false)]
    [InlineData("/api/trade/status", false)]
    [InlineData("/trade", false)]
    public void PublicAndAdminRoutesAreSeparated(string path, bool admin) =>
        Assert.Equal(admin, WebPortalPolicy.IsAdminRoute(path));

    [Fact]
    public void ForwardedOrNetworkCallsCannotUseLocalAdminBypass()
    {
        var uri = new Uri("http://localhost:8080/");
        Assert.True(WebPortalPolicy.IsDirectLocalRequest(IPAddress.Loopback, uri, []));
        Assert.False(WebPortalPolicy.IsDirectLocalRequest(IPAddress.Loopback, uri, ["198.51.100.42"]));
        Assert.False(WebPortalPolicy.IsDirectLocalRequest(IPAddress.Parse("192.0.2.5"), uri, []));
        Assert.False(WebPortalPolicy.IsDirectLocalRequest(IPAddress.Loopback, new Uri("http://trades.example.com/"), []));
        Assert.False(WebPortalPolicy.IsReadOnlyAdminRoute("/api/bot/command/all"));
        Assert.False(WebPortalPolicy.IsReadOnlyAdminRoute("/api/bot/update/clear"));
    }

    [Fact]
    public void UnsafeRequestsRequireSameOriginOrDirectLocalCli()
    {
        var uri = new Uri("http://localhost:8080/");
        const string callback = "https://trade.example.com/api/trade/auth/callback";
        Assert.True(WebPortalPolicy.IsSameOrigin("http://localhost:8080", uri, callback, true));
        Assert.True(WebPortalPolicy.IsSameOrigin(null, uri, callback, true));
        Assert.False(WebPortalPolicy.IsSameOrigin("http://localhost:8081", uri, callback, true));
        Assert.False(WebPortalPolicy.IsSameOrigin("https://evil.example.com", uri, callback, false));
        Assert.False(WebPortalPolicy.IsSameOrigin(null, uri, callback, false));
        Assert.True(WebPortalPolicy.IsSameOrigin("https://trade.example.com", uri, callback, false));
    }
}
