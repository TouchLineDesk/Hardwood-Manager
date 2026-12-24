using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>
/// Run 531: the power rankings board. The canvas's entrance, computed from the clock: each card rises 16 px and fades in over
/// 0.3 s, 0.04 s after the one before.
/// </summary>
public partial class PowerRankingsView : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest.</summary>
    public static bool Motion { get; set; } = true;
    /// <summary>As the bubble board (H705): on a narrower page the board is 800 wide, one card across, so its text stays readable.</summary>
    public const double NarrowBelow = BubbleWatchView.NarrowBelow;
    public bool Narrow { get; private set; }
    private PowerRankingsViewModel? _vm;
    private DispatcherTimer? _timer;
    private bool _pending;

    public PowerRankingsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as PowerRankingsViewModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
            Due();
        };
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Lay(); Due(); };
        SizeChanged += (_, e) => { Narrow = e.NewSize.Width < NarrowBelow; Lay(); };
        PkRows.Loaded += (_, _) => Lay();
    }

    private void Lay()
    {
        Board.Width = Narrow ? 800 : 1280;
        Board.Classes.Set("narrow", Narrow);
        PkBody.Margin = Narrow ? new Thickness(24, 28, 24, 24) : new Thickness(48, 28, 48, 32);
        // Narrow: the page buttons go under the title, which is as wide as the board there.
        PkPages.HorizontalAlignment = Narrow ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        PkPages.Margin = Narrow ? new Thickness(0, 94, 0, 0) : new Thickness(0, 0, 0, 6);
        if (PkRows.ItemsPanelRoot is UniformGrid grid) grid.Columns = Narrow ? 1 : 2;
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PowerRankingsViewModel.Stamp)) Due();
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
        double length = 300 + 40 * Cards().Count;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            if (ms >= length) { Finish(); return; }
            var cards = Cards();   // read each frame: a redraw swaps the cards under the clock
            for (int i = 0; i < cards.Count; i++)
            {
                double t = Ease((ms - i * 40) / 300.0);
                cards[i].Opacity = t;
                cards[i].RenderTransform = new TranslateTransform(0, 16 * (1 - t));
            }
        });
        _timer.Start();
    }

    private List<Control> Cards() => PkRows.GetVisualDescendants().OfType<ContentPresenter>().Where(p => p.DataContext is PowerCard && p.TemplatedParent == null).Cast<Control>().ToList();

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        foreach (var c in Cards()) { c.Opacity = 1; c.RenderTransform = null; }
    }
}
