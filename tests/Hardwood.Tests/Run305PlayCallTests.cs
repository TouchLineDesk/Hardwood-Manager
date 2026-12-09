using Avalonia.Headless;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 305 (Danny's note `danny-playtest-dec3-v0287`, A, second half: "there does not seem to be a fluidity to
/// the offesnives side either - do they run formation plays or is it just random spacing and passing"): every half-court
/// set the match view draws is a named play, called on the floor before the action starts (<see cref="PlayCalls"/>), and
/// a horns trip walks up into horns. Presentation only: no change to results, the RNG or saves.</summary>
public class Run305PlayCallTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _out;
    public Run305PlayCallTests(Xunit.Abstractions.ITestOutputHelper output) => _out = output;

    private static readonly OffensiveSystem[] Systems5 =
        { OffensiveSystem.PickAndRoll, OffensiveSystem.Motion, OffensiveSystem.PostCentric, OffensiveSystem.PaceAndSpace, OffensiveSystem.Isolation };

    /// <summary>What a whole game showed: half-court trips that ran a set (the first chance had 2.5 s or more after the
    /// walk-up), how many showed their call (and before the action started), the walked-up trips with no set (the shot
    /// came too soon after the walk-up), and the calls each side made, with the system it played.</summary>
    public sealed record CallStats(int HalfCourt, int Called, int CalledBeforeAction, int WrongSystem, int NoSet, int Other,
        Dictionary<bool, HashSet<OffensiveSystem>> Systems, Dictionary<bool, Dictionary<string, int>> Calls)
    {
        public int EarlyShown { get; init; }
        public double Share => HalfCourt == 0 ? 0 : (double)Called / HalfCourt;
        public override string ToString() => $"{Called} of {HalfCourt} half-court sets called ({Share:P1}), {CalledBeforeAction} up before the action, " +
            $"{WrongSystem} not the side's system; {NoSet} walked-up trips shot before a set ({EarlyShown} shown EARLY); {Other} other trips (pushes, put-backs, free throws). " +
            string.Join("; ", Calls.Select(kv => $"{(kv.Key ? "home" : "away")} ({string.Join("/", Systems[kv.Key])}): " +
                string.Join(", ", kv.Value.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}"))));
    }

    public static CallStats Probe(int seed)
    {
        int half = 0, called = 0, before = 0, wrong = 0, noSet = 0, earlyShown = 0, other = 0;
        var calls = new Dictionary<bool, Dictionary<string, int>> { [true] = new(), [false] = new() };
        var systems = new Dictionary<bool, HashSet<OffensiveSystem>> { [true] = new(), [false] = new() };
        DefenceProbe.Each(seed, c =>
        {
            var set = c.SetAction == null ? null : c.Actions.FirstOrDefault(a => a.Tag == c.SetAction);
            if (set == null)
            {
                bool walked = !c.Pushed && !c.Hurried && c.Input.How != PossessionStart.AfterStop
                    && c.Input.StartClock - c.Input.EndClock > 0.5   // run 380: a period's last 0.4 s heave isn't a walk-up (the choreographer's own D > 0.5)
                    && c.Input.Events.FirstOrDefault() is { Kind: PlayKind.Shot or PlayKind.Turnover or PlayKind.Steal };
                if (walked) { noSet++; if (c.Call == PlayCalls.Early && c.Sample(c.CallFrom + 0.05).Call == PlayCalls.Early) earlyShown++; }
                else other++;
                return;
            }
            half++;
            systems[c.HomeOffense].Add(c.Set);
            if (c.Sample(set.T + 0.05).Call is { Length: > 0 } shown && shown == c.Call) called++;
            if (c.Sample(Math.Max(0, set.T - 0.5)).Call == c.Call || c.CallFrom <= 0.01) before++;
            if (!PlayCalls.Of(c.Set).Contains(c.Call!) && !(c.Call == "DRAG" && c.Set == OffensiveSystem.PaceAndSpace)) wrong++;
            calls[c.HomeOffense][c.Call!] = calls[c.HomeOffense].GetValueOrDefault(c.Call!) + 1;
        });
        return new CallStats(half, called, before, wrong, noSet, other, systems, calls) { EarlyShown = earlyShown };
    }

    [Fact]
    public void Every_action_has_its_own_call_and_systems_never_share_one()
    {
        var all = Systems5.SelectMany(s => PlayCalls.Of(s).Select(c => (s, c))).ToList();
        Assert.Equal(15, all.Count);
        Assert.Equal(15, all.Select(x => x.c).Distinct().Count());
        Assert.All(all, x => Assert.True(x.c.Length is > 0 and <= 12, x.c));
        Assert.Equal("HORNS", PlayCalls.Name("pnr-horns"));
        Assert.Equal("DRAG", PlayCalls.Name("drive-kick", drag: true));
    }

    [Theory]
    [InlineData(OffensiveSystem.PickAndRoll)]
    [InlineData(OffensiveSystem.Motion)]
    [InlineData(OffensiveSystem.PostCentric)]
    [InlineData(OffensiveSystem.PaceAndSpace)]
    [InlineData(OffensiveSystem.Isolation)]
    public void The_call_goes_up_before_the_action_and_comes_down_after_the_play(OffensiveSystem system)
    {
        for (int i = 0; i < 12; i++)
        {
            var c = PossessionChoreographer.Build(Run305Inputs.HalfCourt(system, i));
            Assert.NotNull(c.SetAction);
            Assert.Equal(PlayCalls.Name(c.SetAction!), c.Call);   // a half-court trip: no drag (DRAG is checked over whole games)
            var act = c.Actions.First(a => a.Tag == c.SetAction);
            // Up before the action (as the ball comes over), and still up as it runs.
            Assert.True(act.T - c.CallFrom >= PossessionChoreographer.CallLead - 0.01 || c.CallFrom <= 0.01, $"{c.Call}: up at {c.CallFrom:0.0}, action at {act.T:0.0}");
            Assert.Equal(c.Call, c.Sample(c.CallFrom + 0.05).Call);
            Assert.Equal(c.Call, c.Sample(act.T + 0.5).Call);
            if (c.CallFrom > 0.1) Assert.Equal("", c.Sample(c.CallFrom - 0.1).Call);
            // Down once the defence's trip is over (the shot is in, the board is taken).
            Assert.Equal("", c.Sample(c.Length).Call);
        }
    }

    [Fact]
    public void A_horns_trip_walks_up_into_horns()
    {
        int seen = 0, kept = 0;
        for (int i = 0; i < 120; i++)   // run 379: a pick-and-roll side runs its family on about 2 trips in 5
        {
            var c = PossessionChoreographer.Build(Run305Inputs.HalfCourt(OffensiveSystem.PickAndRoll, i));
            if (c.Call != "HORNS") continue;
            seen++;
            var act = c.Actions.First(a => a.Tag == c.SetAction);
            var f = c.Sample(act.T);
            // Review (run 305): each big stays on his side of the lane while the screen is set (no crossing).
            var screen = c.Actions.First(a => a.Tag == "screen");
            var g = c.Sample(screen.T);
            if (new[] { 3, 4 }.All(k => Math.Sign(f.Players[k].Y - 25) == Math.Sign(g.Players[k].Y - 25) || k == screen.Slot && Math.Abs(g.Players[k].Y - 25) < 6)) kept++;
            var elbows = new[] { new Spot(PossessionChoreographer.RimRight - 17, 19), new Spot(PossessionChoreographer.RimRight - 17, 31) };
            // The two bigs (slots 3 and 4) stand at the elbows, one each, as the action starts.
            foreach (var e in elbows)
                Assert.True(new[] { 3, 4 }.Min(k => f.Players[k].DistanceTo(e)) < 4.5,
                    $"trip {i}: elbow {e}: bigs at {f.Players[3]} {f.Players[4]} (t {act.T:0.0})");
        }
        Assert.True(seen >= 5, $"{seen} horns trips");
        Assert.True(kept == seen, $"{seen - kept} horns trips had a big cross the lane after the walk-up");
    }

    [Fact]
    public void Whole_games_call_every_half_court_set_and_two_systems_look_different()
    {
        int differ = 0;
        foreach (int seed in new[] { 3, 4 })
        {
            var s = Probe(seed);
            _out.WriteLine($"seed {seed}: {s}");
            Assert.True(s.HalfCourt > 80, s.ToString());
            Assert.Equal(s.HalfCourt, s.Called);
            Assert.Equal(0, s.WrongSystem);
            // A walked-up trip that shot before a set still shows a call: EARLY.
            Assert.Equal(s.NoSet, s.EarlyShown);
            Assert.True(s.CalledBeforeAction >= s.HalfCourt * 0.95, s.ToString());
            // Each side shows at least two of its calls; two sides on different systems never share one.
            Assert.All(s.Calls.Values, v => Assert.True(v.Count >= 2, s.ToString()));
            // Run 379 (#1678): every side's trips come from the league's mix (its system a leaning), so each side shows
            // several families' calls (run 305 had each side on its own system's three only).
            if (s.Systems[true].Count >= 3 && s.Systems[false].Count >= 3) differ++;
        }
        Assert.True(differ >= 1, "no game had both sides running the league's mix");
    }
}

/// <summary>Half-court trips for the play-call tests (Run284's shape: the SF hits a corner three after a 16 s trip).</summary>
public static class Run305Inputs
{
    public static PossessionInput HalfCourt(OffensiveSystem system, int index)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[0]; var a = l.Teams[1];
        h.Tactic = new Tactic(); a.Tactic = new Tactic();
        List<Player> Five(Team t) => t.Roster.OrderByDescending(p => p.Overall).Take(5).OrderBy(p => (int)p.PrimaryPosition).ToList();
        var hf = Five(h); var af = Five(a);
        var ev = new List<PlayEvent> { new(1, 500, PlayKind.Shot, true, hf[2], index % 2 == 0 ? hf[0] : null, ShotZone.CornerThree, true, 3, 0) };
        var start = hf.Concat(af).Select((p, i) => (p, i)).ToDictionary(x => x.p, x => new Spot(47 + (x.i < 5 ? -4 : 4), 10 + (x.i % 5) * 7));
        return new PossessionInput(index, 2026, ev, 516, 500, hf, af, start, 0, 0, true, "Home", "Away", DefensiveScheme.Man, DefensiveScheme.Man,
            PossessionStart.DeadBall, 4, false) { HomeSystem = system };
    }
}

/// <summary>Run 305: the live page draws the call on the court, at 1480 and at 1280 / 130%.</summary>
[Collection(SharedUiState.Name)]
public class Run305PlayCallViewTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_live_court_shows_the_play_call()
    {
        var oldSettings = Hardwood.Desktop.AppSettings.Current; var oldPath = Hardwood.Desktop.AppSettings.FilePath;
        Hardwood.Desktop.AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        Hardwood.Desktop.AppSettings.Use(new Hardwood.Desktop.AppSettings { AutoPortraits = false, StudioShow = false });
        var path = Path.Combine(Path.GetTempPath(), $"hw-run305-{Guid.NewGuid():N}.hwsave");
        Hardwood.Desktop.Views.MainWindow? window = null;
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
        try
        {
            var vm = new Hardwood.Desktop.ViewModels.MainViewModel();
            window = new Hardwood.Desktop.Views.MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (Hardwood.Desktop.ViewModels.StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "31";
            start.PlayLeague = Hardwood.Desktop.ViewModels.StartViewModel.CollegeChoice;
            start.SelectedTeam = start.Teams[1];
            start.NewGame();
            var s = vm.Session!;
            while (!s.HumanPlaysToday) s.AdvanceDay();
            var (game, played) = s.BeginLiveDay();
            var live = new Hardwood.Desktop.ViewModels.LiveGameViewModel(vm, game!, played) { PauseAtBreaks = false };
            vm.CurrentPage = live;
            int shown = 0;
            foreach (var (width, height, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.3) })
            {
                window.Width = width; window.Height = height;
                window.ApplyScale(scale);
                // Play on until a call is up, a little way into it.
                int guard = 0;
                while (live.MatchFrame?.Call is not { Length: > 0 } && !live.Complete && guard++ < 4000) live.Play(0.1);
                live.Play(0.3);
                var call = live.MatchFrame?.Call ?? "";
                Assert.NotEqual("", call);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                using (window.CaptureRenderedFrame()) { }
                var court = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Hardwood.Desktop.Controls.MatchCourt>().Single();
                court.InvalidateVisual();
                using var frame = window.CaptureRenderedFrame();
                Assert.Null(Hardwood.Desktop.Controls.MatchCourt.LastRenderError);
                // On the floor when the court is big enough (7 px a foot: about a 660 px wide floor).
                if (court.Bounds.Width >= 94 * Hardwood.Desktop.Controls.MatchCourt.MinCallScale + 60) Assert.Equal(call, court.LastCallDrawn);
                else Assert.True(scale > 1, $"the court at {width}px is {court.Bounds.Width:0} wide");
                // The offence's tag on the score bug says the call too (it reads when the court is small).
                Assert.Equal($"PLAY: {call}", live.MatchFrame!.HomeOffense ? live.OffenceTagHome : live.OffenceTagAway);
                shown++;
                if (dir != null) { Directory.CreateDirectory(dir); frame!.Save(Path.Combine(dir, $"run305-call-{width}-{scale * 100:0}.png")); }
                // Play past this call so the next size shows a fresh one.
                guard = 0;
                while (live.MatchFrame?.Call is { Length: > 0 } && guard++ < 400) live.Play(0.1);
            }
            Assert.Equal(2, shown);
            window.ApplyScale(1.0);
        }
        finally
        {
            window?.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(Hardwood.Desktop.AppSettings.FilePath)) File.Delete(Hardwood.Desktop.AppSettings.FilePath);
            Hardwood.Desktop.AppSettings.FilePath = oldPath; Hardwood.Desktop.AppSettings.Use(oldSettings);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
