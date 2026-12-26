using PKHeX.Core;
using PKHeX.Core.AutoMod;
using SysBot.Base;
using SysBot.Pokemon.Helpers;
using static SysBot.Pokemon.Twitch.TwitchText;
using static SysBot.Pokemon.Localization.TwitchLocalizationKeys;
using System;
using System.Linq;

namespace SysBot.Pokemon.Twitch
{
    public static class TwitchCommandsHelper<T> where T : PKM, new()
    {
        // Helper functions for commands
        public static bool TryCreatePending(TradeQueueInfo<T> info, string setstring, string display, string username, ulong mUserId, bool sub, out TwitchQueue<T>? request, out string msg, bool broadcaster = false, bool requestedViaWhisper = false)
        {
            request = null;
            if (!info.GetCanQueue())
            {
                msg = L(NotAccepting);
                return false;
            }

            if (string.IsNullOrWhiteSpace(setstring))
            {
                msg = L(InvalidSet, username);
                return false;
            }
            var set = ShowdownUtil.ConvertToShowdown(setstring);
            if (set == null)
            {
                msg = L(InvalidSet, username);
                return false;
            }
            var template = AutoLegalityWrapper.GetTemplate(set);
            if (template.Species < 1)
            {
                msg = L(InvalidSpecies, username);
                return false;
            }

            // Filter out batch commands, filters, and custom ALM fields from invalid lines
            var actualInvalidLines = set.InvalidLines.Where(line =>
            {
                var text = line.Value?.Trim();
                if (string.IsNullOrEmpty(text))
                    return false;

                // Skip batch commands and filters
                if (text.StartsWith('.') || text.StartsWith('~'))
                    return false;

                // Skip custom ALM fields
                if (text.StartsWith("Language:", StringComparison.OrdinalIgnoreCase) ||
                    text.StartsWith("Alpha:", StringComparison.OrdinalIgnoreCase))
                    return false;

                return true;
            }).ToList();

            if (actualInvalidLines.Count != 0)
            {
                msg = L(InvalidLines, username, string.Join("; ", actualInvalidLines.Select(l => l.Value)));
                return false;
            }

            try
            {
                var sav = AutoLegalityWrapper.GetTrainerInfo<T>();

                // Check if this is an egg request
                bool isEgg = set.Nickname.Equals("egg", StringComparison.CurrentCultureIgnoreCase) && Breeding.CanHatchAsEgg(set.Species);

                PKM pkm;
                string result;
                if (isEgg)
                {
                    // Reuse the template built above. GetTemplate(set) already parsed the Ball:/.Scale=
                    // lines into its Regen AND removed them from set.InvalidLines, so a fresh
                    // RegenTemplate(set) here would silently drop the user's ball and batch commands.
                    // Generate egg (also applies the user's batch commands, e.g. .Scale=)
                    pkm = AutoLegalityWrapper.GenerateEgg(sav, template, out var eggResult);
                    result = eggResult.ToString();

                    if (eggResult != LegalizationResult.Regenerated)
                    {
                        msg = L(EggFailed, username);
                        return false;
                    }
                }
                else
                {
                    // Normal generation for non-eggs
                    pkm = sav.GetLegal(template, out result);
                }

                var nickname = pkm.Nickname.ToLower();

                if (pkm.Species == 132 && (nickname.Contains("atk") || nickname.Contains("spa") || nickname.Contains("spe") || nickname.Contains("6iv")))
                    pkm = TradeExtensions<T>.DittoTrade(pkm);

                if (!pkm.CanBeTraded())
                {
                    msg = L(BlockedPokemon, username);
                    return false;
                }

                if (pkm is T pk)
                {
                    var valid = new LegalityAnalysis(pkm).Valid;
                    if (valid)
                    {
                        if (TradeExtensions<T>.IsItemBlocked(pk))
                        {
                            msg = L(BlockedItem);
                            return false;
                        }
                        request = new TwitchQueue<T>(pk, new PokeTradeTrainerInfo(display, mUserId), username, sub, broadcaster, requestedViaWhisper);
                        msg = L(typeof(T) == typeof(PB7) ? LgpePendingAdded : PendingAdded, username);
                        return true;
                    }
                }

                msg = L(result == "Timeout" ? LegalTimeout : LegalFailed, username);
            }
            catch (Exception ex)
            {
                LogUtil.LogSafe(ex, nameof(TwitchCommandsHelper<T>));
                msg = L(UnexpectedTrade, username);
            }
            return false;
        }

        public static string ClearTrade(TradeQueueInfo<T> info, string user)
        {
            var result = info.ClearTrade(user);
            return GetClearTradeMessage(result);
        }

        public static string ClearTrade(TradeQueueInfo<T> info, ulong userID)
        {
            var result = info.ClearTrade(userID);
            return GetClearTradeMessage(result);
        }

        public static string GetCode(TradeQueueInfo<T> info, ulong parse)
        {
            var detail = info.GetDetail(parse);
            return detail == null
                ? L(NotQueued)
                : typeof(T) == typeof(PB7) ? TwitchPictocode.Describe(detail.Trade.LGPETradeCode) : L(Code, detail.Trade.Code);
        }

        private static string GetClearTradeMessage(QueueResultRemove result)
        {
            return result switch
            {
                QueueResultRemove.CurrentlyProcessing => L(Processing),
                QueueResultRemove.CurrentlyProcessingRemoved => L(ProcessingRemoved),
                QueueResultRemove.Removed => L(QueueRemoved),
                _ => L(NotQueued),
            };
        }

    }
}
