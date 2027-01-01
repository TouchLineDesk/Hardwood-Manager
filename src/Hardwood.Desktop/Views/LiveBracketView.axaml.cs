using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>Run 522: the live bracket board. When a result comes in, its place flashes (gold, or red for an upset) and fades
/// back in 1.1 s (1.4 s for an upset), and the UPSET banner drops in from the top in 300 ms; every frame is computed from the clock.</summary>
public partial class LiveBracketView : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest.</summary>
    public static bool Motion { get; set; } = true;
    private LiveBracketModel? _vm;
    private DispatcherTimer? _timer;
    private readonly TranslateTransform _drop = new();
    private List<Border> _flashes = new();

    public LiveBracketView()
    {
        InitializeComponent();
        LbBanner.RenderTransform = _drop;
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as LiveBracketModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
        };
        // Run 522 review: a detached board stops listening (the model outlives the page's view); it listens again when shown.
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } };
    }

    /// <summary>H1076 (run B14): below this width (in the page's own units) the board is drawn 760 wide and taller: at 1280 and 130% text
    /// it shrank to 46% of its size, its names to 6 px.</summary>
    public const double NarrowBelow = 880;
    public bool Narrow { get; private set; }

    /// <summary>The width is the one offered, not the board's own: a Viewbox's size follows its height too.</summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        if (!double.IsInfinity(availableSize.Width) && availableSize.Width > 0) Lay(availableSize.Width < NarrowBelow);
        return base.MeasureOverride(availableSize);
    }

    private void Lay(bool narrow)
    {
        if (narrow == Narrow) return;
        Narrow = narrow;
        double edge = narrow ? 24 : 40, w = narrow ? 760 : 1280, inner = w - 2 * edge;
        Board.Width = w; Board.Height = narrow ? 800 : 720;
        LbBox.MaxHeight = narrow ? double.PositiveInfinity : 720;
        LbHead.Width = narrow ? 400 : 760;
        // The line over the title may take two lines beside the two tiles.
        LbKicker.TextWrapping = narrow ? TextWrapping.Wrap : TextWrapping.NoWrap;
        LbKicker.LetterSpacing = narrow ? 1.5 : 3;
        foreach (var c in new Control[] { LbHead, LbBanner, LbColumns, LbFoot }) Canvas.SetLeft(c, edge);
        Canvas.SetRight(LbTiles, edge);
        LbBanner.Width = LbColumns.Width = inner;
        Canvas.SetTop(LbBanner, narrow ? 112 : 96);
        LbBannerText.MaxWidth = narrow ? 580 : 1060;
        Canvas.SetTop(LbColumns, narrow ? 168 : 150);
        LbColumns.Height = narrow ? 530 : 480;
        LbColumns.Classes.Set("narrow", narrow);
        Canvas.SetTop(LbFoot, narrow ? 720 : 644);
        LbLast.MaxWidth = narrow ? 300 : 760;
        LbLast.TextWrapping = narrow ? TextWrapping.Wrap : TextWrapping.NoWrap;
        LbLast.MaxLines = narrow ? 2 : 1;
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LiveBracketModel.Stamp)) Dispatcher.UIThread.Post(Play, DispatcherPriority.Loaded);
    }

    private void Play()
    {
        Finish();
        if (!Motion || !IsEffectivelyVisible || this.GetVisualRoot() == null) return;
        _flashes = LbColumns.GetVisualDescendants().OfType<Border>().Where(b => b.Name == "Flash" && b.DataContext is LiveSlot { Fresh: true }).ToList();
        bool upset = _flashes.Any(f => f.DataContext is LiveSlot { Upset: true });
        double length = upset ? 1400 : 1100;
        var start = DateTime.UtcNow;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double ms = (DateTime.UtcNow - start).TotalMilliseconds;
            double t = Math.Clamp(ms / length, 0, 1);
            foreach (var f in _flashes) f.Opacity = 1 - (1 - Math.Pow(1 - t, 2));
            double d = Math.Clamp(ms / 300.0, 0, 1), ease = 1 - Math.Pow(1 - d, 3);
            _drop.Y = -60 * (1 - ease);
            if (ms >= length) Finish();
        });
        _timer.Start();
    }

    private void Finish()
    {
        _timer?.Stop();
        _timer = null;
        foreach (var f in _flashes) f.Opacity = 0;
        _flashes = new();
        _drop.Y = 0;
    }
}
