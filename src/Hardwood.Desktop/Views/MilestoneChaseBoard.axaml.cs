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
/// Run 529: the milestone chase board. The canvas's motion, computed from the clock: the ring fills in 1.2 s; a mark that has been
/// passed lands (0.5 s, a little past its size and back) with two gold pulses off the ring; the other chases slide in one after another.
/// </summary>
public partial class MilestoneChaseBoard : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest.</summary>
    public static bool Motion { get; set; } = true;
    private const double Fill = 1200, Hit = 500, Pulse = 1400, SlideIn = 350, Stagger = 60;
    private HistoryViewModel? _vm;
    private DispatcherTimer? _timer;
    private bool _pending, _laid;
    public bool Narrow { get; private set; }
    /// <summary>How far round the ring is drawn now, in degrees.</summary>
    public double Sweep => McArc.SweepAngle;

    public MilestoneChaseBoard()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as HistoryViewModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
            Rest(); Due();
        };
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Rest(); Due(); };
        // The tab is on the page all along and only shown later: its entrance is played when it first can be seen.
        EffectiveViewportChanged += (_, _) => Due();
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
        // Narrow: the other chases go under the big card, and the board is as high as they need.
        Board.Height = narrow ? double.NaN : 692;
        McHead.Margin = new Thickness(narrow ? 24 : 48, 28, 0, 0);
        McCard.Width = narrow ? 752 : 700;
        McCard.Height = narrow ? 420 : 520;
        McCard.Margin = new Thickness(narrow ? 24 : 48, 124, 0, narrow ? 24 : 0);
        McOthers.Width = narrow ? 752 : 452;
        McOthers.Margin = narrow ? new Thickness(24, 564, 0, 24) : new Thickness(780, 124, 0, 0);
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HistoryViewModel.McStamp) or nameof(HistoryViewModel.McShare)) { Rest(); Due(); }
        else if (e.PropertyName == nameof(HistoryViewModel.Tab)) Due();
    }

    private void Rest() { if (_timer == null && _vm != null) McArc.SweepAngle = 360 * _vm.McShare; }

    /// <summary>Plays the entrance the page owes, once the board is on screen.</summary>
    private void Due()
    {
        if (_pending || _vm is not { McEntranceDue: true, HasChase: true }) return;
        _pending = true;
        Dispatcher.UIThread.Post(() => { _pending = false; Play(); }, DispatcherPriority.Loaded);
    }

    private static double Ease(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);
    /// <summary>Eases out a little past the end and back.</summary>
    private static double Over(double t) { t = Math.Clamp(t, 0, 1) - 1; return 1 + 2.4 * t * t * t + 1.4 * t * t; }

    private void Play()
    {
        if (_vm is not { McEntranceDue: true } || !Motion || !IsEffectivelyVisible || this.GetVisualRoot() == null) return;
        Finish();
        _vm.McEntranceDue = false;
        var start = DateTime.UtcNow;
        bool done = _vm.McDone;
        double length = Math.Max(done ? Pulse * 2 : Fill, SlideIn + Stagger * _vm.McRows.Count);
        McCentre.RenderTransformOrigin = McPulse.RenderTransformOrigin = RelativePoint.Center;
        void Pose(double ms)
        {
            if (ms >= length || _vm == null) { Finish(); return; }
            McArc.SweepAngle = 360 * _vm.McShare * Ease(ms / (done ? Hit : Fill));
            if (done)
            {
                double t = Over(ms / Hit), p = ms % Pulse / Pulse;
                McCentre.RenderTransform = new ScaleTransform(0.4 + 0.6 * t, 0.4 + 0.6 * t);
                McCentre.Opacity = Ease(ms / (Hit * 0.6));
                McPulse.RenderTransform = new ScaleTransform(1 + 0.42 * p, 1 + 0.42 * p);
                McPulse.Opacity = 0.7 * (1 - p);
            }
            var rows = Rows();
            for (int i = 0; i < rows.Count; i++)
            {
                double t = Ease((ms - i * Stagger) / SlideIn);
                rows[i].Opacity = t;
                rows[i].RenderTransform = new TranslateTransform(30 * (1 - t), 0);
            }
        }
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) => Pose((DateTime.UtcNow - start).TotalMilliseconds));
        Pose(0);
        _timer.Start();
    }

    private List<Control> Rows() => McList.GetVisualDescendants().OfType<ContentPresenter>().Where(p => p.DataContext is ChaseRow && p.TemplatedParent == null).Cast<Control>().ToList();

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        Rest();
        McCentre.Opacity = 1; McCentre.RenderTransform = null;
        McPulse.Opacity = 0; McPulse.RenderTransform = null;
        foreach (var r in Rows()) { r.Opacity = 1; r.RenderTransform = null; }
    }
}
