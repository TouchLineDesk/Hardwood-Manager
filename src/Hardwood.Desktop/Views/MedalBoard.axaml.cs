using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>
/// Run 538: the medal board. The canvas's motion, computed from the clock: a table's rows snap in from the left one after another;
/// the podium's blocks rise bronze, silver, gold, and each nation lands on its own.
/// </summary>
public partial class MedalBoard : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest.</summary>
    public static bool Motion { get; set; } = true;
    private const double Snap = 300, Stagger = 80, RiseFor = 600, PopAfter = 500, PopFor = 400;
    private MedalBoardModel? _vm;
    private DispatcherTimer? _timer;
    private bool _pending, _laid;
    public bool Narrow { get; private set; }

    public MedalBoard()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as MedalBoardModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
            Finish(); Due();
        };
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Due(); };
        // The ceremony view is on the page all along and only shown later: the entrance plays when it can be seen.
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
        MbBody.Margin = new Thickness(narrow ? 24 : 48, 30, narrow ? 24 : 48, 0);
        // The tabs beside the title, or under it.
        Grid.SetColumn(MbTabs, narrow ? 0 : 1);
        Grid.SetColumnSpan(MbTabs, narrow ? 2 : 1);
        Grid.SetRow(MbTabs, narrow ? 1 : 0);
        Grid.SetColumnSpan((Control)MbHead.Children[0], narrow ? 2 : 1);
        MbTabs.HorizontalAlignment = narrow ? Avalonia.Layout.HorizontalAlignment.Left : Avalonia.Layout.HorizontalAlignment.Right;
        MbTabs.Margin = narrow ? new Thickness(0, 10, 0, 0) : new Thickness(24, 0, 0, 0);
        MbGames.Classes.Set("narrow", narrow);
        MbNote.FontSize = narrow ? 17 : 15;
        MbFinal.FontSize = narrow ? 18 : 17;
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MedalBoardModel.Stamp)) Due();
    }

    private void Due()
    {
        if (_pending || _vm is not { EntranceDue: true }) return;
        _pending = true;
        Dispatcher.UIThread.Post(() => { _pending = false; Play(); }, DispatcherPriority.Loaded);
    }

    private static double Out(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);

    private List<Control> RowItems() => Items(MbRows, x => x is MedalRow);
    private List<Control> StepItems() => Items(MbSteps, x => x is MedalStep);
    private static List<Control> Items(ItemsControl list, Func<object?, bool> of) =>
        list.GetVisualDescendants().OfType<ContentPresenter>().Where(p => p.TemplatedParent == null && of(p.DataContext)).Cast<Control>().ToList();
    private static Control? Part(Control step, string tag) => step.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => tag.Equals(c.Tag));

    private void Play()
    {
        if (_vm is not { EntranceDue: true } || !IsEffectivelyVisible || this.GetVisualRoot() == null) return;
        Finish();
        _vm.EntranceDue = false;
        if (!Motion) return;
        bool podium = _vm.IsPodium;
        double length = podium ? _vm.Podium.Max(p => p.Delay) + PopAfter + PopFor : Snap + Stagger * _vm.Rows.Count;
        var start = DateTime.UtcNow;
        void Pose(double ms)
        {
            if (ms >= length) { Finish(); return; }
            if (!podium)
            {
                var rows = RowItems();
                for (int i = 0; i < rows.Count; i++)
                {
                    double t = Out((ms - i * Stagger) / Snap);
                    rows[i].Opacity = t;
                    rows[i].RenderTransform = new TranslateTransform(-30 * (1 - t), 0);
                }
                return;
            }
            foreach (var step in StepItems())
            {
                double at = ((MedalStep)step.DataContext!).Delay;
                if (Part(step, "rise") is { } rise) rise.RenderTransform = new ScaleTransform(1, Out((ms - at) / RiseFor));
                if (Part(step, "pop") is { } pop)
                {
                    double t = Out((ms - at - PopAfter) / PopFor);
                    pop.Opacity = t;
                    pop.RenderTransform = new ScaleTransform(0.4 + 0.6 * t, 0.4 + 0.6 * t);
                }
            }
        }
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) => Pose((DateTime.UtcNow - start).TotalMilliseconds));
        Pose(0);
        _timer.Start();
    }

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        foreach (var c in RowItems().Concat(StepItems().SelectMany(s => new[] { Part(s, "rise"), Part(s, "pop") }.OfType<Control>()))) { c.Opacity = 1; c.RenderTransform = null; }
    }
}
