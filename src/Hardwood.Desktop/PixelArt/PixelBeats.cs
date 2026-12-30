using Hardwood.Core.Engine;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V1: what each man does in one trip, read from what the choreography already says: a shot leaving his hands, a pass, a rebound, a block, a screen. The simulation's
/// times are the truth and a pose is timed to meet them; nothing here moves anybody or decides anything.
/// </summary>
public sealed class PixelBeats
{
    /// <summary>One man's act over [From, To]; <see cref="At"/> is the moment it turns on (the release, the catch, the block) and <see cref="End"/> when a dunk's ball reaches the rim. <see cref="With"/>: the man a pass goes to or comes from, or the one a hand reaches at.</summary>
    public readonly record struct Beat(int Slot, Act Act, double From, double To, double At, double End, double Leap, bool Floor = false, int With = -1, DunkStyle Style = DunkStyle.OneHand)
    {
        /// <summary>Visual run V7: how long after the ball is through he holds on to the rim.</summary>
        public double Hangs { get; init; }
        /// <summary>Visual run V23: when a jump shooter began to bring the ball up.</summary>
        public double Gathers { get; init; }
        // Visual run V24: the sort of shot or pass; which way he faces as he throws it, and how far off its plain way the ball leaves him (art pixels).
        public ShotKind Shot { get; init; }
        public PassKind Pass { get; init; }
        public (double X, double Y) Faces { get; init; }
        public (double X, double Y) Off { get; init; }
        // Visual run V26: when he caught the lob he is dunking (0: it wasn't one); how he blocks a shot, whether he ran it down from behind, and the top of the jump he was in already (0: none).
        public double Lobbed { get; init; }
        public BlockKind Block { get; init; }
        public bool Chases { get; init; }
        public double Rose { get; init; }
        /// <summary>When a blocked ball first comes down to the floor (0: it doesn't, or the choreography has no bounce for it).</summary>
        public double Lands { get; init; }
    }

    private readonly List<Beat> _all = new();
    public Choreography Script { get; }
    public IReadOnlyList<Beat> All => _all;

