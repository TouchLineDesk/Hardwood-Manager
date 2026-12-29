using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V16: a named student section keeps its tradition (<see cref="StudentSection"/>), when the commentary says it does: arms up for the roll call at the tip, bouncing through a timeout, keys held up in the last minute of a safe home win.</summary>
public sealed partial class PixelCrowd
{
    /// <summary>The roll call's length, in the watcher's seconds.</summary>
    public const double RollFor = 7;
    private StudentTradition _keeps; private double _kept;
    /// <summary>Students keeping the tradition in the last frame (tests read it).</summary>
    public int Keeping { get; private set; }

    /// <summary>The students' own end: on their feet behind the basket the visitors shoot at.</summary>
    private static bool Ours(PixelFan f) => f.Home && f.Standing && f.Dir > 0 && !Band(f) && !f.Gone;

    private void Keep(ChoreoFrame f, int index, double clock, int lead, bool stopped, bool over, double took)
    {
        _keeps = _n?.OwnSection?.Tradition ?? StudentTradition.None; if (_keeps == StudentTradition.None) return;
        bool last = f.Script is { Input: { Events.Count: > 0 } i } && i.Events[0].Period >= i.Periods && f.Clock <= StudentSection.KeysClock;
        Step(ref _kept, !over && _keeps switch { StudentTradition.RollCall => index == 0 && clock < RollFor, StudentTradition.Bounce => stopped, _ => last && lead >= StudentSection.KeysLead }, took, 0.5);
    }

    /// <summary>A bunch of keys in a raised hand, catching the light.</summary>
    private static void Jingle(PixelCanvas to, PixelFan fan, double clock)
    {
        bool swing = ((int)(clock * 7) + fan.Lot) % 2 == 0; int x = fan.X + (fan.Lot % 2 == 0 ? 6 : -8) + (swing ? 1 : 0), y = fan.Y - PixelFan.Foot + 1;
        to.Rect(x, y, 3, 3, KeyRing); to.Rect(x + (swing ? 0 : 1), y + 3, 2, 3, KeyRing); if ((fan.Lot + (int)(clock * 5)) % 4 == 0) to.Rect(x + 1, y, 2, 2, 0xFFFFFFFF);
    }
    private static readonly uint KeyRing = Hex("#F2C94C");
}
