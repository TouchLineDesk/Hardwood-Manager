using System.Globalization;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>Run 534: a pro club as its season ended (its squad once loans were home), kept so the next preview can say who came and who left.</summary>
public sealed record ClosingSquad(int TeamId, string League, int W, int L, bool Champion, List<int> Players);

/// <summary>Run 534: every pro club as the season that began in <see cref="Season"/> ended. Saved with the career.</summary>
public sealed record ClosingSquads(int Season, List<ClosingSquad> Clubs);

/// <summary>
/// Run 534 (broadcast package item 6, Danny's canvas board "Season preview", `danny-broadcast-graphics-dec22`): every club of
/// your own league before the season: the wins it projects to, the range about four seasons in five fall in, who came and who left, and
/// its best and worst case. The projection plays the league's real fixtures <see cref="Runs"/> times from the squads as they are
/// today (<see cref="QuickSim.Strength"/>, injuries until the day they heal), on a stream of its own, so it moves no result and
/// a reload reads the same. Up from the day the schedule is out until a week after the league's first game.
/// </summary>
public sealed record SeasonPreview(string LeagueKey, int Season, DateOnly Opens, IReadOnlyList<SeasonPreview.Club> Clubs)
{
    /// <summary>Seasons played out for the projection.</summary>
    public const int Runs = 1000;
    /// <summary>Days after the league's first game that the board stays up.</summary>
    public const int DaysUp = 7;
    /// <summary>How the columnists' picks message begins (<c>GameSession.MakeColumnPicks</c>); its link opens the board.</summary>
    public const string PicksTitle = "The columnists' picks: ";

    /// <summary>
    /// How much a strength point is worth over a whole season, and how far a club can turn out from its paper strength (in
    /// strength points). Fitted to played careers (six NBA seasons on seeds 5, 9, 14, 31, 77 and 2026, and the other leagues beside them):
    /// a season flattens the gaps on paper (trades, growth, injuries), so the NBA's line is flatter than one game's
    /// (<see cref="StudioShow.ProPerPoint"/> over <see cref="StudioShow.ProSd"/>, 0.043).
    /// </summary>
    public static (double PerPoint, double Spread) Line(string leagueKey) => leagueKey == LeagueBook.NablKey ? (0.030, 5.0) : (0.043, 1.2);
    /// <summary>The home floor, on the same scale (an even game is won at home about 57% of the time).</summary>
    public const double HomeFloor = 0.17;

    /// <summary>Points of ability a man must still have in him to be named as one who can grow.</summary>
    public const int Room = 5;

    /// <summary>A man who came or left. <see cref="Player"/> opens his card.</summary>
    public sealed record Move(Player Player, string Note);

    /// <summary>One club.</summary>
    /// <param name="Rank">Its place in the league by projected wins.</param>
    /// <param name="Low">The worst tenth of the runs end with this many wins or fewer (a level count at the edge falls inside the range)…</param>
    /// <param name="High">…and the best tenth with this many or more.</param>
    /// <param name="Place">"1st in the Atlantic" (by projected wins), or its place in the league without divisions.</param>
    /// <param name="Playoffs">The share of the runs that end in a playoff place; null where the format isn't a plain cut.</param>
    /// <param name="Last">Last season: "61-21", with the league when it was another; "" when unknown.</param>
    /// <param name="Moves">Who came and left is known (else <see cref="Core"/> and <see cref="Rising"/> are shown).</param>
    public sealed record Club(Team Team, int Rank, double Mean, int Low, int High, int Games, string Place, double? Playoffs, string Last, bool Champions,
        string Line, bool Moves, IReadOnlyList<Move> Ins, IReadOnlyList<Move> Outs, IReadOnlyList<Player> Core, IReadOnlyList<Player> Rising, string Best, string Worst, bool Mine)
    {
        public int Wins => (int)Math.Round(Mean, MidpointRounding.AwayFromZero);
    }

