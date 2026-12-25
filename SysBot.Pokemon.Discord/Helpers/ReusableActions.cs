using Discord;
using Discord.Net;
using Discord.WebSocket;
using PKHeX.Core;
using SysBot.Base;
using SysBot.Pokemon.Helpers;
using SysBot.Pokemon.Localization;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SysBot.Pokemon.Discord;

public static class ReusableActions
{
    private static readonly string[] separator = [",", ", ", " "];

    // Global rate limiter for Discord DM sends to prevent opening DMs too fast
    private static readonly SemaphoreSlim _dmRateLimiter = new(1, 1);
    private static readonly ConcurrentDictionary<ulong, IDMChannel> _dmChannels = new();
    private static DateTime _lastDmTime = DateTime.MinValue;
    private const int MinDmDelayMs = 2000; // Minimum 2 seconds between DMs to respect Discord rate limits


    public static async Task EchoAndReply(this ISocketMessageChannel channel, string msg)
    {
        // Announce it in the channel the command was entered only if it's not already an echo channel.
        EchoUtil.Echo(msg);
        if (!EchoModule.IsEchoChannel(channel))
            await channel.SendMessageAsync(msg).ConfigureAwait(false);
    }

    public static RequestSignificance GetFavor(this IUser user)
    {
        var mgr = SysCordSettings.Manager;
        if (user.Id == mgr.Owner)
            return RequestSignificance.Owner;
        if (mgr.CanUseSudo(user.Id))
            return RequestSignificance.Favored;
        if (user is SocketGuildUser g)
            return mgr.GetSignificance(g.Roles.Select(z => z.Name));
        return RequestSignificance.None;
    }

    public static string GetFormattedShowdownText(PKM pkm)
    {
        // Start with the base Showdown text split into lines
        var lines = ShowdownParsing.GetShowdownText(pkm).Split('\n').ToList();

        // --- Alpha formatting ---
        if (pkm is IAlpha alpha && alpha.IsAlpha)
        {
            int abilityIndex = lines.FindIndex(l => l.StartsWith("Ability:"));
            if (abilityIndex >= 0)
                lines.Insert(abilityIndex + 1, "Alpha: Yes");
            else
                lines.Add("Alpha: Yes");
        }

        // --- Shiny formatting ---
        if (pkm.IsShiny)
        {
            int shinyIndex = lines.FindIndex(l => l.StartsWith("Shiny:"));

            if (pkm.Version is GameVersion.SW or GameVersion.SH)
            {
                string shiny = (pkm.ShinyXor == 0 || pkm.FatefulEncounter)
                    ? "Shiny: Square"
                    : "Shiny: Star";

                if (shinyIndex >= 0) lines[shinyIndex] = shiny;
                else lines.Add(shiny);
            }
            else
            {
                if (shinyIndex >= 0) lines[shinyIndex] = "Shiny: Yes";
                else lines.Add("Shiny: Yes");
            }
        }

        // Add Egg info if needed
        if (pkm.IsEgg)
            lines.Add("\nPokémon is an egg");

        // Adjust shiny info (only for SWSH)
        if (pkm.IsShiny && pkm.Version is GameVersion.SW or GameVersion.SH)
        {
            int shinyIndex = lines.FindIndex(x => x.Contains("Shiny: Yes"));
            if (shinyIndex >= 0)
            {
                lines[shinyIndex] = (pkm.ShinyXor == 0 || pkm.FatefulEncounter)
                    ? "Shiny: Square"
                    : "Shiny: Star";
            }
        }

        // Insert Ball info after Nature line
        int natureIndex = lines.FindIndex(l => l.Contains("Nature"));
        if (pkm.Ball > (int)Ball.None && natureIndex >= 0)
            lines.Insert(natureIndex + 1, $"Ball: {(Ball)pkm.Ball} Ball");

        // Insert OT, TID, SID, Gender, Language info immediately after Nature line (or at start if Nature not found)
        int insertIndex = natureIndex >= 0 ? natureIndex + 2 : 1; // +2 if Ball inserted
        var trainerInfo = new List<string>
    {
        $"OT: {pkm.OriginalTrainerName}",
        $"TID: {pkm.DisplayTID}",
        $"SID: {pkm.DisplaySID}",
        $"OTGender: {(Gender)pkm.OriginalTrainerGender}",
        $"Language: {(LanguageID)pkm.Language}",
        $".MetDate={pkm.MetDate:yyyy-MM-dd}",
        $".MetLevel={pkm.MetLevel}",
        $".Version={(GameVersion)pkm.Version}",
    };
        lines.InsertRange(insertIndex, trainerInfo);

        // =============================
        // FIXED IV PLACEMENT LOGIC
        // =============================
        if (true)
        {
            string ivLine = $"IVs: {FormatIVs(pkm)}";

            // Remove old IV line if exists
            int oldIVIndex = lines.FindIndex(l => l.StartsWith("IVs:"));
            if (oldIVIndex >= 0)
                lines.RemoveAt(oldIVIndex);

            // Determine placement
            int evIndex = lines.FindIndex(l => l.StartsWith("EVs:"));
            int ballLineIndex = lines.FindIndex(l => l.StartsWith("Ball:"));
            natureIndex = lines.FindIndex(l => l.Contains("Nature")); // reuse variable safely

            if (evIndex >= 0)
                lines.Insert(evIndex + 1, ivLine);
            else if (ballLineIndex >= 0)
                lines.Insert(ballLineIndex, ivLine);
            else if (natureIndex >= 0)
                lines.Insert(natureIndex, ivLine);
            else
                lines.Insert(1, ivLine);
        }

        // Clean up empty lines and join
        lines = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        return Format.Code(string.Join("\n", lines).TrimEnd());
    }

