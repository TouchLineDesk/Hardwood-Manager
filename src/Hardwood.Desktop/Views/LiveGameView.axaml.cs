using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Hardwood.Desktop.Views;

/// <summary>
/// The live game (M1 of the 2D match engine, run 148): the court fills the page, with the score bar, the controls, the
/// speeds, the drawers and the commentary bar round it. K23 (run 158): the page tells the court the room those take
/// (<see cref="CourtReserve"/>) and the court fits itself into the rest (MatchCourt.Fit), so nothing covers the floor.
/// </summary>
public partial class LiveGameView : UserControl
{
    /// <summary>The corner panels' width (the controls at the top left, the speeds at the top right).</summary>
    public const double CornerWidth = 236;
    /// <summary>The drawer on the right (box score, play by play, tactics, subs, shots, stats, game flow).</summary>
    public const double DrawerWidth = 440;
    /// <summary>The break card and the HSN desk over the court.</summary>
    public const double BreakWidth = 900;
    /// <summary>Each side's block in the score bar.</summary>
    public const double SideBlockWidth = 150;
    /// <summary>The break card scrolls past this height rather than covering the score bar.</summary>
    public const double BreakCardMax = 420;

    /// <summary>The least width the break overlay takes beside the controls (the desk's stage reads from about here).</summary>
    public const double MinBreakWidth = 620;
    /// <summary>The status line at the right of the commentary bar.</summary>
    public const double StatusWidth = 300;
    /// <summary>Room the commentary bar keeps at the bottom.</summary>
    public const double BottomBar = 64;

    private ViewModels.LiveGameViewModel? _vm;

