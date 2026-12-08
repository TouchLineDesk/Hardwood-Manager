using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>N1b (run 325): with the switch on the nation, Squad shows the national twelve (club, role, captains), Tactics reads
/// the nation's next qualifier, Rotation counts a FIBA game's 200 minutes; any other page is the club's, so the flag goes dark
/// there and pressing it always opens the nation (run 324's finder: a lit flag pressed on Inbox changed nothing visible).
/// Text is checked for cuts at 1480, 1280 and 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class Run325NationalSwitchTests
{
    [AvaloniaFact]
    public void Squad_Tactics_and_Rotation_follow_the_nation_and_other_pages_go_back_to_the_club()
    {
        var report = Environment.GetEnvironmentVariable("HW_LAYOUT_REPORT");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        string savePath = Path.Combine(Path.GetTempPath(), $"hw-run325-ui-{Guid.NewGuid():N}.hwsave");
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
            while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
            Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
            vm.AfterTick(); Settle(window);

            // Squad follows the switch: the twelve, where each plays, the captaincy.
            vm.Navigate("Squad");
            vm.ToggleNationCommand.Execute(null);
            Assert.True(vm.NationActive);
            var squad = Assert.IsType<SquadViewModel>(vm.CurrentPage);
            Assert.True(squad.ForNation);
            Assert.Equal(s.NationalSide!.Roster.Count, squad.NationRows.Count);
            Assert.All(squad.NationRows, r => Assert.False(string.IsNullOrWhiteSpace(r.Club)));
            Assert.Contains(squad.NationChips, c => c.Label == "Next game" && c.Value != "-");
            squad.NationRows[0].Toggle!.Execute(null);
            squad = Assert.IsType<SquadViewModel>(vm.CurrentPage);
            Assert.True(squad.NationRows.Single(r => r.Player.Id == s.NationalSide!.CaptainIds.Single()).Captain);
            Assert.Contains("will captain", squad.NationReply);
            Assert.Equal(s.NationalSide!.CaptainIds.ToList(), s.NationalSetupNow!.Captains);
            Assert.Empty(s.HumanTeam.CaptainIds.Intersect(s.NationalSide!.CaptainIds));

            // Tactics reads the nation's next qualifier.
            vm.Navigate("Tactics");
            Assert.True(vm.NationActive);
            var tactics = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
            Assert.True(tactics.ForNation);
            Assert.True(tactics.HasOpponent);
            Assert.StartsWith($"Next: {s.MyNationalNextGame!.Versus(s.MyNationalNextGame!.Opponent.FullName)}", tactics.OpponentHeadline);
            Assert.Contains("qualifiers", tactics.OpponentHeadline);

            // Rotation counts a FIBA game's 200 minutes; the chart keeps the engine's 48-minute scale, and looking keeps it exact.
            vm.Navigate("Rotation");
            var rotation = Assert.IsType<RotationViewModel>(vm.CurrentPage);
            rotation.AutoRotation();
            rotation = Assert.IsType<RotationViewModel>(vm.CurrentPage);
            Assert.StartsWith("200 of 200 minutes", rotation.TotalText);
            Assert.True(rotation.TotalOk);
            var stored = s.NationalSetupNow!.Depth!.MinutesTargets.ToDictionary(kv => kv.Key, kv => kv.Value);
            Assert.InRange(stored.Values.Sum(), 236, 244);
            vm.Navigate("Tactics"); vm.Navigate("Rotation");
            Assert.Equal(stored, s.NationalSetupNow!.Depth!.MinutesTargets);
            // One row changed: only that row's minutes move, back on the 48-minute scale.
            rotation = Assert.IsType<RotationViewModel>(vm.CurrentPage);
            var row = rotation.Rows.First(r => r.Minutes > 0 && !r.IsStarter);
            row.Minutes += 5;
            var after = s.NationalSetupNow!.Depth!.MinutesTargets;
            Assert.Equal(row.Minutes * 240 / 200, after[row.Player.Id], 3);
            Assert.All(stored.Where(kv => kv.Key != row.Player.Id), kv => Assert.Equal(kv.Value, after[kv.Key]));

            foreach (var page in new[] { "Squad", "Tactics", "Rotation" })
            {
                vm.Navigate(page);
                Assert.True(vm.NationActive);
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
                        frame?.Save(Path.Combine(shots, $"run325-nation-{page.ToLower()}-{width}-{scale * 100:0}.png"));
                    }
                }
                window.ApplyScale(1.0); window.Width = 1480;
            }

            // Any other page is the club's: the flag goes dark, and pressing it there opens the nation again.
            vm.Navigate("Inbox");
            Assert.False(vm.NationActive);
            Assert.Same(s.HumanTeam, vm.ActiveTeam);
            vm.ToggleNationCommand.Execute(null);
            Assert.True(vm.NationActive);
            Assert.True(Assert.IsType<TacticsViewModel>(vm.CurrentPage).ForNation);
            // A player's profile opened from the nation's Squad keeps the nation for the way back.
            vm.Navigate("Squad");
            squad = Assert.IsType<SquadViewModel>(vm.CurrentPage);
            vm.ShowPlayer(squad.NationRows[0].Player);
            Assert.True(vm.NationActive);
            vm.GoBack();
            Assert.True(Assert.IsType<SquadViewModel>(vm.CurrentPage).ForNation);
            // Review: "Talk to him" on a profile opened from the nation's page goes to the club's dressing room.
            var clubMan = s.HumanTeam.Roster[0];
            vm.ShowPlayer(clubMan);
            Assert.True(vm.NationActive);
            ((PlayerViewModel)vm.CurrentPage!).TalkToHim();
            Assert.False(vm.NationActive);
            var talk = Assert.IsType<SquadViewModel>(vm.CurrentPage);
            Assert.False(talk.ForNation);
            Assert.Same(clubMan, talk.Selected?.Player);
            vm.Navigate("Squad"); vm.ToggleNationCommand.Execute(null);
            Assert.True(Assert.IsType<SquadViewModel>(vm.CurrentPage).ForNation);
            // The club's own Squad is the dressing room again.
            vm.ToggleNationCommand.Execute(null);
            var club = Assert.IsType<SquadViewModel>(vm.CurrentPage);
            Assert.False(club.ForNation);
            Assert.NotEmpty(club.Players);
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
