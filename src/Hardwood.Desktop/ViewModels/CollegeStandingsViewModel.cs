using Avalonia;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 346: one box of a row's last five (W green, L red).</summary>
public sealed record ConfFormBox(string Letter, IBrush Bg, IBrush Fg);

/// <summary>Run 346: a conference pill.</summary>
public sealed record ConfPill(string Label, string Key, bool On, IRelayCommand Go)
{
    public IBrush Bg => On ? SquadHeaderModel.Gold : RecruitingViewModel.PillBg;
    public IBrush Fg => On ? RecruitingViewModel.GoldInk : RecruitingViewModel.Grey;
    public IBrush Border => On ? SquadHeaderModel.Gold : RecruitingViewModel.PillLine;
}

/// <summary>Run 346: a row of the conference table, as drawn.</summary>
public sealed record ConfRow(int Pos, Team Team, string Name, string Rank, string Conf, string Overall, string Gb, string Streak, IBrush StreakFg,
                             IReadOnlyList<ConfFormBox> Last5, string Ppg, string Opp, string Margin, IBrush MarginFg, string Ncaa, IBrush NcaaBg, IBrush NcaaFg, string NcaaTip,
                             IBrush Zone, IBrush PosFg, IBrush RowBg, IBrush NameFg, bool Mine, Thickness Cut, IBrush CutBrush, string ZoneTip)
{
    public FontWeight NameWeight => Mine ? FontWeight.ExtraBold : FontWeight.SemiBold;
    public bool HasRank => Rank.Length > 0;
}

/// <summary>Run 346: a Top 25 card.</summary>
public sealed record PollCard(int Rank, Team Team, string Name, string Line, string Move, IBrush MoveFg, IBrush Border, IBrush RankFg, IBrush Bg, string Tip);

/// <summary>
/// Run 346 (queue item 5 of `danny-build-the-mockups-first-dec5`; Danny's approved mock-up `danny-college-standings-mockup-dec5`,
/// https://claude.ai/artifact/A6X5mtN5BQv5LM4M9eY7tc 'Standings and Top 25'): a college coach's Standings, FM-style. A
/// Conference / Top 25 switch. CONFERENCE: pills for yours and the big ones (and every other in the list), the table in the
/// game's own conference order (<see cref="CollegeWorld.ConferenceTable"/>; overall record before conference play, H134) with
/// the conference W-L, overall, games back, streak, last five, points for and against, the margin and today's bracketology
/// chip; the tournament's field (H382: each conference's own size) on a blue edge with the cut line. TOP 25: you in the poll, your
/// conference's teams in it, this week's movement, then the 25 cards and who else is receiving votes
/// (<see cref="CollegeWorld.Poll"/>, <see cref="CollegeWorld.PollPosition"/>).
/// </summary>
public sealed partial class CollegeStandingsViewModel : PageViewModel
{
    public CollegeStandingsViewModel(MainViewModel shell) : base(shell) { }
    public override string Title => "College standings";

    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    internal static readonly IBrush Blue = B("#3B82F6"), BlueInk = B("#9CC4FF"), OutZone = B("#3A4150"), Alt = B("#191E27"), Base = B("#171B23"),
        MineBg = B("#2A2414"), RowLine = B("#20252F"), WinBox = B("#22C55E"), WinInk = B("#06210F"), LossBox = B("#EF4444"),
        InBg = B("#1B2E24"), InFg = B("#A9E3BF"), OutBg = B("#2A1B1E"), OutFg = B("#D58A8A"), DimInk = B("#6B7383");


    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private string _closedText = "";
    [ObservableProperty] private bool _isConference = true;
    public bool IsPoll => !IsConference;
    /// <summary>Review: the two views show only while the page is open.</summary>
    public bool ConferenceShown => IsOpen && IsConference;
    public bool PollShown => IsOpen && !IsConference;
    partial void OnIsConferenceChanged(bool value) { OnPropertyChanged(nameof(IsPoll)); OnPropertyChanged(nameof(ConferenceShown)); OnPropertyChanged(nameof(PollShown)); }
    partial void OnIsOpenChanged(bool value) { OnPropertyChanged(nameof(ConferenceShown)); OnPropertyChanged(nameof(PollShown)); }
    [ObservableProperty] private IReadOnlyList<ViewTab> _views = Array.Empty<ViewTab>();
    [ObservableProperty] private string _badge = "";
    [ObservableProperty] private string _heading = "";
    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private IBrush _headlineBrush = SquadHeaderModel.Muted;
    // Conference
    [ObservableProperty] private string _confKey = "";
    [ObservableProperty] private IReadOnlyList<ConfPill> _pills = Array.Empty<ConfPill>();
    [ObservableProperty] private IReadOnlyList<string> _allConferences = Array.Empty<string>();
    [ObservableProperty] private string? _otherConference;
    [ObservableProperty] private string _tourneyLegend = "";
    [ObservableProperty] private string _endLegend = "";
    [ObservableProperty] private IReadOnlyList<ConfRow> _table = Array.Empty<ConfRow>();
    [ObservableProperty] private string _confNote = "";
    // Top 25
    [ObservableProperty] private Team? _myTeam;
    [ObservableProperty] private string _youValue = "";
    [ObservableProperty] private IBrush _youBrush = SquadHeaderModel.SoftAmber;
    [ObservableProperty] private string _youSub = "";
    [ObservableProperty] private string _confInPollKey = "";
    [ObservableProperty] private string _confInPollValue = "";
    [ObservableProperty] private string _confInPollSub = "";
    [ObservableProperty] private string _weekValue = "";
    [ObservableProperty] private string _weekSub = "";
    [ObservableProperty] private IReadOnlyList<PollCard> _poll = Array.Empty<PollCard>();
    [ObservableProperty] private string _pollFoot = "";

