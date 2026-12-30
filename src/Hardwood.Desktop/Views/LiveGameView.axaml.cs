using Avalonia.Controls;
using Avalonia.VisualTree;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.Views;

/// <summary>
/// The live game. Run 355 (Danny's match-night mock-up, "Live court"): the score bug and controls on top, the court and its
/// momentum strip on the left, one panel on the right. Nothing overlaps the floor except a sheet or the break, which take
/// the court's place while they're up.
/// </summary>
public partial class LiveGameView : UserControl
{
    /// <summary>The break card and the HSN desk.</summary>
    public const double BreakWidth = 900;
    /// <summary>The break card scrolls past this height.</summary>
    public const double BreakCardMax = 420;
    /// <summary>The momentum strip's height: fixed (two lines of commentary), so the court never resizes as the lines change.</summary>
    public const double StripHeight = 54;
    /// <summary>The stands kept round the floor: room for the student section behind the right basket.</summary>
    public static readonly Avalonia.Thickness Stands = new(40, 12, 40, 12);
    /// <summary>Below this page width the controls go under the score bug.</summary>
    public const double OneRowFrom = 1435;
    /// <summary>Below this page width (130% text with the assistant opened by hand) the timeouts and fouls go under the score
    /// bug too, the network tag steps aside, the panel narrows and the strip keeps only the commentary, smaller.</summary>
    public const double TightBelow = 860;
    public const double PanelWidth = 320, TightPanelWidth = 286;
    /// <summary>Run 542: the shouts' panel, and the least court both side panels may leave; with less, one shows at a time.</summary>
    public const double RailWidth = 250, LeastCourt = 560;
    /// <summary>Run 542: with this much room across a line of commentary fits on one line, so the strip is that high; and where
    /// height is what limits the court, the stands above and below it are thinner.</summary>
    public const double SlimStripFrom = 1200, SlimStripHeight = 40;
    public static readonly Avalonia.Thickness SlimStands = new(40, 4, 40, 4);
    /// <summary>H808 (run 544): where height limits a court this narrow, the strip gives up height for it: the slim strip, with two
    /// smaller lines of commentary. Full court drew the same court as the panel's view at 1280 px and 130% text.</summary>
    public const double SqueezedText = 13, SqueezedGap = 4, StripGap = 10;
    /// <summary>The status line keeps two lines' room, so the court never resizes as its words change.</summary>
    public const double StatusHeight = 32;
    /// <summary>Below this page width the controls leave out the box score, the shot charts and the game flow.</summary>
    public const double DockSheetsFrom = 1400;
    /// <summary>Run 547: and below this one the game flow alone, so Call a play leaves the status line its room (G and the Stats tab open it).</summary>
    public const double DockFlowFrom = 1560;
    /// <summary>Run 543: below this page width the crowd's volume slider steps aside for the quick controls.</summary>
    public const double SliderFrom = 1150;
    /// <summary>Run 545: a man on the bench row, the button for the rest of them, and the least room the assistant's line needs beside them.</summary>
    public const double ChipWidth = 118, MoreWidth = 40, LeastTip = 470;
    /// <summary>Below this strip width the momentum bars step aside for the commentary (the run stays).</summary>
    public const double BarsFrom = 820;

    private static readonly Avalonia.Media.IBrush DeskBack = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(0xFF0F1318), CardBack = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(0xF20F1318);

    /// <summary>Run 549: how tall a play is drawn on the timeout's whiteboard: smaller on a low page, so the men are on it too.</summary>
    public static readonly Avalonia.StyledProperty<double> SketchHeightProperty = Avalonia.AvaloniaProperty.Register<LiveGameView, double>(nameof(SketchHeight), 200);
    public double SketchHeight { get => GetValue(SketchHeightProperty); set => SetValue(SketchHeightProperty, value); }
    /// <summary>What the whiteboard needs besides the drawings: its head, its two lines, the plays' words and a row of men. (Run 561: the least was 48; with
    /// wordier plays the men were cut by a line at 1280 px and 130% text.)</summary>
    public const double WhiteWords = 375, LeastSketch = 34, MostSketch = 200;

    private ViewModels.LiveGameViewModel? _vm;
    private double _sinceHeight;   // H819 (run 558): how tall the counts were when last shown

