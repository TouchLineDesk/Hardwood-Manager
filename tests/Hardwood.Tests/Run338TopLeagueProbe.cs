using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 338 (danny-nba-top-league-dec5): where the world's best players are on each opening night. Env-gated probe
/// (<c>HW_TOPLEAGUE_PROBE=seed:team:seasons</c>, team -1 = the strongest real club); prints Danny's measure: prime players
/// (30 or under) of CA 125+ who start a season unsigned, in a lower tier or abroad without having gone down with their club,
/// and each league's count of CA 130+ players.
/// </summary>
public class Run338TopLeagueProbe
{
    private readonly ITestOutputHelper _out;
    public Run338TopLeagueProbe(ITestOutputHelper o) => _out = o;

    [Fact]
    public void Where_the_best_players_start_each_season()
    {
        var spec = Environment.GetEnvironmentVariable("HW_TOPLEAGUE_PROBE");
        if (string.IsNullOrEmpty(spec)) return;
        var parts = spec.Split(':');
        ulong seed = ulong.Parse(parts[0]); int team = int.Parse(parts[1]), seasons = parts.Length > 2 ? int.Parse(parts[2]) : 3;
        if (team < 0)
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
            var order = probe.Teams.OrderByDescending(t => Hardwood.Core.World.QuickSim.Strength(t)).ToList();
            team = team == -1 ? order.First().Id : order.Last().Id;
        }
        var s = GameSession.NewGame(seed, team, null);
        foreach (var line in Probe(s, seasons)) _out.WriteLine(line);
    }

    /// <summary>One opening night's picture.</summary>
    internal sealed record Night(int Season, List<(Player P, string Where, bool WentDown)> Misplaced, Dictionary<string, (int Ca130, double Avg)> Leagues);

    internal static Night Snapshot(GameSession s, HashSet<int> nbaLastSeason)
    {
        var nba = s.League.Teams.ToHashSet();
        var on = s.Today;
        var rows = new List<(Player, string, bool)>();
        var leagues = new Dictionary<string, (int, double)>();
        var groups = new Dictionary<string, List<Player>>();
        void Add(string league, Player p) { if (!groups.TryGetValue(league, out var l)) groups[league] = l = new(); l.Add(p); }
        foreach (var t in nba) foreach (var p in t.Roster) Add("NBA", p);
        foreach (var c in s.World.Clubs.Where(c => !nba.Contains(c)))
            foreach (var p in c.Roster) Add(s.World.LeagueOf(c)?.Profile.Name ?? "?", p);
        foreach (var (league, list) in groups)
        {
            leagues[league] = (list.Count(p => p.CurrentAbility >= 130), list.Count == 0 ? 0 : list.Average(p => p.CurrentAbility));
        }
        foreach (var (league, list) in groups.Where(g => g.Key != "NBA"))
            foreach (var p in list.Where(p => p.CurrentAbility >= 125 && p.Age(on) <= 30))
                rows.Add((p, league, p.TeamId is { } id && nbaLastSeason.Contains(id)));
        foreach (var p in s.League.FreeAgents.Where(p => p.CurrentAbility >= 125 && p.Age(on) <= 30)) rows.Add((p, "unsigned", false));
        return new Night(s.League.Season, rows, leagues);
    }

    internal static List<string> Probe(GameSession s, int seasons)
    {
        var lines = new List<string>();
        var wentDown = new HashSet<int>();   // players whose own club went down from the NBA (Danny's exemption), kept across summers
        var real = Hardwood.Core.RealWorld.RealPlayers.Lines.Select(l => l.Name).ToHashSet();
        {
            var n0 = Snapshot(s, s.League.Teams.Select(t => t.Id).ToHashSet());
            lines.Add($"day one {n0.Season}: misplaced {n0.Misplaced.Count} (real {n0.Misplaced.Count(r => real.Contains(r.P.Name))}); by CA: 125-129 {n0.Misplaced.Count(r => r.P.CurrentAbility < 130)}, 130-139 {n0.Misplaced.Count(r => r.P.CurrentAbility is >= 130 and < 140)}, 140+ {n0.Misplaced.Count(r => r.P.CurrentAbility >= 140)}");
            lines.Add("   CA130+ by league: " + string.Join(", ", n0.Leagues.OrderByDescending(l => l.Value.Ca130).Take(10).Select(l => $"{l.Key} {l.Value.Ca130} (avg {l.Value.Avg:F0})")));
            var nbaCas = s.League.Teams.SelectMany(t => t.Roster).Select(p => p.CurrentAbility).OrderBy(x => x).ToList();
            lines.Add($"   NBA rosters {nbaCas.Count}: below 105 {nbaCas.Count(c => c < 105)}, 105-114 {nbaCas.Count(c => c is >= 105 and < 115)}, 115-124 {nbaCas.Count(c => c is >= 115 and < 125)}, 125+ {nbaCas.Count(c => c >= 125)}");
            if (seasons == 0) return lines;
        }
        for (int k = 0; k < seasons; k++)
        {
            int season = s.League.Season;
            var nbaBefore = s.League.Teams.Select(t => t.Id).ToHashSet();
            int guard = 0; Offseason? off = null; var inFa = new HashSet<int>();
            var was = new Dictionary<int, string>();
            var wasClub = new Dictionary<int, int>();
            foreach (var c in s.League.Teams) foreach (var p in c.Roster) wasClub[p.Id] = c.Id;
            foreach (var c in s.World.Clubs.Concat(s.League.Teams).Distinct()) foreach (var p in c.Roster) was[p.Id] = $"{c.Abbreviation}{(nbaBefore.Contains(c.Id) ? "(NBA)" : "")} deal to {(p.Contract is { } kk ? kk.StartSeason + kk.Years - 1 : 0)}";
            while (s.League.Season == season && guard++ < 3000)
            {
                if (s.Phase == SessionPhase.Offseason) { off = s.Offseason; if (off?.Phase == OffseasonPhase.FreeAgency) foreach (var fa in s.League.FreeAgents) inFa.Add(fa.Id); s.AdvanceOffseason(); } else s.AdvanceDay();
            }
            var n = Snapshot(s, nbaBefore);
            if (off != null)
                foreach (var r in n.Misplaced.Where(r => !r.WentDown))
                    lines.Add($"   trace {r.P.Name} team {r.P.TeamId} contract {r.P.Contract?.Salary} injured {r.P.Injury?.ReturnDate} rights {r.P.DraftRightsTeamId} inFAduring {inFa.Contains(r.P.Id)}: signed {string.Join("/", off.Report.FreeAgentSignings.Where(x => x.player == r.P).Select(x => $"{x.team.Abbreviation} ${x.salary / 1e6:F1}M{(off.IsGoingDown(x.team) ? " DOOMED" : "")}"))}; settled {off.Report.Settled.Count(x => x.player == r.P)}; waived {string.Join("/", off.Report.Waived.Where(x => x.player == r.P).Select(x => x.team.Abbreviation))}; tofa {string.Join("/", off.Report.ToFreeAgency.Where(x => x.player == r.P).Select(x => x.from.Abbreviation))}; resigned {off.Report.ReSigned.Count(x => x.player == r.P)}");
            foreach (var r in n.Misplaced.Where(r => r.WentDown)) wentDown.Add(r.P.Id);
            var nbaNow = s.League.Teams.Select(t => t.Id).ToHashSet();
            foreach (var (pid, cid) in wasClub) if (!nbaNow.Contains(cid) && !inFa.Contains(pid)) wentDown.Add(pid);   // his club went down this summer and he never was a free agent since
            var bad = n.Misplaced.Where(r => !wentDown.Contains(r.P.Id)).ToList();
            lines.Add($"opening night {n.Season}: misplaced (<=30, CA 125+, not gone down) {bad.Count} (real {bad.Count(r => real.Contains(r.P.Name))}, unsigned {bad.Count(r => r.Where == "unsigned")}); went down with club {n.Misplaced.Count(r => r.WentDown)}; by CA: 125-129 {bad.Count(r => r.P.CurrentAbility < 130)}, 130-139 {bad.Count(r => r.P.CurrentAbility is >= 130 and < 140)}, 140+ {bad.Count(r => r.P.CurrentAbility >= 140)}");
            foreach (var r in bad.Where(r => real.Contains(r.P.Name)).OrderByDescending(r => r.P.CurrentAbility).Take(10))
                lines.Add($"   real: {r.P.Name} CA {r.P.CurrentAbility} age {r.P.Age(s.Today)} {r.Where} {(r.P.Contract is { } c ? $"${c.Salary / 1e6:F2}M x{c.Years} from {c.StartSeason}" : "")} now {(r.P.TeamId is { } tid ? s.World.TeamById(tid)?.Abbreviation : "-")}; was {(was.TryGetValue(r.P.Id, out var w) ? w : "?")}");
            foreach (var r in bad.OrderByDescending(r => r.P.CurrentAbility).Take(14))
                lines.Add($"   {r.P.Name} CA {r.P.CurrentAbility} age {r.P.Age(s.Today)} {r.P.Nationality} {r.Where} {(r.P.Contract is { } c ? $"${c.Salary / 1e6:F2}M x{c.Years}" : "")}");
            lines.Add("   CA130+ by league: " + string.Join(", ", n.Leagues.OrderByDescending(l => l.Value.Ca130).Take(8).Select(l => $"{l.Key} {l.Value.Ca130} (avg {l.Value.Avg:F0})")));
        }
        return lines;
    }
}

