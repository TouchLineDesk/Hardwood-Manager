using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Roadmap 1 (nothing covered up): a two-part row — something on the left, something on the right — that drops the
/// right part onto a second line when both don't fit side by side, instead of overlapping or clipping. The grid
/// needs two rows (Auto,Auto); the right part starts in the last column of the first row.
/// </summary>
public sealed class Reflow
{
    private readonly Grid _grid;
    private readonly Control _left, _right;
    private readonly int _rightColumn;
    private readonly Thickness _rightMargin;
    private readonly HorizontalAlignment _rightAlign;
    private readonly double _gap;
    private readonly Func<double>? _leftNeed;
    public bool Stacked { get; private set; }
    private double _sideBySideWidth;
    /// <summary>Raised when the row stacks (true) or goes back side by side (false).</summary>
    public event Action<bool>? Stacking;

    /// <summary>The width a table needs to show every column without scrolling.</summary>
    public static double TableWidth(DataGrid grid) =>
        grid.Columns.Where(c => c.IsVisible).Sum(c => Math.Max(c.MinWidth, c.Width.IsAbsolute ? c.Width.Value : 0)) + 4;

    private Reflow(Grid grid, Control left, Control right, double gap, Func<double>? leftNeed)
    {
        _grid = grid; _left = left; _right = right; _gap = gap; _leftNeed = leftNeed;
        _rightColumn = Grid.GetColumn(right);
        _rightMargin = right.Margin;
        _rightAlign = right.HorizontalAlignment;
    }

    /// <param name="leftNeed">How wide the left part needs to be, when its desired size can't say (a table
    /// that would rather scroll than ask for room).</param>
    public static Reflow Watch(Grid grid, Control left, Control right, double gap = 24, Func<double>? leftNeed = null)
    {
        var r = new Reflow(grid, left, right, gap, leftNeed);
        grid.LayoutUpdated += (_, _) => r.Fit();
        return r;
    }

    /// <summary>H396 (run 422): back side by side and forget the width it had there, so the next layout decides afresh. Called
    /// when the text size changes: the side-by-side width kept from 100% kept a 130% bar on two rows that now fit.</summary>
    public void Reset()
    {
        _sideBySideWidth = 0;
        if (!Stacked) return;
        Stacked = false;
        Grid.SetRow(_right, 0);
        Grid.SetColumn(_right, _rightColumn);
        Grid.SetColumnSpan(_right, 1);
        _right.HorizontalAlignment = _rightAlign;
        _right.Margin = _rightMargin;
        Stacking?.Invoke(false);
    }

    private void Fit()
    {
        if (!_grid.IsEffectivelyVisible || _grid.Bounds.Width <= 0) return;
        // The right part's width side by side: its desired width with the side-by-side margin, whichever margin it has now
        // (otherwise the stacked margin changes the sum and the row flips back and forth for ever).
        double rightW = _right.DesiredSize.Width - _right.Margin.Left - _right.Margin.Right + _rightMargin.Left + _rightMargin.Right;
        // While stacked, judge by the width it had side by side (review #14 bug #2): a Stacking handler may resize it (Schedule
        // & Results' side panel is 300 wide beside the table and as wide as its content underneath), and on a day with
        // little in it the narrower stacked width said "fits", so it went back, didn't fit, and Avalonia gave up on an
        // infinite layout loop.
        if (!Stacked) _sideBySideWidth = rightW;
        // Run 72: and only by that: stacked, a panel that spans the page can be far wider than it was beside the left part
        // (Schedule & Results' scores wrap across the page), and taking the wider of the two kept it stacked for ever after
        // the left part had shrunk (the table switched to tiles).
        else if (_sideBySideWidth > 0) rightW = _sideBySideWidth;
        double need = (_leftNeed?.Invoke() ?? _left.DesiredSize.Width) + rightW + _gap;
        // A little hysteresis so it doesn't flip back and forth at the boundary.
        bool stack = Stacked ? need > _grid.Bounds.Width - 8 : need > _grid.Bounds.Width;
        if (stack == Stacked) return;
        Stacked = stack;
        Grid.SetRow(_right, stack ? 1 : 0);
        Grid.SetColumn(_right, stack ? 0 : _rightColumn);
        Grid.SetColumnSpan(_right, stack ? Math.Max(1, _grid.ColumnDefinitions.Count) : 1);
        _right.HorizontalAlignment = stack ? HorizontalAlignment.Left : _rightAlign;
        _right.Margin = stack ? new Thickness(0, 8, 0, 0) : _rightMargin;
        Stacking?.Invoke(stack);
    }
}
