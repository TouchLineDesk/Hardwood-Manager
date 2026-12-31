using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

public sealed record VoteLine(int PlayerId, string Name, string Team, double Points, double Share, string StatLine);

/// <summary>End-of-season awards for one season. Player ids only; names are resolved from the league when shown.</summary>
public sealed class SeasonAwards
{
    public int Season { get; init; }
    public List<VoteLine> MvpVoting { get; init; } = new();
    public List<VoteLine> RoyVoting { get; init; } = new();
    public List<VoteLine> DpoyVoting { get; init; } = new();
    public List<VoteLine> SixthManVoting { get; init; } = new();
    public int? CoachOfYearTeamId { get; init; }
    public string CoachOfYearNote { get; init; } = "";
    /// <summary>The coach who won it, as named that season (H58, run 88; empty in saves before v0.99.3).</summary>
    public string CoachOfYearName { get; init; } = "";
    /// <summary>Three teams of five player ids.</summary>
    public List<List<int>> AllLeague { get; init; } = new();
    public List<int> AllStarsEast { get; init; } = new();
    public List<int> AllStarsWest { get; init; } = new();
    public string AllStarGame { get; init; } = "";
    public int? AllStarMvpId { get; init; }
    /// <summary>Run 533: each conference's top-ranked starter on the day the teams were picked (East's, then West's); the rank
    /// itself isn't kept, and the season goes on. Empty in saves from before v0.519.0.</summary>
    public List<int> AllStarCaptains { get; init; } = new();
    /// <summary>H754 (run 536): the All-Stars picked but hurt on the day, who didn't play. The men who took their places follow the
    /// twelve in each conference's list. Empty in older saves.</summary>
    public List<int> AllStarsOut { get; init; } = new();
    /// <summary>The third-place tournament's winner (the division format, D36; null before v0.64.0 and in older leagues).</summary>
    public int? ThirdPlaceWinnerId { get; set; }

    public int? Mvp => MvpVoting.FirstOrDefault()?.PlayerId;
    public int? Roy => RoyVoting.FirstOrDefault()?.PlayerId;
    public int? Dpoy => DpoyVoting.FirstOrDefault()?.PlayerId;
    public int? SixthMan => SixthManVoting.FirstOrDefault()?.PlayerId;
}

/// <summary>Career accumulation used for the Hall of Fame and player pages.</summary>
public sealed class CareerTotals
{
    public int PlayerId { get; init; }
    public int Seasons, Games, Points, Rebounds, Assists, Steals, Blocks;
    public double Minutes;
    public int Mvps, AllLeague, AllStars, Titles, Dpoys, Roys, SixthMen, FinalsMvps;
    public Dictionary<int, int> GamesByTeam { get; set; } = new();
    /// <summary>H496 (run 372): a real player whose All-Star games, All-NBA teams, titles and clubs before the game are counted
    /// above. False in careers started before v0.359.0, where those count only the seasons played here.</summary>
    public bool RealHonours;

    /// <summary>H961 (run 576): whether he surely played more for this club than for any other: the games whose club isn't known could all have
    /// been for the next one.</summary>
    public bool SurelyMost(int teamId) => GamesByTeam.TryGetValue(teamId, out int here)
        && here > GamesByTeam.Where(kv => kv.Key != teamId).Select(kv => kv.Value).DefaultIfEmpty(0).Max() + Math.Max(0, Games - GamesByTeam.Values.Sum());

    public double Ppg => Games == 0 ? 0 : (double)Points / Games;
    public double Rpg => Games == 0 ? 0 : (double)Rebounds / Games;
    public double Apg => Games == 0 ? 0 : (double)Assists / Games;

    /// <summary>Hall of Fame score: longevity, production, hardware, rings.</summary>
    public double HallScore =>
        Points / 1000.0 * 1.0 + Rebounds / 1000.0 * 0.6 + Assists / 1000.0 * 0.8
        + Mvps * 12 + AllLeague * 4 + AllStars * 2.5 + Titles * 5 + Dpoys * 4 + FinalsMvps * 6 + Roys * 1.5 + SixthMen * 1.5
        + Math.Max(0, Seasons - 8) * 1.0;
}

public sealed record HallOfFamer(int PlayerId, int Year, double Score);

/// <summary>Voting-model awards. Each voter sees the same facts through slightly different eyes; the noise produces realistic vote splits.</summary>
public sealed class AwardsEngine
{
    private readonly League _league;
    private readonly Standings _standings;
    private readonly Dictionary<int, PlayerSeasonStats> _stats;
    private readonly Rng _rng;
    private readonly Dictionary<int, Player> _players;