    public PixelBeats(Choreography c)
    {
        Script = c;
        foreach (var s in c.Ball)
        {
            if (s.Holder < 0) continue;
            if (s.Mode == BallMode.Pass) 
            {
                // (A pass that needs longer in the air is drawn leaving his hands sooner than its segment says: read when it does.
                // It counts only if he had it: a man who picks it up and throws it in at once never holds it.)
                double t0 = s.T0, let = t0; if (c.Drawn is { } d0) { while (let > s.T0 - 0.8 && let > 0.02 && d0.At(let - 0.02).Holder != s.Holder) let -= 0.02; if (let > 0.02 && d0.At(let - 0.02).Holder == s.Holder) t0 = let; }
                _all.Add(new(s.Holder, Act.Pass, t0 - 0.14, t0 + 0.3, t0, s.T1, 0, With: s.To));
                if (s.To >= 0) _all.Add(new(s.To, Act.Catch, Math.Max(t0, s.T1 - 0.34), s.T1 + 0.1, s.T1, s.T1, 0, With: s.Holder));
                continue;
            }
            if (s.Mode != BallMode.Shot) continue;
            var shot = ShotOf(c, s);
            if (s.FreeThrow) _all.Add(new(s.Holder, Act.Shoot, s.T0 - 0.45, s.T0 + 0.5, s.T0, s.T1, 0, true) { Gathers = PixelForms.From(c, s.Holder, s.T0) });
            else if (shot is { } d && Choreography.IsDunk(d)) {
                var style = PixelDunk.Of(d.Actor!, d); double hangs = 0;
                // (He hangs only while the choreography leaves him under the rim.)
                if (style == DunkStyle.Hang) { var under = c.PositionOf(s.Holder, s.T1); while (hangs < PixelDunk.HangFor && s.T1 + hangs + 0.3 < c.Length && c.PositionOf(s.Holder, s.T1 + hangs + 0.2).DistanceTo(under) < 1.5) hangs += 0.05; }
                _all.Add(new(s.Holder, Act.Dunk, s.T0 - PixelDunk.Lead(style), s.T1 + 0.32 + hangs, s.T0, s.T1, 13, Style: style) { Hangs = hangs });
            }
            else if (shot is { Zone: ShotZone.Rim }) _all.Add(new(s.Holder, Act.Layup, s.T0 - 0.32, s.T0 + 0.42, s.T0, s.T1, 10));
            else _all.Add(new(s.Holder, Act.Shoot, s.T0 - 0.42, s.T0 + 0.5, s.T0, s.T1, 8) { Gathers = PixelForms.From(c, s.Holder, s.T0) });
            // A three or a dunk that goes in: his arms go up for a moment, if he isn't already running back.
            if (shot is { Made: true } m && (m.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree || Choreography.IsDunk(m)))
                _all.Add(new(s.Holder, Act.Cheer, s.T1 + 0.4, s.T1 + 1.2, s.T1, s.T1, 0));
        }
        // Visual run V3: a man near the shooter with a hand up goes up with him, a moment late.
        foreach (var s in c.Ball)
        {
            if (s.Mode != BallMode.Shot || s.Holder < 0 || s.FreeThrow) continue;
            var from = c.PositionOf(s.Holder, s.T0); int best = -1; double near = 5.5;
            foreach (var (slot, a, b) in c.Contests) if (slot / 5 != s.Holder / 5 && s.T0 >= a - 0.1 && s.T0 <= b + 0.1 && c.PositionOf(slot, s.T0).DistanceTo(from) is var d && d < near) (best, near) = (slot, d);
            if (best >= 0) _all.Add(new(best, Act.Contest, s.T0 - 0.2, s.T0 + 0.42, s.T0 + 0.08, s.T0, 8, With: s.Holder));
        }
        foreach (var f in c.Flashes) if (f.Kind == FlashKind.Steal && f.Slot >= 0) _all.Add(new(f.Slot, Act.Reach, f.T - 0.22, f.T + 0.25, f.T, f.T, 0));
        foreach (var f in c.Flashes) if (f.Kind == FlashKind.Block) _all.Add(new(f.Slot, Act.Block, f.T - 0.28, f.T + 0.36, f.T, f.T, 11));
        foreach (var (t, e) in c.Moments)
            if (e.Kind is PlayKind.DefensiveRebound or PlayKind.OffensiveRebound && e.Actor is { } who && Array.IndexOf(c.Players, who) is >= 0 and var r)
            {
                // Visual run V3: he goes up when the ball is there to go up for. One that comes to him late or from far off he runs down and gathers in.
                double got = t; if (c.Drawn is { } d1) while (got < t + 1.2 && d1.At(got).Holder != r) got += 0.02;
                if (c.Drawn is { } d2 && (got > t + 0.4 || d2.At(got - 0.15).Ball.DistanceTo(c.PositionOf(r, got)) > 6)) { if (got < t + 1.2) _all.Add(new(r, Act.Catch, got - 0.3, got + 0.1, got, got, 0)); continue; }
                _all.Add(new(r, Act.Rebound, got - 0.27, got + 0.25, got, got, 10));
                // The nearest man of the other side goes up for it too, and doesn't get as high.
                var at = c.PositionOf(r, got); int best = -1; double near = 6;
                for (int k = 0; k < 5; k++) { int o = r < 5 ? 5 + k : k; double d = c.PositionOf(o, got).DistanceTo(at); if (d < near) (best, near) = (o, d); }
                if (best >= 0) _all.Add(new(best, Act.Rebound, got - 0.22, got + 0.3, got + 0.04, got, 6));
            }
        foreach (var a in c.Actions) if (a.Tag == "box-out") _boxOuts.Add(a.T);
        foreach (var s in c.Ball) if (s.FreeThrow) _line.Add((s.T0, s.Holder));
        foreach (var a in c.Actions) if (a.Tag == "screen" && a.Slot >= 0) _all.Add(new(a.Slot, Act.Screen, a.T - 0.1, a.T + 0.7, a.T, a.T, 0));
        // Visual run V11: the rest of a man's trade.
        _all.AddRange(PixelMoves.Of(c, _all)); foreach (var b in _all) if (b.Act == Act.Inbound) ThrowIn = b; _caller = PixelMoves.Caller(c); _pointers = PixelMoves.Pointers(c); PixelGestures.Add(c, _all); PixelForms.Routines(c, _all); Sorts(); AtTheRim(); Steps(); PixelContact.Add(c, _all); PixelMob.Add(c, _all);
    }

