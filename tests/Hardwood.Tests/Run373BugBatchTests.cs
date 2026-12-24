using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 373: the third bug-fix batch (the schedule abroad, mismatches, shared surnames, the board, recruiting news).</summary>
[Collection(SharedUiState.Name)]
public class Run373BugBatchTests
{
    private readonly ITestOutputHelper _out;
    public Run373BugBatchTests(ITestOutputHelper o) => _out = o;

    /// <summary>H455: no club plays a domestic game beside a continental one, in the season or the playoffs.</summary>
    [Theory]
    [InlineData(31UL)]
    [InlineData(9UL)]
    [InlineData(66UL)]
    [InlineData(77UL)]
    [InlineData(2026UL)]
    [InlineData(5UL)]
    [InlineData(68UL)]
    [InlineData(372UL)]
    public void Domestic_games_keep_a_day_from_europe(ulong seed)
    {
        var (_, world) = RealWorldData.NewWorld(seed, 2026, Array.Empty<string>());
        var cups = world.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Continental).ToList();
        var clubs = cups.SelectMany(c => c.Season.Participants).ToHashSet();
        var count = world.Competitions.ToDictionary(c => c.Key, c => c.Season.Fixtures.Count);
        (int Beside, int Same, int Busiest) Measure(bool playoffs)
        {
            int beside = 0, same = 0, busiest = 0;
            foreach (int id in clubs)
            {
                var mine = world.Competitions.SelectMany(c => c.Season.Fixtures.Where(f => f.HomeId == id || f.AwayId == id)
                    .Select(f => (f.Date, Cup: c.Profile.Kind == CompetitionKind.Continental, Post: f.Stage != CompetitionSeason.RegularSeason))).OrderBy(x => x.Date).ToList();
                var cup = mine.Where(x => x.Cup).ToList(); var home = mine.Where(x => !x.Cup).ToList();
                foreach (var h in home)
                    foreach (var c in cup.Where(c => (c.Post || h.Post) == playoffs))
                    {
                        int gap = Math.Abs(h.Date.DayNumber - c.Date.DayNumber);
                        if (gap == 0) same++; else if (gap == 1) beside++;
                    }
                busiest = Math.Max(busiest, mine.Max(x => mine.Count(y => y.Date >= x.Date && y.Date < x.Date.AddDays(10))));
            }
            return (beside, same, busiest);
        }
        var drawn = Measure(false);
        _out.WriteLine($"seed {seed}, as drawn: {drawn}");
        Assert.Equal(0, drawn.Same);
        var sim = new GameSimulator();
        for (var d = new DateOnly(2026, 9, 15); d < new DateOnly(2027, 7, 15); d = d.AddDays(1))
        {
            var waiting = world.Competitions.SelectMany(c => c.Season.Fixtures).Where(f => f.Played).ToHashSet();
            world.PlayThrough(d, sim);
            // A game dated in the past is played off screen (Run294's rule).
            if (d > new DateOnly(2026, 9, 15)) Assert.All(world.Competitions.SelectMany(c => c.Season.Fixtures).Where(f => f.Played && !waiting.Contains(f)), f => Assert.Equal(d, f.Date));
        }
        var post = Measure(true);
        _out.WriteLine($"playoffs: {post}");
        foreach (var c in world.Competitions.Where(c => c.Season.Participants.Any(clubs.Contains)))
        {
            _out.WriteLine($"{c.Key} {c.Profile.Name}: {c.Season.Stage}, season to {c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason).Max(f => f.Date)}, last game {c.Season.Fixtures.Max(f => f.Date)}");
            Assert.True(c.Season.IsComplete, c.Profile.Name);
            Assert.Equal(count[c.Key], c.Season.Fixtures.Count(f => f.Stage == CompetitionSeason.RegularSeason));
        }
        Assert.Equal(0, post.Same);
        Assert.True(drawn.Beside <= 4, $"{drawn.Beside} beside");
        // Run 404 (H539): the LKL's 36 games put its playoffs in May, beside the EuroLeague's quarter-finals, which keep the
        // Final Four's pace and so may land the day after a domestic game already set (H455's rule). Seed 68: Zalgiris' LKL
        // quarter-final on May 5 beside the EuroLeague's on May 6, the fifth such pair (the other four are Spain, Turkey, France).
        // Run 468: the college March moving the shared stream gave seed 31 a sixth such pair (results decide who meets when).
        Assert.True(post.Beside <= 6, $"{post.Beside} beside in the playoffs");
        var elite = world.Competitions.First(c => c.Key == Competitions.Elite).Season;
        _out.WriteLine("eel-post " + string.Join(" ", elite.Fixtures.Where(f => f.SeriesId != null).OrderBy(f => f.SeriesId).ThenBy(f => f.Date).Select(f => $"{f.SeriesId}:{f.Date:MMdd}")));
        Assert.True(elite.Fixtures.Max(f => f.Date) <= new DateOnly(2027, 5, 24), "the Final Four keeps its weekend");
        Assert.Single(elite.Fixtures.Where(f => f.Stage == "Final Four semi-finals").Select(f => f.Date).Distinct());
    }

    /// <summary>H452: every NBA five against every other.</summary>
    [Fact]
    public void A_mismatch_is_the_exception()
    {
        var s = GameSession.NewGame(66, 1, null);
        var fives = s.League.Teams.Select(t => TacticSetups.StartingFive(t, s.Today)).ToList();
        int n = 0, mis = 0, edge = 0, better = 0, stars = 0, starsBeat = 0;
        foreach (var us in fives) foreach (var them in fives) if (us != them)
            for (int i = 0; i < 5; i++)
            {
                int g = TacticsViewModel.Grade(us[i], them[i]), gap = us[i].CurrentAbility - them[i].CurrentAbility;
                n++; if (g < -1) { mis++; if (gap >= 10) better++; }
                if (g >= 2) edge++;
                if (them[i].CurrentAbility >= 160 && gap <= -20) { stars++; if (g < -1) starsBeat++; }
            }
        _out.WriteLine($"{n} pairs: mismatch {(double)mis / n:P1}, edge {(double)edge / n:P1}; by a man 10+ better {better}; stars {starsBeat} of {stars}");
        Assert.Equal(0, better);
        Assert.InRange((double)mis / n, 0.08, 0.35);   // K88 (run 532): a man 15 better always wins his match-up, which took it from 22% to 31%
        Assert.True(starsBeat > stars * 0.75);
    }

    /// <summary>H438: a December showcase never repeats a game.</summary>
    [Fact]
    public void A_showcase_is_a_new_opponent()
    {
        int played = 0;
        foreach (ulong seed in new ulong[] { 31, 65, 77 })
        {
            var (_, world) = RealWorldData.NewWorld(seed, 2026, Array.Empty<string>());
            var sim = new GameSimulator();
            for (var d = new DateOnly(2026, 10, 15); d < new DateOnly(2026, 12, 24); d = d.AddDays(1)) world.PlayThrough(d, sim);
            var games = world.College!.Season.Games;
            foreach (var g in games.Where(g => g.Stage == "Showcase"))
            {
                played++;
                Assert.DoesNotContain(games, x => x != g && x.Date <= new DateOnly(2026, 12, 31) && (x.HomeId, x.AwayId) is var p && (p == (g.HomeId, g.AwayId) || p == (g.AwayId, g.HomeId)));
            }
        }
        Assert.True(played >= 30, $"{played}");
    }

    /// <summary>H464: third in a weak division, well short of the target, isn't a goal met; a January hire answers for his own games.</summary>
    [Fact]
    public void Progress_is_the_win_target()
    {
        var s = GameSession.NewGame(66, 1, null);
        var ctx = s.ContextOf(s.HumanTeam);
        Assert.True(ctx.DivisionFormat);
        var e = new Expectations { Goal = SeasonGoal.Develop, TargetWins = 25 };
        Assert.False(Board.Judge(e, ctx, SeasonGoal.PlayIn, 16, 66).GoalMet);
        Assert.True(Board.Judge(e, ctx, SeasonGoal.PlayIn, 25, 57).GoalMet);
        Assert.False(Board.Judge(e, ctx, SeasonGoal.PlayIn, 16, 66, midSeasonHire: true, own: (8, 35)).GoalMet);
        Assert.True(Board.Judge(e, ctx, SeasonGoal.PlayIn, 20, 62, midSeasonHire: true, own: (16, 27)).GoalMet);
        Assert.True(Board.Judge(e, ctx, SeasonGoal.Develop, 12, 70, midSeasonHire: true, own: (1, 9)).GoalMet);   // too few to judge
    }

    /// <summary>H422: nobody is "at" a neutral floor.</summary>
    [Fact]
    public void A_neutral_game_reads_vs()
    {
        var s = GameSession.NewGame(66, 1, null);
        var g = s.MyGames().First(x => !x.Home);
        Assert.Equal("at", g.At);
        var (_, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var c = GameSession.NewGame(31, world.College!.Programs.First(t => t.City == "Duke").Id, null);
        Assert.All(c.MyGames().Where(x => x.Neutral), x => Assert.Equal("vs", x.At));
        Assert.Contains(c.MyGames(), x => x.Neutral);
        Assert.Equal("vs", new MyGame(new DateOnly(2026, 12, 19), g.Opponent, false, "x", "y", null, null, null) { Neutral = true }.At);
    }

    /// <summary>H460: the assistant's switch tells two Williamses apart.</summary>
    [Fact]
    public void Shared_surnames_get_an_initial()
    {
        var s = GameSession.NewGame(66, 1, null);
        var okc = s.League.Teams.First(t => t.Abbreviation == "OKC");
        var w = okc.Roster.Where(p => p.LastName == "Williams").ToList();
        _out.WriteLine(string.Join(", ", w.Select(p => $"{p.Name} = {Lineups.Label(p, okc.Roster)}")));
        Assert.True(w.Count >= 2);
        Assert.Equal(w.Count, w.Select(p => Lineups.Label(p, okc.Roster)).Distinct().Count());
        var o = okc.Roster.Except(w).Take(2).ToList();
        var call = new SwitchCall(o[0], w[0], w[1], o[1], 3, 10, 15, false);
        Assert.Contains(call.Nm(w[0]), call.Text); Assert.Contains(call.Nm(w[1]), call.Text); Assert.NotEqual(call.Nm(w[0]), call.Nm(w[1]));
    }
}
