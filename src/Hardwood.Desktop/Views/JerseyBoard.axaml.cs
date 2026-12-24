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
/// Run 537: the jersey board. The canvas's motion, computed from the clock: the banner rises to the rafter in 3.2 s and settles, the
/// light comes on behind it from 2.2 s, then his name and the numbers come up from 3 s.
/// </summary>
public partial class JerseyBoard : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest.</summary>
    public static bool Motion { get; set; } = true;
    private const double Rise = 3200, BeamAt = 2200, Beam = 1500, TextAt = 3000, StatAt = 3100, Stagger = 80, Up = 400, Below = 700;
    private JerseyBoardModel? _vm;
    private DispatcherTimer? _timer;
    private bool _pending, _laid;
    public bool Narrow { get; private set; }

    public JerseyBoard()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as JerseyBoardModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
            Finish(); Due();
        };
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Due(); };
        // The tab is on the page all along and only shown later: the banner goes up when it can be seen. (The viewport's own event
        // isn't raised for a tab shown again at the size it had.)
        LayoutUpdated += (_, _) => { if (_vm is { EntranceDue: true } && IsEffectivelyVisible) Due(); };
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
        JbLeft.Margin = new Thickness(narrow ? 24 : 90, 0, 0, 0);
        JbRight.Margin = new Thickness(0, 0, narrow ? 24 : 90, 0);
        JbLine.FontSize = JbWhen.FontSize = narrow ? 18 : 16;
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(JerseyBoardModel.Stamp)) Due();
    }

    /// <summary>Raises the banner the page owes, once the board is on screen.</summary>
    private void Due()
    {
        if (_pending || _vm is not { EntranceDue: true, HasBoard: true }) return;
        _pending = true;
        Dispatcher.UIThread.Post(() => { _pending = false; Play(); }, DispatcherPriority.Loaded);
    }

    private static double Out(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);
    private static double InOut(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>How far under the rafter the banner is: up to 8 px past it at 85% of the way, then back.</summary>
    private static double Drop(double t) => t < 0.85 ? Below - (Below + 8) * InOut(t / 0.85) : -8 * (1 - InOut((t - 0.85) / 0.15));

    private void Play()
    {
        if (_vm is not { EntranceDue: true } || !IsEffectivelyVisible || this.GetVisualRoot() == null) return;
        Finish();
        _vm.EntranceDue = false;
        if (!Motion) return;
        var start = DateTime.UtcNow;
        double length = Math.Max(BeamAt + Beam, StatAt + Stagger * _vm.Stats.Count + Up);
        void Pose(double ms)
        {
            if (ms >= length) { Finish(); return; }
            JbBanner.RenderTransform = new TranslateTransform(0, Drop(ms / Rise));
            JbBeam.Opacity = Out((ms - BeamAt) / Beam);
            Lift(JbText, (ms - TextAt) / Up);
            var tiles = Tiles();
            for (int i = 0; i < tiles.Count; i++) Lift(tiles[i], (ms - StatAt - i * Stagger) / Up);
        }
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) => Pose((DateTime.UtcNow - start).TotalMilliseconds));
        Pose(0);
        _timer.Start();
    }

    private static void Lift(Control c, double t)
    {
        t = Out(t);
        c.Opacity = t;
        c.RenderTransform = new TranslateTransform(0, 16 * (1 - t));
    }

    private List<Control> Tiles() => JbStats.GetVisualDescendants().OfType<ContentPresenter>().Where(p => p.DataContext is NightStat && p.TemplatedParent == null).Cast<Control>().ToList();

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        JbBanner.RenderTransform = null;
        JbBeam.Opacity = 1;
        foreach (var c in Tiles().Append(JbText)) { c.Opacity = 1; c.RenderTransform = null; }
    }
}