    public AwardsEngine(League league, Standings standings, Dictionary<int, PlayerSeasonStats> stats, Rng rng)
    {
        _league = league; _standings = standings; _stats = stats; _rng = rng;
        // Run 363 review: the race builds this on any day, before a duplicate (H28) is healed at the next save: the first entry wins.
        _players = new Dictionary<int, Player>();
        foreach (var p in league.AllActivePlayers.Concat(league.FreeAgents)) _players.TryAdd(p.Id, p);
    }

    /// <summary>Run 363: the awards race reads a season that isn't over, so games and wins count at their full-season pace. The
    /// vote itself (<see cref="EndOfSeason"/> after the last game) has a pace of exactly 1.</summary>
    private bool _race;
    public const int FullSeason = 82;
    /// <summary>Games (at a full season's pace) a man needs to be voted for, and a rookie.</summary>
    public const int VoteGames = 50, RookieGames = 35;
    private double Pace(int teamId) => _race ? FullSeason / (double)Math.Max(1, _standings[_league.TeamById(teamId)].Games) : 1;
    private double Games(PlayerSeasonStats s) => s.Games * Pace(s.TeamId);
    private double PaceWins(int teamId) => TeamWins(teamId) * Pace(teamId);

    private double TeamWinPct(int teamId) => _standings[_league.TeamById(teamId)].WinPct;
    private int TeamWins(int teamId) => _standings[_league.TeamById(teamId)].Wins;

    internal static double TrueShooting(PlayerSeasonStats s) =>
        s.FGA + 0.44 * s.FTA <= 0 ? 0 : s.Points / (2.0 * (s.FGA + 0.44 * s.FTA));

    /// <summary>Production per game adjusted for efficiency.</summary>
    internal static double Production(PlayerSeasonStats s, double rebound = 1.2)
    {
        if (s.Games == 0) return 0;
        double per = (s.Points + rebound * (s.OReb + s.DReb) + 1.5 * s.Assists + 1.8 * s.Steals + 1.8 * s.Blocks - 1.2 * s.Turnovers) / (double)s.Games;
        double eff = Math.Clamp((TrueShooting(s) - 0.56) * 2.0, -0.2, 0.2); // ±20% for efficiency
        return per * (1 + eff);
    }

    private double MvpScore(PlayerSeasonStats s)
    {
        double availability = Math.Min(1.0, Games(s) / 65.0); // voters punish absence
        double teamSuccess = (PaceWins(s.TeamId) - 41) * 0.45;
        double impact = s.PlusMinus / (double)Math.Max(1, s.Games) * 0.6;
        return (Production(s) * 1.0 + teamSuccess + impact) * availability;
    }

    /// <summary>
    /// H823 (run 548): the All-League vote. The MVP's score put Isaiah Hartenstein (10.5 points, 12.2 rebounds, 66 wins) on the second
    /// team ahead of men at 25 a game: a rebound beat a point, and the club's wins came on top. Here a point counts more
    /// (<see cref="AllLeagueScoring"/>), a rebound less and the club's record less. A big man still makes it with real production.
    /// Measured over the 2026-27 season on seeds 31, 111, 2026 and 77: men under 17 points on the three teams 3, 2, 1, 0 → 1, 0, 0, 0
    /// (the one: 16.8 points and 13.6 rebounds).
    /// </summary>
    private double AllLeagueScore(PlayerSeasonStats s)
    {
        double availability = Math.Min(1.0, Games(s) / 65.0), games = Math.Max(1, s.Games);
        return (Production(s, AllLeagueRebound) + AllLeagueScoring * s.Points / games
            + (PaceWins(s.TeamId) - 41) * AllLeagueWins + s.PlusMinus / games * 0.6) * availability;
    }
    /// <summary>H823: a point's extra worth, a rebound's worth and a club win's worth in the All-League vote (the MVP vote: 0, 1.2, 0.45).</summary>
    public const double AllLeagueScoring = 0.6, AllLeagueRebound = 0.8, AllLeagueWins = 0.3;

    /// <summary>H831 (run 550): the Sixth Man vote on the All-League weights, with the vote's own small share for the club's wins:
    /// Paul Reed's 9.8 points and 9.6 rebounds beat Anthony Black's 16.5 points.</summary>
    private double SixthManScore(PlayerSeasonStats s) =>
        Production(s, AllLeagueRebound) + AllLeagueScoring * s.Points / Math.Max(1, s.Games) + (PaceWins(s.TeamId) - 41) * 0.15;

