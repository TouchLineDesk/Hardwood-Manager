using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// Game night's boards (run 513, broadcast package item 3): the tale of the tape and the starting fives over the court before
/// the tip, and the final with the player of the game at the horn. A national game has no studio, by design, but it has the boards (before the tip since run 585, at the half and the horn since run 587),
/// and only with the studio shows on in Settings, as the halftime and postgame desks. The boards are presentation: they never
/// hold the game; Play, Step or Sim to end takes the pregame boards away, and Continue works from the final.
/// </summary>
public sealed partial class LiveGameViewModel
{
    [ObservableProperty] private GameNightViewModel? _gameNight;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(BoardUp), nameof(NightUp))] private bool _pregameUp;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(BoardUp), nameof(NightUp), nameof(BreakVisible))] private bool _finalUp;
    /// <summary>Run 514: the halftime comparison is up (over the halftime desk or card).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(BoardUp), nameof(NightUp), nameof(BreakVisible))] private bool _halfUp;
    /// <summary>A game-night board covers the court.</summary>
    public bool NightUp => (PregameUp || FinalUp || HalfUp) && GameNight != null;
    /// <summary>One of those, or the timeout's whiteboard (run 549).</summary>
    public bool BoardUp => NightUp || WhiteboardUp;
    /// <summary>The break overlay (the desk or the break card) shows unless the final or halftime board is up over it.</summary>
    public bool BreakVisible => ShowBreak && !FinalUp && !HalfUp;
    partial void OnGameNightChanged(GameNightViewModel? oldValue, GameNightViewModel? newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= OnNightBeat;
        if (newValue != null) newValue.PropertyChanged += OnNightBeat;
        OnPropertyChanged(nameof(BoardUp)); OnPropertyChanged(nameof(NightUp)); NotifyNight();
    }
    private void OnNightBeat(object? sender, System.ComponentModel.PropertyChangedEventArgs e) { if (e.PropertyName == nameof(GameNightViewModel.Beat)) NotifyNight(); }
    private void NotifyNight() { OnPropertyChanged(nameof(NightStep)); OnPropertyChanged(nameof(NightNextText)); OnPropertyChanged(nameof(NightCanBack)); OnPropertyChanged(nameof(NightCanNext)); }
    // The board's own controls, read through here so the bar's bindings never meet a null board.
    public string NightStep => GameNight?.Step ?? "";
    /// <summary>The halftime board's "Halftime show" (or the card when the shows give no desk).</summary>
    public string HalfShowText => HalftimeReel != null ? "Halftime show" : "Halftime card";
    public string NightNextText => GameNight?.NextText ?? "";
    public bool NightCanBack => GameNight?.CanBack == true;
    public bool NightCanNext => GameNight?.CanNext == true;
    [RelayCommand] private void NightBack() => GameNight?.BackCommand.Execute(null);
    [RelayCommand] private void NightNext() => GameNight?.NextCommand.Execute(null);
    partial void OnFinalUpChanged(bool value) => UpdateDuck();
    partial void OnHalfUpChanged(bool value) => UpdateDuck();

    /// <summary>The boards are on for this game: the shows are on in Settings.</summary>
    private static bool NightBoards => AppSettings.Current.StudioShow;

    /// <summary>N2 part 2 (run 587): a national game's boards wear the event: its name, the round and what it is for, in the feed's colours. A
    /// group's records leave the strap at the horn (tonight changed them).</summary>
    private GameNightViewModel.EventLook? NationEvent(bool final = false) => !IsNationalGame ? null
        : new(string.Join(" · ", new[] { Night.Slot, final && Hardwood.Core.Season.GameSession.IsRecordChip(NationStakes) ? "" : NationStakes }.Where(x => x.Length > 0)), Look,
            Session.LiveTournamentTitle != null && Session.LiveNational is { } f ? f.Group.ToUpperInvariant() : "");

    /// <summary>Before the tip: the tale of the tape, then the two fives as the engine will start them.</summary>
    private void OpenPregame()
    {
        if (!NightBoards || _live.Period != 0) return;
        try
        {
            GameNight = GameNightViewModel.Pregame(Session, _live.Result, Watching ? null : Us, _live.HomeOnCourt, _live.AwayOnCourt, Numbers ?? new Dictionary<Hardwood.Core.Model.Player, int>(), NationEvent());
            PregameUp = true;
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("LiveGame.PregameBoard", e); GameNight = null; PregameUp = false; }   // a board never stands between the coach and his game
    }

    /// <summary>Play, Step or Sim to end: the pregame boards go away.</summary>
    private void ClosePregame()
    {
        if (!PregameUp) return;
        PregameUp = false;
        if (!FinalUp) GameNight = null;
    }

    /// <summary>Run 514: at halftime, the comparison over the halftime desk (which waits, quiet, behind it) or the card.</summary>
    private void OpenHalf()
    {
        if (!NightBoards) return;
        try
        {
            ClearPop();
            GameNight = GameNightViewModel.HalftimeBoard(_live.Result, NationEvent());
            HalfUp = true;
            HalftimeReel?.Leave();
            OnPropertyChanged(nameof(HalfShowText));
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("LiveGame.HalfBoard", e); GameNight = null; HalfUp = false; }
    }

    /// <summary>Play, Step or the second half: the halftime board goes.</summary>
    private void CloseHalf()
    {
        if (!HalfUp) return;
        HalfUp = false;
        if (!FinalUp && !PregameUp) GameNight = null;
    }

    /// <summary>From the halftime board to the halftime desk (or the break card), which then speaks.</summary>
    [RelayCommand]
    private void ToHalftimeShow()
    {
        HalfUp = false;
        GameNight = null;
        Sheet = -1;
        DeskShown = HalftimeReel != null;
        ShowBreak = true;
        if (DeskUp) HalftimeReel!.Resume();
    }

    /// <summary>From the halftime board straight into the second half.</summary>
    [RelayCommand]
    private void SecondHalf()
    {
        CloseHalf();
        if (!Running && !Complete) PlayPause();
    }

    /// <summary>At the horn: the final over the postgame desk (which waits, quiet, behind it).</summary>
    private void OpenFinal()
    {
        PregameUp = false;
        HalfUp = false;
        ClearPop();
        if (!NightBoards) return;
        try
        {
            GameNight = GameNightViewModel.FinalBoard(Session, _live.Result, Watching ? null : Us, Numbers ?? new Dictionary<Hardwood.Core.Model.Player, int>(), Night, NationEvent(final: true));
            FinalUp = true;
            HalftimeReel?.Leave();
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("LiveGame.FinalBoard", e); GameNight = null; FinalUp = false; }
    }

    /// <summary>"Tip off": the boards go and the game starts.</summary>
    [RelayCommand]
    private void TipOff()
    {
        ClosePregame();
        if (!Running && !Complete) PlayPause();
    }

    /// <summary>"Lineup &amp; tactics" (run 513 review): the pregame boards go and the game waits at 0:00, so the five and the plan
    /// can be set before the tip.</summary>
    [RelayCommand]
    private void SkipBoards()
    {
        ClosePregame();
        Status = Watching ? "Press Play to tip off." : "Set your five and your tactics, then press Play.";
    }

    /// <summary>From the final to the postgame desk (or the final's break card), which then speaks.</summary>
    [RelayCommand]
    private void ToPostgame()
    {
        FinalUp = false;
        // Review: whatever was opened meanwhile, the desk (or the final's card) is what comes up, and only then does it speak.
        Sheet = -1;
        DeskShown = HalftimeReel != null;
        ShowBreak = true;
        if (DeskUp) HalftimeReel!.Resume();
    }
}
