using PKHeX.Core;
using SysBot.Pokemon.Localization;
using static SysBot.Pokemon.Localization.TwitchLocalizationKeys;

namespace SysBot.Pokemon.Twitch;

internal static class TwitchText
{
    public static string L(string key, params object[] args) => AppLocalization.Format(key, args);

    public static string SpeciesName(ushort species) => GameInfo.GetStrings(AppLocalization.Language == AppLanguage.Spanish ? "es" : "en").Species[species];

    public static string Position<T>(TradeQueueInfo<T> info, ulong userId, int uniqueId, bool includeEstimate = false) where T : PKM, new()
    {
        var result = info.CheckPosition(userId, uniqueId);
        if (!result.InQueue || result.Detail is null)
            return L(NotQueued);
        var position = result.Position + result.BatchNumber - 1;
        var text = L(QueuePosition, position, result.QueueCount, result.Detail.Trade.ID);
        var species = result.Detail.Trade.TradeData.Species;
        if (species != 0)
            text += L(QueuePokemon, SpeciesName(species));
        if (result.TotalBatchTrades > 1)
            text += L(QueueStatusBatch, result.BatchNumber, result.TotalBatchTrades);
        var bots = info.Hub.Bots.Count;
        if (includeEstimate && bots > 0 && position > bots)
            text += L(EstimatedWait, info.Hub.Config.Queues.EstimateDelay(position, bots));
        return text;
    }
}