    /// <summary>H831 (run 550): who gets onto an MVP ballot: a 20-point scorer, or a playmaker whose points and assists come to as
    /// much. Walker Kessler (15.1 points, on rebounds and wins) was fifth, ahead of three men at 27 and more.</summary>
    internal static bool MvpCase(PlayerSeasonStats s) => s.Ppg >= MvpPoints || s.Ppg + 1.5 * s.Apg >= MvpPlaymaking;
    public const double MvpPoints = 20, MvpPlaymaking = 26;
    /// <summary>A ballot's field. With fewer than ten such men (a season's first days) everyone is in it, as before.</summary>
    internal static IEnumerable<PlayerSeasonStats> MvpField(IReadOnlyList<PlayerSeasonStats> qualified) =>
        qualified.Count(MvpCase) >= BallotField ? qualified.Where(MvpCase) : qualified;
    private const int BallotField = 10;

    private double DefenseScore(PlayerSeasonStats s)
    {
        var p = _players[s.PlayerId];
        // H508 (run 372): what he guards best and his help, blocks and steals; not rebounds and the team's rank (Jokić was second).
        double rating = Math.Max(p.Attributes[Attr.PerimeterDefense], p.Attributes[Attr.InteriorDefense]) * 0.6 + p.Attributes[Attr.HelpDefense] * 0.4;
        double box = (s.Steals * 2.5 + s.Blocks * 3.0 + s.DReb * 0.1) / Math.Max(1, s.Games);
        double teamDef = _standings.All().OrderBy(r => r.PointsAgainst / Math.Max(1.0, r.Games)).ToList().FindIndex(r => r.Team.Id == s.TeamId);
        double teamBonus = (30 - teamDef) * 0.12;
        double availability = Math.Min(1.0, Games(s) / 60.0);
        return (rating * 1.6 + box + teamBonus) * availability * Math.Min(1.0, s.Mpg / 28.0);
    }

    private List<VoteLine> Vote(IEnumerable<PlayerSeasonStats> field, Func<PlayerSeasonStats, double> score, int voters = 100, double noise = 0.08, bool defence = false)
    {
        var cands = field.Select(s => (s, score: score(s))).Where(x => x.score > 0).OrderByDescending(x => x.score).Take(BallotField).ToList();
        if (cands.Count == 0) return new List<VoteLine>();
        int[] ballot = { 10, 7, 5, 3, 1 };
        var points = cands.ToDictionary(x => x.s.PlayerId, _ => 0.0);
        for (int v = 0; v < voters; v++)
        {
            var seen = cands.Select(x => (stats: x.s, noisy: x.score * (1 + _rng.NextGaussian(0, noise)))).OrderByDescending(x => x.noisy).Take(5).ToList();
            for (int i = 0; i < seen.Count; i++) points[seen[i].stats.PlayerId] += ballot[i];
        }
        double total = points.Values.Sum();
        return cands.OrderByDescending(x => points[x.s.PlayerId]).Select(x =>
        {
            var p = _players[x.s.PlayerId];
            return new VoteLine(p.Id, p.Name, _league.TeamById(x.s.TeamId).Abbreviation, points[p.Id], points[p.Id] / total,
                defence ? $"{(double)x.s.Blocks / Math.Max(1, x.s.Games):F1} blk, {(double)x.s.Steals / Math.Max(1, x.s.Games):F1} stl, {x.s.Rpg:F1} reb, {TeamWins(x.s.TeamId)} wins"
                    : $"{x.s.Ppg:F1} pts, {x.s.Rpg:F1} reb, {x.s.Apg:F1} ast, {TeamWins(x.s.TeamId)} wins");
        }).Where(v => v.Points > 0).ToList();
    }

    /// <summary>Coach of the Year, best first: the biggest overachievement versus roster strength, with a nod to wins. There's no
    /// vote: the first on the list wins it. H632 (run 556): a club with a losing record comes after every club without one (a 37-45 club
    /// "expected 29th, finished 18th" won it).</summary>
    public List<(Team Team, double Score, int Expected, int Actual)> CoachRanking()
    {
        var expected = _league.Teams.Select(t => (t, core: t.Roster.OrderByDescending(p => p.CurrentAbility).Take(8).DefaultIfEmpty().Average(p => p?.CurrentAbility ?? 0)))
            .OrderByDescending(x => x.core).Select((x, i) => (x.t, rank: i + 1)).ToDictionary(x => x.t.Id, x => x.rank);
        var actual = _standings.All().Select((r, i) => (r.Team.Id, rank: i + 1)).ToDictionary(x => x.Id, x => x.rank);
        return _league.Teams.Select(t => (t, score: (expected[t.Id] - actual[t.Id]) * 1.0 + (PaceWins(t.Id) - 41) * 0.12, expected[t.Id], actual[t.Id]))
            .OrderByDescending(x => TeamWinPct(x.t.Id) >= 0.5).ThenByDescending(x => x.score).ToList();
    }

