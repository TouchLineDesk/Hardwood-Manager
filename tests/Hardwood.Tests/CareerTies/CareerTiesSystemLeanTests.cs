using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Career ties, step 6 (`docs/career-ties-plan.md`, "runs your system"): a head coach from your coaching tree, or a former
/// player of yours who coaches, leans to the system and scheme you ran when he was with you. The lean is kept on the tree's
/// branch and in the second-career book, set on his bench each day, and shown on the tree, the Legacy tab and his Team page.
/// </summary>
[Collection(SharedUiState.Name)]
public class CareerTiesSystemLeanTests
{
    private readonly ITestOutputHelper _out;
    public CareerTiesSystemLeanTests(ITestOutputHelper output) => _out = output;

    private static GameSession NewMason()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("George Mason"));
        return GameSession.NewGame(9, me.Id, null);
    }

    /// <summary>A computer program's bench, given to a branch of your tree (your assistant at Mason until spring 2028).</summary>
    private static Team Branch(GameSession s, OffensiveSystem sys, DefensiveScheme sch, string? program = "Duke")
    {
        var cw = s.World.College!;
        var t = cw.Programs.First(p => p != s.HumanTeam && p.FullName.StartsWith(program!));
        cw.MyCareer.Tree.Add(new TreeBranch { Name = t.CoachName, Year = 2028, FromProgramId = s.HumanTeam.Id, FromProgram = s.HumanTeam.FullName,
                                              ProgramId = t.Id, Program = t.FullName, System = sys, Scheme = sch });
        return t;
    }

    [Fact]
    public void Only_your_trees_benches_lean_and_their_plans_follow()
    {
        var s = NewMason();
        var cw = s.World.College!;
        s.SyncTreeLeans();
        Assert.DoesNotContain(cw.Programs, t => t.Lean != null);   // a new career has no tree: nobody leans

        var duke = Branch(s, OffensiveSystem.Motion, DefensiveScheme.Zone23);
        // A branch from before this build (no system kept) claims nothing.
        var old = cw.Programs.First(p => p != s.HumanTeam && p.FullName.StartsWith("Kansas"));
        cw.MyCareer.Tree.Add(new TreeBranch { Name = old.CoachName, Year = 2027, FromProgramId = s.HumanTeam.Id, FromProgram = s.HumanTeam.FullName, ProgramId = old.Id, Program = old.FullName });
        s.SyncTreeLeans();
        Assert.Equal((OffensiveSystem.Motion, DefensiveScheme.Zone23), (duke.Lean!.System, duke.Lean.Scheme));
        Assert.Null(old.Lean);
        Assert.Null(s.HumanTeam.Lean);
        Assert.Single(cw.Programs, t => t.Lean != null);
        Assert.StartsWith("Runs your Motion · 2-3 zone: he was your assistant at George Mason", s.LeanLine(duke));

        // He loses the bench: the lean goes with him.
        string keep = duke.CoachName; duke.CoachName = "Someone Else";
        s.SyncTreeLeans();
        Assert.Null(duke.Lean);
        duke.CoachName = keep; s.SyncTreeLeans();
        Assert.NotNull(duke.Lean);

        // Measured: every computer program's plan against one opponent, with no lean and with a lean to Motion and the 2-3.
        var opp = cw.Programs.First(p => p != s.HumanTeam && p != duke && p.FullName.StartsWith("Kentucky"));
        int sysBefore = 0, sysAfter = 0, schBefore = 0, schAfter = 0, n = 0;
        foreach (var t in cw.Programs.Where(p => p != s.HumanTeam && p != opp && p.Roster.Count >= 8))
        {
            var keepLean = t.Lean;
            t.Lean = null;
            var (a, b) = CoachAi.PlanFor(t, opp, s.Today, college: true);
            t.Lean = new CoachLean(OffensiveSystem.Motion, DefensiveScheme.Zone23, "x", "y");
            var (c, d) = CoachAi.PlanFor(t, opp, s.Today, college: true);
            t.Lean = keepLean;
            n++;
            if (a == OffensiveSystem.Motion) sysBefore++; if (c == OffensiveSystem.Motion) sysAfter++;
            if (b == DefensiveScheme.Zone23) schBefore++; if (d == DefensiveScheme.Zone23) schAfter++;
            // A lean never takes a bench off the leaned choice.
            if (a == OffensiveSystem.Motion) Assert.Equal(OffensiveSystem.Motion, c);
            if (b == DefensiveScheme.Zone23) Assert.Equal(DefensiveScheme.Zone23, d);
        }
        _out.WriteLine($"college programs {n}: Motion {sysBefore} -> {sysAfter}; 2-3 zone {schBefore} -> {schAfter}");
        Assert.True(sysAfter > sysBefore && schAfter > schBefore);
        Assert.True(sysAfter < n, "a roster that suits something else still overrules the lean");

        // The pros: every NBA bench against one opponent, leaning to Pick-and-roll heavy and drop coverage.
        var nbaOpp = s.League.Teams.First();
        int pb = 0, pa = 0, db = 0, da = 0, m = 0;
        foreach (var t in s.League.Teams.Where(x => x != nbaOpp && x.Roster.Count >= 8))
        {
            t.Lean = null;
            var (a, b) = CoachAi.PlanFor(t, nbaOpp, s.Today);
            t.Lean = new CoachLean(OffensiveSystem.PickAndRoll, DefensiveScheme.Drop, "x", "y");
            var (c, d) = CoachAi.PlanFor(t, nbaOpp, s.Today);
            t.Lean = null;
            m++;
            if (a == OffensiveSystem.PickAndRoll) pb++; if (c == OffensiveSystem.PickAndRoll) pa++;
            if (b == DefensiveScheme.Drop) db++; if (d == DefensiveScheme.Drop) da++;
        }
        _out.WriteLine($"pro benches {m}: Pick-and-roll {pb} -> {pa}; drop {db} -> {da}");
        Assert.True(pa >= pb && da >= db);
    }

    [Fact]
    public void A_former_player_keeps_what_you_ran_and_his_bench_leans_to_it()
    {
        var s = NewMason();
        var cw = s.World.College!; var me = s.HumanTeam;
        cw.MyCareer.Seasons.Add(new CoachSeason { Year = 2023, ProgramId = me.Id, Program = me.FullName, Wins = 20, Losses = 12, System = OffensiveSystem.PaceAndSpace, Scheme = DefensiveScheme.Man });
        cw.MyCareer.Seasons.Add(new CoachSeason { Year = 2024, ProgramId = me.Id, Program = me.FullName, Wins = 22, Losses = 10, System = OffensiveSystem.PaceAndSpace, Scheme = DefensiveScheme.MatchUpZone });
        cw.MyCareer.Seasons.Add(new CoachSeason { Year = 2025, ProgramId = me.Id, Program = me.FullName, Wins = 22, Losses = 10 }); // counted before this build
        var p = s.League.Teams.SelectMany(t => t.Roster).First();
        cw.Ties[p.Id] = new PlayerTie { State = "VA", ProgramId = me.Id, From = 2023, To = 2026 };
        var other = s.League.Teams.SelectMany(t => t.Roster).First(x => x != p); // never played for you
        s.League.Retired.Add(p); s.League.Retired.Add(other);
        var mine = new SecondCareer { PlayerId = p.Id, Name = p.Name, Retired = 2027 };
        var theirs = new SecondCareer { PlayerId = other.Id, Name = other.Name, Retired = 2027 };
        s.SecondCareerBook.People.Add(mine); s.SecondCareerBook.People.Add(theirs);
        s.KeepLeansOf(new[] { mine, theirs });
        // The seasons he played for you that kept what you ran: Pace and space both years; the later scheme on a tie.
        Assert.Equal((OffensiveSystem.PaceAndSpace, DefensiveScheme.MatchUpZone), (mine.LeanSystem, mine.LeanScheme));
        Assert.Equal("played for you at George Mason Patriots, 2023-26", mine.LeanFrom);
        Assert.Null(theirs.LeanSystem);

        // On a bench (a head coach): the bench leans; without a job, nothing does.
        var bench = s.League.Teams.First(t => t.Coach == null);
        string drawn = bench.CoachName;
        bench.CoachName = p.Name; mine.Job = "head coach"; mine.Role = "Head coach";
        s.SyncTreeLeans();
        Assert.Equal((OffensiveSystem.PaceAndSpace, DefensiveScheme.MatchUpZone), (bench.Lean!.System, bench.Lean.Scheme));
        // An NBA bench has no match-up zone: the scheme lean is simply not open to it (and not claimed), the system lean still is.
        Assert.DoesNotContain(DefensiveScheme.MatchUpZone, Tactics.Schemes(false));
        Assert.Equal("Runs your Pace and space: he played for you at George Mason Patriots, 2023-26.", s.LeanLine(bench));
        Assert.Equal(bench, s.LeanedBenchOf(p.Name));
        mine.Job = null;
        s.SyncTreeLeans();
        Assert.Null(bench.Lean);
        bench.CoachName = drawn;
    }

    [Fact]
    public void Your_plan_is_what_your_film_shows()
    {
        var s = NewMason();
        var t = s.HumanTeam.Tactic;
        t.RecentSystems.Clear(); t.RecentSchemes.Clear();
        t.System = OffensiveSystem.PostCentric; t.Scheme = DefensiveScheme.Zone131;
        Assert.Equal((OffensiveSystem.PostCentric, DefensiveScheme.Zone131), s.YourPlanNow());
        t.RecentSystems.AddRange(new[] { OffensiveSystem.Motion, OffensiveSystem.Isolation, OffensiveSystem.Motion, OffensiveSystem.Isolation });
        t.RecentSchemes.AddRange(new[] { DefensiveScheme.Man, DefensiveScheme.Man, DefensiveScheme.Zone23 });
        Assert.Equal((OffensiveSystem.Isolation, DefensiveScheme.Man), s.YourPlanNow()); // a tie: the latest; else the most run
    }

    [AvaloniaFact]
    public void The_tree_the_legacy_tab_and_his_team_page_say_so()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var s = NewMason();
            var duke = Branch(s, OffensiveSystem.Motion, DefensiveScheme.Zone23);
            s.SyncTreeLeans();
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s);

            vm.Navigate("Profile");
            var page = Assert.IsType<ProfileViewModel>(vm.CurrentPage);
            page.View = 1; Settle(w);
            var card = page.TreeCards.First(c => c.Name == duke.CoachName);
            Assert.Equal("Runs your Motion · 2-3 zone", card.Runs);
            Assert.Contains("lean to the system and scheme you ran", card.RunsTip);
            Assert.EndsWith("He takes your system with him.", page.TreeNote);
            Check(w, "1480 tree", "TreePanel", problems);
            Snap(w, "profile-tree-lean-1480");
            w.Width = 1280; Settle(w);
            Check(w, "1280 tree", "TreePanel", problems);

            var tv = new TeamViewModel(vm, duke);
            tv.Refresh();
            Assert.Contains(tv.OverviewInfo, x => x.Label == "Plays like you" && x.Value == "Motion · 2-3 zone");
            var mine = new TeamViewModel(vm, s.HumanTeam); mine.Refresh();
            Assert.DoesNotContain(mine.OverviewInfo, x => x.Label == "Plays like you");
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
        Assert.Empty(problems);
    }

    private static void Check(MainWindow w, string label, string panel, List<string> problems)
    {
        var b = w.GetVisualDescendants().OfType<Border>().Single(p => p.Name == panel);
        Assert.True(b.IsEffectivelyVisible);
        var sv = b.GetVisualAncestors().OfType<ScrollViewer>().First();
        if (b.TranslatePoint(new Point(0, 0), (Visual)sv.Content!) is { } at) sv.Offset = new Vector(0, Math.Max(0, at.Y - 8));
        Settle(w);
        foreach (var p in LayoutCheck.Scan(w)) problems.Add($"{label} | {p}");
    }

    private static void Settle(MainWindow w)
    {
        for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); }
    }

    private static void Snap(MainWindow w, string name)
    {
        Settle(w);
        if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } shots) return;
        Directory.CreateDirectory(shots);
        using var frame = w.CaptureRenderedFrame();
        frame?.Save(Path.Combine(shots, $"{name}.png"));
    }
}
