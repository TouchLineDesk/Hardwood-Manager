namespace Hardwood.Core.College;

/// <summary>Run 360: how safe a program is in a projected field.</summary>
public enum MarchStanding
{
    /// <summary>In, with at least <see cref="CollegeWorld.SafeCushion"/> at-large teams below it.</summary>
    Safe,
    /// <summary>In as an at-large team would be, with fewer below it.</summary>
    In,
    /// <summary>One of the last four in (the First Four).</summary>
    LastFour,
    /// <summary>In only as its conference's leader: the committee wouldn't pick it at large.</summary>
    TitleOnly,
    /// <summary>Its conference tournament is won: in whatever happens.</summary>
    Won,
    Out,
}

/// <summary>Run 360: a program in one projected field. <paramref name="Cushion"/>: the at-large teams in the field rated below
/// it, or, outside the field, minus the number of places it has to climb.</summary>
public sealed record MarchSpot(MarchStanding Standing, int Seed, int Cushion)
{
    public bool In => Standing != MarchStanding.Out;
    /// <summary>Whether the results behind it leave the program in its conference tournament (its field, <see cref="CollegeWorld.TournamentPlaces"/>).</summary>
    public bool InTournament { get; init; } = true;
}

/// <summary>Run 360: one "win N of the M left" row: the projected field re-run with those results, losing the games that hurt
/// least (<paramref name="Best"/>) and the ones that hurt most (<paramref name="Worst"/>).</summary>
public sealed record MarchScenario(int Wins, int Of, MarchSpot Best, MarchSpot Worst);

/// <summary>
/// Run 360 (`danny-march-mockup-dec5`): what the March page's Bracketology says beyond today's field. Earlier weeks are read by
/// taking the results since then back out of the ratings, and "what moves you" by putting results in; both work on a copy, so
/// nothing in the season, the save or the random numbers changes.
/// </summary>
public sealed partial class CollegeWorld
{
    /// <summary>At-large teams below a program for its place to read as safe: three seed lines.</summary>
    public const int SafeCushion = 12;
    /// <summary>The margin a "what if" result is given (about the usual one).</summary>
    public const int WhatIfMargin = 9;

    /// <summary>Every program's record, in one pass.</summary>
    private static Dictionary<int, (int Wins, int Losses)> Records(CollegeSeason s)
    {
        var d = new Dictionary<int, (int Wins, int Losses)>();
        foreach (var g in s.Games)
        {
            if (g.WinnerId is not { } w) continue;
            int l = w == g.HomeId ? g.AwayId : g.HomeId;
            var a = d.GetValueOrDefault(w); d[w] = (a.Wins + 1, a.Losses);
            var b = d.GetValueOrDefault(l); d[l] = (b.Wins, b.Losses + 1);
        }
        return d;
    }

    /// <summary>Where a program stands in a projected field.</summary>
    public MarchSpot SpotIn(BracketProjection p, int id) => SpotIn(p, id, Season);

    private MarchSpot SpotIn(BracketProjection p, int id, CollegeSeason s, Func<int, double>? rated = null)
    {
        if (!p.Seeds.TryGetValue(id, out var seed))
            return new(MarchStanding.Out, 0, -(p.Waiting.IndexOf(id) + 1));
        var rating = rated ?? SelectionRating(s);
        int below = p.AtLarge.Count(x => x != id && rating(x) < rating(id));
        if (p.AutoBids.TryGetValue(id, out var conf))
        {
            if (s.EventWinners.TryGetValue($"{conf} tournament", out var won) && won == id) return new(MarchStanding.Won, seed, below);
            var (w, l) = Records(s).GetValueOrDefault(id);
            // Without the title it needs an at-large place: a winning record and somebody below it.
            if (below == 0 || w <= l) return new(MarchStanding.TitleOnly, seed, 0);
            return new(below >= SafeCushion ? MarchStanding.Safe : MarchStanding.In, seed, below);
        }
        return new(p.LastFourIn.Contains(id) ? MarchStanding.LastFour : below >= SafeCushion ? MarchStanding.Safe : MarchStanding.In, seed, below);
    }

    /// <summary>A copy of the season to try results on: its own games list, ratings and event winners.</summary>
    private static CollegeSeason Sketch(CollegeSeason s, List<CollegeGame>? games = null) =>
        new() { Year = s.Year, Games = games ?? new(s.Games), Elo = new(s.Elo), EventWinners = new(s.EventWinners) };

    /// <summary>The field as it stood on the morning of each day (newest first in, newest first out), from the results before it.</summary>
    public List<BracketProjection> ProjectionsOn(IEnumerable<DateOnly> days)
    {
        var list = new List<BracketProjection>();
        var past = Sketch(Season);
        foreach (var day in days.OrderByDescending(d => d))
        {
            foreach (var g in past.Games.Where(g => g.Played && g.Date >= day).OrderByDescending(g => g.Date).ToList()) TakeBack(past.Elo, g);
            past = Sketch(past, past.Games.Where(g => g.Played && g.Date < day).ToList());
            foreach (var ev in Season.Games.Where(g => g.Event != null && g.Date >= day).Select(g => g.Event!).Distinct()) past.EventWinners.Remove(ev);
            list.Add(ProjectNow(past));
        }
        return list;
    }

