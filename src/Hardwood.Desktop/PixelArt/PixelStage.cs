using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V10 (PV8): who is on the floor for a big moment, where each of them is at any second of it, and where the lights are. Everything follows from the program's own clock, so a show skipped forward or drawn at any frame rate
/// is the same show. These are the picture's own walks, before the tip and after the last horn, when the game has nobody anywhere. Places are feet on the court.
/// </summary>
public sealed class PixelStage
{
    /// <summary>What a man carries: a framed shirt and flowers.</summary>
    public enum Prop { None, Frame }

    /// <summary>Somebody on the floor.</summary>
    public sealed class Actor
    {
        public required PixelMan Art { get; init; }
        public Player? Who { get; init; }
        public int Slot { get; init; } = -1;
        public bool Home { get; init; }
        public PixelGait Gait { get; } = new();
        /// <summary>He is in the picture from the one until the other.</summary>
        public double Comes { get; set; } = double.MinValue; public double Goes { get; set; } = double.MaxValue;
        /// <summary>While somebody else stands for him (a senior with his frame).</summary>
        public List<(double From, double To)> Gone { get; } = new();
        public Prop Holds { get; init; }
        /// <summary>Visual run V21: how far over the floor he stands at a time (art pixels), on a step; and the medal round his neck, from when.</summary>
        public Func<double, double>? Up { get; set; } public (double From, uint Metal, uint Ribbon)? Medal { get; set; }
        /// <summary>Which way he looks when he stands still, from when; towards the camera before the first.</summary>
        public List<(double T, double X, double Y)> Looks { get; } = new();
        public List<(double From, double To, Act Act, double Hop)> Does { get; } = new();
        private readonly List<(double T0, double T1, Spot A, Spot B)> _legs = new(); private readonly Dictionary<double, bool> _even = new(); private readonly Spot _start;
        public Actor(Spot start) => _start = start;

        /// <summary>He sets off at a time for a spot, at a speed (feet a second on the way), and is there at the time returned. A leg begins where the last one ends.</summary>
        public double Go(double at, Spot to, double speed = 13)
        {
            var from = _legs.Count == 0 ? _start : _legs[^1].B; if (_legs.Count > 0) at = Math.Max(at, _legs[^1].T1);
            double d = from.DistanceTo(to), end = at + (d < 0.05 ? 0 : Math.Max(0.45, d / speed * 1.25)); if (end > at) _legs.Add((at, end, from, to)); return end;
        }
        /// <summary>Visual run V19: at one steady pace from the one time to the other, in step with everybody who does the same.</summary>
        public void Walk(double from, double to, Spot there) { _even[from] = true; _legs.Add((from, to, _legs.Count == 0 ? _start : _legs[^1].B, there)); }
        /// <summary>Visual run V22: at a run by way of each of these places in turn, slowing only for the last. The time he is there is returned.</summary>
        public double Run(double at, double speed, params Spot[] by)
        {
            for (int i = 0; i < by.Length; i++) { var from = _legs.Count == 0 ? _start : _legs[^1].B; bool last = i == by.Length - 1; double end = at + Math.Max(0.05, from.DistanceTo(by[i]) / speed * (last ? 2 : 1)); _even[at] = !last; _legs.Add((at, end, from, by[i])); at = end; }
            return at;
        }
        /// <summary>He sets off so as to be there by a time (sooner if he is near), never above <paramref name="top"/> feet a second.</summary>
        public void GoBy(double at, double by, Spot to, double top = 17) { var from = _legs.Count == 0 ? _start : _legs[^1].B; double need = Math.Max(0.45, from.DistanceTo(to) / top * 1.5), t0 = Math.Max(at, _legs.Count > 0 ? _legs[^1].T1 : at); _legs.Add((t0, Math.Max(t0 + 0.1, Math.Min(by, t0 + Math.Max(need, (by - t0) * 0.8))), from, to)); }

