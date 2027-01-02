using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 613 (`danny-injury-balance-jan2`): one thing's effect, as a multiple of normal (1), ready to draw.</summary>
/// <param name="Factor">1 is normal, 1.2 a fifth more, 0.9 a tenth less.</param>
/// <param name="MoreIsGood">True for growth: more is green. For injuries and time out more is red.</param>
/// <param name="Wide">A college program's practice can triple its injuries, so its injury dial and bars cover more.</param>
public sealed record Impact(double Factor, bool MoreIsGood = false, bool Wide = false)
{
    public static readonly Color Good = Color.Parse("#34D399"), Bad = Color.Parse("#F87171");
    private static readonly IBrush GoodInk = new ImmutableSolidColorBrush(Good), BadInk = new ImmutableSolidColorBrush(Bad), Quiet = new ImmutableSolidColorBrush(Color.Parse("#AEB7C6"));

    public int Percent => (int)Math.Round((Factor - 1) * 100);
    public bool Level => Percent == 0;
    public bool Helps => !Level && Factor > 1 == MoreIsGood;
    /// <summary>"+16%", "−6%" or "0%".</summary>
    public string Text => Level ? "0%" : (Percent > 0 ? "+" : "−") + Math.Abs(Percent).ToString(CultureInfo.InvariantCulture) + "%";
    /// <summary>A bar's number: a dash where the thing does nothing.</summary>
    public string Short => Level ? "–" : Text;
    public IBrush Ink => Level ? Brushes.White : Helps ? GoodInk : BadInk;
    public IBrush ShortInk => Level ? Quiet : Ink;
    public string Words => Level ? "normal" : $"{Math.Abs(Percent)}% {(Percent > 0 ? "more" : "less")} than normal, which {(Helps ? "helps" : "costs")} you";

    /// <summary>The change that fills a dial's side, and a bar's.</summary>
    public double DialSpan => Wide ? 1.5 : 0.6;
    public double BarSpan => Wide ? 1.5 : 0.5;
    /// <summary>The needle's angle from straight up, in degrees.</summary>
    public double Needle => Math.Clamp((Factor - 1) / DialSpan * 90, -86, 86);
    /// <summary>The bar's length as a share of its half, −1 (full left) to 1 (full right).</summary>
    public double Reach => Level ? 0 : Math.Clamp((Factor - 1) / BarSpan, -1, 1);
}

/// <summary>Run 613: a half-circle dial: the green side helps, the red side costs, the grey middle is normal, and a needle.</summary>
public sealed class ImpactDial : Control
{
    public static readonly StyledProperty<Impact?> ValueProperty = AvaloniaProperty.Register<ImpactDial, Impact?>(nameof(Value));
    public static readonly StyledProperty<string?> WhatProperty = AvaloniaProperty.Register<ImpactDial, string?>(nameof(What));
    public Impact? Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string? What { get => GetValue(WhatProperty); set => SetValue(WhatProperty, value); }

    private static readonly IBrush Green = new ImmutableSolidColorBrush(Color.Parse("#1F8A63")), Red = new ImmutableSolidColorBrush(Color.Parse("#8F2F32")), Grey = new ImmutableSolidColorBrush(Color.Parse("#4A5366"));

    static ImpactDial()
    {
        AffectsRender<ImpactDial>(ValueProperty);
        ValueProperty.Changed.AddClassHandler<ImpactDial>((d, _) => d.Say());
        WhatProperty.Changed.AddClassHandler<ImpactDial>((d, _) => d.Say());
    }

    private void Say() => AutomationProperties.SetName(this, $"{What}: {Value?.Words}");

    protected override Size MeasureOverride(Size available)
    {
        double w = double.IsInfinity(available.Width) ? 200 : Math.Min(available.Width, 216);
        return new(w, w * 0.56);
    }

