using Avalonia.Media.Imaging;
using Hardwood.Core.Model;
using Hardwood.Desktop.Graphics;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Run 298 (Danny in chat, Dec 2: "the school logo files should be applied to the logos in the arenas. scaled to fit"):
/// the home side's logo from the logo files the player already has: the logo pack chosen in Settings → Graphics, then his
/// graphics pack's college and NBA logos (<see cref="LogoPackService.FileFor"/>, #77, #350). The files stay on his PC;
/// nothing is committed or shipped. With no file for a club, its floor is drawn as before.
/// </summary>
public static class CourtLogos
{
    /// <summary>A club's logo and a key that changes when its file does (for the court's cached layer), or (null, "").</summary>
    public static (Bitmap? Image, string Stamp) For(Team team)
    {
        try
        {
            if (LogoPackService.FileFor(team) is not { } file) return (null, "");
            var img = LogoPackService.BitmapFor(team);
            return img == null ? (null, "") : (img, $"{file}@{File.GetLastWriteTimeUtc(file).Ticks}");
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("CourtLogos.For", e); return (null, ""); }
    }

    /// <summary>Run 298: a competition's logo (a tournament, a conference, a league) from the logo pack, by the first of
    /// the "|"-separated names that has a file (<c>March Madness.png</c>, <c>Big Ten.png</c>, <c>NBA.png</c>), with a key
    /// that changes when the file does; or (null, "").</summary>
    public static (Bitmap? Image, string Stamp) Named(string alternatives) { var (img, stamp, _) = NamedAs(alternatives); return (img, stamp); }

    /// <summary>As <see cref="Named"/>, with the name whose file was found (so a board panel takes the logo only when its
    /// text is that name: "NABL FINALS" keeps its words when only NABL.png exists).</summary>
    public static (Bitmap? Image, string Stamp, string Name) NamedAs(string alternatives)
    {
        try
        {
            if (alternatives.Length == 0) return (null, "", "");
            var pack = LogoPackService.Pack;
            foreach (var name in alternatives.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if ((pack.FindName(name) ?? GraphicsPackService.Rw.FindName(name)) is { } file && LogoPackService.BitmapForFile(file) is { } img)
                    return (img, $"{file}@{File.GetLastWriteTimeUtc(file).Ticks}", name);
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("CourtLogos.Named", e); }
        return (null, "", "");
    }

    /// <summary>Visual run V9: the files themselves, by the same names, best first, for the pixel floor to make small.</summary>
    public static IEnumerable<string> FilesOf(string alternatives)
    {
        foreach (var name in alternatives.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string? file = null;
            try { file = LogoPackService.Pack.FindName(name) ?? GraphicsPackService.Rw.FindName(name); }
            catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("CourtLogos.FilesOf", e); }
            if (file != null) yield return file;
        }
    }

    /// <summary>The largest rectangle of the image's shape that fits inside <paramref name="box"/>, centred in it.</summary>
    public static Avalonia.Rect Fit(Bitmap img, Avalonia.Rect box)
    {
        double w = img.Size.Width, h = img.Size.Height;
        if (w <= 0 || h <= 0) return box;
        double k = Math.Min(box.Width / w, box.Height / h);
        return new Avalonia.Rect(box.Center.X - w * k / 2, box.Center.Y - h * k / 2, w * k, h * k);
    }
}
