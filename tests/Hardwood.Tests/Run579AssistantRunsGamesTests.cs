using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>SA1 (run 579, `claude/danny-smarter-assistant-dec28.md`): one switch, "My assistant runs the games". One press hands everything over, one
/// takes it back with the coach's own plan and rotation, during a game too.</summary>
[Collection(SharedUiState.Name)]
public class Run579AssistantRunsGamesTests
{
    private readonly ITestOutputHelper _out;
    public Run579AssistantRunsGamesTests(ITestOutputHelper o) => _out = o;

    /// <summary>A coach with an opinion on everything the switch hands over.</summary>
    private static void SetOwn(GameSession s)
    {
        var team = s.HumanTeam; var t = team.Tactic;
        t.System = OffensiveSystem.Isolation; t.Scheme = DefensiveScheme.Drop; t.Pace = s.PaceNormalOf(team) + 5; t.DefensiveAggression = 70;
        t.ThreePointEmphasis = 30; t.CrashGlass = 70; t.StarUsage = 70; t.HalftimeAdjust = false; t.FullCourtPress = true;
        t.SetPickAndRoll(2); t.Roles[team.Roster[0].Id] = Role.FloorGeneral;
        t.Presets.Add(TacticPreset.From(t, "Late")); t.LateGamePreset = "Late";
        team.DepthChart = RotationViewModel.Suggest(team);
        (team.DepthChart.Starters[0], team.DepthChart.Starters[4]) = (team.DepthChart.Starters[4], team.DepthChart.Starters[0]);
    }
    /// <summary>All he had set; not the film and what the side has learned, which every game adds to whoever runs it.</summary>
    private static string Everything(Team t)
    {
        var x = SaveFile.FromJson<Tactic>(SaveFile.ToJson(t.Tactic))!;
        x.RecentSystems.Clear(); x.RecentSchemes.Clear(); x.SystemFamiliarity = x.SchemeFamiliarity = null;
        return SaveFile.ToJson(x) + RotationViewModel.ChartKey(t.DepthChart);
    }

    [Fact]
    public void One_press_hands_everything_over_and_one_takes_it_back()
    {
        var s = GameSession.NewGame(579, 5, null); var team = s.HumanTeam; var t = team.Tactic;
        Assert.False(s.AssistantRunsGames);                       // off unless the start asks for it (run 582: the start screen does)
        Assert.DoesNotContain("AssistantRuns\"", SaveFile.ToJson(t));
        SetOwn(s);
        string mine = Everything(team);

        s.HandOverGames();
        Assert.True(s.AssistantRunsGames && t.AssistantPlans && t.HalftimeAdjust);
        Assert.Null(team.DepthChart); Assert.Empty(t.Roles); Assert.Null(t.Levers); Assert.Null(t.LateGamePreset);
        Assert.Equal((50, 50, 50, 50, s.PaceNormalOf(team)), (t.ThreePointEmphasis, t.CrashGlass, t.StarUsage, t.DefensiveAggression, t.Pace));
        s.HandOverGames();                                         // a second press keeps the first set-up
        s.TakeBackGames();
        Assert.Equal(mine, Everything(team));

        // The plan was his already: the switch adds the rest, and all of it comes back.
        CoachAi.HandOver(team, s.NextClubGame!.Opponent, s.NextClubGame.Date);
        string planned = Everything(team);
        s.HandOverGames(); s.TakeBackGames();
        Assert.Equal(planned, Everything(team)); Assert.True(t.AssistantPlans);   // on and off: he plans, as before
        s.HandOverGames(); CoachAi.TakeBackGames(team, s.Today, planToo: true);    // "Me": the plan too
        Assert.Equal(mine, Everything(team));

        // Only the lineup and the rest back: he still plans.
        s.HandOverGames(); CoachAi.TakeBackGames(team, s.Today, planToo: false);
        Assert.True(t.AssistantPlans); Assert.False(t.AssistantRuns); Assert.NotNull(team.DepthChart); Assert.Equal(30, t.ThreePointEmphasis); Assert.Null(t.Own!.Games);
        CoachAi.TakeBack(team, null, s.Today, keepHis: false);
        Assert.Equal(mine, Everything(team));
    }

