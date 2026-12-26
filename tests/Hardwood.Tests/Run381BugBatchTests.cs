using System.Reflection;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 381: the sixth bug-fix batch (H307 job notices, H309 counters over budget, H310 full-roster chips,
/// H264 and H292 a Home outside the NBA, H296 the season Welcome abroad, H510 positionless All-League teams,
/// H471 the bonus at a break).</summary>
[Collection(SharedUiState.Name)]
public class Run381BugBatchTests
{
    private readonly ITestOutputHelper _out;
    public Run381BugBatchTests(ITestOutputHelper o) => _out = o;

    private static GameSession Abroad()
    {
        var (_, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(31, world.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName.Contains("Barcelona")).Id, null);
    }

    private static GameSession College()
    {
        var (_, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(31, world.College!.Programs.First(t => t.City == "Duke").Id, null);
    }

    private static void Approaches(GameSession s, bool overachieved) =>
        typeof(GameSession).GetMethod("CareerApproaches", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(s, new object[] { overachieved });

    /// <summary>H307: the summer's "bigger jobs are open" message names only clubs that would really look at you.</summary>
    [Fact]
    public void The_jobs_message_names_only_real_chances()
    {
        var s = GameSession.NewGame(381, 1, null);
        var others = s.League.Teams.Where(t => t != s.HumanTeam).Take(3).ToList();
        foreach (var t in others) s.Job.Vacancies.Add(new Vacancy { TeamId = t.Id, Opened = s.Today, WhileEmployed = true });

        s.Coach.Reputation = 0;   // a few percent at any NBA club
        Assert.All(others, t => Assert.True(s.HireChanceFor(t) < GameSession.JobNoticeFloor, $"{t.FullName} {s.HireChanceFor(t):P1}"));
        int before = s.Inbox.Count;
        Approaches(s, overachieved: false);
        Assert.DoesNotContain(s.Inbox.Take(s.Inbox.Count - before), m => m.Title.Contains("job"));

        s.Coach.Reputation = 100; // now they'd look
        before = s.Inbox.Count;
        Approaches(s, overachieved: false);
        var posted = s.Inbox.Take(s.Inbox.Count - before).Where(m => m.Title.Contains("job", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.NotEmpty(posted);
        Assert.Contains(others, t => posted.Any(m => m.Body.Contains(t.FullName)));
    }

    /// <summary>H309: a counter above the money left for fees says the owner won't fund it.</summary>
    [Fact]
    public void A_counter_above_the_fee_budget_says_the_owner_wont_fund_it()
    {
        var s = GameSession.NewGame(381, 1, null);
        while (s.Today < new DateOnly(2027, 1, 2)) s.AdvanceDay();
        Assert.True(s.WindowOpen);
        s.HumanTeam.Money.WageBudget += 80_000_000;
        int seen = 0;
        foreach (var (p, club) in s.Market().Where(x => s.WontCome(x.player) == null).OrderByDescending(x => x.player.CurrentAbility).Take(60).ToList())
        {
            long ask = s.AskingPrice(p);
            if (ask < 2_000_000) continue;
            // Money for a bid at 80% of his price, not for the price itself.
            s.HumanTeam.Money.TransferBudget = (long)(ask * 0.8);
            s.MyBids.Clear();
            var reply = s.Bid(p, (long)(ask * 0.8));
            if (reply.Answer != BidAnswer.Countered) continue;
            seen++;
            if (reply.Fee > s.TransferBudgetLeft(p)) { Assert.Contains("the owner won't fund it", reply.Text); Assert.Equal("More than you can fund", s.MyBids[0].Reaction); }
            else Assert.DoesNotContain("won't fund", reply.Text);
            if (seen >= 3) break;
        }
        _out.WriteLine($"{seen} counters read");
        Assert.True(seen > 0);
    }

    /// <summary>H264, H292: the NBA's "On this day" and March Madness stay off a college program's and a club abroad's Home.</summary>
    [AvaloniaFact]
    public void Home_outside_the_NBA_skips_NBA_history_and_the_bracket()
    {
        foreach (var (s, nba) in new[] { (GameSession.NewGame(381, 1, null), true), (Abroad(), false), (College(), false) })
        {
            var then = s.Today.AddYears(-1);
            s.League.Records.Milestones.Add(new Milestone { Date = then, Season = then.Year, PlayerId = 1, PlayerName = "Test Player", Team = "TST", Stat = "points", Threshold = 20000 });
            var vm = new MainViewModel(); vm.AttachSession(s);
            var w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show();
            try
            {
                vm.Navigate("Home"); Dispatcher.UIThread.RunJobs();
                var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
                Assert.Equal(nba, home.HasOnThisDay);
                if (!nba && !s.InCollege) Assert.Equal(0, s.MyLevel);
                if (s.MyLevel == 0) Assert.False(home.HasMadness);
            }
            finally { w.Close(); }
        }
    }

    /// <summary>H296: the season Welcome abroad names the club's own league's champions, never the NBA's.</summary>
    [Fact]
    public void The_season_welcome_abroad_names_its_own_champions()
    {
        var s = Abroad();
        var line = typeof(GameSession).GetMethod("ChampionsLine", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var league = s.HumanLeague!;
        league.History.Clear();
        Assert.Equal("", (string)line.Invoke(s, new object?[] { null })!);
        var club = league.Clubs.First(c => c != s.HumanTeam);
        league.History.Add(new ChampionRecord(2026, club.Id, s.HumanTeam.Id, club.FullName, s.HumanTeam.FullName));
        string said = (string)line.Invoke(s, new object?[] { null })!;
        Assert.Contains(league.Profile.Name, said);
        Assert.Contains(club.FullName, said);
        Assert.DoesNotContain(Hardwood.Core.Names.Brand.Top + " champions", said);
    }

    /// <summary>H669 (run 480): a tier-4 coach's season Welcome names his own league's champions, not the NBA's.</summary>
    [Fact]
    public void The_season_welcome_in_the_pyramid_names_its_own_champions()
    {
        var (_, world) = RealWorldData.NewWorld(77, 2026, GameSession.DefaultFullSim);
        var s = GameSession.NewGame(77, world.Competitions.First(c => c.Key == UsaPyramid.Tier4).Clubs[0].Id, null);
        Assert.Equal(4, s.MyLevel);
        var line = typeof(GameSession).GetMethod("ChampionsLine", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var league = s.HumanLeague!;
        league.History.Clear();
        Assert.Equal("", (string)line.Invoke(s, new object?[] { null })!);
        var club = league.Clubs.First(c => c != s.HumanTeam);
        league.History.Add(new ChampionRecord(2026, club.Id, s.HumanTeam.Id, club.FullName, s.HumanTeam.FullName));
        string said = (string)line.Invoke(s, new object?[] { null })!;
        Assert.Contains(league.Profile.Name, said);
        Assert.Contains(club.FullName, said);
        Assert.DoesNotContain(Hardwood.Core.Names.Brand.Top + " champions", said);
    }

    /// <summary>H510: the All-League teams are the 15 best in MVP order, five a team, with no position slots.</summary>
    [Fact]
    public void All_league_teams_follow_the_vote_not_positions()
    {
        var s = GameSession.NewGame(381, 1, null);
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
        var a = s.League.History.Last().Awards!;
        Assert.Equal(3, a.AllLeague.Count);
        Assert.All(a.AllLeague, t => Assert.Equal(5, t.Count));
        // Run 551: this asked for four of the MVP vote's top five on the first team, from when both used one score. Run 548 gave the
        // All-League teams their own (a scorer counts for more), so the MVP is on the first team and the rest of the top five make one of
        // the three, wherever they play.
        Assert.Contains(a.MvpVoting[0].PlayerId, a.AllLeague[0]);
        Assert.All(a.MvpVoting.Take(5), v => Assert.Contains(v.PlayerId, a.AllLeague.SelectMany(t => t)));
    }

    /// <summary>H471: at a break inside regulation nobody is "in the bonus" (team fouls reset for the next period).</summary>
    [AvaloniaFact]
    public void No_bonus_at_a_break()
    {
        var s = GameSession.NewGame(381, 1, null);
        var vm = new MainViewModel(); vm.AttachSession(s);
        while (!s.HumanPlaysToday) s.AdvanceDay();
        var (game, played) = s.BeginLiveDay();
        var live = new LiveGameViewModel(vm, game!, played) { PauseAtBreaks = false };
        bool sawBreak = false;
        while (!game!.Complete && game.Period <= 2)
        {
            if (!game.Step()) break;
            if (game.Clock <= 0 && game.Period < 4) { sawBreak = true; Assert.Equal("", live.HomeBonus); Assert.Equal("", live.AwayBonus); }
        }
        Assert.True(sawBreak);
    }
}
