using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PKHeX.Core;

namespace SysBot.Pokemon.Helpers;

/// <summary>Only the explicitly supported, in-game attributes from the portal editor.
/// These are not arbitrary batch edits. The caller must run full legality after applying them.</summary>
public sealed class PortalGameTraits
{
    private static readonly string[] StatNames = ["HP", "Atk", "Def", "SpA", "SpD", "Spe"];
    private static readonly string[] ContestNames = ["Cool", "Beauty", "Cute", "Smart", "Tough", "Sheen"];
    public int?[] Effort { get; private set; } = new int?[6];
    public int?[] Awakening { get; private set; } = new int?[6];
    public int?[] Contest { get; private set; } = new int?[6];
    public bool? Alpha { get; private set; }
    public bool? Gigantamax { get; private set; }
    public int? DynamaxLevel { get; private set; }
    public int? Scale { get; private set; }
    public Ball? CaptureBall { get; private set; }
    public int? Friendship { get; private set; }

    public static IReadOnlyList<Ball> BallsFor(ProgramMode mode) => mode switch
    {
        ProgramMode.LA => Enum.GetValues<Ball>().Where(ball => ball is >= Ball.LAPoke and <= Ball.LAOrigin).ToArray(),
        ProgramMode.LGPE => [Ball.Master, Ball.Ultra, Ball.Great, Ball.Poke, Ball.Premier],
        ProgramMode.SWSH or ProgramMode.BDSP or ProgramMode.SV or ProgramMode.PLZA =>
            Enum.GetValues<Ball>().Where(ball => ball is >= Ball.Master and <= Ball.Beast).ToArray(),
        _ => []
    };

    public static ProgramMode ModeFor(PKM pk) => pk switch
    {
        PK8 => ProgramMode.SWSH, PB8 => ProgramMode.BDSP, PA8 => ProgramMode.LA,
        PK9 => ProgramMode.SV, PB7 => ProgramMode.LGPE, PA9 => ProgramMode.PLZA,
        _ => ProgramMode.None
    };

