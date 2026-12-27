namespace Hardwood.Core.Presentation;

/// <summary>
/// Run 283 (Danny's Dec 1 note `-2d-movement`, slice V1 of claude/movement-2d-design.md): how a marker runs between the
/// choreographer's keys. Before this, each marker slid from key to key in the key's own time, however far, with an ease
/// that stopped him dead at every key: 2–3% of frames moved faster than 60 ft/s, some keys were 0.05 s apart (a jump
/// across the floor in one frame) and markers sat on top of each other. Now every marker is steered: he paces himself to
/// reach the next key on time, runs no faster than a player can (a sprint is about 22 ft/s, a tired one slower), speeds
/// up and slows down over half a second or so, runs through a key that leads straight on to the next, and keeps a
/// marker's width from everyone else. A key the engine's play needs (the shooter on his spot, the rebounder at the ball)
/// lets him run harder, up to 28 ft/s. If he still can't make it, he arrives late, as a real player would; the ball is
/// drawn from where he actually is. No draw anywhere: the same keys always give the same paths, and nothing here can
/// reach a result.
/// Run 379 (#1677, `claude/movement-calibration-sportvu.md`): the speeds were set from real tracking data (SportVU 2015-16):
/// 12 ft/s relocating in the half court, 15–18 for a cut or a closeout, 17 for a lane in transition, 10 walking it up and
/// 15 pushing it, 22 at most; accelerate at 10 (16 for a play key), brake at 18; teammates 3 ft apart, a man and his
/// opponent 1.75.
/// </summary>
public static class Motion
{
    /// <summary>Sample step of the baked paths (s).</summary>
    public const double Step = 0.05;
    /// <summary>Run 379 (#1677, SportVU 2015-16: half-court offence p90 10.9 ft/s): a player's pace relocating off the ball
    /// in the half court (ft/s). Run 283 had 22 for everything; real players spend 90% of the half court under 11.</summary>
    public const double Run = 12;
    /// <summary>Run 379: a cut or a closeout, the keys the play needs (ft/s; real 15–18). Was 28.</summary>
    public const double HardRun = 18;
    /// <summary>Run 379: a lane in transition and the get-back (ft/s; real p90 15.2, p99 19.9).</summary>
    public const double Lane = 17;
    /// <summary>Run 379: the handler walking it up (real median 8.4 ft/s) and pushing it (about 15).</summary>
    public const double WalkUp = 10, Push = 15;
    /// <summary>Run 379: the fastest anyone is drawn (ft/s): a real player's top speed in a game is about 22 (24 the best
    /// athletes; nobody in 250 player-games reached 28).</summary>
    public const double Sprint = 22;
    /// <summary>Run 379: a defender following his man in the guarding pass may run this fast (he keeps up with a push).</summary>
    public const double FollowRun = 16;
    /// <summary>How fast a player picks up speed (ft/s²), and how fast for a key the play needs (run 379: real p90 9.1,
    /// p99 16.3; was 16 / 26).</summary>
    public const double Accel = 10, HardAccel = 16;
    /// <summary>How hard he can stop for a key the play needs (ft/s², real p99 16.7; was 28); off the ball he brakes at
    /// 0.8 of it (about 14).</summary>
    public const double Brake = 18;
    /// <summary>Run 379 (real: teammates touch in 3.5% of frames, opponents in 29%): teammates' centres stay at least this
    /// far apart (was 2.3 for everyone; a marker is 1.05 ft across the radius, so 2.1 touch) …</summary>
    public const double Gap = 3.0;
    /// <summary>… and a man and an opponent this far (a defender sits a body from his man: his disc is drawn behind).</summary>
    public const double OppGap = 1.75;
    private static double GapOf(int i, int j) => i < 5 == j < 5 ? Gap : OppGap;
    /// <summary>How long after the last key the paths run on, so everyone settles on his spot.</summary>
    public const double Settle = 2.0;
    /// <summary>A key whose next key follows within this long, and somewhere else, is run through, not stopped at.</summary>
    public const double Through = 1.5;
    /// <summary>How far a tired player's top speed drops (at fully tired).</summary>
    public const double TiredDrop = 0.2;

