using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 543 (Danny's `danny-match-screen-dec24`, slice 2, with `danny-match-clarity-dec24`): the quick controls: a sub, a
/// plan, the offence, the defence or a matchup in two clicks, each with its reason, and what has happened since.</summary>
[Collection(SharedUiState.Name)]
public class Run543QuickControlTests
{
    private readonly ITestOutputHelper _out;
    public Run543QuickControlTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private void WithGame(Action<MainWindow, LiveGameViewModel, GameSimulator.LiveGame, Action, Action<string>> body, int seed = 314)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var s = GameSession.NewGame(2026, 5, null);
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s);
            var us = s.HumanTeam; var them = s.League.Teams.First(t => t.Abbreviation == (us.Abbreviation == "DAL" ? "BOS" : "DAL"));
            us.Tactic.Presets.Clear();
            us.Tactic.Presets.Add(new TacticPreset { Name = "Protect the lead", System = OffensiveSystem.Motion, Scheme = DefensiveScheme.Zone23, Pace = us.Tactic.Pace - 6, DefensiveAggression = 35 });
            var game = new GameSimulator().StartLive(us, them, s.League.Rules, (ulong)seed, s.Today);
            var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
            vm.InLiveGame = true; vm.CurrentPage = page;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name)
            {
                if (Dir is not { } dir) return;
                Directory.CreateDirectory(dir); Settle(); w.CaptureRenderedFrame()?.Dispose();
                using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run543-{name}.png"));
            }
            Settle(); page.SkipBoardsCommand.Execute(null); Settle();
            body(w, page, game, Settle, Shot);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    /// <summary>Play until a possession has just begun to be drawn.</summary>
    private static void NextTrip(LiveGameViewModel page) { var was = page.Script; while (page.Script == null || ReferenceEquals(page.Script, was)) page.Play(0.25); }

    [AvaloniaFact]
    public void A_sub_goes_in_from_two_clicks_and_can_be_called_off()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            while (game.Result.Elapsed < 420) page.Play(0.25);
            NextTrip(page);
            page.OpenQuick("sub");
            Assert.True(page.QuickOpen && page.QuickRows.Count == 5 && !page.CanQuickBack);
            shot("sub-out");
            page.QuickRows[0].Pick.Execute(null);
            Assert.NotNull(page.QuickMan);
            var man = page.QuickMan!;
            Assert.True(page.QuickRows.Count >= 5);
            // The best first, and every tag has its reason.
            var order = page.QuickRows.Select(r => r.Tag switch { "Good" => 0, "OK" => 1, "Poor" => 2, _ => 9 }).ToList();
            Assert.Equal(order.OrderBy(x => x), order);
            Assert.All(page.QuickRows, r => Assert.True(r.Why.StartsWith("He is ") && r.Why.EndsWith("."), r.Why));
            shot("sub-in");
            var pick = page.QuickRows[0];
            var floor = (game.Result.Home.Team == page.Us ? game.HomeOnCourt : game.AwayOnCourt).ToList();
            pick.Pick.Execute(null);
            if (!floor.Contains(man)) { Assert.StartsWith("Too late", page.Status); return; }
            Assert.False(page.QuickOpen); Assert.True(page.SubWaiting, page.Status);
            Assert.Equal("Starts on the next trip", Assert.Single(page.SinceRows).Line);
            shot("sub-waiting");
            page.CancelSubCommand.Execute(null);
            Assert.False(page.SubWaiting || page.HasSubChip); Assert.Empty(page.SinceRows);
            Assert.False(page.LineupEdited);
            // Ask again and let it happen.
            page.PickOnCourt(man);
            if (page.QuickMan == man)
            {
                page.QuickRows[0].Pick.Execute(null); Assert.True(page.SubWaiting);
                NextTrip(page); settle();
                Assert.False(page.SubWaiting);
                Assert.DoesNotContain(man, page.Script!.Players);
            }
        });
    }

    [AvaloniaFact]
    public void The_plan_the_offence_and_the_defence_change_for_this_game_and_count_what_happens()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            var t = page.Us.Tactic;
            var before = TacticPreset.From(t, "x");
            while (game.Result.Elapsed < 300) page.Play(0.25);
            NextTrip(page);
            page.OpenQuick("offence"); shot("offence");
            Assert.Equal(6, page.QuickRows.Count);
            Assert.Equal(Systems.Name(t.System), Assert.Single(page.QuickRows, r => r.On).Label);
            Assert.All(page.QuickRows.Where(r => !r.On), r => Assert.True((r.Tag is "Good" or "OK" or "Poor" || page.QuickNote.Contains("is your best choice")) && r.What.Length > 0 && r.Why.Length > 0));
            foreach (var r in page.QuickRows) _out.WriteLine($"{r.Label}: {r.Tag}. {r.What} {r.Why}");
            var next = page.QuickRows.First(r => !r.On);
            next.Pick.Execute(null);
            Assert.Equal(next.Label, Systems.Name(t.System));
            Assert.False(page.QuickOpen);
            // The count starts with the first trip played under it, and matches the plays drawn.
            Assert.Equal("Starts on the next trip", page.SinceRows[0].Line);
            NextTrip(page);
            Assert.Equal("Starts on the next trip", page.SinceRows[0].Line);
            int trips = 0, points = 0;
            int Ours(Hardwood.Core.Presentation.Choreography c) => c.Sample(0) is var f && page.Us == page.HomeTeam ? f.HomeScore : f.AwayScore;
            for (int i = 0; i < 9; i++)
            {
                var c = page.Script!; bool ours = c.HomeOffense == (page.HomeTeam == page.Us);
                int was = Ours(c);
                NextTrip(page);
                int now = Ours(page.Script!);
                if (ours) { trips++; points += now - was; }
            }
            Assert.Equal($"{Hardwood.Core.Presentation.GameCalls.Pts(points)} in {trips} {(trips == 1 ? "trip" : "trips")}", page.SinceRows[0].Line);

            page.OpenQuick("defence"); shot("defence");
            Assert.Equal(4, page.QuickRows.Count);
            page.QuickRows.First(r => !r.On && r.Label != Systems.Name(DefensiveScheme.Zone23)).Pick.Execute(null);
            Assert.Equal(2, page.SinceRows.Count);

            page.OpenQuick("plan"); shot("plan");
            Assert.Equal(new[] { "Your plan before the tip", "Protect the lead" }, page.QuickRows.Select(r => r.Label));
            page.QuickRows[1].Pick.Execute(null);
            Assert.Equal((OffensiveSystem.Motion, DefensiveScheme.Zone23, 35), (t.System, t.Scheme, t.DefensiveAggression));
            page.OpenQuick("plan"); Assert.True(page.QuickRows[1].On);
            // A zone has no matchups, and the page says so.
            page.OpenQuick("matchup"); Assert.Empty(page.QuickRows); Assert.Contains("2-3 zone", page.QuickNote); shot("matchup-zone");
            page.OpenQuick("plan"); page.QuickRows[0].Pick.Execute(null);
            Assert.Equal(before.System, t.System); Assert.Equal(before.Pace, t.Pace);
            page.OpenQuick("plan"); page.QuickRows[1].Pick.Execute(null);
            page.SimToEndCommand.Execute(null); page.ClearShouts();
            Assert.False(page.QuickOpen);
            Assert.Equal((before.System, before.Scheme, before.Pace, before.DefensiveAggression, before.CrashGlass), (t.System, t.Scheme, t.Pace, t.DefensiveAggression, t.CrashGlass));
        });
    }

    [AvaloniaFact]
    public void A_click_on_a_player_opens_the_control_about_him_at_every_size()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            var view = w.GetVisualDescendants().OfType<LiveGameView>().Single(v => v.IsEffectivelyVisible);
            T Get<T>(string n) where T : Control => view.FindControl<T>(n)!;
            var court = Get<MatchCourt>("Match");
            void Clean(string tag) { settle(); var bad = LayoutCheck.Scan(w).Select(x => $"{tag}: {x}").ToList(); shot(tag); Assert.True(bad.Count == 0, string.Join("\n", bad)); }
            page.Us.Tactic.Scheme = DefensiveScheme.Man;
            while (game.Result.Elapsed < 700) page.Play(0.25);
            NextTrip(page); settle();
            void Click(Player p)
            {
                var f = page.MatchFrame!; int i = Array.IndexOf(f.Who, p);
                var (s, o) = MatchCourt.Fit(court.Bounds.Size, court.Reserve);
                var at = court.TranslatePoint(new Point(o.X + f.Players[i].X * s, o.Y + f.Players[i].Y * s), w)!.Value;
                w.MouseDown(at, Avalonia.Input.MouseButton.Left); w.MouseUp(at, Avalonia.Input.MouseButton.Left); settle();
            }
            // Men a few feet apart are told apart.
            foreach (var p in page.MatchFrame!.Who)
            {
                page.CloseQuick(); settle(); Click(p);
                Assert.Same(p, page.QuickMan);
                Assert.Equal(page.Us.Roster.Contains(p) ? "sub" : "matchup", page.Quick);
            }
            page.CloseQuick();
            var man = page.MatchFrame!.Who.First(p => !page.Us.Roster.Contains(p));
            page.PickOnCourt(man); settle();
            Assert.Equal(5, page.QuickRows.Count); Assert.True(page.QuickRows[0].On);
            shot("matchup-who");
            string takes = page.QuickRows[1].Label;
            page.QuickRows[1].Pick.Execute(null); Assert.Contains("takes", page.Status);
            page.OpenQuick("matchup"); page.PickOnCourt(man);
            Assert.Equal(takes, page.QuickRows[0].Label);

            page.CallTimeoutCommand.Execute(null); Assert.True(page.TimeoutWaiting);
            page.CancelTimeoutCommand.Execute(null); Assert.True(page.CanCallTimeout && !page.TimeoutWaiting);

            foreach (var (width, height, scale) in new[] { (1480.0, 900.0, 1.0), (1280.0, 800.0, 1.0), (1280.0, 800.0, 1.3) })
            {
                w.ApplyScale(scale); w.Width = width; w.Height = height; settle(); settle();
                foreach (var v in new[] { "court", "coach" })
                {
                    page.SetView(v);
                    foreach (var q in new[] { "sub", "offence", "defence", "plan", "matchup" })
                    {
                        page.CloseQuick(); page.OpenQuick(q); Clean($"{q}-{v}-{width}-{scale * 100:0}");
                        if (q is "sub" or "matchup") { page.QuickRows[0].Pick.Execute(null); Clean($"{q}2-{v}-{width}-{scale * 100:0}"); }
                    }
                    page.CloseQuick();
                }
                // Everything waiting at once is the longest bar.
                page.SetView("court"); page.CallTimeoutCommand.Execute(null); page.OpenQuick("sub"); page.QuickRows[0].Pick.Execute(null); page.QuickRows[0].Pick.Execute(null);
                Clean($"waiting-{width}-{scale * 100:0}");
                Assert.True(Get<Control>("StatusBox").Bounds.Width > 180, $"room for the status line at {width}/{scale}: {Get<Control>("StatusBox").Bounds.Width:0}");
                page.CancelTimeoutCommand.Execute(null); if (page.SubWaiting) page.CancelSubCommand.Execute(null);
            }
            // Without the reasons the choices are still told apart.
            page.OpenQuick("offence"); page.Explain = false; Assert.All(page.QuickRows, r => Assert.True(!r.HasWhy && !r.HasWhat && r.HasTag));
            Assert.False(AppSettings.Load().MatchExplain);
        });
    }

    [AvaloniaFact]
    public void The_counts_follow_what_is_really_being_played()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            var t = page.Us.Tactic; t.Scheme = DefensiveScheme.Man;
            void Take(string control, Func<QuickChoice, bool> which) { page.OpenQuick(control); page.QuickRows.First(r => !r.On && which(r)).Pick.Execute(null); }
            string[] Names() => page.SinceRows.Select(r => r.Name).ToArray();
            while (game.Result.Elapsed < 300) page.Play(0.25);
            NextTrip(page);
            // A matchup runs beside the defence; a new defence, wherever it was picked, ends the last one's count.
            Take("defence", r => r.Label == "Drop coverage" || r.Label == Systems.Name(DefensiveScheme.Drop));
            page.PickOnCourt(page.MatchFrame!.Who.First(p => !page.Us.Roster.Contains(p))); page.QuickRows[1].Pick.Execute(null);
            Assert.Equal(page.Status.Contains("takes") ? 2 : 1, page.SinceRows.Count);
            page.Open("calls"); page.PlanStep = TacticsViewModel.DefenceTab;
            page.LiveRows[0].Choices.First(c => c.Label == Systems.Name(DefensiveScheme.SwitchEverything)).Pick();
            Assert.Equal(Systems.Name(DefensiveScheme.SwitchEverything), Names()[0]); Assert.DoesNotContain(Systems.Name(DefensiveScheme.Drop), Names());
            // A whole plan ends both ends' counts, and a new offence ends the plan's.
            Take("plan", r => r.Label == "Protect the lead"); Assert.Contains("Protect the lead", Names()); Assert.DoesNotContain(Systems.Name(DefensiveScheme.SwitchEverything), Names());
            Take("offence", r => r.Label == Systems.Name(OffensiveSystem.Isolation)); Assert.DoesNotContain("Protect the lead", Names());

            // The assistant's read takes the plan's place: its count ends.
            Assert.Contains(Systems.Name(OffensiveSystem.Isolation), Names());
            game.ApplyRead(page.Us, OffensiveSystem.Motion, DefensiveScheme.Man); NextTrip(page);
            Assert.DoesNotContain(Systems.Name(OffensiveSystem.Isolation), Names());

            // Calling off a second sub leaves the first, already on, in the list.
            Player? Sub()
            {
                page.OpenQuick("sub"); page.QuickRows.First(r => r.Enabled).Pick.Execute(null); var man = page.QuickMan;
                page.QuickRows[0].Pick.Execute(null);
                return page.SubWaiting ? man : null;
            }
            Player? first = null;
            for (int i = 0; i < 30 && (first = Sub()) == null; i++) NextTrip(page);
            Assert.NotNull(first); string row = Names()[0];
            NextTrip(page); Assert.False(page.SubWaiting);
            if (Sub() != null) { Assert.NotEqual(row, Names()[0]); page.CancelSubCommand.Execute(null); }
            Assert.Contains(row, Names());

            // A break card closes the control; opening one puts the card away.
            page.OpenQuick("sub"); page.ShowBreakCard(false); Assert.False(page.QuickOpen);
            page.OpenQuick("sub"); Assert.True(page.QuickOpen && !page.ShowBreak);
            page.CloseQuick();

            // On the last trip nothing more can be asked for.
            while (!game.Complete) page.StepOne();
            Assert.True(page.Complete); page.OpenQuick("sub"); Assert.False(page.QuickOpen);
        });
    }

    [AvaloniaFact]
    public void A_change_made_while_the_late_plan_is_on_waits_for_the_main_plan()
    {
        bool held = false, last = false;
        for (int seed = 1; seed <= 12 && !(held && last); seed++)
            WithGame((w, page, game, settle, shot) =>
            {
                var t = page.Us.Tactic; t.LateGamePreset = "Protect the lead";
                while (!game.Complete && !page.HasClutchChip) page.StepOne();
                if (game.Complete) return;
                NextOrEnd(page);
                string Pace() => page.SinceRows.First(r => r.Name == Systems.Name(OffensiveSystem.PaceAndSpace)).Line;
                if (page.HasClutchChip && !game.Complete)
                {
                    t.System = OffensiveSystem.Motion;
                    page.OpenQuick("offence"); Assert.Contains("late-game plan", page.QuickNote);
                    page.QuickRows.First(r => r.Label == Systems.Name(OffensiveSystem.PaceAndSpace)).Pick.Execute(null);
                    Assert.Equal("Waits for your main plan", Pace());
                    for (int i = 0; i < 4 && page.HasClutchChip && !game.Complete; i++) { NextOrEnd(page); if (page.HasClutchChip) { held = true; Assert.Equal("Waits for your main plan", Pace()); } }
                }
                while (!page.Complete)
                {
                    NextOrEnd(page);
                    if (game.Complete && !page.Complete) { last = true; page.OpenQuick("sub"); Assert.False(page.QuickOpen); Assert.StartsWith("Too late", page.Status); }
                }
            }, seed);
        Assert.True(held && last);
    }
    private static void NextOrEnd(LiveGameViewModel page) { var was = page.Script; while (!page.Complete && (page.Script == null || ReferenceEquals(page.Script, was))) page.Play(0.5); }

    [Fact]
    public void A_subs_words_agree_with_its_tag()
    {
        var rng = new Hardwood.Core.Rng(543);
        for (int i = 0; i < 5000; i++)
        {
            double N() => rng.NextGaussian(0, 1.5);
            var g = new LiveAdvice.SubGain(N(), N(), N(), N(), N(), N());
            string why = LiveGameViewModel.SubWhy(g);
            string[] good = { "a better", "better on", "fresher" }, bad = { "a worse", "worse on", "more tired" };
            if (LiveAdvice.Tag(g.Total) == AdviceTag.Good) Assert.Contains(good, x => why.Contains(x));
            if (LiveAdvice.Tag(g.Total) == AdviceTag.Poor) Assert.Contains(bad, x => why.Contains(x));
        }
        Assert.Equal("He is much the same player.", LiveGameViewModel.SubWhy(new(0.2, -0.3, 0, 0, 0.1, 0.4)));
    }

    [Fact]
    public void The_reasons_put_what_decides_it_first()
    {
        Assert.Equal("Suits your five better, but your team has run it less.", LiveGameViewModel.Because(4, new[] { "suits your five better" }, new[] { "your team has run it less" }, ""));
        Assert.Equal("Your team has run it less, but suits your five better.", LiveGameViewModel.Because(-4, new[] { "suits your five better" }, new[] { "your team has run it less" }, ""));
        Assert.Equal("Little in it.", LiveGameViewModel.Because(0, Array.Empty<string>(), Array.Empty<string>(), "little in it"));
        Assert.Equal((AdviceTag.Good, AdviceTag.Ok, AdviceTag.Poor), (LiveAdvice.Tag(LiveAdvice.Notable), LiveAdvice.Tag(0), LiveAdvice.Tag(-LiveAdvice.Notable)));
    }

    /// <summary>The advice reads the game and touches nothing: the same game with it asked for on every trip.</summary>
    [Fact]
    public void Asking_for_advice_changes_no_result()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var (a, b) = (s.League.Teams[0], s.League.Teams[9]);
        string Play(bool ask)
        {
            var g = new GameSimulator().StartLive(a, b, s.League.Rules, 543);
            while (g.Step())
                if (ask)
                {
                    var (x, y) = (FloorSide.Of(a, b, g.HomeOnCourt, g.EnergyOf, false), FloorSide.Of(b, a, g.AwayOnCourt, g.EnergyOf, false));
                    foreach (var o in Enum.GetValues<OffensiveSystem>()) LiveAdvice.Offence(x, y, b.Tactic.Scheme, a.Tactic.System, o, g.Config, false);
                    LiveAdvice.Sub(x, x.Five[0], a.Roster.First(p => !x.Five.Contains(p)), y, g.Config, false);
                }
            return string.Join("|", g.Log);
        }
        Assert.Equal(Play(false), Play(true));
    }
}
