using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>
/// H397/H398 (run 336): the one rule for "who starts". The engine dresses and starts a side with it, and the Tactics court,
/// the matchup board and the Rotation page's suggestion read the same rule, so every page shows the five that will take the
/// floor: the depth chart's starters who are fit, with any gap (no chart, or a hurt starter) filled one per position by
/// quality, then by the best left. <see cref="BySlot"/> only orders a five for drawing (PG to C); it never changes who starts.
/// </summary>
public static class Lineups
{
    /// <summary>The players a side dresses on <paramref name="date"/>, best first: the healthy ones, or the whole roster when
    /// fewer than eight are fit (the sim must still run).</summary>
    public static List<Player> Dressed(Team team, DateOnly? date)
    {
        var healthy = (date is { } d ? team.Roster.Where(p => p.IsAvailable(d)) : team.Roster).OrderByDescending(p => p.Overall).ToList();
        return healthy.Count >= 8 ? healthy : team.Roster.OrderByDescending(p => p.Overall).ToList();
    }

    /// <summary>The five who start from <paramref name="available"/> (best first): the chart's starters still available, then
    /// one per position not yet covered by a starter's main position (the first available whose main or second position it
    /// is), then the best left.</summary>
    public static List<Player> Starters(DepthChart? chart, IReadOnlyList<Player> available)
    {
        var starters = new List<Player>();
        if (chart != null && chart.Starters.Count == 5)
            starters.AddRange(chart.Starters.Select(id => available.FirstOrDefault(p => p.Id == id)).Where(p => p != null)!);
        foreach (var pos in Enum.GetValues<Position>())
        {
            if (starters.Count >= 5) break;
            if (starters.Any(p => p.PrimaryPosition == pos)) continue;
            var best = available.FirstOrDefault(p => !starters.Contains(p) && (p.PrimaryPosition == pos || p.SecondaryPosition == pos));
            if (best != null) starters.Add(best);
        }
        foreach (var p in available) { if (starters.Count >= 5) break; if (!starters.Contains(p)) starters.Add(p); }
        return starters;
    }

    /// <summary>The five a team starts on <paramref name="date"/>, in slot order PG to C. With no chart, the engine's pick
    /// drawn by <see cref="BySlot"/>; with a chart, its own slots kept (as the Rotation page draws them), each hurt starter's
    /// replacement put in the slot he leaves (the best fit among the vacant slots).</summary>
    public static List<Player> StartingFive(Team team, DateOnly? date)
    {
        var chart = team.DepthChart;
        var five = Starters(chart, Dressed(team, date));
        if (chart == null || chart.Starters.Count != 5 || five.Count != 5) return BySlot(five);
        var slots = chart.Starters.Select(id => five.FirstOrDefault(p => p.Id == id)).ToArray();
        var fills = five.Where(p => !slots.Contains(p)).ToList();
        var open = Enumerable.Range(0, 5).Where(i => slots[i] == null).ToList();
        foreach (var p in fills.ToList())
        {
            if (open.Count == 0) break;
            int at = open.OrderByDescending(i => SlotFit(p, (Position)i)).First();
            slots[at] = p; open.Remove(at); fills.Remove(p);
        }
        return slots.Where(p => p != null).Cast<Player>().ToList();
    }

    /// <summary>
    /// H328 (run 385): a player left <paramref name="team"/> (sold, released, let go, traded or gone on a release clause).
    /// Before, every roster move threw the whole rotation away, so one sale undid the coach's plan. Now only his line goes: his
    /// minutes are shared out by the engine as an injured man's are, and if he started, his slot goes to the best fit left on
    /// the roster who isn't starting, fit men first (review: never a hurt or ineligible man, who would hold the game with
    /// "Fix rotation first"), who takes his minutes if he had fewer. No chart (an automatic rotation) stays automatic.
    /// </summary>
    public static void Departed(Team team, Player gone, DateOnly? on = null)
    {
        if (team.DepthChart is not { } chart) return;
        double mins = chart.MinutesTargets.GetValueOrDefault(gone.Id);
        chart.MinutesTargets.Remove(gone.Id);
        int slot = chart.Starters.IndexOf(gone.Id);
        if (slot < 0) return;
        var pool = team.Roster.Where(p => p.Id != gone.Id && !chart.Starters.Contains(p.Id)).ToList();
        if (chart.Starters.Count != 5 || slot > 4 || pool.Count == 0) { chart.Starters.RemoveAt(slot); return; }
        var next = pool.OrderByDescending(p => on is not { } d || p.IsAvailable(d)).ThenByDescending(p => SlotFit(p, (Position)slot))
            .ThenByDescending(p => chart.MinutesTargets.GetValueOrDefault(p.Id)).ThenByDescending(p => p.Overall).ThenBy(p => p.Id).First();
        chart.Starters[slot] = next.Id;
        if (chart.MinutesTargets.GetValueOrDefault(next.Id) < mins && (on is not { } day || next.IsAvailable(day))) chart.MinutesTargets[next.Id] = mins;
    }

