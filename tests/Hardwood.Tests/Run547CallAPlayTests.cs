using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 547 (Danny's `danny-match-screen-dec24`, slice 4): call a play. It is run on the next half-court trip, for the man it
/// is called for, from where that play shoots; the court draws it; and a game with none called is the game it always was.</summary>
[Collection(SharedUiState.Name)]
public class Run547CallAPlayTests
{
    private readonly ITestOutputHelper _out;
    public Run547CallAPlayTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static (GameSimulator.LiveGame Live, Team Us, Team Them) Game(ulong seed)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        return (new GameSimulator().StartLive(l.Teams[1], l.Teams[2], Rules.Nba, seed), l.Teams[1], l.Teams[2]);
    }
    private static string Print(GameResult r) => string.Join("|", r.Home.Lines.Concat(r.Away.Lines).Select(x => $"{x.Player.Id}:{x.Points},{x.FGA},{x.Assists},{x.OReb},{x.DReb},{x.Seconds:0.000}"));

    [Fact]
    public void With_no_play_called_or_one_called_off_the_game_is_the_same()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (plain, _, _) = Game(seed); plain.Finish();
            var (off, us, _) = Game(seed);
            do { off.RequestPlay(us, CalledPlay.Isolation, us.Roster.First(p => !off.Result.Home.LineFor(p).FouledOut)); Assert.NotNull(off.PlayPending(us)); off.CancelPlay(us); Assert.Null(off.PlayPending(us)); } while (off.Step());
            Assert.Equal(Print(plain.Result), Print(off.Result));
            Assert.Empty(off.Result.CalledPlays);
        }
    }

    [Fact]
    public void A_called_play_waits_for_a_half_court_trip_and_goes_to_its_man_from_its_own_spots()
    {
        var his = new Dictionary<CalledPlay, List<PlayEvent>>(); int calls = 0, got = 0, shots = 0, waited = 0, dropped = 0;
        foreach (var play in PlayCalling.All)
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var (live, us, _) = Game(seed);
            int turn = 0;
            while (!live.Complete)
            {
                bool ours = live.Result.HomeBall == true;
                bool brk = live.BreakNext;
                PlayRequest? asked = null;
                if (ours && ++turn % 6 == 0) { Assert.True(live.RequestPlay(us, play, live.HomeOnCourt[(turn / 6) % 5])); }
                asked = live.PlayPending(us);
                int before = live.Result.CalledPlays.Count, plays = live.Result.Plays.Count;
                live.Step();
                if (asked == null) { Assert.Equal(before, live.Result.CalledPlays.Count); continue; }
                if (!ours || brk) { Assert.Equal(before, live.Result.CalledPlays.Count); if (ours) { waited++; Assert.Equal(asked, live.PlayPending(us)); } live.CancelPlay(us); continue; }
                if (live.Result.CalledPlays.Count == before) { dropped++; live.CancelPlay(us); continue; }   // a foul to stop the clock, or he has gone off
                var r = live.Result.CalledPlays[^1];
                Assert.Equal((play, asked.Man, true), (r.Play, r.Man, r.Home));
                Assert.Null(live.PlayPending(us));
                calls++; if (r.Shot) shots++;
                var first = live.Result.Plays.Skip(plays).FirstOrDefault(e => e.Kind == PlayKind.Shot || e.Kind == PlayKind.Foul && e.Other != null);
                if (!r.GotIt) { if (r.Shot && first != null) { Assert.NotEqual(asked.Man, first.Kind == PlayKind.Shot ? first.Actor : first.Other); } continue; }
                got++;
                Assert.Equal(asked.Man, first!.Kind == PlayKind.Shot ? first.Actor : first.Other);
                if (!his.TryGetValue(play, out var list)) his[play] = list = new();
                list.Add(first);
            }
        }
        _out.WriteLine($"{calls} plays run, {shots} with a shot, {got} to him ({100.0 * got / shots:0}%); {waited} waited out a break, {dropped} dropped");
        foreach (var (p, l) in his) _out.WriteLine($"{p}: {l.Count} shots, threes {100.0 * l.Count(e => e.Zone.IsThree()) / l.Count:0}%, at the rim {100.0 * l.Count(e => e.Zone == ShotZone.Rim) / l.Count:0}%");
        Assert.InRange(got / (double)shots, 0.60, 0.76);
        Assert.True(waited > 0);
        double Threes(CalledPlay p) => his[p].Count(e => e.Zone.IsThree()) / (double)his[p].Count;
        Assert.True(Threes(CalledPlay.OffScreen) > 0.6 && Threes(CalledPlay.PostUp) < 0.12 && Threes(CalledPlay.BallScreen) < 0.45);
    }

    [Fact]
    public void A_call_that_cannot_be_run_is_dropped_and_says_why()
    {
        int threes = 0, off = 0, late = 0, needs = 0;
        for (ulong seed = 1; seed <= 400; seed++)
        {
            var (live, us, _) = Game(seed);
            while (!live.Complete)
            {
                bool ours = live.Result.HomeBall == true && !live.BreakNext;
                if (!ours) { live.Step(); continue; }
                bool bench = live.Result.Elapsed is > 600 and < 660;
                bool need = live.Period >= 4 && live.Clock <= 26 && live.Clock > 0 && live.HomeScore - live.AwayScore == -3;
                if (!bench && !need) { live.Step(); continue; }
                var man = bench ? us.Roster.First(p => !live.HomeOnCourt.Contains(p) && live.Result.Home.LineFor(p) != null) : live.HomeOnCourt[0];
                var play = need && ++needs % 2 == 0 ? CalledPlay.OffScreen : CalledPlay.PostUp;
                if (!live.RequestPlay(us, play, man)) { live.Step(); continue; }
                int before = live.Result.CalledPlays.Count;
                live.Step();
                bool ran = live.Result.CalledPlays.Count > before;
                if (bench) { Assert.False(ran); Assert.Equal(PlayLoss.OffTheFloor, live.PlayLost(us)); off++; }
                else if (play == CalledPlay.PostUp) { Assert.False(ran); if (live.PlayPending(us) == null) { Assert.Equal(PlayLoss.NeedThree, live.PlayLost(us)); threes++; } }
                else if (ran) late++;
                live.CancelPlay(us);
            }
        }
        _out.WriteLine($"{off} for a man off the floor, {threes} when a three was needed, {late} off a screen then");
        Assert.True(off > 0 && threes > 0 && late > 0);
    }

    [Fact]
    public void The_defence_remembers_calls_and_forgets_them()
    {
        var cfg = EngineConfig.Default;
        double read = 0;
        for (int i = 0; i < 6; i++) { double next = PlayCalling.ReadAfter(read, true, cfg); Assert.True(next > read); Assert.True(PlayCalling.Carry(next, cfg) <= PlayCalling.Carry(read, cfg) && PlayCalling.Seen(next, cfg) < PlayCalling.Seen(read, cfg)); read = next; }
        for (int i = 0; i < 12; i++) read = PlayCalling.ReadAfter(read, false, cfg);
        Assert.InRange(read, 0, 0.2);
    }

    [Fact]
    public void The_reasons_add_up_and_agree_with_the_tag()
    {
        var (live, us, them) = Game(3);
        while (live.Result.Elapsed < 900) live.Step();
        foreach (double read in new[] { 0.0, 1.0, 3.0 })
        foreach (var scheme in Enum.GetValues<DefensiveScheme>())
        {
            them.Tactic.Scheme = scheme;
            var (a, b) = (FloorSide.Of(us, them, live.HomeOnCourt.ToList(), live.EnergyOf, false), FloorSide.Of(them, us, live.AwayOnCourt.ToList(), live.EnergyOf, false));
            foreach (var play in PlayCalling.All)
            foreach (var man in live.HomeOnCourt)
            {
                Assert.Equal(1, PlayCalling.Zones(man, play, scheme, live.Config).Sum(), 6);
                var g = LiveAdvice.Play(a, b, play, man, read, live.Config, false);
                // A call worth making is worth less with one more lately (a bad one is taken away more often, which does it no harm).
                if (g.Total > 0) Assert.True(LiveAdvice.Play(a, b, play, man, read + 1, live.Config, false).Total < g.Total);
                // Run 552 (H846): a man defence whose likeliest defender isn't the one named as his gets words that name nobody.
                var legs = LiveGameViewModel.Legs(live.EnergyOf(man), live.SubOutEnergy);   // run 556 (H860): "tired" only when the Sub card says so
                foreach (string why in new[] { LiveGameViewModel.PlayWhy(g, g.Guard?.LastName, "their defence", read, legs, zone: g.Guard == null), LiveGameViewModel.PlayWhy(g, null, "their defence", read, legs) })
                {
                Assert.EndsWith(".", why);
                bool good = new[] { "beats your usual one", "struggles to stop", "they struggle to stop", "they are weak", "he is good at", "works better" }.Any(x => why.Contains(x, StringComparison.OrdinalIgnoreCase));
                bool bad = new[] { "usual shot is better", "tough on him", "they defend him well", "they are strong", "isn't his game", "works worse", "is tired", "is tiring", "at full energy", "remember", "load up" }.Any(x => why.Contains(x, StringComparison.OrdinalIgnoreCase));
                if (LiveAdvice.Tag(g.Total) == AdviceTag.Good) Assert.True(good, why);
                if (LiveAdvice.Tag(g.Total) == AdviceTag.Poor) Assert.True(bad, why);
                Assert.Equal(g.Total, g.Shots + g.Matchup + g.Skill + g.Against + g.Legs + g.Seen, 9);
                // What makes a Poor one Poor is said.
                if (LiveAdvice.Tag(g.Total) == AdviceTag.Poor && LiveAdvice.Tag(g.Total - g.Seen) != AdviceTag.Poor) Assert.True(why.Contains("remember", StringComparison.OrdinalIgnoreCase) || why.Contains("load up", StringComparison.OrdinalIgnoreCase), why);
                }
            }
        }
    }

    /// <summary>Danny's rule for the 2D match: the court runs the play that was called, for its man, at speeds men run.</summary>
    [Theory]
    [InlineData(3, false)]
    [InlineData(7, false)]
    [InlineData(4, true)]   // the dead balls played out, as the live screen draws them
    [InlineData(8, true)]
    public void The_court_runs_the_play_that_was_called(int seed, bool stoppages)
    {
        int run = 0, right = 0, turn = 0; var seen = new Dictionary<CalledPlay, (int N, int Drawn)>();
        var plain = MovementProbe.Play(seed, stoppages: stoppages);
        var s = MovementProbe.Play(seed, stoppages: stoppages, coach: live =>
        {
            if (live.Result.HomeBall is not { } home || live.BreakNext || live.Complete) return;
            var five = home ? live.HomeOnCourt : live.AwayOnCourt;
            var team = home ? live.Result.Home.Team : live.Result.Away.Team;
            turn++;
            live.RequestPlay(team, PlayCalling.All[turn % 4], five[turn / 4 % 5]);
        }, check: c =>
        {
            if (c.Input.Called is not { } call) return;
            Assert.Equal(PlayCalling.Family(call.Play), c.Set);
            int man = Array.IndexOf(c.Players, call.Man);
            Assert.True(man >= 0 && (man < 5) == call.Home);
            var n = seen.GetValueOrDefault(call.Play);
            if (c.SetAction == null) { seen[call.Play] = (n.N + 1, n.Drawn); return; }
            run++;
            string N() => CallNames.For(c.Players.ToList()).Of(call.Man);
            var held = c.Actions.First(a => a.Tag == c.SetAction);
            bool ok = call.Play switch
            {
                // His, and out where a ball screen is set, not under the basket.
                CalledPlay.BallScreen => held.Slot == man && c.Sample(c.Actions.First(a => a.Tag == "screen").T).Players[man].DistanceTo(new Spot(man < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25)) > 14,
                CalledPlay.PostUp => c.Actions.Any(a => a.Tag == "post-up" && a.Slot == man),
                CalledPlay.Isolation => c.Actions.Any(a => a.Tag == "clear-out" && a.Slot == man),
                _ => c.Lines.Any(l => l.Text.Contains($"{N()} comes off") || l.Text.Contains($"screens for {N()}") || l.Text.Contains($"{N()} curls")),
            };
            if (ok) right++;
            seen[call.Play] = (n.N + 1, n.Drawn + 1);
        });
        _out.WriteLine($"no calls: {plain}\ncalls:    {s}\n{run} drawn, {right} for the right man; " + string.Join(", ", seen.Select(x => $"{x.Key} {x.Value.Drawn} of {x.Value.N}")));
        Assert.True(run > 60);
        Assert.True(right >= run * 0.97, $"{right} of {run}");
        Assert.True(seen.Values.Sum(x => x.Drawn) >= seen.Values.Sum(x => x.N) * 0.75);
        Assert.True(s.P99 <= Motion.Sprint && s.Max <= 60 && s.OverSprintShare < 0.01 && s.Jumps <= 5, s.ToString());
        Assert.True(s.OverlapShare < 0.03 && s.ShotMet >= 0.92, s.ToString());
    }

    private void WithGame(Action<MainWindow, LiveGameViewModel, GameSimulator.LiveGame, Action, Action<string>> body)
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
            var game = new GameSimulator().StartLive(us, them, s.League.Rules, 314UL, s.Today);
            var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
            vm.InLiveGame = true; vm.CurrentPage = page;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name)
            {
                if (Dir is not { } dir) return;
                Directory.CreateDirectory(dir); Settle(); w.CaptureRenderedFrame()?.Dispose();
                using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run547-{name}.png"));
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
    private static void NextTrip(LiveGameViewModel page) { var was = page.Script; while (page.Script == null || ReferenceEquals(page.Script, was)) page.Play(0.25); }

    [AvaloniaFact]
    public void Two_clicks_call_a_play_and_the_screen_says_how_it_went()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            while (game.Result.Elapsed < 420) page.Play(0.25);
            NextTrip(page);
            page.OpenQuick("play");
            Assert.True(page.QuickOpen && !page.CanQuickBack && page.PlayIdle);
            Assert.Equal(PlayCalling.All.Count, page.QuickRows.Count);
            Assert.All(page.QuickRows, r => Assert.True(r.Tag is "Good" or "OK" or "Poor" && r.HasWhat && r.HasWhy && r.Note.StartsWith("Best for ")));
            shot("plays");
            page.QuickRows[0].Pick.Execute(null);
            Assert.True(page.CanQuickBack && page.QuickRows.Count == 5);
            var order = page.QuickRows.Select(r => r.Tag switch { "Good" => 0, "OK" => 1, "Poor" => 2, _ => 9 }).ToList();
            Assert.Equal(order.OrderBy(x => x), order);
            shot("men");
            page.QuickBack(); Assert.Equal(PlayCalling.All.Count, page.QuickRows.Count);
            page.QuickRows[0].Pick.Execute(null); page.QuickRows[0].Pick.Execute(null);
            Assert.False(page.QuickOpen); Assert.True(page.PlayWaiting, page.Status);
            Assert.EndsWith("on your next trip", page.PlayChip);
            shot("waiting");
            page.CancelPlay();
            Assert.False(page.PlayWaiting); Assert.Equal("Play called off.", page.Status);
            // Again, until one has been run and drawn.
            for (int i = 0; i < 12 && !page.SinceRows.Any(r => r.Name == "Your called plays"); i++)
            {
                if (!page.PlayWaiting) { page.OpenQuick("play"); page.QuickRows[0].Pick.Execute(null); page.QuickRows[0].Pick.Execute(null); }
                NextTrip(page);
                if (page.Script!.Input.Called != null) { while (page.Script!.SetAction != null && !page.Script.Lines.Any(l => l.T < 0)) { for (int k = 0; k < 20; k++) page.Play(0.25); break; } shot("running"); }
            }
            Assert.Contains(page.SinceRows, r => r.Name == "Your called plays" && r.Line.EndsWith("trip"));
            page.OpenQuick("play"); shot("after");
            Assert.True(page.HasSince);
        });
    }

    [AvaloniaFact]
    public void It_fits_at_every_size()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            while (game.Result.Elapsed < 420) page.Play(0.25);
            NextTrip(page);
            foreach (var p in page.Us.Roster.Where(p => page.Script!.Players.Contains(p)).Take(1)) p.LastName = "Gilgeous-Alexander";
            foreach (var p in page.Script!.Players.Where(p => !page.Us.Roster.Contains(p)).Take(5)) p.LastName = "Alexander-Walker";
            var problems = new List<string>();
            foreach (var (width, height, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.0), (1280, 800, 1.3) })
            {
                w.Width = width; w.Height = height; w.ApplyScale(scale); settle();
                page.OpenQuick("play"); settle();
                foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{width}/{scale} plays: {x}");
                shot($"{width}-{scale * 100:0}-plays");
                page.QuickRows[0].Pick.Execute(null); settle();
                foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{width}/{scale} men: {x}");
                shot($"{width}-{scale * 100:0}-men");
                page.QuickRows[0].Pick.Execute(null); settle();
                Assert.True(page.PlayWaiting);
                var view = w.GetVisualDescendants().OfType<LiveGameView>().First(v => v.DataContext == page && v.IsEffectivelyVisible);
                Assert.True(view.FindControl<Button>("DockCancelPlay")!.IsEffectivelyVisible);
                Assert.False(view.FindControl<Button>("DockCallPlay")!.IsEffectivelyVisible);
                foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{width}/{scale} waiting: {x}");
                shot($"{width}-{scale * 100:0}-waiting");
                // Everything waiting at once is the longest bar.
                page.CallTimeoutCommand.Execute(null); page.OpenQuick("sub"); page.QuickRows[0].Pick.Execute(null); page.QuickRows[0].Pick.Execute(null); settle();
                foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{width}/{scale} all waiting: {x}");
                shot($"{width}-{scale * 100:0}-all-waiting");
                page.CancelPlay(); page.CancelSubCommand.Execute(null); page.CancelTimeoutCommand.Execute(null); settle();
            }
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        });
    }
}
