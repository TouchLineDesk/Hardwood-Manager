using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>Run 517: the playoff race board. On every new night or conference the table snaps in (fades up from 25% and slides
/// 24 px home in 300 ms, ease-out) and the HSN light sweep crosses in 700 ms; every frame is computed from the clock.</summary>
public partial class PlayoffRaceView : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest.</summary>
    public static bool Motion { get; set; } = true;
    private PlayoffRaceViewModel? _vm;
    private DispatcherTimer? _timer;
    private bool _pending;
    private readonly TranslateTransform _sweepAt = new(-140, 0), _slide = new();

    public PlayoffRaceView()
    {
        InitializeComponent();
        Body.RenderTransform = _slide;
        Sweep.RenderTransform = new TransformGroup { Children = { new SkewTransform(-20, 0), _sweepAt } };
        BoardScroll.SizeChanged += (_, e) => Fit(e.NewSize.Width);
        Side.SizeChanged += (_, e) => Board.Height = HeightFor(e.NewSize.Height);
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as PlayoffRaceViewModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
            Due();
        };
        // As the Finals board: a detached board stops listening (its model outlives it); it listens again when shown.
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Due(); };
        LayoutUpdated += (_, _) => Due();
    }

    /// <summary>H716 (run 548): under this width the 1280 px board, side column and all, would shrink its 14 px rows under about 10.</summary>
    public const double NarrowBelow = 900;
    /// <summary>The narrow board: the table's width, its margins, how far the table moves down for the row of switches over it, and
    /// where the side column starts under it (the body is 580 high from 124).</summary>
    private const double Table = 720, Edge = 12, Down = 46, SideUnder = 720 + Down;
    private bool _narrow;
    /// <summary>The board's foot: under the side column, wherever that is. A night with four long previews cut "Final scores in" off
    /// the 720 px board in the wide layout too.</summary>
    private double HeightFor(double side) => Math.Max(720, (_narrow ? SideUnder : 104) + side + 16);

    /// <summary>
    /// H716 (run 548): the whole board was scaled to the page's width, so the larger the text setting, the smaller the table (about
    /// 6 px at 1280 and 130% with the assistant open). A narrow page draws the table alone across it, the East and West switch
    /// over it and the rest under the table, and scrolls.
    /// </summary>
    private void Fit(double width)
    {
        bool narrow = width < NarrowBelow;
        if (narrow == _narrow || width <= 0) return;
        _narrow = narrow;
        SideSwitch.Child = null; TopSwitch.Child = null;
        (narrow ? TopSwitch : SideSwitch).Child = Switch;
        SideSwitch.IsVisible = !narrow;
        Switch.Orientation = narrow ? Avalonia.Layout.Orientation.Horizontal : Avalonia.Layout.Orientation.Vertical;
        Conferences.Width = PrFlip.Width = narrow ? (Table - Switch.Spacing) / 2 : double.NaN;
        PrFlip.Height = narrow ? 40 : 48;
        double left = narrow ? Edge : 48, down = narrow ? Down : 0;
        void At(Control c, double x, double y) { Canvas.SetLeft(c, x); Canvas.SetTop(c, y); }
        At(Head, left, narrow ? 12 : 26); At(TopSwitch, left, 96); At(Columns, left, 104 + down); At(Body, left, 124 + down);
        At(Side, narrow ? left : 880, narrow ? SideUnder : 104);
        Columns.Width = Body.Width = narrow ? Table : 800;
        Side.Width = narrow ? Table : 352;
        Board.Width = narrow ? Table + 2 * Edge : 1280;
        Board.Height = HeightFor(Side.Bounds.Height);
        BoardScroll.VerticalScrollBarVisibility = narrow ? Avalonia.Controls.Primitives.ScrollBarVisibility.Auto : Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled;
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayoffRaceViewModel.Stamp)) Due();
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

    private void Play()
    {
        if (_vm == null || !Motion || !IsEffectivelyVisible) { Finish(); return; }
        _vm.EntranceDue = false;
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
