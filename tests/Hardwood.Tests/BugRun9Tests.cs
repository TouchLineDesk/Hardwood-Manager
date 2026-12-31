using Avalonia.Headless.XUnit;
using Hardwood.Core.Jobs;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Bug run B9: the Board's goal bar for a coach hired in mid-season (H631), its line while it is worried (H1060) and third place in
/// the top bar (H1061). H1058 is in <see cref="BugRun7Tests"/>, H1059 in
/// <see cref="Run339RelegationTests"/>.</summary>
[Collection(SharedUiState.Name)]
public class BugRun9Tests
{
    [AvaloniaFact]
    public void The_goal_bar_says_whose_wins_it_counts()
    {
        var (league, _) = RealWorldData.NewWorld(109);
        var s = GameSession.NewGame(109, league.Teams[3].Id, savePath: null);
        void Play(int days) { for (int i = 0; i < days; i++) { foreach (var d in s.OpenDecisions.ToList()) if (d.Options.Count > 0) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); } }
        BoardViewModel Board() { var vm = new MainViewModel(); vm.AttachSession(s); var b = new BoardViewModel(vm); b.Refresh(); return b; }
        Play(40);
        Assert.DoesNotContain(Board().GoalKeys, k => k.Text.Contains("yours"));   // your own from the first day: nothing to tell apart

        // A club abroad whose last coach had won some games.
        var club = s.World.Competitions.First(c => c.Key == "esp").Clubs.First(t => s.RecordOf(t).Wins >= 2);
        int before = s.RecordOf(club).Wins;
        s.Job.Vacancies.Add(new Vacancy { TeamId = club.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today });
        s.AcceptOffer(club.Id);
        Assert.Same(club, s.HumanTeam);
        Assert.Contains(Board().GoalKeys, k => k.Text == $"{before} wins so far, 0 yours");
        Play(21);
        var (won, _, own) = s.MyJudgedRecord;
        Assert.True(own);
        Assert.Equal(before + won, s.MyRecord.Wins);
        Assert.Contains(Board().GoalKeys, k => k.Text == $"{before + won} wins so far, {won} yours");

        // H1063: the league's champions, in a letter that called the club's whole season yours.
        var spain = s.HumanLeague!; var (w, l, _) = s.MyJudgedRecord;
        string letter = s.LeagueChampionBody(spain, spain.Clubs.First(t => t != club));
        Assert.Contains($"{club.FullName}: {s.MyRecord.Wins}-{s.MyRecord.Losses} ({w}-{l} under you), ", letter);
        Assert.DoesNotContain("Your season: ", letter);
        s.Job.HiredOn = new(2026, 10, 1); s.Job.HiredWins = s.Job.HiredLosses = null; s.Job.HiredSeason = 2025;   // his from the start
        Assert.Contains($"Your season: {s.MyRecord.Wins}-{s.MyRecord.Losses}, ", s.LeagueChampionBody(spain, spain.Clubs.First(t => t != club)));
    }

    /// <summary>A tier 4 club that loses every game: the Board asks for wins while its confidence is still high (H1060).</summary>
    [AvaloniaFact]
    public void A_board_that_is_worried_asks_for_wins()
    {
        var (_, world) = RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, world[UsaPyramid.Tier4].Clubs[5].Id, savePath: null);
        int me = s.HumanTeam.Id;
        foreach (var f in s.HumanLeague!.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == me || f.AwayId == me)).OrderBy(f => f.Date).Take(8))
            (f.HomePts, f.AwayPts) = f.HomeId == me ? (80, 90) : (90, 80);
        s.Job.Confidence = 75;
        Assert.Equal((0, 8), (s.MyRecord.Wins, s.MyRecord.Losses));
        var vm = new MainViewModel(); vm.AttachSession(s); var b = new BoardViewModel(vm); b.Refresh();
        Assert.Contains("well short of the target", b.BoardLine);
        Assert.EndsWith("The board needs wins from you.", b.BoardLine);
    }

    [Theory]
    [InlineData("ABA · THIRD-PLACE FINAL · GAME 2 · BOS LEAD 1-0", 1, 0, 2, true, "ABA · THIRD-PLACE FINAL · GAME 2 · BOS WIN 2-0")]
    [InlineData("NBA PLAYOFFS · WEST FINALS · GAME 6 · LAL LEAD 3-2", 2, 3, 4, true, "NBA PLAYOFFS · WEST FINALS · GAME 6 · SERIES 3-3")]
    [InlineData("NBA PLAYOFFS · WEST FINALS · GAME 7 · SERIES 3-3", 3, 3, 4, false, "NBA PLAYOFFS · WEST FINALS · GAME 7 · LAL WIN 4-3")]
    [InlineData("NBA FINALS · GAME 1", 0, 0, 4, false, "NBA FINALS · GAME 1 · LAL LEAD 1-0")]
    public void The_bug_has_the_series_as_the_final_leaves_it(string slot, int home, int away, int need, bool homeWon, string after)
    {
        var (league, _) = RealWorldData.NewWorld(1);
        Hardwood.Core.Model.Team T(string a) => league.Teams.First(t => t.Abbreviation == a);
        Assert.Equal(after, GameSession.SlotAfter(slot, new GameSession.SeriesAtTip("x", home, away, need, false), T("BOS"), T("LAL"), homeWon));   // K82
    }

    /// <summary>H1061: the top bar of a lower tier's third-place winners said "your season is over" for a month.</summary>
    [AvaloniaFact]
    public void Third_place_won_is_said_the_next_morning()
    {
        var (_, world) = RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, world[UsaPyramid.Tier3].Clubs[5].Id, savePath: null);
        var cs = s.HumanLeague!.Season; int me = s.HumanTeam.Id, other = s.HumanLeague.Clubs.First(t => t.Id != me).Id;
        foreach (var f in cs.Fixtures) (f.HomePts, f.AwayPts) = (90, 80);
        cs.Stage = "Conference semi-finals";
        cs.Series.Add(new SeriesState { Id = 1, Round = Postseason.ThirdFinal, HighId = other, LowId = me, BestOf = 3, LowWins = 2 });
        Assert.True(s.HumanSeasonOver);
        Assert.Equal("third-place winners", MainViewModel.SeasonOverText(s));
        cs.Series[^1].LowWins = 1; cs.Series[^1].HighWins = 2;
        Assert.Equal("out in the third-place final", MainViewModel.SeasonOverText(s));
    }
}
