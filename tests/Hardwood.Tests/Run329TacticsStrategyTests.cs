using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// TX1 (run 329, Danny's Dec 4 tactics redo, `claude/team-overview-tactics-design.md`): the Tactics page's new Strategy
/// tab. The new levers are saved (null when Normal, so untouched tactics save as before), the defensive read-outs come
/// from the scheme's engine numbers, and the old page lives on the "Roles &amp; plans" tab.
/// </summary>
public class Run329TacticsStrategyTests
{
    private readonly ITestOutputHelper _out;
    public Run329TacticsStrategyTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void Levers_are_null_until_moved_and_back_to_null_at_normal()
    {
        var t = new Tactic();
        Assert.Null(t.Levers);
        string before = System.Text.Json.JsonSerializer.Serialize(t);
        Assert.DoesNotContain("Levers", before);
        Assert.DoesNotContain("Assignments", before);
        // Review (PR #404): a get-only property is written too; an untouched tactic writes exactly the keys it always had.
        Assert.DoesNotContain("PickAndRoll", SaveJson(t));
        Assert.Equal(new[] { "Auto", "System", "Scheme", "Roles", "StarStopperId", "DoubleStar", "FullCourtPress", "Presets", "LateGamePreset", "RecentSystems",
                "HalftimeAdjust", "AssistantPlans", "RecentSchemes", "Pace", "ThreePointEmphasis", "CrashGlass", "DefensiveAggression", "StarUsage" }.OrderBy(k => k),
            System.Text.Json.JsonDocument.Parse(SaveJson(t)).RootElement.EnumerateObject().Select(p => p.Name).OrderBy(k => k));

        t.SetLever(LocationLever.Corner3, 2);
        t.SetLever(PossessionLever.PostUp, -2);
        t.SetPickAndRoll(1);
        t.SetAssignment(7, DefAssignment.FreeSafety);
        Assert.Equal(2, t.Lever(LocationLever.Corner3));
        Assert.Equal(-2, t.Lever(PossessionLever.PostUp));
        Assert.Equal(1, t.PickAndRollStep);
        Assert.Equal(DefAssignment.FreeSafety, t.AssignmentOf(7));
        t.SetLever(LocationLever.Post, 9);   // clamped to Strong
        Assert.Equal(2, t.Lever(LocationLever.Post));

        var back = System.Text.Json.JsonSerializer.Deserialize<Tactic>(System.Text.Json.JsonSerializer.Serialize(t))!;
        Assert.Equal(2, back.Lever(LocationLever.Corner3));
        Assert.Equal(-2, back.Lever(PossessionLever.PostUp));
        Assert.Equal(1, back.PickAndRollStep);
        Assert.Equal(DefAssignment.FreeSafety, back.AssignmentOf(7));

        foreach (var l in Enum.GetValues<LocationLever>()) t.SetLever(l, 0);
        t.SetLever(PossessionLever.PostUp, 0);
        t.SetPickAndRoll(0);
        t.SetAssignment(7, DefAssignment.HeadCoach);
        Assert.Null(t.Levers);
        Assert.Null(t.Assignments);
        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(t));

