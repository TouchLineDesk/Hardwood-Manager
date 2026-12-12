using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 380 (D83 A, Danny's chat Dec 9): trips after a defensive rebound reach the first shot in about 9.5 s
/// (SportVU 2015-16 median; the engine took 13.4 s), about 27% of them inside 7 s, while the game's possessions (pace)
/// and points stay where they were. The other half-court trips take up the time saved, so a trip after a make goes from
/// about 14.7 to 16.7 s to its first shot (real 14.2): the price of keeping pace, as D83 A said.</summary>
/// D84 B (run 409): the pros no longer spend that time in the half court (<see cref="EngineConfig.HalfCourtStretch"/> 0), so
/// the pace-holding checks here run with the stretch on (as college plays); `Engine/AfterMakeTimingTests` covers the pros.
public sealed class Run380ReboundPaceTests
{
    /// <summary>The D83 A engine as built in run 380: the stretch on (college's setting).</summary>
    private static EngineConfig Kept() => new() { HalfCourtStretch = 1.0 };

    private readonly ITestOutputHelper _out;
    public Run380ReboundPaceTests(ITestOutputHelper output) => _out = output;

    public sealed class Timing
    {
        public List<double> AfterMake = new(), AfterRebound = new(), AfterSteal = new();
        public int Games, Possessions, Points, Fga, ThreePa, Fta, OReb, Tov, Ast;
        public double PerGame(int v) => v / (double)Games;
        public double PossessionsPerGame => Possessions / (double)Games;
        public double PointsPerGame => Points / (double)Games;
        public static double Median(List<double> v) { var s = v.OrderBy(x => x).ToList(); return s.Count == 0 ? double.NaN : s[s.Count / 2]; }
        public static double Under(List<double> v, double t) => v.Count == 0 ? 0 : v.Count(x => x < t) / (double)v.Count;
        public override string ToString() =>
            $"to the first shot or turnover, median: after a make {Median(AfterMake):0.0} s (n {AfterMake.Count}), after a defensive rebound {Median(AfterRebound):0.0} s " +
            $"({Under(AfterRebound, 7):P0} under 7 s, mean {AfterRebound.Average():0.0}, n {AfterRebound.Count}), after a steal {Median(AfterSteal):0.0} s (n {AfterSteal.Count}); " +
            $"possessions a game {PossessionsPerGame:0.0}; per game: points {PointsPerGame:0.0}, FGA {PerGame(Fga):0.0}, 3PA {PerGame(ThreePa):0.0}, FTA {PerGame(Fta):0.0}, " +
            $"OREB {PerGame(OReb):0.0}, TOV {PerGame(Tov):0.0}, AST {PerGame(Ast):0.0}";
    }

    /// <summary>Plays <paramref name="games"/> NBA games between generated clubs (default tactics) and times each trip from
    /// the moment the ball changes hands to its first shot, turnover or free throw, by how the trip started.</summary>
    public static Timing Measure(int games, Rules? rules = null, EngineConfig? cfg = null, int seedBase = 1000)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var t = new Timing();
        for (int g = 0; g < games; g++)
        {
            var h = l.Teams[g % 10]; var a = l.Teams[(g % 10) + 1];
            h.Tactic = new Tactic(); a.Tactic = new Tactic();
            var live = new GameSimulator(cfg).StartLive(h, a, rules ?? Rules.Nba, (ulong)(seedBase + g), new DateOnly(2026, 11, 5));
            var r = live.Result;
            PlayEvent? last = null;
            while (!live.Complete)
            {
                int before = r.Plays.Count; double clock = live.Clock; int period = r.CurrentPeriod;
                live.Step();
                t.Possessions++;
                var events = r.Plays.Skip(before).ToList();
                var first = events.FirstOrDefault(e => e.Kind is PlayKind.Shot or PlayKind.Turnover or PlayKind.Steal or PlayKind.FreeThrow);
                if (first != null && last != null && first.Period == period && last.Period == period)
                {
                    double took = clock - first.Clock;
                    if (last.Kind == PlayKind.DefensiveRebound) t.AfterRebound.Add(took);
                    else if (last.Kind == PlayKind.Steal) t.AfterSteal.Add(took);
                    else if (last.Made && last.Kind is PlayKind.Shot or PlayKind.FreeThrow) t.AfterMake.Add(took);
                }
                if (events.Count > 0) last = events[^1];
            }
            t.Games++;
            t.Points += r.Home.Points + r.Away.Points;
            foreach (var b in new[] { r.Home, r.Away })
            { t.Fga += b.FGA; t.ThreePa += b.ThreePA; t.Fta += b.FTA; t.OReb += b.OReb; t.Tov += b.Lines.Sum(x => x.Turnovers); t.Ast += b.Assists; }
        }
        return t;
    }

    [Fact]
    public void Trips_after_a_defensive_rebound_are_quicker_and_pace_holds()
    {
        var t = Measure(30, cfg: Kept());
        _out.WriteLine(t.ToString());
        // Real (SportVU 2015-16): after a make 14.2 s, after a defensive rebound 9.5 s (27% under 7 s), after a steal 8.9 s.
        Assert.InRange(Timing.Median(t.AfterRebound), 8.5, 10.5);
        Assert.InRange(Timing.Under(t.AfterRebound, 7), 0.20, 0.36);
        // The cost of keeping pace (D83 A: the half-court mean takes up the time the rebound trips save): a trip after a
        // make now takes about 16.5 s to its first shot (real 14.2; it was 14.8).
        Assert.InRange(Timing.Median(t.AfterMake), 13.0, 17.5);
        Assert.True(Timing.Median(t.AfterMake) - Timing.Median(t.AfterRebound) >= 3.5, "a rebound trip is about 4.5 s quicker than one after a make");
        // Pace holds (the 600-game A/B below is the precise check; 30 games swing about ±1.5%).
        var before = Measure(30, cfg: new EngineConfig { ReboundTripShare = 1.0, HalfCourtStretch = 1.0 });
        Assert.InRange(t.PossessionsPerGame / before.PossessionsPerGame, 0.97, 1.03);
    }

    /// <summary>The A/B: 600 NBA games (200 games' turnovers swing ±4% by seed alone) with the old timing (both factors 1) and the new. Only the timing moves: possessions
    /// stay within 1%, and the box score within its noise.</summary>
    [Fact]
    public void Only_the_timing_moves_over_600_games()
    {
        var oldCfg = new EngineConfig { ReboundTripShare = 1.0, HalfCourtStretch = 1.0 };
        var before = Measure(600, cfg: oldCfg);
        var after = Measure(600, cfg: Kept());
        _out.WriteLine("before: " + before);
        _out.WriteLine("after:  " + after);
        Assert.InRange(after.PossessionsPerGame / before.PossessionsPerGame, 0.99, 1.01);
        Assert.InRange(after.PointsPerGame / before.PointsPerGame, 0.98, 1.02);
        Assert.InRange(after.PerGame(after.Fga) / before.PerGame(before.Fga), 0.98, 1.02);
        Assert.InRange(after.PerGame(after.Tov) / before.PerGame(before.Tov), 0.95, 1.05);
        Assert.True(Timing.Median(before.AfterRebound) - Timing.Median(after.AfterRebound) >= 3);
    }

    /// <summary>A 40-minute game (FIBA rules) gets the same shape: a rebound trip about two-thirds of one after a make.</summary>
    [Fact]
    public void A_fiba_game_keeps_the_shape()
    {
        var t = Measure(30, Rules.Fiba);
        _out.WriteLine(t.ToString());
        Assert.InRange(Timing.Median(t.AfterRebound) / Timing.Median(t.AfterMake), 0.45, 0.70);
    }

    /// <summary>Review (run 380): the stretch is fitted on NBA games, so FIBA's 40 minutes and college's 30-second clock
    /// must keep their possessions too.</summary>
    [Theory]
    [InlineData("fiba")]
    [InlineData("college")]
    public void Other_rules_keep_their_pace(string which)
    {
        var rules = which == "fiba" ? Rules.Fiba : Rules.College;
        // D84 B (run 409): FIBA games are pros' games and now play at the pros' setting; the check is the stretch's own.
        var before = Measure(300, rules, new EngineConfig { ReboundTripShare = 1.0, HalfCourtStretch = 1.0 });
        var after = Measure(300, rules, which == "fiba" ? Kept() : null);
        _out.WriteLine($"{which} before: {before}\n{which} after:  {after}");
        Assert.InRange(after.PossessionsPerGame / before.PossessionsPerGame, 0.985, 1.015);
    }
}
