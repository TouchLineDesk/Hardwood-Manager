using Avalonia.Headless;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Audio;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 539, critic #41: K93 (play ran on for up to 26 seconds after the clock read 0:00) and the display half of K67
/// (the win chance didn't know who had the ball). Presentation only: the engine's results and draws don't move.</summary>
public class Run539LastSecondsTests
{
    private readonly ITestOutputHelper _out;
    public Run539LastSecondsTests(ITestOutputHelper output) => _out = output;

    [Theory]
    [InlineData(720, "12:00")]
    [InlineData(83.4, "1:23")]
    [InlineData(60, "1:00")]
    [InlineData(59.96, "59.9")]
    [InlineData(4.27, "4.2")]
    [InlineData(0.3, "0.3")]
    [InlineData(0, "0.0")]
    [InlineData(-1, "0.0")]
    public void The_clock_shows_tenths_in_the_last_minute(double left, string text) => Assert.Equal(text, GameFlow.ClockText(left));

    private static GameResult Blank(double edge = 0)
    {
        static TeamBox Box() => new() { Team = new Team { City = "A", Name = "B", Abbreviation = "AB", Division = "D" } };
        return new GameResult { Home = Box(), Away = Box(), Periods = 4, PeriodSeconds = 720, MarginSpread = 13.2, PregameEdge = edge };
    }

    /// <summary>The engine's own results over 8,000 NBA games (seeds 31 and 77): what the leader really won.</summary>
    [Theory]
    [InlineData(3, 20, false, 0.87)]    // up three, the other side coming down: it said 99%
    [InlineData(2, 20, false, 0.78)]
    [InlineData(4, 90, false, 0.85)]
    [InlineData(5, 90, false, 0.92)]
    [InlineData(6, 210, false, 0.85)]
    [InlineData(1, 20, true, 0.82)]
    [InlineData(3, 48, true, 0.945)]
    public void The_win_chance_is_what_the_engine_gives(int lead, double left, bool leaderHasIt, double won)
    {
        var r = Blank();
        double home = GameFlow.HomeWinProbability(r, lead, left, leaderHasIt), away = 1 - GameFlow.HomeWinProbability(r, -lead, left, !leaderHasIt);
        Assert.Equal(home, away, 9);
        Assert.InRange(home, won - 0.045, won + 0.045);
    }

    [Fact]
    public void The_ball_counts_and_the_tip_and_the_horn_read_as_before()
    {
        var r = Blank(edge: 5);
        Assert.Equal(GameFlow.Phi(5 / 13.2), GameFlow.HomeWinProbability(r, 0, 2880), 9);
        Assert.Equal(1, GameFlow.HomeWinProbability(r, 1, 0, false));
        Assert.Equal(0.5, GameFlow.HomeWinProbability(r, 0, 0, true));
        Assert.True(GameFlow.HomeWinProbability(r, 0, 20, true) > GameFlow.HomeWinProbability(r, 0, 20) && GameFlow.HomeWinProbability(r, 0, 20) > GameFlow.HomeWinProbability(r, 0, 20, false));
        // After a home basket the visitors have it.
        r.Flow.Add(new FlowPoint(2860, 4, 100, 97));
        r.Elapsed = 2860; r.CurrentPeriod = 4;
        Assert.Equal(100 * GameFlow.HomeWinProbability(r, 3, 20, false), GameFlow.WinProbability(r)[^1].Percent, 6);
        // A stop later it is the home side's ball: the live number moves with no score.
        r.Elapsed = 2868; r.HomeBall = true;
        Assert.Equal(100 * GameFlow.HomeWinProbability(r, 3, 12, true), GameFlow.WinProbability(r)[^1].Percent, 6);
    }

    [Fact]
    public void A_logged_game_knows_whose_ball_it_is()
    {
        var (h, a) = Teams(3);
        var live = new GameSimulator().StartLive(h, a, Rules.Nba, 77, new DateOnly(2026, 11, 5));
        int seen = 0;
        while (!live.Complete)
        {
            var before = live.Result.HomeBall; int plays = live.Result.Plays.Count;
            live.Step();
            if (before is { } b && live.Result.Plays.Skip(plays).FirstOrDefault(e => e.Kind != PlayKind.PeriodEnd) is { } first) { Assert.Equal(b, first.HomeOffense); seen++; }
        }
        Assert.True(seen > 150);
    }

