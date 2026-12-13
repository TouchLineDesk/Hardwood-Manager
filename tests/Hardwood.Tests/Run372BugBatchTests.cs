using Avalonia.Headless.XUnit;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 372: the second bug-fix batch (awards, the Hall of Fame, talks, staff pay, prices, the board, EuroLeague nights).</summary>
[Collection(SharedUiState.Name)]
public class Run372BugBatchTests
{
    private readonly ITestOutputHelper _out;
    public Run372BugBatchTests(ITestOutputHelper o) => _out = o;

    private static GameSession Club(string name, ulong seed = 31)
    {
        var (_, world) = RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(seed, world.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName.Contains(name)).Id, null);
    }

    [Fact]
    public void Real_veterans_bring_their_honours_and_their_clubs()
    {
        var s = GameSession.NewGame(372, 1, null);
        CareerTotals Of(string n) => s.League.Careers[s.League.AllActivePlayers.Concat(s.League.FreeAgents).First(p => p.Name == n).Id];
        string Home(string n) => s.FindTeam(Of(n).GamesByTeam.MaxBy(x => x.Value).Key)!.Abbreviation;
        Assert.Equal("CLE", Home("LeBron James")); Assert.Equal("GSW", Home("Stephen Curry"));
        foreach (var n in new[] { "Kawhi Leonard", "Klay Thompson", "Draymond Green", "Damian Lillard", "Anthony Davis", "Jimmy Butler", "Al Horford", "Jrue Holiday", "Andre Drummond", "Josh Hart" })
            if (s.League.AllActivePlayers.Concat(s.League.FreeAgents).Any(p => p.Name == n)) _out.WriteLine($"{n}: {Of(n).HallScore:0.0} {Home(n)}");
        Assert.True(Of("Kawhi Leonard").HallScore >= Offseason.HallLine);
        Assert.True(Of("Josh Hart").HallScore < Offseason.HallLine);
        Assert.All(RealCareers.Honours.Keys, n => Assert.True(RealCareers.Players.ContainsKey(n), n));
        Assert.All(RealCareers.Honours, h => Assert.All(h.Value.Clubs.Keys, a => Assert.Contains(RealWorldData.Teams, t => t.Abbr == a)));
        var lebron = s.League.AllActivePlayers.First(p => p.Name == "LeBron James");
        Assert.Contains("4 titles, 22 All-Star selections", GameSession.HallOfFameLine(lebron, Of("LeBron James")));
        Assert.DoesNotContain("seasons played here", GameSession.HallOfFameLine(lebron, Of("LeBron James")));
    }

    [Fact]
    public void Defenders_lead_the_defensive_vote()
    {
        var s = GameSession.NewGame(68, 1, null);
        while (s.Phase is SessionPhase.Preseason or SessionPhase.RegularSeason && s.Today < new DateOnly(2027, 2, 10)) s.AdvanceDay();
        var race = new AwardsEngine(s.League, s.Standings, s.Stats, new Hardwood.Core.Rng(5)).Race(2026);
        foreach (var v in race.DpoyVoting) _out.WriteLine($"{v.Name} {v.Share:P0} {v.StatLine}");
        // The real stars' defence ratings follow their overall ability, so he still gets votes (the ratings are Danny's call).
        Assert.DoesNotContain(race.DpoyVoting.Take(2), v => v.Name == "Nikola Jokić");
        Assert.Contains(" blk, ", race.DpoyVoting[0].StatLine);
        Assert.Contains(" pts, ", race.MvpVoting[0].StatLine);
    }

    [Fact]
    public void Praise_before_the_season_never_admits_bad_form()
    {
        var s = GameSession.NewGame(372, 1, null);
        var said = s.HumanTeam.Roster.Select(p => s.Talk(p, TalkTopic.Praise)).ToList();
        Assert.All(said, r => { Assert.True(r.Positive); Assert.DoesNotContain("haven't been playing", r.Reply); });
        Assert.True(said.Select(r => r.Reply.Split('"')[1]).Distinct().Count() >= 2);
        var p0 = s.HumanTeam.Roster[0];
        var champ = Talks.Hold(p0, s.HumanTeam, TalkTopic.Praise, s.Today.AddDays(30), 0.5, null, s.League.Finance, new(), new Hardwood.Core.Rng(1), lastSeason: "the title");
        Assert.Equal(4, champ.MoraleChange);
        var march = Talks.Hold(p0, s.HumanTeam, TalkTopic.Praise, s.Today.AddDays(150), 0.5, null, s.League.Finance, new(), new Hardwood.Core.Rng(1), lastSeason: "the title", early: false);
        Assert.Contains("get out there", march.Reply);
    }

    [Fact]
    public void A_staff_renewal_never_compounds()
    {
        var s = GameSession.NewGame(372, 1, null);
        var st = s.HumanTeam.Staff.First();
        var wages = new List<long>();
        for (int i = 0; i < 6; i++) { st.ContractYears = 1; var a = s.StaffRenewal(st); Assert.True(a.Willing); s.ExtendStaff(st); wages.Add(a.Wage); }
        Assert.Single(wages.Distinct());
        st.Salary = 12_800_000; st.ContractYears = 1;
        Assert.Equal(wages[0], s.StaffRenewal(st).Wage);
    }

    [Fact]
    public void Ticket_prices_cannot_pump_the_wage_budget()
    {
        var s = GameSession.NewGame(372, 1, null);
        var m = s.HumanTeam.Money;
        var dear = new BusinessPlan { Tickets = 2, Food = 1, Parking = 1 }; var cheap = new BusinessPlan { Tickets = -1, Food = -1, Parking = -1, FanDays = 4 };
        m.FanBase = 90; m.Balance = 50_000_000;
        long payroll = ContractMarket.Payroll(s.HumanTeam);
        // Wages within the opening budget: a cut stops at the payroll, and coming back lands where it started.
        m.WageBudget = payroll + 2_000_000; long start = m.WageBudget;
        for (int i = 0; i < 4; i++) { s.SetBusiness(dear); Assert.True(m.WageBudget > start); s.SetBusiness(cheap); Assert.Equal(payroll, m.WageBudget); }
        s.SetBusiness(new BusinessPlan()); Assert.Equal(start, m.WageBudget);
        // Wages signed on the dear prices' money keep them.
        s.SetBusiness(dear); long top = m.WageBudget;
        var p = s.HumanTeam.Roster.First(x => x.Contract != null);
        p.Contract!.Salary += top - payroll;
        Assert.StartsWith("The owner says no", s.SetBusiness(cheap));
        Assert.Equal(top, m.WageBudget); Assert.True(s.MyPlan.Same(dear)); Assert.True(s.MyNextPlan.Same(dear));
        s.SetBusiness(dear); Assert.Equal(top, m.WageBudget);
        // What the start was is kept in the save.
        var copy = Hardwood.Core.Persistence.SaveFile.FromJson<ClubFinance>(Hardwood.Core.Persistence.SaveFile.ToJson(m))!;
        Assert.Equal(m.Business.StartBudget, copy.Business.StartBudget); Assert.Equal(top, copy.Business.SetBudget);
    }

    [Fact]
    public void A_trusted_coach_is_warned_before_he_is_sacked_and_a_final_counts()
    {
        (string Body, bool Sacked, double Conf) Review(double start, ContinentalRun? run = null, int warned = 0)
        {
            var s = Club("Barcelona");
            var job = s.Job; job.Confidence = 12; job.SeasonStartConfidence = start; job.SeasonStartSeason = 2026; job.HiredSeason = 2020; job.WarnedSeason = warned; job.WarningLevel = 2;   // H563: warned in season
            job.Current = new Expectations { Season = 2026, Goal = SeasonGoal.Title, TargetWins = 26 };
            var (_, body, sacked) = Board.SeasonReview(job, s.Coach, s.ContextOf(s.HumanTeam), s.HumanTeam, SeasonGoal.Develop, 9, 25, s.MyStats, s.Today, 2026, continentalRun: run);
            _out.WriteLine($"{start} {sacked} {job.Confidence}: {body}\n");
            return (body, sacked, job.Confidence);
        }
        Assert.True(Review(60).Sacked);
        var kept = Review(100);
        Assert.False(kept.Sacked); Assert.Contains("final warning", kept.Body);
        Assert.True(Review(100, warned: 2025).Sacked);
        var run = Review(60, new("EuroLeague", "EuroLeague: 29-9, 2nd of 20; lost the final.", true));
        Assert.False(run.Sacked); Assert.Contains("lost the final", run.Body); Assert.DoesNotContain("final warning", run.Body); Assert.Equal(Board.DeepRunFloor, run.Conf);
        Assert.True(Review(60, new("EuroLeague", "EuroLeague: 10-28, 18th of 20; missed the playoffs.", false)).Sacked);
    }

    /// <summary>A season abroad: EuroLeague nights read the EuroLeague's table, and each playoff series ends in one message.</summary>
    [AvaloniaFact]
    public void A_season_in_Europe_tells_its_nights_and_its_series()
    {
        var s = Club("Crvena zvezda", 9);
        var rival = s.World.Clubs.First(t => t.FullName == "Partizan");
        Assert.Equal(RivalryRules.ToldFrom, s.RivalryWith(rival)!.Level);
        Assert.Null(s.RivalryWith(s.World.Clubs.First(t => t.FullName == "Alba Berlin")));
        bool seen = false; int later = 0;
        for (int i = 0; i < 300 && s.Phase != SessionPhase.Offseason; i++)
        {
            if (s.World.GameOn(s.HumanTeam.Id, s.Today) is { comp.Profile.Kind: CompetitionKind.Continental } g && (!seen || later < 1 && s.Today.Month == 1))
            {
                var opp = s.World.TeamById(g.fixture.HomeId == s.HumanTeam.Id ? g.fixture.AwayId : g.fixture.HomeId)!;
                var row = g.comp.Season.Table().First(r => r.TeamId == s.HumanTeam.Id);
                var show = s.BuildStudioShow(g.fixture.HomeId == s.HumanTeam.Id ? s.HumanTeam : opp, g.fixture.HomeId == s.HumanTeam.Id ? opp : s.HumanTeam);
                Assert.Equal($"{row.Wins}-{row.Losses}", g.fixture.HomeId == s.HumanTeam.Id ? show.HomeRecord : show.AwayRecord);
                Assert.DoesNotContain(show.ImpactLines, l => l.Text.Contains(s.HumanLeagueName));
                var vm = new MainViewModel(); vm.AttachSession(s);
                var pre = new PreGameViewModel(vm); pre.Refresh();
                _out.WriteLine($"{s.Today} {pre.CompName} | {pre.CompSub} | {pre.RoundMark} | {pre.UsRecord}");
                Assert.Matches(@"^Game \d+ of \d\d", pre.CompSub);
                if (seen) { later++; Assert.StartsWith(g.comp.Profile.Name.ToUpperInvariant(), pre.RoundMark); } else Assert.Equal("", pre.RoundMark);
                seen = true;
            }
            s.AdvanceDay();
        }
        Assert.True(seen && later == 1);
        var mine = s.World.Competitions.SelectMany(c => c.Season.Series.Where(x => x.Complete && (x.HighId == s.HumanTeam.Id || x.LowId == s.HumanTeam.Id)).Select(x => (c, x))).ToList();
        var told = s.Inbox.Where(m => m.Category == "Game" && m.Body.Contains("Box scores") && mine.Any(x => m.Title.StartsWith($"{x.c.Profile.Name} · {x.x.Round}: "))).ToList();
        foreach (var m in told) _out.WriteLine($"{m.Date} {m.Title}\n{m.Body}\n");
        foreach (var m in s.Inbox.Where(m => GameSession.IsResultsTitle(m.Title) && m.Date >= new DateOnly(2027, 4, 1))) _out.WriteLine($"{m.Date} {m.Title}");
        _out.WriteLine(s.ContinentalSeason(s.HumanTeam.Id)?.Line);
        Assert.NotEmpty(mine);
        Assert.Equal(mine.Count, told.Count);
        Assert.All(s.Inbox.Where(m => GameSession.IsResultsTitle(m.Title) && s.Phase != SessionPhase.Offseason), m => Assert.Equal(DayOfWeek.Monday, m.Date.DayOfWeek));
        Assert.Contains(s.Inbox, m => m.Title == "Season review" || m.Title == "You have been sacked");
        Assert.Contains("EuroLeague: ", s.Inbox.First(m => m.Title is "Season review" or "You have been sacked").Body);
    }

    [AvaloniaFact]
    public void One_question_can_go_to_the_assistant()
    {
        var s = GameSession.NewGame(372, 1, null);
        for (int i = 0; i < 120 && s.WaitingQuestions().Count == 0; i++) s.AdvanceDay();
        var q = s.WaitingQuestions()[0];
        var msg = s.Inbox.First(m => m.Id == q.MessageId);
        Assert.DoesNotContain("If you haven't by", msg.Body); Assert.Contains("let your assistant", msg.Body);
        var vm = new MainViewModel(); vm.AttachSession(s);
        var inbox = new InboxViewModel(vm); inbox.Refresh();
        inbox.Items.First(x => x.Message.Id == msg.Id).AssistantCommand!.Execute(null);
        Assert.False(q.Open); Assert.DoesNotContain(s.WaitingQuestions(), d => d.Id == q.Id);
        _out.WriteLine(q.Outcome);
    }

    /// <summary>H484: qualified for the summer's World Cup, so the road leads there, not to November's window.</summary>
    [AvaloniaFact]
    public void The_road_leads_to_the_world_cup_before_the_next_window()
    {
        var (league, _) = RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, league.Teams.First(t => t.Abbreviation == "SAS").Id, null);
        while (s.Today < new DateOnly(2027, 4, 1)) s.AdvanceDay();
        s.NationalJobState.Offers.Clear();
        s.NationalJobState.Offers.Add(new Hardwood.Core.International.NationalOffer("FRA", "France", 1, s.Today, s.Today.AddDays(14)));
        Assert.True(s.AcceptNationalOffer("FRA"));
        var vm = new MainViewModel(); vm.AttachSession(s);
        var page = new InternationalViewModel(vm); page.Refresh();
        _out.WriteLine($"{page.RoadTitle}: {string.Join(" | ", page.Road)}");
        Assert.Equal("Road to the 2027 World Cup", page.RoadTitle);
    }
}
