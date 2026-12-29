using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Visual run V1: which picture of the match is up, the discs (as always, unless he chose otherwise) or the pixel people, and whether the pixel camera follows the ball. Kept in the app's settings, never in a
/// save. The two draw the same frame, so changing over in the middle of a play changes nothing else (but the benches are on the other side of the floor, so a huddle or a sub already on his way finishes where he was going).</summary>
public sealed partial class LiveGameViewModel
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(DiscView), nameof(PixelNight), nameof(PixelPeople), nameof(PixelScores))] private bool _pixelView = AppSettings.Current.PixelMatch;
    partial void OnPixelViewChanged(bool value) { if (!value) { SkipMoment(); PixelHonour = null; } if (AppSettings.Current.PixelMatch == value) return; AppSettings.Current.PixelMatch = value; AppSettings.Current.Save(); }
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
    partial void OnMatchFrameChanged(Hardwood.Core.Presentation.ChoreoFrame? value) { NoteFive(value); if (_live.Complete && !_peopleAtEnd) { _peopleAtEnd = true; if (PixelView) ReadPeople(); } if (PixelPace == Rate) return; PixelPace = Rate; OnPropertyChanged(nameof(PixelPace)); }

    /// <summary>Visual run V11: who was on the floor in which trip, kept in either view, so the bench is right when the pixel one is opened in the middle of a game.</summary>
    private readonly Dictionary<Hardwood.Core.Model.Player, int> _lastOn = new(); private int _notedTrip = -1;
    private void NoteFive(Hardwood.Core.Presentation.ChoreoFrame? f) { if (f?.Script is not { Input: { Events.Count: > 0 } input } || input.Index == _notedTrip) return; _notedTrip = input.Index; foreach (var p in f.Who) _lastOn[p] = input.Index; }

    private Hardwood.Core.Presentation.CourtPeople? _pixelPeople; private bool _peopleAtEnd;
    /// <summary>Visual run V7: who is captain, who is hot, who has been on and (once the game is over) who was hurt. Read as each trip begins, before the engine plays it, so it is never ahead of the picture.</summary>
    public Hardwood.Core.Presentation.CourtPeople? PixelPeople { get { if (_pixelPeople == null && PixelView) ReadPeople(); return _pixelPeople; } }
    partial void OnCourtEnergyChanged(IReadOnlyDictionary<Hardwood.Core.Model.Player, double>? value) { if (PixelView) ReadPeople(); else _pixelPeople = null; }
    private void ReadPeople()
    {
        var r = _live.Result; var was = _pixelPeople;
        _pixelPeople = Hardwood.Core.Presentation.CourtPeople.Read(HomeTeam, AwayTeam, r.Plays.Take(_playsShown).ToList(), r.Home.Lines.Concat(r.Away.Lines), r.Injuries, Session.Today, _live.Complete && r.Plays.Count > 0 ? r.Plays[^1] : null) with { LastOn = new Dictionary<Hardwood.Core.Model.Player, int>(_lastOn) };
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

    private Hardwood.Core.Presentation.NightScores? _pixelScores; private bool _scoresRead;
    /// <summary>Visual run V19: the night's other games in this league, for the board in the building (the day has played them; the board gives each as it stood after your last period). None in a national game, as on the page's own line of scores.</summary>
    public Hardwood.Core.Presentation.NightScores? PixelScores
    {
        get
        {
            if (_scoresRead || !PixelView) return _pixelScores; _scoresRead = true;
            try { if (!IsNationalGame) _pixelScores = Session.ScoresTonight(HomeTeam, AwayTeam, _played); } catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("PixelScores", e); }
            return _pixelScores;
        }
    }

    /// <summary>Visual run V18: the career mark the pop-up under the score bug has just told, for the building to celebrate: only while the pixel view is up, so a view opened later doesn't tell it late. It is over by itself; the next pop-up doesn't cut it short, a break, a step or the discs do.</summary>
    [ObservableProperty] private Hardwood.Desktop.PixelArt.PixelHonour? _pixelHonour;
    partial void OnPopChanged(Hardwood.Core.Presentation.BugPop? value) { if (PixelView && HonourOf(value) is { } mark) PixelHonour = mark; }
    /// <summary>"10,000 CAREER POINTS" and the name under it, taken apart; null for any other pop-up.</summary>
    public static Hardwood.Desktop.PixelArt.PixelHonour? HonourOf(Hardwood.Core.Presentation.BugPop? p)
    {
        if (p is not { Kind: Hardwood.Core.Presentation.BugPopKind.Milestone, Mark: { } m }) return null;
        return new(m.Threshold.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), m.Lower ? $"{m.Stat} {m.Where}".ToUpperInvariant() : $"CAREER {m.Stat.ToUpperInvariant()}", m.Name.ToUpperInvariant(), p.Home);
    }
}