    public LiveGameView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => { Focus(); WatchWindow(); };
        // M6 (run 153): the crowd goes quiet when the page goes (the game's own Continue closes it too).
        DetachedFromVisualTree += (_, _) => { UnwatchWindow(); _vm?.ReleaseAudio(); };
        RootGrid.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) FitSoon(); };
        foreach (var c in new Control[] { ScoreBar, LeftStack, CommentaryBar, DrawerTabs })
            c.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) FitSoon(); };
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_vm != null) _vm.PropertyChanged -= OnVmChanged;
        var next = DataContext as ViewModels.LiveGameViewModel;
        // Review (run 153): a new page in this view lets the old game's sound go (the detach may come after).
        if (_vm != null && _vm != next) _vm.ReleaseAudio();
        _vm = next;
        if (_vm != null) _vm.PropertyChanged += OnVmChanged;
        Fit();
    }

    private void OnVmChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ViewModels.LiveGameViewModel.ShowBreak) or nameof(ViewModels.LiveGameViewModel.DeskUp) or nameof(ViewModels.LiveGameViewModel.DrawerOpen) or nameof(ViewModels.LiveGameViewModel.ShowDrawerTabs)) Fit();
    }

    /// <summary>M5 (run 152): the speeds (1-4, K) and the drawers (B, P, T, S, H, A, G, O) from the keyboard, except while a
    /// picker or text box has the focus (its own type-to-search keeps the letters).</summary>
    public static string? KeyAction(Avalonia.Input.Key key) => key switch
    {
        Avalonia.Input.Key.D1 => "speed:1", Avalonia.Input.Key.D2 => "speed:2", Avalonia.Input.Key.D3 => "speed:4", Avalonia.Input.Key.D4 => "speed:8",
        Avalonia.Input.Key.K => "speed:key", Avalonia.Input.Key.M => "sound:",
        Avalonia.Input.Key.B => "drawer:0", Avalonia.Input.Key.P => "drawer:1", Avalonia.Input.Key.T => "drawer:2", Avalonia.Input.Key.S => "drawer:3",
        Avalonia.Input.Key.H => "drawer:4", Avalonia.Input.Key.A => "drawer:5", Avalonia.Input.Key.G => "drawer:6", Avalonia.Input.Key.O => "drawer:7",
        _ => null,
    };

    protected override void OnKeyDown(Avalonia.Input.KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || _vm == null || e.KeyModifiers != Avalonia.Input.KeyModifiers.None) return;
        if (e.Source is Avalonia.Visual v && (v is ComboBox or TextBox || v.FindAncestorOfType<ComboBox>() != null || v.FindAncestorOfType<TextBox>() != null)) return;
        if (KeyAction(e.Key) is not { } act) return;
        var (kind, arg) = (act[..act.IndexOf(':')], act[(act.IndexOf(':') + 1)..]);
        if (kind == "speed") _vm.SetSpeedCommand.Execute(arg);
        else if (kind == "sound") _vm.ToggleSoundCommand.Execute(null);
        else _vm.OpenDrawerCommand.Execute(arg);
        e.Handled = true;
    }

    private Window? _window;
    /// <summary>M6: silence while the window is minimised.</summary>
    private void WatchWindow()
    {
        UnwatchWindow();
        _window = TopLevel.GetTopLevel(this) as Window;
        if (_window == null) return;
        _window.PropertyChanged += OnWindowChanged;
        _vm?.SetMinimised(_window.WindowState == WindowState.Minimized);
    }
    private void UnwatchWindow()
    {
        if (_window != null) _window.PropertyChanged -= OnWindowChanged;
        _window = null;
    }
    private void OnWindowChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.WindowStateProperty && _window != null) _vm?.SetMinimised(_window.WindowState == WindowState.Minimized);
    }

    /// <summary>The score bar sits centred in the room right of the controls' column.</summary>
    public static readonly Avalonia.Thickness ScoreMargin = new(CornerWidth + 20, 10, 10, 0);

    /// <summary>Lays the overlays out so none covers another: the break overlay starts under the top row, the drawer under
    /// the score bar, both above the commentary bar; the HSN desk's width follows the height it has (its stage is 16:9).</summary>
    /// <summary>True when the controls' column, the score bar and a drawer can't sit side by side at this width: the
    /// score bar then takes the top row, the controls go under it (the speeds as one button), a drawer takes the width
    /// (the controls step aside while it's open), and the HSN tag leaves the commentary bar.</summary>
    public static bool Compact(double width, double scoreBar) => width < Math.Max(scoreBar, DrawerWidth) + CornerWidth + 40;

    private bool _fitQueued;
    /// <summary>Fit after the layout pass that moved something (changing margins inside a pass left stale measures).</summary>
    private void FitSoon()
    {
        if (_fitQueued) return;
        _fitQueued = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { _fitQueued = false; Fit(); }, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>K23 (run 158): the drawer tabs' column (a 112 px stack in 4 px of padding).</summary>
    public const double TabsWidth = 120;
    /// <summary>The tabs' stack inside its padding.</summary>
    public const double TabsInner = TabsWidth - 8;
    /// <summary>K23: the least room left for the court beside an open drawer while the controls' column stays; below it the
    /// controls step aside for the drawer (Space still plays and pauses), as the compact layout always did. The drawer
    /// itself keeps its width (the box score's names need it).</summary>
    public const double MinCourtBand = 260;

    /// <summary>K23: the open drawer's width at this page width.</summary>
    public static double DrawerWidthFor(double width) => DrawerWidth;

    /// <summary>K23: true when the controls' column must step aside for an open drawer to leave the court room.</summary>
    public static bool StepAside(double width) =>
        width - (CornerWidth + 20) - (TabsWidth + 16) - (DrawerWidthFor(width) + 8) < MinCourtBand;

    /// <summary>The court's reserve (K23): the room the score bar, the controls' column, the tabs, an open drawer and the
    /// commentary bar take, so the floor, its apron and its boards are drawn in what's left and nothing covers them.</summary>
    public static Avalonia.Thickness CourtReserve(double scoreBottom, double commentary, bool leftColumn, bool drawerOpen, double drawerWidth, bool compact)
    {
        // On a compact page the controls' column sits under the score bar, still at the left (review, run 158).
        double left = leftColumn ? CornerWidth + 20 : 12;
        double right = TabsWidth + 16 + (drawerOpen && !compact ? drawerWidth + 8 : 0);
        return new Avalonia.Thickness(left, scoreBottom + 6, right, commentary + 6);
    }

    private void Fit()
    {
        double w = RootGrid.Bounds.Width, h = RootGrid.Bounds.Height;
        if (w <= 0 || h <= 0) return;
        bool compact = Compact(w, ScoreBar.DesiredSize.Width - ScoreBar.Margin.Left - ScoreBar.Margin.Right);   // DesiredSize includes the margin, which compact mode changes
        bool drawerOpen = _vm?.DrawerOpen == true;
        var scoreMargin = compact ? new Avalonia.Thickness(10, 10, 10, 0) : ScoreMargin;
        if (ScoreBar.Margin != scoreMargin) ScoreBar.Margin = scoreMargin;
        var leftMargin = compact ? new Avalonia.Thickness(10, ScoreBar.Bounds.Bottom + 8, 0, 0) : new Avalonia.Thickness(10, 10, 0, 0);
        if (LeftStack.Margin != leftMargin) LeftStack.Margin = leftMargin;
        if (SpeedBar.IsVisible == compact) SpeedBar.IsVisible = !compact;
        if (SpeedCycle.IsVisible != compact) SpeedCycle.IsVisible = compact;
        if (CommentaryTag.IsVisible == compact) CommentaryTag.IsVisible = !compact;
        // The HSN desk wants the width: it takes the controls' corner while it's up (it carries Play on / Continue).
        bool deskUp = _vm?.DeskUp == true;
        // K23: an open drawer docks at the right, beside the court; on a narrow page the controls step aside for it.
        bool stepAside = drawerOpen && (compact || StepAside(w));
        bool showLeft = !stepAside && !deskUp;
        if (LeftStack.IsVisible != showLeft) LeftStack.IsVisible = showLeft;
        // H289 (run 270): while the controls step aside for the drawer, the drawer carries them (the desk has its own).
        bool drawerControls = DrawerCarriesControls(stepAside, deskUp);
        if (DrawerControls.IsVisible != drawerControls) DrawerControls.IsVisible = drawerControls;
        double bottom = Math.Max(BottomBar, CommentaryBar.Bounds.Height) + 8;
        // The break sits beside the controls' column when there's room for the desk there, else under it.
        bool beside = !deskUp && w - CornerWidth - 36 >= MinBreakWidth;
        double top = (beside || !showLeft ? ScoreBar.Bounds.Bottom : Math.Max(LeftStack.Bounds.Bottom, ScoreBar.Bounds.Bottom)) + 8;
        var overlay = new Avalonia.Thickness(beside ? CornerWidth + 20 : 8, top, 8, bottom);
        if (BreakOverlay.Margin != overlay) BreakOverlay.Margin = overlay;
        double drawerWidth = compact ? double.NaN : DrawerWidthFor(w);
        // K23: the tabs stay beside an open drawer, left of it. On a compact page the drawer takes the width, so they step
        // aside while it's open (Close brings them back), as before.
        bool tabsUp = _vm?.ShowDrawerTabs != false && !(compact && drawerOpen);
        if (DrawerTabs.IsVisible != tabsUp) DrawerTabs.IsVisible = tabsUp;
        var drawer = new Avalonia.Thickness(compact ? 8 : 0, ScoreBar.Bounds.Bottom + 8, 8, bottom);
        if (Drawer.Margin != drawer) Drawer.Margin = drawer;
        if (!Drawer.Width.Equals(drawerWidth)) Drawer.Width = drawerWidth;
        var drawerAlign = compact ? Avalonia.Layout.HorizontalAlignment.Stretch : Avalonia.Layout.HorizontalAlignment.Right;
        if (Drawer.HorizontalAlignment != drawerAlign) Drawer.HorizontalAlignment = drawerAlign;
        // K23: the tabs start under the score bar (under the controls' column they ran off the bottom at 130%).
        double tabsTop = ScoreBar.Bounds.Bottom + 8;
        var tabs = new Avalonia.Thickness(0, tabsTop, drawerOpen && !compact ? drawerWidth + 16 : 8, bottom);
        if (DrawerTabs.Margin != tabs) DrawerTabs.Margin = tabs;
        var reserve = CourtReserve(ScoreBar.Bounds.Bottom, Math.Max(BottomBar, CommentaryBar.Bounds.Height), showLeft, drawerOpen, compact ? 0 : drawerWidth, compact);
        if (Match.Reserve != reserve) Match.Reserve = reserve;
        double room = h - top - bottom - 12 - 40;   // the overlay's padding and the desk's title row
        double desk = Math.Min(DeskWidthFor(room), Math.Min(BreakWidth, w - overlay.Left - overlay.Right) - 16);
        if (Math.Abs(HalftimeSet.MaxWidth - desk) > 1) HalftimeSet.MaxWidth = desk;
        double card = Math.Max(120, h - top - bottom - 16);
        if (Math.Abs(BreakCard.MaxHeight - card) > 1) BreakCard.MaxHeight = card;
    }

    /// <summary>H289 (run 270): the open drawer shows the game's controls when the controls' column has stepped aside for
    /// it, unless the HSN desk is up (it carries Play on and Continue itself).</summary>
    public static bool DrawerCarriesControls(bool stepAside, bool deskUp) => stepAside && !deskUp;

    /// <summary>The desk's width for the height it may take: its 16:9 stage over about 130 px of controls (as run 143 sized it).</summary>
    public static double DeskWidthFor(double height) => Math.Clamp((height - 150) * 16 / 9, 300, 760);
}