        public Spot Place(double t)
        {
            var at = _start;
            foreach (var (t0, t1, a, b) in _legs) { if (t < t0) return at; double u = Math.Clamp((t - t0) / (t1 - t0), 0, 1), k = !_even.TryGetValue(t0, out bool all) ? u * u * (3 - 2 * u) : all ? u : u * (2 - u); at = new(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k); if (t < t1) return at; }
            return at;
        }
        public (double X, double Y) Speed(double t) { var (a, b) = (Place(t - 0.03), Place(t + 0.03)); return ((b.X - a.X) / 0.06, (b.Y - a.Y) / 0.06); }
        public bool There(double t) => _legs.Count == 0 || t >= _legs[^1].T1;
        /// <summary>Visual run V28: nothing takes him anywhere after this.</summary>
        public bool Free(double t) => _legs.Count == 0 || _legs[^1].T0 < t;
        public bool On(double t) => t >= Comes && t < Goes;
    }

    /// <summary>A pool of light: on whom it stays, from when until when, and how wide (art pixels).</summary>
    public readonly record struct Pool(double From, double To, Func<double, Spot> At, double Wide);

    public PixelProgram Program { get; }
    public Player[] Five { get; }
    public List<Actor> Cast { get; } = new();
    public List<Pool> Pools { get; } = new();
    /// <summary>The house lights: how far down they are (0 up, 1 nearly out) at each time, straight lines between.</summary>
    public List<(double T, double Down)> House { get; } = new();
    /// <summary>Who has the trophy, from when, and whether he lifts it.</summary>
    public List<(double From, Actor Who, bool High)> Prize { get; } = new();
    /// <summary>When each side's people are brought to their feet.</summary>
    public List<(double T, bool Home, double Joy)> Cheers { get; } = new();
    /// <summary>Visual run V21: things on the floor among the men, by how far down it they stand (feet).</summary>
    public List<(double Y, Action<PixelCanvas, double> Draw)> Props { get; } = new();
    /// <summary>Visual run V22: when somebody comes out of the tunnel, in order: smoke and light go with him.</summary>
    public List<double> Jets { get; } = new();
    /// <summary>Visual run V28: a man the camera goes with, from when until when.</summary>
    public List<(double From, double To, Actor Who)> Focuses { get; } = new();
    /// <summary>The words across the board.</summary>
    public List<(double From, double To, string Says)> Board { get; } = new();
    /// <summary>Confetti comes down from here on.</summary>
    public double Confetti { get; set; } = double.MaxValue;
    public bool TrophyOut => Prize.Count > 0;

    public PixelStage(PixelProgram p, Player[] five) => (Program, Five) = (p, five);

    public double Down(double t)
    {
        if (House.Count == 0 || t <= House[0].T) return House.Count == 0 ? 0 : House[0].Down;
        for (int i = 1; i < House.Count; i++) if (t < House[i].T) return House[i - 1].Down + (House[i].Down - House[i - 1].Down) * (t - House[i - 1].T) / Math.Max(1e-6, House[i].T - House[i - 1].T);
        return House[^1].Down;
    }
    public double JoyOf(bool home, double t) { double joy = 0; foreach (var c in Cheers) if (c.Home == home && t >= c.T) joy = Math.Max(joy, c.Joy - (t - c.T) * 0.42); return Math.Max(0, joy); }

    public const double FromTunnel = 66;
    /// <summary>Where the camera looks (feet along the court): at the light, or the man on his plate, else the middle.</summary>
    public double Focus(double t)
    {
        // (Visual run V22: while the home five come out, one steady look that has the tunnel at its edge and their places in the middle.)
        if (Jets.Count > 0 && t >= Jets[0] - 1.2 && t < Jets[^1] + 2.2) return FromTunnel;
        foreach (var (from, to, who) in Focuses) if (t >= from && t < to) return Math.Clamp(who.Place(t).X, 24, 70);
        foreach (var p in Pools) if (t >= p.From && t < p.To && p.Wide < 60) return Math.Clamp(p.At(t).X, 24, 70);
        return 47;
    }
}
