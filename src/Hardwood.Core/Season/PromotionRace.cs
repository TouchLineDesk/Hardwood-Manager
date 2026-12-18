using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 476 (USA depth plan L3; the critic's K8): the promotion race in a lower US division. Derived from the division's games
/// every time (nothing saved), counting only the regular-season games played on or before a date, the same way
/// <see cref="UsaPyramid.DivisionFate"/> settles a fate: who leads, how far back you are, how many games are left, what it
/// would take to finish first or to stay off last, and where you'd end up if the season ended today.
/// </summary>
public static class PromotionRace
{
    /// <summary>A division club's record on the day: wins, losses and regular-season games still to play.</summary>
    public sealed record Club(Team Team, int W, int L, int Left)
    {
        public int Games => W + L + Left;
        public int MaxWins => W + Left;
        public double Pct => W + L == 0 ? 0 : (double)W / (W + L);
    }

    /// <summary>Where the race stands: the division in table order (win share, then point difference), your place and fate.</summary>
    public sealed record State(WorldCompetition Comp, string Division, IReadOnlyList<Club> Order, Club Me, bool Relegates, UsaPyramid.Fate Fate)
    {
        public int Place => Order.ToList().FindIndex(c => c.Team == Me.Team) + 1;
        public Club Leader => Order[0];
        public Club Last => Order[^1];
        public bool First => Place == 1;
        public bool Bottom => Relegates && Place == Order.Count;
        /// <summary>Every club plays as many division-season games: the race can be told in wins.</summary>
        public bool EvenSchedule => Order.All(c => c.Games == Me.Games);
        /// <summary>Your best possible share still reaches the leader's worst: first is still possible.</summary>
        public bool UpAlive => Fate == UsaPyramid.Fate.Open && !Order.Where(o => o != Me).Any(o => Min(o) > Max(Me));
        /// <summary>You could still finish last (and last goes down).</summary>
        public bool DownAlive => Relegates && Fate == UsaPyramid.Fate.Open && !Order.Where(o => o != Me).Any(o => Max(o) < Min(Me));
        /// <summary>Games behind the leader (or ahead of second, as a negative, when you lead).</summary>
        public double Back => First ? -Math.Max(0, GamesBack(Order[1], Me)) : Math.Max(0, GamesBack(Me, Leader));
        /// <summary>Games above last (or below the next club, as a negative, when you're last).</summary>
        public double AboveLast => Bottom ? -Math.Max(0, GamesBack(Me, Order[^2])) : Math.Max(0, GamesBack(Last, Me));
        /// <summary>The wins you need on your own to finish first whatever the rest do (0 = clinched; above your games left = you need help).</summary>
        public int WinsToClinch => Math.Max(0, Order.Where(o => o != Me).Select(o => o.MaxWins).DefaultIfEmpty(0).Max() - Me.W + 1);
        /// <summary>The wins you need on your own to be sure of staying off last.</summary>
        public int WinsToSafety => Math.Max(0, Order.Where(o => o != Me).Select(o => o.MaxWins).DefaultIfEmpty(0).Min() - Me.W + 1);
        /// <summary>The club with the most wins still in reach: the one to watch for first.</summary>
        public Club Chief => Order.Where(o => o != Me).OrderByDescending(o => o.MaxWins).ThenByDescending(o => o.W).First();
        /// <summary>The club below you with the fewest wins in reach: the one you must stay ahead of.</summary>
        public Club Floor => Order.Where(o => o != Me).OrderBy(o => o.MaxWins).ThenBy(o => o.W).First();
        /// <summary>Your division games left against a club.</summary>
        public int HeadToHeadLeft(Team other, DateOnly asOf) => Comp.Season.Fixtures.Count(f => f.Stage == CompetitionSeason.RegularSeason
            && !(f.Played && f.Date <= asOf) && (f.HomeId == Me.Team.Id && f.AwayId == other.Id || f.AwayId == Me.Team.Id && f.HomeId == other.Id));
    }

    public static double GamesBack(Club a, Club b) => ((b.W - a.W) + (a.L - b.L)) / 2.0;
    private static double Min(Club r) => r.Games == 0 ? 0 : (double)r.W / r.Games;
    private static double Max(Club r) => r.Games == 0 ? 1 : (double)r.MaxWins / r.Games;

    /// <summary>The race in a national tier's division on a day, or null outside tiers 2–5 or before anyone has played.</summary>
    public static State? Of(WorldCompetition c, Team t, DateOnly asOf)
    {
        if (!UsaPyramid.IsNational(c.Key)) return null;
        var (name, teams) = UsaPyramid.Divisions(c.Key, c.Clubs).FirstOrDefault(d => d.Teams.Contains(t));
        if (teams == null || teams.Count < 2) return null;
        var rec = teams.ToDictionary(x => x.Id, _ => (W: 0, L: 0, Left: 0));
        foreach (var f in c.Season.Fixtures)
        {
            if (f.Stage != CompetitionSeason.RegularSeason) continue;
            bool done = f.Played && f.Date <= asOf;
            foreach (var (id, won) in new[] { (f.HomeId, f.HomePts > f.AwayPts), (f.AwayId, f.AwayPts > f.HomePts) })
            {
                if (!rec.TryGetValue(id, out var r)) continue;
                rec[id] = done ? (r.W + (won ? 1 : 0), r.L + (won ? 0 : 1), r.Left) : (r.W, r.L, r.Left + 1);
            }
        }
        if (rec.Values.All(r => r.W + r.L == 0)) return null;
        // The table's own order breaks a tie on share (point difference), as the final word does.
        var tableOrder = c.Season.Table().Select((r, i) => (r.TeamId, i)).ToDictionary(x => x.TeamId, x => x.i);
        var order = teams.Select(x => new Club(x, rec[x.Id].W, rec[x.Id].L, rec[x.Id].Left))
            .OrderByDescending(x => x.Pct).ThenBy(x => tableOrder.TryGetValue(x.Team.Id, out var i) ? i : int.MaxValue).ToList();
        var me = order.First(x => x.Team == t);
        string div = name.Split(" · ")[^1];
        return new State(c, div, order, me, c.Key != UsaPyramid.Tier5, UsaPyramid.DivisionFate(c, t, asOf));
    }

    /// <summary>A race worth telling: open, and you can still finish first, or you could still finish last.</summary>
    public static bool Live(State? r) => r != null && r.Fate == UsaPyramid.Fate.Open && (r.UpAlive || r.DownAlive);

    /// <summary>"If it ended today": up, down or staying.</summary>
    public static UsaPyramid.Fate IfItEndedToday(State r) => r.First ? UsaPyramid.Fate.Up : r.Bottom ? UsaPyramid.Fate.Down : UsaPyramid.Fate.Stays;

    public static string Games(double g) => g == 1 ? "1 game" : $"{g:0.#} games";
    public static string Games(int g) => g == 1 ? "1 game" : $"{g} games";
}