    /// <summary>The league you coach in; the top league when you are out of work; null in college, which has its own preseason polls.</summary>
    private static (LeagueBook Book, List<BookGame> Games)? Of(GameSession s)
    {
        if (PowerRankings.BookOf(s) is not { } book) return null;
        var games = book.Games().Where(g => g.Stage == CompetitionSeason.RegularSeason).ToList();
        return games.Count == 0 ? null : (book, games);
    }

    private static bool Up(GameSession s, List<BookGame> games) =>
        s.Phase is SessionPhase.Preseason or SessionPhase.RegularSeason && s.Today < games.Min(g => g.Date).AddDays(DaysUp);

    /// <summary>The board is up today.</summary>
    public static bool Drawn(GameSession s) => s.Phase is SessionPhase.Preseason or SessionPhase.RegularSeason && Of(s) is { } x && Up(s, x.Games);

    /// <summary>This season's columnists' picks, while the board is up.</summary>
    public static bool IsStory(GameSession s, InboxMessage m) =>
        s.Employed && m.Title.StartsWith(PicksTitle, StringComparison.Ordinal) && m.Body.Contains(s.HumanTeam.FullName, StringComparison.Ordinal) && s.Today.DayNumber - m.Date.DayNumber < 60 && Drawn(s);

    /// <summary>The board, or null when it isn't up.</summary>
    public static SeasonPreview? Build(GameSession s)
    {
        if (Of(s) is not { } x || !Up(s, x.Games)) return null;
        var (book, games) = x;
        var clubs = games.SelectMany(g => new[] { g.Home, g.Away }).Distinct().OrderBy(t => t.Id).ToList();
        if (s.Employed && !clubs.Contains(s.HumanTeam)) return null;
        int season = book.Key == LeagueBook.NablKey ? s.League.Season : s.World.Competitions.First(c => c.Key == book.Key).Season.Year;
        var groups = Groups(s, book, clubs);
        var sim = Project(s, book.Key, season, clubs, games, groups);
        var words = new Words(s, book, season, clubs, games, groups, sim);
        var order = clubs.OrderByDescending(t => sim[t].Mean).ThenBy(t => t.Id).ToList();
        return new SeasonPreview(book.Key, season, games.Min(g => g.Date), order.Select((t, i) => words.Of(t, i + 1, order)).ToList());
    }

    /// <summary>The tables that decide a season (the divisions, or the whole league as one), and how many of each reach the playoffs.</summary>
    private sealed record Tables(List<(string Name, List<Team> Clubs)> List, int? Cut)
    {
        public bool Divisions => List.Count > 1;
        public (string Name, List<Team> Clubs) For(Team t) => List.First(g => g.Clubs.Contains(t));
    }

    private static Tables Groups(GameSession s, LeagueBook book, List<Team> clubs)
    {
        if (book.Key == LeagueBook.NablKey)
            return new(clubs.GroupBy(t => (t.Conference, t.Division)).OrderBy(g => g.Key.Conference).ThenBy(g => g.Key.Division, StringComparer.Ordinal).Select(g => (g.Key.Division, g.ToList())).ToList(),
                Postseason.UsesDivisions(clubs) ? 2 : null);
        if (UsaPyramid.IsNational(book.Key))
        {
            var divs = UsaPyramid.Divisions(book.Key, clubs).Select(d => (d.Name.Split(" · ")[^1], d.Teams)).ToList();
            if (divs.Sum(d => d.Teams.Count) != clubs.Count) return new(new() { (book.Name, clubs) }, null);   // a club without a division: one table
            return new(divs, divs.All(d => d.Teams.Count == 4) ? 2 : null);
        }
        var c = s.World.Competitions.First(c => c.Key == book.Key);
        if (c.Season.Grouped) return new(c.Season.Groups!.Select((g, i) => (CompetitionSeason.GroupName(i), clubs.Where(t => g.Contains(t.Id)).ToList())).ToList(), null);
        int cut = c.Profile.Playoffs.Length > 0 ? c.Profile.Playoffs[0].Teams : 0;
        return new(new() { (book.Name, clubs) }, cut > 0 && cut < clubs.Count && !c.Profile.PlayIn ? cut : null);
    }

