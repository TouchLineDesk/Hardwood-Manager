using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 367: the staff table's seven columns (who, role, key rating, against the league, what it does, contract, button), the
/// same for its heads and its rows. On a narrow page a row folds into three stacks (who and role; rating, bar and effect; button
/// and contract), so nothing needs a sideways scroll.</summary>
public sealed class StaffColumns : Panel
{
    private static readonly double[] Fixed = { 0, 122, 126, 124, 0, 106, 92 };
    private static readonly int[][] Stacks = { new[] { 0, 1 }, new[] { 2, 3, 4 }, new[] { 6, 5 } };
    private const double Gap = 8, NameShare = 0.46, LastStack = 106;
    /// <summary>Under this a row folds (and the page hides the column heads).</summary>
    public const double NarrowBelow = 860;

    private Size Place(double width, double height, bool arrange)
    {
        double Put(int i, double x, double y, double w, double h)
        {
            if (i >= Children.Count) return 0;
            if (arrange) Children[i].Arrange(new Rect(x, y, w, h)); else Children[i].Measure(new Size(w, double.PositiveInfinity));
            return Children[i].DesiredSize.Height;
        }
        double at = 0, tall = 0;
        if (width >= NarrowBelow)
        {
            double rest = width - Fixed.Sum() - Gap * (Fixed.Length - 1), name = Math.Floor(rest * NameShare);
            for (int i = 0; i < Fixed.Length; i++)
            {
                double w = i == 0 ? name : i == 4 ? rest - name : Fixed[i];
                tall = Math.Max(tall, Put(i, at, 0, w, height));
                at += w + Gap;
            }
            return new Size(width, tall);
        }
        double left = Math.Max(0, width - LastStack - 2 * Gap);
        var widths = new[] { Math.Floor(left * 0.5), left - Math.Floor(left * 0.5), LastStack };
        for (int s = 0; s < Stacks.Length; s++)
        {
            double y = 0;
            foreach (int i in Stacks[s])
            {
                double h = i < Children.Count ? Children[i].DesiredSize.Height : 0;
                h = Math.Max(h, Put(i, at, y, widths[s], h));
                y += h + (h > 0 ? 3 : 0);
            }
            tall = Math.Max(tall, y);
            at += widths[s] + Gap;
        }
        return new Size(width, tall);
    }

    protected override Size MeasureOverride(Size available) => Place(double.IsInfinity(available.Width) ? NarrowBelow : available.Width, 0, false);
    protected override Size ArrangeOverride(Size final) { Place(final.Width, final.Height, true); return final; }
}
