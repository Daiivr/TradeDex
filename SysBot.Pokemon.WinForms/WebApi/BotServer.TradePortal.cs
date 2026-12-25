using PKHeX.Core;
using SysBot.Base;
using SysBot.Pokemon.Helpers;
using SysBot.Pokemon.Localization;
using SysBot.Pokemon.Discord;
using System.Text;
using System.Globalization;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace SysBot.Pokemon.WinForms.WebApi;

public partial class BotServer
{
    private const string TradeSessionCookie = "tradedex_session";
    private static readonly HttpClient DiscordHttp = new();
    private static readonly ConcurrentDictionary<string, WebTradeSession> TradeSessions = new();
    private const string TradeOAuthCookie = "tradedex_oauth";
    private static readonly ConcurrentDictionary<string, OAuthLoginState> OAuthStates = new();
    private static readonly ConcurrentDictionary<ulong, WebTradeUser> TradeUsers = new();
    private static readonly SemaphoreSlim GenerationSlots = new(2, 2);
    private sealed record OAuthLoginState(DateTimeOffset Expires, string Correlation, string RedirectUri);
    private static readonly ConcurrentQueue<WebTradeActivity> RecentTradeActivities = new();
    private static int _webTradeId;
    private static long _webTradeActivityId;

    private sealed class WebTradeActivity
    {
        public long Id { get; init; }
        public string Username { get; init; } = string.Empty;
        public string Pokemon { get; init; } = string.Empty;
        public DateTimeOffset CompletedAt { get; init; } = DateTimeOffset.UtcNow;
    }

    private sealed class WebTradeSession
    {
        public ulong DiscordId { get; init; }
        public string Username { get; init; } = string.Empty;
        public string Avatar { get; init; } = string.Empty;
        public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
        public required WebTradeUser Trades { get; init; }
    }

    // An active web trade belongs to the verified Discord account, not the browser session.
    private sealed class WebTradeUser
    {
        public object Sync { get; } = new();
        public SemaphoreSlim Submission { get; } = new(1, 1);
        public WebTradeStatus? ActiveTrade { get; set; }
        public DateTimeOffset LastSubmission { get; set; }
        public DateTimeOffset LastPreview { get; set; }
        public PreparedPreview? Preview { get; set; }
    }

    private sealed record PreparedPreview(string Token, string Digest, DateTimeOffset Expires, PKM[] Pokemon, string[] Names);
    private sealed record PreparedPokemon<T>(T Pokemon, string DisplayName) where T : PKM, new();
    private sealed record PreparedPortalTrade<T>(T[] Pokemon, string[] Names, PortalTradeOption Option) where T : PKM, new();
    private sealed record PortalCapability(string Id, bool Available, int MaxBatch);

