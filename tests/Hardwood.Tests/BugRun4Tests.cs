using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Guide;
using Hardwood.Core.International;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Bug run B4: what the board, the assistant, the letters and three pages said that wasn't so.</summary>
[Collection(SharedUiState.Name)]
public class BugRun4Tests
{
    private readonly ITestOutputHelper _out;
    public BugRun4Tests(ITestOutputHelper output) => _out = output;

    private static readonly Dictionary<int, PlayerSeasonStats> None = new();
    private static GameSession Nba(ulong seed, string club) => GameSession.NewGame(seed, RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == club).Id, savePath: null);
    private static GameSession College(ulong seed, string program) => GameSession.NewGame(seed, RealWorldData.NewWorld(seed).Item2.College!.Programs.First(t => t.City == program).Id, savePath: null);
    private static void Answer(GameSession s) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); if (s.CallUpStopDue) s.ConfirmCallUp(); }

    // ---- the athletic director's review

    private static string Review(SeasonGoal goal, int target, SeasonGoal achieved, int wins, int losses, double lastPct, int place, int lastPlace, int round, int seed = 0, double confidence = 60)
    {
        var league = new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var ctx = new LeagueContext("College basketball", league.Teams, 31, 68, false, null, -10, 0, true);
        var job = new JobState { Confidence = confidence, HiredSeason = 2025, LastSeasonPct = lastPct, LastConferencePlace = lastPlace, LastMadnessRound = -1,
            Current = new Expectations { Season = 2027, League = "College basketball", Goal = goal, TargetWins = target } };
        return Board.SeasonReview(job, new Coach(), ctx, league.Teams[0], achieved, wins, losses, None, new DateOnly(2028, 4, 9), 2027, madnessRound: round, seed: seed, conferencePlace: place).body;
    }

    /// <summary>H603: "went backwards: 14-16, 11th in the conference after 11th", and "3rd after 1st" of a team in March Madness.</summary>
    [Fact]
    public void A_program_went_backwards_only_when_its_place_fell_and_march_was_missed()
    {
        string same = Review(SeasonGoal.Develop, 18, SeasonGoal.Develop, 14, 16, 0.55, 11, 11, -1);
        string fell = Review(SeasonGoal.Develop, 18, SeasonGoal.Develop, 14, 16, 0.55, 14, 7, -1);
        _out.WriteLine(same); _out.WriteLine(fell);
        Assert.DoesNotContain("went backwards", same); Assert.Contains("the record slipped: 14-16, 11th in the conference after 11th", same);
        Assert.Contains("the program went backwards: 14-16, 14th in the conference after 7th", fell);
    }

    /// <summary>H695: Creighton reached the goal, March Madness, and the AD "sees progress, but wants more".</summary>
    [Fact]
    public void A_goal_met_in_march_is_met()
    {
        string body = Review(SeasonGoal.Playoffs, 21, SeasonGoal.Playoffs, 20, 10, 0.6, 4, 5, 1, seed: 9);
        _out.WriteLine(body);
        Assert.DoesNotContain("wants more", body);
        Assert.Contains("is satisfied: the goal was met, though 20-10 is just short of the 21-win target", body);
        // H618: the reason first.
        body = Review(SeasonGoal.Develop, 14, SeasonGoal.Develop, 18, 12, 0.5, 4, 5, -1);
        _out.WriteLine(body);
        Assert.Contains("is pleased: the regular season was 4 wins past the target, though the team missed March Madness", body);
    }

    // ---- letters

    /// <summary>H1019: the November report was about Durant and Brunson, whom no window can call.</summary>
    [Fact]
    public void The_report_before_a_window_is_about_the_men_it_can_call()
    {
        var s = Nba(134, "MIL");
        s.NationalJobState.Offers.Add(new NationalOffer("USA", NationalTeams.ByCode("USA")!.Name, 1, s.Today, s.Today.AddDays(14)));
        Assert.True(s.AcceptNationalOffer("USA"));
        var day = new DateOnly(2026, 11, 1);
        var nba = s.League.Teams.SelectMany(t => t.Roster).Select(p => p.Name).ToHashSet();
        var twelve = NationalTeams.For(s, day, window: true).Single(t => t.Nation.Code == "USA").Squad;
        var hurt = twelve[0].Player; var old = hurt.Injury;
        try
        {
            hurt.Injury = new Injury { Name = "Sprained ankle", Occurred = day, ReturnDate = day.AddDays(40) };
            string body = s.NationalScoutingReport("USA", day)!, squad = body.Split("\n\n")[0], june = s.NationalScoutingReport("USA", new DateOnly(2027, 6, 1))!;
            _out.WriteLine(body);
            Assert.Matches(@"^Your twelve for the window: \d+ of 12 fit", squad);
            Assert.Contains($"{hurt.Name} (", squad); Assert.Contains("back Dec 11", squad);   // a hurt man is still named
            Assert.DoesNotContain(nba, n => squad.Contains(n));
            Assert.StartsWith("Your twelve: ", june);
        }
        finally { hurt.Injury = old; }
    }

    /// <summary>H1022: eight applications on one day were eight messages.</summary>
    [Fact]
    public void A_days_applications_are_one_message()
    {
        var s = Nba(9, "BOS");
        s.Fire();
        foreach (var t in s.League.Teams.Where(t => t != s.HumanTeam).OrderBy(t => s.JobPrestige(t)).Take(3).ToList()) s.CoachLeaves(t, "fired");
        var open = s.Job.Vacancies.Where(v => v.Status == "open").Take(3).ToList();
        Assert.Equal(3, open.Count);
        Assert.Null(s.Apply(open[0].TeamId));
        Assert.Single(s.Inbox, m => m.Title == $"Application sent: {s.FindTeam(open[0].TeamId)!.FullName}");
        foreach (var v in open.Skip(1)) Assert.Null(s.Apply(v.TeamId));
        var sent = Assert.Single(s.Inbox, m => m.Title.StartsWith("Application"));
        _out.WriteLine($"{sent.Title}\n{sent.Body}");
        Assert.Equal("Applications sent: 3 jobs", sent.Title);
        Assert.Equal(3, sent.Body.Split('\n').Length);
        Assert.All(open, v => Assert.Single(sent.Body.Split('\n'), l => l.StartsWith($"• {s.FindTeam(v.TeamId)!.FullName}: ")));
        Assert.Equal(s.Inbox.Count, s.Inbox.Select(m => m.Id).Distinct().Count());
        // Review: a club that has answered isn't told again on the same date (the steps of a summer can share one).
        open[0].Status = "rejected";
        s.CoachLeaves(s.League.Teams.First(t => t != s.HumanTeam && open.All(v => v.TeamId != t.Id)), "fired");
        var late = s.Job.Vacancies.First(v => v.Status == "open");
        Assert.Null(s.Apply(late.TeamId));
        Assert.Contains(s.Inbox, m => m.Title == $"Application sent: {s.FindTeam(late.TeamId)!.FullName}");
        Assert.Contains(s.Inbox, m => m.Title == "Applications sent: 3 jobs");
    }

    /// <summary>H1021, H1023.</summary>
    [Fact]
    public void Names_and_places_read_right()
    {
        var c = College(31, "Long Beach State");
        Assert.Equal("Long Beach State", c.HumanTeam.TheFullName); Assert.Equal("Long Beach State", c.HumanTeam.TheFullNameCap);
        _out.WriteLine(c.ScheduleLine());
        Assert.EndsWith("plan is on the Program page (Jobs & schedule).", c.ScheduleLine());
        Assert.DoesNotContain(c.Inbox, m => m.Body.Contains("the Long Beach State The Beach") || m.Body.Contains("the Board page"));
        var p = Nba(31, "MIL");
        Assert.Equal("the Milwaukee Bucks", p.HumanTeam.TheFullName);
        Assert.Equal("Board page", p.JobsPage);
    }

    /// <summary>H654: "Nothing urgent" beside "The board is losing patience", and beside four unhappy men.</summary>
    [Fact]
    public void The_assistant_never_says_nothing_is_wrong_when_something_is()
    {
        var s = Nba(31, "MIL");
        while (s.Today < new DateOnly(2026, 11, 20)) { Answer(s); s.AdvanceDay(); }
        foreach (var p in s.HumanTeam.Roster) p.Morale = 65;
        s.HumanTeam.Chemistry = 70; s.Job.Confidence = 70;
        Assert.Null(Assistant.Worry(s));
        s.HumanTeam.Roster[0].Morale = 20;
        Assert.Equal("a man is unhappy", Assistant.Worry(s));
        s.Job.Confidence = 20;
        Assert.Equal("the board is losing patience", Assistant.Worry(s));
        // Its cards gone quiet, the headline still says it.
        var progress = new GuideProgress { SeasonsPlayed = 1, DaysPlayed = 300 };
        foreach (var t in Assistant.Tasks(s, GuideStage.Strategy, progress)) progress.Dismissed.Add(t.Key);
        string head = Assistant.Advise(s, "Home", GuideLevel.StrategyOnly, progress).Headline;
        _out.WriteLine(head);
        Assert.Equal("Nothing holds the game, but the board is losing patience.", head);
    }

    // ---- pages

    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly (double W, double H, double Scale)[] Sizes = { (1480, 900, 1), (1280, 800, 1), (1280, 800, 1.3) };

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"b4-{name}.png"));
    }
    private static void WithWindow(GameSession s, Action<MainWindow, MainViewModel> body, double width, double height, double scale)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = width, Height = height };
            window.Show(); vm.AttachSession(s); window.ApplyScale(scale); window.Width = width; window.Height = height; Settle(window);
            body(window, vm);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    /// <summary>H512: one scroll area a page. H608: the legend's words are the page's word. H653: a short goal. H663, H654: Leagues and the button.</summary>
    [AvaloniaFact]
    public void The_pages_of_a_pro_season()
    {
        var s = Nba(31, "MIL");
        while (s.Today < new DateOnly(2027, 1, 20)) { Answer(s); s.AdvanceDay(); }
        s.Job.Confidence = 22;
        s.Job.Current!.PromoteNote = "win the Great Lakes division and go straight back up";
        foreach (var (w, h, k) in Sizes) WithWindow(s, (win, vm) =>
        {
            string at = $"{w}-{k * 100:0}";
            foreach (var page in new[] { "Home", "Board", "Tactics", "Squad", "Leagues" })
            {
                vm.Navigate(page); Settle(win); Shot(win, $"{page}-{at}");
                var shell = win.FindControl<ScrollViewer>("PageScroll")!;
                _out.WriteLine($"{at} {page}: shell {shell.Extent.Height:0} of {shell.Viewport.Height:0}");
                if (page is "Home" or "Board" or "Tactics") Assert.True(shell.Extent.Height <= shell.Viewport.Height + 0.5, $"{page} at {at} scrolls twice");
            }
            vm.Navigate("Board"); Settle(win);
            var board = Assert.IsType<BoardViewModel>(vm.CurrentPage);
            string word = BoardViewModel.MoodNow(s).Label;
            _out.WriteLine($"{word} | {string.Join(" | ", board.ZoneKeys.Select(z => z.Text))} | {string.Join(" | ", board.HsArcs.Select(a => a.Tip))}");
            Assert.All(board.ZoneKeys.Take(2), z => Assert.Contains(word, z.Text));
            Assert.All(board.HsArcs.Take(2), a => Assert.Contains(word, a.Tip));
            var goal = board.BoardTiles.Single(t => t.Key == "SEASON GOAL");
            Assert.Equal("Go straight back up", goal.Value); Assert.StartsWith("Win the Great Lakes division", goal.Tip);
            vm.Navigate("Leagues"); Settle(win);
            var tabs = win.GetVisualDescendants().OfType<TabControl>().First(x => x.IsEffectivelyVisible && x.Items.OfType<TabItem>().Any(i => Equals(i.Header, "Schedule & results")));
            tabs.SelectedIndex = 1; Settle(win); Shot(win, $"Leagues-schedule-{at}");
            var cut = win.GetVisualDescendants().OfType<TeamLink>().Where(x => x.Trim && x.IsEffectivelyVisible && x.Team != null)
                .Where(x => x.GetVisualDescendants().OfType<TextBlock>().First() is var tb && tb.TextLayout.TextLines[0].HasCollapsed).Select(x => x.Team!.FullName).Distinct().ToList();
            _out.WriteLine($"{at} cut: {string.Join(", ", cut)}");
            Assert.True(cut.Count <= (k > 1 ? 4 : 0), string.Join(", ", cut));   // at large text the longest may end in "…", with a tooltip
        }, w, h, k);
    }

    /// <summary>H448: the name, the bar and the grade side by side, however long the name. H512 on Program.</summary>
    [AvaloniaFact]
    public void The_grades_on_a_college_page()
    {
        var s = College(77, "Providence");
        while (s.Today < new DateOnly(2026, 11, 20)) { Answer(s); s.AdvanceDay(); }
        s.HumanTeam.Roster[0].LastName = "Hutchinson-Alexander";
        foreach (var (w, h, k) in Sizes) WithWindow(s, (win, vm) =>
        {
            vm.Navigate("Program"); Settle(win);
            var card = win.GetVisualDescendants().OfType<Border>().First(b => b.Name == "ProgramAcademics");
            card.BringIntoView(); Settle(win); Shot(win, $"Program-{w}-{k * 100:0}");
            var shell = win.FindControl<ScrollViewer>("PageScroll")!;
            Assert.True(shell.Extent.Height <= shell.Viewport.Height + 0.5, "Program scrolls twice");
            var names = card.GetVisualDescendants().OfType<PlayerLink>().ToList();
            Assert.NotEmpty(names);
            foreach (var n in names)
            {
                var row = (Grid)n.GetVisualParent()!; var bar = row.GetVisualDescendants().OfType<ProgressBar>().Single(); var gpa = row.Children.OfType<TextBlock>().Single();
                double R(Control c) => Avalonia.VisualExtensions.TranslatePoint(c, new Avalonia.Point(c.Bounds.Width, 0), row)!.Value.X;
                double L(Control c) => Avalonia.VisualExtensions.TranslatePoint(c, default, row)!.Value.X;
                var label = n.GetVisualDescendants().OfType<TextBlock>().First();
                Assert.True(R(label) <= L(bar) + 0.5, $"{n.Player!.Name} runs over his bar at {w}/{k}: {R(label):0} > {L(bar):0}");
                Assert.True(R(bar) <= L(gpa) + 0.5, $"{n.Player!.Name}'s bar runs over his grade at {w}/{k}");
                Assert.False(label.TextLayout.TextLines.Any(l => l.HasCollapsed), $"{n.Player!.Name} is cut at {w}/{k}");
            }
        }, w, h, k);
    }

    /// <summary>H654: "The season is held: sign 1 more" under a button that said "Start new season"; and the panel names the button.</summary>
    [AvaloniaFact]
    public void A_held_summers_button_says_what_it_waits_for()
    {
        var s = Nba(31, "MIL");
        while (s.Phase != SessionPhase.Offseason) { Answer(s); s.AdvanceDay(); }
        WithWindow(s, (win, vm) =>
        {
            int guard = 0;
            while (s.Offseason?.Phase != OffseasonPhase.FreeAgency && guard++ < 10) { Answer(s); s.AdvanceOffseason(); }
            foreach (var p in s.MyExpiring.ToList()) s.HumanTeam.Roster.Remove(p);
            s.Delegated.Signings = false;
            while (s.HumanTeam.Roster.Count > 8) s.HumanTeam.Roster.RemoveAt(s.HumanTeam.Roster.Count - 1);
            Answer(s); vm.RefreshHeader();
            Assert.NotNull(s.SeasonStartHold()); Assert.False(s.SummerStopDue);
            _out.WriteLine(vm.ContinueText);
            Assert.Equal($"Sign {s.MyRosterShort} first", vm.ContinueText);
            // The lines that name the button follow it, whichever is filled first.
            foreach (var t in Assistant.Tasks(s, GuideStage.Strategy, AppSettings.Current.GuideProgress).ToList()) AppSettings.Current.GuideProgress.Dismissed.Add(t.Key);
            vm.Guide.Refresh(); Assert.DoesNotContain("Nothing needs you", vm.Guide.NoTasksText);
            Assert.DoesNotContain("Nothing urgent", vm.Guide.Headline);
            s.Delegated.Signings = true; vm.RefreshHeader();
            Assert.DoesNotContain(" first", vm.ContinueText); Assert.EndsWith(vm.PlayOnLine, vm.Guide.NoTasksText);
            vm.ContinueText = "Play Sep 5"; Assert.EndsWith("Press \"Play Sep 5\" when you're ready.", vm.Guide.NoTasksText); Assert.Equal("Press \"Play Sep 5\" when you're ready.", vm.PlayOnLine);
            vm.ContinueText = "Continue (1 day)"; Assert.Equal("Press Continue when you're ready.", vm.PlayOnLine);
        }, 1280, 800, 1);
    }
}
