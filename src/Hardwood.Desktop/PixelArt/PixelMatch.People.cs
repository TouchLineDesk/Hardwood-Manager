using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V7 (PV5): the state each man is in, drawn from what the game knows of him: tired, hurt, hot, the captain, a sub taking off his warm-up top. Poses only: nobody is moved for it.</summary>
public sealed partial class PixelMatch
{
    /// <summary>Energy below which a man at a stoppage has his hands on his hips, and on his knees (the amber of his bar). About one man in four on the floor is under the first and one in ten under the second.</summary>
    public const double TiredBelow = 0.9, WornBelow = Controls.MatchCourt.TiredBelow;
    /// <summary>A sub pulls his top off over these seconds of his trip, by the table; then it flies to his chair.</summary>
    public const double StripFrom = 0.15, StripTo = 0.75, TossFor = 0.4;

    private readonly PixelBench _benches; public PixelBench Benches => _benches;
    private CourtPeople _people = CourtPeople.None; private readonly HashSet<Player> _been = new(); private readonly HashSet<Player> _strips = new(); private readonly HashSet<Player> _tops = new(); private readonly Dictionary<Player, int> _lastOn = new(), _tossTo = new(); private (Player[] Five, int Index)? _trip;
    private (int Slot, double X, double Y, double High)? _slam;
    /// <summary>Visual run V26: the ball in nobody's hands, as it is drawn: a hand goes up at it.</summary>
    private (double X, double Y, double High)? _loose;
    private (bool Out, double X, double Y, double Vx, double Vy, int Slot, bool Home, bool There)[] _help = new (bool, double, double, double, double, int, bool, bool)[2]; private readonly PixelGait[] _helpGait = { new(), new() };

    /// <summary>What the game knows of the men, as this trip began.</summary>
    public CourtPeople People { get => _people; set { if (ReferenceEquals(_people, value)) return; if (!_people.Captains.SetEquals(value.Captains) || _people.Carrying.Count != value.Carrying.Count) _men.Clear(); _people = value; } }
    /// <summary>Field goals each man on the floor has made in a row, this trip's so far included (tests read it).</summary>
    public int[] Rows { get; } = new int[10];

    /// <summary>A new trip: who was on the floor in the last one has been on; a sub who hasn't comes to the table in his top.</summary>
    private void NewTrip(ChoreoFrame f)
    {
        if (_trip is { } last) foreach (var p in last.Five) { _been.Add(p); _lastOn[p] = last.Index; }
        foreach (var p in People.Played) _been.Add(p);
        foreach (var (p, at) in People.LastOn) if (at > _lastOn.GetValueOrDefault(p, -1)) _lastOn[p] = at;   // (visual run V11: a view opened in the middle of a game knows who has just sat down)
        // (A picture with no play in it, before the tip or at your timeout, puts nobody on: a man in it who is only about to come on has his top.)
        bool still = f.Script is not { Input.Events.Count: > 0 }; _trip = still ? null : (f.Who.ToArray(), f.Script!.Input.Index); _strips.Clear(); _tops.Clear();
        if (still && _been.Count > 0) foreach (var p in f.Who) if (!_been.Contains(p)) { _tops.Add(p); _tossTo[p] = _benches.SeatOf(p, Array.IndexOf(f.Who, p) < 5); }   // (his seat, before the bench is drawn without him)
        if (f.Script is { } s) foreach (var a in s.Actions) if (a.Tag == "sub" && a.Slot >= 0 && f.Who[a.Slot] is var on && !_been.Contains(on)) { _strips.Add(on); _tossTo.TryAdd(on, _benches.SeatOf(on, a.Slot < 5)); }
        _help[0].Out = _help[1].Out = false;
    }

    /// <summary>How a man gets his breath back at a stoppage.</summary>
    private static Act Breath(ChoreoFrame f, int i) => (f.Script?.Input.EnergyOf?.Invoke(f.Who[i]) ?? 1) switch { < WornBelow => Act.Rest, < TiredBelow => Act.Hips, _ => Act.Idle };

    /// <summary>The game is over and the picture has got to its last horn (not an earlier period's, when the rest was simulated from there).</summary>
    private bool Over(ChoreoFrame f) => People.Hurt.Count > 0 && Final(f) != null;
    /// <summary>Visual run V8: seconds of play since the game was decided, or null before that: its last horn has gone and whatever was in the air then, or owed from the line, is down.</summary>
    private double? Final(ChoreoFrame f) => People.End is { } end && _beats is { Decided: { } at } && f.Time >= at && f.Script!.Input.Events.Any(e => ReferenceEquals(e, end)) ? f.Time - at : null;

    /// <summary>Where a dunker's hands are, from his feet as he is drawn: on the ball until it is through, on the rim while he hangs, then his own again.</summary>
    private (double X, double Y)? AtTheRim(ChoreoFrame f, int i, PixelBeats.Beat b, (double X, double Y)? held, double air)
    {
        double lean = Lean(f, i, Act.Dunk, air), x = PixelArena.Sx(f.Players[i].X) + lean, y = PixelArena.Sy(f.Players[i].Y);
        if (held is { } h) return (h.X - lean, h.Y);
        if (_slam is { } s && s.Slot == i) return (s.X - x, s.Y - y - s.High + air);
        if (b.Hangs > 0 && f.Time >= b.End && f.Time <= b.End + b.Hangs) return (PixelArena.Sx(i < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft) - (i < 5 ? 6 : -6) - x, PixelArena.Sy(25) - y - PixelArena.Rim + air);
        return null;
    }

