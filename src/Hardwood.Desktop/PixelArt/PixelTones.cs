using System.Collections.Concurrent;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Desktop.Portraits;
using SkiaSharp;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V1: a player's skin tone, read from the picture of him the player already has on his own PC: the real photo in his graphics pack, or the face his career gave him. Only the tone is taken, never a
/// likeness, and nothing is stored. A man with neither is drawn in his appearance group's tones, which for a real player is a guess from his nationality. Pictures are read in the background; until one is, the answer is null.
/// </summary>
public static class PixelTones
{
    private static readonly ConcurrentDictionary<string, int?> Read = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, bool> Asked = new(StringComparer.OrdinalIgnoreCase);
    private static int _version, _reading;
    /// <summary>Goes up when every tone asked for has been read (once for a whole team, not once a man), and <see cref="Changed"/> says so, from a background thread.</summary>
    public static int Version => Volatile.Read(ref _version);
    public static event Action? Changed;

    /// <summary>The picture his tone comes from, and whether it is a photo; null when there is none.</summary>
    public static (string File, bool Photo)? Source(Player p)
    {
        if (Graphics.GraphicsPackService.PhotoFor(p) is { } photo) return (photo, true);
        if (p.FaceFile is { } face && AppSettings.Current.FaceFolder is { Length: > 0 } root && Path.Combine(root, face.Replace('/', Path.DirectorySeparatorChar)) is var file && File.Exists(file)) return (file, false);
        return null;
    }

    public static int? For(Player p)
    {
        if (Source(p) is not { } s) return null;
        if (Read.TryGetValue(s.File, out var tone)) return tone;
        if (Asked.TryAdd(s.File, true))
        {
            Interlocked.Increment(ref _reading);
            Task.Run(() =>
            {
                Read[s.File] = FromFile(s.File, s.Photo);
                if (Interlocked.Decrement(ref _reading) == 0) { Interlocked.Increment(ref _version); Changed?.Invoke(); }
            });
        }
        return null;
    }

    /// <summary>Visual run V4: the same tone, read now if it hasn't been (the cards are drawn in the background already), so a man's card and the match agree.</summary>
    public static int? ReadNow(string file, bool photo)
    {
        if (Read.TryGetValue(file, out var tone)) return tone;
        return Read[file] = File.Exists(file) ? FromFile(file, photo) : null;
    }

    public static int? FromFile(string file, bool photo)
    {
        try
        {
            using var b = SKBitmap.Decode(file);
            if (b == null) return null;
            if (!photo) { var c = CardRenderer.SkinTone(b); return PlayerLook.ToneNear(c.Red, c.Green, c.Blue); }
            return FromPhoto(b) is { } p ? PlayerLook.ToneNear(p.Red, p.Green, p.Blue) : null;
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("PixelTones", e); return null; }
    }

    /// <summary>A head-and-shoulders photo: the middle tone of the skin-coloured pixels in the middle of the face; null when there are too few to say.</summary>
    public static SKColor? FromPhoto(SKBitmap b)
    {
        // The face sits in the upper half of the cut-out, in the middle.
        int top = -1; for (int y = 0; y < b.Height && top < 0; y++) for (int x = b.Width * 2 / 5; x < b.Width * 3 / 5; x++) if (b.GetPixel(x, y).Alpha > 200) { top = y; break; }
        if (top < 0) return null;
        int high = b.Height - top; var px = new List<SKColor>();
        for (int y = top + high / 5; y < top + high / 2; y++) for (int x = b.Width * 21 / 50; x < b.Width * 29 / 50; x++)
        {
            var c = b.GetPixel(x, y);
            if (c.Alpha > 200 && c.Red > c.Green && c.Green >= c.Blue && c.Red - c.Blue is > 12 and < 140 && c.Red > 45) px.Add(c);
        }
        if (px.Count < 24) return null;
        px.Sort((p, q) => (p.Red + p.Green + p.Blue).CompareTo(q.Red + q.Green + q.Blue));
        return px[(int)(px.Count * 0.6)];   // a little above the middle: shadows and stubble are darker than his skin
    }
}
