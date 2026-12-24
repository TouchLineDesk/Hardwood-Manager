using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 531: a page head with its tabs at the right (a three-column <see cref="Grid"/>, the tabs in the last). On a page
/// narrower than <see cref="BelowProperty"/> the tabs take a row of their own under the title, where they can wrap: with six
/// Standings tabs the title was squeezed to "Sta" at 1280 px and 130%.</summary>
public static class TabsFold
{
    public static readonly AttachedProperty<double> BelowProperty = AvaloniaProperty.RegisterAttached<Grid, double>("Below", typeof(TabsFold));
    public static double GetBelow(Grid g) => g.GetValue(BelowProperty);
    public static void SetBelow(Grid g, double v) => g.SetValue(BelowProperty, v);

    static TabsFold()
    {
        BelowProperty.Changed.AddClassHandler<Grid>((g, _) =>
        {
            g.SizeChanged -= OnSize;
            g.SizeChanged += OnSize;
        });
    }

    private static void OnSize(object? sender, SizeChangedEventArgs e)
    {
        if (sender is not Grid g || g.Children.Count == 0 || e.NewSize.Width <= 0) return;
        bool fold = e.NewSize.Width < GetBelow(g);
        if (fold == g.RowDefinitions.Count > 1) return;
        var tabs = g.Children[^1];
        g.RowDefinitions = fold ? new RowDefinitions("Auto,Auto") : new RowDefinitions();
        Grid.SetRow(tabs, fold ? 1 : 0);
        Grid.SetColumn(tabs, fold ? 0 : 2);
        Grid.SetColumnSpan(tabs, fold ? 3 : 1);
        tabs.Margin = fold ? new Thickness(0, 8, 0, 0) : new Thickness(12, 0, 0, 0);
        tabs.HorizontalAlignment = fold ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
    }
}
