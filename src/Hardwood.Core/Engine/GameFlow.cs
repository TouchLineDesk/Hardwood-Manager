using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>The score after a possession that changed it: seconds played, the period, both scores, and who scored last.</summary>
public readonly record struct FlowPoint(double Elapsed, int Period, int Home, int Away, Player? Scorer = null);

/// <summary>A scoring run: one side scored <see cref="For"/> while the other scored <see cref="Against"/>.</summary>
public sealed record ScoringRun(bool Home, string Team, int For, int Against, double StartElapsed, double EndElapsed, int StartPeriod, int EndPeriod)
{
    public string Score => $"{For}-{Against}";
}

/// <summary>
/// Reads the shape of a game from its score timeline (roadmap 2, match day): win probability, momentum, quarter
/// splits and scoring runs. Everything here is worked out from <see cref="GameResult.Flow"/>, so the live screen and the
/// box score tell the same story.
/// </summary>
public static class GameFlow
{
    /// <summary>A run is at least this many points…</summary>
    public const int RunMinPoints = 8;
    /// <summary>…while the other side scores no more than this.</summary>
    public const int RunMaxAgainst = 2;

    public static int RegulationSeconds(GameResult r) => r.Periods * r.PeriodSeconds;

    /// <summary>The game clock as the score bug shows it: "7:41", and tenths in a period's last minute ("41.3", K93, run 539:
    /// the last second read 0:00 while the ball was live).</summary>
    public static string ClockText(double secondsLeft)
    {
        int tenths = (int)Math.Floor(Math.Max(0, secondsLeft) * 10 + 1e-6);
        return tenths < 600 ? $"{tenths / 10}.{tenths % 10}" : $"{tenths / 600}:{tenths / 10 % 60:00}";
    }

    /// <summary>Seconds left in the game (or in the current overtime) at a point in the timeline.</summary>
    public static double SecondsLeft(GameResult r, double elapsed, int period)
    {
        double end = period <= r.Periods ? RegulationSeconds(r) : RegulationSeconds(r) + (period - r.Periods) * r.OvertimeSeconds;
        return Math.Max(0, end - elapsed);
    }

    /// <summary>
    /// The home side's chance to win, 0–1: the current margin, the ball and the share of the pregame edge still to play,
    /// against the spread of what's left (a normal model).
    /// <para>K67 (run 539): fitted to the engine's own results (8,000 NBA, 4,000 college and 3,000 FIBA games, every trip). It
    /// ignored who had the ball and was far too sure: up three with 5 to 35 seconds left and the other side coming down it
    /// said 99% and won 87%. The ball is worth <see cref="BallPoints"/>; the last trips swing the margin by
    /// <see cref="LastTripsVariance"/> however little time is left; and what's left varies about twice as much as the tip-off
    /// spread scaled by time (leads shrink late), more the more of the game there is to play. At the tip it is the pregame
    /// line, as before. Display only: nothing in the engine reads it.</para>
    /// </summary>
    /// <param name="homeBall">Whether the home side has the ball, or null when nobody does (the tip, a horn) or it isn't known.</param>
    public static double HomeWinProbability(GameResult r, int homeMinusAway, double secondsLeft, bool? homeBall = null)
    {
        double f = Math.Clamp(secondsLeft / Math.Max(1, RegulationSeconds(r)), 0, 1.5);
        if (f <= 1e-6) return homeMinusAway > 0 ? 1 : homeMinusAway < 0 ? 0 : 0.5;
        double spread = Math.Max(1, r.MarginSpread);
        double sd = Math.Sqrt(LastTripsVariance + spread * spread * f * (1.75 + 2 * f));
        double mean = homeMinusAway + (homeBall is { } hb ? hb ? BallPoints : -BallPoints : 0) + r.PregameEdge * Math.Pow(f, 0.75) * sd / spread;
        double p = Phi(mean / sd);
        // Nothing is certain while the trailing side could still catch up (critic review #7: "100%" at 50-70 with 20
        // minutes left). Only a lead bigger than three points for every 12 seconds left is shown as settled.
        return Decided(homeMinusAway, secondsLeft) ? p : Math.Clamp(p, 0.01, 0.99);
    }

    /// <summary>K67: what having the ball is worth in the win chance (points), and the variance of the last trips (points²).</summary>
    public const double BallPoints = 0.6, LastTripsVariance = 1.4;