    /// <summary>Visual run V24: which sort of shot and pass each is. (Last, when it is known who posted up and which pass is a throw-in.)</summary>
    private void Sorts()
    {
        for (int i = 0; i < _all.Count; i++)
        {
            var b = _all[i];
            if (b.Act == Act.Pass && !(ThrowIn is { } t && t.Slot == b.Slot && t.End == b.End)) _all[i] = PixelPasses.Of(Script, b);
            else if (b.Act is Act.Shoot or Act.Layup && !b.Floor && Script.Ball.FirstOrDefault(s => s.Mode == BallMode.Shot && s.Holder == b.Slot && s.T0 == b.At) is { } s && ShotOf(Script, s) is { } e)
                _all[i] = b with { Shot = PixelShots.Of(Script, s, e, _all.Any(x => x.Act == Act.Post && x.Slot == b.Slot && x.To > b.At - 1.2 && x.From < b.At)) };
        }
    }
    /// <summary>Visual run V26: the lobs, and how each block is made (<see cref="PixelRim"/>).</summary>
    private void AtTheRim()
    {
        foreach (var s in Script.Ball)
        {
            if (s.Mode != BallMode.Shot || s.Holder < 0 || s.FreeThrow || ShotOf(Script, s) is not { } e) continue; bool lob = false;
            int at = _all.FindIndex(b => b.Slot == s.Holder && b.Act is Act.Layup or Act.Dunk && b.At == s.T0);
            if (at >= 0 && PixelRim.Lob(Script, _all[at], e, _all, ThrowIn) is { } pass)
            {
                // (Made, missed or blocked, he goes up for it with both hands.)
                lob = true; _all[at] = _all[at] with { Act = Act.Dunk, Style = DunkStyle.TwoHand, Hangs = 0, Lobbed = pass.End, From = pass.End - PixelRim.Leaves, To = s.T0 + PixelRim.Lands + 0.05, Leap = PixelRim.Leap, Shot = ShotKind.Plain };
                int by = _all.FindIndex(b => b.Act == Act.Pass && b.Slot == pass.Slot && b.At == pass.At); _all[by] = _all[by] with { Pass = PassKind.Lob, Off = default, Faces = default, With = s.Holder };
                // (One that comes back to him off the rim he gets as he comes down.)
                for (int r = 0; r < _all.Count; r++) if (_all[r] is { Act: Act.Rebound } own && own.Slot == s.Holder && own.At > s.T0 && own.From < _all[at].To) _all[r] = own with { From = Math.Min(own.At, _all[at].To), Leap = 0 };
            }
            if (!e.Blocked) continue;
            int k = _all.FindIndex(b => b.Act == Act.Block && b.At > s.T0 && b.At <= s.T1 + 0.01); if (k < 0 || _all[k].Slot < 0) continue;
            PixelBeats.Beat? up = null; foreach (var b in _all) if (b.Act == Act.Contest && b.Slot == _all[k].Slot && b.With == s.Holder && b.End == s.T0) up = b;
            _all[k] = PixelRim.Of(Script, _all[k], s, e, up, lob); _blocks.Add(_all[k]);
        }
    }
    private readonly List<Beat> _blocks = new();
    /// <summary>Visual run V26: the block whose ball is on its way at <paramref name="t"/>, from the shot to where it drops.</summary>
    public Beat? Blocked(double t) { foreach (var b in _blocks) if (t > b.Gathers && t < b.At + PixelRim.Drops) return b; return null; }
    /// <summary>Visual run V26: he has caught a lob in the air and it isn't down yet.</summary>
    public Beat? Lob(int slot, double t) => Of(slot, t) is { Act: Act.Dunk, Lobbed: > 0 } b ? b : null;