    private bool _loading;

    public override void Refresh()
    {
        var s = Session;
        IsOpen = s.Employed && s.InCollege && s.World.College != null && s.MyConference != null;
        if (!IsOpen) { ClosedText = s.Employed ? "Conference standings and the Top 25 show for a college coach: the Standings page has your league." : "You aren't coaching a program: the Standings page has every league."; Views = Array.Empty<ViewTab>(); return; }
        var cw = s.World.College!;
        if (ConfKey.Length == 0 || cw.Active.All(c => c.Key != ConfKey)) ConfKey = s.MyConference!.Key;
        Views = new[]
        {
            new ViewTab("Conference", IsConference, new RelayCommand(() => { IsConference = true; Refresh(); })),
            new ViewTab("Top 25", !IsConference, new RelayCommand(() => { IsConference = false; Refresh(); })),
            new ViewTab("Leaders", false, new RelayCommand(() => Shell.Navigate(MainViewModel.LeadersPage))),   // run 363
            new ViewTab(LeagueTabs.Bubble, false, new RelayCommand(() => Shell.Navigate(MainViewModel.BubbleWatchPage))),   // run 518
        };
        MyTeam = s.HumanTeam;
        if (IsConference) BuildConference(s, cw); else BuildPoll(s, cw);
    }

    partial void OnOtherConferenceChanged(string? value)
    {
        if (_loading || value == null || Shell.Session?.World.College is not { } cw) return;
        if (cw.Active.FirstOrDefault(c => c.Name == value) is { } conf) { ConfKey = conf.Key; IsConference = true; Refresh(); }
    }

    /// <summary>Pick a conference (a pill, the list or a test).</summary>
    public void ShowConference(string key) { ConfKey = key; IsConference = true; Refresh(); }

