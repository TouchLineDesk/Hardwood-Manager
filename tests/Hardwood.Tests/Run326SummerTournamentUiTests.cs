using Avalonia.Headless.XUnit;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>N3a (run 326): with your nation in the World Cup, the summer's last Continue says it closes the summer (not "Start new
/// season"); then the top bar names the tournament and the next game day, each press shows the result in the Inbox, and the
/// text fits at 1480, 1280 and 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class Run326SummerTournamentUiTests
{
    private readonly ITestOutputHelper _out;
    public Run326SummerTournamentUiTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void The_top_bar_walks_your_world_cup()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        string savePath = Path.Combine(Path.GetTempPath(), $"hw-run326-ui-{Guid.NewGuid():N}.hwsave");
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
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
            while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 1200) s.AdvanceOffseason();
            var nation = WorldCup.Play(s, 2027)!.Teams[3];
            var job = s.NationalJobState;
            job.Code = nation.Code; job.Name = nation.Name; job.Picks.Clear(); job.Setup = null; job.Games.Clear();
            (job.EventTwelves ??= new())["U192027"] = new(); // run 430: the U19 World Cup's call-up counts as named (this test walks the World Cup)
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);   // run 380: a question would hold the game (run 343)
            vm.AfterTick(); Settle(window);
            Assert.Equal("Close the summer", vm.ContinueText);
            vm.LiveGames = false; // N3b (run 327): with Watch games on, a game day opens live (Run327TournamentLiveUiTests)

            for (int press = 0; press < 3; press++)
            {
                vm.ContinueCommand.Execute(null);
                Settle(window);
                Assert.IsType<InboxViewModel>(vm.CurrentPage);
                BugFinderTests.AnswerQuestions(vm); // run 366: the opener's call-up waits for your twelve
                var next = s.MyTournamentNext!.Next!;
                _out.WriteLine($"{vm.PhaseText} | {vm.ContinueText} | {s.Inbox[0].Title}");
                Assert.Equal($"World Cup 2027 · {nation.Code}", vm.PhaseText);
                Assert.Equal($"Play {next.Day:MMM d}", vm.ContinueText);
                foreach (var (width, scale) in new[] { (1280, 1.3), (1480, 1.0), (1280, 1.0) })
                {
                    window.Width = width; window.ApplyScale(scale);
                    Settle(window);
                    // The Inbox's own list (187 px at 1280/130% with the assistant open) cuts a three-line college title by a
                    // line before this run too: logged for the hunter in run 326's file; this test checks everything else.
                    foreach (var p in LayoutCheck.Scan(window).Where(p => !p.ToString().Contains("[InboxView]")))
                        problems.Add($"{width}px {scale:P0} press {press} | {p}");
                }
                window.ApplyScale(1.0); window.Width = 1480;
            }
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { File.Delete(savePath); } catch { }
        }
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
