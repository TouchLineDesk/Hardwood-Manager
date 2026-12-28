using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Hardwood.Core.Jobs;
using Hardwood.Desktop.PixelArt;

namespace Hardwood.Desktop.Controls;

/// <summary>Visual run V7: you, as the pixel match draws you on the sideline, for your Profile page. The one pixel person outside the match and the cards (Danny, Dec 25).</summary>
public sealed class CoachPreview : Control
{
    public static readonly StyledProperty<CoachLook?> LookProperty = AvaloniaProperty.Register<CoachPreview, CoachLook?>(nameof(Look));
    public static readonly StyledProperty<string> ClubProperty = AvaloniaProperty.Register<CoachPreview, string>(nameof(Club), "#2A2E3E");
    public static readonly StyledProperty<string> TrimProperty = AvaloniaProperty.Register<CoachPreview, string>(nameof(Trim), "#F4F1EA");
    public CoachLook? Look { get => GetValue(LookProperty); set => SetValue(LookProperty, value); }
    /// <summary>The club's two colours.</summary>
    public string Club { get => GetValue(ClubProperty); set => SetValue(ClubProperty, value); }
    public string Trim { get => GetValue(TrimProperty); set => SetValue(TrimProperty, value); }
    static CoachPreview() => AffectsRender<CoachPreview>(LookProperty, ClubProperty, TrimProperty);

    /// <summary>The picture's own size: one of its pixels is <see cref="Times"/> of the page's.</summary>
    public const int W = 34, H = 42, Times = 4;
    protected override Size MeasureOverride(Size available) => new(W * Times, H * Times);

    /// <summary>The man, on a strip of floor.</summary>
    public static PixelCanvas Paint(CoachLook look, string club, string trim)
    {
        var c = new PixelCanvas(W, H); uint wall = PixelCanvas.Hex("#1B2030"), wood = PixelCanvas.Hex("#D9A066"), line = PixelCanvas.Hex(club);
        c.Rect(0, 0, W, H, wall); c.Rect(0, H - 10, W, 10, wood); c.Rect(0, H - 10, W, 2, line); for (int x = 3; x < W; x += 9) c.Rect(x, H - 8, 1, 8, PixelCanvas.Shade(wood, 0.9));
        var (person, kit) = PixelSideline.Chosen(look, PixelCanvas.Hex(club), PixelCanvas.Hex(trim));
        for (int j = -1; j <= 1; j++) for (int i = -7; i <= 7; i++) c.Dim(W / 2 + i, H - 4 + j, 0.7);
        new PixelMan(person, kit, -1).Draw(c, W / 2, H - 4, new Pose(Act.Idle, 0, 0, 0, 0, 0, 1), 0);
        return c;
    }

    public override void Render(DrawingContext ctx)
    {
        if (Look is not { } look) return;
        var p = Paint(look.Safe(), Club, Trim); using var b = new WriteableBitmap(new PixelSize(W, H), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Opaque);
        using (var to = b.Lock()) for (int y = 0; y < H; y++) System.Runtime.InteropServices.Marshal.Copy((int[])(object)p.Px, y * W, to.Address + y * to.RowBytes, W);
        using (ctx.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.None })) ctx.DrawImage(b, new Rect(0, 0, W, H), new Rect(0, 0, W * Times, H * Times));
    }
}
