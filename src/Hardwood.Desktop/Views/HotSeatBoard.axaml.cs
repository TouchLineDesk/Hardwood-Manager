using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>
/// Run 527: the hot seat board. The canvas's motion, computed from the clock: the needle swings from last week's confidence to
/// today's in 0.9 s with a small overshoot (and to a preview when one is picked), each coach slides 30 px in from the right in
/// 0.35 s, 0.06 s after the one above, and an ON FIRE tag pulses three times.
/// </summary>
public partial class HotSeatBoard : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest.</summary>
    public static bool Motion { get; set; } = true;
    private const double Swing = 900, SlideIn = 350, Stagger = 60, Pulse = 1200, Pulses = 3;
    private readonly RotateTransform _needle = new(-90);
    private BoardViewModel? _vm;
    private DispatcherTimer? _timer;
    private bool _pending, _laid;
    public bool Narrow { get; private set; }
    /// <summary>Where the needle stands now.</summary>
    public double NeedleAngle => _needle.Angle;

    public HotSeatBoard()
    {
        InitializeComponent();
        HsNeedleBar.RenderTransformOrigin = new RelativePoint(4, 180, RelativeUnit.Absolute);
        HsNeedleBar.RenderTransform = _needle;
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as BoardViewModel;
            if (_vm != null) { _vm.PropertyChanged += OnVm; _needle.Angle = _vm.HsNeedle; }
            Due();
        };
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; _needle.Angle = _vm.HsNeedle; } Due(); };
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
        // Narrow: the coaches go under the gauge, and the board is as high as they need.
        Board.Height = narrow ? double.NaN : 720;
        Board.MinHeight = narrow ? 720 : 0;
        HsHead.Margin = new Thickness(narrow ? 24 : 48, 28, 0, 0);
        HsCard.Width = narrow ? 752 : 600;
        HsCard.Margin = new Thickness(narrow ? 24 : 48, 124, 0, 0);
        HsLeague.Width = narrow ? 752 : 552;
        HsLeague.Margin = narrow ? new Thickness(24, 704, 0, 24) : new Thickness(680, 124, 0, 0);
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BoardViewModel.HsStamp)) Due();
        else if (e.PropertyName == nameof(BoardViewModel.HsNeedle)) Turn();
    }

    /// <summary>A preview picked (or put back) under the viewer's eyes: the needle swings there from where it is.</summary>
    private void Turn()
    {
        if (_vm == null) return;
        bool still = !Motion || !IsEffectivelyVisible || this.GetVisualRoot() == null;
        if (!still && _vm.HsEntranceDue) return;   // the entrance on its way swings it there
        if (still) { if (_timer == null) _needle.Angle = _vm.HsNeedle; return; }
        Run(_needle.Angle, false);
    }

    /// <summary>Plays the entrance the page owes, once the view is on screen.</summary>
    private void Due()
    {
        if (_pending || _vm is not { HsEntranceDue: true }) return;
        _pending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _pending = false;
            Finish();
            if (_vm == null || !Motion || !IsEffectivelyVisible || this.GetVisualRoot() == null) return;
            _vm.HsEntranceDue = false;
            Run(_vm.HsNeedleFrom, true);
        }, DispatcherPriority.Loaded);
    }

    private static double Ease(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);
    /// <summary>Eases out a little past the end and back (the canvas's cubic-bezier overshoot).</summary>
    private static double Over(double t) { t = Math.Clamp(t, 0, 1) - 1; return 1 + 2.1 * t * t * t + 1.1 * t * t; }

    private void Run(double from, bool entrance)
    {
        Finish();
        var start = DateTime.UtcNow;
        bool fire = entrance && _vm!.HsRows.Any(r => r.OnFire);
        double length = Math.Max(Swing, entrance ? Math.Max(SlideIn + Stagger * _vm!.HsRows.Count, fire ? Pulse * Pulses : 0) : 0);
        void Pose(double ms)
        {
            if (ms >= length || _vm == null) { Finish(); return; }
            // On the gauge: an overshoot stops at its ends.
            _needle.Angle = Math.Clamp(from + (_vm.HsNeedle - from) * Over(ms / Swing), -90, 90);
            if (!entrance) return;
            var rows = Rows();
            for (int i = 0; i < rows.Count; i++)
            {
                double t = Ease((ms - i * Stagger) / SlideIn);
                rows[i].Opacity = t;
                rows[i].RenderTransform = new TranslateTransform(30 * (1 - t), 0);
            }
            foreach (var tag in Tags()) tag.Opacity = 1 - 0.55 * Math.Pow(Math.Sin(Math.PI * ms / Pulse), 2);
        }
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) => Pose((DateTime.UtcNow - start).TotalMilliseconds));
        Pose(0);   // review: no frame at rest before the first tick
        _timer.Start();
    }

    private List<Control> Rows() => HsSeats.GetVisualDescendants().OfType<ContentPresenter>().Where(p => p.DataContext is SeatRow && p.TemplatedParent == null).Cast<Control>().ToList();
    private IEnumerable<Border> Tags() => HsSeats.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("seatHeat") && b.DataContext is SeatRow { OnFire: true });

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        if (_vm != null) _needle.Angle = _vm.HsNeedle;
        foreach (var r in Rows()) { r.Opacity = 1; r.RenderTransform = null; }
        foreach (var t in Tags()) t.Opacity = 1;
    }
}
