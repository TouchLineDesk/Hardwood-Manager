using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>
/// Run 530: your year in review. The canvas's motion, computed from the clock: the card's colour wipes in from the left (0.5 s), the
/// headline lands from a little too big (0.5 s), the lines rise under it, and while the show plays the card's bar fills and the
/// next card follows. The show starts once by itself, when the tab is first on screen.
/// </summary>
public partial class YearReviewBoard : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest and nothing moves on by itself.</summary>
    public static bool Motion { get; set; } = true;
    private const double Wipe = 500, Land = 500, LandAt = 250, Rise = 400, In = 1100;
    private ProfileViewModel? _vm;
    private DispatcherTimer? _timer;
    private DateTime _start;
    private bool _pending, _laid;
    public bool Narrow { get; private set; }

    public YearReviewBoard()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as ProfileViewModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
            Fit(); Due();
        };
        DetachedFromVisualTree += (_, _) => { Leave(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Fit(); Due(); };
        EffectiveViewportChanged += (_, _) => Due();
    }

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
        double side = narrow ? 40 : 96;
        Board.Width = narrow ? 800 : 1280;
        Board.Height = narrow ? 640 : 720;
        YrProgress.Margin = new Thickness(side - 4, narrow ? 28 : 46, side - 4, 0);
        YrText.Margin = new Thickness(side, narrow ? 80 : 112, side, 0);
        YrButtons.Margin = new Thickness(side, 0, 0, 36);
        // Narrow: the buttons need the row, so the footer goes under them.
        YrFoot.Margin = new Thickness(0, 0, side, narrow ? 10 : 46);
        YrFoot.FontSize = narrow ? 14 : 20;
        Fit();
    }

    /// <summary>The headline is as large as the canvas draws it, or as large as its one line fits.</summary>
    private void Fit()
    {
        if (_vm == null) return;
        double room = Board.Width - 2 * (Narrow ? 40 : 96);
        double most = Narrow ? _vm.YrBigSize * 0.8 : _vm.YrBigSize;
        var probe = new TextBlock { Text = _vm.YrBig, FontFamily = YrBigText.FontFamily, FontSize = 100 };
        probe.Measure(Size.Infinity);
        double fits = probe.DesiredSize.Width <= 0 ? most : Math.Floor(100 * room * 0.98 / probe.DesiredSize.Width);
        YrBigText.FontSize = Math.Clamp(fits, 24, most);
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (_vm == null) return;
        if (e.PropertyName == nameof(ProfileViewModel.YrBig)) Fit();
        else if (e.PropertyName == nameof(ProfileViewModel.YrStamp))
        {
            Fit(); Rest();
            if (_vm.YearDue) Due(); else Play();
        }
        else if (e.PropertyName == nameof(ProfileViewModel.YrPlaying)) { if (_vm.YrPlaying) { if (_timer == null) Run(In); } else Rest(); }
        else if (e.PropertyName == nameof(ProfileViewModel.View)) { if (_vm.IsYear) Due(); else Leave(); }
    }

    /// <summary>Starts the show the page owes, once the board is on screen.</summary>
    private void Due()
    {
        if (_pending || _vm is not { YearDue: true, HasYear: true }) return;
        _pending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _pending = false;
            if (_vm is not { YearDue: true } || !OnScreen) return;
            _vm.YearDue = false;
            _vm.YrPlaying = true;
            Play();
        }, DispatcherPriority.Loaded);
    }

    private bool OnScreen => Motion && IsEffectivelyVisible && this.GetVisualRoot() != null;

    /// <summary>Plays the card's entrance.</summary>
    private void Play() { if (OnScreen) Run(0); }

    /// <summary>Runs the clock from <paramref name="at"/> ms into the card.</summary>
    private void Run(double at)
    {
        if (!OnScreen) return;
        _timer?.Stop();
        _start = DateTime.UtcNow.AddMilliseconds(-at);
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) => Tick((DateTime.UtcNow - _start).TotalMilliseconds));
        Tick(at);
        _timer?.Start();
    }

    private static double Ease(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);

    private void Tick(double ms)
    {
        if (_vm == null) { Stop(); return; }
        Pose(ms);
        if (!_vm.YrPlaying) { if (ms >= In) Rest(); return; }
        if (!IsEffectivelyVisible) { Leave(); return; }
        double stay = _vm.YrStay.TotalMilliseconds;
        if (_vm.YrIndex < _vm.YrBars.Count) _vm.YrBars[_vm.YrIndex].Fill = Math.Clamp(ms / stay, 0, 1);
        if (ms >= stay) _vm.YearTimeUp();
    }

    private void Pose(double ms)
    {
        double wipe = Ease(ms / Wipe), land = Ease((ms - LandAt) / Land);
        YrWash.Clip = wipe >= 1 ? null : new RectangleGeometry(new Rect(0, 0, Board.Width * wipe, Board.Height));
        YrBigText.Opacity = land;
        YrBigText.RenderTransformOrigin = new RelativePoint(0, 0.5, RelativeUnit.Relative);
        YrBigText.RenderTransform = land >= 1 ? null : new ScaleTransform(1.25 - 0.25 * land, 1.25 - 0.25 * land);
        Up(YrKickerText, ms - 150); Up(YrLineText, ms - 450); Up(YrSmallText, ms - 600);
    }

    private static void Up(Control c, double ms)
    {
        double t = Ease(ms / Rise);
        c.Opacity = t;
        c.RenderTransform = t >= 1 ? null : new TranslateTransform(0, 24 * (1 - t));
    }

    private void Stop() { _timer?.Stop(); _timer = null; }

    /// <summary>Everything in its place, the clock off and this card's bar full.</summary>
    private void Rest()
    {
        Stop();
        Pose(In);
        if (_vm != null && _vm.YrIndex < _vm.YrBars.Count) _vm.YrBars[_vm.YrIndex].Fill = 1;
    }

    /// <summary>The board has left the screen: the show waits for Play.</summary>
    private void Leave() { if (_vm is { YrPlaying: true }) _vm.YrPlaying = false; Rest(); }
}
