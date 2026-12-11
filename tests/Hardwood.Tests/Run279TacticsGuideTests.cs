using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 279 (Danny's Dec 1 note `-tactics`): "tactics page, need a lot more guidance on how it works." The page gets a
/// "How tactics work" guide, each system's and scheme's matchups, what each slider does at its value, and the assistant's
/// pick with its reason. Every number is read from the constants the engine uses; these tests pin the claims to them.
/// </summary>
public class Run279TacticsGuideTests
{
    [Fact]
    public void The_guides_numbers_come_from_the_engines_constants()
    {
        var cfg = EngineConfig.Default;
        Assert.Equal(cfg.SystemFitLogit * 0.5, TacticsGuide.SystemFitSwing());
        Assert.Equal(4.0, TacticsGuide.Points(TacticsGuide.SystemFitSwing()));   // 0.16 logit on a 50% shot (D82 B: was 0.08)
        Assert.Equal(3.0, TacticsGuide.Points(TacticsGuide.BestMatchup(false))); // post-centric against switching, 0.06 × 2 (D82 B)
        Assert.Equal(0.12, TacticsGuide.BestMatchup(false), 6);
        Assert.Equal(0.06, TacticsGuide.BestMatchup(true), 6);                   // college keeps its old weight
        Assert.Equal(1.5, TacticsGuide.Points(TacticsGuide.RoleSwing()));
        Assert.True(TacticsGuide.SchemeFitSwing(true) < TacticsGuide.SchemeFitSwing(false));

        var pro = TacticsGuide.HowItWorks(false, 15);
        Assert.Equal(new[] { "What tactics change", "How fit is judged", "Matchups and film", "What your assistant does", "Late games" }, pro.Select(s => s.Heading));
        var all = string.Join(" ", pro.SelectMany(s => s.Lines));
        Assert.Contains("up to about 4 points of shooting percentage", all);   // D82 B (run 403): fit counts twice (was 2)
        Assert.Contains("Your Tactics attribute (15) scales the fit and matchup on your team's possessions by 1.25×", all);   // Coach.FitMultiplier
        Assert.Contains($"{CoachAi.FilmReadGames} games running", all);
        Assert.Contains("ability 150+", all);
        Assert.DoesNotContain("press", all);                                                   // the press is college only
        var college = string.Join(" ", TacticsGuide.HowItWorks(true, null).SelectMany(s => s.Lines));
        Assert.Contains($"turns the full-court press on only when your rotation suits it {CoachAi.PressFitToPress * 5:0.#} stars", college);
        Assert.DoesNotContain("Tactics attribute", college);
        Assert.Contains("college rotation", college);
        Assert.DoesNotContain("pros' scale", college);   // run 351: systems have college centres (Systems.OffCenterCollege)
        Assert.Contains("average college rotation", college);
    }

    [Fact]
    public void Slider_lines_say_what_the_engine_does_at_that_value()
    {
        // TryTurnover: pressure + (aggression − 50) / 25, times TurnoverSkillBeta.
        Assert.Contains("about +1.7 turnovers forced per 100 possessions", TacticsGuide.SliderLine(TacticsGuide.Slider.Aggression, 100));
        Assert.Contains("the usual pressure", TacticsGuide.SliderLine(TacticsGuide.Slider.Aggression, 50));
        // College games scale TurnoverSkillBeta by Rules.College's talent scale (1.9): review of PR #350.
        Assert.Contains("about +3.2 turnovers forced", TacticsGuide.SliderLine(TacticsGuide.Slider.Aggression, 100, college: true));
        // Rebound: (glass − 50) / 50 × 0.05.
        Assert.Contains("about +5 offensive rebounds per 100", TacticsGuide.SliderLine(TacticsGuide.Slider.CrashGlass, 100));
        Assert.Contains("about -2 offensive rebounds per 100", TacticsGuide.SliderLine(TacticsGuide.Slider.CrashGlass, 30));
        // PickZone: threes weighted by emphasis / 50.
        Assert.Contains("weigh 1.5× what they do at the middle", TacticsGuide.SliderLine(TacticsGuide.Slider.ThreeEmphasis, 75));
        // The possession clock: the average of both benches, plus the system's shift.
        Assert.Contains("+4 for pace and space", TacticsGuide.SliderLine(TacticsGuide.Slider.Pace, 100, OffensiveSystem.PaceAndSpace));
        Assert.Contains("+3 on their possessions while you press", TacticsGuide.SliderLine(TacticsGuide.Slider.Pace, 100, OffensiveSystem.Motion, true, true));
        Assert.DoesNotContain(" for ", TacticsGuide.SliderLine(TacticsGuide.Slider.Pace, 100, OffensiveSystem.Motion).Split("pace")[1].Split('.')[0]);
        Assert.StartsWith("Star usage (80): more shots", TacticsGuide.SliderLine(TacticsGuide.Slider.StarUsage, 80));
    }

    [Fact]
    public void Matchup_lines_follow_the_matchup_table()
    {
        Assert.Equal("Beats: switch everything. Struggles against: 2-3 zone, drop coverage.", TacticsGuide.MatchupLine(OffensiveSystem.PostCentric, false));
        Assert.Equal("Stops: post-centric, isolation. Beaten by: pick-and-roll heavy, motion, pace and space.", TacticsGuide.MatchupLine(DefensiveScheme.Zone23));
        Assert.StartsWith("No edge", TacticsGuide.MatchupLine(OffensiveSystem.Balanced, true));
        Assert.StartsWith("No edge", TacticsGuide.MatchupLine(DefensiveScheme.Man));
        // College adds the 1-3-1 and the match-up zone to what isolation struggles against.
        Assert.Contains("1-3-1 zone", TacticsGuide.MatchupLine(OffensiveSystem.Isolation, true));
        Assert.DoesNotContain("1-3-1 zone", TacticsGuide.MatchupLine(OffensiveSystem.Isolation, false));
    }

    [Fact]
    public void The_assistants_pick_is_what_set_up_for_me_sets()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var team = s.HumanTeam;
        string line = TacticsGuide.AssistantPick(CoachAi.Rotation(team, null), false);
        CoachAi.AssistantSetup(team);
        Assert.Contains($"suits {Systems.Name(team.Tactic.System).ToLower()}", line);
        Assert.Contains($"and {Systems.Name(team.Tactic.Scheme).ToLower()}", line);
        Assert.DoesNotContain("weakness", line);   // only a strength is given as the reason
    }
}