/// <summary>Run 338 (danny-nba-top-league-dec5): the NBA is the world's top league.</summary>
public class Run338TopLeagueTests
{
    [Fact]
    public void Outside_the_top_league_made_up_pros_are_rated_below_the_line()
    {
        Assert.Equal(116, Hardwood.Core.World.GameWorld.OutsideTop(116));
        Assert.Equal(121, Hardwood.Core.World.GameWorld.OutsideTop(130));
        Assert.Equal(124, Hardwood.Core.World.GameWorld.OutsideTop(140));
        Assert.Equal(124, Hardwood.Core.World.GameWorld.OutsideTop(160));
        var s = GameSession.NewGame(31, 1, null);
        var outside = s.World.Clubs.Where(c => !s.League.Teams.Contains(c)).SelectMany(c => c.Roster).ToList();
        Assert.True(outside.Count > 1000);
        var over = outside.Where(p => p.CurrentAbility >= ContractMarket.PrimeLine || p.PotentialAbility >= ContractMarket.PrimeLine).ToList();
        Assert.True(over.Count == 0, string.Join(", ", over.Take(8).Select(p => $"{p.Name} {p.CurrentAbility}/{p.PotentialAbility}")));
        // The NBA holds the most players of CA 130+ and the best average.
        var nba = s.League.Teams.SelectMany(t => t.Roster).ToList();
        foreach (var comp in s.World.Competitions.Where(c => c.Clubs.Count > 0 && !c.Clubs.Any(s.League.Teams.Contains)))
            Assert.True(comp.Clubs.SelectMany(t => t.Roster).Average(p => p.CurrentAbility) < nba.Average(p => p.CurrentAbility), comp.Profile.Name);
    }

