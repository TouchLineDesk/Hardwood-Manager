using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>
/// Run 533: the All-Star starters' board. The canvas's motion, computed from the clock: a card turns over in 0.45 s (its width
/// opens past full and settles) and a light crosses it 0.3 s later; "Reveal all" turns the rest 0.07 s apart.
/// </summary>
public partial class AllStarBoard : UserControl
{
    /// <summary>Off in tests and screenshots: a card is drawn as it ends up.</summary>
    public static bool Motion { get; set; } = true;
    private const double Turn = 450, SweepAt = 300, SweepFor = 800, Apart = 70;
    private AwardsViewModel? _vm;
    private DispatcherTimer? _timer;
    private bool _laid;
    public bool Narrow { get; private set; }

    public AllStarBoard()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            Finish();
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as AwardsViewModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
        };
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } };
    }

    /// <summary>The width is the one offered, not the board's own: a Viewbox's size follows its height too.</summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        if (!double.IsInfinity(availableSize.Width) && availableSize.Width > 0) Lay(availableSize.Width < BubbleWatchView.NarrowBelow);
        return base.MeasureOverride(availableSize);
    }

    private void Lay(bool narrow)
    {
        if (_laid && narrow == Narrow) return;
        _laid = true;
        Narrow = narrow;
        Board.Width = narrow ? 800 : 1280;
        Board.Height = narrow ? 866 : 720;
        AsHead.Margin = narrow ? new Thickness(25, 18, 0, 0) : new Thickness(0, 28, 0, 0);
        AsHead.HorizontalAlignment = AsKicker.HorizontalAlignment = AsTitle.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        AsEast.Width = AsWest.Width = narrow ? 760 : 590;
        AsEast.Margin = narrow ? new Thickness(20, 96, 0, 0) : new Thickness(43, 132, 0, 0);
        AsWest.Margin = narrow ? new Thickness(0, 452, 20, 0) : new Thickness(0, 132, 43, 0);
        AsEastCards.Height = AsWestCards.Height = narrow ? 298 : 330;
        AsButtons.HorizontalAlignment = narrow ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        AsButtons.VerticalAlignment = narrow ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        AsButtons.Margin = narrow ? new Thickness(0, 36, 25, 0) : new Thickness(0, 0, 0, 32);
        AsResultBox.Margin = new Thickness(0, 0, 0, narrow ? 8 : 98);
        AsResultBox.MaxWidth = narrow ? 740 : 1180;
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AwardsViewModel.StarBeat)) Play();
        else if (e.PropertyName == nameof(AwardsViewModel.StarResult)) Finish();   // started over: nothing keeps turning
    }

    private static double Clamp(double t) => Math.Clamp(t, 0, 1);

    /// <summary>The canvas's curve: past full width near the end, then back.</summary>
    private static double Over(double t) { t = Clamp(t) - 1; return 1 + 2.2 * t * t * t + 1.2 * t * t; }

    private void Play()
    {
        Finish();
        if (_vm == null || !Motion || !IsEffectivelyVisible || this.GetVisualRoot() == null) return;
        // The containers exist (a card opens in place), so the turn starts before the open face is ever drawn.
        var all = Holders();
        var play = _vm.StarsTurned.Select(c => all.FirstOrDefault(p => p.DataContext == c)).OfType<ContentPresenter>().ToList();
        if (play.Count == 0) return;
        var wide = new List<ScaleTransform>(); var light = new List<(Border bar, TranslateTransform at, double width)>();
        foreach (var p in play)
        {
            var s = new ScaleTransform(0, 0.9);
            p.RenderTransformOrigin = RelativePoint.Center;
            p.RenderTransform = s;
            wide.Add(s);
            if (Sweep(p) is { } bar)
            {
                var at = new TranslateTransform(-60, 0);
                bar.RenderTransform = new TransformGroup { Children = { new SkewTransform(-20, 0), at } };
                light.Add((bar, at, p.Bounds.Width));
            }
        }
        var start = DateTime.UtcNow;
        double end = Apart * (play.Count - 1) + SweepAt + SweepFor;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            for (int i = 0; i < play.Count; i++)
            {
                double at = ms - i * Apart, t = Clamp(at / Turn);
                wide[i].ScaleX = t <= 0 ? 0 : Math.Max(0, Over(t));
                wide[i].ScaleY = 0.9 + 0.1 * t;
                play[i].Opacity = 0.3 + 0.7 * t;
                if (i < light.Count)
                {
                    double l = (at - SweepAt) / SweepFor;
                    light[i].bar.IsVisible = l is > 0 and < 1;
                    light[i].at.X = -60 + (light[i].width + 120) * Clamp(l);
                }
            }
            if (ms >= end) Finish();
        });
        _timer.Start();
    }

    private List<ContentPresenter> Holders() => new[] { AsEastCards, AsWestCards }.SelectMany(x => x.GetVisualDescendants().OfType<ContentPresenter>())
        .Where(p => p.DataContext is StarCard && p.TemplatedParent == null).ToList();

    private static Border? Sweep(ContentPresenter p) => p.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Classes.Contains("starSweep"));

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        foreach (var p in Holders())
        {
            p.Opacity = 1;
            p.RenderTransform = null;
            if (Sweep(p) is { } bar) bar.IsVisible = false;
        }
    }
}
