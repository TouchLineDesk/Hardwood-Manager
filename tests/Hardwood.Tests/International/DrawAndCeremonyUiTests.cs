using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.International;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests.International;

/// <summary>Run 434: the International page's draw card and draw view (Continue reveals one team at a time; the group of death
/// once all are out) and the medal ceremony (opened by itself once after a new tournament: the podium, the final, the MVP and the
/// all-tournament five). No cut text at 1480, 1280 and 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class DrawAndCeremonyUiTests
{
    [AvaloniaFact]
    public void The_draw_and_the_medal_ceremony_show_without_cut_text()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        string savePath = Path.Combine(Path.GetTempPath(), $"hw-run434-ui-{Guid.NewGuid():N}.hwsave");
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = savePath;
            start.SeedText = "31";
            start.PlayLeague = StartViewModel.CollegeChoice;
            start.SelectedTeam = start.Teams[1];
            start.NewGame();
            var s = vm.Session!;

            // The draw day: the card on the page, then the draw itself.
            DrawAndCeremonyTests.SetToday(s, new DateOnly(2027, 4, 24));
            s.MakeDraws(2027, post: true);
            vm.Navigate("International");
            var intl = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.True(intl.HasUpcomingDraw);
            Assert.Contains("World Cup 2027: Group ", intl.UpcomingDrawLine);
            Assert.False(intl.ShowCeremony); // nothing played yet
            Scan(window, problems, "draw-card");
            intl.OpenDrawCommand.Execute(null);
            Assert.True(intl.ShowDraw);
            Assert.False(intl.ShowMain);
            Assert.Equal(4, intl.DrawPots.Count);
            Assert.Equal(8, intl.DrawGroups.Count);
            Assert.All(intl.DrawGroups, g => Assert.Empty(g.Teams));
            Assert.StartsWith("Next: pot 1 into Group A (0 of 32", intl.DrawNext);
            intl.DrawStepCommand.Execute(null);
            Assert.Single(intl.DrawGroups[0].Teams);
            Assert.True(intl.DrawGroups[0].Teams[0].Done);
            Assert.Single(intl.DrawPots[0].Teams, t => t.Done);
            for (int i = 0; i < 9; i++) intl.DrawStepCommand.Execute(null);
            Assert.All(intl.DrawGroups, g => Assert.InRange(g.Teams.Count, 1, 2));
            Assert.Equal("", intl.DrawDeath);
            Scan(window, problems, "draw-midway");
            intl.DrawAllCommand.Execute(null);
            Assert.False(intl.DrawMore);
            Assert.All(intl.DrawGroups, g => Assert.Equal(4, g.Teams.Count));
            Assert.Single(intl.DrawGroups, g => g.Tag == "GROUP OF DEATH");
            Assert.StartsWith("The group of death: Group ", intl.DrawDeath);
            Scan(window, problems, "draw-done");

            // The summer is played: the ceremony opens by itself, once.
            s.PlayInternationalOverSummer(new DateOnly(2027, 5, 8), new DateOnly(2027, 10, 14));
            DrawAndCeremonyTests.SetToday(s, new DateOnly(2027, 10, 14));
            vm.Navigate("Home");
            vm.Navigate("International");
            intl = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.True(intl.ShowCeremony);
            var rec = s.World.International.WorldCups.Single();
            Assert.Equal(new[] { rec.Silver, rec.Gold, rec.Bronze }, intl.Board.Podium.Select(p => p.Code));
            Assert.Equal("GOLD", intl.Board.Podium[1].Medal);
            Assert.Equal(rec.Mvp!.Name, intl.CeremonyMvp!.Name);
            Assert.Equal(5, intl.CeremonyFive.Count);
            Assert.StartsWith("Gold-medal game: ", intl.Board.FinalLine);
            Scan(window, problems, "ceremony");
            intl.BackToMainCommand.Execute(null);
            Assert.False(intl.ShowCeremony);
            Assert.True(intl.ShowMain);
            vm.Navigate("Home");
            vm.Navigate("International");
            intl = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.True(intl.ShowMain); // seen
            Assert.False(intl.HasUpcomingDraw);
            Assert.True(intl.HasDraw);
            intl.OpenCupDrawCommand.Execute(null);
            Assert.StartsWith("FIBA Basketball World Cup 2027 · the draw", intl.DrawTitle);
            intl.DrawAllCommand.Execute(null);
            Assert.Equal(rec.Groups, intl.DrawGroups.Select(g => g.Teams.Select(t => t.Code).ToList()).ToList());
        }
        finally
        {
            window?.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(savePath) + "*")) File.Delete(f);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
        }
        Assert.True(problems.Count == 0, $"{problems.Count} problems:\n" + string.Join("\n", problems.Take(60)));
    }

    private static void Scan(MainWindow window, List<string> problems, string label)
    {
        foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
        {
            window.Width = width; window.ApplyScale(scale);
            Settle(window);
            foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{width}px {scale:P0} {label} | {p}");
            if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
            {
                Directory.CreateDirectory(shots);
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(shots, $"run434-{label}-{width}-{scale * 100:0}.png"));
            }
        }
        window.ApplyScale(1.0); window.Width = 1480; Settle(window);
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 3; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