    private static string RequestDigest(WebTradeSubmitRequest request) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            request.ShowdownSet, request.PkmFileName, request.PkmFileBase64, request.IgnoreAutoOT, request.TradeType
        }))));

    private sealed class WebTradeStatus
    {
        public int UniqueTradeId { get; init; }
        public int Code { get; init; }
        public string GameMode { get; init; } = string.Empty;
        public IReadOnlyList<Pictocodes>? Pictocodes { get; init; }
        public string DisplayCode => Pictocodes is { Count: > 0 } ? string.Join(" · ", Pictocodes) : Code.ToString("0000 0000", CultureInfo.InvariantCulture);
        public string Pokemon { get; set; } = string.Empty;
        public string TradeKind { get; init; } = "specific";
        public PokeRoutineType Routine { get; init; } = PokeRoutineType.LinkTrade;
        public int BatchTotal { get; init; } = 1;
        public int BatchPosition { get; set; } = 1;
        public string[] RequestedNames { get; init; } = [];
        public Func<bool>? IsProcessing { get; set; }
        public string SpriteUrl { get; init; } = string.Empty;
        public string Message { get; set; } = "Queued";
        public string State { get; set; } = "queued";
        public string BotName { get; set; } = string.Empty;
        public string PartnerTrainerName { get; set; } = string.Empty;
        public string PartnerTid { get; set; } = string.Empty;
        public string PartnerSid { get; set; } = string.Empty;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class DiscordTokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; set; } = string.Empty;
    }

    private sealed class DiscordUserResponse
    {
        public string Id { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string? Avatar { get; set; }
        [JsonPropertyName("global_name")]
        public string? GlobalName { get; set; }
    }

    private sealed class WebTradeSubmitRequest
    {
        public string ShowdownSet { get; set; } = string.Empty;
        public string TrainerName { get; set; } = string.Empty;
        public bool IgnoreAutoOT { get; set; }
        public string PkmFileName { get; set; } = string.Empty;
        public string PkmFileBase64 { get; set; } = string.Empty;
        public string PreviewToken { get; set; } = string.Empty;
        public string TradeType { get; set; } = "specific";
    }

    private sealed class WebTradeCodeRequest
    {
        public string TradeCode { get; set; } = string.Empty;
    }

    private sealed class PortalUploadException(string key) : Exception(key) { public string ResourceKey { get; } = key; }

    private sealed class PkmLegalityException(IReadOnlyList<string> issues) : Exception("PKHeX legality check failed.")
    {
        public IReadOnlyList<string> Issues { get; } = issues;
    }

    private static string PortalError(string code, string key) =>
        JsonSerializer.Serialize(new { success = false, errorCode = code, error = AppLocalization.Get(key) }, JsonOptions);

    private static PortalCapability[] GetCapabilities<T>(PokeTradeHub<T> hub, ProgramMode mode) where T : PKM, new() =>
        PortalTradeOptions.ForMode(mode, hub.Config.Trade.TradeConfiguration)
            .Select(option => new PortalCapability(option.Id, hub.Queues.Info.GetCanQueue() && CountEligibleBots(hub, option.Routine) > 0,
                option.Batch ? PortalTradeOptions.MaxWebBatch(hub.Config.Trade.TradeConfiguration) : 1)).ToArray();

    private PortalCapability[]? GetCapabilitiesFor<T>(ProgramMode mode) where T : PKM, new() =>
        TryGetHub<T>(out var hub) ? GetCapabilities(hub, mode) : null;

    private string GetPublicTradeStatus()
    {
        var mode = Main.Config?.Mode ?? ProgramMode.None;
        var options = mode switch
        {
            ProgramMode.SWSH => GetCapabilitiesFor<PK8>(mode),
            ProgramMode.BDSP => GetCapabilitiesFor<PB8>(mode),
            ProgramMode.LA => GetCapabilitiesFor<PA8>(mode),
            ProgramMode.SV => GetCapabilitiesFor<PK9>(mode),
            ProgramMode.LGPE => GetCapabilitiesFor<PB7>(mode),
            ProgramMode.PLZA => GetCapabilitiesFor<PA9>(mode),
            _ => null
        };
        return JsonSerializer.Serialize(new { success = true, gameMode = mode.ToString(), queueOpen = options?.Any(x => x.Available),
            ready = options is not null, tradeTypes = options ?? [], icons = PortalIconAssets.Build(Main.Config?.Hub.Trade.TradeEmbedSettings) }, JsonOptions);
    }

    private string GetPortalBuilderCatalog()
    {
        var mode = Main.Config?.Mode ?? ProgramMode.None;
        if (mode == ProgramMode.None)
            return PortalError("unsupported_mode", UserMessageKeys.PortalUnsupportedMode);
        var catalog = WebPokemonBuilderCatalog.Get(mode, AppLocalization.Language == AppLanguage.Spanish);
        return JsonSerializer.Serialize(new { success = true, gameMode = mode.ToString(), catalog, icons = PortalIconAssets.Build(Main.Config?.Hub.Trade.TradeEmbedSettings) }, JsonOptions);
    }

    private string GetTradeAuthConfig(HttpListenerRequest request)
    {
        var settings = Main.Config?.Hub.WebServer;
        var configured = !string.IsNullOrWhiteSpace(settings?.DiscordOAuthClientId) &&
            !string.IsNullOrWhiteSpace(settings.DiscordOAuthClientSecret) && !string.IsNullOrWhiteSpace(GetDiscordRedirectUri(request));

        return JsonSerializer.Serialize(new
        {
            discordConfigured = configured,
            loginUrl = "/api/trade/auth/login",
            redirectUri = GetDiscordRedirectUri(request)
        }, JsonOptions);
    }

    private string StartDiscordLogin(HttpListenerRequest request, HttpListenerResponse response)
    {
        var settings = Main.Config?.Hub.WebServer;
        if (settings == null || string.IsNullOrWhiteSpace(settings.DiscordOAuthClientId) ||
            string.IsNullOrWhiteSpace(settings.DiscordOAuthClientSecret))
        {
            return PortalError("oauth_unconfigured", UserMessageKeys.PortalOAuthNotConfigured);
        }

        CleanupExpiredAuth();
        if (OAuthStates.Count >= 4096)
            return PortalError("login_busy", UserMessageKeys.PortalLoginBusy);
        var redirect = GetDiscordRedirectUri(request);
        if (string.IsNullOrWhiteSpace(redirect))
            return PortalError("oauth_unconfigured", UserMessageKeys.PortalOAuthNotConfigured);
        var state = CreateToken(24);
        var correlation = CreateToken(32);
        OAuthStates[state] = new OAuthLoginState(DateTimeOffset.UtcNow.AddMinutes(10), correlation, redirect);
        WritePortalCookie(response, TradeOAuthCookie, correlation, 600, redirect);
        var url = "https://discord.com/oauth2/authorize" +
            $"?client_id={WebUtility.UrlEncode(settings.DiscordOAuthClientId)}" +
            "&response_type=code" +
            $"&redirect_uri={WebUtility.UrlEncode(redirect)}" +
            "&scope=identify" +
            $"&state={WebUtility.UrlEncode(state)}";

        return JsonSerializer.Serialize(new { success = true, url }, JsonOptions);
    }

    private async Task<string> CompleteDiscordLogin(HttpListenerRequest request, HttpListenerResponse response)
    {
        var query = ParseQuery(request.Url?.Query);
        if (!query.TryGetValue("code", out var code) || !query.TryGetValue("state", out var state))
            return BuildAuthCallbackHtml(false, "invalid-response");

        var correlation = request.Cookies[TradeOAuthCookie]?.Value;
        if (!OAuthStates.TryGetValue(state, out var login) || login.Expires < DateTimeOffset.UtcNow ||
            string.IsNullOrEmpty(correlation) || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(correlation), Encoding.UTF8.GetBytes(login.Correlation)) ||
            !OAuthStates.TryRemove(state, out _))
            return BuildAuthCallbackHtml(false, "session-expired");

        WritePortalCookie(response, TradeOAuthCookie, string.Empty, 0, login.RedirectUri);

        var settings = Main.Config?.Hub.WebServer;
        if (settings == null)
            return BuildAuthCallbackHtml(false, "server-settings");

        try
        {
            using var tokenContent = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = settings.DiscordOAuthClientId,
                ["client_secret"] = settings.DiscordOAuthClientSecret,
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = login.RedirectUri
            });

            using var tokenResponse = await DiscordHttp.PostAsync("https://discord.com/api/oauth2/token", tokenContent).ConfigureAwait(false);
            if (!tokenResponse.IsSuccessStatusCode)
                return BuildAuthCallbackHtml(false, "rejected-code");

            var token = await JsonSerializer.DeserializeAsync<DiscordTokenResponse>(
                await tokenResponse.Content.ReadAsStreamAsync().ConfigureAwait(false), JsonOptions).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(token?.AccessToken))
                return BuildAuthCallbackHtml(false, "no-token");

            using var userRequest = new HttpRequestMessage(HttpMethod.Get, "https://discord.com/api/users/@me");
            userRequest.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token.AccessToken);
            using var userResponse = await DiscordHttp.SendAsync(userRequest).ConfigureAwait(false);
            if (!userResponse.IsSuccessStatusCode)
                return BuildAuthCallbackHtml(false, "no-profile");

            var user = await JsonSerializer.DeserializeAsync<DiscordUserResponse>(
                await userResponse.Content.ReadAsStreamAsync().ConfigureAwait(false), JsonOptions).ConfigureAwait(false);

            if (user == null || !ulong.TryParse(user.Id, out var discordId))
                return BuildAuthCallbackHtml(false, "invalid-user");

            CleanupExpiredAuth();
            if (TradeSessions.Count >= 4096)
                return BuildAuthCallbackHtml(false, "login-failed");
            RevokePortalSession(request);
            var sessionId = CreateToken(32);
            TradeSessions[sessionId] = new WebTradeSession
            {
                DiscordId = discordId,
                Trades = TradeUsers.GetOrAdd(discordId, _ => new WebTradeUser()),
                Username = string.IsNullOrWhiteSpace(user.GlobalName) ? user.Username : user.GlobalName,
                Avatar = string.IsNullOrWhiteSpace(user.Avatar)
                    ? string.Empty
                    : $"https://cdn.discordapp.com/avatars/{user.Id}/{user.Avatar}.png"
            };

            WritePortalCookie(response, TradeSessionCookie, sessionId, 2592000, login.RedirectUri);
            return BuildAuthCallbackHtml(true, "login-complete");
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordOauthCallbackFailed_B8D354C213, new object?[] { ex.Message }), "WebTrade");
            return BuildAuthCallbackHtml(false, "login-failed");
        }
    }

    private string GetCurrentTradeUser(HttpListenerRequest request)
    {
        if (!TryGetTradeSession(request, out var session))
            return JsonSerializer.Serialize(new { authenticated = false }, JsonOptions);

        return JsonSerializer.Serialize(new
        {
            authenticated = true,
            isAdmin = IsTradeWebAdmin(session.DiscordId),
            user = new
            {
                id = session.DiscordId.ToString(),
                username = session.Username,
                avatar = session.Avatar
            }
        }, JsonOptions);
    }

    private static string GetRecentTradeActivity()
    {
        var visibleSince = DateTimeOffset.UtcNow.AddMinutes(-15);
        var events = RecentTradeActivities
            .Where(activity => activity.CompletedAt >= visibleSince)
            .TakeLast(12)
            .Select(activity => new
            {
                activity.Id,
                activity.Username,
                activity.Pokemon,
                activity.CompletedAt
            });

        return JsonSerializer.Serialize(new { success = true, events }, JsonOptions);
    }

    private static void AddTradeActivity(string username, string pokemon)
    {
        RecentTradeActivities.Enqueue(new WebTradeActivity
        {
            Id = Interlocked.Increment(ref _webTradeActivityId),
            Username = username,
            Pokemon = pokemon
        });

        while (RecentTradeActivities.Count > 24)
            RecentTradeActivities.TryDequeue(out _);
    }

    private static bool IsTradeWebAdmin(ulong discordId)
    {
        var configured = Main.Config?.Hub.WebServer.AdminID;
        return ulong.TryParse(configured, out var adminId) && adminId == discordId;
    }

    private static void RevokePortalSession(HttpListenerRequest request)
    {
        var token = request.Cookies[TradeSessionCookie]?.Value;
        if (!string.IsNullOrWhiteSpace(token)) TradeSessions.TryRemove(token, out _);
    }

    private string LogoutTradeUser(HttpListenerRequest request, HttpListenerResponse response)
    {
        RevokePortalSession(request);
        WritePortalCookie(response, TradeSessionCookie, string.Empty, 0, GetDiscordRedirectUri(request));
        return JsonSerializer.Serialize(new { success = true }, JsonOptions);
    }

    private static void WritePortalCookie(HttpListenerResponse response, string name, string value, int maxAge, string redirectUri)
    {
        var secure = Uri.TryCreate(redirectUri, UriKind.Absolute, out var uri) && uri.Scheme == "https";
        response.Headers.Add("Set-Cookie", $"{name}={value}; Path=/; HttpOnly; SameSite=Lax; Max-Age={maxAge}" + (secure ? "; Secure" : string.Empty));
    }

    private string GetTradeProfile(HttpListenerRequest request)
    {
        if (!TryGetTradeSession(request, out var session))
            return PortalError("login_required", UserMessageKeys.PortalLoginRequired);

        var storage = new TradeCodeStorage();
        var details = storage.GetTradeDetails(session.DiscordId);
        return JsonSerializer.Serialize(new
        {
            success = true,
            discordId = session.DiscordId.ToString(),
            username = session.Username,
            tradeCode = string.IsNullOrWhiteSpace(details?.Code) ? null : details.Code,
            tradeCount = details?.TradeCount ?? 0,
            ot = details?.OT,
            tid = details?.TID,
            sid = details?.SID,
            lastTrade = CleanPokemonDisplayName(details?.LastTrade),
            lastTradeAt = details?.LastTradeAt
        }, JsonOptions);
    }

    private string GetRecentTradeFiles(HttpListenerRequest request)
    {
        if (!TryGetTradeSession(request, out var session))
            return PortalError("login_required", UserMessageKeys.PortalLoginRequired);

        var files = new TradeCodeStorage().GetRecentTradeFiles(session.DiscordId)
            .Select(file => new
            {
                file.Id,
                file.FileName,
                file.Pokemon,
                file.ReceivedAt
            });

        return JsonSerializer.Serialize(new { success = true, files }, JsonOptions);
    }

    private string GetWebTradeHistory(HttpListenerRequest request)
    {
        if (!TryGetTradeSession(request, out var session))
            return PortalError("login_required", UserMessageKeys.PortalLoginRequired);
        var profile = new TradeCodeStorage().GetTradeDetails(session.DiscordId);
        var files = (profile?.RecentTradeFiles ?? []).ToDictionary(f => f.Id, StringComparer.Ordinal);
        var history = profile?.TradeHistory ?? [];
        var matchingFiles = history.Select(entry => entry.ReceivedFileId).ToHashSet(StringComparer.Ordinal);
        var records = history.Select(entry => new
        {
            entry.Id,
            entry.SentPokemon,
            entry.ReceivedPokemon,
            entry.GameMode,
            entry.TradeType,
            entry.CompletedAt,
            fileId = files.ContainsKey(entry.ReceivedFileId) ? entry.ReceivedFileId : null,
            fileName = files.GetValueOrDefault(entry.ReceivedFileId)?.FileName,
            legacy = false
        }).Concat(files.Values.Where(file => !matchingFiles.Contains(file.Id)).Select(file => new
        {
            file.Id,
            SentPokemon = string.Empty,
            ReceivedPokemon = file.Pokemon,
            GameMode = string.Empty,
            TradeType = string.Empty,
            CompletedAt = file.ReceivedAt,
            fileId = (string?)file.Id,
            fileName = (string?)file.FileName,
            legacy = true
        })).OrderByDescending(entry => entry.CompletedAt).Take(125);
        return JsonSerializer.Serialize(new { success = true, entries = records }, JsonOptions);
    }

    private (int statusCode, object? content, string contentType) DownloadRecentTradeFile(
        HttpListenerRequest request,
        HttpListenerResponse response,
        string path)
    {
        if (!TryGetTradeSession(request, out var session))
            return (401, PortalError("login_required", UserMessageKeys.PortalLoginRequired), "application/json");

        var id = path["/api/trade/files/".Length..].Trim('/');
        if (id.Length != 32 || id.Any(character => !Uri.IsHexDigit(character)))
            return (404, PortalError("file_missing", UserMessageKeys.PortalFileMissing), "application/json");

        var file = new TradeCodeStorage().GetRecentTradeFile(session.DiscordId, id);
        if (file == null || string.IsNullOrWhiteSpace(file.DataBase64))
            return (404, PortalError("file_missing", UserMessageKeys.PortalFileMissing), "application/json");

        byte[] data;
        try
        {
            data = Convert.FromBase64String(file.DataBase64);
        }
        catch (FormatException)
        {
            return (404, PortalError("file_missing", UserMessageKeys.PortalFileMissing), "application/json");
        }

        var fileName = new string(Path.GetFileName(file.FileName)
            .Where(character => character >= ' ' && character <= '~' && character != '"' && character != '\\')
            .ToArray());
        if (string.IsNullOrWhiteSpace(fileName))
            fileName = $"trade-{id}.pkm";

        response.Headers.Add("Content-Disposition", $"attachment; filename=\"{fileName}\"");
        response.Headers.Add("Cache-Control", "no-store");
        return (200, data, "application/octet-stream");
    }

    private async Task<string> SaveTradeCode(HttpListenerRequest request)
    {
        if (!TryGetTradeSession(request, out var session))
            return PortalError("login_required", UserMessageKeys.PortalLoginRequired);

        var payload = await DeserializeTradeCodeRequest(request).ConfigureAwait(false);
        var digits = (payload?.TradeCode ?? string.Empty).Replace(" ", "", StringComparison.Ordinal);
        if (digits.Length != 8 || digits.Any(c => c is < '0' or > '9') || !int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var code))
            return PortalError("invalid_code", UserMessageKeys.PortalCodeInvalid);
        if (digits.All(c => c == digits[0]) || digits is "01234567" or "12345678" or "23456789" or "87654321")
            return PortalError("weak_code", UserMessageKeys.PortalCodeWeak);

        var storage = new TradeCodeStorage();
        var saved = storage.GetTradeDetails(session.DiscordId) == null
            ? storage.SetTradeCode(session.DiscordId, code)
            : storage.UpdateTradeCode(session.DiscordId, code);

        return saved
            ? JsonSerializer.Serialize(new { success = true, tradeCode = digits }, JsonOptions)
            : PortalError("code_save_failed", UserMessageKeys.PortalCodeSaveFailed);
    }

    private string DeleteTradeCode(HttpListenerRequest request)
    {
        if (!TryGetTradeSession(request, out var session))
            return PortalError("login_required", UserMessageKeys.PortalLoginRequired);

        var deleted = new TradeCodeStorage().DeleteTradeCode(session.DiscordId);
        return JsonSerializer.Serialize(new { success = true, deleted }, JsonOptions);
    }

    private string GetWebTradeQueueStatus(HttpListenerRequest request)
    {
        if (!TryGetTradeSession(request, out var session))
            return PortalError("login_required", UserMessageKeys.PortalLoginRequired);

        return Main.Config?.Mode switch
        {
            ProgramMode.SWSH => GetQueueStatusFor<PK8>(session),
            ProgramMode.BDSP => GetQueueStatusFor<PB8>(session),
            ProgramMode.LA => GetQueueStatusFor<PA8>(session),
            ProgramMode.SV => GetQueueStatusFor<PK9>(session),
            ProgramMode.LGPE => GetQueueStatusFor<PB7>(session),
            ProgramMode.PLZA => GetQueueStatusFor<PA9>(session),
            _ => PortalError("unsupported_mode", UserMessageKeys.PortalUnsupportedMode)
        };
    }

    private Task<string> SubmitWebTrade(HttpListenerRequest request) => ProcessWebTradeRequest(request, preview: false);
    private Task<string> PreviewWebTrade(HttpListenerRequest request) => ProcessWebTradeRequest(request, preview: true);

    private async Task<string> ProcessWebTradeRequest(HttpListenerRequest request, bool preview)
    {
        if (!TryGetTradeSession(request, out var session))
            return PortalError("login_required", UserMessageKeys.PortalLoginRequired);

        if (!await session.Trades.Submission.WaitAsync(0).ConfigureAwait(false))
            return PortalError("trade_busy", UserMessageKeys.PortalTradeBusy);
        try
        {
            var config = Main.Config?.Hub;
            if (config is null)
                return PortalError("runner_not_ready", UserMessageKeys.PortalRunnerNotReady);
            if (config.TradeAbuse.BannedIDs.Contains(session.DiscordId) || config.Discord.UserBlacklist.Contains(session.DiscordId))
                return PortalError("permission_denied", UserMessageKeys.PortalPermissionDenied);
            var last = preview ? session.Trades.LastPreview : session.Trades.LastSubmission;
            if (DateTimeOffset.UtcNow - last < TimeSpan.FromSeconds(2))
                return PortalError("trade_busy", UserMessageKeys.PortalTradeBusy);
            if (preview) session.Trades.LastPreview = DateTimeOffset.UtcNow;
            else session.Trades.LastSubmission = DateTimeOffset.UtcNow;
            var payload = await DeserializeWebTradeRequest(request).ConfigureAwait(false);
            if (payload == null)
                return PortalError("invalid_request", UserMessageKeys.PortalInvalidRequest);
            var option = PortalTradeOptions.Find(payload.TradeType);
            var mode = Main.Config?.Mode ?? ProgramMode.None;
            if (option is null || !PortalTradeOptions.IsEnabled(option, mode, config.Trade.TradeConfiguration))
                return PortalError("trade_type_unavailable", UserMessageKeys.PortalTradeTypeUnavailable);
            if (!await SysCordSettings.HasPortalTradeRoleAsync(session.DiscordId, config.Discord, option.Permission).ConfigureAwait(false))
                return PortalError("role_required", UserMessageKeys.PortalRoleUnavailable);
            lock (session.Trades.Sync)
            {
                // Some batch routines remove their queue entry while still actively trading.
                if (session.Trades.ActiveTrade is { State: not ("finished" or "cancelled") } active &&
                    (active.IsProcessing?.Invoke() == true || active.State is "initializing" or "searching" or "partner" or "processing") &&
                    DateTimeOffset.UtcNow - active.UpdatedAt < TimeSpan.FromMinutes(10))
                    return PortalError("already_queued", UserMessageKeys.PortalAlreadyQueued);
            }

            return mode switch
            {
                ProgramMode.SWSH => await (preview ? PreviewWebTradeFor<PK8>(session, payload, option) : SubmitWebTradeFor<PK8>(session, payload, option)).ConfigureAwait(false),
                ProgramMode.BDSP => await (preview ? PreviewWebTradeFor<PB8>(session, payload, option) : SubmitWebTradeFor<PB8>(session, payload, option)).ConfigureAwait(false),
                ProgramMode.LA => await (preview ? PreviewWebTradeFor<PA8>(session, payload, option) : SubmitWebTradeFor<PA8>(session, payload, option)).ConfigureAwait(false),
                ProgramMode.SV => await (preview ? PreviewWebTradeFor<PK9>(session, payload, option) : SubmitWebTradeFor<PK9>(session, payload, option)).ConfigureAwait(false),
                ProgramMode.LGPE => await (preview ? PreviewWebTradeFor<PB7>(session, payload, option) : SubmitWebTradeFor<PB7>(session, payload, option)).ConfigureAwait(false),
                ProgramMode.PLZA => await (preview ? PreviewWebTradeFor<PA9>(session, payload, option) : SubmitWebTradeFor<PA9>(session, payload, option)).ConfigureAwait(false),
                _ => PortalError("unsupported_mode", UserMessageKeys.PortalUnsupportedMode)
            };
        }
        finally
        {
            session.Trades.Submission.Release();
        }
    }

    private string CancelWebTrade(HttpListenerRequest request)
    {
        if (!TryGetTradeSession(request, out var session))
            return PortalError("login_required", UserMessageKeys.PortalLoginRequired);

        return Main.Config?.Mode switch
        {
            ProgramMode.SWSH => CancelWebTradeFor<PK8>(session),
            ProgramMode.BDSP => CancelWebTradeFor<PB8>(session),
            ProgramMode.LA => CancelWebTradeFor<PA8>(session),
            ProgramMode.SV => CancelWebTradeFor<PK9>(session),
            ProgramMode.LGPE => CancelWebTradeFor<PB7>(session),
            ProgramMode.PLZA => CancelWebTradeFor<PA9>(session),
            _ => PortalError("unsupported_mode", UserMessageKeys.PortalUnsupportedMode)
        };
    }

    private static async Task<(PreparedPokemon<T>? Prepared, string? Error)> PrepareWebPokemon<T>(WebTradeSubmitRequest payload) where T : PKM, new()
    {
        if (!await GenerationSlots.WaitAsync(0).ConfigureAwait(false))
            return (null, PortalError("generator_busy", UserMessageKeys.PortalGenerationBusy));

        T pk;
        var sourceName = string.Empty;
        try
        {
            if (!string.IsNullOrWhiteSpace(payload.PkmFileBase64))
            {
                pk = ReadUploadedPkmFile<T>(payload.PkmFileBase64, payload.PkmFileName, out sourceName);
            }
            else
            {
                var showdown = (payload.ShowdownSet ?? string.Empty).Trim();
                if (showdown.Length < 2 || showdown.Length > 20000)
                    return (null, PortalError("invalid_set", UserMessageKeys.PortalInvalidSet));

                if (!PortalGameTraits.TryParse(showdown, PortalGameTraits.ModeFor(new T()), out var parsedShowdown, out var gameTraits))
                    return (null, PortalError("invalid_game_traits", UserMessageKeys.PortalGameTraitsInvalid));
                var set = new ShowdownSet(parsedShowdown);
                if (set.Species == 0)
                    return (null, PortalError("invalid_species", UserMessageKeys.PortalInvalidSpecies));

                var sav = AutoLegalityWrapper.GetTrainerInfo<T>();
                var generated = sav.GetLegal(AutoLegalityWrapper.GetTemplate(set), out var result);
                if (generated is not T typed || typed.Species != set.Species || result != "Regenerated")
                {
                    LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.GeneratedPokemonTypeMismatch_800E7BE6A6, new object?[] { generated?.GetType().Name ?? "null", result }), "WebTrade");
                    return (null, PortalError("generation_failed", UserMessageKeys.PortalGeneratedMismatch));
                }

                if (!gameTraits.TryApply(typed))
                    return (null, PortalError("game_traits_mismatch", UserMessageKeys.PortalGameTraitsMismatch));
                pk = typed;
            }

            pk.RefreshChecksum();
            if (!pk.CanBeTraded()) return (null, PortalError("trade_blocked", UserMessageKeys.PortalTradeBlocked));
            if (TradeExtensions<T>.IsItemBlocked(pk)) return (null, PortalError("item_blocked", UserMessageKeys.PortalItemBlocked));
            var finalLegality = new LegalityAnalysis(pk);
            if (!finalLegality.Valid) throw new PkmLegalityException(GetLegalityIssues(finalLegality.Report()));
        }
        catch (PortalUploadException ex)
        {
            return (null, PortalError("invalid_file", ex.ResourceKey));
        }
        catch (PkmLegalityException ex)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.WebTradeLegalityFailed_9F8EF1CC0C, new object?[] { string.Join("; ", ex.Issues) }), "WebTrade");
            return (null, CreateLegalityErrorResponse(ex.Issues));
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.WebTradeGenerationFailed_82D650DCB3, new object?[] { ex.Message }), "WebTrade");
            return (null, PortalError("generation_failed", UserMessageKeys.PortalGenerationFailed));
        }
        finally
        {
            GenerationSlots.Release();
        }

        return (new PreparedPokemon<T>(pk, CleanPokemonDisplayName(string.IsNullOrWhiteSpace(sourceName) ? GameInfo.Strings.Species[pk.Species] : sourceName)), null);
    }

    private static string TradeOptionLabel(PortalTradeOption option, int count = 1) => option.Id switch
    {
        "mystery" => AppLocalization.Get(UserMessageKeys.PortalMysteryTrade),
        "mysteryEgg" => AppLocalization.Get(UserMessageKeys.PortalMysteryEgg),
        "clone" => AppLocalization.Get(UserMessageKeys.PortalCloneTrade),
        "fixOt" => AppLocalization.Get(UserMessageKeys.PortalFixOtTrade),
        "batch" => AppLocalization.Format(UserMessageKeys.PortalBatchTrade, count),
        _ => AppLocalization.Get(UserMessageKeys.PortalSpecificTrade)
    };

    private static bool RequiresActualPokemon(PortalTradeOption option) => option.RequiresSet || option.Mystery;

    private static string? ValidatePreparedPokemon<T>(T pk, PortalTradeOption option) where T : PKM, new()
    {
        if (!RequiresActualPokemon(option)) return null; // clone/FixOT receive their target in-game
        if (pk.Species == 0 || (option.Egg && !pk.IsEgg) || !pk.CanBeTraded())
            return PortalError("trade_blocked", UserMessageKeys.PortalTradeBlocked);
        if (TradeExtensions<T>.IsItemBlocked(pk))
            return PortalError("item_blocked", UserMessageKeys.PortalItemBlocked);
        var legality = new LegalityAnalysis(pk);
        return legality.Valid ? null : CreateLegalityErrorResponse(GetLegalityIssues(legality.Report()));
    }

    private static async Task<(PreparedPortalTrade<T>? Prepared, string? Error)> PreparePortalTrade<T>(
        WebTradeSubmitRequest payload, PortalTradeOption option, TradeSettings.TradeSettingsCategory settings) where T : PKM, new()
    {
        if (!RequiresActualPokemon(option))
            return (new PreparedPortalTrade<T>([new T()], [TradeOptionLabel(option)], option), null);
        if (option.Mystery)
        {
            if (!await GenerationSlots.WaitAsync(0).ConfigureAwait(false))
                return (null, PortalError("generator_busy", UserMessageKeys.PortalGenerationBusy));
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
                // Reuse Discord's established random Pokémon/egg pipeline. The egg generator
                // uses the configured game priority here, without changing global settings.
                var pk = option.Egg
                    ? MysteryEggModule<T>.GenerateLegalMysteryEgg(maxAttempts: 8, overrideGamePriority: false)
                    : MysteryMonModule<T>.GenerateMysteryMon(timeout.Token);
                if (pk is null)
                    return (null, PortalError("mystery_failed", UserMessageKeys.PortalMysteryFailed));
                pk.RefreshChecksum();
                var error = ValidatePreparedPokemon(pk, option);
                if (error is not null)
                    return (null, PortalError("mystery_failed", UserMessageKeys.PortalMysteryFailed)); // never reveal its species
                return (new PreparedPortalTrade<T>([pk], [TradeOptionLabel(option)], option), null);
            }
            catch (Exception ex)
            {
                LogUtil.LogSafe(ex, "WebTrade");
                return (null, PortalError("mystery_failed", UserMessageKeys.PortalMysteryFailed));
            }
            finally { GenerationSlots.Release(); }
        }

        if (!option.Batch)
        {
            var (prepared, error) = await PrepareWebPokemon<T>(payload).ConfigureAwait(false);
            return prepared is null ? (null, error) : (new PreparedPortalTrade<T>([prepared.Pokemon], [prepared.DisplayName], option), null);
        }

        if (!string.IsNullOrWhiteSpace(payload.PkmFileBase64))
            return (null, PortalError("batch_file_not_supported", UserMessageKeys.PortalBatchTextOnly));
        var sets = System.Text.RegularExpressions.Regex.Split(payload.ShowdownSet ?? string.Empty, @"(?m)^[ 	]*---[ 	]*
?$")
            .Select(set => set.Trim()).ToArray();
        var max = PortalTradeOptions.MaxWebBatch(settings);
        if (sets.Length < 2 || sets.Length > max || sets.Any(string.IsNullOrWhiteSpace))
            return (null, JsonSerializer.Serialize(new { success = false, errorCode = "batch_limit",
                error = AppLocalization.Format(UserMessageKeys.PortalBatchLimit, max) }, JsonOptions));
        var pokemon = new List<T>(sets.Length);
        var names = new List<string>(sets.Length);
        for (int i = 0; i < sets.Length; i++)
        {
            var (prepared, error) = await PrepareWebPokemon<T>(new WebTradeSubmitRequest { ShowdownSet = sets[i] }).ConfigureAwait(false);
            if (prepared is null)
            {
                using var parsed = JsonDocument.Parse(error!);
                var response = parsed.RootElement;
                return (null, JsonSerializer.Serialize(new { success = false, batchIndex = i + 1,
                    errorCode = response.GetProperty("errorCode").GetString(), error = response.GetProperty("error").GetString(),
                    issues = response.TryGetProperty("issues", out var issues) ? issues.Deserialize<string[]>() : null }, JsonOptions));
            }
            pokemon.Add(prepared.Pokemon);
            names.Add(prepared.DisplayName);
        }
        return (new PreparedPortalTrade<T>(pokemon.ToArray(), names.ToArray(), option), null);
    }

    private static object DescribePokemon<T>(T pk, string name) where T : PKM, new()
    {
        var strings = GameInfo.GetStrings(AppLocalization.Language == AppLanguage.Spanish ? "es" : "en");
        return new
        {
            pokemon = name,
            spriteUrl = TradeExtensions<T>.PokeImg(pk.Clone(), false, false, TradeSettings.ImageSize.Size128x128),
            level = pk.CurrentLevel,
            shiny = pk.IsShiny,
            squareShiny = pk.IsShiny && pk.ShinyXor == 0,
            egg = pk.IsEgg,
            gender = pk.Gender,
            alpha = pk is PA8 la ? (bool?)la.IsAlpha : pk is PA9 za ? za.IsAlpha : null,
            gigantamax = pk is PK8 sw ? (bool?)sw.CanGigantamax : null,
            dynamaxLevel = pk is PK8 sw8 ? (int?)sw8.DynamaxLevel : null,
            scale = pk is PK9 size9 ? (int?)size9.Scale : pk is PA9 sizeZA ? sizeZA.Scale : null,
            effort = pk is PA8 laEffort ? PortalGameTraits.EffortLevels(laEffort) : null,
            awakening = pk is PB7 gg ? PortalGameTraits.AwakeningValues(gg) : null,
            contest = pk is PB8 bd ? PortalGameTraits.ContestValues(bd) : null,
            ball = pk.Ball < strings.balllist.Length ? strings.balllist[pk.Ball] : string.Empty,
            ballId = pk.Ball,
            friendship = pk.CurrentFriendship,
            types = new[] { (int)pk.PersonalInfo.Type1, (int)pk.PersonalInfo.Type2 }.Distinct().ToArray(),
            teraType = pk is PK9 pk9 ? ((int)pk9.TeraType == 99 ? 18 : (int?)pk9.TeraType) : null,
            ivs = new[] { pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPA, pk.IV_SPD, pk.IV_SPE },
            evs = pk is PA8 or PB7 ? null : new[] { pk.EV_HP, pk.EV_ATK, pk.EV_DEF, pk.EV_SPA, pk.EV_SPD, pk.EV_SPE },
            ability = pk.Ability < strings.abilitylist.Length ? strings.abilitylist[pk.Ability] : string.Empty,
            nature = (int)pk.Nature < strings.natures.Length ? strings.natures[(int)pk.Nature] : string.Empty,
            item = pk.HeldItem > 0 && pk.HeldItem < strings.itemlist.Length ? strings.itemlist[pk.HeldItem] : string.Empty,
            moveTypes = new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }
                .Where(move => move > 0 && move < strings.movelist.Length).Select(move => (int)MoveInfo.GetType(move, pk.Context)).ToArray(),
            movePlus = new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }
                .Where(move => move > 0 && move < strings.movelist.Length).Select(move => IsPortalPlusMove(pk, move)).ToArray(),
            moves = new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }
                .Where(move => move > 0 && move < strings.movelist.Length).Select(move => strings.movelist[move]).ToArray()
        };
    }

    private static bool IsPortalPlusMove(PKM pk, ushort move)
    {
        if (pk is not PA9 za || za.PersonalInfo is not IPermitPlus plus) return false;
        var index = plus.PlusMoveIndexes.IndexOf(move);
        return index >= 0 && za.GetMovePlusFlag(index);
    }

    private async Task<string> PreviewWebTradeFor<T>(WebTradeSession session, WebTradeSubmitRequest payload, PortalTradeOption option) where T : PKM, new()
    {
        if (!TryGetHub<T>(out var hub))
            return PortalError("runner_not_ready", UserMessageKeys.PortalRunnerNotReady);
        if (hub.Queues.Info.IsUserInQueue(session.DiscordId))
            return PortalError("already_queued", UserMessageKeys.PortalAlreadyQueued);
        var (prepared, error) = await PreparePortalTrade<T>(payload, option, hub.Config.Trade.TradeConfiguration).ConfigureAwait(false);
        if (prepared is null) return error!;
        var token = CreateToken(24);
        session.Trades.Preview = new PreparedPreview(token, RequestDigest(payload), DateTimeOffset.UtcNow.AddMinutes(5), prepared.Pokemon, prepared.Names);
        // Mystery requests never expose their actual species in any preview or queue response.
        var previews = option.RequiresSet
            ? prepared.Pokemon.Select((pk, i) => DescribePokemon(pk, prepared.Names[i])).ToArray()
            : [];
        return JsonSerializer.Serialize(new
        {
            success = true,
            previewToken = token,
            expiresInSeconds = 300,
            pokemon = option.Batch ? TradeOptionLabel(option, prepared.Pokemon.Length) : prepared.Names[0],
            requested = previews,
            tradeType = option.Id,
            total = prepared.Pokemon.Length,
            mystery = option.Mystery,
            gameMode = Main.Config?.Mode.ToString(),
            icons = PortalIconAssets.Build(hub.Config.Trade.TradeEmbedSettings)
        }, JsonOptions);
    }

    private async Task<string> SubmitWebTradeFor<T>(WebTradeSession session, WebTradeSubmitRequest payload, PortalTradeOption option) where T : PKM, new()
    {
        if (!TryGetHub<T>(out var hub))
            return PortalError("runner_not_ready", UserMessageKeys.PortalRunnerNotReady);

        if (hub.Queues.Info.IsUserInQueue(session.DiscordId))
            return PortalError("already_queued", UserMessageKeys.PortalAlreadyQueued);
        if (!hub.Queues.Info.GetCanQueue() || CountEligibleBots(hub, option.Routine) == 0)
            return PortalError("queue_unavailable", UserMessageKeys.PortalQueueUnavailable);
        var preview = session.Trades.Preview;
        PreparedPortalTrade<T>? prepared;
        if (preview is not null && preview.Expires > DateTimeOffset.UtcNow && preview.Token == payload.PreviewToken &&
            preview.Digest == RequestDigest(payload) && preview.Pokemon.All(pk => pk is T))
        {
            var clones = preview.Pokemon.Select(pk => (T)pk.Clone()).ToArray();
            foreach (var clone in clones)
            {
                var error = ValidatePreparedPokemon(clone, option);
                if (error is not null)
                    return option.Mystery ? PortalError("mystery_failed", UserMessageKeys.PortalMysteryFailed) : error;
            }
            prepared = new PreparedPortalTrade<T>(clones, preview.Names, option);
        }
        else if (!string.IsNullOrEmpty(payload.PreviewToken) || option.Id != "specific")
        {
            return PortalError("preview_expired", UserMessageKeys.PortalPreviewExpired);
        }
        else
        {
            // Keep older single-trade portal clients compatible. New UI always previews first.
            var result = await PreparePortalTrade<T>(payload, option, hub.Config.Trade.TradeConfiguration).ConfigureAwait(false);
            if (result.Prepared is null) return result.Error!;
            prepared = result.Prepared;
        }
        if (option.Batch && (!hub.Config.Trade.TradeConfiguration.AllowBatchTrades ||
            prepared.Pokemon.Length > PortalTradeOptions.MaxWebBatch(hub.Config.Trade.TradeConfiguration)))
            return PortalError("trade_type_unavailable", UserMessageKeys.PortalTradeTypeUnavailable);
        var pk = prepared.Pokemon[0];

        // The bot or settings may have changed while legality generation was running.
        if (!TryGetHub<T>(out var currentHub) || !ReferenceEquals(currentHub, hub) || !hub.Queues.Info.GetCanQueue() || CountEligibleBots(hub, option.Routine) == 0)
            return PortalError("queue_unavailable", UserMessageKeys.PortalQueueUnavailable);
        if (hub.Config.TradeAbuse.BannedIDs.Contains(session.DiscordId) || hub.Config.Discord.UserBlacklist.Contains(session.DiscordId))
            return PortalError("permission_denied", UserMessageKeys.PortalPermissionDenied);
        List<Pictocodes>? pictocodes = null;
        if (typeof(T) == typeof(PB7))
        {
            var values = Enum.GetValues<Pictocodes>();
            pictocodes = Enumerable.Range(0, 3).Select(_ => values[RandomNumberGenerator.GetInt32(values.Length)]).ToList();
        }
        var code = pictocodes is null && hub.Config.Trade.TradeConfiguration.StoreTradeCodes
            ? new TradeCodeStorage().GetOrCreateTradeCode(session.DiscordId)
            : hub.Config.Trade.GetRandomTradeCode();
        var trainerName = string.IsNullOrWhiteSpace(payload.TrainerName) ? session.Username : payload.TrainerName.Trim();
        if (trainerName.Length > 32)
            trainerName = trainerName[..32];

        var trainer = new PokeTradeTrainerInfo(trainerName, session.DiscordId);
        var uniqueTradeId = Interlocked.Increment(ref _webTradeId);
        var pokemonName = option.Batch ? TradeOptionLabel(option, prepared.Pokemon.Length) : prepared.Names[0];
        // Never leak surprise species via URL or image metadata.
        var spriteUrl = option.RequiresSet ? TradeExtensions<T>.PokeImg(pk.Clone(), false, false, TradeSettings.ImageSize.Size128x128) : string.Empty;
        var status = new WebTradeStatus
        {
            UniqueTradeId = uniqueTradeId,
            Code = code,
            GameMode = Main.Config?.Mode.ToString() ?? string.Empty,
            TradeKind = option.Id,
            Routine = option.Routine,
            BatchTotal = prepared.Pokemon.Length,
            RequestedNames = prepared.Names,
            Pictocodes = pictocodes,
            Pokemon = pokemonName,
            SpriteUrl = spriteUrl,
            Message = pictocodes is null ? AppLocalization.Format(UserMessageKeys.PortalTradeQueued, pokemonName, code)
                : AppLocalization.Format(UserMessageKeys.PortalTradeQueuedPictocodes, pokemonName, string.Join(" · ", pictocodes)),
            State = "queued"
        };
        var notifier = new WebTradeNotifier<T>(session, status);
        var detail = new PokeTradeDetail<T>(
            pk,
            trainer,
            notifier,
            option.TradeType,
            code,
            false,
            pictocodes,
            1,
            prepared.Pokemon.Length,
            option.Egg,
            false,
            uniqueTradeId,
            payload.IgnoreAutoOT,
            isMysteryTrade: option.Mystery && !option.Egg);

        if (option.Batch) detail.BatchTrades = prepared.Pokemon.ToList();
        status.IsProcessing = () => detail.IsProcessing;
        var trade = new TradeEntry<T>(detail, session.DiscordId, option.Routine, session.Username, uniqueTradeId);
        QueueResultAdd added;
        lock (session.Trades.Sync)
        {
            // Publish the state before exposing the notifier to a ready bot.
            var prior = session.Trades.ActiveTrade;
            session.Trades.ActiveTrade = status;
            added = hub.Queues.Info.AddToTradeQueue(trade, session.DiscordId);
            if (added != QueueResultAdd.Added) session.Trades.ActiveTrade = prior;
        }
        if (added != QueueResultAdd.Added)
            return added switch
            {
                QueueResultAdd.AlreadyInQueue => PortalError("already_queued", UserMessageKeys.PortalAlreadyQueued),
                QueueResultAdd.QueueFull => PortalError("queue_full", UserMessageKeys.PortalQueueFull),
                QueueResultAdd.NotAllowedItem => PortalError("item_blocked", UserMessageKeys.PortalItemBlocked),
                _ => PortalError("queue_failed", UserMessageKeys.PortalQueueFailed)
            };

        session.Trades.Preview = null;
        await notifier.SendInitialQueueUpdate().ConfigureAwait(false);
        return GetQueueStatusFor<T>(session);
    }

    private static T ReadUploadedPkmFile<T>(string base64, string fileName, out string displayName) where T : PKM, new()
    {
        displayName = string.Empty;

        var safeName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeName))
            throw new PortalUploadException(UserMessageKeys.PortalInvalidFileName);

        var extension = Path.GetExtension(safeName).ToLowerInvariant();
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".pk3", ".pk4", ".pk5", ".pk6", ".pk7", ".pb7", ".pk8", ".pb8", ".pa8", ".pk9", ".pa9"
        };

        if (!allowed.Contains(extension))
            throw new PortalUploadException(UserMessageKeys.PortalInvalidFileType);

        byte[] data;
        try
        {
            data = Convert.FromBase64String(base64);
        }
        catch (FormatException)
        {
            throw new PortalUploadException(UserMessageKeys.PortalInvalidFileData);
        }

        if (data.Length is <= 0 or > 4096)
            throw new PortalUploadException(UserMessageKeys.PortalInvalidFileSize);

        var context = EntityFileExtension.GetContextFromExtension(safeName, EntityContext.None);
        var raw = EntityFormat.GetFromBytes(data, context);
        if (raw == null || raw.Species <= 0)
            throw new PortalUploadException(UserMessageKeys.PortalUnreadablePokemon);

        var legality = new LegalityAnalysis(raw);
        if (!legality.Valid)
            throw new PkmLegalityException(GetLegalityIssues(legality.Report()));

        PKM converted = raw;
        if (raw is not T)
        {
            converted = EntityConverter.ConvertToType(raw, typeof(T), out _) ??
                throw new PortalUploadException(UserMessageKeys.PortalFileConversionFailed);
        }

        if (converted is not T typed)
            throw new PortalUploadException(UserMessageKeys.PortalFileModeMismatch);

        displayName = GameInfo.Strings.Species[typed.Species];
        return typed;
    }

    private static string CreateLegalityErrorResponse(IReadOnlyList<string> issues)
    {
        return JsonSerializer.Serialize(new
        {
            success = false,
            errorCode = "pkm_legal",
            error = AppLocalization.Get(UserMessageKeys.PortalIllegalPokemon),
            issues
        }, JsonOptions);
    }

    private static IReadOnlyList<string> GetLegalityIssues(string report)
    {
        var parts = report
            .Replace("\r", "\n", StringComparison.Ordinal)
            .Split(['\n', '.'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(CleanLegalityIssue)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .ToArray();

        return parts.Length == 0 ? [AppLocalization.Get(UserMessageKeys.PortalIllegalPokemon)] : parts;
    }

    private static string CleanLegalityIssue(string issue)
    {
        var text = issue.Trim();
        foreach (var prefix in new[] { "Invalid:", "Invalido:", "Invalid", "Invalido" })
        {
            if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                text = text[prefix.Length..].Trim();
        }

        return text;
    }

    private static string CleanPokemonDisplayName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var text = value.Trim();
        var paren = text.IndexOf(" (", StringComparison.Ordinal);
        if (paren > 0)
            text = text[..paren];

        return text.Trim();
    }

    private string GetQueueStatusFor<T>(WebTradeSession session) where T : PKM, new()
    {
        if (!TryGetHub<T>(out var hub))
            return PortalError("runner_not_ready", UserMessageKeys.PortalRunnerNotReady);

        var capabilities = GetCapabilities(hub, Main.Config?.Mode ?? ProgramMode.None);
        lock (session.Trades.Sync)
        {
            var active = session.Trades.ActiveTrade;
            if (active == null)
            {
                return JsonSerializer.Serialize(new
                {
                    success = true,
                    queueOpen = capabilities.Any(option => option.Available),
                    gameMode = Main.Config?.Mode.ToString(),
                    tradeTypes = capabilities,
                    queueCount = hub.Queues.Info.Count,
                    activeTrade = (object?)null
                }, JsonOptions);
            }

            var position = hub.Queues.Info.CheckPosition(session.DiscordId, active.UniqueTradeId, active.Routine);
            // A removed or cleared trade must not leave a user indefinitely stuck on "queued".
            if (active.State is not ("finished" or "cancelled") &&
                active.IsProcessing?.Invoke() != true &&
                !hub.Queues.BatchTracker.HasActiveBatch(session.DiscordId, active.UniqueTradeId) &&
                DateTimeOffset.UtcNow - active.UpdatedAt > TimeSpan.FromSeconds(active.State == "queued" ? 15 : 300) &&
                hub.Queues.Info.GetIsUserQueued(t => t.UserID == session.DiscordId && t.UniqueTradeID == active.UniqueTradeId).Count == 0)
            {
                active.State = "cancelled";
                active.Message = AppLocalization.Get(UserMessageKeys.PortalTradeNoLongerAvailable);
                active.IsProcessing = null;
                active.UpdatedAt = DateTimeOffset.UtcNow;
            }
            var botct = CountEligibleBots(hub, active.Routine);
            int? etaSeconds = position.InQueue && botct > 0
                ? (int)Math.Round(hub.Config.Queues.EstimateDelay(Math.Max(0, position.Position - botct), botct) * 60)
                : null;

            return JsonSerializer.Serialize(new
            {
                success = true,
                queueOpen = capabilities.Any(option => option.Available),
                gameMode = Main.Config?.Mode.ToString(),
                tradeTypes = capabilities,
                queueCount = hub.Queues.Info.Count,
                activeTrade = new
                {
                    active.UniqueTradeId,
                    code = active.Pictocodes is null ? active.Code.ToString("D8") : null,
                    pictocodes = active.Pictocodes?.Select(p => p.ToString()),
                    active.GameMode,
                    active.TradeKind,
                    active.BatchTotal,
                    active.BatchPosition,
                    active.Pokemon,
                    active.SpriteUrl,
                    active.Message,
                    active.State,
                    active.BotName,
                    active.PartnerTrainerName,
                    active.PartnerTid,
                    active.PartnerSid,
                    inQueue = position.InQueue,
                    position = position.Position,
                    total = position.QueueCount,
                    etaSeconds,
                    eligibleBots = botct,
                    active.UpdatedAt
                }
            }, JsonOptions);
        }
    }

    private string CancelWebTradeFor<T>(WebTradeSession session) where T : PKM, new()
    {
        if (!TryGetHub<T>(out var hub))
            return PortalError("runner_not_ready", UserMessageKeys.PortalRunnerNotReady);
        lock (session.Trades.Sync)
        {
            var active = session.Trades.ActiveTrade;
            if (active is null || active.State is "finished" or "cancelled")
                return PortalError("not_pending", UserMessageKeys.PortalTradeNotPending);

            // Only the selected web trade, never unrelated Discord or Twitch queue requests.
            if (active.IsProcessing?.Invoke() == true)
                return PortalError("already_processing", UserMessageKeys.PortalCancelRequested);
            var result = hub.Queues.Info.ClearTrade(session.DiscordId, active.UniqueTradeId);
            if (result is QueueResultRemove.Removed)
            {
                active.State = "cancelled";
                active.Message = AppLocalization.Get(UserMessageKeys.PortalTradeRemoved);
                active.UpdatedAt = DateTimeOffset.UtcNow;
                return JsonSerializer.Serialize(new { success = true, message = active.Message }, JsonOptions);
            }
            if (result is QueueResultRemove.CurrentlyProcessing or QueueResultRemove.CurrentlyProcessingRemoved)
            {
                return PortalError("already_processing", UserMessageKeys.PortalCancelRequested);
            }
            return PortalError("not_pending", UserMessageKeys.PortalTradeNotPending);
        }
    }

    private static int CountEligibleBots<T>(PokeTradeHub<T> hub, PokeRoutineType requested) where T : PKM, new() =>
        hub.Bots.ToArray().Count(bot => PortalTradeOptions.CanService(bot.Config.CurrentRoutineType, requested));

    private bool TryGetHub<T>(out PokeTradeHub<T> hub) where T : PKM, new()
    {
        hub = default!;
        var runner = GetRunningEnvironment();
        if (runner is PokeBotRunner<T> typed)
        {
            hub = typed.Hub;
            return true;
        }

        return false;
    }

    private IPokeBotRunner? GetRunningEnvironment()
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        return _mainForm.GetType().GetProperty("RunningEnvironment", flags)?.GetValue(_mainForm) as IPokeBotRunner;
    }

    private static Task<WebTradeSubmitRequest?> DeserializeWebTradeRequest(HttpListenerRequest request) =>
        ReadPortalJson<WebTradeSubmitRequest>(request, 30000);

    private static Task<WebTradeCodeRequest?> DeserializeTradeCodeRequest(HttpListenerRequest request) =>
        ReadPortalJson<WebTradeCodeRequest>(request, 1024);

    private static async Task<T?> ReadPortalJson<T>(HttpListenerRequest request, int maxBytes) where T : class
    {
        if (request.ContentLength64 > maxBytes || request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) != true)
            return null;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using var body = new MemoryStream();
            var buffer = new byte[4096];
            int count;
            while ((count = await request.InputStream.ReadAsync(buffer.AsMemory(), timeout.Token).ConfigureAwait(false)) > 0)
            {
                if (body.Length + count > maxBytes) return null;
                body.Write(buffer, 0, count);
            }
            return JsonSerializer.Deserialize<T>(body.ToArray(), CachedJsonOptions.Secure);
        }
        catch (Exception ex) when (ex is IOException or JsonException or OperationCanceledException or HttpListenerException)
        {
            return null;
        }
    }

    private bool TryGetTradeSession(HttpListenerRequest request, out WebTradeSession session)
    {
        session = default!;
        var cookie = request.Cookies[TradeSessionCookie]?.Value;
        if (string.IsNullOrWhiteSpace(cookie))
            return false;

        if (!TradeSessions.TryGetValue(cookie, out session!))
            return false;

        if (session.CreatedAt < DateTimeOffset.UtcNow.AddDays(-30))
        {
            TradeSessions.TryRemove(cookie, out _);
            return false;
        }

        return true;
    }

    private string GetDiscordRedirectUri(HttpListenerRequest request)
    {
        var configured = Main.Config?.Hub.WebServer.DiscordOAuthRedirectUri;
        if (Uri.TryCreate(configured, UriKind.Absolute, out var callback) &&
            (callback.Scheme == "https" || (callback.Scheme == "http" && callback.IsLoopback)) &&
            callback.AbsolutePath == "/api/trade/auth/callback" && string.IsNullOrEmpty(callback.UserInfo) &&
            string.IsNullOrEmpty(callback.Query) && string.IsNullOrEmpty(callback.Fragment))
            return callback.AbsoluteUri;
        if (!IsDirectLocalAdminRequest(request) || request.Url is null)
            return string.Empty;
        return request.Url.GetLeftPart(UriPartial.Authority) + "/api/trade/auth/callback";
    }

    private static Dictionary<string, string> ParseQuery(string? query)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(query))
            return values;

        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            var key = WebUtility.UrlDecode(parts[0]);
            var value = parts.Length > 1 ? WebUtility.UrlDecode(parts[1]) : string.Empty;
            if (!string.IsNullOrWhiteSpace(key))
                values[key] = value;
        }

        return values;
    }

    private static string CreateToken(int byteCount)
    {
        var bytes = RandomNumberGenerator.GetBytes(byteCount);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    private static void CleanupExpiredAuth()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var state in OAuthStates.Where(x => x.Value.Expires < now))
            OAuthStates.TryRemove(state.Key, out _);
        foreach (var session in TradeSessions.Where(x => x.Value.CreatedAt < now.AddDays(-30)))
            TradeSessions.TryRemove(session.Key, out _);
    }

    private static string BuildAuthCallbackHtml(bool success, string messageKey)
    {
        bool isSpanish = AppLocalization.Language == AppLanguage.Spanish;
        string lang = isSpanish ? "es" : "en";
        string title = AppLocalization.Get(UserMessageKeys.PortalLoginTitle);
        string statusLabel = success
            ? AppLocalization.Get(UserMessageKeys.PortalLoginSuccess)
            : AppLocalization.Get(UserMessageKeys.PortalLoginError);
        string statusClass = success ? "ok" : "err";
        string closeText = AppLocalization.Get(UserMessageKeys.PortalLoginClose);
        string safeMessage = WebUtility.HtmlEncode(LocalizeCallbackMessage(messageKey, isSpanish));
        string successLower = success ? "true" : "false";

        return $$"""
            <!doctype html>
            <html lang="{{lang}}">
            <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <title>{{title}}</title>
                <link rel="icon" type="image/x-icon" href="/icon.ico">
                <link rel="preconnect" href="https://fonts.googleapis.com">
                <link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>
                <link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Bricolage+Grotesque:opsz,wght@12..96,600;12..96,700&family=Geist:wght@400;500;600&family=JetBrains+Mono:wght@500&display=swap">
                <style>
                    :root {
                        --bg: oklch(0.165 0.012 50);
                        --surface: oklch(0.215 0.014 55);
                        --ink: oklch(0.97 0.008 80);
                        --ink-soft: oklch(0.84 0.012 75);
                        --muted: oklch(0.66 0.014 70);
                        --hairline: oklch(0.32 0.014 55);
                        --hairline-soft: oklch(0.27 0.014 55);
                        --accent: oklch(0.62 0.198 27);
                        --accent-glow: oklch(0.62 0.198 27 / 0.32);
                        --ok: oklch(0.72 0.16 150);
                        --ok-soft: oklch(0.3 0.07 150);
                        --ok-border: oklch(0.45 0.1 150);
                        --ok-text: oklch(0.88 0.13 150);
                        --danger: oklch(0.68 0.18 25);
                        --danger-soft: oklch(0.3 0.09 25);
                        --danger-border: oklch(0.45 0.12 25);
                        --danger-text: oklch(0.88 0.13 25);
                        --ease-out: cubic-bezier(0.16, 1, 0.3, 1);
                    }
                    * { box-sizing: border-box; }
                    html, body {
                        margin: 0;
                        background: var(--bg);
                        color: var(--ink);
                        font-family: "Geist", system-ui, -apple-system, "Segoe UI", sans-serif;
                        min-height: 100dvh;
                        -webkit-font-smoothing: antialiased;
                    }
                    body {
                        display: grid;
                        place-items: center;
                        padding: 24px;
                        overflow: hidden;
                        position: relative;
                    }
                    .aurora {
                        position: fixed;
                        inset: 0;
                        z-index: -1;
                        overflow: hidden;
                        pointer-events: none;
                    }
                    .blob {
                        position: absolute;
                        border-radius: 50%;
                        filter: blur(90px);
                    }
                    .blob-1 {
                        width: 60vw; height: 60vw;
                        top: -25vw; right: -20vw;
                        background: oklch(0.42 0.2 27);
                        opacity: 0.5;
                        animation: drift1 26s ease-in-out infinite;
                    }
                    .blob-2 {
                        width: 50vw; height: 50vw;
                        bottom: -22vw; left: -18vw;
                        background: oklch(0.3 0.13 285);
                        opacity: 0.35;
                        animation: drift2 34s ease-in-out infinite;
                    }
                    main {
                        position: relative;
                        width: min(440px, calc(100vw - 32px));
                        padding: 38px 34px 30px;
                        background: var(--surface);
                        border: 1px solid var(--hairline);
                        border-radius: 24px;
                        box-shadow: 0 28px 70px oklch(0 0 0 / 0.5), inset 0 1px 0 oklch(1 0 0 / 0.05);
                        text-align: center;
                        animation: enter 600ms var(--ease-out) both;
                    }
                    main::before {
                        content: "";
                        position: absolute;
                        inset: 0;
                        border-radius: inherit;
                        background: linear-gradient(180deg, oklch(1 0 0 / 0.03), transparent 35%);
                        pointer-events: none;
                    }
                    main > * { position: relative; }
                    .mark {
                        width: 56px; height: 56px;
                        margin: 0 auto 22px;
                        display: block;
                        filter: drop-shadow(0 10px 26px var(--accent-glow));
                        animation: float 4.4s ease-in-out infinite;
                    }
                    .pb-shell { fill: var(--ink); }
                    .pb-top { fill: var(--accent); }
                    .pb-band { fill: var(--bg); }
                    .pb-button-outer { fill: var(--bg); stroke: var(--ink); stroke-width: 1.4; }
                    .pb-button-inner { fill: var(--ink); }
                    .status {
                        display: inline-flex;
                        align-items: center;
                        gap: 8px;
                        padding: 5px 12px 5px 10px;
                        border-radius: 999px;
                        font-family: "JetBrains Mono", ui-monospace, monospace;
                        font-size: 10.5px;
                        font-weight: 500;
                        text-transform: uppercase;
                        letter-spacing: 0.18em;
                        margin-bottom: 18px;
                    }
                    .status::before {
                        content: "";
                        width: 6px; height: 6px;
                        border-radius: 50%;
                    }
                    .status.ok {
                        background: var(--ok-soft);
                        border: 1px solid var(--ok-border);
                        color: var(--ok-text);
                    }
                    .status.ok::before {
                        background: var(--ok);
                        box-shadow: 0 0 12px var(--ok);
                    }
                    .status.err {
                        background: var(--danger-soft);
                        border: 1px solid var(--danger-border);
                        color: var(--danger-text);
                    }
                    .status.err::before {
                        background: var(--danger);
                        box-shadow: 0 0 12px var(--danger);
                    }
                    h1 {
                        margin: 0 0 14px;
                        font-family: "Bricolage Grotesque", "Geist", system-ui, sans-serif;
                        font-size: 36px;
                        font-weight: 700;
                        letter-spacing: -0.03em;
                        line-height: 1;
                        font-variation-settings: "opsz" 48, "wdth" 105;
                    }
                    p {
                        margin: 0 0 8px;
                        color: var(--ink-soft);
                        font-size: 15px;
                        line-height: 1.55;
                        text-wrap: pretty;
                    }
                    .closing {
                        margin-top: 20px;
                        padding-top: 16px;
                        border-top: 1px solid var(--hairline-soft);
                        color: var(--muted);
                        font-family: "JetBrains Mono", ui-monospace, monospace;
                        font-size: 10.5px;
                        text-transform: uppercase;
                        letter-spacing: 0.16em;
                        line-height: 1.5;
                    }
                    @keyframes enter {
                        from { opacity: 0; transform: translateY(10px) scale(0.985); }
                        to { opacity: 1; transform: translateY(0) scale(1); }
                    }
                    @keyframes float {
                        0%, 100% { transform: translateY(0); }
                        50% { transform: translateY(-5px); }
                    }
                    @keyframes drift1 {
                        0%, 100% { transform: translate3d(0, 0, 0) scale(1); }
                        50% { transform: translate3d(-3vw, 4vw, 0) scale(1.08); }
                    }
                    @keyframes drift2 {
                        0%, 100% { transform: translate3d(0, 0, 0) scale(1); }
                        50% { transform: translate3d(4vw, -3vw, 0) scale(0.94); }
                    }
                    @media (prefers-reduced-motion: reduce) {
                        *, *::before, *::after {
                            animation-duration: 0.01ms !important;
                            animation-delay: 0ms !important;
                            transition-duration: 0.01ms !important;
                        }
                    }
                </style>
            </head>
            <body>
                <div class="aurora" aria-hidden="true">
                    <span class="blob blob-1"></span>
                    <span class="blob blob-2"></span>
                </div>
                <main>
                    <svg class="mark" viewBox="0 0 32 32" aria-hidden="true">
                        <circle cx="16" cy="16" r="14.5" class="pb-shell"/>
                        <path d="M1.5 16 A14.5 14.5 0 0 1 30.5 16 Z" class="pb-top"/>
                        <rect x="1.5" y="14.5" width="29" height="3" class="pb-band"/>
                        <circle cx="16" cy="16" r="4.5" class="pb-button-outer"/>
                        <circle cx="16" cy="16" r="2.2" class="pb-button-inner"/>
                    </svg>
                    <div class="status {{statusClass}}">{{statusLabel}}</div>
                    <h1>TradeDex</h1>
                    <p>{{safeMessage}}</p>
                    <p class="closing">{{closeText}}</p>
                </main>
                <script>
                    if (window.opener) {
                        window.opener.postMessage({ type: 'tradedex-auth', success: {{successLower}} }, window.location.origin);
                        setTimeout(() => window.close(), 1100);
                    } else {
                        setTimeout(() => window.location.href = '/trade', 1400);
                    }
                </script>
            </body>
            </html>
            """;
    }

    private static string LocalizeCallbackMessage(string key, bool isSpanish) => AppLocalization.Get(key switch
    {
        "login-complete" => UserMessageKeys.PortalLoginLoginComplete,
        "invalid-response" => UserMessageKeys.PortalLoginInvalidResponse,
        "session-expired" => UserMessageKeys.PortalLoginSessionExpired,
        "server-settings" => UserMessageKeys.PortalLoginServerSettings,
        "rejected-code" => UserMessageKeys.PortalLoginRejectedCode,
        "no-token" => UserMessageKeys.PortalLoginNoToken,
        "no-profile" => UserMessageKeys.PortalLoginNoProfile,
        "invalid-user" => UserMessageKeys.PortalLoginInvalidUser,
        "login-failed" => UserMessageKeys.PortalLoginLoginFailed,
        _ => key
    }, isSpanish ? AppLanguage.Spanish : AppLanguage.English);

    private sealed class WebTradeNotifier<T>(WebTradeSession session, WebTradeStatus status) : IPokeTradeNotifier<T>
        where T : PKM, new()
    {
        private string pokemonName => status.Pokemon;
        private int code => status.Code;
        private readonly List<T> _batchReceived = new();
        public Action<PokeRoutineExecutor<T>>? OnFinish { private get; set; }

        public Task SendInitialQueueUpdate()
        {
            // The queued status was published atomically before enqueueing.
            // Never overwrite an initializing/searching update with a late queue event.
            return Task.CompletedTask;
        }

        public void UpdateBatchProgress(int currentBatchNumber, T currentPokemon, int uniqueTradeID)
        {
            if (uniqueTradeID != status.UniqueTradeId) return;
            lock (session.Trades.Sync)
            {
                if (!ReferenceEquals(session.Trades.ActiveTrade, status) || status.State is "finished" or "cancelled") return;
                status.BatchPosition = currentBatchNumber;
                BatchTradeTracker<T>.Instance.TouchBatch(session.DiscordId, status.UniqueTradeId);
            }
            Update("processing", AppLocalization.Format(UserMessageKeys.PortalTradeBatch, currentBatchNumber));
        }

        public void SendNotification(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, string message) =>
            Update(GetNotificationState(message), message);

        public void SendNotification(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, PokeTradeSummary message) =>
            Update(GetNotificationState(message.ToString()), message.ToString() ?? AppLocalization.Get(UserMessageKeys.PortalTradeUpdated));

        public void SendNotification(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, T result, string message)
        {
            if (status.BatchTotal > 1 && result.Species > 0)
                lock (_batchReceived) _batchReceived.Add((T)result.Clone());
            Update(GetNotificationState(message), message);
        }

        public void TradeCanceled(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, PokeTradeResult msg)
        {
            bool owned;
            lock (session.Trades.Sync)
            {
                owned = ReferenceEquals(session.Trades.ActiveTrade, status) && status.State is not ("finished" or "cancelled");
                if (owned)
                {
                    status.State = "cancelled";
                    status.Message = AppLocalization.Format(UserMessageKeys.PortalTradeCancelled, AppLocalization.LocalizeRuntimeMessage(msg.GetDescription()));
                    status.UpdatedAt = DateTimeOffset.UtcNow;
                    status.IsProcessing = null;
                }
            }
            if (owned && status.BatchTotal > 1) SaveBatchResults(routine, complete: false, fallback: null);
            OnFinish?.Invoke(routine);
        }

        private void SaveBatchResults(PokeRoutineExecutor<T> routine, bool complete, T? fallback)
        {
            try
            {
                var received = routine.BatchTracker.GetReceivedPokemon(session.DiscordId);
                if (received.Count == 0)
                    lock (_batchReceived) received = [.. _batchReceived];
                var results = new List<TradeCodeStorage.CompletedWebTrade>();
                if (received.Count == 0 && complete && fallback is not null && fallback.Species > 0)
                {
                    // Only the last received Pokémon is known in this fallback.
                    results.Add(BuildCompletedResult(status.RequestedNames[^1], fallback));
                }
                else
                {
                    // Store each known received Pokémon exactly once, in an atomic batch transaction.
                    int count = Math.Min(received.Count, status.RequestedNames.Length);
                    for (int i = 0; i < count; i++)
                        results.Add(BuildCompletedResult(status.RequestedNames[i], received[i]));
                }
                new TradeCodeStorage().RecordCompletedWebBatch(session.DiscordId, results, status.GameMode, status.TradeKind);
            }
            catch (Exception ex)
            {
                LogUtil.LogErrorLocalized("WebTrade", AppLocalization.Format(UserMessageKeys.PortalTradeDataSaveFailed, ex.Message));
            }
        }

        private static TradeCodeStorage.CompletedWebTrade BuildCompletedResult(string requested, T result)
        {
            var partyBytes = result.Species > 0 ? new byte[result.SIZE_PARTY] : [];
            if (partyBytes.Length > 0) result.WriteDecryptedDataParty(partyBytes);
            return new(requested, result.FileName,
                result.Species > 0 ? CleanPokemonDisplayName(GameInfo.Strings.Species[result.Species]) : string.Empty, partyBytes);
        }

        private void SaveResult(string requested, T result)
        {
            try
            {
                new TradeCodeStorage().RecordCompletedWebBatch(session.DiscordId, [BuildCompletedResult(requested, result)], status.GameMode, status.TradeKind);
            }
            catch (Exception ex)
            {
                LogUtil.LogErrorLocalized("WebTrade", AppLocalization.Format(UserMessageKeys.PortalTradeDataSaveFailed, ex.Message));
            }
        }

        public void TradeFinished(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, T result)
        {
            bool completed;
            lock (session.Trades.Sync)
            {
                completed = ReferenceEquals(session.Trades.ActiveTrade, status) && status.State is not ("finished" or "cancelled");
                if (completed)
                {
                    status.State = "finished";
                    status.BatchPosition = status.BatchTotal;
                    status.Message = AppLocalization.Format(UserMessageKeys.PortalTradeFinished, pokemonName);
                    status.UpdatedAt = DateTimeOffset.UtcNow;
                    status.IsProcessing = null;
                }
            }
            if (completed)
            {
                if (status.BatchTotal > 1) SaveBatchResults(routine, complete: true, fallback: result);
                else SaveResult(pokemonName, result);
                AddTradeActivity(session.Username, pokemonName);
            }
            OnFinish?.Invoke(routine);
        }

        public void TradeInitialize(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info) =>
            Update("initializing", status.Pictocodes is null ? AppLocalization.Format(UserMessageKeys.PortalTradeInitializing, pokemonName, code)
                : AppLocalization.Format(UserMessageKeys.PortalTradeInitializingPictocodes, pokemonName, status.DisplayCode), routine.InGameName);

        public void TradeSearching(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info) =>
            Update("searching", status.Pictocodes is null ? AppLocalization.Format(UserMessageKeys.PortalTradeSearching, code, routine.InGameName)
                : AppLocalization.Format(UserMessageKeys.PortalTradeSearchingPictocodes, status.DisplayCode, routine.InGameName), routine.InGameName);

        private void Update(string state, string message, string botName = "")
        {
            lock (session.Trades.Sync)
            {
                // Delayed callbacks from old trades must never overwrite a newer request.
                if (!ReferenceEquals(session.Trades.ActiveTrade, status) || status.State is "finished" or "cancelled")
                    return;
                if (IsRegressiveState(status.State, state) && !TryParseTrainerFoundMessage(message, out _))
                    state = status.State;
                status.State = state;
                status.Message = (status.TradeKind is "mystery" or "mysteryEgg") && (state is "processing" or "partner")
                    ? AppLocalization.Get(UserMessageKeys.PortalMysteryProcessing) : message;
                if (!string.IsNullOrWhiteSpace(botName)) status.BotName = botName;
                if (TryParseTrainerFoundMessage(message, out var partner))
                {
                    status.PartnerTrainerName = partner.Name;
                    status.PartnerTid = partner.Tid;
                    status.PartnerSid = partner.Sid;
                }
                status.UpdatedAt = DateTimeOffset.UtcNow;
            }
        }

        private static bool IsRegressiveState(string current, string next)
        {
            return next == "queued" && current is ("initializing" or "searching" or "partner" or "processing");
        }

        private static string GetNotificationState(string? message)
        {
            var text = message ?? string.Empty;
            if (TryParseTrainerFoundMessage(text, out _))
                return "partner";

            return "processing";
        }

        private static bool TryParseTrainerFoundMessage(string? message, out (string Name, string Tid, string Sid) partner) =>
            PortalTrainerIdentity.TryParse(message, out partner);

    }
}