    /// <summary>What the runs gave one club: wins, and how often it ended in each place of its table (overall, in its best and worst tenth).</summary>
    private sealed class Tally
    {
        public required int[] Wins;
        public required int[] Places;
        public double Mean; public int Low, High, Games;
        public double Share(int upTo) => Places.Count(p => p <= upTo) / (double)Places.Length;
        /// <summary>The middle place among them: in a table of eighteen no one place is usual.</summary>
        public int Middle(Func<int, bool> wins) { var at = Enumerable.Range(0, Wins.Length).Where(i => wins(Wins[i])).Select(i => Places[i]).Order().ToList(); return at[at.Count / 2]; }
        /// <summary>The place it takes most often among the runs a test picks.</summary>
        public int Usual(Func<int, bool> wins) => Enumerable.Range(0, Wins.Length).Where(i => wins(Wins[i])).GroupBy(i => Places[i]).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
    }

    /// <summary>A club's strength on each of its days: a man out injured counts from the day he is back.</summary>
    private static Func<Team, DateOnly, double> StrengthOn(Team? without = null, Player? man = null)
    {
        var known = new Dictionary<(Team, int), double>();
        return (t, on) =>
        {
            var here = t.Roster.Where(p => (t != without || p != man) && !p.IsHurt(on)).ToList();
            var key = (t, here.Count);   // injuries only heal here, so the count names the squad
            if (known.TryGetValue(key, out var v)) return v;
            return known[key] = Strength(here);
        };
    }

    /// <summary><see cref="QuickSim.Strength"/> of a list of men.</summary>
    private static double Strength(List<Player> men) => QuickSim.Strength(men.Select(p => (double)p.CurrentAbility));

    private static Dictionary<Team, Tally> Project(GameSession s, string key, int season, List<Team> clubs, List<BookGame> games, Tables tables)
    {
        var (per, spread) = Line(key);
        int n = clubs.Count;
        var at = clubs.Select((t, i) => (t, i)).ToDictionary(x => x.t, x => x.i);
        var strength = StrengthOn();
        var line = games.Select(g => (H: at[g.Home], A: at[g.Away], X: per * (strength(g.Home, g.Date) - strength(g.Away, g.Date)) + (g.Neutral ? 0 : HomeFloor))).ToArray();
        var rng = new Rng(s.Seed ^ 0x5EA5_0534_0000UL ^ (ulong)season);
        var tally = clubs.Select(_ => new Tally { Wins = new int[Runs], Places = new int[Runs] }).ToArray();
        var turn = new double[n]; var wins = new int[n]; var order = new double[n];
        var groups = tables.List.Select(g => g.Clubs.Select(t => at[t]).ToArray()).ToArray();
        for (int r = 0; r < Runs; r++)
        {
            for (int i = 0; i < n; i++) { turn[i] = per * rng.NextGaussian(0, spread); wins[i] = 0; }
            foreach (var g in line) wins[rng.NextDouble() < GameFlow.Phi(g.X + turn[g.H] - turn[g.A]) ? g.H : g.A]++;
            for (int i = 0; i < n; i++) { tally[i].Wins[r] = wins[i]; order[i] = wins[i] + rng.NextDouble() * 0.5; }   // level records: a coin
            foreach (var g in groups)
                foreach (int i in g) { int place = 1; foreach (int j in g) if (order[j] > order[i]) place++; tally[i].Places[r] = place; }
        }
        for (int i = 0; i < n; i++)
        {
            var sorted = tally[i].Wins.Order().ToArray();
            tally[i].Mean = sorted.Average();
            tally[i].Low = sorted[Runs / 10]; tally[i].High = sorted[Runs - 1 - Runs / 10];
            tally[i].Games = games.Count(g => g.Involves(clubs[i]));
        }
        return clubs.ToDictionary(t => t, t => tally[at[t]]);
    }

