using PKHeX.Core;
using System;

namespace SysBot.Pokemon.Twitch
{
    public class TwitchQueue<T> where T : PKM, new()
    {
        public TwitchQueue(T pkm, PokeTradeTrainerInfo trainer, string username, bool subscriber, bool broadcaster = false, bool requestedViaWhisper = false)
        {
            Pokemon = pkm;
            Trainer = trainer;
            UserName = username;
            IsSubscriber = subscriber;
            IsBroadcaster = broadcaster;
            RequestedViaWhisper = requestedViaWhisper;
        }

        public DateTime CreatedAt { get; } = DateTime.UtcNow;

        public string DisplayName => Trainer.TrainerName;

        public bool IsSubscriber { get; }

        public bool IsBroadcaster { get; }
        public bool RequestedViaWhisper { get; }

        public T Pokemon { get; }

        public PokeTradeTrainerInfo Trainer { get; }

        public string UserName { get; }
    }
}
