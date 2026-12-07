using System.Runtime.CompilerServices;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>Where a graduate is likely to go: eight drafts in ten take him between these picks.</summary>
public sealed record PickRange(int Low, int High)
{
    public override string ToString() => Low == High ? $"Pick {Low}" : $"Picks {Low}–{High}";
}

/// <summary>
/// Run 365 (`danny-summer-mockup-dec5`, "Scouts say"): the draft played out <see cref="Runs"/> times by the computer clubs' own rule
/// (<see cref="Offseason.AiBoardScore"/> with the same noise as <see cref="Offseason.AutoPick"/>), from the first pick, with every club
/// as it stands without this year's picks. It has its own random stream and changes nothing.
/// </summary>
public static class DraftProjection
{
    public const int Runs = 200;
    private static readonly ConditionalWeakTable<Offseason, StrongBox<((OffseasonPhase, int) Key, Dictionary<int, PickRange> Ranges)>> Kept = new();

    /// <summary>Each graduate's range, by player id. Worked out again when the summer moves on or a drafting club's roster changes size, so a reload reads the same.</summary>
    public static IReadOnlyDictionary<int, PickRange> Of(Offseason o)
    {
        var key = (o.Phase, o.PickOwners.Distinct().Sum(t => t.Roster.Count) - o.Report.Draft.Count);
        if (Kept.TryGetValue(o, out var kept) && kept.Value.Key == key) return kept.Value.Ranges;
        var ranges = Play(o);
        Kept.AddOrUpdate(o, new((key, ranges)));
        return ranges;
    }

    private static Dictionary<int, PickRange> Play(Offseason o)
    {
        var pool = o.Pool().OrderBy(p => p.Id).ToList();
        var taken = pool.Select(p => p.Id).ToHashSet();
        var value = pool.Select(p => ContractMarket.Value(p, o.Date)).ToArray();
        var start = o.PickOwners.Distinct().ToDictionary(t => t, t => Enum.GetValues<Position>().Select(pos => t.Roster.Count(x => x.PrimaryPosition == pos && !taken.Contains(x.Id))).ToArray());
        var went = pool.Select(_ => new List<int>(Runs)).ToArray();
        var rng = new Rng(0x5C0075UL ^ ((ulong)o.Season << 20));
        for (int run = 0; run < Runs; run++)
        {
            var have = start.ToDictionary(kv => kv.Key, kv => (int[])kv.Value.Clone());
            var gone = new bool[pool.Count];
            for (int pick = 0; pick < Math.Min(o.PickOwners.Count, pool.Count); pick++)
            {
                var club = have[o.PickOwners[pick]];
                int best = -1; double top = double.MinValue;
                for (int i = 0; i < pool.Count; i++)
                {
                    if (gone[i]) continue;
                    double score = value[i] + Offseason.NeedFor(club[(int)pool[i].PrimaryPosition]) * Offseason.NeedWeight + rng.NextGaussian(0, Offseason.PickNoise);
                    if (score > top) { top = score; best = i; }
                }
                gone[best] = true; club[(int)pool[best].PrimaryPosition]++;
                went[best].Add(pick + 1);
            }
        }
        var ranges = new Dictionary<int, PickRange>();
        for (int i = 0; i < pool.Count; i++)
        {
            if (went[i].Count == 0) continue;
            went[i].Sort();
            ranges[pool[i].Id] = new(went[i][went[i].Count / 10], went[i][went[i].Count * 9 / 10]);
        }
        return ranges;
    }
}

public sealed partial class GameSession
{
    /// <summary>Run 365: your draft board, by player id, once you've reordered it (empty: your scouts' order).</summary>
    public List<int> DraftBoard { get; } = new();

    /// <summary>
    /// Run 365 (`danny-summer-mockup-dec5`): everyone in this summer's draft, taken or not, in your board's order: your scouts'
    /// (potential first) until you move someone. The first one still there is the player Continue drafts for you.
    /// </summary>
    public IReadOnlyList<Player> MyDraftBoard()
    {
        if (Offseason is not { CollegeDraftOn: true } o) return Array.Empty<Player>();
        var scouts = o.Pool().OrderByDescending(p => p.PotentialAbility).ThenByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        if (DraftBoard.Count == 0) return scouts;
        var at = DraftBoard.Select((id, i) => (id, i)).GroupBy(x => x.id).ToDictionary(g => g.Key, g => g.First().i);
        return scouts.Select((p, i) => (p, i)).OrderBy(x => at.GetValueOrDefault(x.p.Id, int.MaxValue)).ThenBy(x => x.i).Select(x => x.p).ToList();
    }

    /// <summary>The player your scouts take for you if you press Continue on the clock.</summary>
    public Player? TopOfMyBoard() => Offseason is { } o ? MyDraftBoard().FirstOrDefault(o.Prospects.Contains) : null;

    /// <summary>Move a graduate up (-1) or down (1) your board, past the next one still there. False when he can't move.</summary>
    public bool MoveOnBoard(Player p, int by)
    {
        if (Offseason is not { } o || !o.Prospects.Contains(p)) return false;
        var board = MyDraftBoard().ToList();
        var left = board.Where(o.Prospects.Contains).ToList();
        int j = left.IndexOf(p) + Math.Sign(by);
        if (by == 0 || j < 0 || j >= left.Count) return false;
        board.Remove(p);
        board.Insert(board.IndexOf(left[j]) + (by > 0 ? 1 : 0), p);
        DraftBoard.Clear(); DraftBoard.AddRange(board.Select(x => x.Id));   // saved with the game (Continue, or leaving it): a save on every press would stutter
        return true;
    }

    /// <summary>The summer's draft asks you for your club's pick (<see cref="Offseason.AutoPick"/>).</summary>
    private Player? ScoutsPick(Team team) => Employed && !InCollege && team == HumanTeam ? TopOfMyBoard() : null;
}
