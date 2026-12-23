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
    private bool _pending;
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
        SizeChanged += (_, e) => Lay(e.NewSize.Width);
        LayoutUpdated += (_, _) => Due();
    }

    private void Hook()
    {
        if (_vm != null) _vm.PropertyChanged -= OnVm;
        _vm = DataContext as CollegeViewModel;
        if (_vm != null) _vm.PropertyChanged += OnVm;
    }

    private void OnVm(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CollegeViewModel.ShowStep)) Due();
    }

    /// <summary>Run 528: plays the snap-in the board owes once it is on screen: a step taken, or the show just opened.</summary>
    private void Due()
    {
        if (_pending || !Motion || !IsEffectivelyVisible || _vm is not { ShowEntranceDue: true }) return;
        _pending = true;
        Dispatcher.UIThread.Post(() => { _pending = false; Play(); }, DispatcherPriority.Loaded);
    }

    /// <summary>H702 (run 528): below this page width (1280 at 130% is about 760) the board is laid out 800 wide, one part
    /// under the other, so its text stays near full size instead of shrinking to 5 px.</summary>
    public const double NarrowBelow = BubbleWatchView.NarrowBelow;
    /// <summary>Below this one (1280 at 130% with the assistant open is about 450) it is 640 wide.</summary>
    public const double TightBelow = 600;
    public bool Narrow => BoardWidth < 1280;
    /// <summary>The board's own width: 1280, 800 or 640.</summary>
    public double BoardWidth { get; private set; } = 1280;

    private void Lay(double page)
    {
        double w = page < TightBelow ? 640 : page < NarrowBelow ? 800 : 1280;
        if (w == BoardWidth) return;
        BoardWidth = w;
        bool narrow = Narrow, tight = w == 640;
        double inner = w - 64;
        SsHead.Width = w;
        SsField.IsVisible = !narrow;
        SsBar.IsVisible = !tight;   // the count beside it says it
        Card.Width = narrow ? inner : 600;
        // Narrow: the card, the desk's line under it, then the region's bracket.
        SsDesk.Width = inner;
        // Review: the name plate goes above the line, which gets the whole width (the close with an NIT invitation is long).
        SsDesk.Height = tight ? 224 : narrow ? 180 : 88;
        SsLine.MaxLines = tight ? 7 : narrow ? 5 : 3;
        SsPlate.Height = narrow ? 44 : double.NaN;
        Grid.SetRowSpan(SsPlate, narrow ? 1 : 2);
        Grid.SetColumnSpan(SsPlate, narrow ? 2 : 1);
        Grid.SetRow(SsLine, narrow ? 1 : 0);
        Grid.SetRowSpan(SsLine, narrow ? 1 : 2);
        Grid.SetColumn(SsLine, narrow ? 0 : 1);
        Grid.SetColumnSpan(SsLine, narrow ? 2 : 1);
        double under = 616 + SsDesk.Height + 16;
        Canvas.SetLeft(SsBracket, narrow ? 32 : 664);
        Canvas.SetTop(SsBracket, narrow ? under : 148);
        SsBracket.Width = narrow ? inner : 584;
        Stage.Width = w;
        Stage.Height = narrow ? under + 452 + 24 : 720;
    }

    /// <summary>The snap-in: the card's contents fade up from 25% and slide 40 px home in 300 ms (ease-out); the light
    /// sweep crosses the card in 700 ms. Every frame is computed from the clock, so a slow machine ends on time.</summary>
    private void Play()
    {
        if (_vm == null || !Motion || !IsEffectivelyVisible) { Finish(); return; }
        _vm.ShowEntranceDue = false;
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