    [Fact]
    public void The_horn_call_is_for_a_shot_that_mattered()
    {
        static PlayEvent Shot(bool made, ShotZone zone, int home, int away) => new(4, 0, PlayKind.Shot, true, null, null, zone, made, home, away);
        Assert.True(PossessionChoreographer.BuzzerMatters(Shot(true, ShotZone.Rim, 101, 100)));            // wins it
        Assert.True(PossessionChoreographer.BuzzerMatters(Shot(true, ShotZone.CornerThree, 100, 100)));    // ties it
        Assert.True(PossessionChoreographer.BuzzerMatters(Shot(true, ShotZone.CornerThree, 98, 100)));     // cuts it to one possession
        Assert.True(PossessionChoreographer.BuzzerMatters(Shot(false, ShotZone.CornerThree, 97, 100)));    // to tie, no good
        Assert.False(PossessionChoreographer.BuzzerMatters(Shot(true, ShotZone.Rim, 87, 117)));
        Assert.False(PossessionChoreographer.BuzzerMatters(Shot(true, ShotZone.Rim, 117, 85)));            // "KENNEDY AT THE BUZZER!"
        Assert.False(PossessionChoreographer.BuzzerMatters(Shot(false, ShotZone.Rim, 90, 100)));
        Assert.StartsWith("SPURS WIN!", GameCalls.Final(new[] { new PlayEvent(4, 0, PlayKind.PeriodEnd, false, null, null, ShotZone.Rim, false, 79, 65) }, "Spurs", "Suns", 79, 65, 4)[0]);
    }

