using Avalonia;
using Avalonia.Media;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 376: draws the crest of a club with no logo file (<see cref="ClubIdentity"/>): a badge in its colours, its emblem,
/// and its letters from 44 px up. Used by <see cref="TeamLogo"/> and the match floor.</summary>
public static class ClubCrest
{
    /// <summary>From this size the crest carries the club's letters.</summary>
    public const double LettersFrom = 44;

    // Geometries aren't kept: they belong to the thread that made them (as JerseyMark's pens do).
    public static void Draw(DrawingContext ctx, Team team, Rect box, bool letters = true)
    {
        double size = Math.Min(box.Width, box.Height);
        if (size < 4) return;
        double s = size / 100;
        string primary = team.PrimaryColor, second = team.SecondaryColor;
        var (ink, accent) = ClubIdentity.Inks(primary, second);
        IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
        bool words = letters && size >= LettersFrom && team.Abbreviation.Length > 0;
        using (ctx.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(box.Center.X - size / 2, box.Center.Y - size / 2)))
        {
            var frame = Geometry.Parse(ClubIdentity.Frame(team));
            // A light outer edge keeps a dark badge off the game's dark pages; the second colour is the rim inside it.
            string rim = Math.Abs(ClubIdentity.Luma(primary) - ClubIdentity.Luma(second)) < 0.15 ? ink : second;
            ctx.DrawGeometry(B(ClubIdentity.Luma(rim) > 0.4 ? rim : "#E9ECF1"), null, frame);
            using (ctx.PushTransform(About(0.93))) ctx.DrawGeometry(B(rim), null, frame);
            using (ctx.PushTransform(About(0.86)))
            {
                ctx.DrawGeometry(B(primary), null, frame);
                if (ClubIdentity.Field(team) is { Length: > 0 } field)
                    using (ctx.PushGeometryClip(frame))
                        ctx.DrawGeometry(B(ClubIdentity.Mix(primary, ClubIdentity.Luma(primary) > 0.5 ? "#000000" : "#FFFFFF", 0.1)), null, Geometry.Parse(field));
            }
            double k = words ? 0.42 : 0.58;
            using (ctx.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(50 - 50 * k, (words ? 36 : 48) - 50 * k)))
                foreach (var p in ClubIdentity.Parts(ClubIdentity.ArtOf(team)))
                {
                    var brush = B(p.Ink switch { MarkInk.Accent => accent, MarkInk.Body => primary, _ => ink });
                    var g = Geometry.Parse(p.Path);
                    if (p.Width > 0) ctx.DrawGeometry(null, new Pen(brush, p.Width, lineJoin: PenLineJoin.Round), g); else ctx.DrawGeometry(brush, null, g);
                }
            if (!words) return;
            var face = new Typeface("Inter", FontStyle.Normal, FontWeight.ExtraBold);
            FormattedText T(double fs) => new(team.Abbreviation, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, fs, B(ink));
            var t = T(19);
            if (t.Width > 42) t = T(19 * 42 / t.Width);
            ctx.DrawText(t, new Point(50 - t.Width / 2, 72 - t.Height / 2));
        }
    }

    private static Matrix About(double k) => Matrix.CreateScale(k, k) * Matrix.CreateTranslation(50 - 50 * k, 50 - 50 * k);
}
