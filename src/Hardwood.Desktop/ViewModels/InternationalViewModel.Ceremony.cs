using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.International;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 434: one team in a pot or a group on the draw view.</summary>
public sealed partial class DrawTeamRow : ObservableObject
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string Rank { get; init; } = "";
    /// <summary>In a pot: already drawn (dimmed). In a group: the team just drawn (gold).</summary>
    [ObservableProperty] private bool _done;
    public double Fade => Done ? 0.35 : 1.0;
    public IBrush NameBrush => Done ? Drawn.Amber : Drawn.Ink;
    partial void OnDoneChanged(bool value) { OnPropertyChanged(nameof(Fade)); OnPropertyChanged(nameof(NameBrush)); }
}

/// <summary>Run 434: a pot or a group card on the draw view.</summary>
public sealed partial class DrawCardRow : ObservableObject
{
    public string Head { get; init; } = "";
    public ObservableCollection<DrawTeamRow> Teams { get; } = new();
    [ObservableProperty] private string _tag = "";
    [ObservableProperty] private IBrush _edge = Drawn.Line;
}

/// <summary>Run 434: one player of the all-tournament five on the ceremony view.</summary>
public sealed record CeremonyPlayerRow(string Code, string Name, string Nation, string Line, bool Mvp);

/// <summary>
/// Run 434 (Danny's queue `danny-queue-428-437-dec14`): the live group draw and the medal ceremony. The draw view shows the pots
/// by world rank and fills the groups one team at a time (Continue), naming the group of death once the last team is out; it
/// reads the saved draw before a tournament and the record after it. The ceremony is the medal board (run 538: the groups' tables and
/// the podium), the MVP and the all-tournament five of any tournament played; it opens by itself the first time the page is shown after a new one.
/// </summary>
public sealed partial class InternationalViewModel
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowMain))] private bool _showDraw;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowMain))] private bool _showCeremony;

    // The draw
    [ObservableProperty] private bool _hasDraw;
    [ObservableProperty] private bool _hasUpcomingDraw;
    [ObservableProperty] private string _upcomingDrawLine = "";
    [ObservableProperty] private string _drawTitle = "";
    [ObservableProperty] private string _drawLine = "";
    [ObservableProperty] private string _drawNext = "";
    [ObservableProperty] private string _drawDeath = "";
    [ObservableProperty] private string _drawPick = "";
    [ObservableProperty] private bool _drawMore;
    [ObservableProperty] private bool _drawMany;
    public ObservableCollection<DrawCardRow> DrawPots { get; } = new();
    public ObservableCollection<DrawCardRow> DrawGroups { get; } = new();
    private List<TournamentDraw> _draws = new();
    private int _drawAt, _drawShown;

    // The ceremony
    [ObservableProperty] private bool _hasCeremony;
    [ObservableProperty] private string _ceremonyTitle = "";
    [ObservableProperty] private string _ceremonyLine = "";
    [ObservableProperty] private string _ceremonyPick = "";
    [ObservableProperty] private bool _ceremonyMany;
    [ObservableProperty] private CeremonyPlayerRow? _ceremonyMvp;
    /// <summary>Run 538: the HSN board of the tournament shown.</summary>
    public MedalBoardModel Board { get; } = new();
    public ObservableCollection<CeremonyPlayerRow> CeremonyFive { get; } = new();
    private List<WorldCupRecord> _ceremonies = new();
    private int _ceremonyAt;
    private WorldCupRecord? _ceremonyAuto;

    private void HideViews() { CeremonyDone(); ShowWorld = false; Picking = false; ShowFederation = false; ShowDraw = false; ShowCeremony = false; ShowHistory = false; }

    /// <summary>The page's draw and ceremony lists (on every refresh), and the ceremony's first showing.</summary>
    private void BuildDrawsAndCeremonies()
    {
        var s = Session;
        _draws = s.UpcomingDraws().Concat(s.PlayedDraws()).ToList();
        HasDraw = _draws.Count > 0;
        var up = s.UpcomingDraws();
        HasUpcomingDraw = up.Count > 0;
        UpcomingDrawLine = up.Count == 0 ? "" : string.Join(" · ", up.Select(d => d.DeathGroup is var g && g >= 0
            ? $"{d.Short}: {WorldCup.GroupName(g)} is the group of death" : d.Short));
        // Review: a refresh (a day played with the page open) keeps the draw or ceremony shown, found again by name.
        if (ShowDraw)
        {
            int i = _drawShownKey == null ? -1 : _draws.FindIndex(d => d.Key == _drawShownKey);
            if (i >= 0) { int shown = _drawShown; OpenDrawAt(i); _drawShown = shown; UpdateDraw(); } else ShowDraw = false;
        }
        _ceremonies = s.CeremonyRecords();
        HasCeremony = _ceremonies.Count > 0;
        if (ShowCeremony)
        {
            int i = _ceremonyShown == null ? -1 : _ceremonies.IndexOf(_ceremonyShown);
            // Run 538: seen only if the page was on screen: opening the page fills it more than once before anyone sees it.
            if (ReferenceEquals(Shell.CurrentPage, this)) CeremonyDone();
            var auto = _ceremonyAuto;
            _ceremonyAuto = null;
            if (i >= 0) OpenCeremonyAt(i, null); else ShowCeremony = false;
            _ceremonyAuto = auto;
        }
        // After a new tournament's final, the ceremony comes first, on the page's own view (not over a call-up or the
        // federation); it counts as seen once closed.
        if (!_backing && !Picking && !ShowFederation && !ShowWorld && s.UnseenCeremony() is { } fresh && !(ShowCeremony && (fresh == _ceremonyHeld || fresh == _ceremonyAuto)))
        {
            OpenCeremonyAt(_ceremonies.IndexOf(fresh));
            _ceremonyAuto = fresh;
        }
    }

    private string? _drawShownKey;
    private WorldCupRecord? _ceremonyShown;

    /// <summary>The ceremony that opened by itself is seen once the coach moves off it.</summary>
    private void CeremonyDone()
    {
        if (_ceremonyAuto is { } r && ShowCeremony) Session.MarkCeremonySeen(r);
        _ceremonyAuto = null;
    }

    [RelayCommand] private void OpenDraw() => OpenDrawAt(0);
    /// <summary>The ceremony of the tournament shown on the latest-tournament card (review: not the newest of any kind).</summary>
    [RelayCommand] private void OpenCeremony() => OpenCeremonyAt(LatestMajor);
    [RelayCommand] private void OpenGroupTables() => OpenCeremonyAt(LatestMajor, true);
    private int LatestMajor => Session.World.International.Majors.LastOrDefault() is { } rec && _ceremonies.IndexOf(rec) is var i && i >= 0 ? i : 0;
    /// <summary>Run 538: a summer message's link: the ceremony of its tournament.</summary>
    public void OpenCeremonyOf(string title)
    {
        int i = _ceremonies.FindIndex(r => r.Title == title);
        if (i < 0 || _ceremonyAuto == _ceremonies[i]) return;   // that one has just opened by itself
        // Review: another tournament's ceremony opened by itself on the way here and nobody saw it: it stays unseen, for the next visit.
        _ceremonyHeld = _ceremonyAuto;
        _ceremonyAuto = null;
        OpenCeremonyAt(i);
    }
    /// <summary>Run 538: an unseen ceremony that waits while the one a message opened is on screen.</summary>
    private WorldCupRecord? _ceremonyHeld;
    [RelayCommand] private void PrevDraw() => OpenDrawAt(_drawAt - 1);
    [RelayCommand] private void NextDraw() => OpenDrawAt(_drawAt + 1);
    [RelayCommand] private void PrevCeremony() { CeremonyDone(); OpenCeremonyAt(_ceremonyAt - 1); }
    [RelayCommand] private void NextCeremony() { CeremonyDone(); OpenCeremonyAt(_ceremonyAt + 1); }

    /// <summary>The ceremony and draw of the tournament shown on the latest-tournament card.</summary>
    [RelayCommand] private void OpenCupDraw()
    {
        if (Session.World.International.Majors.LastOrDefault() is { } rec && _draws.FindIndex(d => d.Title == rec.Title) is var i && i >= 0) OpenDrawAt(i);
        else OpenDrawAt(0);
    }

    private void OpenDrawAt(int i)
    {
        if (_draws.Count == 0) return;
        _drawAt = (i % _draws.Count + _draws.Count) % _draws.Count;
        HideViews();
        var d = _draws[_drawAt];
        _drawShownKey = d.Key;
        bool upcoming = Session.UpcomingDraws().Contains(d);
        DrawTitle = $"{d.Title} · the draw";
        DrawLine = $"Drawn {d.Day.ToString("MMM d, yyyy", Inv)} · {d.Host} · {Drawn.Plural(d.Groups.Count, "group")} of {d.Groups.Max(g => g.Count)}, "
                   + $"{Drawn.Plural(d.Pots.Count, "pot")} by world rank" + (upcoming ? " · the tournament plays these groups" : "");
        DrawMany = _draws.Count > 1;
        DrawPick = DrawMany ? $"{_drawAt + 1} of {_draws.Count}" : "";
        DrawPots.Clear(); DrawGroups.Clear();
        for (int p = 0; p < d.Pots.Count; p++)
        {
            var card = new DrawCardRow { Head = $"POT {p + 1}" };
            foreach (var c in d.Pots[p]) card.Teams.Add(new DrawTeamRow { Code = c, Name = d.NameOf(c), Rank = d.RankOf(c) > 0 ? $"#{d.RankOf(c)}" : "" });
            DrawPots.Add(card);
        }
        for (int g = 0; g < d.Groups.Count; g++) DrawGroups.Add(new DrawCardRow { Head = WorldCup.GroupName(g).ToUpperInvariant() });
        _drawShown = 0;
        UpdateDraw();
        ShowDraw = true;
    }

    /// <summary>Continue: the next team out of its pot into its group.</summary>
    [RelayCommand] private void DrawStep() { if (_draws.Count == 0) return; _drawShown++; UpdateDraw(); }
    [RelayCommand] private void DrawAll() { if (_draws.Count == 0) return; _drawShown = int.MaxValue; UpdateDraw(); }
    [RelayCommand] private void DrawAgain() => OpenDrawAt(_drawAt);

    private void UpdateDraw()
    {
        if (_drawAt >= _draws.Count) return;
        var d = _draws[_drawAt];
        var steps = d.Steps;
        _drawShown = Math.Min(_drawShown, steps.Count);
        foreach (var g in DrawGroups) { g.Teams.Clear(); g.Tag = ""; g.Edge = Drawn.Line; }
        var drawn = new HashSet<string>();
        for (int i = 0; i < _drawShown; i++)
        {
            var st = steps[i];
            drawn.Add(st.Code);
            DrawGroups[st.Group].Teams.Add(new DrawTeamRow { Code = st.Code, Name = d.NameOf(st.Code), Rank = d.RankOf(st.Code) > 0 ? $"#{d.RankOf(st.Code)}" : "", Done = i == _drawShown - 1 });
        }
        foreach (var pot in DrawPots) foreach (var t in pot.Teams) t.Done = drawn.Contains(t.Code);
        DrawMore = _drawShown < steps.Count;
        string mine = Session.NationalJobState.Code ?? "";
        if (DrawMore)
        {
            var next = steps[_drawShown];
            DrawNext = $"Next: pot {next.Pot + 1} into {WorldCup.GroupName(next.Group)} ({_drawShown} of {steps.Count} drawn)";
            DrawDeath = "";
        }
        else
        {
            DrawNext = $"All {steps.Count} drawn.";
            int death = d.DeathGroup;
            if (death >= 0) { DrawGroups[death].Tag = "GROUP OF DEATH"; DrawGroups[death].Edge = Drawn.RedBar; }
            int yours = mine == "" ? -1 : d.Groups.FindIndex(g => g.Contains(mine));
            if (yours >= 0 && yours != death) DrawGroups[yours].Edge = Drawn.GoldLine;
            DrawDeath = death < 0 ? "" : $"The group of death: {d.GroupLine(death)}."
                        + (yours >= 0 ? $" {d.NameOf(mine)} are in {WorldCup.GroupName(yours)}." : "");
        }
    }

    /// <param name="groups">Run 538: true opens the board on a group table; null keeps the tab of a tournament already shown.</param>
    private void OpenCeremonyAt(int i, bool? groups = false)
    {
        if (_ceremonies.Count == 0) return;
        _ceremonyAt = (i % _ceremonies.Count + _ceremonies.Count) % _ceremonies.Count;
        HideViews();
        var rec = _ceremonies[_ceremonyAt];
        _ceremonyShown = rec;
        CeremonyTitle = $"{rec.Title} · groups and medals";
        CeremonyLine = $"{Hardwood.Core.International.FibaCalendar.HostText(rec.Host, "", " · ")}{rec.Dates} · {Drawn.Plural(rec.Teams.Count, "team")}";
        CeremonyMany = _ceremonies.Count > 1;
        CeremonyPick = CeremonyMany ? $"{_ceremonyAt + 1} of {_ceremonies.Count}" : "";
        Board.Show(Session, rec, groups);
        static string Stats(CupPlayer p) => $"{p.Ppg:0.0} pts · {p.Rpg:0.0} reb · {p.Apg:0.0} ast in {Drawn.Plural(p.Games, "game")}";
        CeremonyMvp = rec.Mvp is { } m ? new CeremonyPlayerRow(m.Code, m.Name, rec.NameOf(m.Code), Stats(m), true) : null;
        CeremonyFive.Clear();
        foreach (var p in rec.AllStarFive)
            CeremonyFive.Add(new CeremonyPlayerRow(p.Code, p.Name, rec.NameOf(p.Code), Stats(p), rec.Mvp?.PlayerId == p.PlayerId));
        ShowCeremony = true;
    }
}
