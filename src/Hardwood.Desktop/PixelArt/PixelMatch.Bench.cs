using Hardwood.Core.Engine;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V23 (`claude/danny-pixel-100-ideas-dec28.md`, 66): a bench waves its towels when its side scores again in a run: eight points or more without an answer, the commentary's own first call of one.</summary>
public sealed partial class PixelMatch
{
    /// <summary>The points one side has scored without an answer, up to this moment of the picture: + the home side's, − the visitors'.</summary>
    public int RunAt(ChoreoFrame f)
    {
        int run = People.Run; if (f.Script is not { } s) return run;
        foreach (var (t, e) in s.Moments)
        {
            if (t > f.Time || !e.Made || People.Counted.Contains(e)) continue; int pts = e.Kind == PlayKind.FreeThrow ? 1 : e.Kind != PlayKind.Shot ? 0 : e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree ? 3 : 2; if (!e.Home) pts = -pts;
            if (pts != 0) run = Math.Sign(run) == Math.Sign(pts) ? run + pts : pts;
        }
        return run;
    }
    /// <summary>Every basket since the last frame, so none is missed at the fastest speeds; a jump over play looks back a second and a half at most.</summary>
    private void Surge(ChoreoFrame f, double before)
    {
        if (f.Script is not { } s) return; int run = RunAt(f);
        foreach (var (t, e) in s.Moments)
        {
            if (!e.Made || t > f.Time || t <= Math.Max(before, f.Time - 1.6)) continue; _benches.Calm(!e.Home);
            if (Math.Abs(run) >= GameCalls.FirstRun && e.Home == run > 0) _benches.Wave(e.Home, RealClock);
        }
    }
}
