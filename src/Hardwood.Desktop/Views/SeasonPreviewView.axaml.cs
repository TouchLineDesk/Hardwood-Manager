using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>
/// Run 534: the season preview's board. The canvas's motion, computed from the clock: the card rises 30 px and fades in over
/// 0.4 s, the win range grows from its low end after 0.25 s and the projection's dot runs to its place after 0.3 s.
/// </summary>
public partial class SeasonPreviewView : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest.</summary>
    public static bool Motion { get; set; } = true;
    /// <summary>As the bubble board (H705): on a narrower page the board is 800 wide, so its text stays readable.</summary>
    public const double NarrowBelow = BubbleWatchView.NarrowBelow;
    public bool Narrow { get; private set; }
    private SeasonPreviewViewModel? _vm;
    private DispatcherTimer? _timer;
    private bool _pending;

    public SeasonPreviewView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as SeasonPreviewViewModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
            Due();
        };
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Lay(); Due(); };
        SizeChanged += (_, e) => { Narrow = e.NewSize.Width < NarrowBelow; Lay(); };
        SpRows.Loaded += (_, _) => Lay();
    }

    private void Lay()
    {
        Board.Width = Narrow ? 800 : 1280;
        Board.Classes.Set("narrow", Narrow);
        SpBody.Margin = Narrow ? new Thickness(24, 24, 24, 24) : new Thickness(48, 28, 48, 32);
        SpTitle.FontSize = Narrow ? 34 : 44;
        // Narrow: the club over its numbers, the projection beside its name.
        SpGrid.ColumnDefinitions = new ColumnDefinitions(Narrow ? "*" : "420,*");
        Grid.SetColumn(SpFacts, Narrow ? 0 : 1);
        Grid.SetRow(SpFacts, Narrow ? 1 : 0);
        DockPanel.SetDock(SpWins, Narrow ? Dock.Right : Dock.Bottom);
        SpWins.MaxWidth = Narrow ? 270 : double.PositiveInfinity;
        SpWins.Margin = Narrow ? new Thickness(28, 0, 0, 0) : new Thickness(0, 18, 0, 0);
        SpClub.Padding = Narrow ? new Thickness(32, 20) : new Thickness(32, 28);
        SpFacts.Margin = Narrow ? new Thickness(32, 22) : new Thickness(32, 28);
        if (SpRows.ItemsPanelRoot is UniformGrid grid) grid.Columns = Narrow ? 2 : 4;
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SeasonPreviewViewModel.Stamp)) Due();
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
        Frame(0);
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            if (ms >= 1100) Finish(); else Frame(ms);
        });
        _timer.Start();
    }

    private void Frame(double ms)
    {
        double card = Ease(ms / 400), dot = Ease((ms - 300) / 800);
        SpCard.Opacity = card;
        SpCard.RenderTransform = new TranslateTransform(0, 30 * (1 - card));
        SpBar.RenderTransform = new ScaleTransform(Ease((ms - 250) / 600), 1);
        SpDot.RenderTransform = new TranslateTransform(-SpDot.Margin.Left * (1 - dot), 0);
    }

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        SpCard.Opacity = 1;
        SpCard.RenderTransform = SpBar.RenderTransform = SpDot.RenderTransform = null;
    }
}