    /// <summary>The ratings before a result. The gap between the sides before it, x, solves x + 2·move(x) = the gap after.</summary>
    private void TakeBack(Dictionary<int, double> elo, CollegeGame g)
    {
        double h = elo.GetValueOrDefault(g.HomeId, 1500), a = elo.GetValueOrDefault(g.AwayId, 1500), move = 0;
        for (int i = 0; i < 15; i++) move = EloMove(g, h - move, a + move);   // the move changes by under 0.2 per point, so this settles
        elo[g.HomeId] = h - move; elo[g.AwayId] = a + move;
    }

    /// <summary>A program's regular-season games still to play.</summary>
    public List<CollegeGame> RegularGamesLeft(int id) =>
        Season.Games.Where(g => !g.Played && IsRegularSeason(g) && (g.HomeId == id || g.AwayId == id)).OrderBy(g => g.Date).ToList();

    /// <summary>
    /// "What moves you from here": up to four rows over the regular-season games left (every result when there are three or
    /// fewer). The other games in the conference go to the favourite, so the table's leader is a fair one; everyone else stays as rated today.
    /// </summary>
    public List<MarchScenario> MarchScenarios(int id)
    {
        var left = RegularGamesLeft(id);
        int n = left.Count;
        if (n == 0 || Season.Selected) return new();
        var wins = n <= 3 ? Enumerable.Range(0, n + 1) : new[] { 0, n / 4, (n + 1) / 2, (n * 3 + 3) / 4 }.Distinct();
        // A loss hurts most against the side you were likeliest to beat.
        double Edge(CollegeGame g) => (g.HomeId == id ? 1 : -1) * (Season.Elo.GetValueOrDefault(g.HomeId, 1500) - Season.Elo.GetValueOrDefault(g.AwayId, 1500)
                                      + (g.IsNeutral() ? 0 : 60 * HomeCourtPoints(g.HomeId) / 2.5));
        var easiest = left.OrderByDescending(Edge).ToList();
        var today = SelectionRating();
        return wins.OrderByDescending(w => w).Select(w =>
        {
            var best = WhatIf(id, easiest.Take(w).ToHashSet(), today);
            var worst = w == 0 || w == n ? best : WhatIf(id, easiest.Skip(n - w).ToHashSet(), today);
            // The ratings can make either pick the better one: the row runs from the better field to the worse.
            return Rank(best) >= Rank(worst) ? new MarchScenario(w, n, best, worst) : new MarchScenario(w, n, worst, best);
        }).ToList();

        static int Rank(MarchSpot m) => m.In ? 1000 - m.Seed * 20 + Math.Min(m.Cushion, 19) : m.Cushion;
    }

    /// <summary>Where a program stands once it has won these of its regular-season games left and lost the rest. Run 574: it is judged as the
    /// committee will then, on its results alone, against everyone else (and its league's level) as rated today; the rest of the
    /// conference's games only fill the table and the winning record an at-large place needs. Early on it flatters a strong finish a little (the rivals have fewer results in).</summary>
    private MarchSpot WhatIf(int id, IReadOnlySet<CollegeGame> won, Func<int, double> today)
    {
        string conf = ConferenceOf[id];
        var s = Sketch(Season, new List<CollegeGame>(Season.Games.Count));
        foreach (var g in Season.Games.OrderBy(g => g.Date))
        {
            bool mine = g.HomeId == id || g.AwayId == id;
            if (g.Played || !IsRegularSeason(g) || !(mine || (g.Stage == "Conference" && ConferenceOf.GetValueOrDefault(g.HomeId) == conf))) { s.Games.Add(g); continue; }
            bool home = mine ? won.Contains(g) == (g.HomeId == id)
                : Season.Elo.GetValueOrDefault(g.HomeId, 1500) + 60 * HomeCourtPoints(g.HomeId) / 2.5 >= Season.Elo.GetValueOrDefault(g.AwayId, 1500);
            var played = new CollegeGame { Date = g.Date, HomeId = g.HomeId, AwayId = g.AwayId, Stage = g.Stage, Event = g.Event, Round = g.Round, Slot = g.Slot,
                                           HomePts = 70 + (home ? WhatIfMargin : 0), AwayPts = 70 + (home ? 0 : WhatIfMargin) };
            if (mine) MoveElo(s.Elo, played);
            s.Games.Add(played);
        }
        double me = SettledAgainst(id, s.Games, today);
        double Rated(int x) => x == id ? me : today(x);
        return SpotIn(ProjectNow(s, Rated), id, s, Rated) with { InTournament = ConferenceTable(conf, s).FindIndex(r => r.TeamId == id) < TournamentPlaces(conf) };
    }
}
