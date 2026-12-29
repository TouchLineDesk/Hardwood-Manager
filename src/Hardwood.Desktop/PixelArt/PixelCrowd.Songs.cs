namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V20 (`claude/danny-pixel-100-ideas-dec28.md`, 78): the standing end of a European hall. It sings at the start, at every timeout, in the last minute of a close game and for a while now and then, all of it to the drums' beat.</summary>
public sealed partial class PixelCrowd
{
    /// <summary>In ordinary play a song every so often, and how long it is (the watcher's seconds); the drums' beats in one of them.</summary>
    public const double SongEvery = 30, SongFor = 9, Beats = 1.9;
    private double _song;
    /// <summary>How far the end has joined in, 0 to 1.</summary>
    public double Song => _song;
    /// <summary>Those singing in the last frame (tests read it).</summary>
    public int Singers { get; private set; }

    private static bool Singer(PixelFan f) => f.Home && f.Standing && f.Dir > 0 && f.From == Seat.Side;
    public static bool OnBeat(double clock) => clock * Beats % 1 < 0.45;
    private void Sing(double clock, bool stopped, bool over, double took) { if (_n is { Ultras: true }) Step(ref _song, !over && (stopped || _close || clock % SongEvery < SongFor), took, 0.8); }
}
