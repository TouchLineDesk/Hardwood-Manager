using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>Run 518: the bubble watch board. On every new night the columns snap in (fades up from 25% and slides
/// 24 px home in 300 ms, ease-out) and the HSN light sweep crosses in 700 ms; every frame is computed from the clock.</summary>
public partial class BubbleWatchView : UserControl
{
    /// <summary>Off in tests and screenshots: the board is drawn at rest.</summary>
    public static bool Motion { get; set; } = true;
    private BubbleWatchViewModel? _vm;
    private DispatcherTimer? _timer;
    private bool _pending;
    private readonly TranslateTransform _sweepAt = new(-140, 0), _slide = new();

    public BubbleWatchView()
    {
        InitializeComponent();
        Body.RenderTransform = _slide;
        Sweep.RenderTransform = new TransformGroup { Children = { new SkewTransform(-20, 0), _sweepAt } };
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVm;
            _vm = DataContext as BubbleWatchViewModel;
            if (_vm != null) _vm.PropertyChanged += OnVm;
            Due();
        };
        // As the Finals board: a detached board stops listening (its model outlives it); it listens again when shown.
        DetachedFromVisualTree += (_, _) => { Finish(); if (_vm != null) _vm.PropertyChanged -= OnVm; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnVm; _vm.PropertyChanged += OnVm; } Due(); };
        LayoutUpdated += (_, _) => Due();
        Lay(false);
        SizeChanged += (_, e) => Lay(e.NewSize.Width < NarrowBelow);
        // H1099 (bug run B16): narrow, what stands under the title follows how tall the title is and whether the night has a banner.
        BwHead.SizeChanged += (_, _) => { if (Narrow) Place(); };
        BwDays.SizeChanged += (_, _) => { if (Narrow) Place(); };
        BwBanner.PropertyChanged += (_, e) => { if (Narrow && e.Property == IsVisibleProperty) Place(); };
        // Wide, the board fits the page as before; narrow, it fills the width and the page scrolls.
        BoardScroll.SizeChanged += (_, _) => FitHeight();
    }

    private void FitHeight() => BoardBox.MaxHeight = Narrow ? double.PositiveInfinity : Math.Max(1, BoardScroll.Bounds.Height);

    /// <summary>H705 (run 524): below this page width (in the page's own units, so 1280 at 130% is about 760) the board is drawn
    /// 800 wide, its columns two by two and the games two by two, so its text stays near full size instead of shrinking to 5–6 px.</summary>
    public const double NarrowBelow = 820;
    public bool Narrow { get; private set; }
    private bool _laid;

    private void Lay(bool narrow)
    {
        if (_laid && narrow == Narrow) return;
        _laid = true; Narrow = narrow;
        Place();
    }

    private void Place()
    {
        bool narrow = Narrow;
        double w = narrow ? 800 : 1280, inner = w - 96;
        // H1099: narrow, the date line has the board's whole width and the days box stands beside the title under it. It used to keep the right
        // of both, and the date ran into it. The rest starts under the title, with no gap kept for a banner that isn't there.
        double head = BwHead.Bounds.Height > 0 ? BwHead.Bounds.Height : 76;
        double dy = narrow ? 30 + head + 10 - 112 : 0;
        Board.Width = w;
        BwHead.Width = narrow ? inner : 860;
        Canvas.SetTop(BwDays, narrow ? 30 + head - (BwDays.Bounds.Height > 0 ? BwDays.Bounds.Height : 66) : 44);   // its foot level with the title's
        BwKicker.TextWrapping = narrow ? Avalonia.Media.TextWrapping.Wrap : Avalonia.Media.TextWrapping.NoWrap;
        BwKicker.TextTrimming = narrow ? Avalonia.Media.TextTrimming.None : Avalonia.Media.TextTrimming.CharacterEllipsis;
        BwBanner.Width = inner;
        Canvas.SetTop(BwBanner, 112 + dy);
        BwBannerText.MaxWidth = narrow ? 470 : 980;
        // Run 562: a stolen bid's banner takes three lines on the narrow board, and the rest moves down with it.
        double tall = !narrow ? 0 : BwBanner.IsVisible ? 18 : -60;
        BwBannerText.MaxLines = narrow ? 3 : 2;
        BwBanner.Height = narrow ? 66 : 48;
        dy += tall;
        Body.Width = narrow ? inner + 16 : 1200;
        Body.Height = narrow ? 644 : 318;
        Canvas.SetTop(Body, 172 + dy);
        BwColumns.Tag = narrow ? 2 : 4;
        BwGames.Tag = narrow ? 2 : 4;
        BwGamesPanel.Width = Body.Width;
        double gamesTop = 172 + dy + Body.Height + 10;
        Canvas.SetTop(BwGamesPanel, gamesTop);
        double footTop = narrow ? gamesTop + 268 : 662;
        Canvas.SetTop(BwFoot, footTop);
        BwFootText.MaxWidth = narrow ? 420 : 900;
        Board.Height = narrow ? footTop + 70 : 720;
        Sweep.Height = Board.Height;
        FitHeight();
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BubbleWatchViewModel.Stamp)) Due();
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
            _sweepAt.X = -140 + Math.Clamp((ms - 100) / 700.0, 0, 1) * (Board.Width + 280);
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