    [Fact]
    public void A_rotation_set_since_stays_and_a_kept_one_follows_the_roster()
    {
        var s = GameSession.NewGame(579, 5, null); var team = s.HumanTeam; SetOwn(s);
        s.HandOverGames();
        var set = team.DepthChart = RotationViewModel.Suggest(team);
        Assert.False(s.AssistantRunsGames); Assert.True(team.Tactic.AssistantRuns);   // the lineup is yours, the rest still his
        s.HandOverGames();
        Assert.True(s.AssistantRunsGames);
        s.TakeBackGames();
        Assert.Same(set, team.DepthChart);

        // A starter leaves and a star arrives while the assistant has it.
        s.HandOverGames();
        var gone = team.Roster.First(p => p.Id == set.Starters[1]); team.Roster.Remove(gone);
        var star = s.League.Teams.Where(x => x != team).SelectMany(x => x.Roster).MaxBy(p => p.CurrentAbility)!;
        s.League.Teams.First(x => x.Roster.Contains(star)).Roster.Remove(star); team.Roster.Add(star);
        s.TakeBackGames();
        var back = team.DepthChart!;
        Assert.DoesNotContain(gone.Id, back.Starters); Assert.False(back.MinutesTargets.ContainsKey(gone.Id));
        Assert.Equal(5, back.Starters.Distinct().Count()); Assert.All(back.Starters, id => Assert.Contains(team.Roster, p => p.Id == id));
        Assert.True(back.MinutesTargets.GetValueOrDefault(star.Id) > 0);
    }