    private void BuildConference(GameSession s, CollegeWorld cw)
    {
        var conf = cw.Active.First(c => c.Key == ConfKey);
        var mine = s.MyConference!;
        _loading = true;
        var pills = new List<ConfPill> { new(mine.Short, mine.Key, conf.Key == mine.Key, new RelayCommand(() => ShowConference(mine.Key))) };
        foreach (var p in cw.Active.Where(c => c.Power && c.Key != mine.Key).Take(5))
        {
            var key = p.Key;
            pills.Add(new ConfPill(p.Short, key, conf.Key == key, new RelayCommand(() => ShowConference(key))));
        }
        Pills = pills;
        AllConferences = cw.Active.Select(c => c.Name).OrderBy(n => n).ToList();
        OtherConference = pills.Any(p => p.On) ? null : conf.Name;
        _loading = false;

        Badge = conf.Short.Length <= 8 ? conf.Short.ToUpperInvariant() : conf.Short;
        Heading = $"{conf.Short} standings";
        var table = cw.ConferenceTable(conf.Key);
        bool before = table.All(r => r.Wins + r.Losses == 0);
        var bp = cw.Bracketology();
        var records = cw.InConference(conf.Key).ToDictionary(t => t.Id, s.CollegeRecord);
        var order = before
            ? records.Values.OrderByDescending(r => r.WinPct).ThenByDescending(r => r.Wins).ThenByDescending(r => r.PointDiff).Select(r => r.Team.Id).ToList()
            : table.Select(r => r.TeamId).ToList();
        var confRec = table.ToDictionary(r => r.TeamId, r => (r.Wins, r.Losses));
        var lead = confRec[order[0]];
        var confGames = cw.Season.Games.Where(g => g.Stage == "Conference" && cw.ConferenceOf.GetValueOrDefault(g.HomeId) == conf.Key).ToList();
        // H382 (run 468): the conference's own field and days (everyone up to 16 unless its real tournament leaves teams out).
        int TournamentPlaces = cw.TournamentPlaces(conf.Key);
        bool everyone = TournamentPlaces >= order.Count;
        var dates = cw.Season.RoundDates.TryGetValue($"{conf.Short} tournament", out var drawn) && drawn.Count > 0 ? drawn
            : MarchCalendar.ConferenceTournament(cw.Season.Year, cw.Season.Weekdays, cw.TournamentRounds(conf.Key));
        TourneyLegend = $"{conf.Short} tournament ({(everyone ? $"all {TournamentPlaces}" : $"top {TournamentPlaces}")}), {dates[0]:MMM d}–{dates[^1]:MMM d}";
        EndLegend = confGames.Count > 0 ? $"Regular season ends {confGames.Max(g => g.Date):MMM d}" : "";
        string tourney = $"{conf.Short} tournament";
        int? champion = cw.Season.EventWinners.TryGetValue(tourney, out var w) ? w : null;

        var rows = new List<ConfRow>();
        for (int i = 0; i < order.Count; i++)
        {
            var t = cw.Program(order[i])!; var rec = records[t.Id]; var (cwn, cl) = confRec[t.Id];
            bool me = t == s.HumanTeam; int pos = i + 1; bool inT = !before && pos <= TournamentPlaces;
            double gb = ((lead.Wins - lead.Losses) - (cwn - cl)) / 2.0;
            var played = cw.GamesOf(t.Id).Where(g => g.Played).OrderBy(g => g.Date).ToList();
            var results = played.Select(g => g.WinnerId == t.Id).ToList();
            string streak = "–"; IBrush stFg = SquadHeaderModel.Muted;
            if (results.Count > 0)
            {
                bool last = results[^1]; int n = 0;
                for (int k = results.Count - 1; k >= 0 && results[k] == last; k--) n++;
                streak = (last ? "W" : "L") + n; stFg = last ? SquadHeaderModel.SoftGreen : SquadHeaderModel.SoftRed;
            }
            var last5 = results.TakeLast(5).Select(x => new ConfFormBox(x ? "W" : "L", x ? WinBox : LossBox, x ? WinInk : Brushes.White)).ToList();
            double ppg = rec.Games == 0 ? 0 : (double)rec.PointsFor / rec.Games, opp = rec.Games == 0 ? 0 : (double)rec.PointsAgainst / rec.Games, m = ppg - opp;
            var (ncaa, nBg, nFg, nTip) = Chip(cw, bp, t.Id, champion);
            rows.Add(new ConfRow(pos, t, t.City, cw.Rank(t.Id) is { } r ? $"No. {r}" : "", $"{cwn}-{cl}", $"{rec.Wins}-{rec.Losses}",
                before ? "–" : gb <= 0 ? "—" : gb.ToString("0.#"), streak, stFg, last5,
                rec.Games == 0 ? "–" : ppg.ToString("0.0"), rec.Games == 0 ? "–" : opp.ToString("0.0"),
                rec.Games == 0 ? "–" : m.ToString("+0.0;-0.0;0.0"), m >= 3 ? SquadHeaderModel.SoftGreen : m <= -3 ? SquadHeaderModel.SoftRed : RecruitingViewModel.Grey,
                ncaa, nBg, nFg, nTip, inT ? Blue : OutZone, inT ? BlueInk : SquadHeaderModel.Muted, me ? MineBg : i % 2 == 1 ? Alt : Base,
                me ? SquadHeaderModel.SoftAmber : SquadHeaderModel.Ink, me,
                new Avalonia.Thickness(0, 0, 0, !before && pos == TournamentPlaces && order.Count > TournamentPlaces ? 2 : 1),
                !before && pos == TournamentPlaces ? Blue : RowLine,
                inT ? (everyone ? $"Plays the {conf.Short} tournament (all {TournamentPlaces} do)" : $"Top {TournamentPlaces}: plays the {conf.Short} tournament") : before ? "Conference play hasn't started: ordered by overall record" : $"Outside the top {TournamentPlaces}: no {conf.Short} tournament"));
        }
        Table = rows;
        ConfNote = $"NCAA column: today's bracketology. LOCK = in whatever happens (the field is picked, or won the {conf.Short} tournament); IN · 9 = in today as a 9 seed; "
                 + $"BUBBLE = last four in or first four out; OUT. Winning the {conf.Short} tournament is an automatic bid.";

        var myRow = rows.FirstOrDefault(r => r.Mine);
        if (conf.Key != mine.Key || myRow == null)
        {
            var top = rows[0];
            Headline = before ? $"Conference play hasn't started: {top.Name} lead on overall record." : $"{top.Name} lead at {top.Conf}.";
            HeadlineBrush = SquadHeaderModel.Muted;
        }
        else if (before)
        {
            var first = confGames.Where(g => !g.Played).Select(g => g.Date).DefaultIfEmpty().Min();
            Headline = $"Conference play starts {first:MMM d}: ordered by overall record until then.";
            HeadlineBrush = SquadHeaderModel.Muted;
        }
        else
        {
            string back = myRow.Gb == "—" ? (myRow.Pos == 1 ? "top of the table" : "level with the leaders") : $"{myRow.Gb} {(myRow.Gb == "1" ? "game" : "games")} back";
            bool inside = myRow.Pos <= TournamentPlaces;
            // H936 (run 570): once your part in the tournament is over the line says how it went, not that everybody "plays" it.
            var last = cw.GamesOf(myRow.Team.Id).Where(g => g.Event == tourney).OrderBy(g => g.Date).LastOrDefault();
            string? ended = champion == myRow.Team.Id ? $"won the {tourney}"
                : last is { Played: true } && last.WinnerId != myRow.Team.Id ? champion != null && last.WinnerId == champion && last.Date == dates[^1] ? $"lost the {tourney} final" : $"out of the {tourney}"
                : champion != null ? $"not in the {tourney}" : null;
            Headline = ended != null ? $"{Hardwood.Core.Presentation.GameCalls.Ordinal(myRow.Pos)}, {back}; {ended}{(champion is { } ch && ch != myRow.Team.Id && cw.Program(ch) is { } cht ? $", won by {cht.City}" : "")}."
                : everyone ? $"{Hardwood.Core.Presentation.GameCalls.Ordinal(myRow.Pos)}, {back}: all {TournamentPlaces} play the {conf.Short} tournament."
                : $"{Hardwood.Core.Presentation.GameCalls.Ordinal(myRow.Pos)}, {back}: {(inside ? "inside" : "outside")} the top {TournamentPlaces} for the {conf.Short} tournament.";
            HeadlineBrush = (ended != null ? champion == myRow.Team.Id : inside) ? SquadHeaderModel.SoftGreen : SquadHeaderModel.SoftAmber;
        }
    }