    /// <summary>The words round the numbers: every line is a fact of today's squads, last season's or the runs.</summary>
    private sealed class Words
    {
        private readonly GameSession _s;
        private readonly LeagueBook _book;
        private readonly int _season;
        private readonly List<Team> _clubs;
        private readonly List<BookGame> _games;
        private readonly Tables _tables;
        private readonly Dictionary<Team, Tally> _sim;
        private readonly Dictionary<Team, double> _strength;
        private readonly Dictionary<Team, double> _age;
        private readonly List<Team> _strongest;
        private readonly Player? _best;
        /// <summary>Last season's squads by club, and each man's club then. Empty when nothing is known.</summary>
        private readonly Dictionary<int, ClosingSquad> _then = new();
        private readonly Dictionary<int, int> _clubThen = new();
        private readonly HashSet<int> _retired, _free;
        /// <summary>The real season before the first: only the men whose 2025-26 club is on record are listed.</summary>
        private readonly bool _real;

        public Words(GameSession s, LeagueBook book, int season, List<Team> clubs, List<BookGame> games, Tables tables, Dictionary<Team, Tally> sim)
        {
            (_s, _book, _season, _clubs, _games, _tables, _sim) = (s, book, season, clubs, games, tables, sim);
            _strength = clubs.ToDictionary(t => t, t => QuickSim.Strength(t));
            _strongest = clubs.OrderByDescending(t => _strength[t]).ThenBy(t => t.Id).ToList();
            _age = clubs.ToDictionary(t => t, t => Rotation(t).Select(p => (s.Today.DayNumber - p.BirthDate.DayNumber) / 365.25).DefaultIfEmpty(0).Average());
            _best = clubs.SelectMany(t => t.Roster).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).FirstOrDefault();
            _retired = s.League.Retired.Select(p => p.Id).ToHashSet();
            _free = s.League.FreeAgents.Select(p => p.Id).ToHashSet();
            if (s.ClosingSquads is { } kept && kept.Season == season - 1)
                foreach (var c in kept.Clubs) { _then[c.TeamId] = c; foreach (int id in c.Players) _clubThen.TryAdd(id, c.TeamId); }
            else if (book.Key == LeagueBook.NablKey && season == RealPlayers.RookieYear && s.League.History.Count == 0) { _real = true; RealLastSeason(clubs); }
        }

        private static List<Player> Rotation(Team t) => t.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(8).ToList();

        /// <summary>A real career's first season: the men's real clubs of 2025-26 (one who changed clubs that season isn't on record) and the real table.</summary>
        private void RealLastSeason(List<Team> clubs)
        {
            var byName = new Dictionary<string, Player>(StringComparer.Ordinal);
            foreach (var p in clubs.SelectMany(t => t.Roster).Concat(_s.League.FreeAgents)) byName.TryAdd(p.Name, p);
            var team = clubs.Where(t => t.Id >= 1 && t.Id <= RealWorldData.Teams.Count).ToDictionary(t => RealWorldData.Teams[t.Id - 1].Abbr, t => t.Id);
            var men = new Dictionary<int, List<int>>();
            foreach (var l in RealPlayers.Lines)
                if (l.PrevTeam is { } was && team.TryGetValue(was, out int id) && byName.TryGetValue(l.Name, out var p) && _clubThen.TryAdd(p.Id, id))
                { if (!men.TryGetValue(id, out var list)) men[id] = list = new(); list.Add(p.Id); }
            string? champion = RealWorldData.Seasons.LastOrDefault(x => x.Season == RealPlayers.RookieYear - 1)?.ChampionFranchise;
            foreach (var r in RealPlayers.LastSeason)
                if (team.TryGetValue(r.Team, out int id)) _then[id] = new(id, LeagueBook.NablKey, r.W, r.L, r.Team == champion, men.GetValueOrDefault(id) ?? new());
        }

