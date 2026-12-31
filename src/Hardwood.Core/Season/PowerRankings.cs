using System.Globalization;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.People;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 531 (broadcast package item 6, Danny's canvas board "Power rankings", `danny-broadcast-graphics-dec22`): every club in one
/// league from first to last, drawn up each Monday from the regular-season games before it, with the move since the Monday
/// before and one or two true lines a club. The order is the season's power score (<see cref="MediaCast.PowerScore"/>) for three
/// quarters and the last ten games' for one quarter, so it isn't the standings over again. The stats writer's rankings in your
/// results message read the same edition. Nothing is saved, nothing is drawn at random: a reload reads the same.
/// </summary>
/// <param name="AsOf">The Monday of the edition; null once the regular season is over (<see cref="Final"/>).</param>
/// <param name="Before">The Monday the moves are measured from; null for the first edition.</param>
public sealed record PowerRankings(string LeagueKey, int Week, DateOnly? AsOf, DateOnly? Before, IReadOnlyList<PowerRankings.Row> Rows)
{
    public bool Final => AsOf == null;
    /// <summary>Games a club needs, on average, before the first edition (as the awards race).</summary>
    public const int OpensAfter = GameSession.RaceOpensAfter;
    /// <summary>The recent games that count for <see cref="FormShare"/> of the score.</summary>
    public const int FormGames = 10;
    public const double FormShare = 0.25;

    /// <summary>One club. <see cref="Move"/>: places up (+) or down since the last edition, null in the first.</summary>
    public sealed record Row(int Rank, Team Team, int Wins, int Losses, double Score, int? Move, string Take, bool Mine);

    /// <summary>One regular-season game from one club's side.</summary>
    private sealed record Played(DateOnly Date, bool Home, bool Neutral, int For, int Against, Team Opponent, GameResult? Box)
    {
        public bool Won => For > Against;
        public int Margin => For - Against;
    }

    /// <summary>The league you coach in; the top league when you are out of work. Null in college, which has its own Top 25.</summary>
    public static LeagueBook? BookOf(GameSession s) =>
        !s.Employed ? LeagueBook.Get(s, LeagueBook.NablKey)
        : s.InCollege ? null
        : LeagueBook.HomeOf(s, s.HumanTeam) is { } b && b.Key != LeagueBook.CollegeKey ? b : null;

    /// <summary>A results message that carries this season's rankings of the league you still coach in.</summary>
    public static bool IsStory(GameSession s, InboxMessage m) =>
        s.Employed && !s.InCollege && GameSession.IsResultsTitle(m.Title) && m.Body.Contains(GameSession.RankingsHead, StringComparison.Ordinal)
        && m.Body.Contains(s.HumanTeam.FullName, StringComparison.Ordinal) && BookOf(s) is { } book && book.Games().Select(g => (DateOnly?)g.Date).Min() is { } first && m.Date >= first;

    /// <summary>This week's edition, or null before the clubs have played enough.</summary>
    public static PowerRankings? Build(GameSession s)
    {
        if (BookOf(s) is not { } book) return null;
        var regular = book.Games().Where(g => g.Stage == World.CompetitionSeason.RegularSeason).ToList();
        if (regular.Count == 0) return null;
        bool final = regular.All(g => g.Played);
        var monday = GameSession.MondayOf(s.Today);
        var games = regular.Where(g => g.Played && (final || g.Date < monday)).ToList();
        if (!Enough(regular, games)) return null;
        var logs = Logs(games);
        // Review: promoted or relegated in a summer your nation's tournament holds, you are listed in next season's league while the
        // games are last season's: a board you aren't on says nothing to you.
        if (s.Employed && !logs.ContainsKey(s.HumanTeam)) return null;
        var order = final ? FinalOrder(logs) : Order(logs);

        var before = final ? GameSession.MondayOf(regular.Max(g => g.Date)) : monday.AddDays(-7);
        var earlier = games.Where(g => g.Date < before).ToList();
        var last = Enough(regular, earlier) ? Order(Logs(earlier)).Select(x => x.Team).ToList() : null;

        var takes = new Takes(s, book, logs, order.Select(x => x.Team).ToList(), regular.Max(g => g.Date), final ? null : monday).All();
        int week = (monday.DayNumber - GameSession.MondayOf(regular.Min(g => g.Date)).DayNumber) / 7;
        return new PowerRankings(book.Key, week, final ? null : monday, last == null ? null : before, order.Select((x, i) =>
        {
            int was = last?.IndexOf(x.Team) ?? -1;
            var log = logs[x.Team];
            return new Row(i + 1, x.Team, log.Count(g => g.Won), log.Count(g => !g.Won), x.Score, was < 0 ? null : was - i, takes[i], s.Employed && x.Team == s.HumanTeam);
        }).ToList());
    }

    private static bool Enough(List<BookGame> regular, List<BookGame> games) =>
        games.Count * 2 >= regular.SelectMany(g => new[] { g.Home, g.Away }).Distinct().Count() * OpensAfter;

    private static Dictionary<Team, List<Played>> Logs(List<BookGame> games)
    {
        var logs = new Dictionary<Team, List<Played>>();
        void Add(Team t, Played p) { if (!logs.TryGetValue(t, out var l)) logs[t] = l = new(); l.Add(p); }
        foreach (var g in games)
        {
            Add(g.Home, new(g.Date, true, g.Neutral, g.HomePts!.Value, g.AwayPts!.Value, g.Away, g.Box));
            Add(g.Away, new(g.Date, false, g.Neutral, g.AwayPts!.Value, g.HomePts!.Value, g.Home, g.Box));
        }
        return logs;
    }

    private static List<(Team Team, double Score)> Order(Dictionary<Team, List<Played>> logs) =>
        logs.Select(x => (Team: x.Key, Score: (1 - FormShare) * Power(x.Key, x.Value) + FormShare * Power(x.Key, x.Value.TakeLast(FormGames).ToList())))
            .OrderByDescending(x => x.Score).ThenBy(x => x.Team.Id).ToList();

    /// <summary>The most wins fewer a club may have than one ranked under it when the season is over.</summary>
    public const int FinalSlack = 2;

    /// <summary>H740 (run 536): the last edition stands all summer, so it ranks the season: the season's power score, the last ten games
    /// only to split a tie, and no club above one with three or more wins more. (A hot week put a 60-22 club over two at 62-20.)</summary>
    private static List<(Team Team, double Score)> FinalOrder(Dictionary<Team, List<Played>> logs)
    {
        var left = logs.Select(x => (Team: x.Key, Score: Power(x.Key, x.Value), Form: Power(x.Key, x.Value.TakeLast(FormGames).ToList()), Wins: x.Value.Count(g => g.Won)))
            .OrderByDescending(x => x.Score).ThenByDescending(x => x.Form).ThenBy(x => x.Team.Id).ToList();
        var order = new List<(Team, double)>();
        while (left.Count > 0)
        {
            int most = left.Max(x => x.Wins);
            var next = left.First(x => x.Wins >= most - FinalSlack);
            left.Remove(next);
            order.Add((next.Team, next.Score));
        }
        return order;
    }

    private static double Power(Team t, List<Played> log) => MediaCast.PowerScore(new TeamRecord
    {
        Team = t, Wins = log.Count(g => g.Won), Losses = log.Count(g => !g.Won), PointsFor = log.Sum(g => g.For), PointsAgainst = log.Sum(g => g.Against),
    });

    /// <summary>"four", "nine", "12".</summary>
    private static string Word(int n) => n is > 0 and < 10 ? new[] { "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" }[n - 1] : n.ToString(CultureInfo.InvariantCulture);

    /// <summary>What the numbers say about each club: every line is a fact of the edition's games (an injury is today's, and so is a scorer's average in a league that keeps no box scores). The most
    /// telling come first, and a kind of line just used for the clubs above waits its turn, so the page doesn't repeat itself.</summary>
    private sealed class Takes
    {
        private sealed record Fact(string Kind, double Weight, string Text);
        /// <summary>A second line is added only when it says this much.</summary>
        private const double WorthAdding = 2.4;

        private readonly GameSession _s;
        private readonly LeagueBook _book;
        private readonly Dictionary<Team, List<Played>> _logs;
        private readonly List<Team> _order, _scoring, _stingy;
        private readonly DateOnly _lastDay;
        private readonly DateOnly? _monday;
        private readonly Dictionary<int, BookStat> _stats;
        /// <summary>The season on the board: in a summer held by your nation's tournament the league is already a season ahead.</summary>
        private readonly int _season;
        /// <summary>The men who have played for two clubs in the edition's games.</summary>
        private readonly Lazy<HashSet<int>> _moved;
        private bool Final => _monday == null;

        public Takes(GameSession s, LeagueBook book, Dictionary<Team, List<Played>> logs, List<Team> order, DateOnly lastDay, DateOnly? monday)
        {
            (_s, _book, _logs, _order, _lastDay, _monday) = (s, book, logs, order, lastDay, monday);
            _scoring = order.OrderByDescending(Scored).ToList();
            _stingy = order.OrderBy(Allowed).ToList();
            _season = logs.Values.SelectMany(l => l).Min(g => g.Date).Year;
            _moved = new(() => logs.SelectMany(x => x.Value.Where(g => g.Box != null)
                    .SelectMany(g => (g.Box!.Home.Team.Id == x.Key.Id ? g.Box.Home : g.Box.Away).Lines).Where(l => l.Seconds > 0).Select(l => (l.Player.Id, Club: x.Key.Id)))
                .Distinct().GroupBy(x => x.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet());
            _stats = Final ? new() : book.Stats().ToDictionary(x => x.PlayerId);
        }

        private double Scored(Team t) => _logs[t].Average(g => (double)g.For);
        private double Allowed(Team t) => _logs[t].Average(g => (double)g.Against);
        private static string N(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        private static string Ord(int n) => AwardsEngine.Ordinal(n);

        public List<string> All()
        {
            var used = new List<string[]>();
            return _order.Select(t =>
            {
                var near = used.TakeLast(6).SelectMany(k => k).ToList();
                var facts = Of(t).Select(f => (f, w: f.Weight - 1.5 * near.Count(k => k == f.Kind))).OrderByDescending(x => x.w).ToList();
                var first = facts[0].f;
                var second = facts.Skip(1).FirstOrDefault(x => x.w >= WorthAdding && !Clash(first.Kind, x.f.Kind)).f;
                used.Add(second == null ? new[] { first.Kind } : new[] { first.Kind, second.Kind });
                return second == null ? $"{first.Text}." : $"{first.Text}. {second.Text}.";
            }).ToList();
        }

        /// <summary>Two lines that would say the same thing, or name the same man twice.</summary>
        private static bool Clash(string a, string b)
        {
            bool Pair(string x, params string[] y) => a == x && y.Contains(b) || b == x && y.Contains(a);
            return a == b || Pair("both", "off", "def") || Pair("star", "injury") || Pair("split", "home", "road");
        }

        private IEnumerable<Fact> Of(Team t)
        {
            var log = _logs[t];
            int n = log.Count, clubs = _order.Count, wins = log.Count(g => g.Won);

            // The streak, and the last ten when they aren't the same news.
            int run = log.AsEnumerable().Reverse().TakeWhile(g => g.Won == log[^1].Won).Count();
            bool up = log[^1].Won;
            if (run >= 4 && run < n) yield return new("streak", 5 + 0.4 * run, Final ? $"Finished with {Word(run)} straight {(up ? "wins" : "losses")}" : $"{(up ? "Won" : "Lost")} {Word(run)} straight");
            if (run == n) yield return new("streak", 9, up ? Final ? "Unbeaten all season" : "Still unbeaten" : Final ? "Lost every game" : "Still looking for a first win");
            int ten = log.TakeLast(FormGames).Count(g => g.Won);
            if (n >= 15 && run < 7 && ten is >= 8 or <= 2) yield return new("ten", 4.5 + 0.7 * Math.Abs(ten - 5), $"{ten}-{FormGames - ten} in the last ten games");

            // Scoring and defense, by points a game.
            int off = _scoring.IndexOf(t) + 1, def = _stingy.IndexOf(t) + 1, low = clubs - clubs / 4, high = clubs >= 20 ? 5 : 3;
            // H968 (run B6): they are points a game, so they say so: a slow side that loses by four was "1st on defense".
            static string Fewest(int n) => n == 1 ? "Fewest" : $"{Ord(n)}-fewest";
            string league = "in the league", score = Final ? "Scored" : "Score", allow = Final ? "Allowed" : "Allow";
            if (off <= 3 && def <= 3) yield return new("both", 8, "Top three in scoring and in fewest points allowed");
            else if (def <= high && off > low) yield return new("both", 6.5, $"{Fewest(def)} points allowed, {Ord(off)} in scoring");
            else if (off <= high && def > low) yield return new("both", 6.5, $"{Ord(off)} in scoring, {Ord(def)} in points allowed");
            if (off <= high) yield return new("off", off == 1 ? 7 : 4.6 - 0.2 * off, off == 1 ? $"{score} the most points {league}, {N(Scored(t))} a game" : $"{Ord(off)} in scoring, {N(Scored(t))} a game");
            if (def <= high) yield return new("def", def == 1 ? 7 : 4.6 - 0.2 * def, def == 1 ? $"{allow} the fewest points {league}, {N(Allowed(t))} a game" : $"{allow} {N(Allowed(t))} points a game, {Ord(def)}-fewest {league}");
            if (off == clubs) yield return new("off", 6, $"{score} the fewest points {league}, {N(Scored(t))} a game");
            if (def == clubs) yield return new("def", 6, $"{allow} the most points {league}, {N(Allowed(t))} a game");

            // Home and away.
            var home = log.Where(g => g.Home && !g.Neutral).ToList(); var road = log.Where(g => !g.Home && !g.Neutral).ToList();
            string Rec(List<Played> l) => $"{l.Count(g => g.Won)}-{l.Count(g => !g.Won)}";
            if (run < n)
            {
                if (home.Count >= 6 && home.All(g => g.Won)) yield return new("home", 7, $"Unbeaten at home, {Rec(home)}");
                if (road.Count >= 6 && road.All(g => !g.Won)) yield return new("road", 6.5, $"No road win {(Final ? "all season" : "yet")}, {Rec(road)}");
                double hp = home.Count == 0 ? 0 : (double)home.Count(g => g.Won) / home.Count, rp = road.Count == 0 ? 0 : (double)road.Count(g => g.Won) / road.Count;
                if (home.Count >= 8 && road.Count >= 8 && road.Any(g => g.Won) && !home.All(g => g.Won))
                {
                    if (hp - rp >= 0.35) yield return new("split", 4.8, $"{Rec(home)} at home, {Rec(road)} on the road");
                    else if (rp - hp >= 0.12) yield return new("split", 4.8, $"Better on the road ({Rec(road)}) than at home ({Rec(home)})");
                    else yield return new("split", 3, $"{Rec(home)} at home, {Rec(road)} on the road");
                }
            }

            // Close games, and the best clubs.
            var close = log.Where(g => Math.Abs(g.Margin) <= 5).ToList();
            if (close.Count >= 6 && (double)close.Count(g => g.Won) / close.Count is >= 0.75 or <= 0.25) yield return new("close", 4.7, $"{Rec(close)} in games decided by five points or fewer");
            int elite = clubs >= 20 ? 10 : 5;
            var top = _order.Take(elite).ToHashSet();
            var best = log.Where(g => top.Contains(g.Opponent)).ToList();
            if (best.Count >= 5 && (double)best.Count(g => g.Won) / best.Count is var bp && (bp >= 0.65 || bp <= 0.15 && wins * 2 >= n))
                yield return new("best", 5.2, $"{Rec(best)} against {(top.Contains(t) ? "the rest of " : "")}the top {(elite == 10 ? "ten" : "five")}");

            // The week's one-sided night.
            var since = (_monday ?? _lastDay).AddDays(-7);
            if (log.Where(g => g.Date >= since && Math.Abs(g.Margin) >= 25).OrderByDescending(g => Math.Abs(g.Margin)).FirstOrDefault() is { } rout)
                yield return new("rout", 4.2 + 0.03 * Math.Abs(rout.Margin), $"{(rout.Won ? "Beat" : "Lost to")} {rout.Opponent.TheFullName} by {Math.Abs(rout.Margin)} on {rout.Date.ToString("MMM d", CultureInfo.InvariantCulture)}");

            if (Star(t) is { } star && star.Ppg >= (Final ? 0.17 : 0.2) * Scored(t))
                yield return new("star", 3.5 + 12 * (star.Ppg / Scored(t) - 0.2), Final ? $"{star.Who.Name} led them with {N(star.Ppg)} points a game" : $"{star.Who.Name} is averaging {N(star.Ppg)} points{(_moved.Value.Contains(star.Who.Id) ? " for them" : "")}");
            if (!Final)
            {
                if (t.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(2).FirstOrDefault(p => p.Injury is { } i && i.DaysOut(_s.Today) >= 7) is { } hurt)
                    yield return new("injury", 6.2, hurt.Injury!.ReturnDate > _lastDay ? $"{hurt.Name} is out for the rest of the regular season"
                        : $"{hurt.Name} is out until about {hurt.Injury.ReturnDate.ToString("MMM d", CultureInfo.InvariantCulture)}");
            }

            // The top league only: it keeps every club's record from the season before.
            if (_book.Key == LeagueBook.NablKey && n >= 15 && _s.League.History.LastOrDefault(h => h.Season == _season - 1)?.Records.FirstOrDefault(r => r.teamId == t.Id) is { } r0 && r0.wins + r0.losses > 0)
            {
                int full = AwardsEngine.FullSeason, more = (int)Math.Round((double)full * wins / n - (double)full * r0.wins / (r0.wins + r0.losses));
                if (Math.Abs(more) >= 12) yield return new("year", 4.4 + 0.06 * Math.Abs(more), Final ? $"{Math.Abs(more)} {(more > 0 ? "more" : "fewer")} wins than last season" : $"On pace for {Math.Abs(more)} {(more > 0 ? "more" : "fewer")} wins than last season");
            }

            double diff = Scored(t) - Allowed(t);
            string by = N(Math.Abs(diff));
            yield return new("margin", 2 + Math.Min(3, Math.Abs(diff) / 5), by == "0.0" ? $"Almost level on points over {n} games"
                : diff > 0 ? $"{(Final ? "Outscored" : "Outscoring")} opponents by {by} a game" : $"{(Final ? "Were outscored" : "Being outscored")} by {by} a game");
        }

        /// <summary>The club's leading scorer (while the season runs, among the men still there): from the edition's box scores where the league keeps them,
        /// else from its season stats. He needs the Leaders page's share of the club's games.</summary>
        private (Player Who, double Ppg)? Star(Team t)
        {
            var log = _logs[t];
            var list = new List<(Player Who, double Ppg)>();
            if (log.All(g => g.Box is { } b && b.Home.Lines.Count > 0))
            {
                var pts = new Dictionary<int, (Player Who, int G, int P)>();
                foreach (var g in log)
                    foreach (var l in (g.Box!.Home.Team.Id == t.Id ? g.Box.Home : g.Box.Away).Lines.Where(l => l.Seconds > 0))
                        pts[l.Player.Id] = pts.TryGetValue(l.Player.Id, out var x) ? (l.Player, x.G + 1, x.P + l.Points) : (l.Player, 1, l.Points);
                var here = t.Roster.Select(p => p.Id).ToHashSet();
                foreach (var x in pts.Values) if ((Final || here.Contains(x.Who.Id)) && x.G >= log.Count * AwardsLadders.GamesShare) list.Add((x.Who, (double)x.P / x.G));
            }
            else foreach (var p in t.Roster) if (_stats.TryGetValue(p.Id, out var x) && x.TeamId == t.Id && x.G >= log.Count * AwardsLadders.GamesShare) list.Add((p, x.Ppg));
            return list.Count == 0 ? null : list.OrderByDescending(x => x.Ppg).ThenBy(x => x.Who.Id).First();
        }
    }
}
