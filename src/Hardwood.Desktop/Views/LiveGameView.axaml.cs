using Avalonia.Controls;
using Avalonia.VisualTree;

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
    public const double OneRowFrom = 1260;
    /// <summary>Below this page width (130% text with the assistant opened by hand) the timeouts and fouls go under the score
    /// bug too, the network tag steps aside, the panel narrows and the strip keeps only the commentary, smaller.</summary>
    public const double TightBelow = 860;
    public const double PanelWidth = 320, TightPanelWidth = 286;
    /// <summary>Below this strip width the momentum bars step aside for the commentary (the run stays).</summary>
    public const double BarsFrom = 820;

    private static readonly Avalonia.Media.IBrush DeskBack = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(0xFF0F1318), CardBack = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(0xF20F1318);

    private ViewModels.LiveGameViewModel? _vm;

    public LiveGameView()
    {
        InitializeComponent();
        // Review (run 355): Sub in rebuilds the bench rows, the pressed button with them; the page keeps the keys.
        BenchList.AddHandler(Button.ClickEvent, (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => Focus()));
        AttachedToVisualTree += (_, _) => { Focus(); WatchWindow(); };
        // M6 (run 153): the crowd goes quiet when the page goes (the game's own Continue closes it too).
        DetachedFromVisualTree += (_, _) => { UnwatchWindow(); _vm?.ReleaseAudio(); };
        RootGrid.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) FitSoon(); };
        ScoreBar.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) FitSoon(); };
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
        if (e.PropertyName is nameof(ViewModels.LiveGameViewModel.ShowBreak) or nameof(ViewModels.LiveGameViewModel.DeskUp) or nameof(ViewModels.LiveGameViewModel.BoardUp)) Fit();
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
        Place(BugInfo, tight ? 1 : 0, tight ? 0 : 1, tight ? 4 : 1, new Avalonia.Thickness(tight ? 0 : 12, tight ? 5 : 0, 0, 0));
        Place(ScoreButtons, tight ? 2 : stacked ? 1 : 0, stacked ? 0 : 3, stacked ? 4 : 1, new Avalonia.Thickness(0, stacked ? 5 : 0, 0, 0));
        if (NetworkBug.IsVisible == tight) NetworkBug.IsVisible = !tight;   // the competition's mark stays
        if (RunTextBlock.IsVisible == tight) RunTextBlock.IsVisible = !tight;
        CommentaryText.FontSize = tight ? 12 : 15;
        // Run 357: on a small court his card is the question and the two buttons (the why is on Do it's tooltip).
        if (CallWhy.IsVisible == stacked) CallHead.IsVisible = CallWhy.IsVisible = !stacked;
        double panel = tight ? TightPanelWidth : PanelWidth, court = w - panel;
        if (Body.ColumnDefinitions[1].Width.Value != panel) Body.ColumnDefinitions[1].Width = new GridLength(panel);
        bool bars = court - 28 >= BarsFrom;
        if (MomentumBlock.IsVisible != bars) MomentumBlock.IsVisible = bars;
        // Run 359: the studio desk takes the whole page below the score bug, as drawn (it carries Back to the game and Continue
        // itself): what's under it is hidden, not drawn behind it.
        bool deskUp = _vm?.DeskUp == true, wide = deskUp;
        int span = wide ? 2 : 1;
        if (Grid.GetColumnSpan(BreakOverlay) != span) Grid.SetColumnSpan(BreakOverlay, span);
        // Run 513: a game-night board covers the court and the panel; they're hidden under it, not drawn behind it.
        bool board = _vm?.BoardUp == true;
        if (BenchPanel.IsVisible == (wide || board)) BenchPanel.IsVisible = !(wide || board);
        if (CourtSide.IsVisible == board) CourtSide.IsVisible = !board;
        if (StripRow.IsVisible == deskUp) StripRow.IsVisible = !deskUp;
        bool buttons = !(wide && stacked);
        if (ScoreButtons.IsVisible != buttons) ScoreButtons.IsVisible = buttons;
        double strip = deskUp ? 8 : StripHeight + 14;
        var margin = deskUp ? default : new Avalonia.Thickness(8, 8, 8, strip);
        if (BreakOverlay.Margin != margin) BreakOverlay.Margin = margin;
        double bodyH = Math.Max(120, h - ScoreBar.Bounds.Height), bodyW = wide ? w : court;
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
