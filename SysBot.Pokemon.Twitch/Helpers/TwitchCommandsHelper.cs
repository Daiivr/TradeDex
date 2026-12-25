using PKHeX.Core;
using PKHeX.Core.AutoMod;
using SysBot.Base;
using SysBot.Pokemon.Helpers;
using SysBot.Pokemon.Localization;
using System;
using System.Linq;

namespace SysBot.Pokemon.Twitch
{
    public static class TwitchCommandsHelper<T> where T : PKM, new()
    {
        // Helper functions for commands
        public static bool TryCreatePending(TradeQueueInfo<T> info, string setstring, string display, string username, ulong mUserId, bool sub, out TwitchQueue<T>? request, out string msg)
        {
            request = null;
            if (!info.GetCanQueue())
            {
                msg = Localize("Sorry, I am not currently accepting queue requests!");
                return false;
            }

            var set = ShowdownUtil.ConvertToShowdown(setstring);
            if (set == null)
            {
                msg = Localize($"Skipping trade, @{username}: Empty nickname provided for the species.");
                return false;
            }
            var template = AutoLegalityWrapper.GetTemplate(set);
            if (template.Species < 1)
            {
                msg = Localize($"Skipping trade, @{username}: Please read what you are supposed to type as the command argument.");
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
                msg = Localize($"Skipping trade, @{username}: Unable to parse Showdown Set:\n{string.Join("\n", actualInvalidLines.Select(l => l.Value))}");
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
                        msg = Localize($"Skipping trade, @{username}: Failed to generate egg.");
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
                    msg = Localize($"Skipping trade, @{username}: Provided Pokémon content is blocked from trading!");
                    return false;
                }

                if (pkm is T pk)
                {
                    var valid = new LegalityAnalysis(pkm).Valid;
                    if (valid)
                    {
                        request = new TwitchQueue<T>(pk, new PokeTradeTrainerInfo(display, mUserId), username, sub);
                        msg = Localize($"@{username} - added to the waiting list. Whisper your eight-digit trade code to me within two minutes. Do not post it in chat!");
                        return true;
                    }
                }

                var reason = result == "Timeout" ? Localize("Set took too long to generate.") : Localize("Unable to legalize the Pokémon.");
                msg = Localize($"Skipping trade, @{username}: {reason}");
            }
            catch (Exception ex)
            {
                LogUtil.LogSafe(ex, nameof(TwitchCommandsHelper<T>));
                msg = Localize($"Skipping trade, @{username}: An unexpected problem occurred.");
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
                ? Localize("Sorry, you are not currently in the queue.")
                : Localize($"Your trade code is {detail.Trade.Code:0000 0000}");
        }

        private static string GetClearTradeMessage(QueueResultRemove result)
        {
            return result switch
            {
                QueueResultRemove.CurrentlyProcessing => Localize("Looks like you're currently being processed! Did not remove from queue."),
                QueueResultRemove.CurrentlyProcessingRemoved => Localize("Looks like you're currently being processed! Removed from queue."),
                QueueResultRemove.Removed => Localize("Removed you from the queue."),
                _ => Localize("Sorry, you are not currently in the queue."),
            };
        }

        private static string Localize(string message) => AppLocalization.LocalizeRuntimeMessage(message);
    }
}