    public static string FormatIVs(PKM pkm)
    {
        Span<int> ivs = stackalloc int[6];
        pkm.GetIVs(ivs);
        return $"{ivs[0]} HP / {ivs[1]} Atk / {ivs[2]} Def / {ivs[4]} SpA / {ivs[5]} SpD / {ivs[3]} Spe";
    }

    public static bool IsPerfectIVs(PKM pkm)
    {
        Span<int> ivs = stackalloc int[6];
        pkm.GetIVs(ivs);
        foreach (var iv in ivs)
            if (iv != 31)
                return false;
        return true;
    }

    public static bool IsHyperTrained(PKM pkm) => pkm is IHyperTrain { HyperTrainFlags: not 0 };


    public static IReadOnlyList<string> GetListFromString(string str)
    {
        // Extract comma separated list
        return str.Split(separator, StringSplitOptions.RemoveEmptyEntries);
    }

    private static async Task<IDMChannel?> GetOrCreateDMAsync(IUser user)
    {
        try
        {
            if (_dmChannels.TryGetValue(user.Id, out var channel))
                return channel;

            // Enforce minimum delay before creating a new DM channel to respect Discord rate limits
            var timeSinceLastDm = DateTime.Now - _lastDmTime;
            if (timeSinceLastDm.TotalMilliseconds < MinDmDelayMs)
            {
                var remainingDelay = MinDmDelayMs - (int)timeSinceLastDm.TotalMilliseconds;
                await Task.Delay(remainingDelay).ConfigureAwait(false);
            }

            var dm = await user.CreateDMChannelAsync().ConfigureAwait(false);
            _dmChannels[user.Id] = dm;
            _lastDmTime = DateTime.Now; // Update after creating DM channel
            return dm;
        }
        catch (HttpException ex) when (ex.DiscordCode.HasValue && ex.DiscordCode.Value == (DiscordErrorCode)40003)
        {
            // Error 40003 = Opening DMs too fast
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.OpeningDmsTooFastWhen_155D03C919, new object?[] { user.Username, user.Id }), "GetOrCreateDMAsync");
            await Task.Delay(5000).ConfigureAwait(false);

