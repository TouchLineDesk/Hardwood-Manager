using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V7 (PV5): the two benches. A man who hasn't been on yet sits in his warm-up top, one who has just come off has a towel round his neck; they leap for a dunk of their own and sink in their chairs when
/// the game is getting away; after the last horn a man who was hurt has ice on it. It reads the frame and never touches it.
/// </summary>
public sealed class PixelBench
{
    /// <summary>Points behind from which some of a bench sit slumped, and most of it.</summary>
    public const int Down = 12, FarDown = 20;
    /// <summary>Trips a man keeps his towel for after he has come off: about three minutes of play.</summary>
    public const int TowelFor = 14;
    /// <summary>How long they are up for a dunk (the watcher's seconds).</summary>
    public const double LeapFor = 1.7;

    private readonly PixelArena _arena; private readonly PixelKit _home, _away; private readonly Func<Player, PlayerLook> _look; private readonly Func<Player, int> _number;
    private readonly List<(Player Who, bool Home, PixelFan Seat, PixelMan Up)> _men = new(); private readonly Dictionary<Player, PixelMan> _standing = new();
    private readonly double[] _leapt = { -9, -9 }; private string _key = "";

    public PixelBench(PixelArena arena, PixelKit home, PixelKit away, Func<Player, PlayerLook> look, Func<Player, int> number) => (_arena, _home, _away, _look, _number) = (arena, home, away, look, number);

    /// <summary>What the last frame drew (tests read it).</summary>
    public int Leaping { get; private set; } public int Slumped { get; private set; } public int WarmTops { get; private set; } public int Iced { get; private set; } public int Towels { get; private set; }
    public IEnumerable<Player> Seated => _men.Select(m => m.Who);
    /// <summary>Visual run V10: men out on the floor for a big moment: their chairs are empty.</summary>
    public HashSet<Player> Out { get; } = new();
    /// <summary>One of theirs dunked.</summary>
    public void Leap(bool home, double clock) => _leapt[home ? 0 : 1] = clock;
    /// <summary>Visual run V23: his side has scored again in a run of eight or more without an answer: towels go round for this long (the watcher's seconds).</summary>
    public const double WaveFor = 2.4; private readonly double[] _waved = { -9, -9 }, _until = { -9, -9 }; private readonly List<(PixelMan Up, PixelFan Seat)> _up = new();
    /// <summary>(Already up, they stay up: only the end moves.)</summary>
    public void Wave(bool home, double clock) { int s = home ? 0 : 1; if (clock >= _until[s]) _waved[s] = clock; _until[s] = clock + WaveFor; }
    /// <summary>The other side has scored: down they sit.</summary>
    public void Calm(bool home) => _until[home ? 0 : 1] = -9;
    /// <summary>How many of each side's were up with a towel in the last frame (tests read it).</summary>
    public (int Home, int Away) Towelling { get; private set; } public int Waving => Towelling.Home + Towelling.Away;
    /// <summary>Which seat he sits in, along the picture; the middle of his bench when he has none.</summary>
    public int SeatOf(Player p, bool home) { foreach (var m in _men) if (m.Who == p) return m.Seat.X; return PixelSideline.SeatX(home, 5); }