    /// <summary>Run 291 (B2): two guarding keys this close in time (s) make a moving target he follows.</summary>
    public const double FollowGap = 0.15;
    /// <summary>Run 291 (B2): how hard he closes the distance he trails a moving target by (1/s).</summary>
    public const double FollowGain = 5;
    /// <summary>Run 304 (note A): the braking a guarding defender closes on his moving target with (ft/s², inside the
    /// <see cref="Accel"/> he can change speed by, so he can always stop on it).</summary>
    public const double FollowBrake = 8;   // run 379: inside the new Accel (10)
    /// <summary>Run 291 (B2): a closeout's chop: how fast he may still be going at a distance <paramref name="d"/> (ft) from
    /// his spot: about 14 ft/s as he enters the last 6 ft, falling to 5 on it; a braking curve before that.</summary>
    public static double ChopSpeed(double d) => d <= ChopDistance ? 5 + 1.5 * d : Math.Sqrt(14 * 14 + 2 * Brake * (d - ChopDistance));
    public const double ChopDistance = 6;

    /// <summary>A drive or a sprint to a spot with the ball coming (ft/s), for planning how long a move takes.</summary>
    public const double Drive = 15;   // run 379: a cut or drive at a real 15–18 ft/s (was 18 against a 28 cap)

    /// <summary>How long a move from <paramref name="a"/> to <paramref name="b"/> takes at a driving pace, from a standing
    /// start to a stop on the spot (the burst and the stop cost about 0.6 s between them).</summary>
    public static double TimeFor(Spot a, Spot b) => a.DistanceTo(b) / Drive + 0.6;

    /// <summary>The floor and its surround (the scorer's table side is a little wider: subs walk on from there).</summary>
    private static Spot Floor(Spot p) => new(Math.Clamp(p.X, 0.3, 93.7), Math.Clamp(p.Y, 0.3, 50.7));

    /// <summary>Run 290 (Danny's Dec 2 note, B1): the half-width of the smoothing every baked path gets (s). The steering
    /// below still nudges markers apart and stops them on their spots a step at a time; seen at 60 frames a second that
    /// was about 290 jolts a minute over 60 ft/s² (the slide-and-stop look). A short weighted average over ±0.25 s turns
    /// each nudge into a lean and each stop into a plant, and never moves a marker faster than he already ran.</summary>
    public const double Smooth = 0.25;
    /// <summary>Run 290 (B1): the spacing correction after the smoothing is itself averaged over ±0.35 s (a lean away).</summary>
    public const double SpacingSmooth = 0.35;

