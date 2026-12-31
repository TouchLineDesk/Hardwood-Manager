using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// H869 (run B7): a name in a narrow place wraps between its words, and gets a little smaller when one word is wider than the place, instead of being
/// split in the middle ("Tennesse / e", "Mamukelash / vili"). Holds one <see cref="TextBlock"/> or <see cref="PlayerLink"/> that wraps;
/// <see cref="Size"/> is its text size when there is room.
/// </summary>
public sealed class WholeWords : Decorator
{
    public static readonly StyledProperty<double> SizeProperty = AvaloniaProperty.Register<WholeWords, double>(nameof(Size), 14);
    public double Size { get => GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

    /// <summary>The smallest it gets, as a share of <see cref="Size"/>.</summary>
    public const double Least = 0.6;
    /// <summary>Room kept free: a word exactly as wide as its box still breaks.</summary>
    private const double Slack = 1.5;

    static WholeWords() => AffectsMeasure<WholeWords>(SizeProperty);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ChildProperty) return;
        if (change.OldValue is Control old) old.PropertyChanged -= ChildChanged;
        if (change.NewValue is Control now) now.PropertyChanged += ChildChanged;
    }

    /// <summary>A row used again for another man may measure the same: its words are looked at again all the same.</summary>
    private void ChildChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TextBlock.TextProperty || e.Property == PlayerLink.TextProperty || e.Property == PlayerLink.PlayerProperty) InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is { } child && Words() is { Length: > 0 } text)
        {
            double room = availableSize.Width - child.Margin.Left - child.Margin.Right - Slack;
            double widest = room is > 0 and < 10_000 ? Widest(text, child) : 0;
            child.SetCurrentValue(TextElement.FontSizeProperty, widest > room ? Size * Math.Max(Least, room / widest) : Size);
        }
        return base.MeasureOverride(availableSize);
    }

    private string? Words() => Child switch { TextBlock t => t.Text, PlayerLink l => l.Text ?? l.Player?.Name, _ => null };

    private double Widest(string text, Control child)
    {
        var face = new Typeface(child.GetValue(TextElement.FontFamilyProperty), child.GetValue(TextElement.FontStyleProperty), child.GetValue(TextElement.FontWeightProperty), child.GetValue(TextElement.FontStretchProperty));
        double widest = 0; int from = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            bool dash = i < text.Length && text[i] is '-' or '–' or '/';
            if (i < text.Length && !char.IsWhiteSpace(text[i]) && !dash) continue;
            string word = text[from..(dash ? i + 1 : i)];
            if (word.Length > 0) { using var line = new TextLayout(word, face, Size, null); widest = Math.Max(widest, line.WidthIncludingTrailingWhitespace); }
            from = i + 1;
        }
        return widest;
    }
}
