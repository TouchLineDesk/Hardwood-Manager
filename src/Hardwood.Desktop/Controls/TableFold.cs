using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 383 (H377): a fixed-width table that drops its least-needed columns on a narrow page instead of scrolling sideways.
/// The page sets <see cref="FoldedProperty"/> (inherited) on the table; each header and row <see cref="Grid"/> names its
/// <see cref="WideProperty"/> and <see cref="NarrowProperty"/> column widths. A column of width 0 hides its cells.</summary>
public static class TableFold
{
    public static readonly AttachedProperty<bool> FoldedProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("Folded", typeof(TableFold), false, inherits: true);
    public static readonly AttachedProperty<string?> WideProperty =
        AvaloniaProperty.RegisterAttached<Grid, string?>("Wide", typeof(TableFold));
    public static readonly AttachedProperty<string?> NarrowProperty =
        AvaloniaProperty.RegisterAttached<Grid, string?>("Narrow", typeof(TableFold));

    public static bool GetFolded(Control c) => c.GetValue(FoldedProperty);
    public static void SetFolded(Control c, bool v) => c.SetValue(FoldedProperty, v);
    public static string? GetWide(Grid g) => g.GetValue(WideProperty);
    public static void SetWide(Grid g, string? v) => g.SetValue(WideProperty, v);
    public static string? GetNarrow(Grid g) => g.GetValue(NarrowProperty);
    public static void SetNarrow(Grid g, string? v) => g.SetValue(NarrowProperty, v);

    static TableFold()
    {
        FoldedProperty.Changed.AddClassHandler<Grid>((g, _) => Apply(g));
        WideProperty.Changed.AddClassHandler<Grid>((g, _) => Apply(g));
        NarrowProperty.Changed.AddClassHandler<Grid>((g, _) => Apply(g));
    }

    private static void Apply(Grid g)
    {
        string? spec = GetFolded(g) ? GetNarrow(g) ?? GetWide(g) : GetWide(g);
        if (spec == null) return;
        var cols = new ColumnDefinitions(spec);
        g.ColumnDefinitions = cols;
        foreach (var child in g.Children)
        {
            int i = Grid.GetColumn(child);
            child.IsVisible = i >= cols.Count || !cols[i].Width.IsAbsolute || cols[i].Width.Value > 0;
        }
    }

    /// <summary>The widths a spec adds up to, stars at <paramref name="star"/> each (for a table's minimum width).</summary>
    public static double Sum(string spec, double star = 0) =>
        new ColumnDefinitions(spec).Sum(c => c.Width.IsAbsolute ? c.Width.Value : star);
}