    [Fact]
    public void H404_a_deal_with_a_club_already_going_down_has_no_release_clause()
    {
        var league = new Hardwood.Core.Generation.WorldGenerator(new Hardwood.Core.Rng(11)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var rng = new Hardwood.Core.Rng(12);
        var outcome = new SeasonSimulator(rng).Run(league, ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), rng));
        var off = new Offseason(league, outcome, new Dictionary<int, PlayerSeasonStats>(), rng);
        var star = new Player { FirstName = "Star", LastName = "Player", BirthDate = new DateOnly(2000, 1, 1), CurrentAbility = 150, PotentialAbility = 155 };
        Assert.True(ContractMarket.AsksForReleaseClause(star));
        var down = league.Teams[0]; var up = league.Teams[1];
        Assert.True(off.ReleaseClause(down, star));            // no world: nobody goes down
        off.GoingDown = t => t == down;
        Assert.False(off.ReleaseClause(down, star));           // relegation is decided: no clause
        Assert.True(off.ReleaseClause(up, star));
    }

    [Fact]
    public void After_a_summer_no_prime_player_starts_the_season_unsigned_or_below_the_nba()
    {
        var s = GameSession.NewGame(2026, 1, null);
        var nbaBefore = s.League.Teams.Select(t => t.Id).ToHashSet();
        int season = s.League.Season, guard = 0;
        while (s.League.Season == season && guard++ < 3000)
        {
            if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay();
        }
        var night = Run338TopLeagueProbe.Snapshot(s, nbaBefore);
        var bad = night.Misplaced.Where(r => !r.WentDown).ToList();
        Assert.True(bad.Count == 0, string.Join(", ", bad.Take(10).Select(r => $"{r.P.Name} {r.P.CurrentAbility} ({r.P.Age(s.Today)}) {r.Where}")));
        Assert.Equal(night.Leagues.OrderByDescending(l => l.Value.Ca130).First().Key, "NBA");
    }
}
