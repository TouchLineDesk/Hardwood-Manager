using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>
/// Selection Sunday's board (run 509): flat graphics, no rendered set or presenters (Danny, Dec 22). Each step snaps the
/// card in (about 0.3 s: a quick fade and a short slide) and runs the HSN light sweep once across it. Only the look moves;
/// the show's state lives in <see cref="CollegeViewModel"/>.
/// </summary>
public partial class SelectionShowView : UserControl
{
    /// <summary>Off in tests that measure the page mid-step, so text is always where it ends up.</summary>
    public static bool Motion { get; set; } = true;

    private CollegeViewModel? _vm;
    private DispatcherTimer? _timer;
    private readonly TranslateTransform _slide = new();
    private readonly TranslateTransform SweepAt = new(-120, 0);

    public SelectionShowView()
    {
        InitializeComponent();
        CardBody.RenderTransform = _slide;
        Sweep.RenderTransform = new TransformGroup { Children = { new SkewTransform(-20, 0), SweepAt } };
        DataContextChanged += (_, _) => Hook();
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } };
    }

    private void Hook()
    {
        if (_vm != null) _vm.PropertyChanged -= OnVm;
        _vm = DataContext as CollegeViewModel;
        if (_vm != null) _vm.PropertyChanged += OnVm;
    }

    private void OnVm(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CollegeViewModel.ShowStep)) Play();
    }

    /// <summary>The snap-in: the card's contents fade up from 25% and slide 40 px home in 300 ms (ease-out); the light
    /// sweep crosses the card in 700 ms. Every frame is computed from the clock, so a slow machine ends on time.</summary>
    private void Play()
    {
        if (!Motion || !IsEffectivelyVisible) { Finish(); return; }
        _timer?.Stop();
        var start = DateTime.UtcNow;
        Sweep.IsVisible = true;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            double t = Math.Clamp(ms / 300.0, 0, 1), ease = 1 - Math.Pow(1 - t, 3);
            CardBody.Opacity = 0.25 + 0.75 * ease;
            _slide.X = -40 * (1 - ease);
            double s = Math.Clamp((ms - 120) / 700.0, 0, 1);
            SweepAt.X = -120 + s * (Card.Width + 240);
            if (ms >= 820) Finish();
        });
        _timer.Start();
    }

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        CardBody.Opacity = 1;
        _slide.X = 0;
        Sweep.IsVisible = false;
        SweepAt.X = -120;
    }
}
