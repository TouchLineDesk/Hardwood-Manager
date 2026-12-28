using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Visual run V1: which picture of the match is up, the discs (as always, unless he chose otherwise) or the pixel people, and whether the pixel camera follows the ball. Kept in the app's settings, never in a
/// save. The two draw the same frame, so changing over in the middle of a play changes nothing else (but the benches are on the other side of the floor, so a huddle or a sub already on his way finishes where he was going).</summary>
public sealed partial class LiveGameViewModel
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(DiscView), nameof(PixelNight), nameof(PixelPeople))] private bool _pixelView = AppSettings.Current.PixelMatch;
    partial void OnPixelViewChanged(bool value) { if (!value) SkipMoment(); if (AppSettings.Current.PixelMatch == value) return; AppSettings.Current.PixelMatch = value; AppSettings.Current.Save(); }
    public bool DiscView => !PixelView;
    /// <summary>The Filters list's two buttons (one way, as on the Settings page).</summary>
    [RelayCommand] private void ChoosePicture(string which) => PixelView = which == "pixel";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PixelCameraLabel))] private bool _pixelWhole = AppSettings.Current.PixelWhole;
    partial void OnPixelWholeChanged(bool value) { if (AppSettings.Current.PixelWhole == value) return; AppSettings.Current.PixelWhole = value; AppSettings.Current.Save(); }
    /// <summary>What the button on the court does.</summary>
    public string PixelCameraLabel => PixelWhole ? "Follow the ball" : "Whole court";
    [RelayCommand] private void TogglePixelCamera() => PixelWhole = !PixelWhole;

    /// <summary>Visual run V6: the speed of play, for the crowd's own clock. (Key moments changes it from one trip to the next, so it is read with each frame.)</summary>
    public double PixelPace { get; private set; } = 1;
    partial void OnMatchFrameChanged(Hardwood.Core.Presentation.ChoreoFrame? value) { if (_live.Complete && !_peopleAtEnd) { _peopleAtEnd = true; if (PixelView) ReadPeople(); } if (PixelPace == Rate) return; PixelPace = Rate; OnPropertyChanged(nameof(PixelPace)); }

    private Hardwood.Core.Presentation.CourtPeople? _pixelPeople; private bool _peopleAtEnd;
    /// <summary>Visual run V7: who is captain, who is hot, who has been on and (once the game is over) who was hurt. Read as each trip begins, before the engine plays it, so it is never ahead of the picture.</summary>
    public Hardwood.Core.Presentation.CourtPeople? PixelPeople { get { if (_pixelPeople == null && PixelView) ReadPeople(); return _pixelPeople; } }
    partial void OnCourtEnergyChanged(IReadOnlyDictionary<Hardwood.Core.Model.Player, double>? value) { if (PixelView) ReadPeople(); else _pixelPeople = null; }
    private void ReadPeople()
    {
        var r = _live.Result; var was = _pixelPeople;
        _pixelPeople = Hardwood.Core.Presentation.CourtPeople.Read(HomeTeam, AwayTeam, r.Plays.Take(_playsShown).ToList(), r.Home.Lines.Concat(r.Away.Lines), r.Injuries, Session.Today, _live.Complete && r.Plays.Count > 0 ? r.Plays[^1] : null);
        if (_peopleAtEnd && was != null) _pixelPeople = was with { Hurt = _pixelPeople.Hurt, End = _pixelPeople.End };   // (the box is a trip ahead by then)
        OnPropertyChanged(nameof(PixelPeople));
    }

    /// <summary>The day of the game, for how old everybody looks.</summary>
    public DateOnly PixelDay => Session.Today;

    private Hardwood.Core.Presentation.ArenaNight? _pixelNight;
    /// <summary>Visual run V2: who is in the building tonight (read once, when the pixel view first asks). A test's game with no session to read has a plain house.</summary>
    public Hardwood.Core.Presentation.ArenaNight? PixelNight
    {
        get
        {
            if (_pixelNight != null || !PixelView || FloorDress == null) return _pixelNight;
            try { return _pixelNight = Hardwood.Core.Presentation.ArenaNight.For(Session, HomeTeam, AwayTeam, CollegeGameNow ? Session.World.College?.GameOn(Us.Id, Session.Today) : null, FloorDress); }
            catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("PixelNight", e); return null; }
        }
    }
}