        // An older save's tactic (no lever fields) loads at Normal.
        var old = System.Text.Json.JsonSerializer.Deserialize<Tactic>("{\"Auto\":false,\"Pace\":101}")!;
        Assert.Null(old.Levers);
        Assert.Equal(0, old.Lever(PossessionLever.BallMovement));
        Assert.Equal(DefAssignment.HeadCoach, old.AssignmentOf(1));
    }

    /// <summary>The tactic as the save writes it (`SaveFile.ToJson`'s options: fields included).</summary>
    private static string SaveJson(Tactic t) => System.Text.Json.JsonSerializer.Serialize(t, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });

    [Fact]
    public void Defence_meters_follow_the_schemes_engine_numbers()
    {
        double R(DefenceProfile.Meter m, DefensiveScheme s, double agg = 50, bool press = false) => DefenceProfile.Read(m, s, agg, press);
        foreach (var s in Enum.GetValues<DefensiveScheme>())
            _out.WriteLine($"{s,-18} " + string.Join("  ", DefenceProfile.All.Select(m => $"{DefenceProfile.Name(m)} {R(m, s):0} {DefenceProfile.Word(R(m, s))}")));
        // The 2-3 zone packs the paint and gives up threes; man-to-man is the middle.
        Assert.True(R(DefenceProfile.Meter.Paint, DefensiveScheme.Zone23) > R(DefenceProfile.Meter.Paint, DefensiveScheme.Man) + 20);
        Assert.True(R(DefenceProfile.Meter.ThreeRisk, DefensiveScheme.Zone23) > R(DefenceProfile.Meter.ThreeRisk, DefensiveScheme.Man) + 20);
        Assert.Equal("Moderate", DefenceProfile.Word(R(DefenceProfile.Meter.Paint, DefensiveScheme.Man)));
        // The 1-3-1's corners are its hole.
        Assert.True(R(DefenceProfile.Meter.ThreeRisk, DefensiveScheme.Zone131) > R(DefenceProfile.Meter.ThreeRisk, DefensiveScheme.MatchUpZone));
        Assert.Equal("Extreme", DefenceProfile.Word(R(DefenceProfile.Meter.Switching, DefensiveScheme.SwitchEverything)));
        // Pressure follows the slider and the press.
        Assert.True(R(DefenceProfile.Meter.Pressure, DefensiveScheme.Man, 90) > R(DefenceProfile.Meter.Pressure, DefensiveScheme.Man, 10) + 50);
        Assert.True(R(DefenceProfile.Meter.Pressure, DefensiveScheme.Man, 50, true) > R(DefenceProfile.Meter.Pressure, DefensiveScheme.Man, 50));
        foreach (var s in Enum.GetValues<DefensiveScheme>())
        foreach (var m in DefenceProfile.All)
        foreach (var a in new[] { 0.0, 50, 100 })
            Assert.InRange(R(m, s, a, true), 0, 100);
    }

    [Fact]
    public void Levers_survive_a_save_and_reload_and_an_untouched_career_saves_none()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run329-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var s = GameSession.NewGame(2026, 5, path);
            Assert.All(s.League.Teams, t => Assert.Null(t.Tactic.Levers));
            var tac = s.HumanTeam.Tactic;
            tac.SetLever(LocationLever.AboveBreak3, -1);
            tac.SetLever(PossessionLever.DriveAndPass, 2);
            tac.SetPickAndRoll(-2);
            var five = s.HumanTeam.Roster.Take(2).ToList();
            tac.SetAssignment(five[0].Id, DefAssignment.BallHandler);
            tac.SetAssignment(five[1].Id, DefAssignment.Shooter);
            s.SaveNow();
            SqliteConnection.ClearAllPools();
            var back = GameSession.Load(path);
            var bt = back.HumanTeam.Tactic;
            Assert.Equal(-1, bt.Lever(LocationLever.AboveBreak3));
            Assert.Equal(2, bt.Lever(PossessionLever.DriveAndPass));
            Assert.Equal(-2, bt.PickAndRollStep);
            Assert.Equal(DefAssignment.BallHandler, bt.AssignmentOf(five[0].Id));
            Assert.Equal(DefAssignment.Shooter, bt.AssignmentOf(five[1].Id));
            Assert.All(back.League.Teams.Where(t => t.Id != back.HumanTeam.Id), t => { Assert.Null(t.Tactic.Levers); Assert.Null(t.Tactic.Assignments); });
            SqliteConnection.ClearAllPools();
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}

/// <summary>TX1: the Strategy tab on screen, for a pro club and a college program.</summary>
[Collection("SharedUiState")]
public class Run329TacticsStrategyUiTests
{
    private readonly ITestOutputHelper _out;
    public Run329TacticsStrategyUiTests(ITestOutputHelper o) => _out = o;

    [AvaloniaFact]
    public void The_tactics_page_opens_on_strategy_with_levers_meters_and_matchups()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var sink = new BugFinder.BindingSink();
            Avalonia.Logging.Logger.Sink = sink;
            Control? Part(string name) => w.GetVisualDescendants().OfType<Control>().FirstOrDefault(b => b.Name == name && b.IsEffectivelyVisible);