        private static string N(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        private static string Ord(int n) => AwardsEngine.Ordinal(n);
        private static string Day(DateOnly d) => d.ToString("MMM d", CultureInfo.InvariantCulture);
        private string LeagueName(string key) => key == LeagueBook.NablKey ? Names.Brand.TopShort : _s.World.Competitions.FirstOrDefault(c => c.Key == key)?.Profile.Short ?? "";
        private static readonly string[] Places = { "", "first", "second", "third" };
        private string InTable(Team t, int place)
        {
            var (name, clubs) = _tables.For(t);
            string where = _tables.Divisions ? name.StartsWith("Group", StringComparison.Ordinal) ? name : $"the {name}" : "the league";
            return place == clubs.Count ? $"last in {where}" : $"{(place < Places.Length ? Places[place] : Ord(place))} in {where}";
        }

        private string Ends(Team t, Tally sim, Func<int, bool> wins)
        {
            if (_tables.For(t).Clubs.Count <= 6) return $"most often {InTable(t, sim.Usual(wins))}";
            int middle = sim.Middle(wins);
            return middle == 1 ? $"at least half the time {InTable(t, 1)}" : $"typically about {InTable(t, middle)}";
        }

        public Club Of(Team t, int rank, List<Team> order)
        {
            var sim = _sim[t];
            var then = _then.GetValueOrDefault(t.Id);
            var (table, members) = _tables.For(t);
            int place = 1 + order.Where(members.Contains).TakeWhile(o => o != t).Count();
            // The canvas's IN and OUT: the best first.
            bool known = then is { Players.Count: > 0 };
            var ins = known ? t.Roster.Where(p => !then!.Players.Contains(p.Id)).Select(p => (p, note: Came(p))).Where(x => x.note != null)
                .OrderByDescending(x => x.p.CurrentAbility).ThenBy(x => x.p.Id).Select(x => new Move(x.p, x.note!)).ToList() : new();
            var outs = known ? then!.Players.Where(id => t.Roster.All(p => p.Id != id)).Select(id => Find(id)).OfType<Player>()
                .OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Select(p => new Move(p, Left(p))).ToList() : new();
            var rotation = Rotation(t);
            var rising = t.Roster.Where(p => p.Age(_s.Today) <= RisingAge && p.PotentialAbility - p.CurrentAbility >= Room).OrderByDescending(p => p.PotentialAbility).ThenBy(p => p.Id).Take(3).ToList();
            string last = then is null || then.W + then.L == 0 ? "" : $"{then.W}-{then.L}{(then.League != _book.Key ? $" in the {LeagueName(then.League)}" : "")}";
            double? cut = _tables.Cut is { } k ? sim.Share(k) : null;
            string where = _tables.Divisions ? $"{Ord(place)} in {(table.StartsWith("Group", StringComparison.Ordinal) ? table : $"the {table}")}" : $"{Ord(rank)} of {_clubs.Count}";
            return new Club(t, rank, sim.Mean, sim.Low, sim.High, sim.Games, where, cut, last, then is { Champion: true }, LineOf(t, then, ins, outs), known, ins, outs,
                rotation.Take(3).ToList(), rising, BestCase(t, sim), WorstCase(t, sim), _s.Employed && t == _s.HumanTeam);
        }

        private readonly Dictionary<int, Player?> _found = new();
        private Player? Find(int id)
        {
            if (_found.Count == 0)
                foreach (var p in _s.League.Teams.SelectMany(t => t.Roster).Concat(_s.League.FreeAgents).Concat(_s.League.Retired).Concat(_s.World.Players)) _found.TryAdd(p.Id, p);
            return _found.GetValueOrDefault(id);
        }

        /// <summary>Where a new man comes from; null when that isn't known (a real player whose 2025-26 club isn't on record).</summary>
        private string? Came(Player p)
        {
            if (_clubThen.TryGetValue(p.Id, out int from) && _s.FindTeam(from) is { } club) return $"from {club.TheFullName}";
            if (p.RookieSeason == _season) return "rookie";
            return _real ? null : "new signing";   // a free agent, or a man the game made for the club at the end of the summer: which isn't kept
        }

        /// <summary>H769 (run 540): the summer moves every unsigned man under a level out of the game beside the real retirees; one
        /// younger than this is only said to be out of the league (most went unsigned; which of the two isn't kept).</summary>
        private const int RetiringAge = 33;
        private const string OutOfLeague = "out of the league";

        private string Left(Player p) =>
            _retired.Contains(p.Id) ? p.Age(_s.Today) >= RetiringAge ? "retired" : OutOfLeague : _free.Contains(p.Id) ? "still a free agent" : p.TeamId is { } id && _s.FindTeam(id) is { } club ? $"to {club.TheFullName}" : "gone";

        /// <summary>One or two sentences: the most telling facts of the summer and the squad.</summary>
        private string LineOf(Team t, ClosingSquad? then, List<Move> ins, List<Move> outs)
        {
            var facts = new List<(string Kind, double Weight, string Text)>();
            var rot = Rotation(t);
            int strong = _strongest.IndexOf(t) + 1, n = _clubs.Count;
            if (then != null && !_real)
            {
                int back = then.Players.Count(id => t.Roster.Any(p => p.Id == id));
                if (then.Champion && then.League == _book.Key) facts.Add(("back", 10, $"The champions bring back {back} of last season's {then.Players.Count} men"));
                else if (back <= then.Players.Count / 3 || back >= then.Players.Count - 2) facts.Add(("back", 4.5, $"{back} of last season's {then.Players.Count} men are back"));
                if (then.League != _book.Key) facts.Add(("level", 9, LevelMove(then)));
            }
            else if (then is { Champion: true }) facts.Add(("back", 10, "The champions"));
            if (rot.Count > 0)
            {
                var top = rot[0];
                if (ins.FirstOrDefault() is { } star && star.Player == top) facts.Add(("star", 8, $"{top.Name}, {star.Note}, is now the best player on the squad"));
                else if (top == _best) facts.Add(("star", 7.5, $"{top.Name} is the league's top-rated player"));
                if (rot.Take(2).FirstOrDefault(p => p.IsHurt(_s.Today)) is { } hurt && hurt.Injury is { } i)
                    facts.Add(("hurt", 8.5, i.ReturnDate > _games.Max(g => g.Date) ? $"{hurt.Name} is out for the season" : $"{hurt.Name} is out until about {Day(i.ReturnDate)}"));
            }
            if (outs.FirstOrDefault() is { } lost && rot.Count > 1 && lost.Player.CurrentAbility >= rot[1].CurrentAbility)
                facts.Add(("lost", 7, $"{lost.Player.Name} has {(lost.Note == "retired" ? "retired" : lost.Note == OutOfLeague ? "dropped out of the league" : lost.Note == "still a free agent" ? "left as a free agent" : lost.Note.StartsWith("to ", StringComparison.Ordinal) ? $"gone {lost.Note}" : "gone")}"));
            var byAge = _clubs.OrderBy(c => _age[c]).ThenBy(c => c.Id).ToList();
            if (byAge[0] == t) facts.Add(("age", 5, $"The youngest rotation in the league, {N(_age[t])} on average"));
            else if (byAge[^1] == t) facts.Add(("age", 5, $"The oldest rotation in the league, {N(_age[t])} on average"));
            // H944 (run 572): the middle third is "a middling rotation" ("the 16th-weakest" of 32 was the middle).
            bool middling = n >= 9 && strong > n / 3 && strong <= n - n / 3;
            string how = middling ? "middling" : strong == 1 ? "strongest" : strong == n ? "weakest" : strong <= n / 2 ? $"{Ord(strong)}-strongest" : $"{Ord(n + 1 - strong)}-weakest";
            string lead = rot.Count > 0 && !facts.Any(f => f.Text.Contains(rot[0].Name, StringComparison.Ordinal)) ? $"{rot[0].Name} leads {(middling ? "a" : "the")}" : middling ? "A" : "The";
            facts.Add(("strength", strong == 1 || strong == n ? 6.5 : strong <= 3 || strong >= n - 2 ? 5.5 : 3, $"{lead} {how} rotation in the league on paper"));
            var pick = facts.OrderByDescending(f => f.Weight).Take(2).ToList();
            if (pick[0].Text == "The champions") return $"The champions. {pick[1].Text}.";
            return string.Join(" ", pick.Select(f => f.Text + "."));
        }

        private string LevelMove(ClosingSquad then)
        {
            int was = GameSession.LevelOf(then.League), now = GameSession.LevelOf(_book.Key);
            string name = LeagueName(then.League);
            return was > now && now > 0 ? $"Promoted from the {name}" : was > 0 && was < now ? $"Relegated from the {name}" : $"New to the league from the {name}";
        }

        /// <summary>The oldest a man on the way up is; H771 (run 540): and the oldest with "room to grow" (Garza at 28).</summary>
        private const int RisingAge = 24;

        private string BestCase(Team t, Tally sim)
        {
            string text = $"A good year is {sim.High} wins or more, {Ends(t, sim, w => w >= sim.High)}.";
            var man = Rotation(t).Where(p => p.Age(_s.Today) <= RisingAge).OrderByDescending(p => p.PotentialAbility - p.CurrentAbility).ThenBy(p => p.Id).FirstOrDefault();
            return man == null || man.PotentialAbility - man.CurrentAbility < Room ? text : $"{text} {man.Name} ({man.Age(_s.Today)}) has the most room to grow in the rotation.";
        }

        private string WorstCase(Team t, Tally sim)
        {
            string text = $"A bad year is {sim.Low} wins or fewer, {Ends(t, sim, w => w <= sim.Low)}.";
            if (Rotation(t).FirstOrDefault(p => !p.IsHurt(_s.Today)) is not { } star) return text;
            // The same projection without him: the difference is taken off the board's own number.
            int without = (int)Math.Round(sim.Mean - (Expected(t, StrengthOn()) - Expected(t, StrengthOn(t, star))), MidpointRounding.AwayFromZero);
            return without >= (int)Math.Round(sim.Mean, MidpointRounding.AwayFromZero) ? text : $"{text} Without {star.Name} all season, they project to {without}.";
        }

        private double Expected(Team t, Func<Team, DateOnly, double> strength)
        {
            double per = SeasonPreview.Line(_book.Key).PerPoint;
            return _games.Where(g => g.Involves(t)).Sum(g =>
            {
                double p = GameFlow.Phi(per * (strength(g.Home, g.Date) - strength(g.Away, g.Date)) + (g.Neutral ? 0 : HomeFloor));
                return g.Home == t ? p : 1 - p;
            });
        }
    }
}