            // Try one more time after the delay
            try
            {
                var dm = await user.CreateDMChannelAsync().ConfigureAwait(false);
                _dmChannels[user.Id] = dm;
                _lastDmTime = DateTime.Now;
                return dm;
            }
            catch (Exception retryEx)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToCreateDmChannel_FE9B5CC05B, new object?[] { retryEx.Message }), "GetOrCreateDMAsync");
                return null;
            }
        }
        catch (ObjectDisposedException)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordClientIsDisposedCannot_E8BE587E02), "GetOrCreateDMAsync");
            return null;
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToCreateDmChannel_E4A1F025A2, new object?[] { ex.Message }), "GetOrCreateDMAsync");
            return null;
        }
    }

    public static async Task RepostPKMAsShowdownAsync(this ISocketMessageChannel channel, IAttachment att, SocketUserMessage userMessage)
    {
        if (!EntityDetection.IsSizePlausible(att.Size))
            return;
        var result = await NetUtil.DownloadPKMAsync(att).ConfigureAwait(false);
        if (!result.Success)
            return;

        var pkm = result.Data!;
        await channel.SendPKMAsShowdownSetAsync(pkm, userMessage).ConfigureAwait(false);
    }

    public static async Task SendPKMAsShowdownSetAsync(this ISocketMessageChannel channel, PKM pkm, SocketUserMessage userMessage)
    {
        var txt = GetFormattedShowdownText(pkm);
        bool canGmax = pkm is PK8 pk8 && pk8.CanGigantamax;
        var speciesImageUrl = TradeExtensions<PK9>.PokeImg(pkm, canGmax, false);

        var embed = new EmbedBuilder()
            .WithTitle(AppLocalization.Get(LocalizationKeys.DiscordShowdownSetTitle))
            .WithDescription(txt)
            .WithColor(Color.Blue)
            .WithThumbnailUrl(speciesImageUrl)
            .Build();

        var botMessage = await channel.SendMessageAsync(embed: embed).ConfigureAwait(false); // Send the embed
        var warningMessage = await channel.SendMessageAsync(AppLocalization.Get(LocalizationKeys.DiscordShowdownSelfDestruct)).ConfigureAwait(false);

        _ = Task.Run(async () =>
        {
            await Task.Delay(2000).ConfigureAwait(false);
            await userMessage.DeleteAsync().ConfigureAwait(false);
        });

        _ = Task.Run(async () =>
        {
            await Task.Delay(20000).ConfigureAwait(false);
            await botMessage.DeleteAsync().ConfigureAwait(false);
            await warningMessage.DeleteAsync().ConfigureAwait(false);
        });
    }

    public static async Task SendPKMAsync(this IMessageChannel channel, PKM pkm, string msg = "")
    {
        // Create a unique filename for each Pokémon
        var uniqueId = Guid.NewGuid().ToString("N").Substring(0, 8);
        var fileName = $"{uniqueId}_{PathUtil.CleanFileName(pkm.FileName)}";
        var tmp = Path.Combine(Path.GetTempPath(), fileName);

        try
        {
            // Write the file
            var partyBytes = new byte[pkm.SIZE_PARTY];
            pkm.WriteDecryptedDataParty(partyBytes);
            await File.WriteAllBytesAsync(tmp, partyBytes);

            // Retry logic for handling transient errors
            const int maxRetries = 5;
            int retryCount = 0;
            int delayMs = 1000;

            while (retryCount < maxRetries)
            {
                try
                {
                    // Send the file and WAIT for it to complete
                    await channel.SendFileAsync(tmp, msg);

                    // Add a small delay to ensure Discord processes each file separately
                    await Task.Delay(500);
                    break; // Success, exit retry loop
                }
                catch (ObjectDisposedException)
                {
                    LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordClientIsDisposedCannot_AE62EF4DB8), "SendPKMAsync");
                    return;
                }
                catch (HttpException ex) when (ex.HttpCode == System.Net.HttpStatusCode.TooManyRequests)
                {
                    LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordRateLimitEncounteredRetrying_EFE9D00AAF, new object?[] { delayMs, retryCount + 1, maxRetries }), "SendPKMAsync");
                    await Task.Delay(delayMs);
                    delayMs *= 2;
                    retryCount++;
                }
                catch (HttpException ex) when (ex.HttpCode == System.Net.HttpStatusCode.InternalServerError)
                {
                    retryCount++;
                    if (retryCount >= maxRetries)
                    {
                        LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToSendFileTo_BEF7289142, new object?[] { maxRetries, ex.Message }), "SendPKMAsync");
                        throw;
                    }

                    LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordServerErrorEncounteredRetrying_A563385F00, new object?[] { delayMs, retryCount, maxRetries }), "SendPKMAsync");

                    await Task.Delay(delayMs);
                    delayMs *= 2; // Exponential backoff
                }
            }
        }
        finally
        {
            // Make sure we attempt to delete the temp file even if an exception occurs
            try
            {
                if (File.Exists(tmp))
                    File.Delete(tmp);
            }
            catch (Exception ex)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorDeletingTemporaryFile_C8D340E45F, new object?[] { ex.Message }), "SendPKMAsync");
            }
        }
    }

    public static async Task SendPKMAsync(this IUser user, PKM pkm, string msg = "")
    {
        var uniqueId = Guid.NewGuid().ToString("N")[..8];
        var fileName = $"{uniqueId}_{PathUtil.CleanFileName(pkm.FileName)}";
        var tmpPath = Path.Combine(Path.GetTempPath(), fileName);

        try
        {
            var partyBytes = new byte[pkm.SIZE_PARTY];
            pkm.WriteDecryptedDataParty(partyBytes);
            await File.WriteAllBytesAsync(tmpPath, partyBytes).ConfigureAwait(false);

            // Ensure we don't open DMs too fast - enforce minimum delay between DMs
            await _dmRateLimiter.WaitAsync().ConfigureAwait(false);

            try
            {
                // GetOrCreateDMAsync now handles rate limiting internally
                var dm = await GetOrCreateDMAsync(user).ConfigureAwait(false);
                if (dm == null)
                {
                    LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CouldNotCreateDmChannel_9D59CC0821, new object?[] { user.Username, user.Id }), "SendPKMAsync");
                    return;
                }

                const int maxRetries = 3;
                int delayMs = 2500; // Increased from 1500ms

                for (int attempt = 1; attempt <= maxRetries; attempt++)
                {
                    try
                    {
                        await dm.SendFileAsync(tmpPath, msg).ConfigureAwait(false);
                        _lastDmTime = DateTime.Now; // Update last DM time on success
                        await Task.Delay(750).ConfigureAwait(false); // Increased from 500ms for safer pacing
                        break; // success
                    }
                    catch (ObjectDisposedException)
                    {
                        LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordClientIsDisposedCannot_4716FD2413), "SendPKMAsync");
                        return;
                    }
                    catch (HttpException ex) when (ex.DiscordCode.HasValue && ex.DiscordCode.Value == (DiscordErrorCode)40003)
                    {
                        // ❌ 40003 = Opening DMs too fast
                        LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.OpeningDmsTooFastWaiting_30E63D853E, new object?[] { user.Username, user.Id }), "SendPKMAsync");

                        // Remove cached DM channel to force recreation with proper delay
                        _dmChannels.TryRemove(user.Id, out _);

                        if (attempt < maxRetries)
                        {
                            await Task.Delay(5000).ConfigureAwait(false); // Wait 5 seconds for error 40003
                            continue;
                        }
                        break; // Give up after max retries
                    }
                    catch (HttpException ex) when (ex.DiscordCode == DiscordErrorCode.CannotSendMessageToUser)
                    {
                        // User has DMs disabled or bot is blocked
                        LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CannotSendMessagesToUser_943A9A2C7C, new object?[] { user.Username, user.Id }), "SendPKMAsync");
                        break;
                    }
                    catch (HttpException ex) when (ex.HttpCode == System.Net.HttpStatusCode.TooManyRequests)
                    {
                        if (attempt == maxRetries)
                        {
                            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.RateLimitedWhenDmingAfter_BBDC295241, new object?[] { user.Username, maxRetries }), "SendPKMAsync");
                            break;
                        }

                        LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.RateLimitedSendingDmTo_997F8FB8DA, new object?[] { user.Username, delayMs, attempt, maxRetries }), "SendPKMAsync");
                        await Task.Delay(delayMs).ConfigureAwait(false);
                        delayMs *= 2; // Exponential backoff
                    }
                    catch (HttpException ex)
                    {
                        if (attempt == maxRetries)
                        {
                            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FailedToDmAfterAttempts_498BDEC923, new object?[] { user.Username, maxRetries, ex.Message }), "SendPKMAsync");
                            throw;
                        }

                        LogUtil.LogInfoLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordErrorSendingDmTo_E5FE286D0C, new object?[] { user.Username, delayMs, attempt, maxRetries }), "SendPKMAsync");
                        await Task.Delay(delayMs).ConfigureAwait(false);
                        delayMs *= 2;
                    }
                }
            }
            finally
            {
                _dmRateLimiter.Release();
            }
        }
        finally
        {
            try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
        }
    }

    public static string StripCodeBlock(string str) => str
        .Replace("`\n", "")
        .Replace("\n`", "")
        .Replace("`", "")
        .Trim();
}
