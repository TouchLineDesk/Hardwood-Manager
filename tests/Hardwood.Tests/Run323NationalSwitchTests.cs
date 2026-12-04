using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Controls;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>N1 (run 323): the top bar's club/nation switch appears with a national job; with the nation on, Tactics and Rotation
/// show and edit the national team (a flag-and-code pill), and the club's own plan is untouched; with the club on, both
/// are the club's again. Text is checked for cuts at 1480, 1280 and 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class Run323NationalSwitchTests
{
    [AvaloniaFact]
    public void The_switch_puts_your_nation_on_Tactics_and_Rotation()
    {
        var report = Environment.GetEnvironmentVariable("HW_LAYOUT_REPORT");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        string savePath = Path.Combine(Path.GetTempPath(), $"hw-run323-ui-{Guid.NewGuid():N}.hwsave");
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
            Assert.True(vm.Session != null, $"the career started: {start.Status}");
            var s = vm.Session!;
            var nationSwitch = window.FindControl<Avalonia.Controls.StackPanel>("NationSwitch")!;
            vm.AfterTick(); Settle(window);
            Assert.False(vm.HasNation);
            Assert.False(nationSwitch.IsVisible);
            vm.ShowNationCommand.Execute(null);
            Assert.False(vm.NationActive); // no job, no switch

            while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
            Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
            vm.AfterTick(); Settle(window);
            Assert.True(vm.HasNation);
            Assert.True(nationSwitch.IsVisible);
            Assert.Equal(s.NationalJobState.Code, vm.NationCode);
            Assert.Equal(s.HumanTeam.Abbreviation, vm.ClubCode);

            var clubSystem = s.HumanTeam.Tactic.System;
            vm.Navigate("Home");
            vm.ToggleNationCommand.Execute(null); // from a page that doesn't follow the switch: its Tactics opens
            Assert.True(vm.NationActive);
            Assert.True(vm.NationActive);
            var tactics = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
            Assert.True(tactics.ForNation);
            Assert.Same(s.NationalSide, vm.ActiveTeam);
            Assert.Equal(s.NationalJobState.Code, tactics.TeamPill);
            Assert.False(tactics.IsCollege); // a college coach's nation plays FIBA, not college, schemes
            // Review (run 323): looking at both pages, for a day or two, keeps nothing: the games stay the engine's own.
            vm.Navigate("Rotation"); vm.AfterTick(); vm.Navigate("Tactics"); vm.AfterTick();
            Assert.Null(s.NationalSetupNow);
            tactics = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
            // The page's assistant set-up works on the national team, not the club; asking again changes nothing, so
            // nothing is kept; a change of your own is kept.
            tactics.AssistantSetup();
            Assert.Null(s.NationalSetupNow);
            var clubPick = s.HumanTeam.Tactic.System == Hardwood.Core.Model.OffensiveSystem.Isolation ? Hardwood.Core.Model.OffensiveSystem.Motion : Hardwood.Core.Model.OffensiveSystem.Isolation;
            s.NationalSide!.Tactic.System = clubPick;
            Assert.Equal(clubSystem, s.HumanTeam.Tactic.System);
            Assert.Same(s.NationalSetupNow!.Tactic, s.NationalSide!.Tactic);
            Assert.Equal(clubPick, s.NationalSetupNow!.Tactic.System);

            vm.Navigate("Rotation");
            var rotation = Assert.IsType<RotationViewModel>(vm.CurrentPage);
            Assert.True(rotation.ForNation);
            rotation.AutoRotation();
            var depth = s.NationalSetupNow!.Depth!;
            Assert.All(depth.Starters, id => Assert.Contains(s.NationalSide!.Roster, p => p.Id == id));

            foreach (var page in new[] { "Tactics", "Rotation" })
            {
                vm.Navigate(page);
                foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window.Width = width; window.ApplyScale(scale);
                    Settle(window);
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{width}px {scale:P0} nation {page} | {p}");
                    if (window.TopBarStacked) problems.Add($"{width}px {scale:P0} nation {page} | the top bar wrapped to two rows {window.TopBarWidths}");
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                    {
                        Directory.CreateDirectory(shots);
                        using var frame = window.CaptureRenderedFrame();
                        frame?.Save(Path.Combine(shots, $"run323-nation-{page.ToLower()}-{width}-{scale * 100:0}.png"));
                    }
                }
                window.ApplyScale(1.0); window.Width = 1480;
            }

            vm.ShowClubCommand.Execute(null);
            Assert.False(vm.NationActive);
            var back = Assert.IsType<RotationViewModel>(vm.CurrentPage);
            Assert.False(back.ForNation);
            Assert.Same(s.HumanTeam, vm.ActiveTeam);
            Assert.Equal("", back.TeamPill);

            // Out of the job, the switch goes and the pages are the club's.
            vm.ShowNationCommand.Execute(null);
            Assert.True(s.ResignNationalJob());
            vm.AfterTick();
            Assert.False(vm.HasNation);
            Assert.False(vm.NationActive);
            Assert.Same(s.HumanTeam, vm.ActiveTeam);
        }
        finally
        {
            window?.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(savePath) + "*")) File.Delete(f);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            if (report != null) File.AppendAllLines(report, problems);
        }
        Assert.True(problems.Count == 0, $"{problems.Count} pieces of text are cut off:\n" + string.Join("\n", problems.Take(60)));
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
