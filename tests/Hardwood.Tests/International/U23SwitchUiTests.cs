using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Controls;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests.International;

/// <summary>Run 421 (`danny-pick-every-squad-dec12` part 2): Club / Nation / U23. The U23 side (the flag's third step, a U23 button on Tactics) shows only while a U23 call-up is
/// open (or in a U23 summer); with it on, Squad, Tactics and Rotation show the U23 side and edit its own plan, never the senior
/// team's. Text is checked for cuts, and the top bar for a second row, at 1480, 1280 and 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class U23SwitchUiTests
{
    [AvaloniaFact]
    public void The_u23_button_shows_the_u23_side_on_the_following_pages()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        string savePath = Path.Combine(Path.GetTempPath(), $"hw-run421-ui-{Guid.NewGuid():N}.hwsave");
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
            var badge = window.FindControl<Avalonia.Controls.Border>("U23Badge")!;
            s.NationalJobState.Offers.Add(new NationalOffer("USA", NationalTeams.ByCode("USA")!.Name, 1, s.Today, s.Today.AddDays(14)));
            Assert.True(s.AcceptNationalOffer("USA"));
            vm.AfterTick(); Settle(window);
            Assert.True(vm.HasNation);
            Assert.False(vm.HasU23); // no U23 summer, no U23 call-up: Club / Nation only

            // A U23 call-up is open (as the summer's step opens it): the third side appears.
            s.NationalJobState.CallUp = new NationalCallUp { Key = CallUps.U23Key(2030), Event = "the U23 Nations Cup 2030", Summer = true, Youth = true,
                Named = s.Today, Deadline = s.Today.AddDays(60), Ends = s.Today.AddDays(70) };
            vm.AfterTick(); Settle(window);
            Assert.True(vm.HasU23);

            var seniorSystem = s.NationalSide!.Tactic.System;
            vm.Navigate("Home");
            vm.ToggleU23Command.Execute(null);
            Assert.True(vm.U23Active && vm.NationActive && !vm.SeniorActive);
            Settle(window);
            Assert.True(badge.IsVisible); // "U23" on the flag
            var tactics = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
            Assert.True(tactics.ForNation);
            Assert.Same(s.U23Side, vm.ActiveTeam);
            var pick = seniorSystem == Hardwood.Core.Model.OffensiveSystem.Isolation ? Hardwood.Core.Model.OffensiveSystem.Motion : Hardwood.Core.Model.OffensiveSystem.Isolation;
            s.U23Side!.Tactic.System = pick;
            Assert.Equal(pick, s.U23SetupNow!.Tactic.System);
            Assert.Equal(seniorSystem, s.NationalSide!.Tactic.System);

            foreach (var page in new[] { "Tactics", "Rotation", "Squad" })
            {
                vm.Navigate(page);
                if (vm.CurrentPage is SquadViewModel sq) Assert.Equal("USA U23", sq.PillText);
                if (vm.CurrentPage is RotationViewModel rv) Assert.Equal("USA U23", rv.PillText);
                foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window.Width = width; window.ApplyScale(scale);
                    Settle(window);
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{width}px {scale:P0} U23 {page} | {p}");
                    if (window.TopBarStacked) problems.Add($"{width}px {scale:P0} U23 {page} | the top bar wrapped to two rows {window.TopBarWidths}");
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                    {
                        Directory.CreateDirectory(shots);
                        using var frame = window.CaptureRenderedFrame();
                        frame?.Save(Path.Combine(shots, $"run421-u23-{page.ToLower()}-{width}-{scale * 100:0}.png"));
                    }
                }
                window.ApplyScale(1.0); window.Width = 1480;
            }

            vm.ShowNationCommand.Execute(null); // the page's nation button: the senior team
            Assert.True(vm.SeniorActive);
            vm.ToggleNationCommand.Execute(null); // the flag steps nation → U23 → club
            Assert.True(vm.U23Active);
            vm.ToggleNationCommand.Execute(null);
            Assert.False(vm.NationActive);
            vm.ToggleNationCommand.Execute(null);
            Assert.True(vm.SeniorActive);
            Assert.Same(s.NationalSide, vm.ActiveTeam);
            vm.ToggleU23Command.Execute(null);
            vm.ShowClubCommand.Execute(null);
            Assert.False(vm.NationActive || vm.U23Active);
            Assert.Same(s.HumanTeam, vm.ActiveTeam);

            // The call-up closes: the U23 button goes.
            vm.ToggleU23Command.Execute(null);
            s.NationalJobState.CallUp = null;
            vm.AfterTick(); Settle(window);
            Assert.False(vm.HasU23);
            Assert.False(vm.U23Active);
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

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 3; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