    [Fact]
    public void He_plays_the_game_a_computer_coach_would()
    {
        var s = GameSession.NewGame(579, 5, null); var team = s.HumanTeam; SetOwn(s); team.Eye = null;
        var opp = s.NextClubGame!.Opponent; var on = s.NextClubGame.Date;
        s.HandOverGames();
        CoachAi.Prepare(team, opp, on, college: true);
        var t = team.Tactic; var his = (t.System, t.Scheme, t.StarStopperId, t.DoubleStar, t.FullCourtPress, t.Roles.Count);
        s.TakeBackGames(); team.DepthChart = null; t.Auto = true;
        CoachAi.Prepare(team, opp, on, college: true);
        Assert.Equal(his, (t.System, t.Scheme, t.StarStopperId, t.DoubleStar, t.FullCourtPress, t.Roles.Count));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void It_saves_and_an_old_ticked_box_loads_as_the_switch(bool chart)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run579-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(579, 5, path); var team = s.HumanTeam; SetOwn(s);
            string mine = Everything(team);
            s.HandOverGames(); s.SaveNow();
            var loaded = GameSession.Load(path);
            Assert.True(loaded.AssistantRunsGames);
            loaded.TakeBackGames();
            Assert.Equal(mine, Everything(loaded.HumanTeam));

            // Before the switch: Auto, with or without a rotation of your own.
            s.TakeBackGames(); team.Tactic.Auto = true; if (!chart) team.DepthChart = null;
            string rotation = RotationViewModel.ChartKey(team.DepthChart);
            s.SaveNow(); loaded = GameSession.Load(path); var t = loaded.HumanTeam.Tactic;
            Assert.False(t.Auto); Assert.True(t.AssistantPlans);
            Assert.Equal(!chart, loaded.AssistantRunsGames); Assert.Equal(!chart, t.AssistantRuns);
            Assert.Equal(!chart, t.HalftimeAdjust);                 // with your own rotation he only plans, and your "No" stands
            loaded.TakeBackGames();
            Assert.Equal(rotation, RotationViewModel.ChartKey(loaded.HumanTeam.DepthChart));
            Assert.Equal((false, 30, 70, 70, "Late"), (t.HalftimeAdjust, t.ThreePointEmphasis, t.CrashGlass, t.StarUsage, t.LateGamePreset));   // his choices were kept
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    /// <summary>Review: taking over in the first half, his own "Adjust at halftime? Yes" still brings the read, as it would without the switch.</summary>
    [AvaloniaFact]
    public void Taking_over_early_keeps_your_own_halftime_answer()
    {
        var s = GameSession.NewGame(579, 5, null); var team = s.HumanTeam; var opp = s.NextMyGame!.Opponent; SetOwn(s); team.Tactic.HalftimeAdjust = true;
        int plain = 0, taken = 0;
        foreach (bool over in new[] { false, true })
            for (ulong seed = 1; seed <= 6; seed++)
            {
                if (over) { s.HandOverGames(); CoachAi.Prepare(team, opp, s.Today); }
                var live = new GameSimulator().StartLive(team, opp, s.League.Rules, seed, s.Today);
                for (int i = 0; i < 10; i++) live.Step();
                if (over) { s.TakeBackGames(); live.PlanTakenBack(team); live.RefreshTargets(team); }
                while (live.Period < 3 && live.Step()) { }
                live.Step();                                       // the second half opens with the read on
                if (live.ReadInForce(team) != null) { if (over) taken++; else plain++; live.EndRead(team); }
            }
        Assert.True(plain > 0); Assert.Equal(plain, taken);
    }

    [Fact]
    public void It_goes_with_you_to_the_next_club()
    {
        foreach (bool runs in new[] { true, false })
        {
            var probe = GameSession.NewGame(2026, 1, null);
            var weakest = probe.League.Teams.OrderBy(t => probe.JobPrestige(t)).First().Id;
            var s = GameSession.NewGame(2026, weakest, null, coach: new Hardwood.Core.Jobs.Coach { FirstName = "Danny", LastName = "Garrett", Reputation = 95 });
            var old = s.HumanTeam;
            if (runs) s.HandOverGames();
            var bigger = s.League.Teams.OrderByDescending(t => s.JobPrestige(t)).First();
            s.CoachLeaves(bigger, "fired"); Assert.Null(s.Apply(bigger.Id));
            for (int i = 0; i < 10 && s.Job.Vacancies.Any(v => v.TeamId == bigger.Id && v.Status == "applied"); i++) s.AdvanceDay();
            Assert.Null(s.AcceptOffer(bigger.Id));
            Assert.Equal(bigger.Id, s.HumanTeam.Id);
            Assert.Equal(runs, s.AssistantRunsGames);
            Assert.False(old.Tactic.AssistantRuns || old.Tactic.AssistantPlans); Assert.True(old.Tactic.Auto); Assert.Null(old.Tactic.Own);
            var welcome = s.Inbox.Last(m => m.Title == $"Welcome to {bigger.TheFullName}");
            Assert.Equal(runs, welcome.Body.Contains("Your assistant runs the games here"));
        }
    }

    [Fact]
    public void A_nations_copy_for_one_game_knows_and_can_be_taken_back()
    {
        var s = GameSession.NewGame(579, 5, null); var team = s.HumanTeam; SetOwn(s);
        s.HandOverGames();
        var side = new Team { Id = -1, City = "X", Name = "", Abbreviation = "XXX", Division = "FIBA" };
        side.Roster.AddRange(team.Roster.Take(12));
        NationalSetup.Dress(side, new NationalSetup { Tactic = team.Tactic, Depth = team.DepthChart });
        Assert.True(side.AssistantRunsGames);
        CoachAi.TakeBackGames(side, s.Today);
        Assert.Equal(OffensiveSystem.Isolation, side.Tactic.System); Assert.NotNull(side.DepthChart);
        Assert.All(side.DepthChart!.Starters, id => Assert.Contains(side.Roster, p => p.Id == id));
        Assert.True(team.AssistantRunsGames);                     // the saved side is its own
    }

    [AvaloniaFact]
    public void The_pages_and_the_live_game_press_the_same_switch()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null; var problems = new List<string>();
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; window.Show();
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            Control? Part(string n) => w.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == n && c.IsEffectivelyVisible);
            void Look(string name)
            {
                foreach (var (wd, h, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.0), (1280, 800, 1.3) })
                {
                    w.ApplyScale(scale); w.Width = wd; w.Height = h; Settle();
                    problems.AddRange(LayoutCheck.Scan(w).Select(x => $"{name} {wd} {scale}: {x}"));
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } dir) continue;
                    Directory.CreateDirectory(dir);
                    using (w.CaptureRenderedFrame()) { }
                    using var frame = w.CaptureRenderedFrame(); frame?.Save(Path.Combine(dir, $"run579-{name}-{wd}-{scale * 100:0}.png"));
                }
                w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();
            }

            foreach (bool college in new[] { false, true })
            {
                int id = 5;
                if (college) { var (_, world) = RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim); id = world.College!.Programs.First(p => p.FullName.StartsWith("Clemson")).Id; }
                var s = GameSession.NewGame(2026, id, null); vm.AttachSession(s); Settle();
                var team = s.HumanTeam; SetOwn(s); string mine = Everything(team);

                // Tactics: on, and back.
                vm.Navigate("Tactics"); Settle(); var tp = (TacticsViewModel)vm.CurrentPage!;
                tp.WhoRow.Choices[2].PickCommand.Execute(null); Settle();
                Assert.True(s.AssistantRunsGames); Assert.Single(tp.WhoRow.Choices, c => c.On);
                Assert.Equal("Take the games back", ((Button)Part("TakeControlMine")!).Content);
                foreach (int step in new[] { 0, 1, 3 }) { tp.SelectedTab = step; Settle(); Assert.All(tp.StepRows.SelectMany(r => r.Choices).Where(c => c.Label != "More…" && c.Label != "Fewer"), c => Assert.False(c.Enabled, c.Label)); }
                tp.SelectedTab = 0; Settle();
                Look(college ? "tactics-college" : "tactics");
                vm.Navigate("Rotation"); Settle(); Assert.Contains("runs the games", ((RotationViewModel)vm.Page("Rotation")!).ModeLine);
                Look(college ? "rotation-college" : "rotation");
                // "Set it myself" there: the rotation you had is back, he goes on planning, and every page says so.
                var rot = (RotationViewModel)vm.Page("Rotation")!; string chart = RotationViewModel.ChartKey(team.Tactic.Own!.Games!.Depth);
                Assert.Contains("comes back", rot.ModeTip);
                // A slip and Reset: the switch is on again, and he still keeps your rotation.
                rot.NewVisit(); rot.Refresh(); rot.Rows.First(r => r.Minutes > 10).Minutes -= 3; Settle();
                Assert.False(team.Tactic.AssistantRuns); Assert.NotNull(team.DepthChart);
                rot.Reset(); Settle();
                Assert.True(s.AssistantRunsGames); Assert.Equal(chart, RotationViewModel.ChartKey(team.Tactic.Own!.Games!.Depth));
                rot.SwitchMode(); Settle();
                Assert.Equal(chart, RotationViewModel.ChartKey(team.DepthChart)); Assert.False(team.Tactic.AssistantRuns); Assert.True(team.Tactic.AssistantPlans);
                Assert.Contains("still sets the plan", rot.ModeLine); Look(college ? "rotation-yours-college" : "rotation-yours");
                vm.Navigate("Tactics"); Settle(); tp = (TacticsViewModel)vm.CurrentPage!;
                Assert.True(tp.WhoRow.Choices[1].On); Assert.False(tp.WhoRow.Choices[2].On);
                tp.TakeControlMineCommand.Execute(null); Settle(); Assert.Equal(mine, Everything(team));
                tp.WhoRow.Choices[2].PickCommand.Execute(null); Settle();
                ((Button)Part("TakeControlMine")!).Command!.Execute(null); Settle();
                Assert.Equal(mine, Everything(team)); Assert.Contains("rotation is back", tp.Status);

                // Staff & Training: the same switch.
                vm.Navigate("Staff & Training"); Settle(); var st = (StaffViewModel)vm.CurrentPage!;
                Assert.False(st.DelegateTactics);
                CoachAi.HandOver(team, null, s.Today, college, s.PaceNormalOf(team)); st.Refresh(); Settle();
                Assert.Contains("sets the plan for each opponent", st.DelegationNote);
                CoachAi.TakeBack(team, null, s.Today, keepHis: false); st.Refresh(); Settle();
                w.GetVisualDescendants().OfType<TabControl>().First(x => x.Items.OfType<TabItem>().Any(i => "Responsibilities".Equals(i.Header))).SelectedIndex = 
                    w.GetVisualDescendants().OfType<TabControl>().First(x => x.Items.OfType<TabItem>().Any(i => "Responsibilities".Equals(i.Header))).Items.OfType<TabItem>().ToList().FindIndex(i => "Responsibilities".Equals(i.Header));
                Settle();
                ((CheckBox)Part("RunsGamesCheck")!).IsChecked = true; Settle();
                Assert.True(s.AssistantRunsGames); Assert.Contains("runs the games", st.DelegationNote);
                Look(college ? "staff-college" : "staff");

                // A live game: his line has one button, and it takes the game back.
                var opp = s.NextMyGame!.Opponent;
                CoachAi.Prepare(team, opp, s.Today, college);
                var live = new GameSimulator().StartLive(team, opp, college ? Rules.College : s.League.Rules, 579, s.Today);
                var page = new LiveGameViewModel(vm, live, new());
                vm.InLiveGame = true; vm.CurrentPage = page; page.SkipBoardsCommand.Execute(null); Settle();
                for (int i = 0; i < 30; i++) page.StepOneCommand.Execute(null);
                Settle();
                Assert.True(page.AssistantRuns); Assert.Equal("Take over", page.BenchTip.Button);
                Assert.True(page.IsSubs); Assert.False(page.IsCalls);   // run 604: it opens on your players, not on the plan he runs
                Assert.Null(Part("TakeOverPanel"));
                Look(college ? "live-college" : "live");
                w.ApplyScale(1.3); w.Width = 1280; w.Height = 800; Settle();      // no bench row here: the panel has the button, whichever tab is open (run 604)
                Assert.False(page.BenchShown); Assert.True(page.IsSubs); Assert.NotNull(Part("TakeOverButton"));
                page.Open("calls"); Settle(); Assert.NotNull(Part("TakeOverButton")); Look((college ? "live-college" : "live") + "-tactics-130");
                w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();
                page.BenchTip.Go.Execute(null); Settle();
                Assert.False(s.AssistantRunsGames); Assert.False(page.AssistantRuns); Assert.NotEqual("Take over", page.BenchTip.Button);
                Assert.Contains("plan and rotation are back", page.Status);
                Assert.Equal(mine, Everything(team));
                page.SimToEndCommand.Execute(null); page.ClearShouts();
                Assert.Equal(mine, Everything(team));             // nothing of the night is left on it
                var own = new LiveGameViewModel(vm, new GameSimulator().StartLive(team, opp, college ? Rules.College : s.League.Rules, 604, s.Today), new());
                Assert.False(own.AssistantRuns); Assert.True(own.IsCalls);   // a coach who runs his own games still opens on Tactics
                vm.InLiveGame = false; vm.Navigate("Home"); Settle();
            }
            foreach (var x in problems) _out.WriteLine(x);
            Assert.Empty(problems);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
}
