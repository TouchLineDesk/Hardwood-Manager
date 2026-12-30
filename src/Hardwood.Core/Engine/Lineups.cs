using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>
/// H397/H398 (run 336): the one rule for "who starts". The engine dresses and starts a side with it, and the Tactics court,
/// the matchup board and the Rotation page's suggestion read the same rule, so every page shows the five that will take the
/// floor: the depth chart's starters who are fit, with any gap (no chart, or a hurt starter) filled one per position by
/// ability, then by the best left, and no weak man kept for his position alone (<see cref="StarterGap"/>). <see cref="BySlot"/> only orders a five for drawing (PG to C); it never changes who starts.
/// </summary>
public static class Lineups
{
    /// <summary>H940 (run 572): how many men a side dresses at least when it can, and how close to fit a man must be to make up that number.</summary>
    public const int FullBench = 8, PlaysHurtDays = 14;
    /// <summary>H940 (run 572): the least minutes a man who plays hurt is given, and the most a fit man is asked for on a short night (of a
    /// 48-minute game): what the fit can't cover is shared by the men who play hurt.</summary>
    public const double PlaysHurtLeast = 8, FitMost = 44;
    /// <summary>The target of each of <paramref name="hurt"/> men who play hurt beside <paramref name="fit"/> fit ones. A target: tired
    /// legs and fouls bring them on for longer.</summary>
    public static double PlaysHurtMinutes(int fit, int hurt) => hurt == 0 ? 0 : Math.Max(PlaysHurtLeast, (240 - FitMost * fit) / hurt);

    /// <summary>H998 (run 588): who is better, for every choice of who starts and who plays how long: the ability the pages show, then
    /// <see cref="Player.Overall"/> between equals. Overall alone (the same sum of ratings for every position) used to decide, so a club's best man
    /// could sit behind a lesser one with nothing on screen to say why.</summary>
    public static IOrderedEnumerable<Player> BestFirst(IEnumerable<Player> men) =>
        men.OrderByDescending(p => p.CurrentAbility).ThenByDescending(p => p.Overall).ThenBy(p => p.Id);

    /// <summary>H998 (run 588): a man's ability on the 1 to 20 scale of the ratings, where the bench weighs him against minutes owed.</summary>
    public static double Quality(Player p) => 4 + p.CurrentAbility * 0.07;

    /// <summary>The players a side dresses on <paramref name="date"/>, best first: the healthy ones. H940 (run 572): with fewer than
    /// eight fit, men with a knock (<see cref="CanPlayHurt"/>) make up the eight at the end of the list, the nearest to fit first. A man
    /// with a serious injury, or further from fit, plays only when there aren't five others (the sim must still run).</summary>
    public static List<Player> Dressed(Team team, DateOnly? date) => Dressed(team, date, null);

    /// <summary>As <see cref="Dressed(Team, DateOnly?)"/>; with <paramref name="cfg"/> (a pro game the engine plays) a computer
    /// coach also sits the men <see cref="Sits"/> names tonight (H357, run 391).</summary>
    public static List<Player> Dressed(Team team, DateOnly? date, EngineConfig? cfg)
    {
        var healthy = BestFirst(date is { } d ? team.Roster.Where(p => p.PlaysFor(team, d)) : team.Roster).ToList();
        // H940 (run 572): on a projection's copy (no date) the men who play hurt stay last, in the order they were dressed.
        if (date == null && team.PlayingHurt is { Count: > 0 })
            return healthy.Where(p => !MakesUpNumbers(team, p, null)).Concat(team.Roster.Where(p => MakesUpNumbers(team, p, null))).ToList();
        if (healthy.Count < FullBench)
        {
            if (date is not { } day) return healthy;   // no date: the whole roster already
            // Run 471: a man away with his national team is never dressed, even on a short night (he isn't in the building).
            int DaysOut(Player p) => p.IsHurt(day) ? p.Injury!.DaysOut(day) : 0;
            var rest = team.Roster.Where(p => !p.PlaysFor(team, day)).OrderBy(p => p.IsAwayFrom(team, day)).ThenBy(p => p.IsIneligible(day))
                .ThenBy(DaysOut).ThenByDescending(p => p.CurrentAbility).ThenByDescending(p => p.Overall).ThenBy(p => p.Id).ToList();
            healthy.AddRange(rest.Where(p => CanPlayHurt(team, p, day)).Take(FullBench - healthy.Count));
            if (healthy.Count < 5) healthy.AddRange(rest.Except(healthy).Take(5 - healthy.Count).ToList());
            return healthy;
        }
        if (cfg != null && date is { } on)
        {
            var sits = Sits(team, healthy, on, cfg);
            if (sits.Count > 0) healthy = healthy.Where(p => !sits.Contains(p)).ToList();
        }
        return healthy;
    }

