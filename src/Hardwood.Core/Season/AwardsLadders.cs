using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 526 (broadcast package item 6, Danny's canvas board "Awards ladders", `danny-broadcast-graphics-dec22`): the top five in
/// the MVP, rookie, defense and coach races, each with his numbers, one true line for his case and how far he moved in a week.
/// The order is the awards race's own (<see cref="GameSession.AwardsRaceNow"/>, the vote that decides the award); the movement is
/// against the edition a week before (<see cref="GameSession.AwardsRaceBefore"/>). Nothing is saved and nothing new is random.
/// </summary>
public sealed record AwardsLadders(int Week, DateOnly? AsOf, bool Final, IReadOnlyList<AwardsLadders.Ladder> Ladders)
{
    public const int Rungs = 5;
    public const string Mvp = "MVP", Rookie = "Rookie", Defense = "Defense", Coach = "Coach";

    /// <summary>One award's ladder.</summary>
    public sealed record Ladder(string Key, IReadOnlyList<Rung> Rows);

    /// <summary>One name. <see cref="Move"/>: places up (+) or down since the last edition, null when there was none.
    /// <see cref="New"/>: he wasn't in the running a week ago. <see cref="Share"/>: his share of the vote (coaches have none).</summary>
    public sealed record Rung(int Rank, int? PlayerId, string Name, Team? Team, string Record, string Line, string Case, double? Share, int? Move, bool New, bool Mine);

    /// <summary>The share of his club's games a man needs before he is ranked against the league (the Leaders page's rule).</summary>
    public const double GamesShare = 0.7;

    /// <summary>The ladders as they stand, or null before the race opens.</summary>
    public static AwardsLadders? Build(GameSession s)
    {
        if (s.AwardsRaceNow() is not { } race) return null;
        var before = s.AwardsRaceBefore();
        int week = 0;
        if (race.AsOf is { } monday && s.Schedule.Count > 0)
            week = (monday.DayNumber - GameSession.MondayOf(s.Schedule.Min(g => g.Date)).DayNumber) / 7;
        var facts = new Facts(s, race);
        var a = race.Awards; var b = before?.Awards;
        return new AwardsLadders(week, race.AsOf, race.Final, new[]
        {
            new Ladder(Mvp, facts.Players(a.MvpVoting, b?.MvpVoting, facts.MvpLine, facts.MvpCase)),
            new Ladder(Rookie, facts.Players(a.RoyVoting, b?.RoyVoting, facts.MvpLine, facts.RookieCase)),
            new Ladder(Defense, facts.Players(a.DpoyVoting, b?.DpoyVoting, facts.DefenseLine, facts.DefenseCase)),
            new Ladder(Coach, facts.Coaches(before)),
        });
    }

    /// <summary>"best", "2nd-best", "15th-best".</summary>
    internal static string Best(int n) => n == 1 ? "best" : $"{AwardsEngine.Ordinal(n)}-best";

    /// <summary>"scoring", "scoring and rebounds", "scoring, rebounds and assists".</summary>
    internal static string List(IReadOnlyList<string> x) => x.Count <= 1 ? string.Concat(x) : $"{string.Join(", ", x.Take(x.Count - 1))} and {x[^1]}";

    /// <summary>What the race's own numbers say about each candidate.</summary>
    private sealed class Facts
    {
        private readonly GameSession _s;
        private readonly AwardsRace _race;
        private readonly int _season;
        private readonly List<PlayerSeasonStats> _league, _voted, _rookies;
        private readonly List<TeamRecord> _table, _stingy;

        public Facts(GameSession s, AwardsRace race)
        {
            (_s, _race, _season) = (s, race, race.Awards.Season);
            _table = race.Table?.All().Where(r => r.Games > 0).ToList() ?? new();
            _stingy = _table.OrderBy(Allowed).ToList();
            var games = _table.ToDictionary(r => r.Team.Id, r => r.Games);
            _league = race.Stats.Values.Where(x => x.Games > 0 && x.Games >= games.GetValueOrDefault(x.TeamId, int.MaxValue) * GamesShare - 1e-9).ToList();
            var first = s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.League.Retired).Concat(s.World.Players)
                .Where(p => p.RookieSeason == _season).Select(p => p.Id).ToHashSet();
            // Review: a man in the vote on fewer games than the Leaders page asks for still counts against a "leads" on the same board.
            double Pace(PlayerSeasonStats x) => games.TryGetValue(x.TeamId, out int g) ? (double)x.Games * AwardsEngine.FullSeason / g : 0;
            _voted = race.Stats.Values.Where(x => x.Games > 0 && Pace(x) >= AwardsEngine.VoteGames).ToList();
            _rookies = race.Stats.Values.Where(x => x.Games > 0 && Pace(x) >= AwardsEngine.RookieGames && first.Contains(x.PlayerId)).ToList();
        }

        private static double Allowed(TeamRecord r) => (double)r.PointsAgainst / Math.Max(1, r.Games);
        private static double Spg(PlayerSeasonStats x) => (double)x.Steals / Math.Max(1, x.Games);
        private static double Bpg(PlayerSeasonStats x) => (double)x.Blocks / Math.Max(1, x.Games);
        private static readonly (string Name, Func<PlayerSeasonStats, double> Of)[] Offense =
            { ("scoring", x => x.Ppg), ("rebounds", x => x.Rpg), ("assists", x => x.Apg) }, Stops = { ("blocks", Bpg), ("steals", Spg) };

        private TeamRecord? RecordOf(int? team) => team is { } id ? _table.FirstOrDefault(r => r.Team.Id == id) : null;
        /// <summary>Released since: his old club's record isn't his case any more. The final vote is about the season played.</summary>
        private bool OnRoster(int player, int? team) => _race.Final || team is { } id && _s.FindTeam(id)?.Roster.Any(p => p.Id == player) == true;
        private bool Mine(int? team) => _s.Employed && team == _s.HumanTeam.Id;

        public IReadOnlyList<Rung> Players(List<VoteLine> votes, List<VoteLine>? last, Func<PlayerSeasonStats, string> line, Func<PlayerSeasonStats, TeamRecord?, IEnumerable<string>> why)
        {
            var said = new HashSet<string>();
            return votes.Take(Rungs).Select((v, i) =>
            {
                int? team = _race.TeamOf(v.PlayerId);
                var rec = RecordOf(team);
                var x = _race.Stats.GetValueOrDefault(v.PlayerId);
                // An older save's vote may have outlived its season's lines: then the vote's own line speaks.
                string text = x is { Games: > 0 } ? line(x) : v.StatLine, c = "";
                // Two teammates don't share a line while either has another.
                if (x is { Games: > 0 }) { var all = why(x, OnRoster(v.PlayerId, team) ? rec : null).ToList(); c = all.FirstOrDefault(y => !said.Contains(y)) ?? all.FirstOrDefault() ?? ""; }
                said.Add(c);
                int was = last?.FindIndex(y => y.PlayerId == v.PlayerId) ?? -1;
                return new Rung(i + 1, v.PlayerId, v.Name, team is { } id ? _s.FindTeam(id) : null, Rec(rec), text, c, v.Share,
                    was >= 0 ? was - i : null, last != null && was < 0, Mine(team));
            }).ToList();
        }

        private static string Rec(TeamRecord? r) => r == null ? "" : $"{r.Wins}-{r.Losses}";
        public string MvpLine(PlayerSeasonStats x) => FormattableString.Invariant($"{x.Ppg:0.0} pts · {x.Rpg:0.0} reb · {x.Apg:0.0} ast");
        public string DefenseLine(PlayerSeasonStats x) => FormattableString.Invariant($"{Bpg(x):0.0} blk · {Spg(x):0.0} stl · {(double)x.DReb / x.Games:0.0} def reb");

        /// <summary>His place in a group (1 = nobody ahead of him), or null when he hasn't played enough to be ranked, or when the
        /// Leaders page's men and the vote's men put him in different places (then nothing is said of it).</summary>
        private int? Place(List<PlayerSeasonStats> group, PlayerSeasonStats x, Func<PlayerSeasonStats, double> of)
        {
            if (!group.Contains(x)) return null;
            int At(List<PlayerSeasonStats> g) => 1 + g.Count(y => of(y) > of(x));
            int n = At(group);
            return group == _league && At(_voted) != n ? null : n;
        }

        private string? Leads(List<PlayerSeasonStats> group, PlayerSeasonStats x, (string Name, Func<PlayerSeasonStats, double> Of)[] cats, string whom)
        {
            var top = cats.Where(c => c.Of(x) > 0 && Place(group, x, c.Of) == 1).Select(c => c.Name).ToList();
            return top.Count > 0 ? $"Leads {whom} in {List(top)}" : null;
        }

        /// <summary>"Second in the league in scoring" for a place from 2nd down to <paramref name="to"/>, his best one.</summary>
        private string? Near(List<PlayerSeasonStats> group, PlayerSeasonStats x, (string Name, Func<PlayerSeasonStats, double> Of)[] cats, string where, int to)
        {
            var best = cats.Select(c => (c.Name, At: Place(group, x, c.Of))).Where(c => c.At is { } n && n > 1 && n <= to).OrderBy(c => c.At).FirstOrDefault();
            return best.At is { } at ? $"{AwardsEngine.Ordinal(at)} {where} in {best.Name}" : null;
        }

        private string? BestClub(TeamRecord? r)
        {
            if (r == null) return null;
            if (_table[0] == r) return _race.Final ? "Played for the team with the league's best record" : "On the team with the league's best record";
            // In the summer the clubs may already be in next season's conferences.
            return !_race.Final && _table.First(y => y.Team.Conference == r.Team.Conference) == r ? $"On the team with the {r.Team.Conference}'s best record" : null;
        }

        /// <summary>The city, or the nickname when two clubs share it (the Lakers and the Clippers).</summary>
        private string Short(Team t) => _table.Count(r => r.Team.City == t.City) > 1 ? t.Name : t.City;

        private string? ClubPlace(TeamRecord? r) => r == null ? null : $"{Short(r.Team)} {(_race.Final ? "finished" : "are")} {AwardsEngine.Ordinal(_table.IndexOf(r) + 1)} in the league";

        public IEnumerable<string> MvpCase(PlayerSeasonStats x, TeamRecord? club)
        {
            double net = (double)x.PlusMinus / x.Games;
            return new[]
            {
                Leads(_league, x, Offense, "the league"), BestClub(club), Near(_league, x, Offense, "in the league", 5),
                net >= 4 ? FormattableString.Invariant($"+{net:0.0} a game while he is on the floor") : null,
                Near(_voted, x, Offense, "among those up for the vote", 5), ClubPlace(club),
            }.OfType<string>();
        }

        public IEnumerable<string> RookieCase(PlayerSeasonStats x, TeamRecord? club)
        {
            bool starts = x.Starts * 2 > x.Games;
            return new[]
            {
                Leads(_rookies, x, Offense, "all rookies"), starts && club is { WinPct: >= 0.55 } && club.Team.Id == x.TeamId ? $"Starts for a {club.Wins}-win team" : null,
                Near(_rookies, x, Offense, "among rookies", 5), starts ? $"{x.Starts} starts in {x.Games} games" : null,
                FormattableString.Invariant($"{x.Mpg:0} minutes a game"),
            }.OfType<string>();
        }

        public IEnumerable<string> DefenseCase(PlayerSeasonStats x, TeamRecord? club)
        {
            string? Stingy(int to)
            {
                if (club == null || _stingy.IndexOf(club) + 1 is var n && n > to) return null;
                string pts = FormattableString.Invariant($"{Allowed(club!):0.0}");
                return n == 1 ? $"{Short(club!.Team)} allow the fewest points in the league, {pts}" : $"{Short(club!.Team)} allow {pts} points, {AwardsEngine.Ordinal(n)}-fewest in the league";
            }
            return new[]
            {
                Leads(_league, x, Stops, "the league"), Stingy(1), Near(_league, x, Stops, "in the league", 5), Stingy(10), Near(_voted, x, Stops, "among those up for the vote", 20),
                FormattableString.Invariant($"{x.Mpg:0} minutes a game"),
            }.OfType<string>();
        }

        public IReadOnlyList<Rung> Coaches(AwardsRace? before)
        {
            var a = _race.Awards;
            if (_race.Final)
                return a.CoachOfYearTeamId is { } c && _s.FindTeam(c) is { } won
                    ? new[] { new Rung(1, null, a.CoachOfYearName.Length > 0 ? a.CoachOfYearName : won.FullName, won, Rec(RecordOf(c)), CoachLine(RecordOf(c)), a.CoachOfYearNote.TrimEnd('.'), null, null, false, Mine(c)) }
                    : Array.Empty<Rung>();
            var last = before?.Coaches.ToList();
            return _race.Coaches.Take(Rungs).Select((x, i) =>
            {
                int was = last?.FindIndex(y => y.Team.Id == x.Team.Id) ?? -1;
                bool mine = Mine(x.Team.Id);
                string why = $"{Best(x.Expected)} roster, {Best(x.Actual)} record";
                why = char.ToUpperInvariant(why[0]) + why[1..] + Jump(x.Team.Id, x.Wins, x.Losses);
                return new Rung(i + 1, null, mine ? "You" : x.Coach.Length > 0 ? x.Coach : x.Team.FullName, x.Team, $"{x.Wins}-{x.Losses}", CoachLine(RecordOf(x.Team.Id)), why, null,
                    was >= 0 ? was - i : null, last != null && was < 0, mine);
            }).ToList();
        }

        private static string CoachLine(TeamRecord? r) => r == null ? "" : $"{r.Wins}-{r.Losses} · {r.PointDiff.ToString("+0.0;-0.0;0.0", System.Globalization.CultureInfo.InvariantCulture)} points a game";

        /// <summary>" · on pace for 14 more wins than last season", for a real rise only and a club that was in the league.</summary>
        private string Jump(int team, int w, int l)
        {
            var rec = _s.League.History.LastOrDefault(h => h.Season == _season - 1)?.Records.FirstOrDefault(r => r.teamId == team);
            if (rec is not { } r || r.wins + r.losses == 0 || w + l == 0) return "";
            int full = AwardsEngine.FullSeason;
            int up = (int)Math.Round((double)full * w / (w + l) - (double)full * r.wins / (r.wins + r.losses));
            return up < 8 ? "" : w + l >= full ? $" · up {up} wins on last season" : $" · on pace for {up} more wins than last season";
        }
    }
}
