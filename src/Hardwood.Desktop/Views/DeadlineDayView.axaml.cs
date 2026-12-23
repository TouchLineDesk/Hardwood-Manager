using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>Run 521: the deadline-day board (as the free agency tracker, run 519). When a deal lands the rows snap in (fade up from 25% and slide
/// 24 px home in 300 ms, ease-out) and the HSN light sweep crosses in 700 ms; every frame is computed from the clock.</summary>
public partial class DeadlineDayView : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest.</summary>
    public static bool Motion { get; set; } = true;
    private TransactionsViewModel? _vm;
    private DispatcherTimer? _timer;
    private bool _pending;
    private readonly TranslateTransform _sweepAt = new(-140, 0), _slide = new();

    public DeadlineDayView()
    {
        InitializeComponent();
        Body.RenderTransform = _slide;
        Sweep.RenderTransform = new TransformGroup { Children = { new SkewTransform(-20, 0), _sweepAt } };
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as TransactionsViewModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
            Due();
        };
        // As the Finals board: a detached board stops listening (its model outlives it); it listens again when shown.
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Due(); };
        LayoutUpdated += (_, _) => Due();
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TransactionsViewModel.DeadlineStamp)) Due();
    }

    /// <summary>Plays the entrance the board owes, once it is on screen (run 528: the page is filled before its view exists, so a
    /// board opened with something new on it used to skip its entrance). Asked again after each layout, so a board inside a tab
    /// plays when its tab is opened.</summary>
    private void Due()
    {
        if (_pending || !Motion || !IsEffectivelyVisible || _vm is not { DeadlineEntranceDue: true }) return;
        _pending = true;
        Dispatcher.UIThread.Post(() => { _pending = false; Play(); }, DispatcherPriority.Loaded);
    }

    private void Play()
    {
        if (!Motion || !IsEffectivelyVisible || _vm?.IsDeadline != true) { Finish(); return; }
        _vm.DeadlineEntranceDue = false;
        _timer?.Stop();
        var start = DateTime.UtcNow;
        Sweep.IsVisible = true;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            double t = Math.Clamp(ms / 300.0, 0, 1), ease = 1 - Math.Pow(1 - t, 3);
            Body.Opacity = 0.25 + 0.75 * ease;
            _slide.X = -24 * (1 - ease);
            _sweepAt.X = -140 + Math.Clamp((ms - 100) / 700.0, 0, 1) * (1280 + 280);
            if (ms >= 820) Finish();
        });
        _timer.Start();
    }

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        Body.Opacity = 1;
        _slide.X = 0;
        Sweep.IsVisible = false;
        _sweepAt.X = -140;
    }
}