    public override void Render(DrawingContext dc)
    {
        if (Value is not { } e || Bounds.Width <= 0) return;
        // Drawn on a 200 by 112 board, as the mock-up.
        double k = Math.Min(Bounds.Width / 200, Bounds.Height / 112), x = (Bounds.Width - 200 * k) / 2;
        using var at = dc.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(x, 0));
        dc.DrawGeometry(null, new Pen(e.MoreIsGood ? Red : Green, 20), Arc(-90, -10));
        dc.DrawGeometry(null, new Pen(Grey, 20), Arc(-8, 8));
        dc.DrawGeometry(null, new Pen(e.MoreIsGood ? Green : Red, 20), Arc(10, 90));
        dc.DrawLine(new Pen(Brushes.White, 5, lineCap: PenLineCap.Round), new Point(100, 100), On(e.Needle, 64));
        dc.DrawEllipse(Brushes.White, null, new Point(100, 100), 9, 9);
    }

    private static Point On(double angle, double radius) => new(100 + radius * Math.Sin(angle * Math.PI / 180), 100 - radius * Math.Cos(angle * Math.PI / 180));

    private static StreamGeometry Arc(double from, double to)
    {
        var g = new StreamGeometry();
        using var s = g.Open();
        s.BeginFigure(On(from, 82), false);
        s.ArcTo(On(to, 82), new Size(82, 82), 0, false, SweepDirection.Clockwise);
        s.EndFigure(false);
        return g;
    }
}

/// <summary>Run 613: a bar that grows left or right from a white middle line, green where it helps and red where it costs.</summary>
public sealed class ImpactBar : Control
{
    public static readonly StyledProperty<Impact?> ValueProperty = AvaloniaProperty.Register<ImpactBar, Impact?>(nameof(Value));
    public Impact? Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    private static readonly IBrush Track = new ImmutableSolidColorBrush(Color.Parse("#0E1117")), Good = new ImmutableSolidColorBrush(Impact.Good), Bad = new ImmutableSolidColorBrush(Impact.Bad);

    static ImpactBar()
    {
        AffectsRender<ImpactBar>(ValueProperty);
        HeightProperty.OverrideDefaultValue<ImpactBar>(18);
        ValueProperty.Changed.AddClassHandler<ImpactBar>((b, _) => AutomationProperties.SetName(b, b.Value?.Words ?? ""));
    }

    public override void Render(DrawingContext dc)
    {
        double w = Bounds.Width, h = Bounds.Height, mid = w / 2;
        if (w <= 0) return;
        using (dc.PushClip(new RoundedRect(new Rect(0, 0, w, h), 4)))
        {
            dc.FillRectangle(Track, new Rect(0, 0, w, h));
            if (Value is { } e && e.Reach != 0)
                dc.FillRectangle(e.Helps ? Good : Bad, e.Reach < 0 ? new Rect(mid + e.Reach * mid, 0, -e.Reach * mid, h) : new Rect(mid, 0, e.Reach * mid, h));
            dc.FillRectangle(Brushes.White, new Rect(mid - 1, 0, 2, h));
        }
    }
}

/// <summary>Run 613: a man's injury risk as five blocks (<see cref="Hardwood.Core.Engine.InjuryRisk.Level"/>): green low, amber normal, red above it.</summary>
public sealed class RiskBlocks : Control
{
    public static readonly StyledProperty<int> LevelProperty = AvaloniaProperty.Register<RiskBlocks, int>(nameof(Level));
    public int Level { get => GetValue(LevelProperty); set => SetValue(LevelProperty, value); }
    private static readonly IBrush Off = new ImmutableSolidColorBrush(Color.Parse("#2B3240")), Low = new ImmutableSolidColorBrush(Impact.Good), Normal = new ImmutableSolidColorBrush(Color.Parse("#F2B632")), High = new ImmutableSolidColorBrush(Impact.Bad);

    static RiskBlocks()
    {
        AffectsRender<RiskBlocks>(LevelProperty);
        LevelProperty.Changed.AddClassHandler<RiskBlocks>((b, _) => b.Say());
    }

    public RiskBlocks() => Say();
    private void Say() => AutomationProperties.SetName(this, $"Injury risk {Level} of 5");

    protected override Size MeasureOverride(Size available) => new(double.IsInfinity(available.Width) ? 58 : Math.Min(available.Width, 58), 11);

    public override void Render(DrawingContext dc)
    {
        const double gap = 2;
        double w = (Bounds.Width - 4 * gap) / 5;
        if (w <= 0) return;
        var on = Level >= 4 ? High : Level == 3 ? Normal : Low;
        for (int i = 0; i < 5; i++) dc.DrawRectangle(i < Level ? on : Off, null, new RoundedRect(new Rect(i * (w + gap), 0, w, Bounds.Height), 2));
    }
}
