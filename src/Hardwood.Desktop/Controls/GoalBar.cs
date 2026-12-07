using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 345 (`danny-program-mockup-dec5`): a goal's progress bar with a white tick at the target (both 0-100).</summary>
public sealed class GoalBar : Control
{
    public static readonly StyledProperty<double> FillProperty = AvaloniaProperty.Register<GoalBar, double>(nameof(Fill));
    public static readonly StyledProperty<double> MarkProperty = AvaloniaProperty.Register<GoalBar, double>(nameof(Mark));
    public static readonly StyledProperty<IBrush?> BarProperty = AvaloniaProperty.Register<GoalBar, IBrush?>(nameof(Bar));
    public double Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public double Mark { get => GetValue(MarkProperty); set => SetValue(MarkProperty, value); }
    public IBrush? Bar { get => GetValue(BarProperty); set => SetValue(BarProperty, value); }
    private static readonly Color Track = Color.Parse("#262C38"), Tick = Color.Parse("#E8EBF0");

    static GoalBar()
    {
        AffectsRender<GoalBar>(FillProperty, MarkProperty, BarProperty);
        HeightProperty.OverrideDefaultValue<GoalBar>(14);
    }

    public override void Render(DrawingContext dc)
    {
        double w = Bounds.Width, mid = Bounds.Height / 2;
        if (w <= 0) return;
        dc.DrawRectangle(new SolidColorBrush(Track), null, new RoundedRect(new Rect(0, mid - 4, w, 8), 4));
        if (Fill > 0) dc.DrawRectangle(Bar ?? Brushes.Green, null, new RoundedRect(new Rect(0, mid - 4, w * Math.Clamp(Fill, 0, 100) / 100, 8), 4));
        if (Mark >= 0) dc.DrawRectangle(new SolidColorBrush(Tick), null, new Rect(Math.Clamp(w * Mark / 100 - 1, 0, w - 2), 0, 2, Bounds.Height));
    }
}
