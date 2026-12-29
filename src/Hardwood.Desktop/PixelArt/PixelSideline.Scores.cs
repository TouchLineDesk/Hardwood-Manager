using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V19 (`claude/danny-pixel-100-ideas-dec28.md`, 93): every third page of the board gives the night's other games as they stood when your last period ended.</summary>
public sealed partial class PixelSideline
{
    /// <summary>One page of the board in this many is the scores', and how many games it has room for beside its heading.</summary>
    public const int ScoresEvery = 3, ScoresAPage = Panels - 1;
    public NightScores? Scores { get; set; }
    private int _periodsDone;
    /// <summary>The games on the board in the last page painted; empty: it shows something else (tests read it).</summary>
    public IReadOnlyList<NightScore> ScoresUp { get; private set; } = Array.Empty<NightScore>();

    /// <summary>The scores' own page, if this is one and there is anything to tell; false: the board says what it always does. (It is painted as its turn comes and stands for the ten seconds of it.)</summary>
    private bool PaintScores(int page)
    {
        ScoresUp = Array.Empty<NightScore>(); if (Scores == null || page % ScoresEvery != ScoresEvery - 1) return false;
        var (head, all) = Scores.After(_periodsDone); if (all.Count == 0) return false;
        int turn = page / ScoresEvery, from = all.Count <= ScoresAPage ? 0 : turn * ScoresAPage % all.Count; ScoresUp = Enumerable.Range(0, Math.Min(ScoresAPage, all.Count)).Select(i => all[(from + i) % all.Count]).ToList();
        var c = _board; int wide = c.W / Panels; uint paint = _h.Paint, ink = PixelKit.InkOn(paint); bool big = PixelFont.Width(head, true) <= wide - 8;
        c.Rect(0, 0, c.W, BoardDeep, BoardDark); c.Rect(0, 0, wide, BoardDeep, paint); PixelFont.Draw(c, head, (wide - PixelFont.Width(head, big)) / 2, big ? 3 : 4, ink, big); BoardSays[0] = head;
        for (int p = 1; p < Panels; p++)
        {
            int x = p * wide; c.Rect(x, 0, 1, BoardDeep, PixelHead.Ink); if (p > ScoresUp.Count) { BoardSays[p] = ""; continue; } var s = ScoresUp[p - 1]; BoardSays[p] = $"{s.Away.Abbreviation} {s.AwayPts} {s.Home.Abbreviation} {s.HomePts}";
            // Each side's emblem, its letters and its points: the side in front in white, the other dimmer.
            string W(Hardwood.Core.Model.Team t, int n) => $"{PixelFont.Plain(t.Abbreviation)} {n}"; int length = 2 * (BoardDeep + 5) + PixelFont.Width(W(s.Away, s.AwayPts), true) + PixelFont.Width(W(s.Home, s.HomePts), true) + 8, at = x + Math.Max(2, (wide - length) / 2); foreach (var (t, us, them) in new[] { (s.Away, s.AwayPts, s.HomePts), (s.Home, s.HomePts, s.AwayPts) })
            {
                string says = W(t, us); PixelIcon.Chip(c, t, at, 0, BoardDeep); at += BoardDeep + 5; PixelFont.Draw(c, says, at, 3, us >= them ? PixelHead.White : Behind, true); at += PixelFont.Width(says, true) + 8;
            }
        }
        return true;
    }
    private static readonly uint Behind = Hex("#A9A6B8");
}
