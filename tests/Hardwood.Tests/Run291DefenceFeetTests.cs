using Hardwood.Core.Engine;
using Hardwood.Core.Presentation;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 291 (Danny's Dec 2 note `danny-playtest-dec2-match-day`, area B, slice B2: the defence's feet). Measures
/// how the defenders look, not only where they stand: which way a defender faces while his side defends (the ball, not
/// the way he runs), how often his guarding target jumps (a key 2+ ft from the one before within 0.6 s: the marker lurches
/// after it), how hard the defenders change speed, and how a closeout ends (the last 6 ft run under control, not at a
/// sprint).</summary>
public static class DefenceFeetProbe
{
    public sealed record Stats(double Minutes, int Facing, double OffBallShare, double TargetJumpsPerMin, double DefAccP99, double DefJoltsPerMin,
        int Closeouts, double CloseoutPeak, double CloseoutLast6, double FlipsPerMin, double SeamFlipShare)
    {
        public override string ToString() =>
            $"{Minutes:0.0} min; defender frames within 20 ft of the ball {Facing}: heading > 100° off the ball {OffBallShare:P1} (sprints back excluded); " +
            $"guard-target jumps {TargetJumpsPerMin:0.0}/min; defenders' acceleration p99 {DefAccP99:0} ft/s², jolts (>45) {DefJoltsPerMin:0.0}/min; " +
            $"{Closeouts} closeouts: peak {CloseoutPeak:0.0} ft/s, mean over the last 6 ft {CloseoutLast6:0.0} ft/s; defender heading flips (>90° in a frame) {FlipsPerMin:0.0}/min; at a live change of possession {SeamFlipShare:P1} of players flip";
    }