    /// <summary>H940 (run 572): a man out with a knock he could play through tonight if his side were short: no serious injury, and
    /// <see cref="PlaysHurtDays"/> days or fewer from fit.</summary>
    public static bool CanPlayHurt(Team team, Player p, DateOnly on) => p.IsHurt(on) && !p.IsIneligible(on) && !p.IsAwayFrom(team, on)
        && p.Injury!.Severity < InjurySeverity.Severe && p.Injury.DaysOut(on) <= PlaysHurtDays;

    /// <summary>H940 (run 572): whether a dressed man only makes up the numbers: he comes off the end of the bench and
    /// starts only when there aren't five fit men. With no date (a projection's copy) the side's own list says so.</summary>
    public static bool MakesUpNumbers(Team team, Player p, DateOnly? date) => date is { } d ? !p.PlaysFor(team, d) : team.PlayingHurt?.Contains(p.Id) == true;

    /// <summary>H940 (run 572): the men who play hurt for a side on a short night, nearest to fit first; empty on any other night.</summary>
    public static List<Player> PlayHurt(Team team, DateOnly on) => Dressed(team, on).Where(p => MakesUpNumbers(team, p, on)).ToList();

    /// <summary>H940 (run 572): the men who won't play for a side that day, best first: hurt, ineligible or away, and not making up the numbers.</summary>
    public static List<Player> OutOn(Team team, DateOnly on)
    {
        var limp = PlayHurt(team, on);
        return team.Roster.Where(p => !p.PlaysFor(team, on) && !limp.Contains(p)).OrderByDescending(p => p.CurrentAbility).ToList();
    }

    /// <summary>H940 (run 572): the dressed men who can start: the fit ones; with fewer than five, all of them and
    /// the nearest to fit of the others.</summary>
    public static IReadOnlyList<Player> CanStart(Team team, IReadOnlyList<Player> dressed, DateOnly? date)
    {
        var fit = dressed.Where(p => !MakesUpNumbers(team, p, date)).ToList();
        return fit.Count >= 5 ? fit : fit.Concat(dressed.Where(p => !fit.Contains(p))).Take(5).ToList();
    }

    /// <summary>
    /// H357 (run 391): the nights a computer coach sits a fit man, as NBA coaches do: the end of the rotation (the ninth and
    /// tenth best) on a coach's decision, and his veterans (32+) and his two best on a rest night. A computer-run pro club
    /// (<c>Tactic.Auto</c>) with no rotation of its own, and (H571 and H681, run 508) your club while your assistant runs the
    /// rotation (no minutes of your own on the Rotation page, whoever picks the tactics): he rests your men by the same rule,
    /// tiredness and a sewn-up top seed included, so a coached club neither wears its stars down nor plays them every night
    /// of a coast. Not a national side. Only October to March (never the spring's playoffs; H616, run 464: a club
    /// coasting to the top seed also rests its three best on its marked April nights), and never below
    /// nine dressed. Each night is a hash of the man and the date, not a draw, so no other result's dice move and the same
    /// night always gives the same answer. A coach's own rotation (a depth chart with minutes) is never touched.
    /// </summary>
    public static HashSet<Player> Sits(Team team, IReadOnlyList<Player> healthy, DateOnly on, EngineConfig cfg)
    {
        var sits = new HashSet<Player>();
        if (team.DepthChart is { MinutesTargets.Count: > 0 }) return sits;   // a coach's own rotation (yours on the Rotation page): never
        if (team.Coach == null && !team.Tactic.Auto) return sits;            // a computer club only when its coach picks (H571: yours whenever the rotation is your assistant's)
        if (team.Division == "FIBA") return sits;   // a national side (NationalTeams' division): a window has no nights to spare
        // H616 (run 464): a club coasting to the top seed rests its best men, April's last regular-season nights included.
        bool coast = team.CoastOn == on && cfg.CoastRestChance > 0;
        bool spring = on.Month is >= 4 and <= 9;
        if ((spring && !coast) || healthy.Count <= 9) return sits;
        for (int i = 0; i < healthy.Count && healthy.Count - sits.Count > 9; i++)
        {
            var p = healthy[i];
            double chance = 0;
            if (i is 8 or 9) chance = spring ? 0 : cfg.CoachDecisionChance;
            else if (i < 8 && !spring)
            {
                int age = p.Age(on);
                if (age >= 32) chance = Math.Min(cfg.VeteranRestMax, cfg.VeteranRestBase + (age - 32) * cfg.VeteranRestPerYear);
                if (i < 2) chance = Math.Max(chance, cfg.StarRestChance);
            }
            // S3 (run 504): the rest nights follow tiredness (the second of a back-to-back), not just the night's hash.
            if (chance > 0 && cfg.TirednessCarries && i < 8)
                chance = Math.Min(1, chance * (Tiredness.At(p, on, cfg) >= cfg.TiredRestFrom ? cfg.TiredRestBoost : cfg.FreshRestCut));
            if (coast && i < 3) chance = Math.Max(chance, cfg.CoastRestChance);
            if (chance > 0 && Night(p.Id, on) < chance) sits.Add(p);
        }
        return sits;
    }

