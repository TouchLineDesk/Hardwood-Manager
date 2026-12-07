using System.Globalization;
using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 368: a table row whose columns fold into stacks on a narrow page, so nothing needs a sideways scroll. <see cref="Columns"/>
/// gives the widths ("*,56,150": a star takes what's left), <see cref="Fold"/> the stacks under <see cref="FoldBelow"/>
/// ("0,3:*;1,2:64": children 0 and 3 share a stack, 1 and 2 another). The page hides its row of heads when the rows fold.</summary>
public sealed class FoldColumns : Panel
{
    public string Columns { get; set; } = "*";
    public string Fold { get; set; } = "0:*";
    public double FoldBelow { get; set; } = 700;
    private const double Gap = 8, Lead = 3;

    private static double[] Widths(IEnumerable<string> parts, double room)
    {
        var w = parts.Select(p => p.Trim().EndsWith('*') ? -(p.Trim().Length > 1 ? double.Parse(p.Trim()[..^1], CultureInfo.InvariantCulture) : 1) : double.Parse(p, CultureInfo.InvariantCulture)).ToArray();
        double rest = Math.Max(0, room - w.Where(x => x > 0).Sum() - Gap * (w.Length - 1)), stars = -w.Where(x => x < 0).Sum();
        return w.Select(x => x < 0 ? Math.Floor(rest * -x / stars) : x).ToArray();
    }

    private Size Place(double width, double height, bool arrange)
    {
        bool fold = width < FoldBelow;
        var stacks = fold ? Fold.Split(';').Select(s => s.Split(':')).ToArray() : Array.Empty<string[]>();
        var widths = Widths(fold ? stacks.Select(s => s[1]) : Columns.Split(','), width);
        double x = 0, tall = 0;
        for (int i = 0; i < widths.Length; i++)
        {
            double y = 0;
            foreach (int c in fold ? stacks[i][0].Split(',').Select(int.Parse) : new[] { i })
            {
                if (c >= Children.Count) continue;
                if (!arrange) Children[c].Measure(new Size(widths[i], double.PositiveInfinity));
                double h = Children[c].DesiredSize.Height;
                if (arrange) Children[c].Arrange(new Rect(x, y, widths[i], fold ? h : height));
                y += h + (fold && h > 0 ? Lead : 0);
            }
            tall = Math.Max(tall, y);
            x += widths[i] + Gap;
        }
        return new Size(width, tall);
    }

    protected override Size MeasureOverride(Size available) => Place(double.IsInfinity(available.Width) ? FoldBelow : available.Width, 0, false);
    protected override Size ArrangeOverride(Size final) { Place(final.Width, final.Height, true); return final; }
}
