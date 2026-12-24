using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 517 (broadcast package item 5, Danny's canvas board "Playoff race", `danny-broadcast-graphics-dec22`): the NBA's playoff
/// race for one conference on one night, read from the season's own schedule and results (nothing saved, nothing invented).
/// The table is ordered as the playoffs seed it (<see cref="Standings.Conference"/>: win share, then point difference). The
/// tags are certain, not projected: CLINCHED only when no result can push a club out, ELIMINATED only when none can bring it
/// in, counted in wins (every NBA club plays the same 82). A club level on wins with a rival at the end counts against it.
/// </summary>
public static class PlayoffRace
{
    public enum Zone { Playoffs, PlayIn, Out, ThirdPlace, Bottom }

    /// <summary>H704 (run 520): what the last place in a division leads to in the division format: nothing (no pyramid
    /// below), the promotion playoff against tier 2's division winner, or a straight drop.</summary>
    public enum BottomFate { None, PromotionPlayoff, Relegated }

    /// <summary>A club's line on the night. <paramref name="Left"/> = its regular-season games still to play after the night.</summary>
    public sealed record Row(int Rank, Team Team, int W, int L, int Left, int PointsFor, int PointsAgainst, double Gb, string L10, string Streak,
                             Zone Zone, string Tag, bool ClinchedPlayoffs, bool ClinchedPlayIn, bool Eliminated, int? Magic, int? Tragic, bool Mine)
    {
        /// <summary>The division format: the club's place in its own division (0 in the play-in format).</summary>
        public int DivPlace { get; init; }
        /// <summary>H704 (run 520): the division format with a pyramid below: can no longer finish last in the division.</summary>
        public bool SafeFromBottom { get; init; }
        /// <summary>H704: sure to finish last in the division (the promotion playoff, or the drop).</summary>
        public bool CertainBottom { get; init; }
        public int MaxWins => W + Left;
        public double Pct => W + L == 0 ? 0 : (double)W / (W + L);
        public double Diff => W + L == 0 ? 0 : (double)(PointsFor - PointsAgainst) / (W + L);
        /// <summary>Win share with nobody played: the table's order still holds (0 for everyone).</summary>
        public string Wl => $"{W}-{L}";
    }

    /// <summary>One game of the night, with its result once it's in (null before) and the line the board gives it.</summary>
    public sealed record Game(Team Home, Team Away, int? HomePts, int? AwayPts, string Line)
    {
        /// <summary>A news line in place of a game (a place settled on a night the club didn't play).</summary>
        public string? Head { get; init; }
        public bool Played => HomePts != null;
        public string Score => Head ?? (Played ? HomePts > AwayPts ? $"{Home.Abbreviation} {HomePts}, {Away.Abbreviation} {AwayPts}" : $"{Away.Abbreviation} {AwayPts}, {Home.Abbreviation} {HomePts}"
                                      : $"{Away.City} at {Home.City}");
    }

    /// <summary>The board: the conference on <paramref name="Date"/>, before the night's games or with their results in
    /// (<paramref name="Results"/>), the moves since the night before (positive = up), and the night's games.</summary>
    public sealed record Board(Conference Conf, DateOnly Date, bool Results, bool Divisions, IReadOnlyList<Row> Rows,
                               IReadOnlyDictionary<int, int> Moves, IReadOnlyList<Game> Games, int GamesLeft)
    {
        /// <summary>H704 (run 520): what the last place in each division leads to.</summary>
        public BottomFate Bottom { get; init; }
        public int Move(Team t) => Moves.GetValueOrDefault(t.Id);
    }

    /// <summary>Places that go straight to the playoffs and the last place that reaches the play-in (the 30-club league).</summary>
    public const int Direct = 6, PlayInLast = 10;

    /// <summary>The conference table counting the regular-season games played before <paramref name="date"/> (and that night's too
    /// with <paramref name="withNight"/>). Null for a league with no conferences of its own (fewer than 4 clubs a side).</summary>
    public static Board? Of(GameSession s, Conference conf, DateOnly date, bool withNight)
    {
        var league = s.League;
        var clubs = league.Teams.Where(t => t.Conference == conf).ToList();
        if (clubs.Count < 4) return null;
        bool divisions = Postseason.UsesDivisions(league);
        var bottom = BottomOf(s, divisions);
        var before = Table(s, clubs, conf, g => g.Date < date, divisions, bottom);
        var rows = withNight ? Table(s, clubs, conf, g => g.Date <= date, divisions, bottom) : before;
        var moves = new Dictionary<int, int>();
        if (withNight)
            foreach (var r in rows)
                if (before.FirstOrDefault(b => b.Team == r.Team) is { } b && b.Rank != r.Rank) moves[r.Team.Id] = b.Rank - r.Rank;
        var games = Night(s, conf, date, before, rows, withNight, bottom);
        int left = rows.Count == 0 ? 0 : rows.Max(r => r.Left);
        return new Board(conf, date, withNight, divisions, rows, moves, games, left) { Bottom = bottom };
    }

    /// <summary>H704 (run 520): the division format's last places go down: to the promotion playoff when tier 2 mirrors the
    /// divisions (<see cref="World.UsaPyramid.PlaysPromotion"/>), else straight down; nothing without a pyramid below.</summary>
    public static BottomFate BottomOf(GameSession s, bool divisions)
    {
        if (!divisions || s.World.Competitions.All(c => c.Key != World.UsaPyramid.Tier2)) return BottomFate.None;
        return World.UsaPyramid.PlaysPromotion(s.World, s.League) ? BottomFate.PromotionPlayoff : BottomFate.Relegated;
    }

    /// <summary>The tag a club sure of the last place wears.</summary>
    public static string BottomTag(BottomFate f) => f == BottomFate.Relegated ? "RELEGATED" : "PROMO PLAYOFF";

    /// <summary>The night the board opens on: today's games if the conference plays tonight and they're still to come, else the
    /// last night with results (shown with them), else the next game night. Null before the schedule exists.</summary>
    public static (DateOnly Date, bool Results)? DefaultNight(GameSession s, Conference conf)
    {
        var mine = s.Schedule.Where(g => g.Home.Conference == conf || g.Away.Conference == conf).ToList();
        if (mine.Count == 0) return null;
        if (mine.Any(g => g.Date == s.Today && !s.Results.ContainsKey(g.Index))) return (s.Today, false);
        var last = mine.Where(g => s.Results.ContainsKey(g.Index)).Select(g => g.Date).DefaultIfEmpty().Max();
        if (last != default) return (last, true);
        return (mine.Where(g => g.Date >= s.Today).Select(g => g.Date).DefaultIfEmpty(mine.Min(g => g.Date)).Min(), false);
    }

    /// <summary>The game nights before and after <paramref name="date"/> for this conference (for Back / Next on the board).</summary>
    public static (DateOnly? Prev, DateOnly? Next) Neighbours(GameSession s, Conference conf, DateOnly date)
    {
        var nights = s.Schedule.Where(g => g.Home.Conference == conf || g.Away.Conference == conf).Select(g => g.Date).Distinct().OrderBy(d => d).ToList();
        DateOnly? prev = nights.Where(d => d < date).Select(d => (DateOnly?)d).LastOrDefault();
        // A night ahead of today has no results: only its preview, and only for the next night that's to come.
        DateOnly? next = nights.Where(d => d > date && d <= NextOpen(s, nights)).Select(d => (DateOnly?)d).FirstOrDefault();
        return (prev, next);
    }

    private static DateOnly NextOpen(GameSession s, List<DateOnly> nights) =>
        nights.Where(d => s.Schedule.Any(g => g.Date == d && !s.Results.ContainsKey(g.Index))).DefaultIfEmpty(nights.LastOrDefault()).First();

    /// <summary>The table, its zones, tags and magic numbers.</summary>
    internal static List<Row> Table(GameSession s, List<Team> clubs, Conference conf, Func<ScheduledGame, bool> counted, bool divisions, BottomFate bottom = BottomFate.None)
    {
        var ids = clubs.Select(t => t.Id).ToHashSet();
        var rec = clubs.ToDictionary(t => t.Id, _ => (W: 0, L: 0, Left: 0, Pf: 0, Pa: 0, Form: new List<bool>()));
        foreach (var g in s.Schedule.OrderBy(g => g.Date).ThenBy(g => g.Index))
        {
            bool done = counted(g) && s.Results.TryGetValue(g.Index, out _);
            var r = done ? s.Results[g.Index] : null;
            foreach (var (team, home) in new[] { (g.Home, true), (g.Away, false) })
            {
                if (!ids.Contains(team.Id)) continue;
                var x = rec[team.Id];
                if (r == null) { rec[team.Id] = x with { Left = x.Left + 1 }; continue; }
                int pf = home ? r.Home.Points : r.Away.Points, pa = home ? r.Away.Points : r.Home.Points;
                x.Form.Add(pf > pa);
                rec[team.Id] = x with { W = x.W + (pf > pa ? 1 : 0), L = x.L + (pf > pa ? 0 : 1), Pf = x.Pf + pf, Pa = x.Pa + pa };
            }
        }
        double Pct(int id) => rec[id].W + rec[id].L == 0 ? 0 : (double)rec[id].W / (rec[id].W + rec[id].L);
        double Diff(int id) => rec[id].W + rec[id].L == 0 ? 0 : (double)(rec[id].Pf - rec[id].Pa) / (rec[id].W + rec[id].L);
        var order = clubs.OrderByDescending(t => Pct(t.Id)).ThenByDescending(t => Diff(t.Id)).ToList();
        var lead = order[0];
        // The division format (32 clubs): the top two in each division make the playoffs, the third the third-place tournament.
        var seeds = divisions ? order.GroupBy(t => t.Division).SelectMany(g => g.Take(2)).ToHashSet() : new HashSet<Team>();
        var thirds = divisions ? order.GroupBy(t => t.Division).Select(g => g.Skip(2).FirstOrDefault()).OfType<Team>().ToHashSet() : new HashSet<Team>();
        // H704 (run 520): the last club in each division (of at least four) when a pyramid sits below.
        var lasts = bottom != BottomFate.None ? order.GroupBy(t => t.Division).Where(g => g.Count() >= 4).Select(g => g.Last()).ToHashSet() : new HashSet<Team>();
        var rows = new List<Row>();
        bool seasonOver = clubs.All(t => rec[t.Id].Left == 0) && clubs.Any(t => rec[t.Id].W + rec[t.Id].L > 0);
        int rank = 0;
        foreach (var t in order)
        {
            rank++;
            var x = rec[t.Id];
            var rivals = (divisions ? order.Where(o => o.Division == t.Division) : order).Where(o => o != t).Select(o => (W: rec[o.Id].W, Max: rec[o.Id].W + rec[o.Id].Left)).ToList();
            int top = divisions ? 2 : Direct, wide = divisions ? 3 : PlayInLast;
            bool clinched = Clinched(x.W, rivals, top), clinchedWide = Clinched(x.W, rivals, wide);
            bool outTop = Out(x.W + x.Left, rivals, top), outWide = Out(x.W + x.Left, rivals, wide);
            int magic = Magic(x.W, rivals, top), tragic = Tragic(x.W + x.Left, rivals, wide);
            // Run 517 review: with every game played the order (and its tie-break) is final: the zone settles the tag.
            if (seasonOver)
            {
                bool inTop = divisions ? seeds.Contains(t) : rank <= Direct, inWide = divisions ? inTop || thirds.Contains(t) : rank <= PlayInLast;
                clinched = inTop; clinchedWide = inWide; outTop = !inTop; outWide = !inWide;
            }
            // H704: safe from the last place once one division rival can't reach your wins (level at the end counts against
            // you); sure of it once every rival already has more wins than you can reach.
            bool hasBottom = bottom != BottomFate.None && rivals.Count >= 3;
            bool safe = hasBottom && rivals.Any(r => r.Max < x.W), certainLast = hasBottom && rivals.All(r => r.W > x.W + x.Left);
            if (seasonOver && hasBottom) { certainLast = lasts.Contains(t); safe = !certainLast; }
            var zone = divisions ? seeds.Contains(t) ? Zone.Playoffs : thirds.Contains(t) ? Zone.ThirdPlace : lasts.Contains(t) ? Zone.Bottom : Zone.Out
                                 : rank <= Direct ? Zone.Playoffs : rank <= PlayInLast ? Zone.PlayIn : Zone.Out;
            string tag = clinched ? "CLINCHED"
                : certainLast ? BottomTag(bottom)
                : outWide ? "ELIMINATED"
                : divisions && seasonOver && zone == Zone.ThirdPlace ? "THIRD-PLACE EVENT"   // H710 (run 532)
                : divisions && outTop ? "3RD AT BEST"
                : !divisions && clinchedWide ? "CLINCHED PLAY-IN"
                : zone == Zone.Playoffs && x.Left > 0 && magic <= 5 ? $"MAGIC {magic}"
                : x.Left > 0 && tragic <= 3 ? $"ELIM IN {tragic}"
                : hasBottom && safe && outTop && x.W + x.L > 0 ? "SAFE" : ""; // out of the top two, and can't finish last
            var form = x.Form;
            var last10 = form.TakeLast(10).ToList();
            string streak = form.Count == 0 ? "—" : $"{(form[^1] ? "W" : "L")}{form.AsEnumerable().Reverse().TakeWhile(w => w == form[^1]).Count()}";
            double gb = ((rec[lead.Id].W - x.W) + (x.L - rec[lead.Id].L)) / 2.0;
            rows.Add(new Row(rank, t, x.W, x.L, x.Left, x.Pf, x.Pa, gb, form.Count == 0 ? "—" : $"{last10.Count(w => w)}-{last10.Count(w => !w)}", streak, zone, tag,
                clinched, !divisions && clinchedWide && !clinched, outWide, clinched || outTop ? null : magic, outWide ? null : tragic, s.Employed && t == s.HumanTeam)
            { DivPlace = divisions ? order.Where(o => o.Division == t.Division).ToList().IndexOf(t) + 1 : 0, SafeFromBottom = safe, CertainBottom = certainLast });
        }
        return rows;
    }

    /// <summary>Sure of a top-<paramref name="k"/> place: fewer than k rivals can still reach your wins.</summary>
    public static bool Clinched(int wins, IReadOnlyList<(int W, int Max)> rivals, int k) => rivals.Count(r => r.Max >= wins) < k;
    /// <summary>Out of the top <paramref name="k"/>: k rivals already have more wins than you can reach.</summary>
    public static bool Out(int maxWins, IReadOnlyList<(int W, int Max)> rivals, int k) => rivals.Count(r => r.W > maxWins) >= k;
    /// <summary>Your wins plus the k-th rival's losses that clinch a top-k place.</summary>
    public static int Magic(int wins, IReadOnlyList<(int W, int Max)> rivals, int k) =>
        rivals.Count < k ? 0 : Math.Max(0, rivals.Select(r => r.Max).OrderByDescending(m => m).ElementAt(k - 1) - wins + 1);
    /// <summary>Your losses plus the k-th rival's wins that end your hope of a top-k place.</summary>
    public static int Tragic(int maxWins, IReadOnlyList<(int W, int Max)> rivals, int k) =>
        rivals.Count < k ? int.MaxValue : Math.Max(0, maxWins - rivals.Select(r => r.W).OrderByDescending(w => w).ElementAt(k - 1) + 1);

    /// <summary>The night's games that touch the conference, the ones that matter most first (at most four).</summary>
    private static List<Game> Night(GameSession s, Conference conf, DateOnly date, List<Row> before, List<Row> after, bool results, BottomFate bottom)
    {
        _sharedCities = s.League.Teams.GroupBy(t => t.City).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var games = s.Schedule.Where(g => g.Date == date && (g.Home.Conference == conf || g.Away.Conference == conf)).ToList();
        Row? B(Team t) => before.FirstOrDefault(r => r.Team == t);
        Row? A(Team t) => after.FirstOrDefault(r => r.Team == t);
        bool opening = before.All(r => r.W + r.L == 0);
        var picked = new List<(int Score, Game Game)>();
        foreach (var g in games)
        {
            s.Results.TryGetValue(g.Index, out var r);
            bool played = results && r != null;
            var (score, line) = played ? ResultLine(g, r!, B, A, bottom) : opening ? (30, "Opening night: both start 0-0") : Preview(g, B, bottom, before);
            picked.Add((score, new Game(g.Home, g.Away, played ? r!.Home.Points : null, played ? r!.Away.Points : null, line) { Head = played ? null : $"{Short(g.Away)} at {Short(g.Home)}" }));
        }
        if (results)
        {
            // A place settled by other clubs' results (a club that didn't play that night) is news too.
            var playing = games.SelectMany(g => new[] { g.Home, g.Away }).ToHashSet();
            foreach (var r in after.Where(r => !playing.Contains(r.Team)))
                if (B(r.Team) is { } was && (r.ClinchedPlayoffs && !was.ClinchedPlayoffs || r.Eliminated && !was.Eliminated || r.CertainBottom && !was.CertainBottom))
                    picked.Add((r.ClinchedPlayoffs ? 99 : r.CertainBottom ? 96 : 94, new Game(r.Team, r.Team, null, null, "Settled by the other results: they didn't play")
                        { Head = $"{Short(r.Team)} {(r.ClinchedPlayoffs ? "clinch a playoff place" : r.CertainBottom ? BottomWords(bottom) : "are eliminated")}" }));
        }
        return picked.OrderByDescending(p => p.Score).Take(4).Select(p => p.Game).ToList();
    }

    /// <summary>The board names a club by its city, or by its full name where another club in the league shares the city
    /// (set for the night being read).</summary>
    [ThreadStatic] private static HashSet<string>? _sharedCities;
    private static string Short(Team t) => _sharedCities?.Contains(t.City) == true ? t.FullName : t.City;

    private static (int, string) Preview(ScheduledGame g, Func<Team, Row?> b, BottomFate bottom = BottomFate.None, IReadOnlyList<Row>? table = null)
    {
        var (h, a) = (b(g.Home), b(g.Away));
        foreach (var r in new[] { h, a }.OfType<Row>())
        {
            if (r.Magic == 1 && !r.ClinchedPlayoffs) return (100, $"A {Short(r.Team)} win clinches a playoff place");
            if (r.Tragic == 1 && !r.Eliminated) return (95, $"A {Short(r.Team)} loss ends their season");
        }
        // H704 (run 520): the fight to stay out of the division's last place (the promotion playoff or the drop).
        if (bottom != BottomFate.None)
            foreach (var r in new[] { h, a }.OfType<Row>().Where(r => r.Left > 0 && r.Left <= r.W + r.L && !r.SafeFromBottom && !r.CertainBottom)) // from halfway
            {
                if (r.Zone == Zone.Bottom) return (88, $"{Short(r.Team)} sit last in the {r.Team.Division}: {BottomPlace(bottom)}");
                // Only a club close to it (a game or less clear of the last place) is news.
                if (table?.FirstOrDefault(o => o.Zone == Zone.Bottom && o.Team.Division == r.Team.Division) is { } last
                    && ((r.W - last.W) + (last.L - r.L)) / 2.0 <= 1)
                {
                    double gap = ((r.W - last.W) + (last.L - r.L)) / 2.0;
                    return (86, gap <= 0 ? $"{Short(r.Team)} are level with the last club in the {r.Team.Division}: {BottomPlace(bottom)}"
                                         : $"{Short(r.Team)} are {(gap == 0.5 ? "half a game" : "a game")} clear of {BottomPlace(bottom)}");
                }
            }
        foreach (var r in new[] { h, a }.OfType<Row>())
            if (r.Magic is { } m && m <= 3 && !r.ClinchedPlayoffs && r.Zone == Zone.Playoffs) return (80, $"{Short(r.Team)} are {m} from clinching a playoff place");
        if (h != null && a != null)
        {
            double gap = Math.Abs(((h.W - a.W) + (a.L - h.L)) / 2.0);
            string apart = gap == 0 ? "Level" : gap == 0.5 ? "Half a game apart" : $"{Gb(gap)} games apart";
            if (h.DivPlace > 0)
            {
                // The division format: the race is for the top two (and third) of each division.
                int dhi = Math.Min(h.DivPlace, a.DivPlace), dlo = Math.Max(h.DivPlace, a.DivPlace);
                if (h.Team.Division == a.Team.Division && gap <= 2 && dhi <= 3 && dlo >= 2)
                    return (70 - dhi, $"{apart}: {AwardsEngine.Ordinal(dhi)} v {AwardsEngine.Ordinal(dlo)} in the {h.Team.Division}");
            }
            else
            {
                int hi = Math.Min(h.Rank, a.Rank), lo = Math.Max(h.Rank, a.Rank);
                if (gap <= 2 && lo >= Direct && hi <= PlayInLast + 1)
                    return (70 - hi, $"{apart}: {AwardsEngine.Ordinal(hi)} v {AwardsEngine.Ordinal(lo)} in the race");
            }
            return (40 - Math.Min(h.Rank, a.Rank), $"{AwardsEngine.Ordinal(a.Rank)} at {AwardsEngine.Ordinal(h.Rank)} in the {h.Team.Conference}");
        }
        var one = h ?? a;
        return (20 - (one?.Rank ?? 20), one is null ? "" : $"{Short(one.Team)} are {AwardsEngine.Ordinal(one.Rank)} in the {one.Team.Conference}");
    }

    private static (int, string) ResultLine(ScheduledGame g, Engine.GameResult r, Func<Team, Row?> b, Func<Team, Row?> a, BottomFate bottom = BottomFate.None)
    {
        var lines = new List<(int, string)>();
        foreach (var t in new[] { r.Winner.Team, r.Loser.Team })
        {
            var (was, now) = (b(t), a(t));
            if (was == null || now == null) continue;
            if (now.ClinchedPlayoffs && !was.ClinchedPlayoffs) lines.Add((100, $"{Short(t)} clinch a playoff place"));
            else if (now.CertainBottom && !was.CertainBottom) lines.Add((96, $"{Short(t)} {BottomWords(bottom)}"));
            else if (now.Eliminated && !was.Eliminated) lines.Add((95, $"{Short(t)} are eliminated"));
            else if (now.SafeFromBottom && !was.SafeFromBottom && !now.ClinchedPlayoffs && now.Zone != Zone.Playoffs) lines.Add((80, $"{Short(t)} are safe: they can't finish last in the {t.Division}"));
            else if (now.ClinchedPlayIn && !was.ClinchedPlayIn && !was.ClinchedPlayoffs) lines.Add((85, $"{Short(t)} are sure of at least the play-in"));
            else if (now.Zone != was.Zone) lines.Add((75, $"{Short(t)} {(now.Rank < was.Rank ? "move up" : "drop")} to {AwardsEngine.Ordinal(now.Rank)}: {ZoneWord(now.Zone)}"));
            else if (now.Rank != was.Rank) lines.Add((60, $"{Short(t)} {(now.Rank < was.Rank ? "move up" : "drop")} to {AwardsEngine.Ordinal(now.Rank)}"));
        }
        if (lines.Count > 0) { var best = lines.OrderByDescending(l => l.Item1).ToList(); return (best[0].Item1, string.Join("; ", best.Take(2).Select(l => l.Item2))); }
        // Nothing moved: the line is about the conference's own club (the winner if both are).
        var w = a(r.Winner.Team) ?? a(r.Loser.Team);
        return (10, w == null ? "" : $"{Short(w.Team)} stay {AwardsEngine.Ordinal(w.Rank)} ({w.Wl})");
    }

    /// <summary>H704: the last place's fate in words.</summary>
    private static string BottomPlace(BottomFate f) => f == BottomFate.Relegated ? "the relegation place" : "the promotion playoff place";
    private static string BottomWords(BottomFate f) => f == BottomFate.Relegated ? "will finish last and go down" : "will finish last: the promotion playoff to stay up";

    private static string ZoneWord(Zone z) => z switch
    {
        Zone.Bottom => "the last place in the division",
        Zone.Playoffs => "a playoff place",
        Zone.PlayIn => "the play-in",
        Zone.ThirdPlace => "the third-place tournament",
        _ => "out of the places",
    };

    /// <summary>Games behind as the board shows it: "—" for the leader, "3.0", "22.5".</summary>
    public static string Gb(double gb) => gb <= 0 ? "—" : gb.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
}