    private static (Team, Team) Teams(int i)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[i % 10]; var a = l.Teams[i % 10 + 1];
        h.Tactic = new Tactic(); a.Tactic = new Tactic();
        return (h, a);
    }

    /// <summary>Every trip of a game, drawn as the live page draws it.</summary>
    private static IEnumerable<(Choreography C, GameResult R)> Drawn(int i, Rules rules)
    {
        var (h, a) = Teams(i);
        var live = new GameSimulator().StartLive(h, a, rules, (ulong)(900 + i), new DateOnly(2026, 11, 5));
        var r = live.Result;
        Dictionary<Player, Spot>? spots = null; Dictionary<Player, (double X, double Y)>? vel = null;
        var next = PossessionStart.PeriodStart; Player? ballWith = null; bool steal = false; Spot? dead = null; int index = 0;
        while (!live.Complete)
        {
            int before = r.Plays.Count, to = r.Timeouts.Count + r.MediaTimeouts.Count, hs = live.HomeScore, aw = live.AwayScore; double elapsed = r.Elapsed;
            live.Step();
            var events = r.Plays.Skip(before).ToList();
            bool over = events.Any(e => e.Kind == PlayKind.PeriodEnd);
            double end = over ? events[^1].Clock : live.Clock;
            var c = PossessionChoreographer.Build(new PossessionInput(index++, r.Seed, events, end + Math.Max(0, r.Elapsed - elapsed), end, live.HomeOnCourt.ToList(), live.AwayOnCourt.ToList(), spots,
                hs, aw, true, "Home", "Away", h.Tactic.Scheme, a.Tactic.Scheme, next, r.Periods, false)
            {
                HomeSystem = h.Tactic.System, AwaySystem = a.Tactic.System, EnergyOf = live.EnergyOf, BallWith = ballWith, AfterSteal = steal, StartVelocity = vel,
                HomePace = h.Tactic.Pace, AwayPace = a.Tactic.Pace, ShowStoppages = true, Calls = index % 3 == 0 ? new[] { "A call from the last trip" } : Array.Empty<string>(), Timeout = r.Timeouts.Count + r.MediaTimeouts.Count > to, DeadBallAt = dead,
            });
            yield return (c, r);
            spots = c.FinalSpots(); vel = over ? null : c.FinalVelocities(); next = c.Next; ballWith = c.EndHolder; steal = c.EndedOnSteal; dead = c.Sample(c.Length).Ball;
        }
    }

    [Fact]
    public void The_horn_ends_the_play()
    {
        int periods = 0, last = 0, heaves = 0, sets = 0, horns = 0; double worst = 0;
        foreach (var (name, rules) in new[] { ("NBA", Rules.Nba), ("College", Rules.College), ("FIBA", Rules.Fiba) })
            for (int i = 0; i < 18; i++)
                foreach (var (c, r) in Drawn(i, rules))
                {
                    if (c.LastPlay) { last++; if (c.Heave) heaves++; else if (c.InboundCaught != null) sets++; Moves(c); }
                    if (!c.Input.Events.Any(e => e.Kind == PlayKind.PeriodEnd)) { Assert.Null(c.HornAt); continue; }
                    periods++;
                    double horn = c.HornAt!.Value;
                    Assert.Equal(0, c.ClockAt(horn), 6);
                    Assert.True(horn <= 0.01 || c.ClockAt(horn - 0.01) > 0, $"{name} {i}: the clock was at zero before the horn");
                    // The audible horn is the clock's, not the line's after the result.
                    if (Reactions.Plan(c).SingleOrDefault(q => q.Kind == Cue.Buzzer) is { } cue) { Assert.Equal(horn, cue.T, 6); horns++; }
                    // After it, only a shot already in the air (and free throws): nobody passes, drives or shoots.
                    foreach (var b in c.Ball.Where(b => b.T0 > horn + 0.01 && !b.FreeThrow)) Assert.True(b.Mode is BallMode.Loose or BallMode.Held, $"{name} {i}: a {b.Mode} {b.T0 - horn:0.0} s after the horn ({c.Input.StartClock:0.00}, {c.Input.How}, {c.LastPlay}: {string.Join(" ", c.Input.Events.Select(e => $"{e.Kind}@{e.Clock:0.00}"))}; {string.Join(" ", c.ClockPoints.Select(q => $"{q.T:0.0}:{q.Clock:0.00}"))})");
                    double air = c.Ball.Where(b => b.Mode == BallMode.Shot && !b.FreeThrow && b.T0 <= horn).Select(b => b.T1 - horn).DefaultIfEmpty(0).Max();
                    worst = Math.Max(worst, air);
                    // The last period's horn call.
                    var e = c.Input.Events[^1];
                    if (e.Period >= r.Periods && Math.Abs(e.HomeScore - e.AwayScore) >= 10) Assert.DoesNotContain(c.Lines, l => l.Text.Contains("AT THE BUZZER"));
                }
        _out.WriteLine($"{periods} periods, {last} last plays ({sets} set up, {heaves} heaves), {horns} horns; the longest shot in the air at 0.0: {worst:0.00} s");
        Assert.True(periods > 120 && sets > 10 && heaves > 2 && horns == periods);
        Assert.True(worst <= 1.5 + 1e-6, $"{worst:0.00}");
    }

    /// <summary>Danny's 2D rule: nobody moves faster than a man sprints, the ball leaves the shooter's hand where the shot is
    /// from, and after an inbound the clock runs at a clock's rate (on the run it can
    /// wait for a man who has the floor to cover); the time is said before the shot, as the bug has it.</summary>
    private static void Moves(Choreography c)
    {
        const double dt = 1 / 30.0;
        var a = c.Sample(0);
        for (double t = dt; t <= c.Length; t += dt)
        {
            var f = c.Sample(t);
            for (int k = 0; k < 10; k++) Assert.True(f.Players[k].DistanceTo(a.Players[k]) / dt <= Motion.Sprint + 0.5, $"{f.Players[k].DistanceTo(a.Players[k]) / dt:0.0} ft/s at {t:0.0}");
            a = f;
        }
        var shot = c.Ball.First(b => b.Mode == BallMode.Shot);
        var e = c.Input.Events.First(x => x.Kind == PlayKind.Shot);
        double d = c.Sample(shot.T0).Players[shot.Holder].DistanceTo(new Spot(c.HomeOffense ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25));
        // Run 588: 8.5 → 9 at the rim (one of the 54 games' last plays goes up from 8.6 ft).
        Assert.True(c.Heave ? d > 23.5 : e.Zone == ShotZone.Rim ? d < 9 : e.Zone.IsThree() ? d > 20.5 : d is > 4 and < 24, $"{e.Zone} drawn from {d:0.0} ft (heave {c.Heave})");
        if (c.Heave) Assert.Equal(ShotZone.AboveBreakThree, e.Zone);   // the box score has it from there
        foreach (var l in c.Lines.Where(l => l.Text.Contains(" seconds left, ") || l.Text.Contains(" have ") && l.Text.EndsWith(" seconds")))
        {
            Assert.Contains(GameFlow.ClockText(c.Input.StartClock), l.Text);
            Assert.True(l.T < shot.T0, $"\"{l.Text}\" at {l.T:0.0}, the shot at {shot.T0:0.0}");
        }
        if (c.InboundCaught is { } caught)
        {
            Assert.Equal(c.Input.StartClock, c.ClockAt(caught), 6);
            Assert.True(c.HornAt - caught <= c.Input.StartClock * 1.35 + 1.0, $"{c.Input.StartClock:0.0} s took {c.HornAt - caught:0.0}");
        }
    }

    [Fact]
    public void The_ball_stays_put_between_its_moves()
    {
        foreach (var (c, _) in Drawn(2, Rules.Nba).Where(x => x.C.Scores.Count > 0 && x.C.HornAt != null))
        {
            var made = c.Ball.Last(b => b.Mode == BallMode.Shot);
            for (double t = made.T1; t < c.Length; t += 0.05) { var b = c.Sample(t).Ball; Assert.True(b.X is > -3 and < 97 && b.Y is > -3 and < 53, $"the ball at {b} ({t:0.00} of {c.Length:0.00})"); }
        }
    }
}

