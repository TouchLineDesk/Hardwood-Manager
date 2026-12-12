using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Dec 12 (Danny's chat): the top league's home court by game (rest, altitude, the body clock, playoff crowds) and
/// abroad's bigger home court. See <see cref="ProHomeCourt"/>.</summary>
public class ProHomeCourtTests
{
    private readonly ITestOutputHelper _out;
    public ProHomeCourtTests(ITestOutputHelper output) => _out = output;

    private static Team Club(League l, string abbr) => l.Teams.Single(t => t.Abbreviation == abbr);

    [Fact]
    public void Each_effect_moves_the_edge_the_way_the_real_league_does()
    {
        var (league, _) = RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        Team bos = Club(league, "BOS"), nyk = Club(league, "NYK"), den = Club(league, "DEN"), uta = Club(league, "UTA"), lal = Club(league, "LAL"), phx = Club(league, "PHX");
        var none = ProHomeCourt.Rest.None;
        double flat = ProHomeCourt.Points(bos, nyk, none, false);
        Assert.Equal(StudioShow.ProHomeEdge, flat, 6);                                     // same zone, no altitude, no rest
        Assert.Equal(flat + ProHomeCourt.Altitude, ProHomeCourt.Points(uta, phx, none, false), 6);   // the same zone, a mile up
        Assert.True(ProHomeCourt.Points(den, phx, none, false) > ProHomeCourt.Points(phx, den, none, false) + 1.4);
        // The body clock: Boston's visitors from Los Angeles have flown east (3 zones, capped); Los Angeles's from Boston west.
        Assert.Equal(flat + ProHomeCourt.ZoneCap, ProHomeCourt.Points(bos, lal, none, false), 6);
        Assert.Equal(flat - ProHomeCourt.ZoneCap, ProHomeCourt.Points(lal, bos, none, false), 6);
        // Rest: the second night of a back-to-back, either side.
        Assert.Equal(flat + ProHomeCourt.BackToBack, ProHomeCourt.Points(bos, nyk, new(1, 0), false), 6);
        Assert.Equal(flat - ProHomeCourt.BackToBack, ProHomeCourt.Points(bos, nyk, new(0, 1), false), 6);
        Assert.Equal(flat, ProHomeCourt.Points(bos, nyk, new(0, 0), false), 6);
        // Playoff crowds.
        Assert.Equal(flat * ProHomeCourt.PlayoffScale, ProHomeCourt.Points(bos, nyk, none, true), 6);
        // The engine's rules: a flat night is the league's own rules (the engine's fast path), a neutral floor keeps none.
        Assert.Same(Rules.Nba, ProHomeCourt.For(Rules.Nba, bos, nyk, none, false));
        var neutral = Rules.Nba with { NeutralSite = true };
        Assert.Same(neutral, ProHomeCourt.For(neutral, den, lal, new(1, 0), true));
        Assert.Equal(ProHomeCourt.Points(den, lal, new(2, 0), false) / StudioShow.ProHomeEdge, ProHomeCourt.For(Rules.Nba, den, lal, new(2, 0), false).HomeScale, 6);
        // Every top-league club has a zone and none sits off the continent's four.
        Assert.All(league.Teams, t => Assert.InRange(ProHomeCourt.UtcOffset(t), -8, -5));
    }

    [Fact]
    public void The_schedule_gives_each_game_its_days_off()
    {
        var (league, _) = RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        var schedule = ScheduleBuilder.Build(league, new DateOnly(2026, 10, 20), new Rng(7));
        var book = ProHomeCourt.RestBook(schedule);
        Assert.Equal(schedule.Count, book.Count);
        foreach (var t in league.Teams)
        {
            var mine = schedule.Where(g => g.Home == t || g.Away == t).OrderBy(g => g.Date).ToList();
            Assert.Null(mine[0].Home == t ? book[mine[0].Index].Home : book[mine[0].Index].Away);
            for (int i = 1; i < mine.Count; i++)
            {
                var r = book[mine[i].Index];
                Assert.Equal(mine[i].Date.DayNumber - mine[i - 1].Date.DayNumber - 1, mine[i].Home == t ? r.Home : r.Away);
            }
        }
        double b2b = league.Teams.Average(t => schedule.Count(g => (g.Home == t && book[g.Index].Home == 0) || (g.Away == t && book[g.Index].Away == 0)));
        _out.WriteLine($"back-to-backs a team: {b2b:0.0}");
        Assert.InRange(b2b, 10, 17);   // the schedule's own target, about 14 (H78)
    }

    [Fact]
    public void The_engine_plays_a_tired_side_on_either_floor()
    {
        var (league, _) = RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        var teams = league.Teams.Where(t => t.City is not ("Denver" or "Utah")).ToList();
        var sim = new GameSimulator();
        (double margin, double wins) Run(Func<Team, Team, Rules> rules, int n, ulong salt)
        {
            double m = 0; int w = 0;
            for (int i = 0; i < n; i++)
            {
                var h = teams[i % teams.Count]; var a = teams[(i * 7 + 3) % teams.Count];
                if (a == h) a = teams[(i + 1) % teams.Count];
                var r = sim.Simulate(h, a, rules(h, a), salt + (ulong)i * 0x9E3779B97F4A7C15UL);
                m += r.Home.Points - r.Away.Points; if (r.Home.Points > r.Away.Points) w++;
            }
            return (m / n, w / (double)n);
        }
        const int n = 900;
        var flat = Run((_, _) => Rules.Nba, n, 11);
        var tiredVisitor = Run((h, a) => Rules.Nba with { HomeScale = (StudioShow.ProHomeEdge + ProHomeCourt.BackToBack) / StudioShow.ProHomeEdge }, n, 11);
        var tiredHome = Run((h, a) => Rules.Nba with { HomeScale = (StudioShow.ProHomeEdge - ProHomeCourt.BackToBack) / StudioShow.ProHomeEdge }, n, 11);
        _out.WriteLine($"flat {flat.margin:+0.00;-0.00} ({flat.wins:0.000}); visitor on a back-to-back {tiredVisitor.margin:+0.00;-0.00} ({tiredVisitor.wins:0.000}); home on one {tiredHome.margin:+0.00;-0.00} ({tiredHome.wins:0.000})");
        // The same seeds, so the gaps are the rule's, not the dice's (about ±0.5 points of noise left at 900 games).
        Assert.InRange(tiredVisitor.margin - flat.margin, 0.6, 3.0);
        Assert.InRange(flat.margin - tiredHome.margin, 0.6, 3.0);
        Assert.True(tiredVisitor.wins > flat.wins && flat.wins > tiredHome.wins);
    }

    [Fact]
    public void Leagues_abroad_keep_a_bigger_home_court_and_the_usa_pyramid_keeps_the_pros()
    {
        var (_, world) = RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        foreach (var c in world.Competitions)
        {
            double expected = UsaPyramid.IsPyramid(c.Key) ? 2.5 : 3.75;
            Assert.Equal(expected, c.Profile.Rules.HomePoints, 6);
        }
        Assert.Equal(0, Rules.FibaNational.HomePoints);   // national teams on a neutral floor are untouched
        Assert.Equal(1.0, Rules.Fiba.HomeScale);
    }
}
