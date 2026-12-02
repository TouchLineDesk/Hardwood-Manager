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

    /// <summary>The largest rectangle of the image's shape that fits inside <paramref name="box"/>, centred in it.</summary>
    public static Avalonia.Rect Fit(Bitmap img, Avalonia.Rect box)
    {
        double w = img.Size.Width, h = img.Size.Height;
        if (w <= 0 || h <= 0) return box;
        double k = Math.Min(box.Width / w, box.Height / h);
        return new Avalonia.Rect(box.Center.X - w * k / 2, box.Center.Y - h * k / 2, w * k, h * k);
    }
}