    /// <summary>K67: who has the ball after a score: the side that didn't get it, or the next period's opening side when the
    /// score came at the horn (the home side opens the odd periods). Null at the end of the game.</summary>
    private static bool? BallAfter(GameResult r, FlowPoint p, int homeBefore)
    {
        double left = SecondsLeft(r, p.Elapsed, p.Period);
        double inPeriod = p.Period <= r.Periods ? left - (r.Periods - p.Period) * r.PeriodSeconds : left;
        if (inPeriod > 1e-6) return p.Home == homeBefore;
        return p.Period < r.Periods ? p.Period % 2 == 0 : null;
    }

    /// <summary>A lead the other side can't realistically make up: more than three points for every 12 seconds left.</summary>
    public static bool Decided(int homeMinusAway, double secondsLeft) => Math.Abs(homeMinusAway) > 3 * Math.Ceiling(secondsLeft / 12.0);

    /// <summary>Home win probability (0–100) after every scoring possession, starting from the opening tip.</summary>
    public static List<(double Elapsed, double Percent)> WinProbability(GameResult r)
    {
        var list = new List<(double, double)> { (0, 100 * HomeWinProbability(r, 0, RegulationSeconds(r))) };
        int home = 0;
        foreach (var p in r.Flow)
        {
            list.Add((p.Elapsed, 100 * HomeWinProbability(r, p.Home - p.Away, SecondsLeft(r, p.Elapsed, p.Period), BallAfter(r, p, home))));
            home = p.Home;
        }
        if (r.Flow.Count > 0 && r.Flow[^1] is var last && last.Elapsed < r.Elapsed)
            list.Add((r.Elapsed, 100 * HomeWinProbability(r, last.Home - last.Away, SecondsLeft(r, r.Elapsed, r.CurrentPeriod), r.HomeBall)));
        return list;
    }

    /// <summary>Momentum: home points minus away points in each <paramref name="bucketSeconds"/> slice of the game so far.</summary>
    public static double[] Momentum(GameResult r, double bucketSeconds = 120)
    {
        int n = (int)Math.Ceiling(Math.Max(r.Elapsed, 1) / bucketSeconds);
        var m = new double[n];
        int h = 0, a = 0;
        foreach (var p in r.Flow)
        {
            int b = Math.Clamp((int)((p.Elapsed - 1e-6) / bucketSeconds), 0, n - 1);
            m[b] += (p.Home - h) - (p.Away - a);
            h = p.Home; a = p.Away;
        }
        return m;
    }

    /// <summary>Points per period for both sides, including the period being played.</summary>
    public static (int[] Home, int[] Away) Splits(GameResult r)
    {
        int periods = Math.Max(r.Periods, r.CurrentPeriod);
        var home = new int[periods]; var away = new int[periods];
        int h = 0, a = 0;
        foreach (var p in r.Flow)
        {
            int i = Math.Clamp(p.Period - 1, 0, periods - 1);
            home[i] += p.Home - h; away[i] += p.Away - a;
            h = p.Home; a = p.Away;
        }
        return (home, away);
    }

    /// <summary>Short period name: Q1–Q4 (or H1–H2 for halves), then OT, OT2…</summary>
    public static string PeriodName(GameResult r, int period) =>
        period > r.Periods ? (period - r.Periods == 1 ? "OT" : $"OT{period - r.Periods}") : (r.Periods == 2 ? $"H{period}" : $"Q{period}");

    /// <summary>
    /// Every scoring run of <see cref="RunMinPoints"/>+ points while conceding <see cref="RunMaxAgainst"/> or fewer,
    /// longest first from each starting basket (runs don't overlap).
    /// </summary>
    public static List<ScoringRun> Runs(GameResult r)
    {
        var events = Events(r);
        var runs = new List<ScoringRun>();
        int k = 0;
        while (k < events.Count)
        {
            bool side = events[k].Home;
            int forPts = 0, against = 0, bestEnd = -1, bestFor = 0, bestAgainst = 0;
            for (int j = k; j < events.Count; j++)
            {
                if (events[j].Home == side) { forPts += events[j].Points; bestEnd = j; bestFor = forPts; bestAgainst = against; }
                else { against += events[j].Points; if (against > RunMaxAgainst) break; }
            }
            if (bestFor >= RunMinPoints && bestFor - bestAgainst >= RunMinPoints - 1)
            {
                var team = side ? r.Home.Team : r.Away.Team;
                runs.Add(new ScoringRun(side, team.Abbreviation, bestFor, bestAgainst, events[k].Point.Elapsed, events[bestEnd].Point.Elapsed, events[k].Point.Period, events[bestEnd].Point.Period));
                k = bestEnd + 1;
            }
            else k++;
        }
        return runs;
    }

