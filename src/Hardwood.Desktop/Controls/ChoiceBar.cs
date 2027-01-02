using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 614: a bar of the Inbox's choice: grey up to where you stand, and the part the picked side would add (green) or take (red).
/// Green and red go by what is good for you, so a lower wage is green.</summary>
public sealed class ChoiceBar : Control
{
    public static readonly StyledProperty<ChoiceMeter?> MeterProperty = AvaloniaProperty.Register<ChoiceBar, ChoiceMeter?>(nameof(Meter));
    public ChoiceMeter? Meter { get => GetValue(MeterProperty); set => SetValue(MeterProperty, value); }

    private static readonly IBrush Track = new ImmutableSolidColorBrush(Color.Parse("#0E1117")), Base = new ImmutableSolidColorBrush(Color.Parse("#8C96A8"));

    static ChoiceBar()
    {
        AffectsRender<ChoiceBar>(MeterProperty);
        HeightProperty.OverrideDefaultValue<ChoiceBar>(16);
        MeterProperty.Changed.AddClassHandler<ChoiceBar>((b, _) => AutomationProperties.SetName(b, b.Meter?.Said));
    }

    public override void Render(DrawingContext dc)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w <= 0 || h <= 0) return;
        var all = new RoundedRect(new Rect(0, 0, w, h), 5);
        dc.DrawRectangle(Track, null, all);
        if (Meter is not { } m) return;
        using var _ = dc.PushClip(all);
        double low = Math.Min(m.From, m.To) * w, high = Math.Max(m.From, m.To) * w;
        dc.DrawRectangle(Base, null, new Rect(0, 0, low, h));
        if (m.Tone != 0 && high > low) dc.DrawRectangle(m.Ink, null, new Rect(low, 0, Math.Max(2, high - low), h));
    }
}