    public static Spot[][] Run10(IReadOnlyList<List<(double T, Spot P)>> tracks, IReadOnlySet<(int Slot, int Key)> hard, IReadOnlyList<double> top, double end,
        IReadOnlyList<(double X, double Y)>? start = null, IReadOnlySet<(int Slot, int Key)>? follow = null, IReadOnlySet<(int Slot, int Key)>? chop = null,
        IReadOnlySet<(int Slot, int Key)>? carry = null, IReadOnlyDictionary<(int Slot, int Key), double>? caps = null,
        IReadOnlyDictionary<(int Slot, int Key), double>? quick = null, int yields = -1)
    {
        int n = tracks.Count;
        int samples = (int)Math.Ceiling(end / Step) + 1;
        var paths = new Spot[n][];
        var pos = new Spot[n];
        var vx = new double[n]; var vy = new double[n];
        var ptr = new int[n];
        for (int i = 0; i < n; i++)
        {
            paths[i] = new Spot[samples];
            pos[i] = tracks[i].Count > 0 ? tracks[i][0].P : new Spot(47, 25);
            // Run 290 (B1): he carries on at the speed and heading he ended the last possession with (at most a sprint),
            // instead of every possession starting from a stand.
            if (start != null && i < start.Count && double.IsFinite(start[i].X) && double.IsFinite(start[i].Y))
            {
                double sx = start[i].X, sy = start[i].Y, sp = Math.Sqrt(sx * sx + sy * sy);
                double k = sp > HardRun ? HardRun / sp : 1;
                vx[i] = sx * k; vy[i] = sy * k;
            }
        }
        // Run 304: right of way when two markers meet: a man running for a key the play needs (the shooter to his spot)
        // first, then anyone else, and last a defender following his guarding target (he slides round a man, he doesn't
        // wall him off).
        var priority = new int[n];
        // Run 555: what a key says of him (hard, followed, chopped, carried, its own pace and first step) is looked up when he turns to it, not at every
        // step: the lookups were most of a trip's drawing time.
        var on = new int[n]; Array.Fill(on, -1);
        var hardOn = new bool[n]; var followOn = new bool[n]; var chopOn = new bool[n]; var carryOn = new bool[n];
        var capOn = new double[n]; var quickOn = new double[n];   // NaN: none
        for (int s = 0; s < samples; s++)
        {
            double t = s * Step;
            for (int i = 0; i < n; i++) paths[i][s] = pos[i];
            if (s == samples - 1) break;
            for (int i = 0; i < n; i++)
            {
                var keys = tracks[i];
                if (keys.Count == 0) { priority[i] = 1; continue; }
                // The key he's heading for: the first one still ahead of him.
                while (ptr[i] < keys.Count - 1 && keys[ptr[i]].T <= t) ptr[i]++;
                int k = ptr[i];
                var target = keys[k].P;
                double dx = target.X - pos[i].X, dy = target.Y - pos[i].Y;
                double d = Math.Sqrt(dx * dx + dy * dy);
                if (on[i] != k)
                {
                    on[i] = k; hardOn[i] = hard.Contains((i, k)); followOn[i] = follow != null && follow.Contains((i, k)); chopOn[i] = chop != null && chop.Contains((i, k));
                    carryOn[i] = carry != null && carry.Contains((i, k));
                    capOn[i] = caps != null && caps.TryGetValue((i, k), out var c0) ? c0 : double.NaN; quickOn[i] = quick != null && quick.TryGetValue((i, k), out var q0) ? q0 : double.NaN;
                }
                bool isHard = hardOn[i];
                double cap = isHard ? Math.Max(top[i], HardRun) : top[i];
                // Run 379 (#1677): a key may carry its own pace (the walk-up, the push, a lane in transition), scaled by
                // how tired he is like his half-court pace (top / Run), never past a sprint.
                if (!double.IsNaN(capOn[i])) cap = Math.Min(Sprint, capOn[i] * Math.Min(1, top[i] / Run));
                double left = keys[k].T - t;
                // He aims to be there a little early (a key the play needs: well early, then he waits on it).
                double want = left > Step ? Math.Min(cap, isHard ? d / left * 1.5 + 3 : d / left * 1.2) : cap;
                // He runs through a key that leads straight on somewhere else; otherwise he slows to stand on it.
                bool through = k + 1 < keys.Count && keys[k + 1].T - keys[k].T < Through && keys[k + 1].P.DistanceTo(target) > 0.5;
                // Run 292 (B3, the push): a key he carries on from (the outlet's catch, the steal) is met on time, not
                // early, and in its last 2.5 ft he already heads for the next one: he is running as the ball arrives.
                if (carryOn[i] && k + 1 < keys.Count)
                {
                    through = true;
                    if (left > Step) want = Math.Min(cap, d / left * 1.1 + 1);
                    if (d < 2.5)
                    {
                        target = keys[k + 1].P; dx = target.X - pos[i].X; dy = target.Y - pos[i].Y; d = Math.Sqrt(dx * dx + dy * dy);
                        double left2 = keys[k + 1].T - t;
                        want = left2 > Step ? Math.Min(cap, Math.Max(want, d / left2 * 1.2)) : cap;
                    }
                }
                // Run 291 (B2): a guarding target redrawn every 0.1 s is a moving point he follows, not a spot to stop on.
                bool follows = followOn[i] && k + 1 < keys.Count && keys[k + 1].T - keys[k].T <= FollowGap;
                if (follows) { through = true; if (double.IsNaN(capOn[i])) cap = Math.Max(cap, FollowRun * Math.Min(1, top[i] / Run)); }   // run 557: or at the pace the key gives him (getting back)
                // Run 555: and of two such men the defender (the side `yields`, 0 or 5) gives way: the driver was held off the rim by the help.
                priority[i] = isHard ? yields >= 0 && i / 5 == yields / 5 ? 1 : 2 : follows ? 0 : 1;
                // Run 291 (B2): a closeout's last 6 ft are a chop: he brakes into it and comes in on short steps.
                if (chopOn[i]) want = Math.Min(want, ChopSpeed(d));
                // Run 290 (B1): off the ball he brakes on a curve he can hold (it assumed 28 ft/s² while the turn rate allowed
                // 16, so he came in too fast and was stopped dead on the spot), and eases the last foot onto it. A key the play needs
                // (a closeout, the shooter's spot) keeps the late, hard stop: he gets there on time.
                if (!through) want = Math.Min(want, isHard ? Math.Sqrt(2 * Brake * d)
                    : Math.Min(Math.Sqrt(2 * Brake * 0.8 * Math.Max(0, d - 0.05)), d / (3 * Step)));
                double wx = d > 1e-6 ? dx / d * want : 0, wy = d > 1e-6 ? dy / d * want : 0;
                if (follows)
                {
                    // He runs with the target (its own speed, from this key to the next) and closes what he trails by.
                    // Run 304 (Danny's note A, "defensive players make random movements and play way out position"): the
                    // closing speed is held to what he can still stop from (FollowBrake), so he settles on the target
                    // instead of overshooting it by up to 15 ft and circling back (the old pull, 5/s capped only by a
                    // 22 ft/s run against 16 ft/s² of braking, orbited a still target for seconds).
                    double span = Math.Max(1e-3, keys[k + 1].T - keys[k].T);
                    double close = d > 1e-6 ? Math.Min(d * FollowGain, Math.Sqrt(2 * FollowBrake * d)) / d : 0;
                    wx = (keys[k + 1].P.X - target.X) / span + dx * close;
                    wy = (keys[k + 1].P.Y - target.Y) / span + dy * close;
                    double wl = Math.Sqrt(wx * wx + wy * wy);
                    if (wl > cap) { wx *= cap / wl; wy *= cap / wl; }
                }
                double ax = wx - vx[i], ay = wy - vy[i];
                double a = Math.Sqrt(ax * ax + ay * ay), lim = (isHard ? HardAccel : Accel) * Step;
                // Run 553 (MV1): his own first step. He can always stop harder than he starts, enough to hold the braking curve above.
                if (quickOn[i] is var qa && !double.IsNaN(qa)) lim = (ax * vx[i] + ay * vy[i] < 0 ? Math.Max(qa, Brake * 1.15) : qa) * Step;
                if (a > lim) { ax *= lim / a; ay *= lim / a; }
                vx[i] += ax; vy[i] += ay;
                double mx = vx[i] * Step, my = vy[i] * Step;
                // Never past a spot he means to stand on.
                if (!through && (mx * mx + my * my >= d * d || d < 0.02)) { pos[i] = target; vx[i] = 0; vy[i] = 0; }
                else pos[i] = Floor(new Spot(pos[i].X + mx, pos[i].Y + my));
            }
            // Spacing: no marker on top of another (each gives way half the overlap, softly, so nobody jumps).
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    double dx = pos[j].X - pos[i].X, dy = pos[j].Y - pos[i].Y;
                    double gap = GapOf(i, j), d2 = dx * dx + dy * dy;
                    if (d2 >= gap * gap) continue;
                    double d = Math.Sqrt(d2);
                    if (d < 1e-6) { dx = j < 5 == i < 5 ? 0 : 1; dy = j < 5 == i < 5 ? 1 : 0; d = 1; }
                    double push = Math.Min((gap - Math.Max(d, 1e-6)) * 0.5, Run * Step * 0.5);
                    double ux = dx / Math.Max(d, 1e-6), uy = dy / Math.Max(d, 1e-6);
                    // Run 304 (note A): with defenders now standing on their men, a man running for his spot was held off it
                    // by the man guarding him (a stall of a second): the one with less right of way gives way.
                    // Run 555: a man running for a key the play needs isn't moved at all by the side that yields (the shooter was leant off his spot).
                    double pi = yields >= 0 && i / 5 != j / 5 && Math.Max(priority[i], priority[j]) == 2 ? priority[i] == 2 ? 0 : 2 * push : priority[i] == priority[j] ? push : priority[i] > priority[j] ? 0.5 * push : 1.5 * push, pj = 2 * push - pi;
                    pos[i] = Floor(new Spot(pos[i].X - ux * pi, pos[i].Y - uy * pi));
                    pos[j] = Floor(new Spot(pos[j].X + ux * pj, pos[j].Y + uy * pj));
                }
        }
        // How much of each sample is pinned to a key the play needs (0–1): the spacing correction below leaves those alone.
        var pin = new double[n][];
        for (int i = 0; i < n; i++) pin[i] = new double[samples];
        for (int i = 0; i < n; i++)
        {
            var raw = paths[i];
            var sm = Smoothed(raw);
            // A key the play needs (the shooter on his spot, the closeout at the catch) is kept exactly: around its time
            // the drawn path is the steered one, blending back to the smoothed one over a quarter second either side.
            foreach (var (slot, key) in hard)
            {
                if (slot != i || key >= tracks[i].Count) continue;
                double kt = tracks[i][key].T;
                int a = Math.Max(1, (int)Math.Floor((kt - 0.35) / Step)), b = Math.Min(samples - 1, (int)Math.Ceiling((kt + 0.35) / Step));
                for (int s = a; s <= b; s++)
                {
                    double w = Math.Clamp(1 - (Math.Abs(s * Step - kt) - 0.1) / 0.25, 0, 1);
                    if (w > 0) pin[i][s] = Math.Max(pin[i][s], w);
                    if (w > 0) sm[s] = new Spot(sm[s].X + (raw[s].X - sm[s].X) * w, sm[s].Y + (raw[s].Y - sm[s].Y) * w);
                }
            }
            paths[i] = sm;
        }
        // The average can bring two markers the steering held apart back into touch: push them apart again, by a
        // correction that is itself smoothed (a lean away, not a nudge), and never at the first sample (the seam).
        for (int pass = 0; pass < 3; pass++)
        {
            var corr = new Spot[n][];
            for (int i = 0; i < n; i++) corr[i] = new Spot[samples];
            bool any = false; var moved = new bool[n];
            for (int s = 1; s < samples; s++)
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                    {
                        double dx = paths[j][s].X - paths[i][s].X, dy = paths[j][s].Y - paths[i][s].Y;
                        double gap = GapOf(i, j), d2 = dx * dx + dy * dy;
                        if (d2 >= gap * gap) continue;
                        double d = Math.Sqrt(d2);
                        any = moved[i] = moved[j] = true;
                        if (d < 1e-6) { dx = j < 5 == i < 5 ? 0 : 1; dy = j < 5 == i < 5 ? 1 : 0; d = 1; }
                        double push = (gap - Math.Max(d, 1e-6)) * 0.5;
                        double ux = dx / Math.Max(d, 1e-6) * push, uy = dy / Math.Max(d, 1e-6) * push;
                        corr[i][s] = new Spot(corr[i][s].X - ux, corr[i][s].Y - uy);
                        corr[j][s] = new Spot(corr[j][s].X + ux, corr[j][s].Y + uy);
                    }
            if (!any) break;
            for (int i = 0; i < n; i++)
            {
                if (!moved[i]) continue;   // nobody touched him: nothing to correct
                var sm = Smoothed(corr[i], SpacingSmooth);
                for (int s = 1; s < samples; s++)
                {
                    double keep = 1 - pin[i][s];
                    paths[i][s] = Floor(new Spot(paths[i][s].X + sm[s].X * keep, paths[i][s].Y + sm[s].Y * keep));
                }
            }
        }
        return paths;
    }

    /// <summary>Run 290 (B1): a triangle-weighted average over ±<see cref="Smooth"/>. Before the first sample the path is
    /// mirrored through it (2·p0 − p), so the first point and the speed he started with are kept exactly: a possession
    /// still starts where and how the last one ended. Past the last sample he stands.</summary>
    public static Spot[] Smoothed(Spot[] p, double? half = null)
    {
        int h = (int)Math.Round((half ?? Smooth) / Step), len = p.Length;
        if (len < 3 || h < 1) return p;
        var o = new Spot[len];
        o[0] = p[0];
        double all = (h + 1.0) * (h + 1);
        for (int s = 1; s < len; s++)
        {
            if (s >= h && s + h < len)
            {
                // (The usual case, away from both ends.)
                double sx = 0, sy = 0;
                for (int k = -h; k <= h; k++) { double wk = h + 1 - Math.Abs(k); sx += p[s + k].X * wk; sy += p[s + k].Y * wk; }
                o[s] = new Spot(sx / all, sy / all);
                continue;
            }
            double x = 0, y = 0, w = 0;
            for (int k = -h; k <= h; k++)
            {
                int j = s + k;
                double wk = h + 1 - Math.Abs(k);
                Spot q = j < 0 ? new Spot(2 * p[0].X - p[Math.Min(-j, len - 1)].X, 2 * p[0].Y - p[Math.Min(-j, len - 1)].Y) : p[Math.Min(j, len - 1)];
                x += q.X * wk; y += q.Y * wk; w += wk;
            }
            o[s] = new Spot(x / w, y / w);
        }
        return o;
    }
}
