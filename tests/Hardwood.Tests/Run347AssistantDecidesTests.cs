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
/// Run 347 (queue item 6 of `danny-build-the-mockups-first-dec5`, note `danny-assistant-decides-dec5` (2)): turning
/// "Assistant decides" on writes his plan for the next game into the page's controls (dimmed, locked, the amber banner
/// names it), keeps your own set-up, and the banner's two buttons give control back: keep his, or go back to mine.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run347AssistantDecidesTests
{
    private readonly ITestOutputHelper _out;
    public Run347AssistantDecidesTests(ITestOutputHelper output) => _out = output;

    private static void MakeItMine(Tactic t, Team team)
    {
        t.Auto = false; t.AssistantPlans = false; t.Own = null;
        t.System = OffensiveSystem.Isolation; t.Scheme = DefensiveScheme.Drop;
        t.Pace = 108; t.DefensiveAggression = 85; t.DoubleStar = true;
        t.SetLever(PossessionLever.PostUp, 2); t.SetLever(LocationLever.Corner3, -1); t.SetPickAndRoll(1);
        var p = team.Roster.OrderByDescending(x => x.CurrentAbility).First();
        t.SetAssignment(p.Id, DefAssignment.Shooter);
        t.StarStopperId = p.Id;
    }

    private static string Key(Tactic t) => $"{t.System}|{t.Scheme}|{t.Pace}|{t.DefensiveAggression}|{t.DoubleStar}|{t.StarStopperId}|"
        + System.Text.Json.JsonSerializer.Serialize(t.Levers) + "|" + System.Text.Json.JsonSerializer.Serialize(t.Assignments);

    [Fact]
    public void Hand_over_keeps_your_set_up_and_take_back_restores_it_exactly()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var team = s.HumanTeam; var t = team.Tactic;
        MakeItMine(t, team);
        string mine = Key(t);
        string untouched = System.Text.Json.JsonSerializer.Serialize(new Tactic());
        Assert.DoesNotContain("\"Own\"", untouched);   // an untouched tactic saves as before

        var next = s.NextMyGame!;
        CoachAi.HandOver(team, next.Opponent, next.Date);
        Assert.True(t.AssistantPlans);
        Assert.NotNull(t.Own);
        var (ps, pd) = CoachAi.PlanFor(team, next.Opponent, next.Date);
        Assert.Equal(ps, t.System); Assert.Equal(pd, t.Scheme);
        Assert.Equal(Paces.Nba, t.Pace); Assert.Equal(CoachAi.AssistantPressure, t.DefensiveAggression);
        Assert.Null(t.Levers); Assert.Null(t.Assignments);
        // Run 350: his star call is his (his Coaching rating can miss it): the same call the page and the tip-off read.
        var his = CoachAi.HisCall(team, next.Opponent, next.Date);
        Assert.Equal(his.Double, t.DoubleStar);
        Assert.Equal(his.Stopper, t.StarStopperId);

        // The save keeps your own set-up (JSON round trip), and a second hand-over keeps the first.
        var back = System.Text.Json.JsonSerializer.Deserialize<Tactic>(System.Text.Json.JsonSerializer.Serialize(t))!;
        Assert.NotNull(back.Own);
        CoachAi.HandOver(team, next.Opponent, next.Date);
        CoachAi.TakeBack(team, next.Opponent, next.Date, keepHis: false);
        Assert.False(t.AssistantPlans); Assert.Null(t.Own);
        Assert.Equal(mine, Key(t));
        CoachAi.TakeBack(team, next.Opponent, next.Date, keepHis: false);   // nothing kept: nothing changes
        Assert.Equal(mine, Key(t));

        // Keep his: his plan stays as your starting point.
        CoachAi.HandOver(team, next.Opponent, next.Date);
        CoachAi.TakeBack(team, next.Opponent, next.Date, keepHis: true);
        Assert.False(t.AssistantPlans); Assert.Null(t.Own);
        Assert.Equal(ps, t.System); Assert.Equal(Paces.Nba, t.Pace); Assert.Null(t.Levers);

        // At tip-off the engine's own prepare writes the same plan the hand-over showed.
        MakeItMine(t, team);
        CoachAi.HandOver(team, next.Opponent, next.Date);
        string shown = Key(t);
        CoachAi.Prepare(team, next.Opponent, next.Date);
        Assert.Equal(shown, Key(t));

        // Review: leaving the club takes your kept set-up with you.
        s.Fire();
        Assert.False(t.AssistantPlans); Assert.Null(t.Own);
    }

    [AvaloniaFact]
    public void Assistant_decides_moves_the_page_and_the_banner_gives_control_back()
    {
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            foreach (var college in new[] { false, true })
            {
                int id = 5;
                if (college)
                {
                    var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
                    id = world.College!.Programs.First(t => t.FullName.StartsWith("Clemson")).Id;
                }
                var path = Path.Combine(Path.GetTempPath(), $"hw-run347-{Guid.NewGuid():N}.hwsave");
                var s = GameSession.NewGame(2026, id, path);
                vm.AttachSession(s);
                Settle(window);
                var team = s.HumanTeam; var tac = team.Tactic;
                MakeItMine(tac, team);
                if (college) tac.Pace = 98;   // run 374: 108 is past college's fastest (a reload brings it onto the scale)
                string mine = Key(tac);
                vm.Navigate("Tactics"); Settle(window);
                var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                t.Refresh(); Settle(window);
                Control? Part(string name) => window.GetVisualDescendants().OfType<Control>().FirstOrDefault(b => b.Name == name && b.IsEffectivelyVisible);
                Assert.Null(Part("AssistantBanner"));
                Assert.Null(Part("TeamSwitch"));   // no national job: no switch
                Assert.Equal(OffensiveSystem.Isolation, t.SelectedSystem!.System);
                Assert.True(t.PossessionRows.First(r => r.Name == TacticLevers.Name(PossessionLever.PostUp)).Step == 2);

                // On: his plan in every control, locked, lightly dimmed; the banner names it.
                ((Avalonia.Controls.Primitives.ToggleButton)Part("AssistantToggle")!).IsChecked = true; Settle(window);
                Assert.True(tac.AssistantPlans);
                var next = s.NextMyGame!;
                var (ps, pd) = CoachAi.PlanFor(team, next.Opponent, next.Date, college);
                Assert.Equal(ps, t.SelectedSystem!.System); Assert.Equal(pd, t.SelectedScheme!.Scheme);
                Assert.Equal(college ? Paces.College : Paces.Nba, t.Pace); Assert.Equal(CoachAi.AssistantPressure, t.Aggression);
                Assert.All(t.LocationRows.Concat(t.PossessionRows).Append(t.PickAndRollRow!), r => { Assert.Equal(0, r.Step); Assert.False(r.Enabled); });
                Assert.All(t.AssignmentRows, r => Assert.Equal(DefAssignment.HeadCoach, r.Selected!.Value));
                Assert.False(t.CanAssign);
                // Run 348: the Offence tab's system cards, plays and pace steps are the locked controls now.
                Assert.All(window.GetVisualDescendants().OfType<Button>().Where(b => b.Name is "SystemCard" or "PaceStep" or "PlayPlus" or "PlayMinus"), b => Assert.False(b.IsEnabled));
                Assert.Equal(t.LockedReason, ToolTip.GetTip(window.GetVisualDescendants().OfType<Button>().First(b => b.Name == "PaceStep")));
                Assert.Equal(0.85, Part("SystemCards")!.Opacity, 3);
                Assert.NotNull(Part("AssistantBanner"));
                var line = ((TextBlock)Part("AssistantBannerText")!).Text!;
                Assert.Contains(Hardwood.Core.Model.Systems.Name(ps), line);
                Assert.Contains(Hardwood.Core.Model.Systems.Name(pd), line);
                Assert.NotNull(Part("TakeControlMine")); Assert.NotNull(Part("TakeControlHis"));
                // Review: the page's other plan buttons are held too (a preset or a setup card can't change his plan).
                Assert.False(((Button)Part("AssistantButton")!).IsEnabled);
                var before = Key(tac);
                t.AssistantSetup();
                if (t.Setups.Count > 0) t.ApplySetup(t.Setups[0].Setup);
                Assert.Equal(before, Key(tac));
                _out.WriteLine($"{team.Name}: {line}");
                Shots(window, college ? "college-assistant" : "pro-assistant");

                // The save keeps it through a reload: the page shows his plan, and "go back to mine" still works.
                s.SaveNow();
                var s2 = GameSession.Load(path);
                vm.AttachSession(s2); Settle(window);
                vm.Navigate("Tactics"); Settle(window);
                t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                tac = s2.HumanTeam.Tactic;
                Assert.True(tac.AssistantPlans); Assert.NotNull(tac.Own);
                Assert.True(t.HasOwnSetup);

                // Go back to mine: everything you had, unlocked.
                ((Button)Part("TakeControlMine")!).Command!.Execute(null); Settle(window);
                Assert.False(tac.AssistantPlans); Assert.Null(tac.Own);
                // (the stopper is kept by id; the reloaded roster has the same ids)
                Assert.Equal(mine, Key(tac));
                Assert.Equal(OffensiveSystem.Isolation, t.SelectedSystem!.System);
                Assert.All(window.GetVisualDescendants().OfType<Button>().Where(b => b.Name is "SystemCard" or "PaceStep"), b => Assert.True(b.IsEnabled));
                Assert.Null(Part("AssistantBanner"));
                Assert.Equal(1.0, Part("SystemCards")!.Opacity, 3);

                // On again, then "keep his": his plan stays, unlocked.
                t.LetAssistantDecide = true; Settle(window);
                ((Button)Part("TakeControlHis")!).Command!.Execute(null); Settle(window);
                Assert.False(tac.AssistantPlans); Assert.Null(tac.Own);
                Assert.Equal(ps, tac.System); Assert.Equal(pd, tac.Scheme); Assert.Null(tac.Levers);
                Assert.True(t.CanPickPlan);

                // Delegated to the staff (Auto): the banner says so and offers no button (it's turned off on Staff & Training).
                tac.Auto = true; t.Refresh(); Settle(window);
                Assert.NotNull(Part("AssistantBanner"));
                Assert.StartsWith("Your staff run the tactics", t.AssistantBannerLine);
                Assert.Null(Part("TakeControlHis"));
                tac.Auto = false;
            }
        });
    }

    private void Shots(MainWindow window, string tag)
    {
        foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
        {
            window.Width = width; window.ApplyScale(scale); Settle(window);
            var problems = LayoutCheck.Scan(window);
            if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(dir, $"run347-{tag}-{width}-{scale * 100:0}.png"));
            }
            Assert.True(problems.Count == 0, $"{tag} {width}/{scale}:\n" + string.Join("\n", problems));
        }
        window.Width = 1480; window.ApplyScale(1.0); Settle(window);
    }

    private static void Run(Action<MainWindow> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            body(window);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 4; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
