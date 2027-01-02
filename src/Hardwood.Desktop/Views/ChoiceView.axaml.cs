using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>Run 614: one bid or loan request, drawn as a choice (<see cref="ChoiceStory"/>). The sides meet on a slant, 54% across at the top and
/// 46% at the foot; everything on them is sized from the room the page has.</summary>
public partial class ChoiceView : UserControl
{
    /// <summary>Off in tests and screenshots: the card is where it ends up, and the stamp is down.</summary>
    public static bool Motion { get; set; } = true;
    /// <summary>The least height of the picture, and the width below which the button goes under the bars.</summary>
    public const double StageLeast = 260, NarrowBelow = 700;
    private const double TopAt = 0.54, FootAt = 0.46;
    private ChoiceStory? _vm;
    private double _slide;

    public ChoiceView()
    {
        InitializeComponent();
        if (Motion)
        {
            CardAt.Transitions = new Transitions { new TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(350), Easing = new BackEaseOut() } };
            StampBox.Transitions = new Transitions { new TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(220), Easing = new CubicEaseIn() } };
        }
        Stage.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Lay(); };
        Pill.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Lay(); };
        Root.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Fold(Root.Bounds.Width); };
        TopRow.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Least(); };
        Bottom.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Least(); };
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as ChoiceStory;
            if (_vm != null) _vm.PropertyChanged += OnVm;
            Lay(); Slide();
        };
        DetachedFromVisualTree += (_, _) => { if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Slide(); };
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ChoiceStory.Side)) Slide();
        if (e.PropertyName == nameof(ChoiceStory.Stamp) && _vm is { Answered: true } && Motion)
        {
            // The stamp comes down on the card.
            var drop = StampBox.Transitions; StampBox.Transitions = null;
            StampBox.RenderTransform = TransformOperations.Parse("rotate(-9deg) scale(1.8)");
            StampBox.Transitions = drop;
            Dispatcher.UIThread.Post(() => StampBox.RenderTransform = TransformOperations.Parse("rotate(-9deg) scale(1)"), DispatcherPriority.Loaded);
        }
    }

    private void Slide()
    {
        double x = _vm is { IsKeep: true } ? -_slide : _vm is { IsGo: true } ? _slide : 0;
        CardAt.RenderTransform = TransformOperations.Parse(FormattableString.Invariant($"translateX({x:0.#}px)"));
    }

    private void Least() => this.FindAncestorOfType<InboxView>()?.ChoiceLeast(Math.Ceiling(TopRow.Bounds.Height + TopRow.Margin.Top + TopRow.Margin.Bottom + Bottom.Bounds.Height) + StageLeast);

    private void Fold(double width)
    {
        if (width <= 0) return;
        bool narrow = width < NarrowBelow;
        Grid.SetRow(ActButton, narrow ? 2 : 1); Grid.SetColumn(ActButton, narrow ? 0 : 1); Grid.SetColumnSpan(ActButton, narrow ? 2 : 1); Grid.SetColumnSpan(Bars, narrow ? 2 : 1);
        ActButton.HorizontalAlignment = narrow ? Avalonia.Layout.HorizontalAlignment.Stretch : Avalonia.Layout.HorizontalAlignment.Right;
        ActButton.MinHeight = narrow ? 40 : 64; ActButton.Margin = new Thickness(0, narrow ? 4 : 0, 0, 0);
        Bottom.Padding = narrow ? new Thickness(14, 10, 14, 12) : new Thickness(22, 16);
        Bottom.Classes.Set("narrow", narrow);
        HeadText.FontSize = narrow ? 13 : 15;
    }

    private void Lay()
    {
        double w = Stage.Bounds.Width, h = Stage.Bounds.Height;
        if (w <= 0 || h <= 0) return;
        Pill.MaxWidth = w * 0.66;
        KeepSide.Width = w * TopAt; GoSide.Width = w * (1 - FootAt);
        KeepSide.Clip = Shape(new(0, 0), new(w * TopAt, 0), new(w * FootAt, h), new(0, h));
        GoSide.Clip = Shape(new(w * (TopAt - FootAt), 0), new(w * (1 - FootAt), 0), new(w * (1 - FootAt), h), new(0, h));
        Slant.StartPoint = new(w * TopAt, 0); Slant.EndPoint = new(w * FootAt, h);

        // The card: 2 by 3 (as the mock-up), under the label, a fifth to a quarter of the width.
        double top = Pill.Margin.Top + Pill.Bounds.Height + 12;
        double tall = Math.Clamp(Math.Min(h - top - 14, w * 0.25 * 1.45), 120, 420), wide = Math.Round(tall / 1.45);
        Card.Width = wide; Card.Height = tall; Card.Compact = wide < 170;
        CardAt.Margin = new Thickness(0, Math.Max(top, (h + top - tall) / 2 - 6), 0, 0);
        _slide = Math.Round(w * 0.05);
        StampText.FontSize = Math.Clamp(wide / 5.2, 20, 50);

        // The words stand between the edge and the card when it has come all the way over.
        double edge = Math.Clamp(w * 0.04, 12, 48), room = Math.Max(70, (w - wide) / 2 - _slide - edge - 8);
        double word = Math.Clamp(Math.Min(room / 2.05, h / 4.4), 30, 104), crest = Math.Clamp(Math.Min(room * 0.6, h < 360 ? h / 5 : h / 3.6), 40, 150), line = Math.Clamp(room / 11, 13, 22);
        // Both sides start at one height, whatever stands under KEEP.
        double all = crest + word * 1.2 + line * 1.4 * (room < line * 11 ? 2 : 1) + 12 + (_vm is { WantsAway: true } ? 34 : 0);
        double from = Math.Max(8, Math.Max(Math.Min(top * 0.6, h - all - 6), (h + top * 0.6 - all) / 2));
        foreach (var (text, small, big, mark) in new[] { (KeepText, KeepSmall, KeepWord, KeepCrest), (GoText, GoSmall, GoWordText, GoCrest) })
        {
            text.Width = room; small.FontSize = line; big.FontSize = word; big.LineHeight = word * 1.2; mark.Width = mark.Height = crest;
            text.Margin = text == KeepText ? new Thickness(edge, from, 0, 0) : new Thickness(0, from, edge, 0);
        }
        Slide();
    }

    private static StreamGeometry Shape(params Point[] at)
    {
        var g = new StreamGeometry();
        using var c = g.Open();
        c.BeginFigure(at[0], true);
        foreach (var p in at.Skip(1)) c.LineTo(p);
        c.EndFigure(true);
        return g;
    }
}