            foreach (var college in new[] { false, true })
            {
                int id = 5;
                if (college)
                {
                    var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
                    id = world.College!.Programs.First(t => t.FullName.StartsWith("Clemson")).Id;
                }
                var s = GameSession.NewGame(2026, id, null);
                vm.AttachSession(s);
                w.Width = 1480; w.Height = 900; Settle();
                vm.Navigate("Tactics"); Settle();
                var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                var tac = s.HumanTeam.Tactic;
                tac.Auto = false; tac.AssistantPlans = false;
                t.Refresh(); Settle();

                // Opens on Offence (run 348: three tabs as drawn): the chain, the coach strip, no rail; Defence has TX1's box.
                Assert.Equal(TacticsViewModel.StrategyTab, t.SelectedTab);
                foreach (var part in new[] { "AssistantToggle", "OffenceTab", "SystemCards", "PlayRows", "PaceSteps", "AdvancedLocation", "ShotsPanel", "MeansPanel" })
                    Assert.True(Part(part) != null, $"{part} should show on Offence");
                Assert.Null(Part("Rail"));
                t.SelectedTab = TacticsViewModel.DefenceTab; Settle();
                // Run 349: the Defence chain; TX1's box (meters, assignments) sits behind Advanced.
                foreach (var part in new[] { "SchemeCards", "PressureSteps", "PairRows" })
                    Assert.True(Part(part) != null, $"{part} should show on Defence");
                ((Expander)Part("AdvancedDefence")!).IsExpanded = true; Settle();
                foreach (var part in new[] { "DefenceStrategy", "DefenceMeters", "MatchupRows" })
                    Assert.True(Part(part) != null, $"{part} should show on Defence's Advanced");
                Assert.Equal(5, w.GetVisualDescendants().OfType<TextBlock>().Count(b => b.Name == "MeterWord" && b.IsEffectivelyVisible));
                Assert.Equal(new[] { "Post", "Midrange", "Corner 3", "Above-the-break 3" }, t.LocationRows.Select(r => r.Name));
                Assert.Equal(6, t.PossessionRows.Count);
                Assert.Equal(5, t.Meters.Count);
                Assert.All(t.LocationRows.Concat(t.PossessionRows).Append(t.PickAndRollRow!), r => Assert.Equal("Normal", r.Word));
                Assert.All(t.LocationRows, r => Assert.True(r.Enabled));   // TX2 (run 330): location plays
                Assert.All(t.PossessionRows.Append(t.PickAndRollRow!), r => Assert.True(r.Enabled));   // TX3 (run 331): possession and P&R play
                Assert.True(t.CanAssign);   // TX4 (run 333): the matchup assignments play
                ((Expander)Part("AdvancedDefence")!).IsExpanded = false; Settle();
                t.SelectedTab = TacticsViewModel.StrategyTab; Settle();
                Assert.Equal(7, w.GetVisualDescendants().OfType<TextBlock>().Count(b => b.Name == "PlayWord" && b.IsEffectivelyVisible));   // run 348: seven plays; the location dials sit behind Advanced
                t.SelectedTab = TacticsViewModel.DefenceTab; Settle();

                // TX3 (run 331): a Possession row now saves when pressed; back to Normal stores no levers again.
                var seg = t.PossessionRows[2].Segments[4];
                seg.Row.Pick(seg.Step);
                Assert.Equal(2, tac.Lever(PossessionLever.PostUp));
                seg.Row.Pick(0);
                Assert.Null(tac.Levers);

                // The matchups: the five starters, with the man across from each when a game is scheduled.
                Assert.Equal(5, t.AssignmentRows.Count);
                Assert.All(t.AssignmentRows, r => Assert.Equal(DefAssignment.HeadCoach, r.Selected!.Value));
                if (s.NextMyGame != null) Assert.Contains(t.AssignmentRows, r => r.Opponent != "—");
                _out.WriteLine($"{s.HumanTeam.Name}: " + string.Join(" | ", t.AssignmentRows.Select(r => $"{r.Pos} {r.Defender} v {r.Opponent}")));
                _out.WriteLine("  meters: " + string.Join(", ", t.Meters.Select(m => $"{m.Name} {m.Value:0} {m.Word}")));

                // The meters follow the scheme picked here.
                t.SelectedScheme = t.Schemes.First(o => o.Scheme == DefensiveScheme.Zone23); Settle();
                Assert.Equal(DefensiveScheme.Zone23, tac.Scheme);
                Assert.Equal(DefenceProfile.Word(DefenceProfile.Read(DefenceProfile.Meter.Paint, DefensiveScheme.Zone23, tac.DefensiveAggression, college && tac.FullCourtPress)),
                    t.Meters.First(m => m.Name == "Paint protection").Word);
                Assert.True(t.CanPickPlan);

                // Head coach control: with the assistant deciding, the pickers give way to his plan, and the profile line and
                // the meters read the scheme he'll play (review, PR #404: they read the saved one).
                t.LetAssistantDecide = true; Settle();
                Assert.True(tac.AssistantPlans);
                Assert.False(t.CanPickPlan);
                // Run 347: the pickers stay in view, locked, showing his plan (the amber banner names it).
                Assert.All(t.SchemeCards, c => Assert.False(c.Enabled));   // run 349: the scheme cards replace the picker
                Assert.NotNull(Part("AssistantBanner"));
                if (s.NextMyGame != null)
                {
                    Assert.StartsWith("Next game: ", t.AssistantPlanLine);
                    Assert.Equal(t.PlannedScheme, t.ShownScheme);
                    Assert.Equal(t.PlannedScheme, t.SelectedScheme!.Scheme);
                    Assert.Equal(t.PlannedSystem, t.SelectedSystem!.System);
                    Assert.Equal(DefenceProfile.Word(DefenceProfile.Read(DefenceProfile.Meter.Paint, t.PlannedScheme, tac.DefensiveAggression, college && tac.FullCourtPress)),
                        t.Meters.First(m => m.Name == "Paint protection").Word);
                }
                t.LetAssistantDecide = false; Settle();
                Assert.False(tac.AssistantPlans);
                Assert.All(t.SchemeCards, c => Assert.True(c.Enabled));
                Assert.Null(Part("AssistantBanner"));

                // Tactics delegated on Staff & Training (Auto): the switch shows on and can't be pressed off from here.
                tac.Auto = true; t.Refresh(); Settle();
                Assert.True(t.LetAssistantDecide);
                Assert.False(t.CanToggleAssistant);
                Assert.False(((Avalonia.Controls.Primitives.ToggleButton)Part("AssistantToggle")!).IsEnabled);
                t.LetAssistantDecide = false;
                Assert.True(tac.Auto); Assert.False(tac.AssistantPlans);
                tac.Auto = false; t.Refresh(); Settle();
                Assert.True(t.CanToggleAssistant);

                // Less text (danny-less-text-fm-layout-dec2): at most the system's and scheme's one-liners read as sentences.
                var sentences = Run306TacticsOverviewTests.Sentences(w);
                foreach (var x in sentences) _out.WriteLine("  sentence: " + x);
                Assert.True(sentences.Count <= 2, string.Join(" / ", sentences));

                // Roles & plans keeps run 306's page.
                t.ShowRolesTabCommand.Execute(null); Settle();
                Assert.True(Part("Rail") != null);
                Assert.True(Part("Squad") != null);
                Assert.Null(Part("OffenceTab"));
                t.ShowStrategyTabCommand.Execute(null); Settle();
                Assert.True(Part("OffenceTab") != null);

                // The tab stays as you left it for the session (as the guide does); the page first opens on Strategy.
                t.SelectedTab = TacticsViewModel.RolesTab;
                vm.Navigate("Home"); Settle(); vm.Navigate("Tactics"); Settle();
                Assert.Equal(TacticsViewModel.RolesTab, Assert.IsType<TacticsViewModel>(vm.CurrentPage).SelectedTab);
                t.SelectedTab = TacticsViewModel.StrategyTab; Settle();
            }
            Assert.True(sink.Errors.Count == 0, string.Join("\n", sink.Errors.Take(5)));
        }
        finally
        {
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
        }
    }

    [AvaloniaFact]
    public void Out_of_work_the_strategy_tab_shows_but_changes_nothing()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var s = GameSession.NewGame(2026, 5, null);
            vm.AttachSession(s);
            var tac = s.HumanTeam.Tactic;
            bool plans = tac.AssistantPlans;
            vm.Navigate("Tactics");
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            s.Fire();
            Assert.False(s.Employed);
            vm.AfterTick();
            // The page is closed out of work; the cached page can't write either, even if a control fires (H52).
            var t = (TacticsViewModel)vm.Page("Tactics");
            t.Refresh();
            Assert.False(t.Employed);
            Assert.False(t.CanPickPlan);
            t.LetAssistantDecide = !plans;
            Assert.Equal(plans, tac.AssistantPlans);
        }
        finally
        {
            window?.Close();
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
        }
    }
}
