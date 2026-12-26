using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SysBot.Pokemon.Twitch;

internal sealed record TwitchPeer(Guid Id, string Channel, string Game, char Prefix);
internal sealed record TwitchOwnedTrade(bool Pending, bool Queued);
internal sealed record TwitchRoute(TwitchPeer Peer, TwitchMessage Message, string? Hint = null);

internal static class TwitchSharedRouting
{
    private static readonly HashSet<string> Games = new(StringComparer.OrdinalIgnoreCase)
        { "sv", "swsh", "bdsp", "la", "lgpe", "plza" };
    private static readonly HashSet<string> Commands = new(StringComparer.OrdinalIgnoreCase)
        { "trade", "t", "intercambio", "ts", "queue", "position", "cola", "posición", "posicion", "tc", "cancel", "remove", "cancelar", "code", "codigo", "código", "help", "tutorial", "donate", "discord", "tca", "pr", "pc", "tt", "tcu" };
    private static readonly HashSet<string> OwnershipCommands = new(StringComparer.OrdinalIgnoreCase)
        { "ts", "queue", "position", "cola", "posición", "posicion", "tc", "cancel", "remove", "cancelar", "code", "codigo", "código" };

    public static bool ValidPeer(TwitchPeer peer) => peer.Id != Guid.Empty &&
        ulong.TryParse(peer.Channel, out var channel) && channel > 0 &&
        Games.Contains(peer.Game) && !char.IsWhiteSpace(peer.Prefix) && !char.IsControl(peer.Prefix);

    private static TwitchMessage ForPeer(TwitchMessage message, TwitchPeer peer, string? text = null) =>
        message with { Text = text ?? message.Text, Broadcaster = message.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture) == peer.Channel };

    internal static async Task<TwitchRoute?> RouteAsync(TwitchMessage message, TwitchPeer[] peers, Func<TwitchPeer, ulong, Task<TwitchOwnedTrade?>> ownership)
    {
        // Never route a chat event outside its source channel. Whisper events have no channel.
        var candidates = peers.Where(p => message.Whisper || p.Channel == message.ChannelId).ToArray();
        if (candidates.Length == 0) return null;
        var text = message.Text.Trim();
        if (text.Length == 0) return null;
        var prefixCandidates = candidates.Where(p => p.Prefix == text[0]).ToArray();
        if (prefixCandidates.Length != 0)
        {
            var parts = text[1..].Trim().Split(' ', 2, StringSplitOptions.TrimEntries);
            if (parts[0].Length == 0) return null;
            if (Games.Contains(parts[0]))
            {
                var selected = prefixCandidates.Where(p => p.Game.Equals(parts[0], StringComparison.OrdinalIgnoreCase)).ToArray();
                if (selected.Length != 1)
                    return Hint(prefixCandidates, message);
                var body = parts.Length == 2 ? parts[1].Trim() : string.Empty;
                if (body.Length == 0) return Hint(selected, message);
                var first = body.Split(' ', 2, StringSplitOptions.TrimEntries)[0];
                // Explicit private selectors may precede raw numeric or pictogram codes.
                var rewritten = Commands.Contains(first) ? selected[0].Prefix + body : message.Whisper ? body : string.Empty;
                return rewritten.Length == 0 ? null : new TwitchRoute(selected[0], ForPeer(message, selected[0], rewritten));
            }
            if (!Commands.Contains(parts[0])) return null;
            if (prefixCandidates.Length == 1) return new TwitchRoute(prefixCandidates[0], ForPeer(message, prefixCandidates[0]));
            // A request/status always refers to a distinct game. Never broadcast to multiple hubs.
            if (OwnershipCommands.Contains(parts[0]))
            {
                var owners = await OwnersAsync(prefixCandidates, message.UserId, ownership, pendingOnly: false).ConfigureAwait(false);
                if (owners is { Length: 1 }) return new TwitchRoute(owners[0], ForPeer(message, owners[0]));
            }
            return Hint(prefixCandidates, message);
        }
        if (!message.Whisper) return null; // codes in public chat never enter any hub
        if (candidates.Length == 1) return new TwitchRoute(candidates[0], ForPeer(message, candidates[0]));
        var pending = await OwnersAsync(candidates, message.UserId, ownership, pendingOnly: true).ConfigureAwait(false);
        if (pending is { Length: 1 }) return new TwitchRoute(pending[0], ForPeer(message, pending[0]));
        // If multiple games have a pending request, or a peer couldn't be queried, ask explicitly.
        // Do not reply to every unrelated direct message when nobody has a pending trade.
        if (pending == null || pending.Length > 1) return Hint(pending ?? candidates, message);
        return null;
    }

    private static async Task<TwitchPeer[]?> OwnersAsync(TwitchPeer[] candidates, ulong userId, Func<TwitchPeer, ulong, Task<TwitchOwnedTrade?>> ownership, bool pendingOnly)
    {
        var result = await Task.WhenAll(candidates.Select(async p => (Peer: p, Owned: await ownership(p, userId).ConfigureAwait(false)))).ConfigureAwait(false);
        // Unknown is NOT "no pending request": fail closed so a private code cannot be sent to the wrong game.
        if (result.Any(r => r.Owned == null)) return null;
        return result.Where(r => r.Owned!.Pending || (!pendingOnly && r.Owned.Queued)).Select(r => r.Peer).ToArray();
    }

    private static TwitchRoute Hint(TwitchPeer[] candidates, TwitchMessage message)
    {
        var peer = candidates.OrderBy(p => p.Game, StringComparer.Ordinal).ThenBy(p => p.Id).First();
        var choices = string.Join(", ", candidates.Select(p => $"{p.Prefix}{p.Game}").Distinct().OrderBy(s => s, StringComparer.Ordinal));
        // A hint can be served by any candidate, so never include the original whisper
        // in its IPC payload. The only marker distinguishes optional commands vs the code handshake.
        var text = message.Text.Trim();
        var command = text.Length > 0 && candidates.Any(p => p.Prefix == text[0]);
        if (command)
        {
            var parts = text[1..].Trim().Split(' ', 2, StringSplitOptions.TrimEntries);
            var name = parts[0];
            if (Games.Contains(name) && parts.Length > 1)
                name = parts[1].Split(' ', 2, StringSplitOptions.TrimEntries)[0];
            // $code is also part of the mandatory private handshake.
            command = Commands.Contains(name) && !name.Equals("code", StringComparison.OrdinalIgnoreCase) &&
                !name.Equals("codigo", StringComparison.OrdinalIgnoreCase) && !name.Equals("código", StringComparison.OrdinalIgnoreCase);
        }
        return new TwitchRoute(peer, ForPeer(message, peer, command ? peer.Prefix.ToString() : string.Empty), choices);
    }
}