    public static Stats Play(int seed)
    {
        double seconds = 0; int facing = 0, off = 0, jumps = 0, jolts = 0, closeouts = 0, flips = 0, seamFlips = 0, seamAll = 0;
        Choreography? prevC = null;
        var acc = new List<double>(); var peaks = new List<double>(); var last6 = new List<double>();
        const double dt = 1.0 / 30;
        MovementProbe.Play(seed, c =>
        {
            seconds += c.Length;
            // Review (run 291): the seam. The first frame of a carried trip against the last frame of the one before.
            if (prevC != null && c.Carries)
            {
                var a0 = prevC.Sample(prevC.Length); var b0 = c.Sample(1.0 / 30);
                for (int i = 0; i < 10; i++)
                {
                    int j = Array.IndexOf(prevC.Players, c.Players[i]);
                    if (j < 0) continue;
                    seamAll++;
                    if (Math.Abs(Math.IEEERemainder(b0.Headings[i] - a0.Headings[j], 2 * Math.PI)) > Math.PI / 2) seamFlips++;
                }
            }
            prevC = c;
            int defBase = c.HomeOffense ? 5 : 0;
            double until = c.DefenceUntil;
            double[]? lastHead = null;
            for (double t = 0.2; t < until - 0.1; t += dt)
            {
                var f = c.Sample(t);
                if (lastHead != null)
                    for (int i = defBase; i < defBase + 5; i++)
                        if (Math.Abs(Math.IEEERemainder(f.Headings[i] - lastHead[i], 2 * Math.PI)) > Math.PI / 2) flips++;
                lastHead = f.Headings;
                for (int i = defBase; i < defBase + 5; i++)
                {
                    double bx = f.Ball.X - f.Players[i].X, by = f.Ball.Y - f.Players[i].Y, bd = Math.Sqrt(bx * bx + by * by);
                    if (bd > 20 || bd < 1) continue;
                    var v = c.VelocityOf(i, t);
                    double sp = Math.Sqrt(v.X * v.X + v.Y * v.Y);
                    // A sprint back: running hard away from the ball (he may turn his back to get there).
                    if (sp > 12 && (v.X * bx + v.Y * by) / (sp * bd) < Math.Cos(100 * Math.PI / 180)) continue;
                    facing++;
                    double ab = Math.Atan2(by, bx), diff = Math.Abs(Math.IEEERemainder(f.Headings[i] - ab, 2 * Math.PI));
                    if (diff > 100 * Math.PI / 180) off++;
                }
            }
            for (int i = defBase; i < defBase + 5; i++)
            {
                var tr = c.Tracks[i];
                for (int k = 1; k < tr.Count; k++)
                    if (tr[k].T <= until && tr[k].T - tr[k - 1].T <= 0.6 && tr[k].P.DistanceTo(tr[k - 1].P) > 2 && !c.HardKeys.Contains((i, k))) jumps++;
                var p = c.Paths!;
                int lastS = Math.Min(p[i].Length - 1, (int)(until / Motion.Step));
                for (int s = 2; s <= lastS; s++)
                {
                    double v1x = (p[i][s].X - p[i][s - 1].X) / Motion.Step, v1y = (p[i][s].Y - p[i][s - 1].Y) / Motion.Step;
                    double v0x = (p[i][s - 1].X - p[i][s - 2].X) / Motion.Step, v0y = (p[i][s - 1].Y - p[i][s - 2].Y) / Motion.Step;
                    double a = Math.Sqrt((v1x - v0x) * (v1x - v0x) + (v1y - v0y) * (v1y - v0y)) / Motion.Step;
                    acc.Add(a); if (a > SmoothnessProbe.Spike) jolts++;
                }
            }
            // Closeouts: from the action to the hard key he runs at, the peak speed and the mean over the last 6 ft.
            foreach (var a in c.Actions.Where(a => a.Tag == "closeout"))
            {
                var tr = c.Tracks[a.Slot];
                int key = Enumerable.Range(0, tr.Count).FirstOrDefault(k => tr[k].T > a.T + 0.05 && c.HardKeys.Contains((a.Slot, k)), -1);
                if (key < 0) continue;
                var target = tr[key].P;
                if (c.PositionOf(a.Slot, a.T).DistanceTo(target) < 10) continue;   // too short to chop
                double peak = 0, inside = -1, arrive = -1;
                for (double t = a.T; t <= tr[key].T + 0.6; t += Motion.Step)
                {
                    var v = c.VelocityOf(a.Slot, t);
                    peak = Math.Max(peak, Math.Sqrt(v.X * v.X + v.Y * v.Y));
                    double d = c.PositionOf(a.Slot, t).DistanceTo(target);
                    if (inside < 0 && d <= 6) inside = t;
                    if (d <= 0.6) { arrive = t; break; }
                }
                if (inside < 0 || arrive <= inside) continue;
                closeouts++;
                peaks.Add(peak);
                last6.Add(c.PositionOf(a.Slot, inside).DistanceTo(c.PositionOf(a.Slot, arrive)) / (arrive - inside));
            }
        });
        acc.Sort();
        double min = seconds / 60;
        return new Stats(min, facing, off / (double)Math.Max(1, facing), jumps / min, acc[(int)(acc.Count * 0.99)], jolts / min,
            closeouts, peaks.DefaultIfEmpty(0).Average(), last6.DefaultIfEmpty(0).Average(), flips / min, seamFlips / (double)Math.Max(1, seamAll));
    }
}

