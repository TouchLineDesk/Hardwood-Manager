using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>
/// Run 525: the Finals board. The canvas's entrances, computed from the clock: the two halves slide in from their sides (0.45 s)
/// and the card pops (0.4 s, after 0.35 s); the games rise 20 px and fade in 0.05 s apart; the trophy and the champions' lines
/// rise as the colour fills, with two passes of confetti.
/// </summary>
public partial class FinalsView : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest (no confetti).</summary>
    public static bool Motion { get; set; } = true;
    /// <summary>As the bubble board (H705): below this page width the board is laid out 800 wide, so its text stays readable.</summary>
    public const double NarrowBelow = BubbleWatchView.NarrowBelow;
    public bool Narrow { get; private set; }
    private FinalsViewModel? _vm;
    private DispatcherTimer? _timer;
    private bool _pending;

    public FinalsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as FinalsViewModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
            Due();
        };
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Due(); };
        SizeChanged += (_, e) => Lay(e.NewSize.Width < NarrowBelow);
    }

    private void Lay(bool narrow)
    {
        if (narrow == Narrow) return;
        Narrow = narrow;
        Board.Width = narrow ? 800 : 1280;
        // Narrow: the card sits above the middle and the names below it, so each has the whole half.
        FnCard.VerticalAlignment = narrow ? Avalonia.Layout.VerticalAlignment.Top : Avalonia.Layout.VerticalAlignment.Center;
        FnCard.Margin = narrow ? new Thickness(0, 60, 0, 0) : default;
        FnEastText.Margin = narrow ? new Thickness(28, 150, 0, 0) : new Thickness(64, 0, 0, 0);
        FnWestText.Margin = narrow ? new Thickness(0, 150, 28, 0) : new Thickness(0, 0, 64, 0);
        foreach (var v in new[] { FnEastCity, FnEastName, FnWestCity, FnWestName }) v.MaxWidth = narrow ? 340 : 400;
        FnSeries.Margin = narrow ? new Thickness(26, 36, 26, 0) : new Thickness(58, 48, 58, 0);
        FnGames.Margin = new Thickness(0, narrow ? 12 : 40, 0, 0);
        FnChampBox.MaxWidth = FnChampLine.MaxWidth = FnChampTitles.MaxWidth = narrow ? 740 : 1160;
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FinalsViewModel.Stamp)) Due();
    }

    /// <summary>Plays the entrance the page owes, once the view is on screen.</summary>
    private void Due()
    {
        if (_pending || _vm is not { EntranceDue: true }) return;
        _pending = true;
        Dispatcher.UIThread.Post(() => { _pending = false; Play(); }, DispatcherPriority.Loaded);
    }

    private static double Ease(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);

    private void Play()
    {
        Finish();
        if (_vm == null || !Motion || !IsEffectivelyVisible || this.GetVisualRoot() == null) return;
        _vm.EntranceDue = false;
        var start = DateTime.UtcNow;
        int stage = _vm.Stage;
        double half = Board.Width / 2;
        var tiles = stage == 1 ? Tiles() : new List<Control>();
        var bits = stage == 2 ? FnConfetti.GetVisualDescendants().OfType<Rectangle>().ToList() : new List<Rectangle>();
        // Everything starts at rest and the first tick takes it to its starting place, so a board whose clock never runs stays drawn.
        TranslateTransform east = new(), west = new(), rise = new();
        ScaleTransform pop = new();
        if (stage == 0) { FnEast.RenderTransform = east; FnWest.RenderTransform = west; FnCard.RenderTransformOrigin = RelativePoint.Center; FnCard.RenderTransform = pop; }
        foreach (var c in tiles) c.RenderTransform = new TranslateTransform();
        if (stage == 2) FnCrown.RenderTransform = rise;
        var spins = bits.Select(_ => new TransformGroup { Children = { new RotateTransform(), new TranslateTransform() } }).ToList();
        for (int i = 0; i < bits.Count; i++)
        {
            bits[i].RenderTransform = spins[i];
            bits[i].RenderTransformOrigin = RelativePoint.Center;
            if (bits[i].DataContext is ConfettiBit b) Canvas.SetLeft(bits[i].GetVisualParent() as Control ?? bits[i], b.X * Board.Width / 1280);
        }
        double length = stage == 2 ? 6800 : 900;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            if (stage == 0)
            {
                double t = Ease(ms / 450.0), p = Ease((ms - 350) / 400.0);
                east.X = -half * (1 - t);
                west.X = half * (1 - t);
                pop.ScaleX = pop.ScaleY = 0.5 + 0.5 * p;
                FnCard.Opacity = p;
            }
            for (int i = 0; i < tiles.Count; i++)
            {
                double t = Ease((ms - i * 50) / 300.0);
                tiles[i].Opacity = t;
                if (tiles[i].RenderTransform is TranslateTransform tt) tt.Y = 20 * (1 - t);
            }
            if (stage == 2)
            {
                FnFill.Opacity = Ease(ms / 600.0);
                double t = Ease(ms / 700.0);
                FnCrown.Opacity = t;
                rise.Y = 80 * (1 - t);
                for (int i = 0; i < bits.Count; i++)
                {
                    if (bits[i].DataContext is not ConfettiBit b) continue;
                    double at = (ms / 1000.0 + b.Delay) / 3.2, f = at - Math.Floor(at);
                    bits[i].Opacity = at < 2 && ms < length - 200 ? 1 : 0;
                    ((TranslateTransform)spins[i].Children[1]).Y = -40 + 820 * f;
                    ((RotateTransform)spins[i].Children[0]).Angle = 600 * f;
                }
            }
            if (ms >= length) Finish();
        });
        _timer.Start();
    }

    private List<Control> Tiles() => FnGames.GetVisualDescendants().OfType<ContentPresenter>().Where(p => p.DataContext is FinalsTile && p.TemplatedParent == null).Cast<Control>().ToList();

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        foreach (var p in Tiles()) { p.Opacity = 1; p.RenderTransform = null; }
        foreach (var c in new Control[] { FnEast, FnWest, FnCard, FnCrown, FnFill }) { c.Opacity = 1; c.RenderTransform = null; }
        foreach (var r in FnConfetti.GetVisualDescendants().OfType<Rectangle>()) r.Opacity = 0;
    }
}
