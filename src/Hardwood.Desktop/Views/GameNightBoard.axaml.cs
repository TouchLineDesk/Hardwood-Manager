using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>
/// Game night's motion (run 513): each beat snaps in (from 25% and 40 px home in 300 ms, ease-out) with the HSN light sweep
/// crossing once. Every frame is computed from the clock, so a slow machine ends on time; with <see cref="Motion"/> off
/// (tests) each beat shows where it ends up.
/// </summary>
public partial class GameNightBoard : UserControl
{
    /// <summary>Off in tests that measure the board mid-beat.</summary>
    public static bool Motion { get; set; } = true;

    private readonly TranslateTransform _slide = new();
    private readonly TranslateTransform _sweepAt = new(-200, 0);
    private DispatcherTimer? _timer;
    private GameNightViewModel? _vm;

    public GameNightBoard()
    {
        InitializeComponent();
        Body.RenderTransform = _slide;
        Sweep.RenderTransform = new TransformGroup { Children = { new SkewTransform(-20, 0), _sweepAt } };
        DataContextChanged += (_, _) => Hook();
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Play(); };
    }

    private void Hook()
    {
        if (_vm != null) _vm.PropertyChanged -= OnVm;
        _vm = DataContext as GameNightViewModel;
        Ghost();
        if (_vm != null) { _vm.PropertyChanged += OnVm; Play(); }
        else Finish();
    }

    private void OnVm(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GameNightViewModel.Beat)) Play();
    }

    /// <summary>The player of the game's shirt number, in the headline face, as a shape.</summary>
    private void Ghost()
    {
        if (_vm is not { PotgNumber.Length: > 0 } vm) { GhostNumber.Data = null; return; }
        var text = new FormattedText(vm.PotgNumber, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(Hardwood.Desktop.Graphics.BroadcastType.Headline), 400, Brushes.White);
        GhostNumber.Data = text.BuildGeometry(new Avalonia.Point(0, 0));
    }

    private void Play()
    {
        if (!Motion || _vm == null || VisualRoot == null) { Finish(); return; }
        _timer?.Stop();
        var start = DateTime.UtcNow;
        Sweep.IsVisible = true;
        if (_vm.Wipes) BoardWipe.Play(_vm.Home.Fill, _vm.Away.Fill);   // run 514
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            double t = Math.Clamp(ms / 300.0, 0, 1), ease = 1 - Math.Pow(1 - t, 3);
            Body.Opacity = 0.25 + 0.75 * ease;
            _slide.X = -40 * (1 - ease);
            double s = Math.Clamp((ms - 120) / 700.0, 0, 1);
            _sweepAt.X = -200 + s * (1600 + 400);
            if (ms >= 920) Finish();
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
        _sweepAt.X = -200;
    }
}
