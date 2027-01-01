using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Controls;

/// <summary>A line that trims when it is too long, and asks for one pixel more than its words. H1103 (run L6): a plain TextBlock in a panel as wide
/// as itself is given exactly its own width, and at some widths the rounding of that number cut a line that fits ("Now: 31-36 vs USA · Half…").</summary>
public sealed class SnugText : TextBlock
{
    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = base.MeasureOverride(availableSize);
        return size.Width <= 0 ? size : size.WithWidth(Math.Min(size.Width + 1, availableSize.Width));
    }
}