    public void Draw(PixelCanvas c, ChoreoFrame f, CourtPeople people, IReadOnlySet<Player> been, IReadOnlyDictionary<Player, int> off, double[] joy, bool over, double clock)
    {
        Leaping = Slumped = WarmTops = Iced = Towels = 0; Towelling = default;
        if (f.Script?.Input is { Dressed: { } all, HomeDressed: { } ours } input)
        {
            var going = f.Exits.Select(x => x.Who).ToHashSet();
            string key = $"{over}|{string.Join(",", f.Who.Select(p => p.Id))}|{string.Join(",", going.Select(p => p.Id))}|{been.Count}|{input.Index}";
            if (key != _key)
            {
                _key = key; _men.Clear(); int y = PixelSideline.BenchY;
                foreach (bool home in new[] { false, true })
                {
                    var kit = home ? _home : _away; uint chair = Shade(home ? _arena.House.Paint : _away.Trim);
                    var men = all.Where(p => ours.Contains(p) == home && Array.IndexOf(f.Who, p) < 0 && !going.Contains(p)).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(8).ToList();
                    for (int i = 0; i < men.Count; i++)
                    {
                        var p = men[i]; bool fresh = !been.Contains(p), ice = over && people.Hurt.ContainsKey(p);
                        bool towel = !fresh && !ice && off.TryGetValue(p, out int at) && input.Index - at <= TowelFor;
                        var seat = new PixelFan(PixelSideline.SeatX(home, i + 2), y, _look(p), kit, fresh ? -1 : _number(p), chair, p.Id) { Jacket = fresh ? kit.WarmUp : 0, Gear = ice ? FanGear.Ice : towel ? FanGear.Towel : FanGear.None };
                        if (!_standing.TryGetValue(p, out var up)) _standing[p] = up = new PixelMan(_look(p), kit, _number(p)) { NightShoes = PixelWear.Shoes(_arena.House.Night?.Theme, p.Id, kit) };
                        _men.Add((p, home, seat, up));
                    }
                }
            }
        }
        foreach (var (who, home, seat, up) in _men)
        {
            if (Out.Contains(who)) { PixelFan.Chair(c, seat.X, seat.Y, Shade(home ? _arena.House.Paint : _away.Trim)); continue; }
            int side = home ? 0 : 1, behind = home ? f.AwayScore - f.HomeScore : f.HomeScore - f.AwayScore; double since = clock - _leapt[side] - who.Id % 7 * 0.05;
            if (seat.Jacket != 0) WarmTops++; if (seat.Gear == FanGear.Ice) Iced++; if (seat.Gear == FanGear.Towel) Towels++;
            // Visual run V23: up in front of his chair with a towel going round over his head (drawn after the others, so it is over theirs too).
            if (clock >= _waved[side] + who.Id % 5 * 0.07 && clock < _until[side] && seat.Gear != FanGear.Ice && who.Id % 4 != 1)
            {
                Towelling = home ? (Towelling.Home + 1, Towelling.Away) : (Towelling.Home, Towelling.Away + 1); PixelFan.Chair(c, seat.X, seat.Y, Shade(home ? _arena.House.Paint : _away.Trim)); _up.Add((up, seat)); continue;
            }
            if (since is >= 0 and < LeapFor && seat.Gear != FanGear.Ice && who.Id % 5 != 0)
            {
                // Up out of his chair, arms in the air: two or three jumps, each a little lower.
                Leaping++; PixelFan.Chair(c, seat.X, seat.Y, Shade(home ? _arena.House.Paint : _away.Trim));
                double hop = Math.Abs(Math.Sin(since / LeapFor * Math.PI * 3)) * 7 * (1 - since / LeapFor * 0.6);
                up.Draw(c, seat.X, seat.Y + 2, new Pose(Act.Cheer, 0, hop, 0, 0, 0, 1) { Jacket = seat.Jacket != 0 ? 1 : 0 }, clock, 0.97); continue;
            }
            seat.Slump = behind >= (who.Id % 3 == 0 ? Down : FarDown) && who.Id % 4 != 1; double glad = joy[side] * 0.95;
            if (seat.MoodAt(glad, 0, clock) == FanMood.Slump) Slumped++;
            seat.Draw(c, 0, 0, glad, 0, clock);
        }
        foreach (var (up, seat) in _up) up.Draw(c, seat.X, seat.Y + 2, new Pose(Act.Whirl, 0, 0, 0, 0, 0, 1) { Jacket = seat.Jacket != 0 ? 1 : 0 }, clock, 0.97); _up.Clear();
    }
}
