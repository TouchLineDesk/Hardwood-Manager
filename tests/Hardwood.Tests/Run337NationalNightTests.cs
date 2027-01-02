using Avalonia.Headless.XUnit;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>N5a (run 337): a national game's night names its stakes at the tip (the tournament's round and what it's worth, or
/// the qualifying group's record) and what the result meant at the horn (the group's record, through or home, a medal). H408:
/// the International page's line names the window's twelves while a window is next.</summary>
[Collection(SharedUiState.Name)]
public class Run337NationalNightTests
{
    private readonly ITestOutputHelper _out;
    public Run337NationalNightTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A_world_cup_names_each_nights_stakes_and_what_the_result_meant()
    {
        var (s, nation) = Run327TournamentLiveTests.HeldAtTheOpener(null);
        var job = s.NationalJobState;
        int groupGames = 0, guard = 0;
        bool sawKnockout = false;
        while (guard++ < 12 && s.BeginTournamentGame() is { } live)
        {
            var f = s.LiveNational!;
            var night = s.LiveNationalNight(nation.Name)!;
            Assert.NotNull(night);
            _out.WriteLine($"{f.Day} {f.Group}: {night.Tip}");
            Assert.StartsWith("World Cup 2027, ", night.Tip);
            Assert.Equal(f.Group, night.Round);
            if (f.Group.StartsWith("Group ", StringComparison.Ordinal))
            {
                groupGames++;
                Assert.Contains($"game {groupGames} of 3", night.Tip);
                Assert.Contains("the top two go through to the second round", night.Tip);
                var (w, l, _) = Record(job, nation.Code, f.Group);
                Assert.Contains(groupGames == 1 ? $"{nation.Name} open" : $"{nation.Name} {w}-{l}", night.Tip);
            }
            else if (f.Group == WorldCup.SecondRound)
            {
                Assert.Contains("with the group game carried; the top two go to the quarter-finals", night.Tip);
                // A side that won its group 3-0 carries a win over the other team through: 1-0 before the first second-round game.
                if (job.Games.Count(g => g.Group == WorldCup.SecondRound) == 0 && job.Games.Count(g => g.Group.StartsWith("Group ") && g.Won(nation.Code)) == 3) Assert.Contains($"{nation.Name} 1-0 with", night.Tip);
            }
            else { sawKnockout = true; Assert.True(night.Knockout); }

            live.Finish();
            bool homeWon = live.Result.Home.Points > live.Result.Away.Points;
            string homeName = f.Home == nation.Code ? nation.Name : "THEM", awayName = f.Away == nation.Code ? nation.Name : "THEM";
            var (line, crown) = s.LiveNationalResult(homeWon, homeName, awayName);
            _out.WriteLine($"  {live.Result.Home.Points}-{live.Result.Away.Points}: {line} / {crown}");
            bool weWon = (f.Home == nation.Code) == homeWon;
            if (f.Group.StartsWith("Group ", StringComparison.Ordinal))
            {
                var (w, l, _) = Record(job, nation.Code, f.Group);
                Assert.Equal($"{nation.Name} are {w + (weWon ? 1 : 0)}-{l + (weWon ? 0 : 1)} in {f.Group}", line);
            }
            else if (f.Group == WorldCup.SecondRound) Assert.Matches($"^{nation.Name} are [0-3]-[0-3] in the second round$", line!);
            else if (f.Group == WorldCup.FinalRound) { Assert.Equal("win gold", crown); Assert.EndsWith("take silver", line); }
            else if (f.Group == WorldCup.QuarterRound) Assert.Matches(weWon ? $"^{nation.Name} go through to the semi-finals" : $"{nation.Name} go home$", line!);
            s.FinishLiveDay(live, new());
        }
        Assert.Equal(3, groupGames);
        _out.WriteLine($"knockout reached: {sawKnockout}");
    }

    private static (int W, int L, int Diff) Record(NationalCoaching job, string code, string group)
    {
        int w = job.Games.Count(g => g.Group == group && g.Won(code));
        int l = job.Games.Count(g => g.Group == group && !g.Won(code));
        return (w, l, 0);
    }

