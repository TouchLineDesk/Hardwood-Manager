using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.International;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 366: a step on the road to the window.</summary>
public sealed record RoadStep(string Label, string When, IBrush Bar, IBrush Fg);

/// <summary>Run 366: a nation in your qualifying group.</summary>
public sealed record QualGroupRow(int Pos, string Code, string Name, string Record, string Diff, string Status, IBrush ChipBg, IBrush ChipFg, IBrush Bg, string Tip);

/// <summary>Run 366: a date under "Coming up".</summary>
public sealed record FibaComingRow(string When, string What, string Tag, IBrush ChipBg, IBrush ChipFg, string Tip);

/// <summary>Run 366: a nation in the short ranking.</summary>
public sealed record NationRankRow(string Rank, string Code, string Name, string Points, string Eligible, IBrush Bg, IRelayCommand Open, string Tip);

/// <summary>Run 366 (queue item 15, `danny-international-mockup-approved-dec5`): the International page as drawn. Coaching a nation:
/// what needs you, four tiles, the road to the window, its games, your group, what's coming and the ranking. Without one, the
/// offers take the left side.</summary>
public sealed partial class InternationalViewModel
{
    [ObservableProperty] private string _pageHead = "International";
    [ObservableProperty] private string _pageLine = "";
    [ObservableProperty] private IBrush _pageLineBrush = Drawn.Muted;
    [ObservableProperty] private bool _showHow;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowMain))] private bool _showWorld;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowMain))] private bool _picking;
    public bool ShowMain => !ShowWorld && !Picking && !ShowFederation && !ShowDraw && !ShowCeremony && !ShowHistory;
    public ObservableCollection<RecruitTile> Tiles { get; } = new();
    public ObservableCollection<RoadStep> Road { get; } = new();
    [ObservableProperty] private string _roadTitle = "";
    [ObservableProperty] private string _gamesTitle = "";
    [ObservableProperty] private string _groupTitle = "";
    [ObservableProperty] private string _groupNote = "";
    public ObservableCollection<QualGroupRow> Group { get; } = new();
    public ObservableCollection<FibaComingRow> Coming { get; } = new();
    public ObservableCollection<NationRankRow> TopRanking { get; } = new();
    [ObservableProperty] private string _allNationsText = "";
    [ObservableProperty] private string _pickButton = "Pick your twelve";

    [RelayCommand] private void ToggleHow() => ShowHow = !ShowHow;
    [RelayCommand] private void OpenWorld() { HideViews(); ShowWorld = true; }
    [RelayCommand] private void BackToMain() { HideViews(); _backing = true; try { Refresh(); } finally { _backing = false; } }
    /// <summary>Run 434: "‹ International" goes back to the page, never into a ceremony.</summary>
    private bool _backing;

    private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
    private static string D(DateOnly d) => d.ToString("MMM d", Inv);

    private void BuildDrawn()
    {
        var s = Session;
        var job = s.NationalJobState;
        Tiles.Clear(); Road.Clear(); Group.Clear(); Coming.Clear(); TopRanking.Clear();
        RoadTitle = GamesTitle = GroupTitle = GroupNote = "";
        var me = job.Code == null ? null : _teams.FirstOrDefault(t => t.Nation.Code == job.Code);
        if (job.Code == null || me == null) Picking = false;
        BuildRanking(job.Code);
        var group = me == null ? null : s.MyQualifyingGroup(_teams);
        BuildComing(s, me, group);
        if (me == null)
        {
            PageHead = "International";
            (PageLine, PageLineBrush) = job.Offers.Count > 0
                ? ($"{Drawn.Plural(job.Offers.Count, "national team")} want{(job.Offers.Count == 1 ? "s" : "")} you: answer by {D(job.Offers.Min(o => o.Expires))}.", Drawn.SoftGold)
                : ("You don't coach a national team.", Drawn.Muted);
            return;
        }

        PageHead = me.Name;
        var cu = s.MyCallUp;
        int picked = cu?.Twelve.Count ?? me.Pool.Count(x => job.Picks.Contains(x.Player.Id));
        int blocked = cu is { Final: false } ? cu.Twelve.Count(id => s.AnyPlayer(id) is not { } p || s.CallUpBlocked(p, null) != null) : 0;
        bool ready = cu != null && s.CallUpReady;
        var clashes = s.MyNationalClashes;
        int decided = clashes.Count(c => c.Decided);
        string due = cu == null ? "" : Due(s, cu);
        (PageLine, PageLineBrush) =
            cu is { Final: false } && blocked > 0 ? ($"{Drawn.Plural(blocked, "pick")} can't play: choose who comes in {due}.", Drawn.Red)
            : cu is { Final: false } && !ready ? (picked == NationalTeams.SquadSize ? $"Twelve picked: confirm them {due}." : $"Call-up open: pick your twelve {due}.", Drawn.SoftGold)
            : decided < clashes.Count ? ($"Choose who you coach on {Drawn.Plural(clashes.Count - decided, "clash day")}.", Drawn.SoftGold)
            : ("Nothing needs you.", Drawn.Green);
        PickButton = cu == null ? "Your standing twelve" : cu.Final || cu.Confirmed ? "See your twelve" : "Pick your twelve";

        // ---- the four tiles
        Tiles.Add(new("WORLD RANK", me.Rank > 0 ? $"#{me.Rank}" : "–", Drawn.Ink,
            me.Rank > 0 ? $"{me.Points.ToString("N0", Inv)} points · {Drawn.Ord(me.ZoneRank)} in {NationalTeams.ZoneName(me.Nation.Zone)}" : "suspended by FIBA", Drawn.Line,
            "The FIBA world ranking: results in the windows and tournaments move it." + (GameSession.Move(s.World.International, me) is { Length: > 0 } mv ? $" Last move:{mv}" : "")));
        if (group is { Started: true, Mine: { } mine })
            Tiles.Add(new("QUALIFYING", Drawn.Ord(mine.Pos), mine.InPlace ? Drawn.Green : Drawn.Amber,
                mine.InPlace ? (group.Done ? $"qualified for the {group.Event}" : $"in a {group.Event} place") : group.Done ? $"missed the {group.Event}" : $"outside the {group.Event} places",
                mine.InPlace ? Drawn.GreenBar : Drawn.GoldLine, PlacesTip));
        else
            Tiles.Add(new("QUALIFYING", "–", Drawn.Ink, group == null ? "no group yet" : $"{group.Target}: not started", Drawn.Line, PlacesTip));
        int kept = cu is { Summer: false } ? me.Pool.Count(x => s.CallUpBlocked(x.Player, x.Club)?.StartsWith("Kept", StringComparison.Ordinal) == true) : 0;
        Tiles.Add(new("YOUR TWELVE", $"{picked} / {NationalTeams.SquadSize}", cu == null ? Drawn.Ink : ready ? Drawn.Green : Drawn.Amber,
            cu == null ? "for the summer; no call-up open" : cu.Final ? "named" : ready ? "confirmed"
                : $"from {me.Pool.Count.ToString("N0", Inv)} eligible" + (kept > 0 ? $" · {kept.ToString("N0", Inv)} kept by NBA clubs" : ""),
            cu == null ? Drawn.Line : ready ? Drawn.GreenBar : Drawn.GoldLine,
            "Every player of the nationality aged 17 or over, anywhere in the world. NBA clubs keep their players for the qualifying windows."));
        Tiles.Add(clashes.Count == 0
            ? new("SAME-DAY CLASHES", "0", Drawn.Ink, WindowGames.Count == 0 ? "no window games drawn" : "your club is idle on every game day", Drawn.Line, "Days your nation and your club both play")
            : new("SAME-DAY CLASHES", $"{decided} / {clashes.Count}", decided == clashes.Count ? Drawn.Green : Drawn.Amber,
                decided == clashes.Count ? "all decided" : $"choose {ClubShort(s)} or {me.Name} for each", decided == clashes.Count ? Drawn.GreenBar : Drawn.GoldLine,
                "Your assistant coaches the other side. Until you choose, you stay with the club."));

        BuildRoad(s, me, cu, ready, group);
        GamesTitle = WindowGames.Count == 0 ? "" : s.MyNationalWindowGames[0].Fixture is { } f0 && NextWindow(s) is { } w ? $"{w.Start.ToString("MMMM", Inv)} window · {Qualifying.TargetOf(w)} qualifying" : "The next window";

        if (group == null) return;
        GroupTitle = $"{group.Group} table";
        GroupNote = group.Started ? group.Target : "no games played yet";
        foreach (var x in group.Rows)
            Group.Add(new(x.Pos, x.Code, x.Name, $"{x.Won}-{x.Lost}", x.Diff > 0 ? $"+{x.Diff}" : x.Diff.ToString(Inv),
                !group.Started ? "Not started" : x.InPlace ? (group.Done ? "Qualified" : $"{group.Event} place") : group.Done ? "Out" : "Outside",
                !group.Started ? Drawn.Row : x.InPlace ? Drawn.GreenBg : OutBg, !group.Started ? Drawn.Grey : x.InPlace ? Drawn.Green : Drawn.Red,
                x.Mine ? MineBg : Brushes.Transparent, PlacesTip));
    }

    private static string Span(DateOnly a, DateOnly b) => a == b ? D(a) : a.Month == b.Month ? $"{D(a)}–{b.Day}" : $"{D(a)} – {D(b)}";

    /// <summary>"by Nov 22", "before Aug 27"; once the deadline has gone (a pick dropped out in camp or between games) the next game day.</summary>
    internal static string Due(GameSession s, NationalCallUp cu) => cu.BeforeJump ? "before the summer ends" : cu.Summer || s.Today > cu.Deadline ? $"before {D(s.CallUpDay(cu, s.Today))}" : $"by {D(cu.Deadline)}";

    private const string PlacesTip = "Each zone's places go to its group winners first, then the runners-up, and so on.";
    private static readonly IBrush OutBg = Drawn.B("#3A1F1F"), MineBg = Drawn.B("#1F2531");

    internal static string ClubShort(GameSession s) => !s.Employed ? "the club" : s.HumanTeam.Name is { Length: > 0 } n ? n : s.HumanTeam.City;

    private static FibaEvent? NextWindow(GameSession s) => s.MyNationalWindowGames.FirstOrDefault() is { } g
        ? FibaCalendar.InYear(g.Fixture.Day.Year).FirstOrDefault(e => e.Kind == FibaEventKind.Window && Qualifying.KeyOf(e) == g.Fixture.Key) : null;

    /// <summary>Call-up opens, pick twelve, camp, games, back to the club: done green, now gold.</summary>
    private void BuildRoad(GameSession s, NationalTeam me, NationalCallUp? cu, bool ready, QualifyingGroup? group)
    {
        var today = s.Today;
        void Step(string label, string when, bool done, bool now) =>
            Road.Add(new(label, when, done ? Drawn.GreenBar : now ? Drawn.Gold : Drawn.Track, done ? Drawn.Green : now ? Drawn.Amber : Drawn.Grey));
        if (cu is { Summer: true })
        {
            RoadTitle = $"Road to {cu.Event}";
            Step("Call-up opens", D(cu.Named), true, false);
            Step("Pick twelve", $"before {D(cu.Deadline)}", ready, !ready);
            bool over = s.SummerNextGameDay == null;
            Step("Games", $"from {D(cu.Deadline)}", over, ready && !over);
            Step("Medals", "at the summer's end", false, over);
            return;
        }
        if (cu == null && s.InSummerTournament) return;   // H802 (bug run B8): the tournament he is in, not the road to November
        // The open call-up's window until it's over, then the next one.
        var w = cu == null ? NextWindow(s) : FibaCalendar.InYear(cu.Ends.Year).FirstOrDefault(e => e.Kind == FibaEventKind.Window && e.End == cu.Ends);
        // H484 (run 372): qualified for this summer's tournament: that comes before the next window.
        if (cu == null && group is { Done: true, Mine.InPlace: true } && int.TryParse(group.Target.AsSpan(0, 4), out int year)
            && FibaCalendar.InYear(year).FirstOrDefault(e => group.Event == "World Cup" ? e.Kind == FibaEventKind.WorldCup
                : e.Kind == FibaEventKind.Continental && e.Name.Contains(group.Event, StringComparison.Ordinal)) is { } tour
            && tour.Start > today && (w == null || tour.Start < w.Start))
        {
            RoadTitle = $"Road to the {year} {group.Event}";
            Step("Qualified", group.Group, true, false);
            Step("Pick twelve", "after free agency", false, true);
            Step("Draw", "with the call-up", false, false);
            Step("Games", Span(tour.Start, tour.End), false, false);
            return;
        }
        if (w == null) return;
        RoadTitle = $"Road to {CallUps.WindowName(w)}";
        var opens = cu?.Named ?? w.Start.AddDays(-CallUps.WindowNotice);
        var (first, last) = s.MyWindowDays(w, _teams);
        Step("Call-up opens", D(opens), cu != null, false);
        Step("Pick twelve", $"by {D(w.Start.AddDays(-1))}", ready, cu != null && !ready);
        Step("Camp", Span(w.Start, first.AddDays(-1)), today >= first, today >= w.Start && today < first);
        Step("Games", Span(first, last), today > last, today >= first && today <= last);
        Step("Back to club", D(w.End), false, today > last);
    }

    private void BuildComing(GameSession s, NationalTeam? me, QualifyingGroup? group)
    {
        bool first = true;
        // H525 (run 383): a window that's running but holds none of your nation's games left (all played, or a bye) isn't
        // "Next": the Road beside it is already on to the next one.
        var left = me == null ? null : s.MyNationalWindowGames;
        foreach (var e in FibaCalendar.From(s.Today, 4).Where(e => e.End > s.Today
                     && !(left != null && e.Kind == FibaEventKind.Window && e.Start <= s.Today && !left.Any(g => g.Fixture.Day >= e.Start && g.Fixture.Day <= e.End))
                     && (e.Kind != FibaEventKind.Continental || me == null || e.Name.StartsWith(Continentals.Events.First(x => x.Zone == me.Nation.Zone).Prefix, StringComparison.Ordinal))
                     // Run 430: a U18 championship shows for its own zone only.
                     && (e.Kind != FibaEventKind.Youth || me == null || YouthCups.ZoneOf(e) is not { } yz || yz == me.Nation.Zone)).Take(5))
        {
            bool window = e.Kind == FibaEventKind.Window;
            string what = window ? $"{e.Start.ToString("MMMM", Inv)} window"
                : e.Kind switch { FibaEventKind.WorldCup => "World Cup", FibaEventKind.Olympics => "Olympics", FibaEventKind.OlympicQualifying => "Olympic qualifying", FibaEventKind.U23 => "U23 Nations Cup",
                    _ => e.Name.Replace("FIBA ", "").Replace($" {e.Start.Year}", "") }
                  + (e.Where.StartsWith("Host", StringComparison.Ordinal) || e.Kind == FibaEventKind.OlympicQualifying ? "" : $" · {e.Where}");
            bool qualifies = group != null && e.Kind is FibaEventKind.WorldCup or FibaEventKind.Continental;
            bool thisOne = qualifies && group!.Target.StartsWith(e.Start.Year.ToString(Inv), StringComparison.Ordinal);
            bool onNow = e.Start <= s.Today;   // H907 (run 564): a World Cup four games old still read "Next"
            string tag = onNow ? "On now" : first ? "Next" : window ? "Qualifying" : me == null ? "Tournament"
                : thisOne && group is { Done: true, Mine: { } m } ? (m.InPlace ? "Qualified" : "Not qualified")
                : e.Kind switch { FibaEventKind.Olympics => "Qualify via World Cup", FibaEventKind.U23 => U23Cup.FieldOf(s, e.Start.Year).Any(t => t.Nation.Code == me.Nation.Code) ? "You pick the U23s" : "If you qualify",
                    FibaEventKind.Youth => $"Under-{YouthCups.LimitOf(e)}s", _ => "If you qualify" };
            Coming.Add(new(e.Start.Year == s.Today.Year ? D(e.Start) : e.Start.ToString("MMM yyyy", Inv), what, tag, onNow || first ? Drawn.AmberBg : Drawn.Row, onNow || first ? Drawn.Amber : Drawn.Grey, $"{e.Dates} · {e.Where}. {e.Note}"));
            if (!onNow) first = false;
        }
    }

    private void BuildRanking(string? mine)
    {
        var ranked = _teams.Where(t => t.Rank > 0).OrderBy(t => t.Rank).ToList();
        AllNationsText = $"All {ranked.Count} ›";
        var top = ranked.Take(6).ToList();
        if (mine != null && ranked.FirstOrDefault(t => t.Nation.Code == mine) is { } me && !top.Contains(me)) top[^1] = me;
        foreach (var t in top)
        {
            string code = t.Nation.Code;
            TopRanking.Add(new(t.Rank.ToString(Inv), code, t.Name, t.Points.ToString("N0", Inv), t.Pool.Count.ToString("N0", Inv), code == mine ? MineBg : Brushes.Transparent,
                new RelayCommand(() => { Zone = "All zones"; Selected = Nations.FirstOrDefault(n => n.Code == code); OpenWorld(); }), $"See {t.Name}'s twelve"));
        }
    }
}
