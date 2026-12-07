using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 361: two parts side by side (the first <see cref="Ratio"/> times as wide as the second), one under the other when the
/// panel is narrower than <see cref="StackBelow"/>. A hidden part leaves the room to the other.</summary>
public sealed class SplitPanel : Panel
{
    public static readonly StyledProperty<double> RatioProperty = AvaloniaProperty.Register<SplitPanel, double>(nameof(Ratio), 2);
    public static readonly StyledProperty<double> StackBelowProperty = AvaloniaProperty.Register<SplitPanel, double>(nameof(StackBelow), 820);
    public static readonly StyledProperty<double> GapProperty = AvaloniaProperty.Register<SplitPanel, double>(nameof(Gap), 12);
    public double Ratio { get => GetValue(RatioProperty); set => SetValue(RatioProperty, value); }
    public double StackBelow { get => GetValue(StackBelowProperty); set => SetValue(StackBelowProperty, value); }
    public double Gap { get => GetValue(GapProperty); set => SetValue(GapProperty, value); }
    static SplitPanel() => AffectsMeasure<SplitPanel>(RatioProperty, StackBelowProperty, GapProperty);

    private List<(Control C, Rect R)> Places(double width, Func<Control, double, double> height)
    {
        var shown = Children.Where(c => c.IsVisible).ToList();
        var list = new List<(Control, Rect)>();
        if (shown.Count == 2 && width >= StackBelow)
        {
            double second = Math.Floor((width - Gap) / (Ratio + 1)), first = width - Gap - second;
            list.Add((shown[0], new Rect(0, 0, first, height(shown[0], first))));
            list.Add((shown[1], new Rect(first + Gap, 0, second, height(shown[1], second))));
            return list;
        }
        double y = 0;
        foreach (var c in shown) { double h = height(c, width); list.Add((c, new Rect(0, y, width, h))); y += h + Gap; }
        return list;
    }

    protected override Size MeasureOverride(Size available)
    {
        double width = double.IsInfinity(available.Width) ? StackBelow : available.Width;
        var places = Places(width, (c, w) => { c.Measure(new Size(w, double.PositiveInfinity)); return c.DesiredSize.Height; });
        return new Size(width, places.Count == 0 ? 0 : places.Max(p => p.R.Bottom));
    }

    protected override Size ArrangeOverride(Size final)
    {
        foreach (var (c, r) in Places(final.Width, (c, _) => c.DesiredSize.Height)) c.Arrange(r);
        return final;
    }
}