    /// <summary>Run 363: the same vote held on an unfinished season (the Awards race). Give it its own random stream.</summary>
    public SeasonAwards Race(int season) { _race = true; return EndOfSeason(season, null); }

    public SeasonAwards EndOfSeason(int season, SeasonAwards? midseason)
    {
        var qualified = _stats.Values.Where(s => Games(s) >= VoteGames && _players.ContainsKey(s.PlayerId)).ToList();

        var mvp = Vote(MvpField(qualified), MvpScore);
        var rookies = _stats.Values.Where(s => Games(s) >= RookieGames && _players.TryGetValue(s.PlayerId, out var p) && p.RookieSeason == season);
        var roy = Vote(rookies, s => Production(s) + (PaceWins(s.TeamId) - 41) * 0.1);
        var dpoy = Vote(qualified, DefenseScore, defence: true);
        var sixth = Vote(qualified.Where(s => s.Starts < s.Games / 2), SixthManScore);

        var coy = CoachRanking()[0];

        // All-League: the 15 best by the All-League score, the MVP always among the first five, five a team. H510 (run 381): the real All-NBA teams have had no positions since
        // 2023-24; a centre slot per five put Jokić, third in the MVP vote, on the third team.
        var pool = qualified.OrderByDescending(s => mvp.Count > 0 && s.PlayerId == mvp[0].PlayerId).ThenByDescending(AllLeagueScore).ThenBy(s => s.PlayerId).Take(15).Select(s => s.PlayerId).ToList();
        var allLeague = Enumerable.Range(0, 3).Select(t => pool.Skip(t * 5).Take(5).ToList()).Where(t => t.Count > 0).ToList();

        return new SeasonAwards
        {
            Season = season,
            MvpVoting = mvp, RoyVoting = roy, DpoyVoting = dpoy, SixthManVoting = sixth,
            CoachOfYearTeamId = coy.Team.Id,
            CoachOfYearName = coy.Team.CoachName,
            CoachOfYearNote = $"Expected {Ordinal(coy.Expected)}, finished {Ordinal(coy.Actual)} with {TeamWins(coy.Team.Id)} wins.",
            AllLeague = allLeague,
            AllStarsEast = midseason?.AllStarsEast ?? new(), AllStarsWest = midseason?.AllStarsWest ?? new(),
            AllStarGame = midseason?.AllStarGame ?? "", AllStarMvpId = midseason?.AllStarMvpId,
            AllStarCaptains = midseason?.AllStarCaptains ?? new(), AllStarsOut = midseason?.AllStarsOut ?? new(),
        };
    }

    /// <summary>H986 (run 595): the injury cutoff for the All-Stars, in days before the game (form and records still count to the day). A man already
    /// hurt then who won't be back in time isn't picked; one hurt after it still is, and the next man comes in for him. Injuries used to be
    /// ignored, about 28% of the league's regulars are out on the day, and so 6.2 of the 24 were (30 seasons, 2 to 10); now 2.1.</summary>
    public const int AllStarsNamedDaysBefore = 7;

    /// <summary>H986 (run 595): the men <see cref="AllStar"/> would have picked but for an injury they already had. Not saved.</summary>
    public IReadOnlyList<int> AllStarsPassedOver { get; private set; } = Array.Empty<int>();

