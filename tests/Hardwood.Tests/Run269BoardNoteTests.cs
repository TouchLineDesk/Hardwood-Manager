using System.Reflection;
using Avalonia.Headless;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 269 (H281): after a losing season the Board's "bigger jobs" panel says why the NBA and clubs two levels up
/// aren't listed, with openings and without them.</summary>
[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class Run269BoardNoteTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void H281_the_Board_says_why_bigger_clubs_wont_come_after_a_losing_season()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run269-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SHOTS") is { Length: > 0 } d ? d : null;
        try
        {
            var probe = GameSession.NewGame(77, Hardwood.Core.RealWorld.RealWorldData.NewWorld(77).League.Teams.First().Id, null);
            Team Weakest(GameSession g, int level) => g.World.Clubs.Where(t => g.PyramidLevelOf(t) == level).OrderBy(t => Board.Prestige(g.ContextOf(t), t)).First();
            var s = GameSession.NewGame(77, Weakest(probe, 5).Id, path);
            s.Job.LastSeasonWinning = false;

            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1280, Height = 860 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            void Snap(string name) { if (dir != null) { window.Height = 2600; Settle(); window.CaptureRenderedFrame()?.Dispose(); Settle(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name)); window.Height = 860; } }   // tall, so the jobs panel is in the shot

            // No openings: the panel still shows, with only the reason.
            vm.Navigate("Board"); Settle();
            var board = Assert.IsType<BoardViewModel>(vm.CurrentPage);
            Assert.True(board.ShowJobs);
            Assert.False(board.HasVacancies);
            Assert.Equal(s.LosingSeasonJobsNote(), board.JobsNote);
            Assert.StartsWith("After a losing season, NBA clubs", board.JobsNote);
            Snap("run269-board-no-openings.png");

            // A tier-4 opening is posted (a longer shot); the NBA's isn't.
            var open = typeof(GameSession).GetMethod("OpenWhileEmployed", BindingFlags.NonPublic | BindingFlags.Instance)!;
            Assert.True((bool)open.Invoke(s, new object[] { Weakest(s, 4), "Lee Example" })!);
            Assert.False((bool)open.Invoke(s, new object[] { s.League.Teams.First(), "Pat Example" })!);
            board.Refresh(); Settle();
            Assert.True(board.HasVacancies);
            Assert.EndsWith(s.LosingSeasonJobsNote(), board.JobsNote);
            Assert.StartsWith("These clubs changed coach", board.JobsNote);
            Snap("run269-board-one-opening.png");
            window.Close();
        }
        finally
        {
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f);
        }
    }
}
