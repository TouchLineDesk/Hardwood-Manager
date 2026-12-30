using Hardwood.Core.Engine;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V23 (`claude/danny-pixel-100-ideas-dec28.md`, 66): a bench waves its towels when its side scores again in a run: eight points or more without an answer, the commentary's own first call of one.</summary>
public sealed partial class PixelMatch
{
    private string _surged = "";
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
    private void Surge(ChoreoFrame f)
    {
        if (f.Script is not { } s) return; int run = RunAt(f); if (Math.Abs(run) < GameCalls.FirstRun) return;
        foreach (var (t, e) in s.Moments) if (e.Made && e.Home == run > 0 && f.Time >= t && f.Time - t < 0.4 && $"{s.Input.Index}|{t:0.000}" is var key && key != _surged) { _surged = key; _benches.Wave(e.Home, RealClock); }
    }
}
