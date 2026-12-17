using Avalonia;
using Avalonia.Controls.Primitives;

namespace Hardwood.Desktop.Controls;

/// <summary>A grid of equal cards that picks its own column count from the width it gets (run 64): as many columns
/// as fit at <see cref="MinItemWidth"/>, at most <see cref="MaxColumns"/>, so cards never squeeze or run off the edge.</summary>
public sealed class CardGrid : UniformGrid
{
    public static readonly StyledProperty<double> MinItemWidthProperty = AvaloniaProperty.Register<CardGrid, double>(nameof(MinItemWidth), 280);
    public static readonly StyledProperty<int> MaxColumnsProperty = AvaloniaProperty.Register<CardGrid, int>(nameof(MaxColumns), 4);

    public double MinItemWidth { get => GetValue(MinItemWidthProperty); set => SetValue(MinItemWidthProperty, value); }
    public int MaxColumns { get => GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }

    /// <summary>H512 (run 388): when set, a row of cards that would leave one card (or a short row) alone at the bottom
    /// steps down to fewer columns that fill the rows evenly: six tiles at five columns become three by two.</summary>
    public static readonly StyledProperty<bool> BalanceProperty = AvaloniaProperty.Register<CardGrid, bool>(nameof(Balance));
    public bool Balance { get => GetValue(BalanceProperty); set => SetValue(BalanceProperty, value); }

    /// <summary>H566 (run 468): when set, the grid never has more columns than visible cards, so a page whose second card is
    /// hidden (Recruiting with no prospect picked) gives the first the whole width instead of half and a blank half.</summary>
    public static readonly StyledProperty<bool> FillWhenFewProperty = AvaloniaProperty.Register<CardGrid, bool>(nameof(FillWhenFew));
    public bool FillWhenFew { get => GetValue(FillWhenFewProperty); set => SetValue(FillWhenFewProperty, value); }

    /// <summary>H512 (run 388): the column count that leaves no short last row, at most <paramref name="cols"/>. All the
    /// cards on one row stay as they are; otherwise the widest count whose last row is full or one short wins.</summary>
    public static int Balanced(int cols, int count)
    {
        if (count <= cols || cols <= 2) return cols;
        for (int c = cols; c >= 2; c--)
        {
            int rem = count % c;
            if (rem == 0 || rem >= c - 1) return c;
        }
        return cols;
    }

    /// <summary>The column count for a width (public for the tests).</summary>
    public static int ColumnsFor(double width, double minItem, int max) =>
        double.IsInfinity(width) || width <= 0 ? max : Math.Clamp((int)(width / Math.Max(1, minItem)), 1, Math.Max(1, max));

    protected override Size MeasureOverride(Size availableSize)
    {
        int cols = ColumnsFor(availableSize.Width, MinItemWidth, MaxColumns);
        if (Balance) cols = Balanced(cols, Children.Count(c => c.IsVisible));
        if (FillWhenFew) cols = Math.Clamp(Children.Count(c => c.IsVisible), 1, cols);
        if (Columns != cols) Columns = cols;
        return base.MeasureOverride(availableSize);
    }
}
