using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Hardwood.Desktop.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnCardKeys, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        ApplyScale(UiScale.Current);
        UiScale.Changed += ApplyScale;
        // Run 369: 150% and 175% need a wide window; a narrower one shows the biggest size that fits.
        SizeChanged += (_, e) => { if (e.WidthChanged && _asked > UiScale.Always) ApplyScale(_asked); };
        // The top bar's buttons drop to a second row when they'd otherwise cover the team name (roadmap 1).
        // H396 (run 422): before the buttons drop, the grey lines under the club and the record trim (FitTopLines).
        TopBar.LayoutUpdated += (_, _) => FitTopLines();
        _topReflow = Controls.Reflow.Watch(TopBar, TopLeft, TopRight);
        PageScroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == BoundsProperty) FitPage();
        };
        // H560 (run 422): at 1280/130% the last menu item (Awards) was half drawn above Main menu; the rows tighten first.
        NavScroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ExtentProperty || e.Property == ScrollViewer.ViewportProperty) FitNav();
        };
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVmChanged;
            _vm = DataContext as ViewModels.MainViewModel;
            if (_vm != null) _vm.PropertyChanged += OnVmChanged;
            FitLive();
        };
    }

    private ViewModels.MainViewModel? _vm;
    private void OnVmChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        // H495 (run 371): a page opens at its top. The shell's scroll kept the last page's offset (the Inbox scrolls to its message).
        if (e.PropertyName == nameof(ViewModels.MainViewModel.CurrentPage)) PageScroll.Offset = default;
        if (e.PropertyName is nameof(ViewModels.MainViewModel.InLiveGame) or nameof(ViewModels.MainViewModel.MatchDay)) FitLive();
    }

    /// <summary>M1 (run 148): a live game takes the whole page: the sidebar folds away (it is locked during a game anyway)
    /// and the page loses its padding, so the court fills the window as in Football Manager's match view.</summary>
    public const double LivePageMinHeight = 540;
    private bool _live, _full;
    private void FitLive()
    {
        bool live = _vm?.InLiveGame == true, full = live || _vm?.MatchDay == true;   // run 353: the Pre-game page is full width too
        if (live == _live && Sidebar.IsVisible == !full) return;
        _live = live; _full = full;
        Sidebar.IsVisible = !full;
        ShellGrid.ColumnDefinitions[0].Width = new GridLength(full ? 0 : 210);
        PageHost.Padding = new Thickness(live ? 0 : 16);
        FitPage();
    }

    /// <summary>H396 (run 422): the widest and narrowest the top bar's grey lines (the stage, the next game) are drawn.</summary>
    public const double TopLineWidth = 320, TopLineFloor = 150;
    /// <summary>H396 (run 422): a long league line ("Latvian-Estonian Basketball League · regular season") pushed the buttons
    /// onto a second row at 1280 px. The stage line, then the next-game line, trim (tooltips keep the whole line) until both
    /// halves fit with room to spare, and widen again when there's room; only then do the buttons drop.</summary>
    private void FitTopLines()
    {
        double bar = TopBar.Bounds.Width;
        if (bar <= 0 || !TopBar.IsEffectivelyVisible) return;
        double over = TopLeft.DesiredSize.Width + TopRight.DesiredSize.Width - TopRight.Margin.Left - TopRight.Margin.Right + 24 - bar;
        if (over > -10)
        {
            double cut = over + 10;
            foreach (var line in new[] { PhaseLine, NextLine })
            {
                double now = Math.Min(line.MaxWidth, line.DesiredSize.Width), to = Math.Max(TopLineFloor, now - cut);
                if (to < line.MaxWidth - 0.5) { cut -= Math.Max(0, now - to); line.MaxWidth = to; }   // review: a line under the floor saves nothing
                if (cut <= 0) break;
            }
        }
        else if (over < -30)
        {
            double room = -over - 30;
            foreach (var line in new[] { NextLine, PhaseLine })
            {
                double to = Math.Min(TopLineWidth, line.MaxWidth + room);
                if (to > line.MaxWidth + 0.5) { room -= to - line.MaxWidth; line.MaxWidth = to; }
                if (room <= 0) break;
            }
        }
    }

    /// <summary>H560 (run 422): what tight rows take off each menu row's height (padding 8 → 4 top and bottom).</summary>
    public const double NavTightSaving = 8;
    /// <summary>Layout check (H560): whether the menu's rows are tightened to fit.</summary>
    public bool NavTight => NavScroll.Classes.Contains("tightNav");
    private void FitNav()
    {
        bool tight = NavTight;
        int rows = NavScroll.GetVisualDescendants().OfType<Button>().Count(b => b.Classes.Contains("nav") && b.IsVisible);
        double loose = NavScroll.Extent.Height + (tight ? rows * NavTightSaving : 0);
        bool want = NavScroll.Viewport.Height > 0 && loose > NavScroll.Viewport.Height + 0.5;
        if (want != tight) NavScroll.Classes.Set("tightNav", want);
    }

    private readonly Controls.Reflow _topReflow;
    /// <summary>Layout check (H97): whether the top bar's buttons have dropped to a second row.</summary>
    public bool TopBarStacked => _topReflow.Stacked;
    /// <summary>Layout check (H97): the widths the top bar's two halves ask for, and the bar's own width.</summary>
    public (double left, double right, double bar) TopBarWidths => (TopLeft.DesiredSize.Width, TopRight.DesiredSize.Width, TopBar.Bounds.Width);

    /// <summary>The shortest a page gets (in layout units, before the text-size scale); below this it scrolls.</summary>
    public const double MinPageHeight = 760;

    private void FitPage()
    {
        double h = Math.Max(PageScroll.Bounds.Height, _full ? LivePageMinHeight : MinPageHeight);
        if (Math.Abs(PageHost.Height - h) > 0.5 || double.IsNaN(PageHost.Height)) PageHost.Height = h;
    }

    /// <summary>The text and interface size from Settings, applied to everything in the window.</summary>
    public void ApplyScale(double scale)
    {
        _asked = scale;
        scale = UiScale.Fit(scale, Bounds.Width > 0 ? Bounds.Width : Width);
        ScaleRoot.LayoutTransform = UiScale.Transform(scale);
        bool big = UiScale.Clamp(scale) >= BigTextScale;
        ScaleRoot.Classes.Set("bigText", big);   // H60: smaller tab headers at big text
        // H97 (run 116): the top bar compacts at big text before it wraps to a second row: an icon-only Assistant toggle
        // (its tooltip stays), "Watch", no ball mark and tighter spacing. Set here rather than by descendant styles, which
        // would attach a class watcher to every control in the window.
        TopMark.IsVisible = !big;
        WatchLong.IsVisible = !big; WatchShort.IsVisible = big;
        AssistantLabel.IsVisible = !big;
        TopLeft.Spacing = big ? 12 : 18;
        TopRight.Spacing = big ? 4 : 6;   // run 318: 6 at 100% (Cedevita at 1280 px was 4 px over)
        ContinueButton.MinWidth = big ? 96 : 150;
        // H332/H278 (run 318): at 1280 px and 130% the bar still wrapped onto two rows on every career (left about 310 +
        // right about 718 of 957). The short forms below take about 170 off the right half; the long ones are tooltips.
        JobLong.IsVisible = !big; JobShortText.IsVisible = big;
        DateLong.IsVisible = !big; DateShortText.IsVisible = big;
        ContinueLong.IsVisible = !big; ContinueShortText.IsVisible = big;
        SimWeekButton.Content = big ? "Week" : "Sim week";
        NextGameButton.Content = big ? "Next" : "Next game";
        // H396 (run 422): a new text size decides the top bar's rows afresh (the width kept from 100% kept a 130% bar stacked).
        _topReflow?.Reset();
        // H97 (run 116): a text size changed during a live game folds or opens the assistant then. (Hooked here, not in the
        // view model, so the static event never keeps a closed career's world alive.)
        if (DataContext is ViewModels.MainViewModel vm) vm.Guide.LiveGame(vm.InLiveGame, scale);
    }

    private double _asked = 1;

    /// <summary>From this text size the tab headers shrink so they stay on one row (H60).</summary>
    public const double BigTextScale = 1.15;

    /// <summary>Layout check: how many pixels the two halves of the top bar overlap (0 when they don't).</summary>
    public double TopBarOverlap()
    {
        if (!TopLeft.IsEffectivelyVisible || !TopRight.IsEffectivelyVisible) return 0;
        var l = TopLeft.TranslatePoint(new Point(TopLeft.Bounds.Width, 0), this);
        var r = TopRight.TranslatePoint(new Point(0, 0), this);
        if (l == null || r == null) return 0;
        // Stacked on two rows: no overlap possible.
        if (r.Value.Y >= TopLeft.TranslatePoint(new Point(0, TopLeft.Bounds.Height), this)!.Value.Y) return 0;
        return Math.Max(0, l.Value.X - r.Value.X);
    }

    /// <summary>Run 342: a click on the dimmed page around the profile card closes it (a click on the card itself doesn't).</summary>
    private void OnPlayerCardScrim(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (e.Source is Avalonia.Visual v && (ReferenceEquals(v, PlayerCardHost) || PlayerCardHost.IsVisualAncestorOf(v)))
            return;
        e.Handled = true;
        // The second press of a double-click on a name (a table row's "open his page") lands here; let it through.
        if (_vm == null || (DateTime.UtcNow - _vm.PlayerCardOpenedAt).TotalMilliseconds < 500) return;
        _vm.ClosePlayerCard();
    }

    /// <summary>Run 342: Esc closes the profile card, before any page's own Esc (a tunnelling handler, so the live game's
    /// drawer binding doesn't take it first).</summary>
    private void OnCardKeys(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key == Avalonia.Input.Key.Escape && _vm?.HasPlayerCard == true) { _vm.ClosePlayerCard(); e.Handled = true; }
    }

    /// <summary>Closing the window saves the career first (D74 B, #635).</summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        (DataContext as ViewModels.MainViewModel)?.SaveOnLeave();
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        UiScale.Changed -= ApplyScale;
        base.OnClosed(e);
    }
}
