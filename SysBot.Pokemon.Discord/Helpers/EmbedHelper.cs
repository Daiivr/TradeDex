using Discord;
using Discord.Net;
using PKHeX.Core;
using SysBot.Base;
using SysBot.Pokemon.Helpers;
using SysBot.Pokemon.Localization;
using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace SysBot.Pokemon.Discord;

public static class EmbedHelper
{
    // Rate limiter for DM operations to prevent "opening DMs too fast" errors
    private static readonly SemaphoreSlim _dmRateLimiter = new(1, 1);
    private static readonly ConcurrentDictionary<ulong, IDMChannel> _dmChannels = new();
    private static DateTime _lastDmTime = DateTime.MinValue;
    private const int MinDmDelayMs = 2000; // Minimum 2 seconds between DMs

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
            _lastDmTime = DateTime.Now;
            return dm;
        }
        catch (HttpException ex) when (ex.DiscordCode.HasValue && ex.DiscordCode.Value == (DiscordErrorCode)40003)
        {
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

    public static async Task SendNotificationEmbedAsync(IUser user, string message)
    {
        await _dmRateLimiter.WaitAsync().ConfigureAwait(false);
        try
        {
            var dm = await GetOrCreateDMAsync(user).ConfigureAwait(false);
            if (dm == null)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CouldNotCreateDmChannel_7E2E87DAE1, new object?[] { user.Username, user.Id }), "SendNotificationEmbedAsync");
                return;
            }

            var embed = new EmbedBuilder()
                .WithTitle(AppLocalization.Get(LocalizationKeys.DiscordNoticeTitle))
                .WithDescription(message)
                .WithTimestamp(DateTimeOffset.Now)
                .WithThumbnailUrl("https://raw.githubusercontent.com/hexbyt3/sprites/main/exclamation.gif")
                .WithColor(Color.Red)
                .Build();

            await dm.SendMessageAsync(embed: embed).ConfigureAwait(false);
            _lastDmTime = DateTime.Now;
        }
        catch (ObjectDisposedException)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordClientDisposedWhenSending_9C993D257B), "SendNotificationEmbedAsync");
        }
        catch (HttpException ex) when (ex.DiscordCode.HasValue && ex.DiscordCode.Value == (DiscordErrorCode)40003)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.OpeningDmsTooFastUser_EBECC59460, new object?[] { user.Username, user.Id }), "SendNotificationEmbedAsync");
            _dmChannels.TryRemove(user.Id, out _);
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorSendingNotificationEmbed_A355C06595, new object?[] { ex.Message }), "SendNotificationEmbedAsync");
        }
        finally
        {
            _dmRateLimiter.Release();
        }
    }

    public static async Task SendTradeCanceledEmbedAsync(IUser user, string reason)
    {
        await _dmRateLimiter.WaitAsync().ConfigureAwait(false);
        try
        {
            var dm = await GetOrCreateDMAsync(user).ConfigureAwait(false);
            if (dm == null)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CouldNotCreateDmChannel_100040BC14, new object?[] { user.Username, user.Id }), "SendTradeCanceledEmbedAsync");
                return;
            }

            var embed = new EmbedBuilder()
                .WithTitle(AppLocalization.Get(LocalizationKeys.DiscordTradeCanceledTitle))
                .WithDescription(AppLocalization.Format(LocalizationKeys.DiscordTradeCanceledDescription, reason))
                .WithTimestamp(DateTimeOffset.Now)
                .WithThumbnailUrl("https://raw.githubusercontent.com/hexbyt3/sprites/main/dmerror.gif")
                .WithColor(Color.Red)
                .Build();

            await dm.SendMessageAsync(embed: embed).ConfigureAwait(false);
            _lastDmTime = DateTime.Now;
        }
        catch (ObjectDisposedException)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordClientDisposedWhenSending_7E605C4C41), "SendTradeCanceledEmbedAsync");
        }
        catch (HttpException ex) when (ex.DiscordCode.HasValue && ex.DiscordCode.Value == (DiscordErrorCode)40003)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.OpeningDmsTooFastUser_EBECC59460, new object?[] { user.Username, user.Id }), "SendTradeCanceledEmbedAsync");
            _dmChannels.TryRemove(user.Id, out _);
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorSendingTradeCanceledEmbed_803B62F7A5, new object?[] { ex.Message }), "SendTradeCanceledEmbedAsync");
        }
        finally
        {
            _dmRateLimiter.Release();
        }
    }

    public static async Task SendTradeCodeEmbedAsync(IUser user, int code)
    {
        await _dmRateLimiter.WaitAsync().ConfigureAwait(false);
        try
        {
            var dm = await GetOrCreateDMAsync(user).ConfigureAwait(false);
            if (dm == null)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CouldNotCreateDmChannel_0E430FA616, new object?[] { user.Username, user.Id }), "SendTradeCodeEmbedAsync");
                return;
            }

            var embed = new EmbedBuilder()
                .WithTitle(AppLocalization.Get(LocalizationKeys.DiscordTradeCodeTitle))
                .WithDescription(AppLocalization.Format(LocalizationKeys.DiscordTradeCodeDescription, code))
                .WithTimestamp(DateTimeOffset.Now)
                .WithThumbnailUrl("https://raw.githubusercontent.com/hexbyt3/sprites/main/tradecode.gif")
                .WithColor(Color.Blue)
                .Build();

            await dm.SendMessageAsync(embed: embed).ConfigureAwait(false);
            _lastDmTime = DateTime.Now;
        }
        catch (ObjectDisposedException)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordClientDisposedWhenSending_680ABA57B9), "SendTradeCodeEmbedAsync");
        }
        catch (HttpException ex) when (ex.DiscordCode.HasValue && ex.DiscordCode.Value == (DiscordErrorCode)40003)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.OpeningDmsTooFastUser_EBECC59460, new object?[] { user.Username, user.Id }), "SendTradeCodeEmbedAsync");
            _dmChannels.TryRemove(user.Id, out _);
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorSendingTradeCodeEmbed_960DAB717E, new object?[] { ex.Message }), "SendTradeCodeEmbedAsync");
        }
        finally
        {
            _dmRateLimiter.Release();
        }
    }

    public static async Task SendTradeFinishedEmbedAsync<T>(IUser user, string message, T pk, bool isMysteryEgg, bool isMysteryTrade = false, PokeTradeType type = PokeTradeType.Specific)
        where T : PKM, new()
    {
        try
        {
            string thumbnailUrl;

            if (isMysteryEgg)
            {
                thumbnailUrl = GetMysteryEggTypeImageUrl(pk);
            }
            else if (isMysteryTrade)
            {
                thumbnailUrl = "https://i.imgur.com/FdESYAv.png";
            }
            else if (type == PokeTradeType.Item)
            {
                thumbnailUrl = GetItemImageUrl(pk.HeldItem);
            }
            else
            {
                thumbnailUrl = TradeExtensions<T>.PokeImg(pk, false, true, null);
            }

            var embed = new EmbedBuilder()
                .WithTitle(AppLocalization.Get(LocalizationKeys.DiscordTradeCompletedTitle))
                .WithDescription(message)
                .WithTimestamp(DateTimeOffset.Now)
                .WithThumbnailUrl(thumbnailUrl)
                .WithColor(Color.Teal)
                .Build();

            await user.SendMessageAsync(embed: embed).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordClientDisposedWhenSending_EF79E7F037), "SendTradeFinishedEmbedAsync");
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorSendingTradeFinishedEmbed_F987377A6C, new object?[] { ex.Message }), "SendTradeFinishedEmbedAsync");
        }
    }

    public static async Task SendTradeInitializingEmbedAsync(IUser user, string speciesName, int code, bool isMysteryEgg, string? message = null, bool isMysteryTrade = false)
    {
        await _dmRateLimiter.WaitAsync().ConfigureAwait(false);
        try
        {
            var dm = await GetOrCreateDMAsync(user).ConfigureAwait(false);
            if (dm == null)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CouldNotCreateDmChannel_180F625A09, new object?[] { user.Username, user.Id }), "SendTradeInitializingEmbedAsync");
                return;
            }

            if (isMysteryEgg)
            {
                speciesName = $"**{AppLocalization.Get(LocalizationKeys.DiscordMysteryEgg)}**";
            }
            else if (isMysteryTrade)
            {
                speciesName = $"**{AppLocalization.Get(LocalizationKeys.DiscordMysteryPokemon)}**";
            }

            var embed = new EmbedBuilder()
                .WithTitle(AppLocalization.Get(LocalizationKeys.DiscordLoadingTradeMenuTitle))
                .WithDescription(AppLocalization.Format(LocalizationKeys.DiscordTradeMenuDescription, speciesName, code))
                .WithTimestamp(DateTimeOffset.Now)
                .WithThumbnailUrl("https://raw.githubusercontent.com/hexbyt3/sprites/main/initializing.gif")
                .WithColor(Color.Orange);

            if (!string.IsNullOrEmpty(message))
            {
                embed.WithDescription($"{embed.Description}\n\n{message}");
            }

            var builtEmbed = embed.Build();
            await dm.SendMessageAsync(embed: builtEmbed).ConfigureAwait(false);
            _lastDmTime = DateTime.Now;
        }
        catch (ObjectDisposedException)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordClientDisposedWhenSending_AB2C476066), "SendTradeInitializingEmbedAsync");
        }
        catch (HttpException ex) when (ex.DiscordCode.HasValue && ex.DiscordCode.Value == (DiscordErrorCode)40003)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.OpeningDmsTooFastUser_EBECC59460, new object?[] { user.Username, user.Id }), "SendTradeInitializingEmbedAsync");
            _dmChannels.TryRemove(user.Id, out _);
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorSendingTradeInitializingEmbed_67BE16E2AE, new object?[] { ex.Message }), "SendTradeInitializingEmbedAsync");
        }
        finally
        {
            _dmRateLimiter.Release();
        }
    }

    private static string GetMysteryEggTypeImageUrl<T>(T pk) where T : PKM, new()
    {
        var pi = pk.PersonalInfo;
        var typeNames = new[]
        {
            "Normal", "Fighting", "Flying", "Poison", "Ground", "Rock", "Bug", "Ghost",
            "Steel", "Fire", "Water", "Grass", "Electric", "Psychic", "Ice", "Dragon",
            "Dark", "Fairy"
        };

        var typeIndex = pi.Type1;
        var typeName = typeIndex < typeNames.Length ? typeNames[typeIndex] : "Normal";
        return $"https://raw.githubusercontent.com/Daiivr/SysBot-Images/refs/heads/main/MysteryEggs/MEgg_{typeName}.png";
    }

    private static string GetItemImageUrl(int item)
    {
        if (item <= 0)
            return string.Empty;

        var itemName = GameInfo.GetStrings("en").itemlist[item]
            .ToLower()
            .Replace(" ", "")
            .Replace("é", "e");
        return $"https://serebii.net/itemdex/sprites/sv/{itemName}.png";
    }

    public static async Task SendTradeSearchingEmbedAsync(IUser user, string trainerName, string inGameName, string? message = null)
    {
        await _dmRateLimiter.WaitAsync().ConfigureAwait(false);
        try
        {
            var dm = await GetOrCreateDMAsync(user).ConfigureAwait(false);
            if (dm == null)
            {
                LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.CouldNotCreateDmChannel_811C11FE37, new object?[] { user.Username, user.Id }), "SendTradeSearchingEmbedAsync");
                return;
            }

            var cleanTrainerName = trainerName.Trim();
            var embed = new EmbedBuilder()
                .WithTitle(AppLocalization.Get(LocalizationKeys.DiscordNowSearchingTitle))
                .WithDescription(AppLocalization.Format(LocalizationKeys.DiscordSearchingDescription, cleanTrainerName, inGameName))
                .WithTimestamp(DateTimeOffset.Now)
                .WithThumbnailUrl("https://raw.githubusercontent.com/hexbyt3/sprites/main/searching.gif")
                .WithColor(Color.Green);

            if (!string.IsNullOrEmpty(message))
            {
                embed.WithDescription($"{embed.Description}\n\n{message}");
            }

            var builtEmbed = embed.Build();
            await dm.SendMessageAsync(embed: builtEmbed).ConfigureAwait(false);
            _lastDmTime = DateTime.Now;
        }
        catch (ObjectDisposedException)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.DiscordClientDisposedWhenSending_ABE2E7CAC8), "SendTradeSearchingEmbedAsync");
        }
        catch (HttpException ex) when (ex.DiscordCode.HasValue && ex.DiscordCode.Value == (DiscordErrorCode)40003)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.OpeningDmsTooFastUser_EBECC59460, new object?[] { user.Username, user.Id }), "SendTradeSearchingEmbedAsync");
            _dmChannels.TryRemove(user.Id, out _);
        }
        catch (Exception ex)
        {
            LogUtil.LogErrorLocalized(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.ErrorSendingTradeSearchingEmbed_637462FAA4, new object?[] { ex.Message }), "SendTradeSearchingEmbedAsync");
        }
        finally
        {
            _dmRateLimiter.Release();
        }
    }
}
