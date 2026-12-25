using PKHeX.Core;
using SysBot.Pokemon.Localization;
using static SysBot.Pokemon.Twitch.TwitchText;
using static SysBot.Pokemon.Localization.TwitchLocalizationKeys;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SysBot.Pokemon.Twitch
{
    public class TwitchTradeNotifier<T> : IPokeTradeNotifier<T> where T : PKM, new()
    {
        private int BatchTradeNumber { get; set; } = 1;
        private int TotalBatchTrades { get; set; } = 1;

        public TwitchTradeNotifier(T data, PokeTradeTrainerInfo info, TwitchSettings settings,
            Action<string, TwitchMessageDestination> send, int batchTradeNumber = 1, int totalBatchTrades = 1)
        {
            Data = data;
            Info = info;
            Settings = settings;
            Send = send;
            BatchTradeNumber = batchTradeNumber;
            TotalBatchTrades = totalBatchTrades;
        }

        public Action<PokeRoutineExecutor<T>>? OnFinish { private get; set; }
        private T Data { get; set; }
        private PokeTradeTrainerInfo Info { get; }
        private TwitchSettings Settings { get; }
        private Action<string, TwitchMessageDestination> Send { get; }

        public Task SendInitialQueueUpdate()
        {
            return Task.CompletedTask;
        }

        // Dummy methods because not available on Twitch.
        public void SendEtumrepEmbed(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, IReadOnlyList<PA8> pkms)
        { }

        public void UpdateBatchProgress(int currentBatchNumber, T currentPokemon, int uniqueTradeID)
        {
            BatchTradeNumber = currentBatchNumber;
            Data = currentPokemon;
            // uniqueTradeID is not used in Twitch notifier
        }

        public void SendIncompleteEtumrepEmbed(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, string msg, IReadOnlyList<PA8> pkms)
        { }

        public void SendNotification(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, string message) => SendLocalizedNotification(routine, info, Localize(message));

    public void SendLocalizedNotification(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, string message)
        {

            SendMessage($"@{info.Trainer.TrainerName}: {message}", Settings.NotifyDestination, info.Code);
        }

        public void SendNotification(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, PokeTradeSummary message)
        {
            var msg = message.Summary;
            if (message.Details.Count > 0)
                msg += ", " + string.Join(", ", message.Details.Select(z => $"{z.Heading}: {z.Detail}"));
            msg = Localize(msg);
            SendMessage(msg, Settings.NotifyDestination, info.Code);
        }

        public void SendNotification(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, T result, string message) => SendLocalizedNotification(routine, info, result, Localize(message));

    public void SendLocalizedNotification(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, T result, string message)
        {
            var msg = L(FileDetails, result.FileName, message);
            SendMessage(msg, Settings.NotifyDestination, info.Code);
        }

        public void TradeCanceled(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, PokeTradeResult msg)
        {
            OnFinish?.Invoke(routine);
            var line = L(TwitchLocalizationKeys.TradeCanceled, info.Trainer.TrainerName, msg.GetDescription().Trim('_'));
            SendMessage(line, Settings.TradeCanceledDestination, info.Code);
        }

        public void TradeFinished(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info, T result)
        {
            OnFinish?.Invoke(routine);
            var tradedToUser = Data.Species;

            string message;
            if (TotalBatchTrades > 1)
            {
                if (BatchTradeNumber == TotalBatchTrades)
                {
                    message = L(BatchFinished, info.Trainer.TrainerName, TotalBatchTrades);
                }
                else
                {
                    message = L(BatchProgress, info.Trainer.TrainerName, BatchTradeNumber, TotalBatchTrades);
                }
            }
            else
            {
                message = tradedToUser != 0 ? L(TradeFinishedPokemon, info.Trainer.TrainerName, SpeciesName(tradedToUser)) : L(TwitchLocalizationKeys.TradeFinished, info.Trainer.TrainerName);
            }

            SendMessage(message, Settings.TradeFinishDestination, info.Code);
        }

        public void TradeInitialize(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info)
        {
            var receive = Data.Species == 0 ? string.Empty : Data.IsEgg || (Data.Species == 132 && Data.IsNicknamed) ? $" ({Data.Species} ({Data.Nickname}))" : $" ({Data.Nickname})";
            var msg = L(TradeInitializing, info.Trainer.TrainerName, info.ID, receive);
            var dest = Settings.TradeStartDestination;
            if (dest == TwitchMessageDestination.Whisper)
                msg += " " + L(Code, info.Code);
            // The private destination can contain a trade code: never log it.
            SendMessage(msg, dest, info.Code);
        }

        public void TradeSearching(PokeRoutineExecutor<T> routine, PokeTradeDetail<T> info)
        {
            var message = L(TwitchLocalizationKeys.TradeSearching, Info.TrainerName, routine.InGameName);
            var dest = Settings.TradeSearchDestination;
            if (dest == TwitchMessageDestination.Channel)
                message += L(SearchCode);
            else if (dest == TwitchMessageDestination.Whisper)
                message += " " + L(Code, info.Code);
            SendMessage(message, dest, info.Code);
        }

        private void SendMessage(string message, TwitchMessageDestination dest, int code)
        {
            if (dest == TwitchMessageDestination.Disabled) return;
            if (dest == TwitchMessageDestination.Channel)
            {
                // Generic core notifications must never reveal a private link code publicly.
                message = message.Replace($"{code:0000 0000}", "[**** ****]", StringComparison.Ordinal)
                    .Replace($"{code:00000000}", "[********]", StringComparison.Ordinal);
            }
            Send(message, dest);
        }

        private static string Localize(string message) => AppLocalization.LocalizeRuntimeMessage(message);
    }
}