/// <summary>The live page's last seconds: the score bug's tenths, and pictures for the eye (HW_SCREENSHOT_DIR).</summary>
[Collection(SharedUiState.Name)]
public class Run539LivePageTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_bug_runs_through_tenths_to_the_horn()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run539-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = GameNightBoard.Motion;
        GameNightBoard.Motion = false;
        MainWindow? window = null;
        try
        {
            var (probe, _) = RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "DEN").Id, path);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            int guard = 0, skip = int.TryParse(Environment.GetEnvironmentVariable("HW_RUN539_GAME"), out var g0) ? g0 : 0;   // pictures: a later game
            while ((!s.HumanPlaysToday || skip-- > 0) && guard++ < 60) s.AdvanceDay();
            vm.AfterTick();
            var (game, played) = s.BeginLiveDay();
            var live = new LiveGameViewModel(vm, game!, played);
            vm.CurrentPage = live;
            Settle();
            live.SkipBoardsCommand.Execute(null);
            live.PauseAtBreaks = false;
            var clocks = new List<string>(); int shots = 0; var seen = new HashSet<Choreography>();
            while (!live.Complete && guard++ < 2_000_000)
            {
                bool look = dir != null && live.Script is { LastPlay: true } sc && live.ScriptTime < (sc.HornAt ?? 0) + 1.5;
                live.Play(look ? 0.35 : 1 / 15.0);
                if (live.Script is { HornAt: not null }) clocks.Add(live.BarClock);
                if (look && live.Script is { } c && (seen.Count < 4 || seen.Contains(c)) && live.ScriptTime > (c.InboundCaught ?? 0) - 1.2)
                {
                    seen.Add(c); Settle();
                    using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir!, $"run539-{seen.Count}-{shots++:00}{(c.Heave ? "-heave" : "")}.png"));
                }
            }
            Assert.True(live.Complete);
            Assert.Contains(clocks, c => c.StartsWith("0.") && c != "0.0");
            Assert.Contains("0.0", clocks);
            Assert.DoesNotContain("0:00", clocks);
            Settle();
            Assert.EndsWith("PLAYER OF THE GAME", live.GameNight!.PotgKicker);
            Assert.StartsWith(live.Night.Code, live.GameNight.PotgKicker);
        }
        finally
        {
            window?.Close();
            GameNightBoard.Motion = oldMotion;
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