    public static bool TryParse(string source, ProgramMode mode, out string showdown, out PortalGameTraits traits)
    {
        traits = new();
        showdown = string.Empty;
        var kept = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var idx = line.IndexOf(':');
            if (idx < 0) { kept.Add(line); continue; }
            var key = line[..idx].Trim().ToUpperInvariant();
            var value = line[(idx + 1)..].Trim();
            // Alpha and Gmax are encounter/generation constraints. Preserve their proper
            // Showdown spelling; only enforce them in the games where native mechanics exist.
            switch (key)
            {
                case "ALPHA" when mode is ProgramMode.LA or ProgramMode.PLZA:
                    if (!seen.Add(key) || !TryBoolean(value, out var alpha)) return false;
                    traits.Alpha = alpha;
                    kept.Add(alpha ? "Alpha: Yes" : "Alpha: No");
                    break;
                case "GIGANTAMAX" when mode == ProgramMode.SWSH:
                    if (!seen.Add(key) || !TryBoolean(value, out var gigantamax)) return false;
                    traits.Gigantamax = gigantamax;
                    if (gigantamax) kept.Add("Gigantamax: Yes");
                    break;
                case "DYNAMAX LEVEL" when mode == ProgramMode.SWSH:
                    if (!seen.Add(key) || !TryNumber(value, 10, out var dynamax)) return false;
                    traits.DynamaxLevel = dynamax;
                    kept.Add("Dynamax Level: " + dynamax);
                    break;
                // Portal-specific friendly clauses. Remove them before PKHeX parses
                // Showdown; apply only these typed values after generation.
                case "EFFORT LEVELS":
                    if (mode != ProgramMode.LA || !seen.Add(key) || !TrySpread(value, StatNames, 10, out var effort)) return false;
                    traits.Effort = effort;
                    break;
                case "AWAKENING VALUES":
                    if (mode != ProgramMode.LGPE || !seen.Add(key) || !TrySpread(value, StatNames, 200, out var awakening)) return false;
                    traits.Awakening = awakening;
                    break;
                case "CONTEST STATS":
                    if (mode != ProgramMode.BDSP || !seen.Add(key) || !TrySpread(value, ContestNames, 255, out var contest)) return false;
                    traits.Contest = contest;
                    break;
                case "PORTAL SCALE":
                    if (mode is not (ProgramMode.SV or ProgramMode.PLZA) || !seen.Add(key) || !TryNumber(value, 255, out var scale)) return false;
                    traits.Scale = scale;
                    break;
                case "CAPTURE BALL":
                    if (!seen.Add(key) || !Enum.TryParse<Ball>(value, true, out var ball) || !BallsFor(mode).Contains(ball)) return false;
                    traits.CaptureBall = ball;
                    kept.Add("Ball: " + ball);
                    break;
                case "PORTAL FRIENDSHIP":
                    if (!seen.Add(key) || !TryNumber(value, 255, out var friendship)) return false;
                    traits.Friendship = friendship;
                    kept.Add("Happiness: " + friendship);
                    break;
                default:
                    kept.Add(line);
                    break;
            }
        }
        showdown = string.Join("\n", kept);
        return true;
    }

    private static bool TryBoolean(string value, out bool result)
    {
        result = value.Equals("Yes", StringComparison.OrdinalIgnoreCase);
        return result || value.Equals("No", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryNumber(string value, int max, out int number) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number >= 0 && number <= max;

    private static bool TrySpread(string value, string[] names, int max, out int?[] result)
    {
        result = new int?[names.Length];
        foreach (var entry in value.Split('/'))
        {
            var tokens = entry.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length != 2 || !TryNumber(tokens[0], max, out int number)) return false;
            var index = Array.FindIndex(names, name => name.Equals(tokens[1], StringComparison.OrdinalIgnoreCase));
            if (index < 0 || result[index].HasValue) return false;
            result[index] = number;
        }
        return result.Any(x => x.HasValue);
    }

    private static int[] VisualIVs(PKM pk) => [pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPA, pk.IV_SPD, pk.IV_SPE];

    public static int[] EffortLevels(PA8 pk)
    {
        int[] values = [pk.GV_HP, pk.GV_ATK, pk.GV_DEF, pk.GV_SPA, pk.GV_SPD, pk.GV_SPE];
        var ivs = VisualIVs(pk);
        return values.Select((v, i) => Math.Min(10, v + GanbaruExtensions.GetBias(ivs[i]))).ToArray();
    }

    public static int[] AwakeningValues(PB7 pk) => [pk.AV_HP, pk.AV_ATK, pk.AV_DEF, pk.AV_SPA, pk.AV_SPD, pk.AV_SPE];
    public static int[] ContestValues(PB8 pk) => [pk.ContestCool, pk.ContestBeauty, pk.ContestCute, pk.ContestSmart, pk.ContestTough, pk.ContestSheen];

    public bool TryApply(PKM pk)
    {
        if (Alpha is bool alpha && (pk is not IAlphaReadOnly a || a.IsAlpha != alpha)) return false;
        // ALM can substitute a color-matched Ball. Re-assert only the specific requested
        // Ball; the caller checks full legality before returning or queueing this entity.
        if (CaptureBall is Ball ball) pk.Ball = (byte)ball;
        if (pk is PK8 sw)
        {
            if (Gigantamax is bool gmax)
            {
                if (gmax && !sw.CanGigantamax && !PKHeX.Core.Gigantamax.CanToggle(sw.Species, sw.Form)) return false;
                sw.CanGigantamax = gmax;
            }
            if (DynamaxLevel is int dyn) sw.DynamaxLevel = (byte)dyn;
        }
        if (Scale is int scale)
        {
            if (pk is PK9 sv) sv.Scale = (byte)scale;
            else if (pk is PA9 za) za.Scale = (byte)scale;
            else return false;
        }
        if (Friendship is int friendship) pk.CurrentFriendship = (byte)friendship;
        if (pk is PA8 la && Effort.Any(x => x.HasValue))
        {
            var ivs = VisualIVs(la);
            for (int i = 0; i < 6; i++)
                if (Effort[i] is int level && level < GanbaruExtensions.GetBias(ivs[i])) return false;
            var levels = Effort.Select((value, i) => value is int level ? (byte?)(level - GanbaruExtensions.GetBias(ivs[i])) : null).ToArray();
            la.GV_HP = levels[0] ?? la.GV_HP; la.GV_ATK = levels[1] ?? la.GV_ATK; la.GV_DEF = levels[2] ?? la.GV_DEF;
            la.GV_SPA = levels[3] ?? la.GV_SPA; la.GV_SPD = levels[4] ?? la.GV_SPD; la.GV_SPE = levels[5] ?? la.GV_SPE;
            la.ResetPartyStats();
        }
        if (pk is PB7 gg && Awakening.Any(x => x.HasValue))
        {
            gg.AV_HP = Pick(Awakening, 0, gg.AV_HP); gg.AV_ATK = Pick(Awakening, 1, gg.AV_ATK); gg.AV_DEF = Pick(Awakening, 2, gg.AV_DEF);
            gg.AV_SPA = Pick(Awakening, 3, gg.AV_SPA); gg.AV_SPD = Pick(Awakening, 4, gg.AV_SPD); gg.AV_SPE = Pick(Awakening, 5, gg.AV_SPE);
        }
        if (pk is PB7 letsGo && (Friendship.HasValue || Awakening.Any(x => x.HasValue))) letsGo.ResetCalculatedValues();
        if (pk is PB8 bd && Contest.Any(x => x.HasValue))
        {
            bd.ContestCool = Pick(Contest, 0, bd.ContestCool); bd.ContestBeauty = Pick(Contest, 1, bd.ContestBeauty); bd.ContestCute = Pick(Contest, 2, bd.ContestCute);
            bd.ContestSmart = Pick(Contest, 3, bd.ContestSmart); bd.ContestTough = Pick(Contest, 4, bd.ContestTough); bd.ContestSheen = Pick(Contest, 5, bd.ContestSheen);
        }
        return true;
    }

    private static byte Pick(int?[] values, int index, byte fallback) => values[index] is int value ? (byte)value : fallback;
}
