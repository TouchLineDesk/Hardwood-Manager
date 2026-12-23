using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>
/// Run 526: the awards ladder board. The canvas's entrance, computed from the clock: each row slides 50 px in from the left and
/// fades up in 0.35 s, 0.07 s after the one above.
/// </summary>
public partial class AwardsLadderBoard : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest.</summary>
    public static bool Motion { get; set; } = true;
    private AwardsRaceViewModel? _vm;
    private DispatcherTimer? _timer;
    private bool _pending, _laid;
    public bool Narrow { get; private set; }

    public AwardsLadderBoard()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as AwardsRaceViewModel;
            if (_vm != null) { _vm.PropertyChanged += OnVm; if (_laid) { _vm.Narrow = Narrow; FitHeight(); } }
            Due();
        };
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; if (_laid) FitHeight(); } Due(); };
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
        double side = narrow ? 24 : 48;
        Board.Width = narrow ? 800 : 1280;
        AlHead.Margin = new Thickness(side, 28, 0, 0);
        AlTabs.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        AlTabs.Margin = narrow ? new Thickness(side, 122, 0, 0) : new Thickness(0, 44, side, 0);
        AlRows.Margin = new Thickness(side, narrow ? 184 : 128, side, 0);
        AlNone.Margin = new Thickness(side, narrow ? 196 : 140, side, 0);
        if (_vm != null) _vm.Narrow = narrow;
        FitHeight();
    }

    /// <summary>720 high for five names (the canvas); a ladder with fewer (the vote's one coach) ends under its last row.</summary>
    private void FitHeight()
    {
        double rows = _vm is { LadderRows.Count: > 0 } vm ? vm.LadderRows.Sum(r => r.Height) + 12 * (vm.LadderRows.Count - 1) : 60;
        Board.Height = AlRows.Margin.Top + rows + (Narrow ? 24 : 48);
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AwardsRaceViewModel.Stamp)) Due();
        else if (e.PropertyName == nameof(AwardsRaceViewModel.LadderRows)) FitHeight();
    }

    /// <summary>Plays the entrance the page owes, once the view is on screen.</summary>
    private void Due()
    {
        if (_pending || _vm is not { EntranceDue: true }) return;
        _pending = true;
        Dispatcher.UIThread.Post(() => { _pending = false; Play(); }, DispatcherPriority.Loaded);
    }

    private static double Ease(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);

    private void Play()
    {
        Finish();
        if (_vm == null || !Motion || !IsEffectivelyVisible || this.GetVisualRoot() == null) return;
        _vm.EntranceDue = false;
        var start = DateTime.UtcNow;
        double length = 350 + 70 * AwardsRows().Count;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            if (ms >= length) { Finish(); return; }
            // Read each frame: a redraw at another width swaps the rows under the clock.
            var rows = AwardsRows();
            for (int i = 0; i < rows.Count; i++)
            {
                double t = Ease((ms - i * 70) / 350.0);
                rows[i].Opacity = t;
                rows[i].RenderTransform = new TranslateTransform(-50 * (1 - t), 0);
            }
        });
        _timer.Start();
    }

    private List<Control> AwardsRows() => AlRows.GetVisualDescendants().OfType<ContentPresenter>().Where(p => p.DataContext is LadderRung && p.TemplatedParent == null).Cast<Control>().ToList();

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        foreach (var r in AwardsRows()) { r.Opacity = 1; r.RenderTransform = null; }
    }
}
