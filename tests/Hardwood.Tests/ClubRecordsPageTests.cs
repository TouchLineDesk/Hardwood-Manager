using Avalonia.Headless.XUnit;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>H501 (run 449): the Team page's club records read the kept book, so last season's biggest win and streak stay.</summary>
[Collection(SharedUiState.Name)]
public class ClubRecordsPageTests
{
    [AvaloniaFact]
    public void Club_records_keep_an_earlier_seasons_biggest_win_and_streak()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run449-{Guid.NewGuid():N}.save");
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
            start.SavePath = path; start.SeedText = "449";
            start.SelectedTeam = start.Teams.First(t => t.Team.City == "Boston");
            start.NewGame();
            var s = vm.Session!;
            var mine = s.HumanTeam;
            while (s.Today < new DateOnly(s.League.Season, 11, 20)) s.AdvanceDay();
            // This season's games are in the book already.
            Assert.True(s.League.Records.Clubs.ContainsKey(mine.Id));
            // A bigger night and a longer run from last season, as a career a year on would hold them.
            var c = s.League.Records.Clubs[mine.Id];
            int last = s.League.Season - 1;
            c.BiggestWin = new RecordEntry { Category = "margin", Value = 61, TeamId = mine.Id, Opponent = "DET", Season = last, Date = new DateOnly(last + 1, 1, 9), Detail = "142-81 vs" };
            c.LongestStreak = 19; c.StreakSeason = last;
            vm.AfterTick();
            vm.Navigate("Home");
            vm.ShowTeam(mine);
            var page = (TeamViewModel)vm.CurrentPage!;
            page.SelectedTab = 2;
            string label = $"{last}-{(last + 1) % 100:00}";
            Assert.Contains(page.ClubRecords, r => r.Label == "Biggest win" && r.Value == $"61 · 142-81 vs DET, {label}");
            Assert.Contains(page.ClubRecords, r => r.Label == "Longest win streak" && r.Value == $"19 · {label}");
            Assert.DoesNotContain("this regular season", page.RecordsNote);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
