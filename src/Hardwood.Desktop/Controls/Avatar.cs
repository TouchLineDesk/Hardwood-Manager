using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.Controls;

/// <summary>A player's portrait: his card's picture when one is drawn (see <see cref="Portraits"/>), else the pixel man (<see cref="PixelFace"/>), the same as in the match.</summary>
public sealed class Avatar : Control
{
    public static readonly StyledProperty<Player?> PlayerProperty = AvaloniaProperty.Register<Avatar, Player?>(nameof(Player));
    public static readonly StyledProperty<Team?> TeamProperty = AvaloniaProperty.Register<Avatar, Team?>(nameof(Team));

    public Player? Player { get => GetValue(PlayerProperty); set => SetValue(PlayerProperty, value); }
    public Team? Team { get => GetValue(TeamProperty); set => SetValue(TeamProperty, value); }
    /// <summary>Danny, Dec 3: draw the badge-free art (the collector card, whose own badge shows CA / PA).</summary>
    public bool ArtOnly { get; set; }

    static Avatar()
    {
        AffectsRender<Avatar>(PlayerProperty, TeamProperty);
        WidthProperty.OverrideDefaultValue<Avatar>(64);
        HeightProperty.OverrideDefaultValue<Avatar>(64);
    }

    /// <summary>The smallest slot that shows the whole 2:3 card with its name plate (#1036); smaller slots show the head.</summary>
    public const double WholeCardMinHeight = 96;

    /// <summary>
    /// Where a portrait image goes in a slot. A tall card (v3, 2:3) is drawn whole, fitted and centred, when the slot is at least
    /// <see cref="WholeCardMinHeight"/> high and tall itself (height at least 1.3x the width); otherwise its head square
    /// (the face, shoulders and POT badge, no plate) fills a centred square. An old square card fills the square as before.
    /// </summary>
    public static (Rect src, Rect dst, bool whole) PortraitRects(Size image, Size slot)
    {
        double s = Math.Min(slot.Width, slot.Height);
        var square = new Rect((slot.Width - s) / 2, (slot.Height - s) / 2, s, s);
        bool tallCard = image.Width > 0 && image.Height >= image.Width * 1.3;
        if (!tallCard) return (new Rect(image), square, false);
        if (slot.Height >= WholeCardMinHeight && slot.Height >= slot.Width * 1.3)
        {
            double k = Math.Min(slot.Width / image.Width, slot.Height / image.Height);
            double w = image.Width * k, h = image.Height * k;
            return (new Rect(image), new Rect((slot.Width - w) / 2, (slot.Height - h) / 2, w, h), true);
        }
        double u = image.Width / Portraits.CardUnits.Width;
        var hs = Portraits.HeadSquare;
        return (new Rect(hs.X * u, hs.Y * u, hs.Width * u, hs.Height * u), square, false);
    }

    // Redraw when the game finishes drawing new portraits.
    private void OnPortraitsChanged() => InvalidateVisual();
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Portraits.Changed += OnPortraitsChanged;
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Portraits.Changed -= OnPortraitsChanged;
        base.OnDetachedFromVisualTree(e);
    }

    public override void Render(DrawingContext ctx)
    {
        var p = Player;
        if (p == null) return;
        double s = Math.Min(Bounds.Width, Bounds.Height);
        if (s < 8) return;
        int id = p.Id;

        // A rendered portrait (player card) wins over the procedural face.
        if ((ArtOnly ? Portraits.GetArt(id) : Portraits.Get(id)) is { } portrait)
        {
            var (src, dst, whole) = PortraitRects(portrait.Size, Bounds.Size);
            if (whole) ctx.DrawImage(portrait, src, dst); // the card's own angled outline, transparent corners
            else
                using (ctx.PushClip(new RoundedRect(dst, dst.Width * 0.08)))
                    ctx.DrawImage(portrait, src, dst);
            return;
        }

        // The pixel man (visual run V4). Visual run V11 (H935): with real faces chosen too, for whoever has none: he is the same man on every page, which the old drawn cartoon wasn't.
        PixelFace.Draw(ctx, p, Team, Bounds.Size, ground: !ArtOnly);
    }
}
