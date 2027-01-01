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
        SizeChanged += (_, e) => { if (e.WidthChanged) SayRoom(); };
        DataContextChanged += (_, _) => SayRoom();
        // The top bar's buttons drop to a second row when they'd otherwise cover the team name (roadmap 1).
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
        if (e.PropertyName == nameof(ViewModels.MainViewModel.CurrentPage)) Avalonia.Threading.Dispatcher.UIThread.Post(FitPage, Avalonia.Threading.DispatcherPriority.Loaded);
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
    /// <summary>H512 (run B6): below this a <see cref="ShortWindow.Grow"/> page's list would show two or three rows, so the page grows to all of it.</summary>
    public const double GrowBelow = 700;

    /// <summary>H512 (run B4): a page that is one scroll area of its own (Home, Board, Program, Tactics, Profile and more) takes the window's height, however
    /// short: with the shell's minimum as well, two scroll bars stood side by side at 1280 px and 130%.</summary>
    private bool PageScrollsItself => Page is { Content: ScrollViewer { VerticalScrollBarVisibility: not Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled } };
    private UserControl? Page => PageHost.Child is ContentControl { Presenter.Child: UserControl page } ? page : null;

    internal void FitPage()
    {
        double seen = PageScroll.Bounds.Height;
        var narrow = _full || Page is not { } page ? ShortWindow.Shell : PageScrollsItself ? ShortWindow.Fit : PageFit.GetShort(page);
        bool grow = narrow == ShortWindow.Grow && seen < GrowBelow;
        double least = _full ? LivePageMinHeight : narrow == ShortWindow.Shell ? MinPageHeight : Page is { } fits && PageFit.GetLeast(fits) is var need and > 0 ? need + PageHost.Padding.Top + PageHost.Padding.Bottom : 0;
        double h = grow ? double.NaN : Math.Max(seen, least), min = grow ? seen : 0;
        if (Math.Abs(PageHost.MinHeight - min) > 0.5) PageHost.MinHeight = min;
        if (double.IsNaN(h) != double.IsNaN(PageHost.Height) || Math.Abs(PageHost.Height - h) > 0.5) PageHost.Height = h;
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
        PhaseLongLine.IsVisible = !big; PhaseShortLine.IsVisible = big;
        // H97 (run 116): a text size changed during a live game folds or opens the assistant then. (Hooked here, not in the
        // view model, so the static event never keeps a closed career's world alive.)
        if (DataContext is ViewModels.MainViewModel vm) vm.Guide.LiveGame(vm.InLiveGame, scale);
        _shown = scale; SayRoom();
    }

    private double _shown = 1;
    /// <summary>Run 598: whether a wide page fits beside the assistant's panel.</summary>
    private void SayRoom() { if (DataContext is ViewModels.MainViewModel vm) vm.Guide.Roomy = Bounds.Width / _shown >= 1400; }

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
