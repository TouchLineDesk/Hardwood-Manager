using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 366: the call-up table's eight columns, the same for its heads and its rows: name, club, position, age, ability, caps,
/// status, button. On a narrow page the club goes under the name and the button comes straight after it, so a pick never needs
/// the sideways scroll.</summary>
public sealed class PickColumns : Panel
{
    private static readonly double[] Fixed = { 0, 0, 58, 42, 92, 50, 138, 66 };
    private static readonly int[] NarrowOrder = { 0, 7, 2, 3, 4, 5, 6 };
    private const double Gap = 8, NarrowBelow = 840, NarrowName = 178;
    /// <summary>Under this the table scrolls sideways.</summary>
    public const double MinTable = 712;
    /// <summary>The row of column heads: on a narrow page Club stays beside Player.</summary>
    public bool Heads { get; set; }

    private Rect[] Places(double width, double height)
    {
        var r = new Rect[Fixed.Length];
        bool narrow = width < NarrowBelow;
        double x = 0;
        if (!narrow)
        {
            double rest = width - Fixed.Sum() - Gap * (Fixed.Length - 1);
            for (int i = 0; i < r.Length; i++) { double w = i == 0 ? Math.Floor(rest * 0.48) : i == 1 ? rest - Math.Floor(rest * 0.48) : Fixed[i]; r[i] = new Rect(x, 0, w, height); x += w + Gap; }
            return r;
        }
        double name = Math.Max(NarrowName, width - Fixed.Sum() - Gap * (NarrowOrder.Length - 1));
        foreach (int i in NarrowOrder) { double w = i == 0 ? name : Fixed[i]; r[i] = new Rect(x, 0, w, height); x += w + Gap; }
        if (Heads) { r[0] = new Rect(0, 0, name / 2, height); r[1] = new Rect(name / 2, 0, name / 2, height); }
        else
        {
            double top = Children.Count > 0 ? Children[0].DesiredSize.Height : 0;
            r[0] = new Rect(0, 0, name, top);
            r[1] = new Rect(0, top, name, Math.Max(0, height - top));
        }
        return r;
    }

    protected override Size MeasureOverride(Size available)
    {
        double width = double.IsInfinity(available.Width) ? MinTable : available.Width, h = 0;
        var at = Places(width, 0);
        for (int i = 0; i < Children.Count && i < at.Length; i++) { Children[i].Measure(new Size(at[i].Width, double.PositiveInfinity)); h = Math.Max(h, Children[i].DesiredSize.Height); }
        if (width < NarrowBelow && !Heads && Children.Count > 1) h = Math.Max(h, Children[0].DesiredSize.Height + Children[1].DesiredSize.Height);
        return new Size(width, h);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var at = Places(final.Width, final.Height);
        for (int i = 0; i < Children.Count && i < at.Length; i++) Children[i].Arrange(at[i]);
        return final;
    }
}
