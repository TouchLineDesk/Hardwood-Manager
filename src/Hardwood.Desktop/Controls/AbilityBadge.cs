using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Hardwood.Core.Portraits;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Run 302, Danny's note `danny-playtest-dec3-v0287` (E): "ca and pa on the player cards should reside in one spot not two
/// panels. the ca number should be colored the current tier the player is followed by a divider / and the pa number should be
/// colored the tier the player could achieve at highest potential so something could look like this 82 / 150."
/// One line, "82 / 150": CA in its body tier's colour (<see cref="PortraitTiers.CaInk"/>), a muted slash, PA in the colour of
/// the tier it reaches (<see cref="PortraitTiers.PaInk"/>); since Dec 3 no label (Danny: "it doesnt need to say CA / PA"). A scouting range ("75-93")
/// is coloured by its high end, as the card's frame is. The summer and market cards use this control; the collector card
/// draws the same text with <see cref="Format"/>.
/// </summary>
public sealed class AbilityBadge : Control
{
    public static readonly StyledProperty<string?> CaProperty = AvaloniaProperty.Register<AbilityBadge, string?>(nameof(Ca));
    public static readonly StyledProperty<string?> PaProperty = AvaloniaProperty.Register<AbilityBadge, string?>(nameof(Pa));
    public static readonly StyledProperty<double> FontSizeProperty = AvaloniaProperty.Register<AbilityBadge, double>(nameof(FontSize), 22);
    public static readonly StyledProperty<bool> ShowLabelProperty = AvaloniaProperty.Register<AbilityBadge, bool>(nameof(ShowLabel), false);   // Danny, Dec 3: "it doesnt need to say CA / PA"

    /// <summary>Current ability as shown ("82", or a scouting range "75-93").</summary>
    public string? Ca { get => GetValue(CaProperty); set => SetValue(CaProperty, value); }
    /// <summary>Potential as shown ("150").</summary>
    public string? Pa { get => GetValue(PaProperty); set => SetValue(PaProperty, value); }
    public double FontSize { get => GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }
    /// <summary>The small "CA / PA" line under the numbers.</summary>
    public bool ShowLabel { get => GetValue(ShowLabelProperty); set => SetValue(ShowLabelProperty, value); }

    static AbilityBadge()
    {
        AffectsRender<AbilityBadge>(CaProperty, PaProperty, FontSizeProperty, ShowLabelProperty);
        AffectsMeasure<AbilityBadge>(CaProperty, PaProperty, FontSizeProperty, ShowLabelProperty);
    }

    public static readonly Typeface Number = new("Inter", FontStyle.Normal, FontWeight.Black);
    private static readonly Typeface LabelFace = new("Inter", FontStyle.Normal, FontWeight.Bold);
    public static readonly Color Muted = Color.Parse("#8B96A5");
    /// <summary>The divider between the two numbers.</summary>
    public const string Divider = " / ";

    /// <summary>The number a shown value is coloured by: the high end of a range ("75-93" → 93), else the number; null if none.</summary>
    public static int? HighOf(string? shown)
    {
        if (string.IsNullOrWhiteSpace(shown)) return null;
        int end = shown.Length - 1;
        while (end >= 0 && !char.IsDigit(shown[end])) end--;
        if (end < 0) return null;
        int start = end;
        while (start > 0 && char.IsDigit(shown[start - 1])) start--;
        return int.TryParse(shown.AsSpan(start, end - start + 1), out var v) ? v : null;
    }

    /// <summary>The ink of the CA number (white when it has no number).</summary>
    public static Color CaColor(string? ca) => HighOf(ca) is { } v ? Color.Parse(PortraitTiers.CaInk(v)) : Color.Parse("#E6EAF0");
    /// <summary>The ink of the PA number (white when it has no number).</summary>
    public static Color PaColor(string? pa) => HighOf(pa) is { } v ? Color.Parse(PortraitTiers.PaInk(v)) : Color.Parse("#E6EAF0");

    /// <summary>The line "CA / PA", each part in its colour, at <paramref name="size"/>.</summary>
    public static FormattedText Format(string ca, string pa, double size)
    {
        string s = ca + Divider + pa;
        var t = new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Number, size, new SolidColorBrush(CaColor(ca)));
        t.SetForegroundBrush(new SolidColorBrush(Muted), ca.Length, Divider.Length);
        t.SetForegroundBrush(new SolidColorBrush(PaColor(pa)), ca.Length + Divider.Length, pa.Length);
        return t;
    }

    /// <summary>The small label under the numbers.</summary>
    public static FormattedText Label(double size) =>
        new("CA / PA", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, LabelFace, size, new SolidColorBrush(Muted));

    private double LabelSize => Math.Max(9, FontSize * 0.42);

    /// <summary>Run 342 (`danny-ability-numbers-not-stars-dec5`): "tooltips name the tiers": "Now: Gold (118) · could reach:
    /// Diamond (160)". No legend line anywhere; this is the only key.</summary>
    public static string TierTip(string? ca, string? pa)
    {
        var parts = new List<string>();
        if (HighOf(ca) is { } c) parts.Add($"Now: {PortraitTiers.Body(c).Name} ({ca})");
        if (HighOf(pa) is { } p) parts.Add($"could reach: {PortraitTiers.Badge(p).Name} ({pa})");
        return string.Join(" · ", parts) + (parts.Count > 0 ? " · ability out of 200" : "");
    }

    /// <summary>The page's own words for the badge's tooltip ("Current ability / potential as your scouts see them"); the
    /// tier line goes under them (review, run 342: the badge owns its tooltip, so a page's text never hides the tiers).</summary>
    public static readonly StyledProperty<string?> NoteProperty = AvaloniaProperty.Register<AbilityBadge, string?>(nameof(Note));
    public string? Note { get => GetValue(NoteProperty); set => SetValue(NoteProperty, value); }

    /// <summary>The tooltip: the page's note, then the tiers.</summary>
    public static string? TipFor(string? note, string? ca, string? pa)
    {
        var tiers = TierTip(ca, pa);
        if (string.IsNullOrEmpty(note)) return tiers.Length == 0 ? null : tiers;
        return tiers.Length == 0 ? note : note + "\n" + tiers;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CaProperty || change.Property == PaProperty || change.Property == NoteProperty)
            ToolTip.SetTip(this, TipFor(Note, Ca, Pa));
    }
    protected override Size MeasureOverride(Size availableSize)
    {
        if (string.IsNullOrEmpty(Ca) && string.IsNullOrEmpty(Pa)) return default;
        var t = Format(Ca ?? "-", Pa ?? "-", FontSize);
        double w = t.Width, h = t.Height;
        if (ShowLabel) { var l = Label(LabelSize); w = Math.Max(w, l.Width); h += l.Height - FontSize * 0.12; }
        return new Size(Math.Ceiling(w), Math.Ceiling(h));
    }

    public override void Render(DrawingContext ctx)
    {
        if (string.IsNullOrEmpty(Ca) && string.IsNullOrEmpty(Pa)) return;
        var t = Format(Ca ?? "-", Pa ?? "-", FontSize);
        double w = Bounds.Width;
        ctx.DrawText(t, new Point(w - t.Width, 0));   // right-aligned, as the old CA/PA stacks were
        if (ShowLabel)
        {
            var l = Label(LabelSize);
            ctx.DrawText(l, new Point(w - l.Width, t.Height - FontSize * 0.12));
        }
    }
}
