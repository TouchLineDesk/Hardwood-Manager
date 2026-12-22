using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// Game night's boards (run 513, broadcast package item 3): the tale of the tape and the starting fives over the court before
/// the tip, and the final with the player of the game at the horn. Club games only (a national game has no studio, by design),
/// and only with the studio shows on in Settings, as the halftime and postgame desks. The boards are presentation: they never
/// hold the game; Play, Step or Sim to end takes the pregame boards away, and Continue works from the final.
/// </summary>
public sealed partial class LiveGameViewModel
{
    [ObservableProperty] private GameNightViewModel? _gameNight;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(BoardUp))] private bool _pregameUp;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(BoardUp), nameof(BreakVisible))] private bool _finalUp;
    /// <summary>A game-night board covers the court.</summary>
    public bool BoardUp => (PregameUp || FinalUp) && GameNight != null;
    /// <summary>The break overlay (the desk or the break card) shows unless the final board is up over it.</summary>
    public bool BreakVisible => ShowBreak && !FinalUp;
    partial void OnGameNightChanged(GameNightViewModel? value) => OnPropertyChanged(nameof(BoardUp));

    /// <summary>The boards are on for this game: a club game with the shows on.</summary>
    private bool NightBoards => !IsNationalGame && AppSettings.Current.StudioShow;

    /// <summary>Before the tip: the tale of the tape, then the two fives as the engine will start them.</summary>
    private void OpenPregame()
    {
        if (!NightBoards || _live.Period != 0) return;
        try
        {
            GameNight = GameNightViewModel.Pregame(Session, _live.Result, Us, _live.HomeOnCourt, _live.AwayOnCourt, Numbers ?? new Dictionary<Hardwood.Core.Model.Player, int>());
            PregameUp = true;
        }
        catch (Exception) { GameNight = null; PregameUp = false; }   // a board never stands between the coach and his game
    }

    /// <summary>Play, Step or Sim to end: the pregame boards go away.</summary>
    private void ClosePregame()
    {
        if (!PregameUp) return;
        PregameUp = false;
        if (!FinalUp) GameNight = null;
    }

    /// <summary>At the horn: the final over the postgame desk (which waits, quiet, behind it).</summary>
    private void OpenFinal()
    {
        PregameUp = false;
        if (!NightBoards) return;
        try
        {
            GameNight = GameNightViewModel.FinalBoard(Session, _live.Result, Us, Numbers ?? new Dictionary<Hardwood.Core.Model.Player, int>());
            FinalUp = true;
            HalftimeReel?.Leave();
        }
        catch (Exception) { GameNight = null; FinalUp = false; }
    }

    /// <summary>"Tip off": the boards go and the game starts.</summary>
    [RelayCommand]
    private void TipOff()
    {
        ClosePregame();
        if (!Running && !Complete) PlayPause();
    }

    /// <summary>From the final to the postgame desk (or the final's break card), which then speaks.</summary>
    [RelayCommand]
    private void ToPostgame()
    {
        FinalUp = false;
        HalftimeReel?.Resume();
    }
}
