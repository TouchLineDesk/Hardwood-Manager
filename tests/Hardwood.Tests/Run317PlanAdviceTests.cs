using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 317 (H350, H348's labels; panel: Jess): day one's Tactics showed OFFENCE FIT 100 and DEFENCE FIT 88 in green, a
/// GAME PLAN box reading "Disadvantage" and "Big disadvantage" in red, and an assistant's pick that wasn't in use, with
/// nothing saying which to trust. The GAME PLAN box now gives one instruction (<see cref="PlanAdvice"/>) with a "› Use it"
/// press; with the assistant setting the plan before tip-off its lines read his plan; the bars' tooltips say they rate
/// talent against an average rotation and how much of ROLES FIT is the roles you chose.
/// </summary>
[Collection("SharedUiState")]
public class Run317PlanAdviceTests
{
    private readonly ITestOutputHelper _out;
    public Run317PlanAdviceTests(ITestOutputHelper o) => _out = o;

    private static TacticSetup Card(string key, OffensiveSystem s, DefensiveScheme d, double fit, double edge, bool pick) =>
        new(key, key == "plan" ? "Game plan: 76ers" : "Best fit", "", s, d, 99, 50, 50, 50, 50, fit, fit, edge, pick);

    [Fact]
    public void The_advice_says_one_thing_from_the_cards_model()
    {
        var fit = Card("fit", OffensiveSystem.Motion, DefensiveScheme.Drop, 0.9, -0.05, false);
        var plan = Card("plan", OffensiveSystem.PaceAndSpace, DefensiveScheme.SwitchEverything, 0.8, 0.03, true);
        var cards = new List<TacticSetup> { fit, plan };
        var t = new Tactic { System = OffensiveSystem.Motion, Scheme = DefensiveScheme.Drop };

        // No game: nothing to say.
        Assert.Equal(PlanAdviceKind.None, PlanAdvice.For(cards, t, fit.Value, false, null).Kind);
        // The plan in use rates below the pick: one press to switch, the numbers in the tooltip.
        var a = PlanAdvice.For(cards, t, fit.Value, false, "PHI");
        Assert.Equal(PlanAdviceKind.UsePick, a.Kind);
        Assert.Same(plan, a.Pick);
        Assert.Contains("PHI", a.Tip);
        Assert.Contains($"{Math.Round(plan.Value * 100) - Math.Round(fit.Value * 100):0} points better", a.Tip);
        // Two plans that round to the same card points: no switch offered (review: "rates 100 … your plan rates 100. Press › Use it").
        Assert.Equal(PlanAdviceKind.Holds, PlanAdvice.For(cards, t, (Math.Round(plan.Value * 100) + 0.3) / 100, false, "PHI").Kind);
        // Out of work: nothing to press, nothing said.
        Assert.Equal(PlanAdviceKind.None, PlanAdvice.For(cards, t, fit.Value, false, "PHI", null, employed: false).Kind);
        // A plan that rates the same card points as the pick holds up.
        double samePoints = (Math.Round(plan.Value * 100) - 0.3) / 100;
        Assert.Equal(PlanAdviceKind.Holds, PlanAdvice.For(cards, t, samePoints, false, "PHI").Kind);
        Assert.Contains("level with", PlanAdvice.For(cards, t, samePoints, false, "PHI").Tip);
        // The pick's system and scheme with other sliders isn't the pick (the card's IN USE rule): it holds, no tick.
        t.System = plan.System; t.Scheme = plan.Scheme; t.Pace = 108;
        Assert.Equal(PlanAdviceKind.Holds, PlanAdvice.For(cards, t, plan.Value, false, "PHI").Kind);
        // Running the pick: a tick, and the fit-outweighs line only when its matchup is poor.
        plan.ApplyTo(t);
        var inUse = PlanAdvice.For(cards, t, plan.Value, false, "PHI");
        Assert.Equal(PlanAdviceKind.InUse, inUse.Kind);
        Assert.DoesNotContain("outweighs", inUse.Tip);
        var poor = new List<TacticSetup> { fit, plan with { Edge = -0.05 } };
        Assert.Contains("outweighs", PlanAdvice.For(poor, t, plan.Value, false, "PHI").Tip);
        // The assistant sets the plan before tip-off: say so, whatever is saved.
        Assert.Equal(PlanAdviceKind.TipOff, PlanAdvice.For(cards, t, 0, true, "PHI").Kind);
        // Every instruction is short.
        foreach (var x in new[] { a, inUse, PlanAdvice.For(cards, t, 0, true, "PHI") }) Assert.True(x.Text.Split(' ').Length <= 4, x.Text);
    }

    [AvaloniaFact]
    public void Day_one_tactics_gives_one_instruction_and_the_press_follows_it()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var problems = new List<string>();
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var sink = new BugFinder.BindingSink();
            Avalonia.Logging.Logger.Sink = sink;
            Control Part(string name) => w.GetVisualDescendants().OfType<Control>().First(b => b.Name == name);

            int switched = 0, careers = 0;
            foreach (var (label, seed, college) in new[] { ("spurs", 2026UL, false), ("pro77", 77UL, false), ("college", 2026UL, true) })
            {
                var (probe, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
                int id = college ? world.College!.Programs.First(t => t.FullName.StartsWith("Clemson")).Id
                    : probe.Teams.OrderByDescending(t => QuickSim.Strength(t)).First().Id;   // the finder's nba-contender
                var s = GameSession.NewGame(seed, id, null);
                vm.AttachSession(s);
                w.Width = 1480; w.Height = 900; Settle();
                vm.Navigate("Tactics"); ((TacticsViewModel)vm.CurrentPage!).SelectedTab = TacticsViewModel.RolesTab; Settle();   // TX1: run 306's page is the Roles & plans tab
                var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                var tac = s.HumanTeam.Tactic;
                careers++;
                _out.WriteLine($"{label} {s.HumanTeam.Name}: fits {t.OffenceFitText}/{t.DefenceFitText}/{t.RolesFitText}; attack {t.OurAttackEdge}, defend {t.TheirAttackEdge}; advice {t.Advice.Kind} \"{t.AdviceText}\" — {t.AdviceTip}");
                _out.WriteLine($"  roles tip: {t.RolesTip}");

                // Day one has a game: the box says one thing, and it is shown.
                Assert.NotEqual(PlanAdviceKind.None, t.Advice.Kind);
                Assert.True(Part("PlanAdvice").IsEffectivelyVisible);
                Assert.Contains("% of the minutes are in each player's best role", t.RolesTip);
                // The contradiction Jess saw: a red Attack or Defend line next to an unused assistant's pick never stands
                // without an instruction to use it (or a reason not to).
                bool red = t.OurAttackEdge.Contains("isadvantage") || t.TheirAttackEdge.Contains("isadvantage");
                var pickCard = t.Setups.First(c => c.Recommended);
                if (red && !pickCard.Active) Assert.Contains(t.Advice.Kind, new[] { PlanAdviceKind.UsePick, PlanAdviceKind.Holds });
                Assert.Equal(t.Advice.Kind == PlanAdviceKind.UsePick, Part("UsePick").IsEffectivelyVisible);

                Check(w, $"{label} 1480", problems); Snap(w, $"run317-advice-{label}-1480");
                w.Width = 1280; w.Height = 800; w.ApplyScale(1.3); Settle();
                Check(w, $"{label} 1280 at 130%", problems); Snap(w, $"run317-advice-{label}-1280-130");
                w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();

                if (t.Advice.Kind == PlanAdviceKind.UsePick)
                {
                    var pick = t.Advice.Pick!;
                    double before = t.Setups[0].CurrentEdge;
                    ((Button)Part("UsePick")).Command!.Execute(null); Settle();
                    switched++;
                    Assert.Equal(pick.System, tac.System); Assert.Equal(pick.Scheme, tac.Scheme);
                    Assert.Equal(PlanAdviceKind.InUse, t.Advice.Kind);
                    Assert.False(Part("UsePick").IsEffectivelyVisible);
                    Assert.True(t.Setups.First(c => c.Recommended).Active);
                    _out.WriteLine($"  pressed › Use it: attack {t.OurAttackEdge}, defend {t.TheirAttackEdge}; edge {before:0.000} → {pick.Edge:0.000}");
                    // A side of the pick still red is named in the tick's tooltip, not left as a contradiction.
                    if (t.OurAttackEdge.Contains("isadvantage")) Assert.Contains("Attack is still a disadvantage", t.AdviceTip);
                    else if (t.TheirAttackEdge.Contains("isadvantage")) Assert.Contains("Defend is still a disadvantage", t.AdviceTip);
                }

                // The assistant plans every game: the lines read his plan (the one played at tip-off), and the box says so.
                t.AssistantPlans = true; Settle();
                Assert.Equal(PlanAdviceKind.TipOff, t.Advice.Kind);
                var next = s.NextMyGame!;
                var (ps, pd) = CoachAi.PlanFor(s.HumanTeam, next.Opponent, next.Date, college);
                Assert.Equal(ps, t.PlannedSystem); Assert.Equal(pd, t.PlannedScheme);
                var read = MatchupRead.Of(s.HumanTeam, next.Opponent, next.Date, college);
                Assert.Equal(MatchupRead.Words(read.Attack(ps)), t.OurAttackEdge);
                Assert.Equal(MatchupRead.Words(read.Defence(pd)), t.TheirAttackEdge);
                Assert.StartsWith("The assistant's", t.OurAttack);
                Assert.False(Part("UsePick").IsEffectivelyVisible);
                t.AssistantPlans = false; Settle();
                Assert.NotEqual(PlanAdviceKind.TipOff, t.Advice.Kind);
            }
            _out.WriteLine($"careers {careers}, switched by one press {switched}");
            Assert.Empty(sink.Errors);
        }
        finally
        {
            Avalonia.Logging.Logger.Sink = oldSink;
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
