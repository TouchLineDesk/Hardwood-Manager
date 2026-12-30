using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// The pre-game studio show (Danny's design, #446, D53 B; part 1): opens before a game you watch, in the studio of the channel that has it,
/// then tips off into the live game. "Skip the show" (remembered in the settings) goes straight to the game.
/// </summary>
public sealed partial class StudioShowViewModel : PageViewModel
{
    private readonly GameSimulator.LiveGame? _live;
    private readonly List<GameResult> _played;
    public StudioShow Show { get; }
    public override string Title => "Pre-game show";

    public StudioShowViewModel(MainViewModel shell, GameSimulator.LiveGame? live, List<GameResult> played, StudioShow? show = null) : base(shell)
    {
        _live = live; _played = played;
        Show = show ?? Session.BuildStudioShow(live!.Result.Home.Team, live.Result.Away.Team);
        // The picks are on the record once the national desk's show airs before the game itself.
        if (live != null && Session.NationalDeskOn(Show.Home, Show.Away, Show.Date)) Session.LockStudioPicks(Show);
        Reel = new DeskReelViewModel(Session.StudioPregame(Show), Show.Away, Show.Home, "Pregame", Hardwood.Desktop.Audio.StudioSpeech.ForShows());
    }

    /// <summary>The show on its set, one line at a time (run 359: the channel's own studio, as drawn).</summary>
    public DeskReelViewModel Reel { get; }
    /// <summary>"New York at Boston · Tue, Jan 19 · 7:30 PM ET · TD Garden".</summary>
    public string DayLine => string.Join(" · ", new[] { $"{DeskReelViewModel.Head(Show.Away, Show.Home)} {(Show.Neutral ? "v" : "at")} {DeskReelViewModel.Head(Show.Home, Show.Away)}", Show.Date.ToString("ddd, MMM d"), Show.TipTime, Show.Venue }.Where(x => x != ""));
    public bool CanTipOff => _live is { Complete: false };   // run 584: Back from the box score comes here with the game over
    public string GoText => CanTipOff ? "Tip off" : "Back";

    public bool SkipShow
    {
        get => !AppSettings.Current.StudioShow;
        set { AppSettings.Current.StudioShow = !value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }

    public override void Refresh() { OnPropertyChanged(nameof(CanTipOff)); OnPropertyChanged(nameof(GoText)); }

    [RelayCommand]
    public void TipOff()
    {
        Reel.StopAutorun(); Reel.Silence();
        if (!CanTipOff) { Shell.GoBack(); return; }
        Shell.CurrentPage = new LiveGameViewModel(Shell, _live!, _played);
    }

    /// <summary>Play the game without watching it and go to the box score.</summary>
    [RelayCommand]
    public void SimGame()
    {
        Reel.StopAutorun(); Reel.Silence();
        if (!CanTipOff) { Shell.GoBack(); return; }
        _live!.Finish();
        if (Shell.OpenWatch(_live, _played)) return;   // W1 (run 583)
        Session.FinishLiveDay(_live, _played);
        Shell.AfterTick();
        Shell.ShowBoxScore(_live.Result);
    }
}