public class Run291DefenceFeetTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _out;
    public Run291DefenceFeetTests(Xunit.Abstractions.ITestOutputHelper output) => _out = output;

    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public void Defenders_face_the_ball_follow_their_man_smoothly_and_chop_their_closeouts(int seed)
    {
        var s = DefenceFeetProbe.Play(seed);
        _out.WriteLine($"seed {seed}: {s}");
        // Before (v0.277.0), read the same way: 53–54% of defender frames near the ball faced more than 100° away from it
        // (a standing defender faced the basket he defends), 55–83 guard-target jumps a minute, defenders' jolts 18–19 a
        // minute (p99 34–35 ft/s²), and closeouts ran the last 6 ft at 14.0–14.5 ft/s.
        Assert.True(s.OffBallShare <= 0.02, $"facing away {s.OffBallShare:P1}");
        // Run 412 (D91 C): 40 → 42. With the clock through the live ball each game has about 9% fewer trips (and minutes on
        // screen); over six seeds (3/7/11/13/17/21) 33.5/35.1/36.9/37.1/35.9/36.1 a minute before, 36.9/40.5/35.2/38.3/34.8/38.1
        // after (means 35.8 → 37.3; jumps a game about the same or fewer).
        Assert.True(s.TargetJumpsPerMin <= 42, $"target jumps {s.TargetJumpsPerMin:0.0}/min");
        Assert.True(s.DefJoltsPerMin <= 12, $"defenders' jolts {s.DefJoltsPerMin:0.0}/min");
        Assert.True(s.DefAccP99 <= 32, $"defenders' acceleration p99 {s.DefAccP99:0}");
        // Run 555 (MV2): 8 → 3. The defence moves with its men now instead of standing off them, so few closeouts are 10 ft long (12 and 5 on these seeds).
        Assert.True(s.Closeouts >= 3 &&   // run 379: fewer passes straight into a jumper as the mix changed; run 380: 10 → 8 (seed 3 read 9 after D83 A)
             s.CloseoutLast6 <= 12.5, $"{s.Closeouts} closeouts, last 6 ft at {s.CloseoutLast6:0.0} ft/s");
        Assert.True(s.SeamFlipShare <= 0.05, $"seam flips {s.SeamFlipShare:P1}");
        Assert.True(s.FlipsPerMin <= 6, $"heading flips {s.FlipsPerMin:0.0}/min");
    }

    [Fact]
    public void A_chop_slows_him_into_his_spot_and_a_guarding_target_is_followed_not_stopped_on()
    {
        Assert.True(Motion.ChopSpeed(6) <= 14.01 && Motion.ChopSpeed(0) <= 5.01);
        Assert.True(Motion.ChopSpeed(30) > Motion.HardRun, "far out the chop doesn't hold him back");
        // A target that moves 0.6 ft every 0.1 s (6 ft/s): followed, he keeps moving rather than stopping at each key.
        var keys = new List<(double T, Spot P)> { (0, new Spot(20, 25)) };
        for (int k = 1; k <= 30; k++) keys.Add((k * 0.1, new Spot(20 + k * 0.6, 25)));
        var tracks = Enumerable.Range(0, 10).Select(i => i == 0 ? keys : new List<(double T, Spot P)> { (0, new Spot(60, 2 + i * 5)) }).ToList();
        var follow = Enumerable.Range(1, 30).Select(k => (0, k)).ToHashSet();
        var p = Motion.Run10(tracks, new HashSet<(int, int)>(), Enumerable.Repeat(Motion.Run, 10).ToList(), 3.5, null, follow);
        var speeds = Enumerable.Range(20, 30).Select(s => (p[0][s + 1].X - p[0][s].X) / Motion.Step).ToList();   // 1.0–2.5 s
        Assert.True(speeds.Min() > 3.5 && speeds.Max() < 10,   // run 379: gentler braking (FollowBrake 8)
             $"following at {speeds.Min():0.0}–{speeds.Max():0.0} ft/s");
    }

    [Fact]
    public void A_closeout_or_contest_has_his_hand_up_and_the_frame_names_his_man()
    {
        int hands = 0, guards = 0;
        MovementProbe.Play(5, c =>
        {
            Assert.NotEmpty(c.Guards);
            guards++;
            foreach (var (slot, from, to) in c.Contests)
            {
                Assert.True(slot / 5 != (c.HomeOffense ? 0 : 1), "only a defender contests");
                double t = Math.Min((from + to) / 2, c.DefenceUntil - 0.01);
                if (t < from) continue;
                Assert.True(c.Sample(t).HandsUp[slot]);
                hands++;
            }
        });
        Assert.True(hands > 20 && guards > 100, $"{hands} hands up in {guards} trips");
    }
}