    private void Condition(ChoreoFrame f, Man[] men, Pose[] poses)
    {
        bool over = Over(f);
        for (int i = 0; i < 10; i++)
        {
            var who = f.Who[i]; int row = People.Row.GetValueOrDefault(who);
            if (f.Script is { } s) foreach (var (t, e) in s.Moments) if (t <= f.Time && e.Kind == Hardwood.Core.Engine.PlayKind.Shot && e.Actor == who && !People.Counted.Contains(e)) row = CourtPeople.Next(row, e.Made);
            Rows[i] = row;
            // A light that breathes, stronger from six.
            double breath = 0.5 + 0.5 * Math.Sin(RealClock * 5 + i); men[i].Art.Glow = row < CourtPeople.HotFrom ? 0 : Mix(Hex(row >= CourtPeople.HotFrom + 2 ? "#FF4A14" : "#FF7A1E"), Hex("#FFC93A"), breath * (row >= CourtPeople.HotFrom + 2 ? 0.9 : 0.55));
            if (_tops.Contains(who)) poses[i] = poses[i] with { Jacket = 1 };
            if (_strips.Contains(who) && f.Time < StripTo) poses[i] = poses[i] with { Jacket = 1 - Math.Clamp((f.Time - StripFrom) / (StripTo - StripFrom), 0, 0.999) };
            Knock knock = default; bool hurt = over && People.Hurt.TryGetValue(who, out knock) || People.Carrying.TryGetValue(who, out knock);
            if (!hurt || poses[i].Act is not (Act.Idle or Act.Rest or Act.Hips)) continue;
            bool helped = false; int over1 = 0; for (int k = 0; k < 2; k++) if (_help[k] is { Out: true, There: true } h && h.Slot == i) { helped = true; over1 = h.X > Feet[i].X ? 1 : -1; }
            poses[i] = knock == Knock.Arm ? poses[i] with { Act = Act.Nurse } : poses[i] with { Limps = true, Over = helped ? over1 : 0 };
        }
    }

    /// <summary>After the last horn the athletic trainer goes out to a man who was hurt and walks beside him. (He is one of the picture's own people, like the coaches; the ten stay where the frame has them.)</summary>
    private void Helpers(ChoreoFrame f, double dt)
    {
        bool over = Over(f);
        for (int s = 0; s < 2; s++)
        {
            bool home = s == 0; ref var h = ref _help[s]; int slot = -1;
            if (over) for (int i = home ? 0 : 5, k = 0; k < 5; k++) if (People.Hurt.TryGetValue(f.Who[i + k], out var what) && (slot < 0 || what == Knock.Leg)) { slot = i + k; if (what == Knock.Leg) break; }
            _side.TrainerOut[s] = slot >= 0; if (slot < 0) { h.Out = false; continue; }
            if (!h.Out) h = (true, PixelSideline.TrainerSeat(home), PixelSideline.BenchY + 4, 0, 0, slot, home, false);
            // He comes to the side he starts from, a shoulder away.
            double tx = Feet[slot].X + (h.X > Feet[slot].X ? 14 : -14), ty = Feet[slot].Y - 0.5, dx = (tx - h.X) / PixelArena.FootX, dy = (ty - h.Y) / PixelArena.FootY, d = Math.Sqrt(dx * dx + dy * dy), go = Math.Min(d, 17 * dt);
            if (d > 1e-6 && dt > 0) { h.X += dx / d * go * PixelArena.FootX; h.Y += dy / d * go * PixelArena.FootY; h.Vx = dx / d * go / dt; h.Vy = dy / d * go / dt; } else (h.Vx, h.Vy) = (0, 0);
            h.Slot = slot; h.There = d - go < 0.5;
        }
    }
    private void Help(PixelCanvas to, int s, double dt)
    {
        var h = _help[s]; double fx = h.There ? h.X > Feet[h.Slot].X ? -0.3 : 0.3 : Math.Sign(h.Vx), fy = h.There || Math.Abs(h.Vx) < 1 ? 1 : 0; Shadow(to, h.X, h.Y, 6);
        _helpGait[s].Step(h.X, h.Y, h.Vx, h.Vy, 0, 0, fx, fy, 1.4, false, false, dt);
        _side.Trainers[s].Draw(to, h.X, h.Y, new Pose(Act.Idle, 0, 0, 0, 0, fx, fy, Gait: _helpGait[s]) { Over = h.There ? h.X > Feet[h.Slot].X ? -1 : 1 : 0 }, Clock);
    }
    /// <summary>The trainers on the floor in the last frame (tests read it).</summary>
    public int Helping => (_help[0].Out ? 1 : 0) + (_help[1].Out ? 1 : 0);
    public int Stripping => _strips.Count;

    /// <summary>A top on its way back to his chair.</summary>
    private void Tosses(PixelCanvas c, ChoreoFrame f)
    {
        double u = (f.Time - StripTo) / TossFor; if (u is <= 0 or >= 1) return;
        for (int i = 0; i < 10; i++)
        {
            if (!_strips.Contains(f.Who[i])) continue;
            var from = f.Script?.PositionOf(i, StripTo) ?? f.Players[i]; double x0 = PixelArena.Sx(from.X), y0 = PixelArena.Sy(from.Y) - 34, x1 = _tossTo[f.Who[i]], y1 = PixelSideline.BenchY - 12;
            int x = R(x0 + (x1 - x0) * u), y = R(y0 + (y1 - y0) * u - Math.Sin(Math.PI * u) * 12); uint top = (i < 5 ? _home : _away).WarmUp;
            c.Rect(x - 5, y - 3, 11, 7, PixelHead.Ink); c.Rect(x - 4, y - 2, 9, 5, top); c.Rect(x - 4 + (int)(u * 14) % 6, y - 2, 2, 5, Shade(top));
        }
    }
}
