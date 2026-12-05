using Hardwood.Core.Jobs;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Avalonia.Headless.XUnit;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 336 (polish), K70's Board half: once the season is reviewed, the Board's season line is the review's verdict (a
/// champion a few wins short of its target read "missed by 4"), and there's no pace or "Heading toward" (the weekly drift
/// runs in the regular season only).
/// </summary>
[Collection(SharedUiState.Name)]
public class Run336BoardReviewTests
{
    private readonly ITestOutputHelper _out;
    public Run336BoardReviewTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void A_reviewed_goal_is_met_by_what_was_achieved()
    {
        var ctx = LeagueContext.Nabl(Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026).League);
        var e = new Expectations { Goal = SeasonGoal.Playoffs, TargetWins = 51 };
        Assert.Null(Board.GoalMet(e, ctx));
        e.Achieved = SeasonGoal.Title; e.Wins = 47;
        Assert.True(Board.GoalMet(e, ctx));
        e.Achieved = SeasonGoal.Develop;
        Assert.False(Board.GoalMet(e, ctx));
        e.Survive = true;
        Assert.Null(Board.GoalMet(e, ctx));
        // The review's own verdict wins (going up beats a missed goal; a relegation is never met).
        e.Survive = false; e.Met = true;
        Assert.True(Board.GoalMet(e, ctx));
        e.Achieved = SeasonGoal.Title; e.Met = false;
        Assert.False(Board.GoalMet(e, ctx));
        // Unset, it isn't written to the save.
        e.Met = null;
        Assert.DoesNotContain("\"Met\"", Hardwood.Core.Persistence.SaveFile.ToJson(e));
        e.Met = true;
        Assert.Contains("\"Met\"", Hardwood.Core.Persistence.SaveFile.ToJson(e));
    }

    [AvaloniaFact]
    public void After_the_review_the_board_shows_the_verdict_and_no_pace()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run336-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "SAS");
            start.NewGame();
            var s = vm.Session!;
            int guard = 0;
            while (s.MyBoardRecord.Games < 8 && guard++ < 200) s.AdvanceDay();
            vm.AfterTick();
            vm.Navigate("Board");
            var board = (BoardViewModel)vm.CurrentPage!;
            _out.WriteLine($"In season: {board.Pace} | {board.ConfidenceHeading}");
            Assert.StartsWith("Heading toward", board.ConfidenceHeading);
            Assert.NotEmpty(board.ConfidenceDrivers);

            // The review (as on the season's last day): the title won, short of the win target.
            var e = s.Job.Current!;
            var rec = s.MyBoardRecord;
            e.TargetWins = rec.Wins + 4;
            e.Achieved = SeasonGoal.Title; e.Wins = rec.Wins; e.Met = true;
            board.Refresh();
            _out.WriteLine($"Reviewed: {board.Pace} | {board.ConfidenceHeading}");
            Assert.StartsWith($"Finished {rec.Wins}-{rec.Losses} · goal met", board.Pace);
            Assert.DoesNotContain("missed", board.Pace);
            Assert.StartsWith("Season reviewed", board.ConfidenceHeading);
            Assert.Empty(board.ConfidenceDrivers);

            // A missed goal says so, with how far short of the wins.
            e.Achieved = SeasonGoal.Develop; e.Met = false;
            board.Refresh();
            _out.WriteLine($"Missed: {board.Pace}");
            Assert.Equal($"Finished {rec.Wins}-{rec.Losses} · goal missed · 4 short of {e.TargetWins} wins", board.Pace);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