    /// <summary>
    /// H328 (run 385): a player joined <paramref name="team"/>. The rotation you set stays as it is, starters included. A fit
    /// newcomer good enough for the top nine by ability takes the minutes of the weakest man in your rotation (who drops to the
    /// bench), so a star you buy plays at once (review: with no line at all he'd never play, and nothing would say so); anyone
    /// else waits on the bench until you give him minutes. No chart stays automatic, so the engine plays him on merit.
    /// </summary>
    public static void Joined(Team team, Player p, DateOnly? on = null)
    {
        if (team.DepthChart is not { } chart) return;
        if (chart.Starters.Contains(p.Id) || chart.MinutesTargets.GetValueOrDefault(p.Id) > 0) return;   // already in your plan
        if (on is { } d && !p.IsAvailable(d)) return;
        bool topNine = team.Roster.Where(x => x.Id != p.Id).Count(x => x.CurrentAbility > p.CurrentAbility) < 9;
        if (!topNine) return;
        var weakest = team.Roster.Where(x => x.Id != p.Id && !chart.Starters.Contains(x.Id) && chart.MinutesTargets.GetValueOrDefault(x.Id) > 0
                && x.CurrentAbility < p.CurrentAbility)
            .OrderBy(x => x.CurrentAbility).ThenBy(x => x.Id).FirstOrDefault();
        if (weakest == null) return;
        chart.MinutesTargets[p.Id] = chart.MinutesTargets[weakest.Id];
        chart.MinutesTargets.Remove(weakest.Id);
    }

    /// <summary>How well a man suits a slot: his main position 3, his second 2, next to his main one 1; a guard at centre or
    /// a centre at point guard is the worst place he can be drawn.</summary>
    public static int SlotFit(Player p, Position slot)
    {
        if (p.PrimaryPosition == slot) return 3;
        if (p.SecondaryPosition == slot) return 2;
        int gap = Math.Abs((int)p.PrimaryPosition - (int)slot);
        if (gap == 1) return 1;
        bool guardAtCentre = slot == Position.C && p.PrimaryPosition is Position.PG or Position.SG;
        bool centreAtPoint = slot == Position.PG && p.PrimaryPosition == Position.C;
        return guardAtCentre || centreAtPoint ? -3 : 0;
    }

    /// <summary>
    /// The five in slot order PG, SG, SF, PF, C: the arrangement with the best total <see cref="SlotFit"/> (each slot takes
    /// the best fit among the five, so a guard never lands at centre while a centre starts). Ties keep the five's own order.
    /// Fewer or more than five are returned as they are.
    /// </summary>
    public static List<Player> BySlot(IReadOnlyList<Player> five)
    {
        if (five.Count != 5) return five.ToList();
        int[] best = { 0, 1, 2, 3, 4 };
        int bestScore = int.MinValue;
        var perm = new int[5];
        var used = new bool[5];
        void Walk(int slot, int score)
        {
            if (slot == 5)
            {
                if (score > bestScore) { bestScore = score; Array.Copy(perm, best, 5); }
                return;
            }
            for (int i = 0; i < 5; i++)
            {
                if (used[i]) continue;
                used[i] = true; perm[slot] = i;
                Walk(slot + 1, score + SlotFit(five[i], (Position)slot));
                used[i] = false;
            }
        }
        Walk(0, 0);
        return best.Select(i => five[i]).ToList();
    }

    /// <summary>H386 (run 336): a man's label on a court or a chip: his surname, with his initial when someone else in
    /// <paramref name="squad"/> shares it ("B. Okafor" beside "P. Okafor"), and his full name when the initial is shared too
    /// (Senegal's two "I. Diouf").</summary>
    public static string Label(Player p, IEnumerable<Player> squad)
    {
        var same = squad.Where(o => o.Id != p.Id && string.Equals(o.LastName, p.LastName, StringComparison.OrdinalIgnoreCase)).ToList();
        if (same.Count == 0 || p.FirstName.Length == 0) return p.LastName;
        bool initialShared = same.Any(o => o.FirstName.Length > 0 && char.ToUpperInvariant(o.FirstName[0]) == char.ToUpperInvariant(p.FirstName[0]));
        return initialShared ? p.Name : $"{p.FirstName[0]}. {p.LastName}";
    }
}
