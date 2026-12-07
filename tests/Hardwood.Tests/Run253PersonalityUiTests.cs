using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.People;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>W7b (run 253), on screen: your player's page names his personality, at 1480 and 1280 px, with the layout gate.</summary>
[Collection(SharedUiState.Name)]
public class Run253PersonalityUiTests
{
    private readonly ITestOutputHelper _out;
    public Run253PersonalityUiTests(ITestOutputHelper o) => _out = o;

    [AvaloniaFact]
    public void Your_players_page_names_his_personality()
    {
        var report = Environment.GetEnvironmentVariable("HW_LAYOUT_REPORT");
        var path = Path.Combine(Path.GetTempPath(), $"hw-run253-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "31";
            start.SelectedTeam = start.Teams.First();
            start.NewGame();
            var s = vm.Session!;
            // The longest line a player can carry, so the gate sees the worst case.
            var p = s.HumanTeam.Roster.OrderByDescending(x => Personalities.Of(x, s.Today).Count).ThenByDescending(x => x.CurrentAbility).First();
            Assert.NotEmpty(Personalities.Of(p, s.Today));
            vm.ShowPlayer(p);
            var page = (PlayerViewModel)vm.CurrentPage!;
            _out.WriteLine(page.PersonalityText);
            Assert.StartsWith("Personality · ", page.PersonalityText);

            page.Tab = PlayerViewModel.MoodTab;
            Settle(window);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == page.PersonalityText && t.IsEffectivelyVisible);
            foreach (var x in LayoutCheck.Scan(window)) problems.Add($"1480px Player personality | {x}");
            Snap(window, "run253-player-personality-1480");
            window.Width = 1280;
            Settle(window);
            foreach (var x in LayoutCheck.Scan(window)) problems.Add($"1280px Player personality | {x}");
            Snap(window, "run253-player-personality-1280");
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
        if (report is { Length: > 0 }) File.AppendAllLines(report, problems);
        Assert.Empty(problems);
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 3; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
    }

    private static void Snap(MainWindow window, string name)
    {
        Settle(window);
        if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } shots) return;
        Directory.CreateDirectory(shots);
        using var frame = window.CaptureRenderedFrame();
        frame?.Save(Path.Combine(shots, $"{name}.png"));
    }
}
