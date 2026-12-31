using Avalonia.Media;
using Hardwood.Core.Guide;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 536 (polish): the finder's wages after the fee (H752), a relegated club's job (H763), hurt All-Stars (H754), the final
/// power rankings (H740), the summer's hold on Home (H742), a goal met by going up (H739), one conference table (H614).</summary>
[Collection(SharedUiState.Name)]
public class Run536PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run536PolishTests(ITestOutputHelper o) => _out = o;

    /// <summary>H752: no man the finder says you can pay has a red wages check on the desk it opens.</summary>
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Wages_fit_means_after_the_fee()
    {
        var (probe, _) = RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, probe.Teams.First(t => t.Abbreviation == "OKC").Id, savePath: null);
        int guard = 0;
        while (!(s.Today.Month == 1 && s.Today.Day >= 3) && guard++ < 200) s.AdvanceDay();
        if (!s.Contender) { var r = s.Standings[s.HumanTeam]; r.Wins += r.Losses; r.Losses = 0; r.PointsFor = r.PointsAgainst + 300; }
        Assert.True(s.Contender && s.ContenderFund > 0);
        var vm = new MainViewModel();
        vm.AttachSession(s);
        vm.Navigate("Transactions");
        var tx = Assert.IsType<TransactionsViewModel>(vm.CurrentPage);
        foreach (var c in tx.Conditions) c.On = false;
        tx.Refresh();
        var clubs = tx.Found.Where(r => r.Club != null).ToList();
        int before = clubs.Count(r => s.WageFit(r.Player).CanFit), yes = 0, no = 0;
        foreach (var row in clubs.OrderByDescending(r => r.Player.CurrentAbility).Take(150))
        {
            tx.PickTarget(row);
            Assert.Equal(row.OpeningBid / 1_000_000m, tx.BidFee);
            var wages = Assert.Single(tx.Desk!.Checks, c => c.Head.StartsWith("Wages"));
            Assert.True((wages.Tone > 0) == row.WagesFit, $"{row.Player.Name}: {row.WagesFit} | {wages.Head} | {wages.Text}");
            if (row.WagesFit) yes++; else no++;
        }
        _out.WriteLine($"{clubs.Count} men at clubs; the old rule passed {before}, the new {clubs.Count(r => r.WagesFit)}; best 150: {yes} yes, {no} no");
        Assert.True(yes > 0);
        Assert.True(clubs.Count(r => r.WagesFit) < before);
    }

    /// <summary>A G League career to its summer: the All-Star Game, the final rankings, the relegated clubs' jobs and the summer's cards.</summary>
    [Fact]
    public void A_season_below_the_NBA_tells_the_truth()
    {
        var (_, w) = RealWorldData.NewWorld(77);
        var s = GameSession.NewGame(77, w[UsaPyramid.Tier2].Clubs[3].Id, null);
        int guard = 0;
        while (s.Midseason == null && guard++ < 250) s.AdvanceDay();

        // H754: nobody hurt that day plays; each has a man called up from his conference.
        var a = s.Midseason!;
        var all = s.League.AllActivePlayers.ToDictionary(p => p.Id);
        _out.WriteLine($"All-Stars out: {string.Join(", ", a.AllStarsOut.Select(id => all[id].Name))}; MVP {all[a.AllStarMvpId!.Value].Name}");
        foreach (var side in new[] { a.AllStarsEast, a.AllStarsWest })
        {
            Assert.Equal(side.Take(12).Count(id => all[id].IsHurt(s.AllStarDate)), side.Count(a.AllStarsOut.Contains));
            Assert.Equal(12, side.Count(id => !a.AllStarsOut.Contains(id)));
            Assert.Equal(side.Count, side.Distinct().Count());
            Assert.All(side.Skip(12), id => Assert.False(all[id].IsHurt(s.AllStarDate)));
            var stand = AllStarShow.StandIns(a, side, s.AnyPlayer);
            Assert.Equal(side.Take(5).Count(a.AllStarsOut.Contains), stand.Count);
            Assert.All(stand.Values, p => Assert.DoesNotContain(p.Id, side.Take(5).Concat(a.AllStarsOut)));
        }
        // Run 595 (H986): only men hurt in the last week are picked and out, so some years nobody is; Run595AllStarTests sets one up.
        Assert.DoesNotContain(a.AllStarMvpId!.Value, a.AllStarsOut);
        Assert.DoesNotContain(a.AllStarCaptains, a.AllStarsOut.Contains);
        Assert.Empty(SaveFile.FromJson<SeasonAwards>("{\"Season\":2026,\"AllStarsEast\":[1,2]}")!.AllStarsOut);

        // H763: mid-season nobody is "going down" yet.
        Assert.DoesNotContain(s.League.Teams.Concat(w[UsaPyramid.Tier3].Clubs), s.GoesDown);
        while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();

        // H740: nobody stands above a club with three or more wins more.
        var board = PowerRankings.Build(s)!;
        Assert.True(board.Final);
        for (int i = 0; i < board.Rows.Count; i++)
            for (int j = i + 1; j < board.Rows.Count; j++)
                Assert.True(board.Rows[j].Wins - board.Rows[i].Wins <= PowerRankings.FinalSlack, $"{board.Rows[i].Team.FullName} {board.Rows[i].Wins} over {board.Rows[j].Team.FullName} {board.Rows[j].Wins}");
        Assert.Equal(s.World[UsaPyramid.Tier2].Clubs.Count, board.Rows.Select(r => r.Team).Distinct().Count());

        // H763: the NBA's relegated clubs are named, and are no step up from a club that will play in the same league.
        var down = s.League.Teams.Where(s.GoesDown).ToList();
        _out.WriteLine($"Going down: {string.Join(", ", down.Select(t => t.FullName + s.GoingDownNote(t)))}; us: {s.HumanTeam.FullName}, up {s.GoingUp()}, down {s.GoingDown()}");
        Assert.NotEmpty(down);
        Assert.All(down, t => Assert.Equal(", going down to the G League", s.GoingDownNote(t)));
        Assert.All(down, t => Assert.Equal(!s.GoingDown(), s.DropsToMyLevel(t)));
        Assert.All(down.Where(s.DropsToMyLevel), t => Assert.False(s.IsStepUp(t)));
        Assert.All(s.League.Teams.Except(down), t => Assert.Equal("", s.GoingDownNote(t)));
        Assert.Equal(s.GoingDown(), s.GoesDown(s.HumanTeam));
        // H739: for the pros, a result below the goal counts as met only by going up.
        var ctx = s.ContextOf(s.HumanTeam);
        foreach (var goal in new[] { SeasonGoal.Playoffs, SeasonGoal.Finals, SeasonGoal.Title })
            foreach (var got in Enum.GetValues<SeasonGoal>().Where(x => x < goal))
            {
                var e = new Expectations { Goal = goal, TargetWins = 20 };
                Assert.False(Board.Judge(e, ctx, got, 45, 5).GoalMet);
                Assert.True(Board.Judge(e, ctx, got, 45, 5, goingUp: true).GoalMet);
            }

        // H742: in the summer Home never says the roster is legal over a season that can't start.
        while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 750) s.AdvanceOffseason();
        void Check(string when)
        {
            var tasks = Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).ToList();
            bool held = s.SeasonStartHold() != null || s.SummerStopDue;
            _out.WriteLine($"{when}: held {held}: {string.Join(" / ", tasks.Select(t => t.Title + ": " + t.Detail))}");
            Assert.Equal(!held && s.HumanTeam.Roster.Count >= s.MyRosterMin, tasks.Any(t => t.Title.StartsWith("Finish the summer")));
            if (held) Assert.Contains(tasks, t => t.Title.StartsWith("Decide on") || t.Title.StartsWith("Sign ") || t.Title.StartsWith("Release "));
        }
        Check("free agency");
        foreach (var p in s.MyExpiring.ToList()) { s.HumanTeam.Roster.Remove(p); p.TeamId = null; p.Contract = null; s.League.FreeAgents.Add(p); }
        s.World.AwaitingDecision.Remove(s.HumanTeam.Id);
        Assert.Empty(s.MyExpiring);
        Check("nobody renewed");
        foreach (var p in s.League.FreeAgents.OrderByDescending(p => p.CurrentAbility).Take(20).ToList())
        {
            if (s.HumanTeam.Roster.Count >= s.NextSeasonRosterMin) break;
            s.League.FreeAgents.Remove(p); p.TeamId = s.HumanTeam.Id; p.Contract = new Contract { Years = 2, Salary = 100_000, StartSeason = s.League.Season + 1 };
            s.HumanTeam.Roster.Add(p);
        }
        Check("filled");
        Assert.Null(s.SeasonStartHold());
    }

    /// <summary>H739: the verdict stays "met", the words say why.</summary>
    [Fact]
    public void A_goal_met_only_by_going_up_is_told_apart()
    {
        var e = new Expectations { Goal = SeasonGoal.Title, Achieved = SeasonGoal.Finals, Met = true };
        Assert.True(Board.MetByGoingUp(e, false));
        Assert.False(Board.MetByGoingUp(e, true));   // college meets a goal by its seed as well
        e.Achieved = SeasonGoal.Title;
        Assert.False(Board.MetByGoingUp(e, false));
        e.Achieved = SeasonGoal.Finals; e.Met = false;
        Assert.False(Board.MetByGoingUp(e, false));
    }

    /// <summary>H614: a college conference has one table, and it doesn't move once its tournament is drawn.</summary>
    [Fact]
    public void The_conference_table_stands_all_March()
    {
        var (_, world) = RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, world.College!.Programs.First(p => p.FullName.StartsWith("Virginia Tech")).Id, null);
        var c = s.World.College!;
        int guard = 0;
        while (c.Season.ConferenceOrder.Count == 0 && guard++ < 250) s.AdvanceDay();
        var then = c.Season.ConferenceOrder.ToDictionary(x => x.Key, x => x.Value.ToList());
        int place = s.MyRank;
        Assert.Equal(place, s.MyConferencePlace());
        while (c.Season.ChampionId == null && guard++ < 300)
        {
            Assert.Equal(place, s.MyRank);
            s.AdvanceDay();
        }
        foreach (var (key, order) in then)
        {
            Assert.Equal(order, c.ConferenceTable(key).Select(r => r.TeamId));
            Assert.Equal(order, s.CollegeTable(key).All().Select(r => r.Team.Id));
        }
        // By rating alone, today's tie-breaks would differ somewhere: the case the finding saw.
        var saved = c.Season.ConferenceOrder.ToList(); c.Season.ConferenceOrder.Clear();
        int moved = then.Count(x => !c.ConferenceTable(x.Key).Select(r => r.TeamId).SequenceEqual(x.Value));
        foreach (var x in saved) c.Season.ConferenceOrder[x.Key] = x.Value;
        _out.WriteLine($"{s.HumanTeam.FullName} {place}; {moved} of {then.Count} conferences would have moved by April");
        Assert.True(moved > 0);
        var picks = s.MyColumnPicks;
        Assert.NotEmpty(picks);
        Assert.All(picks, p => Assert.Equal(place, p.FinishOf(s.HumanTeam.Id)));
    }

    /// <summary>K82's card: a title's own message becomes a gold card on Home; other clubs' titles and other messages don't.</summary>
    [Fact]
    public void A_title_is_a_proud_moment()
    {
        var (l, _) = RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, l.Teams.First(t => t.Abbreviation == "OKC").Id, null);
        s.AdvanceDay();
        s.Post("Detroit Pistons are champions", "Detroit Pistons defeated Oklahoma City Thunder in the Finals.", "League");
        s.Post("NBA Cup · Quarter-final: won 101-99 against Dallas Mavericks", "You're through to the next round.", "Game");
        Assert.Empty(s.ProudMoments());
        s.Post($"{s.HumanTeam.FullName} are champions", $"{s.HumanTeam.FullName} defeated Detroit Pistons in the Finals. Congratulations: a title for your franchise.", "League");
        s.Post("EuroLeague · Final: won 79-75 against Zalgiris", "You are the EuroLeague champions.\n\nW 79-75", "Game");
        var cards = ProudCard.Of(s, _ => { });
        Assert.Equal(new[] { "We win the EuroLeague", "We win the NBA title" }, cards.Select(c => c.Title));
        Assert.All(cards, c => Assert.Equal("Trophy", c.Icon));
        Assert.Equal("EuroLeague · Final: won 79-75 against Zalgiris", cards[0].Sub);
    }

    /// <summary>H746: a placeholder is never printed as the place a tournament was played.</summary>
    [Fact]
    public void An_unknown_host_is_left_out()
    {
        Assert.Equal(" in Qatar", Hardwood.Core.International.FibaCalendar.HostText("Qatar", " in "));
        Assert.Equal("", Hardwood.Core.International.FibaCalendar.HostText(Hardwood.Core.International.FibaCalendar.NoHost, " in "));
    }

    /// <summary>H763, the reported case: the coach of a relegated NBA club isn't sold another relegated club as a bigger job.</summary>
    [Fact]
    public void A_relegated_club_is_no_step_up_from_another()
    {
        var (l, _) = RealWorldData.NewWorld(105);
        var s = GameSession.NewGame(105, l.Teams.First(t => t.Abbreviation == "SAC").Id, null);
        foreach (var p in s.HumanTeam.Roster) { foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = Math.Max(1, p.Attributes[a] - 6); p.CurrentAbility -= 50; }
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && s.Employed && guard++ < 700)
        {
            s.Job.Confidence = 90;   // he has to last until the summer
            s.AdvanceDay();
        }
        var down = s.League.Teams.Where(s.GoesDown).ToList();
        _out.WriteLine($"{s.HumanTeam.FullName} {s.MyRecord.Wins}-{s.MyRecord.Losses}, employed {s.Employed}; down: {string.Join(", ", down.Select(t => t.FullName))}");
        Assert.True(s.Employed && s.GoingDown() && down.Count > 1);
        foreach (var t in down.Where(t => t != s.HumanTeam)) { Assert.True(s.DropsToMyLevel(t)); Assert.False(s.IsStepUp(t)); }
        foreach (var m in s.Inbox.Where(m => m.Title.Contains("job") && m.Title.Contains("open") && m.Date >= s.Today.AddDays(-10)))
            foreach (var t in down) Assert.DoesNotContain("• " + t.FullName, m.Body);
    }

    /// <summary>H757: the small print on the player-of-the-game card reads on every NBA club's colour.</summary>
    [Fact]
    public void The_card_print_reads_on_every_clubs_colour()
    {
        var (l, _) = RealWorldData.NewWorld(2026);
        foreach (var t in l.Teams)
        {
            var (fill, _, accent, _) = GameNightViewModel.Colours(t);
            double gap = Math.Abs(GameNightViewModel.Luma(((SolidColorBrush)accent).Color) - GameNightViewModel.Luma(((SolidColorBrush)fill).Color));
            Assert.True(gap >= 0.28, $"{t.FullName}: {gap:0.00}");
        }
    }
}
