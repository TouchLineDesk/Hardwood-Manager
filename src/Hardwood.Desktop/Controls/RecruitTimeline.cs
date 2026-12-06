using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Run 345 (`danny-recruiting-mockup-dec5`, "When he decides"): the recruiting year as one line from September 1 to signing
/// day: the part already gone in gold, the November early period as an amber block, today as a white tick and signing day
/// as a green dot. Positions are fractions of the year (0-1) set by the page.
/// </summary>
public sealed class RecruitTimeline : Control
{
    public static readonly StyledProperty<double> TodayProperty = AvaloniaProperty.Register<RecruitTimeline, double>(nameof(Today));
    public static readonly StyledProperty<double> EarlyStartProperty = AvaloniaProperty.Register<RecruitTimeline, double>(nameof(EarlyStart));
    public static readonly StyledProperty<double> EarlyEndProperty = AvaloniaProperty.Register<RecruitTimeline, double>(nameof(EarlyEnd));
    public double Today { get => GetValue(TodayProperty); set => SetValue(TodayProperty, value); }
    public double EarlyStart { get => GetValue(EarlyStartProperty); set => SetValue(EarlyStartProperty, value); }
    public double EarlyEnd { get => GetValue(EarlyEndProperty); set => SetValue(EarlyEndProperty, value); }

    // Colours only in statics (run 328: a static Pen is thread-bound).
    private static readonly Color Track = Color.Parse("#262C38"), Gone = Color.Parse("#C9A24A"), Early = Color.Parse("#F59E0B"),
        Tick = Color.Parse("#E8EBF0"), End = Color.Parse("#22C55E");

    static RecruitTimeline()
    {
        AffectsRender<RecruitTimeline>(TodayProperty, EarlyStartProperty, EarlyEndProperty);
        HeightProperty.OverrideDefaultValue<RecruitTimeline>(26);
    }

    public override void Render(DrawingContext dc)
    {
        double w = Bounds.Width - 14, h = Bounds.Height, mid = h / 2;
        if (w <= 0) return;
        dc.DrawRectangle(new SolidColorBrush(Track), null, new RoundedRect(new Rect(0, mid - 2, w + 7, 4), 2));
        dc.DrawRectangle(new SolidColorBrush(Gone), null, new RoundedRect(new Rect(0, mid - 2, Math.Clamp(Today, 0, 1) * w, 4), 2));
        double es = Math.Clamp(EarlyStart, 0, 1) * w, ee = Math.Max(es + 4, Math.Clamp(EarlyEnd, 0, 1) * w);
        dc.DrawRectangle(new SolidColorBrush(Early), null, new RoundedRect(new Rect(es, mid - 6, ee - es, 12), 3));
        dc.DrawRectangle(new SolidColorBrush(Tick), null, new Rect(Math.Clamp(Today, 0, 1) * w - 1.5, mid - 10, 3, 20));
        dc.DrawEllipse(new SolidColorBrush(End), null, new Point(w + 7, mid), 7, 7);
    }
}
