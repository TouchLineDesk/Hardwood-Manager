using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 282 (Danny's Dec 1 note `-recruiting`): "i clicked a player and it didnt seem like anything was happening … i should click
/// a recruit i want and it takes me to a new recruitment screen specific to that player. your interest is 8. 8 of what … where
/// does that rank me in his top 5 schools". A prospect's own screen: interest on its 0–100 scale, his schools ranked with the
/// chance he'd pick each today and the top-5 line, your place, you against the leader, and the actions.
/// </summary>
public class Run282RecruitOutlookTests
{
    internal static GameSession Miami()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        int id = world.College!.Programs.First(p => p.FullName.StartsWith("Miami (FL)")).Id;
        return GameSession.NewGame(2026, id, null);
    }

    [Fact]
    public void The_outlook_ranks_his_schools_and_places_you_even_before_an_offer()
    {
        var s = Miami();
        var c = s.TrailWorld!; var me = s.HumanTeam;
        var (p, r) = c.Fits(me, c.SeniorClass, want: 3)[0];
        var board = c.BoardFor(r.ClassOf);

        // Before an offer he can't pick you: your row says where you'd stand, and the real field is without you.
        var o = c.Outlook(me, p, r, s.Today, board);
        Assert.False(o.Mine.CanPick);
        Assert.DoesNotContain(o.Schools, x => x.Program == me);
        // Review: "with an offer" includes the offer's own lift, so your row is today's appeal plus it.
        double lift = CollegeWorld.OfferLift(r, me);
        Assert.True(lift > 0);
        Assert.Equal(c.Appeal(me, p, r, board, null, c.PrestigeRanks()) + lift, o.Mine.Appeal, 6);
        Assert.Equal(1 + c.Considering(p, r, board).Count(x => x.Appeal > o.Mine.Appeal), o.MyPlace);
        Assert.True(o.Schools.Count <= CollegeWorld.OutlookRows);
        Assert.Equal(o.Schools.OrderByDescending(x => x.Appeal).Select(x => x.Program), o.Schools.Select(x => x.Program));
        Assert.InRange(o.Schools.Sum(x => x.Chance) + o.OthersChance, 0.999, 1.001);
        // The same every time the screen opens (a private stream), and the shared stream doesn't move.
        var again = c.Outlook(me, p, r, s.Today, board);
        Assert.Equal(o.Schools.Select(x => x.Chance), again.Schools.Select(x => x.Chance));
        Assert.Equal(o.Mine.Chance, again.Mine.Chance);

        // The offer's real lift is the one the outlook added: after it, your appeal is what the row said.
        double predicted = o.Mine.Appeal;
        s.ScoutProspect(p); s.OfferProspect(p);
        Assert.Equal(predicted, c.Appeal(me, p, r, c.BoardFor(r.ClassOf), null, c.PrestigeRanks()), 6);
        Assert.Equal(0, CollegeWorld.OfferLift(r, me));
        // After an offer you're on his list, at the place the rule gives.
        board = c.BoardFor(r.ClassOf);
        o = c.Outlook(me, p, r, s.Today, board);
        Assert.True(o.Mine.CanPick);
        Assert.Equal(c.StandingOf(me, p, r, board), o.MyPlace);
        Assert.Equal(c.Considering(p, r, board).Count, o.Considered);
        if (o.MyPlace <= CollegeWorld.OutlookRows) Assert.Equal(me, o.Schools[o.MyPlace - 1].Program);
    }

    [Fact]
    public void The_chance_is_the_pick_rule_itself()
    {
        // The screen's "chance if he chose today" is Choose's rule: each school's appeal plus a normal draw of ChoiceNoise, the
        // best wins. Draw the game's own Appeal with luck (Appeal(…, rng)) over the schools he's considering and compare.
        var s = Miami();
        var c = s.TrailWorld!; var me = s.HumanTeam;
        var (p, r) = c.Fits(me, c.SeniorClass, want: 3)[0];
        s.ScoutProspect(p); s.OfferProspect(p);
        var board = c.BoardFor(r.ClassOf);
        var o = c.Outlook(me, p, r, s.Today, board);
        var field = c.Considering(p, r, board).Select(x => x.Program).ToList();
        var ranks = c.PrestigeRanks();
        var rng = new Rng(12345);
        var wins = new Dictionary<int, int>();
        const int n = 3000;
        for (int i = 0; i < n; i++)
        {
            var best = field.MaxBy(t => c.Appeal(t, p, r, board, rng, ranks))!;
            wins[best.Id] = wins.GetValueOrDefault(best.Id) + 1;
        }
        foreach (var row in o.Schools.Take(CollegeWorld.TopSchools))
            Assert.InRange(row.Chance, wins.GetValueOrDefault(row.Program.Id) / (double)n - 0.04, wins.GetValueOrDefault(row.Program.Id) / (double)n + 0.04);
    }
}