[Collection(SharedUiState.Name)]
public class Run279TacticsGuidePageTests
{
    private readonly ITestOutputHelper _out;
    public Run279TacticsGuidePageTests(ITestOutputHelper o) => _out = o;

    [AvaloniaFact]
    public void The_tactics_page_explains_itself_in_pro_and_college_careers()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        MainViewModel? vm0 = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var problems = new List<string>();
        try
        {
            var vm = vm0 = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var sink = new BugFinder.BindingSink();
            Avalonia.Logging.Logger.Sink = sink;

            foreach (var (label, college) in new[] { ("pro", false), ("college", true) })
            {
                int id = 5;
                if (college)
                {
                    var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
                    id = world.College!.Programs.First(t => t.FullName.StartsWith("Clemson")).Id;
                }
                vm.AttachSession(GameSession.NewGame(2026, id, null));
                w.Width = 1480; w.Height = 900; Settle();
                vm.Navigate("Tactics"); Settle();
                var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                // Run 306 (T1, Danny's "text everywhere"): the guide starts closed; "How it works" opens it.
                Assert.False(t.GuideOpen);
                Assert.Equal("How it works", t.GuideButton);
                t.ToggleGuideCommand.Execute(null); Settle();
                Assert.True(t.GuideOpen);
                Assert.Equal(5, t.Guide.Count);
                Assert.Equal(5, t.SliderLines.Count);
                Assert.True(t.HasAssistantPick);
                Assert.StartsWith("On paper this roster suits ", t.AssistantPickLine);
                Assert.NotEqual("", t.SystemMatchup);
                Assert.NotEqual("", t.SchemeMatchup);
                var guide = w.GetVisualDescendants().OfType<TextBlock>().First(b => b.Text == "How tactics work" && b.Classes.Contains("h2"));
                Assert.True(guide.IsEffectivelyVisible);
                foreach (var line in t.Guide.SelectMany(g => g.Lines).Append(t.AssistantPickLine).Concat(t.SliderLines)) _out.WriteLine(line);

                Check(w, $"{label} 1480", problems); Snap(w, $"run279-tactics-{label}-1480");
                w.Width = 1280; w.Height = 800; Settle();
                Check(w, $"{label} 1280", problems); Snap(w, $"run279-tactics-{label}-1280");
                w.ApplyScale(1.3); Settle();
                Check(w, $"{label} 1280 at 130%", problems); Snap(w, $"run279-tactics-{label}-1280-130");
                w.ApplyScale(1.0); Settle();

                // The button folds the guide away, and it stays folded when the page comes back.
                var toggle = w.GetVisualDescendants().OfType<Button>().First(b => Equals(b.Content, "Hide the guide"));
                toggle.Command!.Execute(null); Settle();
                Assert.False(t.GuideOpen);
                Assert.False(guide.IsEffectivelyVisible);
                Assert.Equal("How it works", t.GuideButton);
                vm.Navigate("Home"); Settle(); vm.Navigate("Tactics"); Settle();
                t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                Assert.False(t.GuideOpen);
                t.ToggleGuideCommand.Execute(null); Settle();
                Assert.True(t.GuideOpen);

                // A slider's line follows its value.
                t.Aggression = 100; Settle();
                Assert.Equal(TacticsGuide.SliderLine(TacticsGuide.Slider.Aggression, 100, college: college), t.SliderLines[3]);
                Assert.Contains(college ? "about +3.2 turnovers forced" : "about +1.7 turnovers forced", t.SliderLines[3]);
                t.GuideOpen = false;   // run 306: the next career starts with it closed again
            }
            Assert.Empty(sink.Errors);
        }
        finally
        {
            Avalonia.Logging.Logger.Sink = oldSink;
            if (vm0?.CurrentPage is TacticsViewModel open && open.GuideOpen) open.GuideOpen = false;   // run 306: leave the guide closed (its default) for other tests
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
        foreach (var x in problems) _out.WriteLine(x);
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
        using (w.CaptureRenderedFrame()) { }
        using var frame = w.CaptureRenderedFrame();
        frame?.Save(Path.Combine(dir, $"{name}.png"));
    }
}