    /// <summary>Pick 12 All-Stars per conference from the first half of the season and play the exhibition.</summary>
    public SeasonAwards AllStar(int season, GameSimulator sim, DateOnly date)
    {
        var east = new List<int>(); var west = new List<int>(); var captains = new List<int>(); var hurt = new List<int>(); var passed = new List<int>();
        var named = date.AddDays(-AllStarsNamedDaysBefore);
        foreach (var (conf, list) in new[] { (Conference.East, east), (Conference.West, west) })
        {
            var all = _stats.Values.Where(s => s.Games >= 15 && _players.ContainsKey(s.PlayerId) && _league.TeamById(s.TeamId).Conference == conf)
                .Select(s => (s, score: Production(s) + TeamWinPct(s.TeamId) * 12))
                .OrderByDescending(x => x.score).ToList();
            // Starters: 2 guards, 3 frontcourt; then 7 reserves regardless of position.
            List<(PlayerSeasonStats s, double score)> Pick(List<(PlayerSeasonStats s, double score)> from)
            {
                var guards = from.Where(x => _players[x.s.PlayerId].PrimaryPosition is Position.PG or Position.SG).Take(2);
                var front = from.Where(x => _players[x.s.PlayerId].PrimaryPosition is Position.SF or Position.PF or Position.C).Take(3);
                var picked = guards.Concat(front).ToList();
                foreach (var x in from) { if (picked.Count >= 12) break; if (!picked.Contains(x)) picked.Add(x); }
                return picked;
            }
            // H986 (run 595): nobody who was already hurt when the teams were named, and won't be back, is in the running.
            bool KnownOut((PlayerSeasonStats s, double score) x) => _players[x.s.PlayerId] is var p && p.IsHurt(date) && p.Injury!.Occurred <= named;
            var field = all.Where(x => !KnownOut(x)).ToList();
            var chosen = Pick(field);
            passed.AddRange(Pick(all).Where(KnownOut).Select(x => x.s.PlayerId));
            // H754 (run 536): a hurt man is still named an All-Star, but the next healthy man of his conference comes in for him, and
            // the captain is the best starter who plays (torn knees started, captained and won MVP before).
            bool Out((PlayerSeasonStats s, double score) x) => _players[x.s.PlayerId].IsHurt(date);
            var missing = chosen.Where(Out).Select(x => x.s.PlayerId).ToList();
            var calledUp = field.Where(x => !chosen.Contains(x) && !Out(x)).Take(missing.Count).ToList();
            hurt.AddRange(missing);
            if (chosen.Count > 0)
            {
                var five = chosen.Take(AllStarShow.Five).ToList();
                captains.Add((five.Any(x => !Out(x)) ? five.Where(x => !Out(x)) : five).MaxBy(x => x.score).s.PlayerId);
            }
            list.AddRange(chosen.Concat(calledUp).Select(x => x.s.PlayerId));
        }

        AllStarsPassedOver = passed;

        var eastTeam = new Team { Id = -1, City = "East", Name = "All-Stars", Abbreviation = "EAST", Conference = Conference.East, Division = "" };
        var westTeam = new Team { Id = -2, City = "West", Name = "All-Stars", Abbreviation = "WEST", Conference = Conference.West, Division = "" };
        eastTeam.Roster.AddRange(east.Except(hurt).Select(id => _players[id]));
        westTeam.Roster.AddRange(west.Except(hurt).Select(id => _players[id]));
        // H754 (run 536): the picked five start (a hurt man's stand-in for him), and everyone gets a run.
        foreach (var (team, ids) in new[] { (eastTeam, east), (westTeam, west) })
        {
            var subs = AllStarShow.StandIns(new SeasonAwards { AllStarsOut = hurt }, ids, _players.GetValueOrDefault);
            var five = ids.Take(AllStarShow.Five).Select(id => subs.GetValueOrDefault(id) ?? _players[id]).Where(p => !hurt.Contains(p.Id)).OrderBy(p => p.PrimaryPosition).ToList();
            if (five.Count == AllStarShow.Five && team.Roster.Count >= 10)
                team.DepthChart = new DepthChart { Starters = five.Select(p => p.Id).ToList(), MinutesTargets = team.Roster.ToDictionary(p => p.Id, p => five.Contains(p) ? 24.0 : 120.0 / (team.Roster.Count - 5)) };
        }
        eastTeam.Tactic.Pace = 108; westTeam.Tactic.Pace = 108;
        eastTeam.Tactic.DefensiveAggression = 20; westTeam.Tactic.DefensiveAggression = 20;

        var r = sim.Simulate(eastTeam, westTeam, _league.Rules, _rng.NextULong());
        var winner = r.Winner;
        var mvpLine = winner.Lines.OrderByDescending(l => l.Points + l.Rebounds * 0.7 + l.Assists).First();
        return new SeasonAwards
        {
            Season = season,
            AllStarsEast = east, AllStarsWest = west,
            AllStarGame = $"{r.Away.Team.Abbreviation} {r.Away.Points}, {r.Home.Team.Abbreviation} {r.Home.Points}",
            AllStarMvpId = mvpLine.Player.Id,
            AllStarCaptains = captains, AllStarsOut = hurt,
        };
    }

    public static string Ordinal(int n) => n % 100 is 11 or 12 or 13 ? $"{n}th" : (n % 10) switch { 1 => $"{n}st", 2 => $"{n}nd", 3 => $"{n}rd", _ => $"{n}th" };
}