    public LiveGameView()
    {
        InitializeComponent();
        // Review (run 355): Sub in rebuilds the bench rows, the pressed button with them; the page keeps the keys.
        foreach (var x in new Control[] { BenchChipRow, TipButton }) x.AddHandler(Button.ClickEvent, (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => Focus()));
        BenchList.AddHandler(Button.ClickEvent, (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => Focus()));
        AttachedToVisualTree += (_, _) => { Focus(); WatchWindow(); };
        // M6 (run 153): the crowd goes quiet when the page goes (the game's own Continue closes it too).
        DetachedFromVisualTree += (_, _) => { UnwatchWindow(); _vm?.ReleaseAudio(); };
        // Run 543: a click on a player opens the control about him; a click on the floor closes it.
        Match.PointerPressed += (_, e) =>
        {
            if (_vm == null || !e.GetCurrentPoint(Match).Properties.IsLeftButtonPressed) return;
            if (Match.PlayerAt(e.GetPosition(Match)) is { } p) _vm.PickOnCourt(p); else _vm.CloseQuickCommand.Execute(null);
            e.Handled = true; Focus();
        };
        PixelMatch.PointerPressed += (_, e) =>   // visual run V1: the same on the pixel court
        {
            if (_vm == null || !e.GetCurrentPoint(PixelMatch).Properties.IsLeftButtonPressed) return;
            if (PixelMatch.PlayerAt(e.GetPosition(PixelMatch)) is { } p) _vm.PickOnCourt(p); else _vm.CloseQuickCommand.Execute(null);
            e.Handled = true; Focus();
        };
        // The pressed choice goes away with the card: the page keeps the keys.
        Whiteboard.AddHandler(Button.ClickEvent, (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => Focus()));
        QuickList.AddHandler(Button.ClickEvent, (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => Focus()));
        RootGrid.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) FitSoon(); };
        ControlsDock.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) FitSoon(); };
        foreach (var row in new Control[] { PlayRow, ViewRow, ScoreBug }) row.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) FitSoon(); };
        ScoreBar.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) FitSoon(); };
        foreach (var part in new Control[] { WhitePage, WhiteBody, QuickPage, QuickList, QuickSinceBox }) part.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) FitSoon(); };   // H848 (run 552), H819 (run 558)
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
        if (e.PropertyName is nameof(ViewModels.LiveGameViewModel.ShowBreak) or nameof(ViewModels.LiveGameViewModel.DeskUp) or nameof(ViewModels.LiveGameViewModel.BoardUp)
            or nameof(ViewModels.LiveGameViewModel.RailShown) or nameof(ViewModels.LiveGameViewModel.PanelShown) or nameof(ViewModels.LiveGameViewModel.ControlsShown)
            or nameof(ViewModels.LiveGameViewModel.SubWaiting) or nameof(ViewModels.LiveGameViewModel.TimeoutWaiting)) Fit();
        // Run 514: a run or a milestone opens with the team-colour replay wipe across the court.
        if (e.PropertyName == nameof(ViewModels.LiveGameViewModel.WipeTick) && _vm != null) CourtWipe.Play(_vm.WipeA, _vm.WipeB);
    }

    /// <summary>M5 (run 152): the speeds (1-4, K) and the tabs and sheets (T calls, S subs, A stats, P plays; B box, H shots, G flow) from the keyboard, except while a
    /// picker or text box has the focus (its own type-to-search keeps the letters).</summary>
    public static string? KeyAction(Avalonia.Input.Key key) => key switch
    {
        Avalonia.Input.Key.D1 => "speed:1", Avalonia.Input.Key.D2 => "speed:2", Avalonia.Input.Key.D3 => "speed:4", Avalonia.Input.Key.D4 => "speed:8",
        Avalonia.Input.Key.K => "speed:key", Avalonia.Input.Key.M => "sound:",
        Avalonia.Input.Key.T => "open:calls", Avalonia.Input.Key.S => "open:subs", Avalonia.Input.Key.A => "open:stats", Avalonia.Input.Key.P => "open:plays",
        Avalonia.Input.Key.D => "open:matchups", Avalonia.Input.Key.V => "view:",
        Avalonia.Input.Key.B => "open:box", Avalonia.Input.Key.H => "open:shots", Avalonia.Input.Key.G => "open:flow",
        _ => null,
    };

    protected override void OnKeyDown(Avalonia.Input.KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || _vm == null || e.KeyModifiers != Avalonia.Input.KeyModifiers.None) return;
        if (e.Source is Avalonia.Visual v && (v is ComboBox or TextBox || v.FindAncestorOfType<ComboBox>() != null || v.FindAncestorOfType<TextBox>() != null)) return;
        if (KeyAction(e.Key) is not { } act) return;
        if (_vm.BoardUp && act.StartsWith("open:")) return;   // run 513 review: no sheet opened unseen under a game-night board
        var (kind, arg) = (act[..act.IndexOf(':')], act[(act.IndexOf(':') + 1)..]);
        if (kind == "speed") _vm.SetSpeedCommand.Execute(arg);
        else if (kind == "view") { if (!_vm.BoardUp && !_vm.DeskUp) _vm.NextViewCommand.Execute(null); }
        else if (kind == "sound") _vm.ToggleSoundCommand.Execute(null);
        else _vm.OpenCommand.Execute(arg);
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

    private bool _fitQueued;
    /// <summary>Fit after the layout pass that moved something (changing margins inside a pass left stale measures).</summary>
    private void FitSoon()
    {
        if (_fitQueued) return;
        _fitQueued = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { _fitQueued = false; Fit(); }, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    private static void Place(Control c, int row, int col, int span, Avalonia.Thickness margin)
    {
        if (Grid.GetRow(c) != row) Grid.SetRow(c, row);
        if (Grid.GetColumn(c) != col) Grid.SetColumn(c, col);
        if (Grid.GetColumnSpan(c) != span) Grid.SetColumnSpan(c, span);
        if (c.Margin != margin) c.Margin = margin;
    }

    private void Fit()
    {
        double w = RootGrid.Bounds.Width, h = RootGrid.Bounds.Height;
        if (w <= 0 || h <= 0) return;
        bool stacked = w < OneRowFrom, tight = w < TightBelow;
        // Run 542: a long slot line widens the bug, and the shot clock sits beside it: first the network's tag steps aside, then the
        // timeouts and fouls go under the bug. (Read from parts these two choices don't change, so they can't flip back and forth.)
        double bug = 28 + ScoreBug.DesiredSize.Width + 12 + ShotClockBox.Width + 12 + BugInfo.Width;
        bool network = !tight && bug + 12 + Math.Max(NetworkBug.Height * 1.35, CompetitionTag.DesiredSize.Width) <= w;
        bool under = tight || bug + 12 + CompetitionTag.DesiredSize.Width > w;
        // A page this narrow has the sidebar and the assistant open, which a game folds: only the bug itself fits.
        bool clock = 28 + CompetitionTag.DesiredSize.Width + 12 + ScoreBug.DesiredSize.Width + 12 + ShotClockBox.Width <= w;
        if (ShotClockBox.IsVisible != clock) ShotClockBox.IsVisible = clock;
        Place(BugInfo, under ? 1 : 0, under ? 0 : 1, under ? 4 : 1, new Avalonia.Thickness(under ? 0 : 12, under ? 5 : 0, 0, 0));
        Place(BugPopCard, under ? 1 : 0, under ? 0 : 1, under ? 4 : 2, new Avalonia.Thickness(under ? 0 : 12, under ? 5 : 0, 0, 0));
        Place(ScoreButtons, under ? 2 : stacked ? 1 : 0, stacked ? 0 : 3, stacked ? 4 : 1, new Avalonia.Thickness(0, stacked ? 5 : 0, 0, 0));
        if (NetworkBug.IsVisible != network) NetworkBug.IsVisible = network;   // the competition's mark stays
        if (RunTextBlock.IsVisible == tight) RunTextBlock.IsVisible = !tight;
        // Run 357: on a small court his card is the question and the two buttons (the why is on Do it's tooltip).
        if (CallWhy.IsVisible == stacked) CallHead.IsVisible = CallWhy.IsVisible = !stacked;
        double panel = tight ? TightPanelWidth : PanelWidth;
        if (_vm != null) { _vm.Cramped = !_vm.Watching && w - RailWidth - panel < LeastCourt; _vm.Narrow = w < SliderFrom; }
        bool rail = _vm?.RailShown == true, side = _vm?.PanelShown != false;
        double court = w - (rail ? RailWidth : 0) - (side ? panel : 0);
        if (BenchPanel.Width != panel) BenchPanel.Width = panel;
        double roomH = h - ScoreBar.Bounds.Height - (ControlsDock.IsVisible ? ControlsDock.Bounds.Height : 0);
        double ScaleWith(double strip) => MatchCourt.Fit(new Avalonia.Size(court, roomH - strip), SlimStands).Scale;
        bool squeezed = court < SlimStripFrom && ScaleWith(SlimStripHeight + SqueezedGap) > ScaleWith(StripHeight + StripGap) + 0.05;
        bool slim = court >= SlimStripFrom || squeezed;
        double stripHeight = slim ? SlimStripHeight : StripHeight, gap = squeezed ? SqueezedGap : StripGap;
        double words = tight ? 12 : squeezed ? SqueezedText : 15;
        if (CommentaryText.FontSize != words) CommentaryText.FontSize = words;
        if (CommentaryBar.Margin.Bottom != gap) { CommentaryBar.Margin = new Avalonia.Thickness(14, 0, 14, gap); OpenControls.Margin = new Avalonia.Thickness(0, 0, 14, gap); }
        if (CommentaryBar.Height != stripHeight) CommentaryBar.Height = stripHeight;
        double courtH = roomH - stripHeight - gap;
        var stands = MatchCourt.Fit(new Avalonia.Size(court, courtH), SlimStands).Scale > MatchCourt.Fit(new Avalonia.Size(court, courtH), Stands).Scale + 0.05 ? SlimStands : Stands;
        if (Match.Reserve != stands) Match.Reserve = stands;
        bool bars = court - 28 >= BarsFrom;
        if (MomentumBlock.IsVisible != bars) MomentumBlock.IsVisible = bars;
        // Run 359: the studio desk takes the whole page below the score bug, as drawn (it carries Back to the game and Continue
        // itself): what's under it is hidden, not drawn behind it.
        bool deskUp = _vm?.DeskUp == true, wide = deskUp;
        int span = wide ? 3 : 1, first = wide ? 0 : 1;
        if (Grid.GetColumnSpan(BreakOverlay) != span) Grid.SetColumnSpan(BreakOverlay, span);
        if (Grid.GetColumn(BreakOverlay) != first) Grid.SetColumn(BreakOverlay, first);
        // Run 513: a game-night board covers the court and the panel; they're hidden under it, not drawn behind it.
        bool board = _vm?.BoardUp == true;
        double sketch = Math.Clamp(h - ScoreBar.Bounds.Height - WhiteWords, LeastSketch, MostSketch);
        // H848 (run 552): with the men on it too, and at large text, the words take more: the drawings give up what is missing.
        if (_vm?.WhiteboardUp == true && WhiteBody.DesiredSize.Height > 0 && WhitePage.Bounds.Height > 0)
        {
            double drawn = Math.Min(SketchHeight, WhitePlayList.GetVisualDescendants().OfType<Controls.PlaySketch>().Select(x => x.Bounds.Height).DefaultIfEmpty(SketchHeight).Max());
            if (drawn > 0) sketch = Math.Clamp(drawn + WhitePage.Bounds.Height - WhiteBody.DesiredSize.Height, LeastSketch, sketch);
        }
        if (Math.Abs(SketchHeight - sketch) > 1) SketchHeight = sketch;
        void Show(Control c, bool on) { if (c.IsVisible != on) c.IsVisible = on; }
        Show(BenchPanel, side && !wide && !board);
        Show(ShoutRail, rail && !wide && !board);
        Show(ControlsDock, _vm?.ControlsShown != false && !wide && !board);
        Show(ViewRow, !wide && !board);
        // Under the score bug the two rows of buttons share a line when they fit on it as they are now.
        bool share = PlayRow.DesiredSize.Width + ViewRow.DesiredSize.Width + ScoreButtons.Spacing <= w - 28 - 2;
        ScoreButtons.Orientation = stacked && share ? Avalonia.Layout.Orientation.Horizontal : Avalonia.Layout.Orientation.Vertical;
        // The controls keep to one row, so the court keeps its height: on a narrower page the sheets' buttons step aside (they are
        // on the Stats tab and on B, H and G); only a tight page has the status line over them.
        bool oneRow = !tight;
        Show(DockSheets, w >= DockSheetsFrom || _vm?.Watching == true);   // W1 (run 583): with no coach's buttons they have the room
        Show(DockFlow, w >= DockFlowFrom || _vm?.Watching == true);
        Show(SoundSlider, w >= SliderFrom);   // M and the button still mute it
        // On a narrow page a sub or a timeout waiting takes room: Cancel sub stands in for Sub (a click on a player still opens it).
        bool sub = _vm?.SubWaiting == true, waits = w < SliderFrom && (sub || _vm?.TimeoutWaiting == true);
        Show(DockSub, w >= SliderFrom || !sub); Show(BreaksHolder, !waits);
        // Run 547: Call a play took the room the status line's longest words need there; the tick box's tooltip has the rest of its name.
        // The buttons also sit closer together, so they fit and the line keeps about the width it had.
        bool close = w < SliderFrom;
        if (DockCalls.Classes.Contains("close") != close) { DockCalls.Classes.Set("close", close); DockCalls.Spacing = DockCoach.Spacing = close ? 2 : 4; }
        string breaks = w < SliderFrom ? "Breaks" : "Stop at breaks";
        if (!Equals(BreaksBox.Content, breaks)) BreaksBox.Content = breaks;
        // Run 545: as many of the bench as leave the assistant's line its room.
        if (_vm != null) _vm.BenchRoom = Math.Max(1, (int)((w - 28 - 14 - Math.Min(LeastTip, w * 0.47) - MoreWidth) / (ChipWidth + 4)));
        double quick = Math.Max(160, courtH - 8);
        if (Math.Abs(QuickCard.MaxHeight - quick) > 1) QuickCard.MaxHeight = quick;
        // H819 (run 558): at large text the counts hid half of the choices. They show only when both fit.
        if (QuickSinceBox.IsVisible && QuickSinceBox.Bounds.Height > 0) _sinceHeight = QuickSinceBox.Bounds.Height;
        if (_vm?.QuickOpen == true && QuickPage.Extent.Height > 0)
        {
            double others = QuickCard.Bounds.Height - QuickPage.Bounds.Height - (QuickSinceBox.IsVisible ? QuickSinceBox.Bounds.Height : 0);
            Show(QuickSinceBox, others + QuickPage.Extent.Height + _sinceHeight <= quick + 1);
        }
        Place(StatusBox, 0, oneRow ? 1 : 0, oneRow ? 1 : 3, new Avalonia.Thickness(oneRow ? 14 : 0, 0, oneRow ? 14 : 0, oneRow ? 0 : 5));
        Place(DockCalls, oneRow ? 0 : 1, 0, 1, default);
        Place(DockPlay, oneRow ? 0 : 1, 2, 1, default);
        if (CourtSide.IsVisible == board) CourtSide.IsVisible = !board;
        if (StripRow.IsVisible == deskUp) StripRow.IsVisible = !deskUp;
        bool buttons = !(wide && stacked);
        if (ScoreButtons.IsVisible != buttons) ScoreButtons.IsVisible = buttons;
        double strip = deskUp ? 8 : stripHeight + 14;
        var margin = deskUp ? default : new Avalonia.Thickness(8, 8, 8, strip);
        if (BreakOverlay.Margin != margin) BreakOverlay.Margin = margin;
        double bodyH = Math.Max(120, h - ScoreBar.Bounds.Height - (ControlsDock.IsVisible ? ControlsDock.Bounds.Height : 0)), bodyW = wide ? w : court;
        double room = bodyH - 8 - strip - 12 - 40;   // the margins, the overlay's padding and the desk's title row
        double most = deskUp ? double.PositiveInfinity : BreakWidth;
        if (BreakOverlay.MaxWidth != most) BreakOverlay.MaxWidth = most;
        // The desk's page is opaque from edge to edge: no court or stands behind it.
        BreakOverlay.HorizontalAlignment = deskUp ? Avalonia.Layout.HorizontalAlignment.Stretch : Avalonia.Layout.HorizontalAlignment.Center;
        BreakOverlay.VerticalAlignment = deskUp ? Avalonia.Layout.VerticalAlignment.Stretch : Avalonia.Layout.VerticalAlignment.Center;
        BreakOverlay.Background = deskUp ? DeskBack : CardBack;
        double desk = Math.Max(300, bodyW - 16 - 24);
        desk = Math.Min(desk, StudioDeskView.PictureFor(room, false) + StudioDeskView.Gap + StudioDeskView.RailWidth);
        if (Math.Abs(HalftimeSet.Room - room) > 1) HalftimeSet.Room = room;
        if (!(Math.Abs(HalftimeSet.Width - desk) <= 1)) HalftimeSet.Width = desk;
        double card = Math.Max(120, bodyH - 8 - strip - 16);
        if (Math.Abs(BreakCard.MaxHeight - card) > 1) BreakCard.MaxHeight = card;
    }
}