    /// <summary>Visual run V25: the steps before each shot. What he shoots with begins where the step ends.</summary>
    private void Steps()
    {
        for (int i = _all.Count - 1; i >= 0; i--)
        {
            var b = _all[i]; if (b.Act is not (Act.Shoot or Act.Layup or Act.Dunk) || b.Floor) continue;
            if (b.Shot == ShotKind.UpUnder)
            {
                // (Not before he is down with a rebound. With no time left for it, it is a layup like any other.)
                double from = PixelShots.Shows(Script, b.Slot, b.At); foreach (var x in _all) if (x.Slot == b.Slot && x.Act is Act.Rebound or Act.Scoop && x.At < b.At) from = Math.Max(from, x.To);
                _all[i] = b = b.At - from < PixelShots.Shortest - 1e-9 ? b with { Shot = ShotKind.Plain } : b with { From = from, Gathers = from }; Trim(b.Slot, b.From, b.At);
            }
            if (Script.Ball.FirstOrDefault(s => s.Mode == BallMode.Shot && s.Holder == b.Slot && s.T0 == b.At) is not { } s || ShotOf(Script, s) is not { } e || PixelSteps.Of(Script, b, e) is not { } step) continue;
            _all[i] = b with { From = Math.Max(b.From, step.To) }; _all.Add(step); _steps.Add(step); Trim(b.Slot, step.From, b.At);
        }
        // (He has the ball back on its own side of him before he starts.)
        void Trim(int slot, double from, double at) { for (int k = 0; k < _all.Count; k++) if (_all[k] is { Act: Act.Post } p && p.Slot == slot && p.From < at && p.To > from) _all[k] = p with { To = Math.Max(p.From, from) }; }
    }
    private readonly List<Beat> _steps = new();
    /// <summary>Visual run V25: the jump shot he is bringing the ball up for: the one he is taking, or the one at the end of the hop he is in.</summary>
    public Beat? Rising(int slot, double t)
    {
        var now = Of(slot, t); if (now is not { Act: Act.Hop } hop) return now is { Act: Act.Shoot } ? now : null;
        foreach (var b in _all) if (b.Slot == slot && b.Act == Act.Shoot && b.At > hop.End && b.At < hop.End + 0.6) return b; return null;
    }
    /// <summary>Visual run V25: the euro step he is in at <paramref name="t"/>, until the ball is gone.</summary>
    public Beat? Euro(int slot, double t) { foreach (var b in _steps) if (b.Slot == slot && b.Act == Act.Euro && t > b.At - PixelSteps.First && t < b.At) return b; return null; }

    /// <summary>Visual run V27: he is going down, on the floor or getting up.</summary>
    public Beat? Low(int slot, double t) => Of(slot, t) is { Act: Act.Fall or Act.Dive } b ? b : null;
    /// <summary>Visual run V27: he was in a box-out until just now, and doesn't take up another stance after it.</summary>
    public bool Boxed(int slot, double t) { foreach (var b in _all) if (b.Act is Act.Box or Act.Crash && b.Slot == slot && t > b.To && t < b.To + 0.5) return true; return false; }
    /// <summary>Visual run V27: the dive for the ball that is loose at <paramref name="t"/>.</summary>
    public Beat? DivesFor(double t) { foreach (var b in _all) if (b.Act == Act.Dive && t < b.At && t > b.At - 0.5) return b; return null; }

    /// <summary>The pass in the air at <paramref name="t"/>, when nobody has the ball. (Its release is known to a fiftieth of a second.)</summary>
    public Beat? Flying(double t) { foreach (var b in _all) if (b.Act == Act.Pass && t > b.At - 0.03 && t < b.End) return b; return null; }

    /// <summary>Visual run V19: one more thing a man does, known only with the night or the score in hand; it takes the place of arms in the air for the same basket.</summary>
    public void Add(Beat b) { _all.RemoveAll(x => x.Act == Act.Cheer && x.Slot == b.Slot && x.At == b.At); _all.Add(b); }

    /// <summary>Visual run V11: the trip's throw-in from over a man's head, if it has one.</summary>
    public Beat? ThrowIn { get; private set; }
    private readonly (int Slot, double From, double To)? _caller; private readonly List<(int Slot, double From, double To, int At)> _pointers;
    /// <summary>Visual run V11: he has a hand up for the play just called.</summary>
    public bool Calls(int slot, double t) => _caller is { } c && c.Slot == slot && t >= c.From && t < c.To;
    /// <summary>Visual run V11: the man he points at as they switch, or −1.</summary>
    public int PointsAt(int slot, double t) { foreach (var p in _pointers) if (p.Slot == slot && t >= p.From && t < p.To) return p.At; return -1; }

    /// <summary>The engine's shot a flight of the ball belongs to.</summary>
    public static PlayEvent? ShotOf(Choreography c, BallSegment s)
    {
        foreach (var (t, e) in c.Moments) if (e.Kind == PlayKind.Shot && t >= s.T0 - 0.01) return e;
        return null;
    }