    /// <summary>H571 (run 508): whether your assistant picks who rests tonight (your club has no minutes of its own), so the
    /// pages say a rest night is his call, not the engine's.</summary>
    public static bool AssistantRests(Team team) => team.DepthChart is not { MinutesTargets.Count: > 0 };

    /// <summary>H616 (run 464): whether a club with this record coasts tonight: <see cref="EngineConfig.CoastFromGames"/>+ games
    /// played at a <see cref="EngineConfig.CoastPace"/>+ win share.</summary>
    public static bool Coasts(int wins, int losses, EngineConfig cfg) =>
        wins + losses >= cfg.CoastFromGames && wins >= cfg.CoastPace * (wins + losses);

    /// <summary>H616 (run 464): marks the clubs that coast on <paramref name="on"/>'s regular-season night (read by
    /// <see cref="Sits"/>). Call it with the standings before the night's games.</summary>
    public static void MarkCoasting(Team team, int wins, int losses, DateOnly on, EngineConfig cfg)
    {
        if (cfg.CoastRestChance > 0 && Coasts(wins, losses, cfg)) team.CoastOn = on;   // review: a config with no coasting marks nothing
        else if (team.CoastOn == on) team.CoastOn = null;
    }

    /// <summary>A uniform number in [0, 1) from the man and the night (FNV-1a), the same every time it's asked.</summary>
    internal static double Night(int playerId, DateOnly on)
    {
        ulong h = 14695981039346656037UL;
        void Mix(int v) { unchecked { for (int b = 0; b < 4; b++) { h ^= (byte)(v >> (8 * b)); h *= 1099511628211UL; } } }
        Mix(playerId); Mix(on.DayNumber); Mix(0x357);
        unchecked { h ^= h >> 33; h *= 0xff51afd7ed558ccdUL; h ^= h >> 33; }
        return (h >> 11) / (double)(1UL << 53);
    }

