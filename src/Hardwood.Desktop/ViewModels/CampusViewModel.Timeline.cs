using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// Visual run V13 (`danny-campus-dec24`, slice 2): the campus through your years (<see cref="CampusTimeline"/>: a slider, Play and Today) and a look round another program's campus, from its team page or before an away game. Nothing can be built on
/// a past day or on somebody else's campus.
/// </summary>
public sealed partial class CampusViewModel
{
    private readonly Team? _visit; private IReadOnlyList<CampusFrame> _frames = Array.Empty<CampusFrame>(); private bool _setting;

    public bool Visiting => _visit != null;
    public bool Own => _visit == null;
    public string PageName => _visit == null ? "Campus" : _visit.FullName;
    [RelayCommand] private void Back() => Shell.GoBack();

    [ObservableProperty] private double _frameAt;
    [ObservableProperty] private double _frameMax = 1;
    [ObservableProperty] private string _frameTitle = "";
    [ObservableProperty] private string _frameLine = "";
    [ObservableProperty] private string _frameNote = "";
    [ObservableProperty] private bool _playing;
    public bool HasFrameNote => FrameNote.Length > 0;
    public bool HasTimeline => _visit == null && _frames.Count > 1;
    /// <summary>The picture shows a day gone by.</summary>
    public bool Past => HasTimeline && Index < _frames.Count - 1;
    private int Index => Math.Clamp((int)Math.Round(FrameAt), 0, Math.Max(0, _frames.Count - 1));
    public string PlayLabel => Playing ? "Pause" : "Play";
    partial void OnPlayingChanged(bool value) => OnPropertyChanged(nameof(PlayLabel));
    partial void OnFrameNoteChanged(string value) => OnPropertyChanged(nameof(HasFrameNote));
    partial void OnFrameAtChanged(double value) { if (!_setting) ShowFrame(); }

    /// <summary>A new timeline, standing at today.</summary>
    private void SetFrames(CampusTimeline? line)
    {
        _setting = true; _frames = line?.Frames ?? Array.Empty<CampusFrame>(); FrameMax = Math.Max(1, _frames.Count - 1); FrameAt = _frames.Count - 1 > 0 ? _frames.Count - 1 : 0; _setting = false; _shown = Index;
        FrameNote = string.Join(" ", new[] { line?.Note ?? "", _frames.Count > 1 && _frames[^1].Read.Look != CampusLook.Plain ? _frames[^1].Read.NewOpen ? "Earlier seasons are drawn with today's look." : "Earlier seasons are drawn with today's look and arena name." : "" }.Where(x => x.Length > 0)); if (_frames.Count > 0) (FrameTitle, FrameLine) = (_frames[^1].Title, _frames[^1].Line);
        OnPropertyChanged(nameof(HasTimeline)); OnPropertyChanged(nameof(Past)); TellCustomize();
    }

    private int _shown; private bool _nightNow;
    private void ShowFrame()
    {
        if (!HasTimeline || Index == _shown) return;
        // A past day is seen by day; today comes back at the hour it was left.
        bool left = _shown == _frames.Count - 1; _shown = Index; if (left) { _nightNow = Night; Night = false; } else if (!Past) Night = _nightNow;
        var f = _frames[Index]; var t = Session.HumanTeam; OnPropertyChanged(nameof(Past)); if (Past) Customizing = false; TellCustomize(); (FrameTitle, FrameLine) = (f.Title, f.Line); Reply = "";
        if (f.Now) { Show(f.Read, t); return; }
        Read = f.Read; Headline = ""; NextLine = $"Arena level {f.Read.Arena}, practice gym level {f.Read.Gym}, {(f.Read.Center == 0 ? "no academic center yet" : $"academic center level {f.Read.Center}")}." + (f.Read.Pending is { } k0 ? $" {ProgramBuilding.Name(k0)} level {LevelOf(f.Read, k0) + 1} was going up." : "") + LifeLine(f.Read).Replace("There is a parade", "There was a parade");
        var n = new List<CampusNumber>();
        if (f.Read.Record is { } w && w.W + w.L > 0) n.Add(new($"{w.W}-{w.L}", "Record", "That season"));
        if (f.Season is { } x)
        {
            n.Add(new(x.Rank is { } k ? $"No. {k}" : "Unranked", "Top 25", $"The last poll. No. {x.PrestigeRank} in the country by prestige")); n.Add(new($"{x.Seats:N0}", "Seats", f.Read.ArenaName));
            if (x.Crowd > 0) n.Add(new($"{x.Fill * 100:0}%", "Full, on average", $"Home games that season: {x.Crowd:N0} a night"));
        }
        else n.Add(new($"{f.Read.Seats:N0}", "Seats", f.Read.ArenaName));
        Numbers = n; Hang(f.Read, t); Card();
    }

    /// <summary>From the start when it stands at today; day by day it goes on from where it is.</summary>
    [RelayCommand]
    private void Play()
    {
        if (!HasTimeline) return;
        if (Playing) { Playing = false; return; }
        Picked = null; if (Past) Night = false; else FrameAt = 0; Playing = true;
    }

    /// <summary>The next stop while it plays (the page's timer calls it); it stops at today.</summary>
    public void Tick() { if (!Playing) return; if (Past) FrameAt = Index + 1; if (!Past) Playing = false; }

    [RelayCommand] private void ToToday() { Playing = false; FrameAt = FrameMax; }

    private void RefreshVisit(GameSession s, Team t)
    {
        IsOpen = s.IsCollegeProgram(t); SetFrames(null);
        if (!IsOpen) { Headline = "There is no campus to see here."; Read = null; Card(); return; }
        var r = CampusRead.Of(s, t); if (_day != s.Today) { Night = r.Tonight; _day = s.Today; }
        Show(r, t);
    }

    /// <summary>The picked building's card with nothing to press: its level then, or theirs.</summary>
    private void LookOnly(CampusSpot spot, CampusRead r)
    {
        int level = spot switch { CampusSpot.Arena => r.Arena, CampusSpot.Practice => r.Gym, _ => r.Center }, max = spot == CampusSpot.Center ? Academics.MaxCenter : 5;
        CardName = spot == CampusSpot.Arena ? r.ArenaName : NameOf(spot); CardLevel = level == 0 ? "Not built yet" : $"Level {level} of {max}" + (r.Pending == (spot switch { CampusSpot.Arena => FacilityKind.Arena, CampusSpot.Practice => FacilityKind.Practice, _ => null }) && r.Pending != null ? $", level {level + 1} going up" : "");
        CardText = spot == CampusSpot.Arena ? $"{r.Seats:N0} seats." : spot == CampusSpot.Practice ? "Where the players train." : "Where the players study.";
        Pips = Enumerable.Range(0, max).Select(i => i < level ? SquadHeaderModel.Gold : Track).ToList(); HasBuild = false; CanBuild = false; CardReason = ""; BuildCommand.NotifyCanExecuteChanged();
    }
}
