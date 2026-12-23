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
/// Run 523: the Final Four board. Each stage has the canvas's entrance, computed from the clock: the four cards rise 40 px and
/// fade up 0.1 s apart (0.4 s each); the title game's halves do the same and the VS disc slams in from 2.2× (0.5 s, after 0.35 s);
/// the champions' colour fades in, the name slams in, and the confetti falls for two passes (about 6 s) and is gone.
/// </summary>
public partial class FinalFourBoardView : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest (no confetti).</summary>
    public static bool Motion { get; set; } = true;
    private FinalFourBoardModel? _vm;
    private DispatcherTimer? _timer;
    private bool _pending;

    public FinalFourBoardView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as FinalFourBoardModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
            Due();
        };
        // As run 522's board: a detached board stops listening; it listens again when shown.
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Due(); };
        LayoutUpdated += (_, _) => Due();
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FinalFourBoardModel.Stamp)) Due();
    }

    /// <summary>Plays the entrance the board owes, once it is on screen (run 528: the page is filled before its view exists, so a
    /// board opened with something new on it used to skip its entrance). Asked again after each layout, so a board inside a tab
    /// plays when its tab is opened.</summary>
    private void Due()
    {
        if (_pending || !Motion || !IsEffectivelyVisible || _vm is not { EntranceDue: true }) return;
        _pending = true;
        Dispatcher.UIThread.Post(() => { _pending = false; Play(); }, DispatcherPriority.Loaded);
    }

    private static double Ease(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);
    /// <summary>The canvas's slam: from 2.2× down past 0.96 and home (cubic-bezier(.2,1,.3,1) as a simple overshoot).</summary>
    private static double Slam(double t) => t <= 0 ? 2.2 : t >= 1 ? 1 : t < 0.6 ? 2.2 + (0.96 - 2.2) * Ease(t / 0.6) : 0.96 + 0.04 * Ease((t - 0.6) / 0.4);

    private void Play()
    {
        Finish();
        if (_vm == null || !Motion || !IsEffectivelyVisible || this.GetVisualRoot() == null) return;
        _vm.EntranceDue = false;
        var start = DateTime.UtcNow;
        int stage = _vm.Stage;
        // What moves on this stage.
        var rising = stage == 0
            ? FfCards.GetVisualDescendants().OfType<ContentPresenter>().Where(p => p.DataContext is FourCard).Cast<Control>().ToList()
            : stage == 1 ? new List<Control> { FfLeft, FfRight } : new List<Control>();
        var bits = stage == 2 ? FfConfetti.GetVisualDescendants().OfType<Rectangle>().ToList() : new List<Rectangle>();
        // The transforms start at rest; the first tick (16 ms on) takes each piece to its starting place, as the other boards do,
        // so a board whose clock never runs (a headless test) is left drawn where it ends up.
        foreach (var c in rising) c.RenderTransform = new TranslateTransform();
        var slam = stage == 1 ? (Control)FfVs : stage == 2 ? FfCrown : null;
        if (slam != null) { slam.RenderTransformOrigin = RelativePoint.Center; slam.RenderTransform = new ScaleTransform(); }
        var spins = bits.Select(_ => new TransformGroup { Children = { new RotateTransform(), new TranslateTransform() } }).ToList();
        for (int i = 0; i < bits.Count; i++)
        {
            bits[i].RenderTransform = spins[i];
            bits[i].RenderTransformOrigin = RelativePoint.Center;
            if (bits[i].DataContext is ConfettiBit b) Canvas.SetLeft(bits[i].GetVisualParent() as Control ?? bits[i], b.X);
        }
        double length = stage == 2 ? 6800 : 900;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            for (int i = 0; i < rising.Count; i++)
            {
                double t = Ease((ms - i * 100) / 400.0);
                rising[i].Opacity = t;
                if (rising[i].RenderTransform is TranslateTransform tt) tt.Y = 40 * (1 - t);
            }
            if (slam != null)
            {
                double t = Math.Clamp((ms - 350) / 500.0, 0, 1);
                double k = Slam(t);
                if (slam.RenderTransform is ScaleTransform st) { st.ScaleX = k; st.ScaleY = k; }
                slam.Opacity = Math.Clamp(t / 0.6, 0, 1);
            }
            if (stage == 2)
            {
                FfFill.Opacity = Ease(ms / 600.0);
                for (int i = 0; i < bits.Count; i++)
                {
                    if (bits[i].DataContext is not ConfettiBit b) continue;
                    // Two passes of a 3.2 s fall each, from a head start; then the bit is gone.
                    double local = ms / 1000.0 + b.Delay;
                    double p = local / 3.2;
                    bool on = p < 2 && ms < length - 200;
                    bits[i].Opacity = on ? 1 : 0;
                    double f = p - Math.Floor(p);
                    ((TranslateTransform)spins[i].Children[1]).Y = -40 + 820 * f;
                    ((RotateTransform)spins[i].Children[0]).Angle = 600 * f;
                }
            }
            if (ms >= length) Finish();
        });
        _timer.Start();
    }

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        // At rest: everything in place, the confetti gone.
        foreach (var p in FfCards.GetVisualDescendants().OfType<ContentPresenter>()) { p.Opacity = 1; p.RenderTransform = null; }
        foreach (var c in new Control[] { FfLeft, FfRight, FfVs, FfCrown, FfFill }) { c.Opacity = 1; c.RenderTransform = null; }
        foreach (var r in FfConfetti.GetVisualDescendants().OfType<Rectangle>()) r.Opacity = 0;
    }
}