    /// <summary>The run still going (its side scored last), if there is one: "BOS on a 12-0 run".</summary>
    public static ScoringRun? CurrentRun(GameResult r)
    {
        var runs = Runs(r);
        if (runs.Count == 0 || r.Flow.Count == 0) return null;
        var last = runs[^1];
        return Math.Abs(last.EndElapsed - r.Flow[^1].Elapsed) < 1e-6 ? last : null;
    }

    /// <summary>The run as a line for the box score: "BOS 12-0 run (Q2, 7:40 to 4:05)".</summary>
    public static string Describe(GameResult r, ScoringRun run)
    {
        string When(double elapsed, int period)
        {
            double left = SecondsLeft(r, elapsed, period);
            double periodLeft = period <= r.Periods ? left - (r.Periods - period) * r.PeriodSeconds : left;
            periodLeft = Math.Clamp(periodLeft, 0, period <= r.Periods ? r.PeriodSeconds : r.OvertimeSeconds);
            return $"{(int)(periodLeft / 60)}:{(int)(periodLeft % 60):00}";
        }
        string span = run.StartPeriod == run.EndPeriod
            ? $"{PeriodName(r, run.StartPeriod)}, {When(run.StartElapsed, run.StartPeriod)} to {When(run.EndElapsed, run.EndPeriod)}"
            : $"{PeriodName(r, run.StartPeriod)} {When(run.StartElapsed, run.StartPeriod)} to {PeriodName(r, run.EndPeriod)} {When(run.EndElapsed, run.EndPeriod)}";
        return $"{run.Team} {run.Score} run ({span})";
    }

    /// <summary>The biggest lead each side held.</summary>
    public static (int Home, int Away) BiggestLeads(GameResult r)
    {
        int h = 0, a = 0;
        foreach (var p in r.Flow) { h = Math.Max(h, p.Home - p.Away); a = Math.Max(a, p.Away - p.Home); }
        return (h, a);
    }

    /// <summary>K29 (run 181): how many times a basket tied the score (0-0 at the tip doesn't count).</summary>
    public static int TimesTied(GameResult r)
    {
        int ties = 0, h = 0, a = 0;
        foreach (var p in r.Flow)
        {
            if ((p.Home != h || p.Away != a) && p.Home == p.Away && p.Home > 0) ties++;
            h = p.Home; a = p.Away;
        }
        return ties;
    }

    /// <summary>How many times the lead changed hands.</summary>
    public static int LeadChanges(GameResult r, double upTo = double.MaxValue)
    {
        int changes = 0, leader = 0;
        foreach (var p in r.Flow)
        {
            if (p.Elapsed > upTo) break;
            int now = Math.Sign(p.Home - p.Away);
            if (now != 0 && leader != 0 && now != leader) changes++;
            if (now != 0) leader = now;
        }
        return changes;
    }

    /// <summary>When the winner took the lead he never lost (H473, run 371).</summary>
    public static double LedForGoodFrom(GameResult r)
    {
        int won = Math.Sign(r.Home.Points - r.Away.Points);
        double at = 0; bool ahead = false;
        foreach (var p in r.Flow)
        {
            bool now = Math.Sign(p.Home - p.Away) == won;
            if (now && !ahead) at = p.Elapsed;
            ahead = now;
        }
        return at;
    }

    private readonly record struct ScoreEvent(bool Home, int Points, FlowPoint Point);

    private static List<ScoreEvent> Events(GameResult r)
    {
        var list = new List<ScoreEvent>();
        int h = 0, a = 0;
        foreach (var p in r.Flow)
        {
            // A possession can see points both ways only at a period change; count each side's share separately.
            if (p.Home > h) list.Add(new ScoreEvent(true, p.Home - h, p));
            if (p.Away > a) list.Add(new ScoreEvent(false, p.Away - a, p));
            h = p.Home; a = p.Away;
        }
        return list;
    }

    /// <summary>Standard normal cumulative distribution (Abramowitz–Stegun 7.1.26, error under 1.5e-7).</summary>
    public static double Phi(double x)
    {
        double t = 1 / (1 + 0.3275911 * Math.Abs(x) / Math.Sqrt(2));
        double y = 1 - (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-x * x / 2);
        return x >= 0 ? (1 + y) / 2 : (1 - y) / 2;
    }
}
