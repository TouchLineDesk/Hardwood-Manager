using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V21: at a tournament every third page of the board is the flags of all its nations, side by side.</summary>
public sealed partial class PixelSideline
{
    public const int NationsEvery = 3;
    /// <summary>The nations whose flags the last page painted showed; empty: it was another page (tests read it).</summary>
    public IReadOnlyList<string> NationsUp { get; private set; } = Array.Empty<string>();
    private bool HasNations => _h.Night is { Nation: true, Nations.Count: > 0 };
    /// <summary>Which of the board's own pages it is, with the flags' left out.</summary>
    private int Own(int page) => HasNations ? page - (page + 1) / NationsEvery : page;

    private bool PaintNations(int page)
    {
        NationsUp = Array.Empty<string>(); if (!HasNations || page % NationsEvery != 1) return false; var c = _board; NationsUp = _h.Night!.Nations.Take(c.W / PixelHost.SmallStep).ToList(); Array.Fill(BoardSays, "");
        c.Rect(0, 0, c.W, BoardDeep, BoardDark); int x = (c.W - NationsUp.Count * PixelHost.SmallStep + PixelHost.SmallStep - PixelHost.SmallW) / 2;
        foreach (string code in NationsUp) { var (p, q) = Core.International.NationColours.Of(code); c.Blit(PixelNation.Cloth(code, Hex(p), Hex(q), PixelHost.SmallW, PixelHost.SmallH), x, 2); x += PixelHost.SmallStep; }
        return true;
    }
}
