using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Hardwood.Core.College;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Run 392 (I1): an invitational's original crest, as in Danny's approved mock-up: a disc in the event's main colour, a ring and
/// the event's line drawing in its trim colour (<see cref="CollegeWorld.CrestPaths"/>, drawn on a 52 × 52 box, symbol at 24 × 24).
/// </summary>
public sealed class InvitationalCrest : Control
{
    public static readonly StyledProperty<InvitationalEvent?> EventProperty = AvaloniaProperty.Register<InvitationalCrest, InvitationalEvent?>(nameof(Event));
    public InvitationalEvent? Event { get => GetValue(EventProperty); set => SetValue(EventProperty, value); }

    static InvitationalCrest() => AffectsRender<InvitationalCrest>(EventProperty);

    private static readonly Dictionary<string, Geometry> Shapes = new();

    public override void Render(DrawingContext ctx)
    {
        if (Event is not { } e) return;
        double size = Math.Min(Bounds.Width, Bounds.Height);
        if (size <= 0) return;
        double k = size / 52.0;
        var main = new SolidColorBrush(Color.Parse(e.Main));
        var trim = Color.Parse(e.Trim);
        var c = new Point(size / 2, size / 2);
        ctx.DrawEllipse(main, null, c, 25 * k, 25 * k);
        ctx.DrawEllipse(null, new Pen(new SolidColorBrush(trim), 1.8 * k), c, 21 * k, 21 * k);
        if (!CollegeWorld.CrestPaths.TryGetValue(e.Symbol, out var data)) return;
        if (!Shapes.TryGetValue(e.Symbol, out var g)) Shapes[e.Symbol] = g = Geometry.Parse(data);
        using (ctx.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(14 * k, 14 * k)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(trim), 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), g);
    }
}
