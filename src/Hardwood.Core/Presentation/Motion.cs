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
/// </summary>
public static class Motion
{
    /// <summary>Sample step of the baked paths (s).</summary>
    public const double Step = 0.05;
    /// <summary>A player's running speed off the ball (ft/s, about 15 mph).</summary>
    public const double Run = 22;
    /// <summary>The most a player runs for a key the play needs (ft/s, about 19 mph: an all-out sprint).</summary>
    public const double HardRun = 28;
    /// <summary>How fast a player picks up speed (ft/s²), and how fast for a key the play needs.</summary>
    public const double Accel = 16, HardAccel = 26;
    /// <summary>How hard he can stop (ft/s²): he starts slowing early enough to stand on his spot (about 0.8 s from a run).</summary>
    public const double Brake = 28;
    /// <summary>Two markers' centres stay at least this far apart (a marker is 1.05 ft across the radius, so 2.1 touch).</summary>
    public const double Gap = 2.3;
    /// <summary>How long after the last key the paths run on, so everyone settles on his spot.</summary>
    public const double Settle = 2.0;
    /// <summary>A key whose next key follows within this long, and somewhere else, is run through, not stopped at.</summary>
    public const double Through = 1.5;
    /// <summary>How far a tired player's top speed drops (at fully tired).</summary>
    public const double TiredDrop = 0.2;

    /// <summary>A drive or a sprint to a spot with the ball coming (ft/s), for planning how long a move takes.</summary>
    public const double Drive = 18;

    /// <summary>How long a move from <paramref name="a"/> to <paramref name="b"/> takes at a driving pace, from a standing
    /// start to a stop on the spot (the burst and the stop cost about 0.6 s between them).</summary>
    public static double TimeFor(Spot a, Spot b) => a.DistanceTo(b) / Drive + 0.6;

    /// <summary>The floor and its surround (the scorer's table side is a little wider: subs walk on from there).</summary>
    private static Spot Floor(Spot p) => new(Math.Clamp(p.X, 0.3, 93.7), Math.Clamp(p.Y, 0.3, 50.7));

    public static Spot[][] Run10(IReadOnlyList<List<(double T, Spot P)>> tracks, IReadOnlySet<(int Slot, int Key)> hard, IReadOnlyList<double> top, double end)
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
        }
        for (int s = 0; s < samples; s++)
        {
            double t = s * Step;
            for (int i = 0; i < n; i++) paths[i][s] = pos[i];
            if (s == samples - 1) break;
            for (int i = 0; i < n; i++)
            {
                var keys = tracks[i];
                if (keys.Count == 0) continue;
                // The key he's heading for: the first one still ahead of him.
                while (ptr[i] < keys.Count - 1 && keys[ptr[i]].T <= t) ptr[i]++;
                int k = ptr[i];
                var target = keys[k].P;
                double dx = target.X - pos[i].X, dy = target.Y - pos[i].Y;
                double d = Math.Sqrt(dx * dx + dy * dy);
                bool isHard = hard.Contains((i, k));
                double cap = isHard ? Math.Max(top[i], HardRun) : top[i];
                double left = keys[k].T - t;
                // He aims to be there a little early (a key the play needs: well early, then he waits on it).
                double want = left > Step ? Math.Min(cap, isHard ? d / left * 1.5 + 3 : d / left * 1.2) : cap;
                // He runs through a key that leads straight on somewhere else; otherwise he slows to stand on it.
                bool through = k + 1 < keys.Count && keys[k + 1].T - keys[k].T < Through && keys[k + 1].P.DistanceTo(target) > 0.5;
                if (!through) want = Math.Min(want, Math.Sqrt(2 * Brake * d));
                double wx = d > 1e-6 ? dx / d * want : 0, wy = d > 1e-6 ? dy / d * want : 0;
                double ax = wx - vx[i], ay = wy - vy[i];
                double a = Math.Sqrt(ax * ax + ay * ay), lim = (isHard ? HardAccel : Accel) * Step;
                if (a > lim) { ax *= lim / a; ay *= lim / a; }
                vx[i] += ax; vy[i] += ay;
                double mx = vx[i] * Step, my = vy[i] * Step;
                // Never past a spot he means to stand on.
                if (!through && mx * mx + my * my >= d * d) { pos[i] = target; vx[i] = 0; vy[i] = 0; }
                else pos[i] = Floor(new Spot(pos[i].X + mx, pos[i].Y + my));
            }
            // Spacing: no marker on top of another (each gives way half the overlap, softly, so nobody jumps).
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    double dx = pos[j].X - pos[i].X, dy = pos[j].Y - pos[i].Y;
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (d >= Gap) continue;
                    if (d < 1e-6) { dx = j < 5 == i < 5 ? 0 : 1; dy = j < 5 == i < 5 ? 1 : 0; d = 1; }
                    double push = Math.Min((Gap - Math.Max(d, 1e-6)) * 0.5, Run * Step * 0.5);
                    double ux = dx / Math.Max(d, 1e-6), uy = dy / Math.Max(d, 1e-6);
                    pos[i] = Floor(new Spot(pos[i].X - ux * push, pos[i].Y - uy * push));
                    pos[j] = Floor(new Spot(pos[j].X + ux * push, pos[j].Y + uy * push));
                }
        }
        return paths;
    }
}