    /// <summary>The five who start from <paramref name="available"/> (best first): the chart's starters still available, then
    /// one per position not yet covered by a starter's main position (the first available whose main or second position it
    /// is), then the best left. K113 (run 588): a much better man on the bench then takes the place of a weak one picked for his
    /// position (<see cref="LiftWeak"/>).</summary>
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
        LiftWeak(starters, chart, available);
        return starters;
    }

    /// <summary>K113 (run 588): how much better than a starter picked for his position a man on the bench must be to take his place.</summary>
    public const int StarterGap = 20;

    /// <summary>K113 (run 588): nobody starts only because of his position while a much better man (more than <see cref="StarterGap"/>)
    /// sits, as long as the five still covers the floor (<see cref="Covers"/>): a third-string guard makes way for a forward who can
    /// slide over, and a weak centre stays when nobody else could play there. The chart's own starters never move, a man who stands in for one of them
    /// must suit the place he leaves (nobody else slides), and a man the coach gave no minutes doesn't start over one who has some.</summary>
    private static void LiftWeak(List<Player> five, DepthChart? chart, IReadOnlyList<Player> available)
    {
        if (five.Count != 5) return;
        if (chart is { Starters.Count: not 5 }) chart = null;   // as Starters reads it: a chart short of five names picks nobody
        var open = Enumerable.Range(0, 5).Where(i => chart == null || five.All(p => p.Id != chart.Starters[i])).ToList();
        bool Stays(Player p) => chart?.Starters.Contains(p.Id) == true;
        double Minutes(Player p) => chart?.MinutesTargets.GetValueOrDefault(p.Id) ?? 0;
        bool Swap()
        {
            var weakest = five.Where(p => !Stays(p)).OrderBy(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
            foreach (var better in BestFirst(available.Where(p => !five.Contains(p))))
                foreach (var weak in weakest)
                {
                    if (better.CurrentAbility - weak.CurrentAbility <= StarterGap) break;
                    if (Minutes(better) <= 0 && Minutes(weak) > 0) continue;
                    var with = five.Select(p => p == weak ? better : p).ToList();
                    if (!Covers(with.Where(p => !Stays(p)).ToList(), five.Where(p => !Stays(p)).ToList(), open)) continue;
                    five[five.IndexOf(weak)] = better;
                    return true;
                }
            return false;
        }
        while (Swap()) { }   // each swap makes the five better, so it ends
    }

    /// <summary>K113 (run 588): whether <paramref name="men"/> cover the <paramref name="open"/> places: every man at his own position, his
    /// second or the one beside it (<see cref="Cover"/> 1 or more). When <paramref name="before"/> didn't either, they must be no worse and
    /// keep a guard and a big man if there was one.</summary>
    private static bool Covers(IReadOnlyList<Player> men, IReadOnlyList<Player> before, IReadOnlyList<int> open)
    {
        int now = Cover(men, open);
        if (now >= 1) return true;
        static bool Guard(Player p) => p.PrimaryPosition is Position.PG or Position.SG || p.SecondaryPosition is Position.PG or Position.SG;
        static bool Big(Player p) => p.PrimaryPosition is Position.PF or Position.C || p.SecondaryPosition is Position.PF or Position.C;
        return now >= Cover(before, open) && (men.Any(Guard) || !before.Any(Guard)) && (men.Any(Big) || !before.Any(Big));
    }

    /// <summary>K113 (run 588): the worst <see cref="SlotFit"/> among <paramref name="men"/> in the <paramref name="open"/> places (as many of each),
    /// in the arrangement where that is best.</summary>
    internal static int Cover(IReadOnlyList<Player> men, IReadOnlyList<int> open)
    {
        int best = int.MinValue;
        void Walk(int at, int used, int worst)
        {
            if (worst <= best) return;
            if (at == open.Count) { best = worst; return; }
            for (int i = 0; i < men.Count; i++)
                if ((used & (1 << i)) == 0) Walk(at + 1, used | (1 << i), Math.Min(worst, SlotFit(men[i], (Position)open[at])));
        }
        Walk(0, 0, int.MaxValue);
        return best;
    }

    /// <summary>The five a team starts on <paramref name="date"/>, in slot order PG to C. With no chart, the engine's pick
    /// drawn by <see cref="BySlot"/>; with a chart, its own slots kept (as the Rotation page draws them), each hurt starter's
    /// replacement put in the slot he leaves (the best fit among the vacant slots).</summary>
    /// <param name="rest">H357 (run 391): a pro game's config, so a page shows the five the engine will start on a computer
    /// coach's rest night (<see cref="Sits"/>); null in college, as the engine plays it.</param>
    public static List<Player> StartingFive(Team team, DateOnly? date, EngineConfig? rest = null)
    {
        var chart = team.DepthChart;
        var five = Starters(chart, CanStart(team, Dressed(team, date, rest), date));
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
    public static void Departed(Team team, Player gone, DateOnly? on = null) => Departed(team, gone.Id, on);

    private static void Departed(Team team, int gone, DateOnly? on)
    {
        if (team.DepthChart is not { } chart) return;
        double mins = chart.MinutesTargets.GetValueOrDefault(gone);
        chart.MinutesTargets.Remove(gone);
        int slot = chart.Starters.IndexOf(gone);
        if (slot < 0) return;
        var pool = team.Roster.Where(p => p.Id != gone && !chart.Starters.Contains(p.Id)).ToList();
        if (chart.Starters.Count != 5 || slot > 4 || pool.Count == 0) { chart.Starters.RemoveAt(slot); return; }
        var next = pool.OrderByDescending(p => on is not { } d || p.PlaysFor(team, d)).ThenByDescending(p => SlotFit(p, (Position)slot))
            .ThenByDescending(p => chart.MinutesTargets.GetValueOrDefault(p.Id)).ThenByDescending(p => p.CurrentAbility).ThenByDescending(p => p.Overall).ThenBy(p => p.Id).First();
        chart.Starters[slot] = next.Id;
        if (chart.MinutesTargets.GetValueOrDefault(next.Id) < mins && (on is not { } day || next.PlaysFor(team, day))) chart.MinutesTargets[next.Id] = mins;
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
        if (on is { } d && !p.PlaysFor(team, d)) return;
        bool topNine = team.Roster.Where(x => x.Id != p.Id).Count(x => x.CurrentAbility > p.CurrentAbility) < 9;
        if (!topNine) return;
        var weakest = team.Roster.Where(x => x.Id != p.Id && !chart.Starters.Contains(x.Id) && chart.MinutesTargets.GetValueOrDefault(x.Id) > 0
                && x.CurrentAbility < p.CurrentAbility)
            .OrderBy(x => x.CurrentAbility).ThenBy(x => x.Id).FirstOrDefault();
        if (weakest == null) return;
        chart.MinutesTargets[p.Id] = chart.MinutesTargets[weakest.Id];
        chart.MinutesTargets.Remove(weakest.Id);
    }

    /// <summary>SA1 (run 579): a rotation kept while the assistant ran the games comes back. The men who left since go out of it and the men who came since
    /// come into it, by the same rules as if it had been in use all along.</summary>
    /// <param name="then">The roster when it was put away (null: not known, and nobody counts as new).</param>
    public static void Restore(Team team, DepthChart chart, IReadOnlyCollection<int>? then, DateOnly? on = null)
    {
        team.DepthChart = chart;
        var now = team.Roster.Select(p => p.Id).ToHashSet();
        foreach (int id in chart.Starters.Concat(chart.MinutesTargets.Keys).Distinct().Where(id => !now.Contains(id)).ToList()) Departed(team, id, on);
        if (then != null) foreach (var p in team.Roster.Where(p => !then.Contains(p.Id)).ToList()) Joined(team, p, on);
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

    /// <summary>K76 (run 467): a man's short name on a list that always shows an initial ("J. Williams"), with his full
    /// name when someone else in <paramref name="squad"/> has the same surname and initial (OKC's Jalen and Jaylin Williams).</summary>
    public static string Initialled(Player p, IEnumerable<Player> squad)
    {
        if (p.FirstName.Length == 0) return p.LastName;
        bool twin = squad.Any(o => !CallNames.SameMan(o, p) && string.Equals(o.LastName, p.LastName, StringComparison.OrdinalIgnoreCase)
            && o.FirstName.Length > 0 && char.ToUpperInvariant(o.FirstName[0]) == char.ToUpperInvariant(p.FirstName[0]));
        return twin ? p.Name : $"{p.FirstName[0]}. {p.LastName}";
    }
}

/// <summary>K76 (run 467): the names a game's voice uses, worked out once over everyone in the game (both rosters):
/// a surname nobody else in the game has, "J. Williams" beside "K. Williams", and the full name when the initial is
/// shared too ("Jalen Williams" and "Jaylin Williams"; Portland's Zach Hunt and Auburn's Clay Hunt are "Z. Hunt" and
/// "C. Hunt"). The same rule as <see cref="Lineups.Label"/>, read over the whole game rather than one side.</summary>
public sealed class CallNames
{
    private readonly Dictionary<Player, string> _of = new(ReferenceEqualityComparer.Instance);

    private CallNames(IEnumerable<Player> players)
    {
        var all = players.Where(p => p != null).Distinct().ToList();
        foreach (var p in all)
        {
            var same = all.Where(o => !SameMan(o, p) && string.Equals(o.LastName, p.LastName, StringComparison.OrdinalIgnoreCase)).ToList();
            bool initialShared = p.FirstName.Length > 0 && same.Any(o => o.FirstName.Length > 0 && char.ToUpperInvariant(o.FirstName[0]) == char.ToUpperInvariant(p.FirstName[0]));
            _of[p] = same.Count == 0 || p.FirstName.Length == 0 ? p.LastName : initialShared ? p.Name : $"{p.FirstName[0]}. {p.LastName}";
        }
    }

    /// <summary>One man: the same object, or two copies of him (a national side's dressed clone) with one id.</summary>
    internal static bool SameMan(Player a, Player b) => ReferenceEquals(a, b) || (a.Id != 0 && a.Id == b.Id);

    public static CallNames For(IEnumerable<Player> players) => new(players);

    /// <summary>The name to say for <paramref name="p"/>; a man not in the game is said by his surname.</summary>
    public string Of(Player? p) => p == null ? "" : _of.TryGetValue(p, out var s) ? s : p.LastName;
}