[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class Run282RecruitScreenTests
{
    private readonly ITestOutputHelper _out;
    public Run282RecruitScreenTests(ITestOutputHelper o) => _out = o;

    [AvaloniaFact]
    public void A_card_opens_his_own_recruiting_screen()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        var oldSink = Avalonia.Logging.Logger.Sink;
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var s = Run282RecruitOutlookTests.Miami();
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            var sink = new BugFinder.BindingSink();
            Avalonia.Logging.Logger.Sink = sink;
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            vm.Navigate("College"); Settle();
            var col = (CollegeViewModel)vm.CurrentPage!;
            col.Tab = 5; col.TrailView = "Best fits"; col.BoardView = "Cards"; Settle();
            Assert.False(col.RecruitOpen);
            var screen = w.GetVisualDescendants().OfType<StackPanel>().First(x => x.Name == "RecruitScreen");
            var boardPage = w.GetVisualDescendants().OfType<StackPanel>().First(x => x.Name == "TrailBoardPage");
            Assert.False(screen.IsEffectivelyVisible);

            // Pressing a card opens his screen in place of the board.
            var cards = w.GetVisualDescendants().OfType<ItemsControl>().First(x => x.Name == "TrailCards");
            var pick = col.TrailCards[0];
            cards.GetVisualDescendants().OfType<Button>().First(b => b.DataContext == pick)
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Settle();
            Assert.True(col.RecruitOpen);
            Assert.True(screen.IsEffectivelyVisible);
            Assert.False(boardPage.IsEffectivelyVisible);
            Assert.Equal(pick.Name, col.TrailName);
            Assert.StartsWith($"No. {pick.Rank} nationally · No. ", col.RecruitRanks);
            Assert.EndsWith(" of 100", col.RecruitInterestText);   // "8 of what": of 100
            Assert.Contains("Each point is worth", col.RecruitInterestHelp);
            Assert.StartsWith("You'd be ", col.RecruitPlace);         // no offer yet
            Assert.Contains("haven't offered", col.RecruitPlace);
            Assert.NotEmpty(col.RecruitSchools);
            Assert.Single(col.RecruitSchools, x => x.IsYou);
            Assert.True(col.RecruitSchools.Count(x => x.CutoffAfter) <= 1);
            if (col.RecruitSchools.Count(x => !x.Detached) > CollegeWorld.TopSchools)
                Assert.True(col.RecruitSchools[CollegeWorld.TopSchools - 1].CutoffAfter);
            foreach (var x in col.RecruitSchools) _out.WriteLine($"{x.PlaceText} {x.Name} {x.ChanceText} {x.Gap}");
            _out.WriteLine(col.RecruitPlace + " / " + col.RecruitPlaceSub);
            Snap(w, "run282-recruit-screen-1280");

            // Acting on him keeps you on his screen, with the reply; an offer puts you on his list.
            col.ScoutTrailCommand.Execute(null); Settle();
            Assert.True(col.RecruitOpen);
            Assert.StartsWith("Scouted ", col.TrailReply);
            Assert.StartsWith("Cares most about ", col.RecruitCares);
            col.OfferTrailCommand.Execute(null); Settle();
            col.CallTrailCommand.Execute(null); Settle();
            Assert.True(col.RecruitOpen);
            Assert.Equal(pick.Player, col.SelectedTrail!.Player);
            Assert.Contains("scholarship offered", col.RecruitDone);
            Assert.Contains("1 call", col.RecruitDone);
            Assert.DoesNotContain("haven't offered", col.RecruitPlace);
            Assert.Matches(@"^You're \d+(st|nd|rd|th)", col.RecruitPlace);
            Assert.Contains(col.RecruitSchools, x => x.IsYou && !x.Name.Contains("if you could"));
            Assert.True(col.HasRecruitFactors);
            Assert.Contains(col.RecruitFactors, f => f.Factor == "Courting");
            foreach (var f in col.RecruitFactors) _out.WriteLine($"{f.Factor} {f.You} {f.Them} {f.Edge}");
            Check(w, "screen 1280", problems); Snap(w, "run282-recruit-screen-offered-1280");
            w.ApplyScale(1.3); Settle();
            Check(w, "screen 1280 at 130%", problems); Snap(w, "run282-recruit-screen-1280-130");
            w.ApplyScale(1.0); Settle();
            w.Width = 1480; w.Height = 900; Settle();
            Check(w, "screen 1480", problems); Snap(w, "run282-recruit-screen-1480");
            w.Width = 1280; w.Height = 800; Settle();

            // Next and Previous walk the board without leaving the screen.
            col.NextRecruitCommand.Execute(null); Settle();
            Assert.Equal(col.TrailRows[1].Player, col.SelectedTrail!.Player);
            Assert.StartsWith("2 of ", col.RecruitStepText);
            col.PrevRecruitCommand.Execute(null); Settle();
            Assert.Equal(pick.Player, col.SelectedTrail!.Player);

            // Back returns to the board; the full table's row opens the screen too.
            w.GetVisualDescendants().OfType<Button>().First(b => b.Name == "RecruitBackButton").Command!.Execute(null); Settle();
            Assert.False(col.RecruitOpen);
            Assert.True(boardPage.IsEffectivelyVisible);
            col.BoardView = "Full table"; Settle();
            col.PickTrail(col.TrailRows[2]); Settle();
            Assert.True(col.RecruitOpen);
            Assert.Equal(col.TrailRows[2].Player, col.SelectedTrail!.Player);

            // Review: a refresh that re-picks someone else (he left the view) closes the screen instead of swapping him.
            col.PickTrail(col.TrailRows[0]); Settle();
            var shown = col.SelectedTrail!.Player;
            Assert.Equal(shown.Name, col.TrailName);
            s.TrailWorld!.RecruitOf(shown)!.CommittedTo = s.TrailWorld.Programs.First(t => t != s.HumanTeam).Id;   // he commits elsewhere
            col.TrailView = "All uncommitted"; Settle();          // a view change closes it anyway; reopen and refresh in place
            col.PickTrail(col.TrailRows[0]); Settle();
            shown = col.SelectedTrail!.Player;
            s.TrailWorld!.RecruitOf(shown)!.CommittedTo = s.TrailWorld.Programs.First(t => t != s.HumanTeam).Id;
            col.ScoutTrailCommand.Execute(null); Settle();        // any refresh: he's gone from "All uncommitted"
            Assert.False(col.RecruitOpen);
            Assert.NotEqual(shown, col.SelectedTrail?.Player);
            col.CloseRecruitCommand.Execute(null);

            // Taking him off the board (My board) sends you back to the board, where the reply shows.
            col.CloseRecruitCommand.Execute(null);
            col.TrailView = "My board"; col.BoardView = "Cards"; Settle();
            col.PickTrail(col.TrailRows.First(x => x.Player == pick.Player)); Settle();
            Assert.True(col.RecruitOpen);
            col.BoardTrailCommand.Execute(null); Settle();
            Assert.False(col.RecruitOpen);
            Assert.True(col.HasTrailBoardReply);

            Assert.Empty(sink.Errors);
        }
        finally
        {
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
        Assert.Empty(problems);
    }

    private static void Check(MainWindow w, string label, List<string> problems)
    {
        foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{label} | {x}");
    }

    private static void Snap(MainWindow w, string name)
    {
        var dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        using (w.CaptureRenderedFrame()) { }   // headless capture lags a layout change by a frame (run 158)
        using var frame = w.CaptureRenderedFrame();
        frame?.Save(Path.Combine(dir, $"{name}.png"));
    }
}