    [Fact]
    public void A_world_cup_final_is_won_with_gold()
    {
        var calls = Hardwood.Core.Presentation.GameCalls.Final(Array.Empty<Hardwood.Core.Engine.PlayEvent>(), "France", "Spain", 81, 77, 4,
            new Hardwood.Core.Presentation.GameCalls.Occasion(Cup: "Spain take silver", Crown: "win gold"));
        Assert.StartsWith("FRANCE WIN GOLD! Final: France 81, Spain 77", calls[0]);
        Assert.Contains("Spain take silver", calls);
    }

    [Collection(SharedUiState.Name)]
    public class Ui
    {
        [AvaloniaFact]
        public void A_qualifier_names_the_group_record_at_the_tip_and_the_horn()
        {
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
                start.SeedText = "31";
                start.PlayLeague = StartViewModel.CollegeChoice;
                start.SelectedTeam = start.Teams[1];
                start.NewGame();
                var s = vm.Session!;
                while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
                var job = s.NationalJobState;
                Assert.True(s.AcceptNationalOffer(job.Offers[0].Code));
                while (!(s.MyNationalGameToday != null && !s.ClubPlaysToday))
                {
                    Assert.True(s.Today < new DateOnly(2026, 12, 15), "a national game on a day the club is idle");
                    s.AdvanceDay();
                }
                vm.AfterTick();
                var (game, played) = s.BeginLiveDay();
                var f = s.LiveNational!;
                var live = new LiveGameViewModel(vm, game!, played);
                vm.CurrentPage = live;
                string us = live.Us.Name.Length > 0 ? live.Us.Name : live.Us.City;
                var tip = s.LiveNationalNight(us)!;
                // The window's games so far (the assistant took any on a club day) count with the cycle's played windows (none yet).
                var before = job.Games.Where(g => g.Key == f.Key && g.Group == f.Group).ToList();
                int w0 = before.Count(g => g.Won(job.Code!)), l0 = before.Count - w0;
                Assert.Equal(before.Count == 0 ? $"2027 World Cup qualifiers, {f.Group}: {us}'s first qualifier."
                    : $"2027 World Cup qualifiers, {f.Group}: {us} {w0}-{l0} so far.", tip.Tip);
                live.Play(0.5);
                Assert.Contains(live.SaidForTest, l => l.Text == tip.Tip);
                live.SimToEnd();
                bool weWon = live.Us == (game!.Result.Home.Points > game.Result.Away.Points ? game.Result.Home.Team : game.Result.Away.Team);
                string expect = $"{us} are {w0 + (weWon ? 1 : 0)}-{l0 + (weWon ? 0 : 1)} in {f.Group} qualifying for the 2027 World Cup";
                Assert.Contains(live.SaidForTest, l => l.Text == expect);
                live.Continue();
            }
            finally
            {
                window?.Close();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
                AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            }
        }
    }

    [Fact]
    public void The_international_line_names_the_windows_twelves()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, league.Teams.First(t => t.Abbreviation == "SAS").Id, null);
        // (Run 561: kept fit. On the new results he was hurt that day, and the line said so, rightly.)
        while (s.Today < new DateOnly(2026, 11, 10)) { s.AdvanceDay(); foreach (var p in s.HumanTeam.Roster) p.Injury = null; }
        var mine = s.HumanTeam.Roster.Select(p => p.Id).ToHashSet();
        var summer = NationalTeams.Ranked(s).SelectMany(t => t.Squad.Where(x => mine.Contains(x.Player.Id)).Select(x => (x.Player, t.Nation.Code))).ToList();
        Assert.NotEmpty(summer); // Wembanyama is in France's summer twelve
        var line = InternationalViewModel.YoursLine(s, mine, summer);
        _out.WriteLine(line);
        Assert.StartsWith("November window: none of your players called up.", line);
        Assert.Contains("Kept by your club: ", line);
        Assert.Contains("Victor Wembanyama (FRA)", line);
        // Once the window is played, the summer's twelves again.
        while (s.Today < new DateOnly(2026, 12, 5)) s.AdvanceDay();
        Assert.StartsWith("February window", InternationalViewModel.YoursLine(s, mine, summer));
    }
}