    /// <summary>The NCAA chip from today's bracketology.</summary>
    public static (string Text, IBrush Bg, IBrush Fg, string Tip) Chip(CollegeWorld cw, BracketProjection bp, int id, int? confChampion)
    {
        if (bp.Seeds.TryGetValue(id, out var seed))
        {
            if (bp.Final || confChampion == id) return ("LOCK", RecruitingViewModel.ChipGreenBg, SquadHeaderModel.SoftGreen, bp.Final ? $"In the field: the No. {seed} seed" : $"Conference champions: in, projected No. {seed} seed");
            if (bp.LastFourIn.Contains(id)) return ("BUBBLE", RecruitingViewModel.ChipAmberBg, SquadHeaderModel.SoftAmber, $"Last four in today (No. {seed} seed)");
            return ($"IN · {seed}", InBg, InFg, bp.StatusOf(id));
        }
        if (bp.FirstFourOut.Contains(id)) return ("BUBBLE", RecruitingViewModel.ChipAmberBg, SquadHeaderModel.SoftAmber, "First four out today");
        return ("OUT", OutBg, OutFg, bp.Final ? "Not in the field" : bp.NextFourOut.Contains(id) ? "Next four out today" : "Outside the field today");
    }

    private void BuildPoll(GameSession s, CollegeWorld cw)
    {
        var me = s.HumanTeam; var conf = s.MyConference!;
        Badge = "TOP 25";
        Heading = cw.FinalPoll ? "The final Top 25" : "The Top 25";
        var entries = cw.Poll();
        bool firstWeek = cw.Season.PollBefore.Count == 0;
        Poll = entries.Select(e =>
        {
            bool mine = e.Team == me, inConf = cw.ConferenceOf.GetValueOrDefault(e.Team.Id) == conf.Key;
            string move = firstWeek ? "—" : e.MoveText == "–" ? "—" : e.MoveText;
            IBrush mv = move == "NEW" ? SquadHeaderModel.SoftAmber : move.StartsWith('▲') ? SquadHeaderModel.SoftGreen : move.StartsWith('▼') ? SquadHeaderModel.SoftRed : DimInk;
            string confShort = CollegeWorld.ConferenceShortName(cw.ConferenceOf.GetValueOrDefault(e.Team.Id) ?? "");
            string tip = e.Before is { } b && !firstWeek ? (b == e.Rank ? $"No. {e.Rank}, as last week" : $"No. {b} last week") : firstWeek ? "The first poll of the season" : "New in the poll this week";
            return new PollCard(e.Rank, e.Team, e.Team.City, $"{e.Wins}-{e.Losses} · {confShort}", move, mv,
                mine ? SquadHeaderModel.Gold : inConf ? Blue : SquadHeaderModel.Line, e.Rank <= 4 ? B("#E2C172") : SquadHeaderModel.Ink, mine ? MineBg : Base, tip);
        }).ToList();

        int pos = cw.PollPosition(me.Id);
        var rec = s.CollegeRecord(me);
        if (cw.Rank(me.Id) is { } rank)
        {
            var mineEntry = entries.First(e => e.Team == me);
            YouValue = $"No. {rank}";
            YouSub = firstWeek ? $"{rec.Wins}-{rec.Losses} · the first poll" : mineEntry.Before is { } b && b != rank ? $"{rec.Wins}-{rec.Losses} · No. {b} last week" : $"{rec.Wins}-{rec.Losses} · as last week";
            YouBrush = SquadHeaderModel.SoftGreen;
        }
        else
        {
            YouValue = pos <= 35 ? $"Just outside: about {Hardwood.Core.Presentation.GameCalls.Ordinal(pos)}" : $"Unranked: about {Hardwood.Core.Presentation.GameCalls.Ordinal(pos)}";
            var next = s.NextMyGame;
            YouSub = (pos <= 30 ? "Receiving votes" : $"{pos - CollegeWorld.PollSize} places from the poll") + (next != null ? $" · next: {next.Versus(next.Opponent.City)}, {next.Date:MMM d}" : "");
            YouBrush = pos <= 30 ? SquadHeaderModel.SoftAmber : SquadHeaderModel.Muted;
        }
        var confIn = entries.Where(e => cw.ConferenceOf.GetValueOrDefault(e.Team.Id) == conf.Key).ToList();
        ConfInPollKey = $"{conf.Short.ToUpperInvariant()} IN THE TOP 25";
        ConfInPollValue = confIn.Count == 1 ? "1 team" : $"{confIn.Count} teams";
        ConfInPollSub = confIn.Count == 0 ? "None ranked this week" : string.Join(" · ", confIn.Select(e => $"{e.Team.City} {e.Rank}"));
        var dropped = cw.DroppedOut();
        int fresh = firstWeek ? 0 : entries.Count(e => e.Before == null);
        WeekValue = cw.FinalPoll ? "Final poll" : firstWeek ? "Preseason poll" : $"{fresh} new, {dropped.Count} out";
        WeekSub = cw.FinalPoll ? "After March Madness" : cw.Season.PollDay is { } day ? $"Released every Monday · this poll: {day:MMM d}" : "Released every Monday";

        var others = cw.Programs.Select(t => (t, p: cw.PollPosition(t.Id))).Where(x => x.p > CollegeWorld.PollSize && x.p <= CollegeWorld.PollSize + 5)
            .OrderBy(x => x.p).Select(x => x.t.City).ToList();
        PollFoot = (others.Count > 0 ? $"Others receiving votes: {string.Join(", ", others)}." : "")
                 + (dropped.Count > 0 && !firstWeek ? $" Dropped out: {string.Join(", ", dropped.Select(t => $"{t.City} (was {cw.Season.PollBefore[t.Id]})"))}." : "");
        PollFoot = PollFoot.Trim();
        Headline = cw.Rank(me.Id) is { } r2 ? $"You're No. {r2}{(confIn.Count > 1 ? $", one of {confIn.Count} from the {conf.Short}" : "")}."
            : pos <= 30 ? "You're receiving votes: a couple more wins should get you in." : "You're outside the poll: wins over ranked teams move you fastest.";
        HeadlineBrush = cw.Rank(me.Id) != null ? SquadHeaderModel.SoftGreen : pos <= 30 ? SquadHeaderModel.SoftAmber : SquadHeaderModel.Muted;
    }
}