    /// <summary>What a man is doing at <paramref name="t"/>: the act that comes first in this order when two overlap (a shot, a block, a rebound, a pass, the rest).</summary>
    public Beat? Of(int slot, double t)
    {
        Beat? best = null; int rank = 99;
        foreach (var b in _all)
        {
            if (b.Slot != slot || t < b.From || t > b.To) continue;
            int r = b.Act switch { Act.Fall or Act.Dive => -2, Act.Euro or Act.Hop => -1, Act.Shoot or Act.Dunk or Act.Layup => 0, Act.Block => 1, Act.Reach => 2, Act.Rebound => 3, Act.Contest => 4, Act.Inbound => 5, Act.Pass => 6, Act.Scoop => 7, Act.Catch => 8, Act.Cheer => 9, Act.Post or Act.Call or Act.Chin or Act.Box or Act.Crash => 10, _ => 11 };
            if (r < rank) (best, rank) = (b, r);
        }
        return best;
    }

    /// <summary>How high a man is off the floor in his act (art pixels): up before the moment it turns on, down after.</summary>
    public static double Air(Beat b, double t)
    {
        if (b.Leap <= 0) return 0;
        if (b.Act == Act.Block && b.Block != BlockKind.None) return PixelRim.Air(b, t);
        var (up, down) = b.Act switch
        {
            Act.Dunk when b.Lobbed > 0 => (b.From, b.At + PixelRim.Lands),
            Act.Dunk => (b.At - PixelDunk.Jump(b.Style), b.End + 0.3),
            Act.Layup => (b.At - 0.2, b.At + 0.4),
            Act.Shoot => (b.At - 0.24, b.At + 0.3),
            Act.Hop => (b.At, b.End),
            _ => (b.At - 0.26, b.At + 0.26),
        };
        // (Hanging, he stays where he was as the ball went through, and drops from there.)
        if (b.Hangs > 0 && t > b.End) t = Math.Max(b.End, t - b.Hangs);
        double u = (t - up) / (down - up);
        if (u is <= 0 or >= 1) return 0;
        double h = Math.Sin(Math.PI * u);
        return b.Leap * (b.Act == Act.Dunk ? Math.Pow(h, 0.7) : h);
    }

    private readonly List<double> _boxOuts = new(); private readonly List<(double T, int By)> _line = new();
    /// <summary>Visual run V3: a shot is up (the ball is still nobody's if the frame has no holder): the men inside hold their ground with their arms out.</summary>
    public bool Boxing(double t) { foreach (double b in _boxOuts) if (t >= b - 0.1 && t < b + 1.6) return true; return false; }
    /// <summary>A free throw is about to be taken, and not by him.</summary>
    public bool AtTheLine(int slot, double t) { foreach (var (s, by) in _line) if (by != slot && t > s - 2.5 && t < s + 0.15) return true; return false; }
    /// <summary>Visual run V8: who is at the line about now, from a couple of seconds before a free throw until it is down; −1: nobody.</summary>
    public int Shooter(double t) { foreach (var (s, by) in _line) if (t > s - 2.2 && t < s + 1) return by; return -1; }
    /// <summary>The clock is stopped.</summary>
    public bool Dead(double t) => Script.ClockAt(t - 0.2) - Script.ClockAt(t + 0.2) < 1e-6 && t < Script.Length - 0.3;

    /// <summary>Visual run V2: play has stopped and the sides are in their huddles, which is when the cheerleaders are up.</summary>
    public bool Stops(double t) { foreach (var a in Script.Actions) if (a.Tag == "huddle" && t >= a.T) return true; return false; }

    /// <summary>Visual run V8: the same, but only until the ball is in play again (the trip after a timeout is in the same script).</summary>
    public bool Huddled(double t) => Script.HuddleAt is { } h && Stops(t) && t < (Script.InboundCaught is { } c && c > h ? c : h + PossessionChoreographer.HuddleHold);
    /// <summary>When the period in this trip was really over: the horn, or the last shot or free throw that came down after it. Null: no horn in it.</summary>
    public double? Decided { get { if (Script.HornAt is not { } at) return null; foreach (var (t, e) in Script.Moments) if (e.Kind is PlayKind.Shot or PlayKind.FreeThrow) at = Math.Max(at, t); return at; } }

    /// <summary>He has the ball on the bounce about now.</summary>
    public bool Dribbles(int slot, double t)
    {
        if (Script.Drawn is not { } d) return false;
        foreach (var b in d.Bounces) if (b.Holder == slot && Math.Abs(b.T - t) < 0.32) return true;
        return false;
    }
}