public sealed partial class GameSession
{
    /// <summary>Run 534: the pro clubs as last season ended (saved; null before a first summer and in saves from before v0.520.0).</summary>
    internal ClosingSquads? ClosingSquads { get; set; }

    /// <summary>The summer and the first weeks of the season: about 60 kB a save, so it is left out once every league's board is down.</summary>
    internal bool KeepsClosingSquads => Phase is SessionPhase.Offseason or SessionPhase.Preseason || Phase == SessionPhase.RegularSeason && Today < OpeningNight.AddDays(30);

    /// <summary>Taken as the summer begins, before a contract ends or a man retires. Reads only.</summary>
    private void KeepClosingSquads()
    {
        var clubs = new List<ClosingSquad>();
        var champion = Postseason?.Champion;
        foreach (var t in League.Teams)
        {
            var r = Standings.Has(t) ? Standings[t] : null;
            clubs.Add(new(t.Id, LeagueBook.NablKey, r?.Wins ?? 0, r?.Losses ?? 0, t == champion, t.Roster.Select(p => p.Id).ToList()));
        }
        foreach (var c in World.Competitions.Where(c => c.Plays && c.Profile.Kind == CompetitionKind.Domestic))
        {
            var table = c.Season.Table().ToDictionary(r => r.TeamId);
            foreach (var t in c.Clubs)
                clubs.Add(new(t.Id, c.Key, table.GetValueOrDefault(t.Id)?.Wins ?? 0, table.GetValueOrDefault(t.Id)?.Losses ?? 0, t.Id == c.Season.ChampionId, t.Roster.Select(p => p.Id).ToList()));
        }
        ClosingSquads = new(League.Season, clubs);
    }
}
