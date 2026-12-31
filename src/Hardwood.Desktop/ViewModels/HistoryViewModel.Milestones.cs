using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 529: one chase beside the big card. Picking it puts it on the card.</summary>
public sealed record ChaseRow(string Who, string Left, string What, double Bar, string Tip, IRelayCommand Pick);

/// <summary>
/// Run 529 (broadcast package item 6, `danny-broadcast-graphics-dec22`; Danny's canvas board "Milestone chase",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the HSN milestone chase on the History page's Milestones tab: the nearest
/// career round number in a ring on the club's colour, the others within reach beside it, and the mark itself for a week once it is
/// passed. Read from <see cref="MilestoneChase"/>.
/// </summary>
public sealed partial class HistoryViewModel
{
    [ObservableProperty] private bool _hasChase;
    [ObservableProperty] private string _mcEmpty = "";
    [ObservableProperty] private string _milestonesNote = "";
    [ObservableProperty] private IBrush _mcFill = Brushes.Transparent;
    [ObservableProperty] private IBrush _mcInk = Brushes.White;
    [ObservableProperty] private IBrush _mcAccent = Brushes.White;
    [ObservableProperty] private IBrush _mcTrack = Brushes.Transparent;
    [ObservableProperty] private string _mcKicker = "";
    [ObservableProperty] private string _mcName = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(McNameLine))] private double _mcNameSize = 56;
    /// <summary>Tight lines, with room for an accent on a capital.</summary>
    public double McNameLine => Math.Ceiling(McNameSize * 1.22);
    [ObservableProperty] private string _mcLine = "";
    [ObservableProperty] private string _mcSmall = "";
    /// <summary>The number in the ring and the words under it ("12" TO GO; "10,000" CAREER POINTS once it's passed).</summary>
    [ObservableProperty] private string _mcNumber = "";
    [ObservableProperty] private double _mcNumberSize = 96;
    [ObservableProperty] private string _mcUnder = "";
    /// <summary>The ring's share, 0 to 1.</summary>
    [ObservableProperty] private double _mcShare;
    [ObservableProperty] private string _mcRingTip = "";
    [ObservableProperty] private bool _mcDone;
    [ObservableProperty] private bool _mcHasPlayer;
    [ObservableProperty] private string _mcAround = "";
    [ObservableProperty] private IReadOnlyList<ChaseRow> _mcRows = Array.Empty<ChaseRow>();
    [ObservableProperty] private IReadOnlyList<StageTab> _mcButtons = Array.Empty<StageTab>();
    /// <summary>Bumped when the big card has something new on it, so the view plays its entrance.</summary>
    [ObservableProperty] private int _mcStamp;
    /// <summary>An entrance the viewer hasn't seen yet (the page is filled before its view exists).</summary>
    public bool McEntranceDue { get; set; }

    private const string PassedKey = "passed";
    private MilestoneChase? _chase;
    private GameSession? _chaseOf;
    private string? _chasePick, _chaseShown, _chasePassed;
    private Player? _chasePlayer;

    private static readonly IBrush McGold = Drawn.B("#F2B632"), McGoldInk = Drawn.B("#141007");

    private void FillChase()
    {
        var s = Session;
        if (_chaseOf != s) { _chaseOf = s; _chasePick = _chaseShown = _chasePassed = null; }
        _chase = s.MilestoneChase();
        // A mark just passed is the news, whatever you had picked before it.
        string? landed = _chase.Passed is { } l ? $"{l.Name}|{l.Stat}|{l.At}" : null;
        if (landed != null && landed != _chasePassed) _chasePick = null;
        _chasePassed = landed;
        MilestonesNote = IsCollege ? "Your players' 1,000th college points and your own marks as a college coach."
            : LowerClub(s) ? $"Your players' big steps below the {Hardwood.Core.Names.Brand.TopShort}, and every {Hardwood.Core.Names.Brand.TopShort} career milestone as it happens."
            : "Career milestones as they happen: 5,000 points and every 5,000 after, rebounds, assists and games played.";
        HasChase = _chase.Lead != null || _chase.Passed != null;
        McEmpty = HasChase ? "" : IsCollege ? YoungBook(s) ? "No milestone chase yet. College points count from the season this career began, so the first run at 1,000 is a year or two away."
                : "Nobody in the program can get to 1,000 college points this season, and no round number of wins is in reach for you yet."
            : "No milestone is within reach this season. The chase starts when one of your players, or you, can get to a round number before the season is out.";
        if (!HasChase) { _chaseShown = null; McEntranceDue = false; McRows = Array.Empty<ChaseRow>(); McButtons = Array.Empty<StageTab>(); return; }
        // What you picked stays up while it's still a chase.
        if (_chasePick != null && !(_chasePick == PassedKey ? _chase.Passed != null : All().Any(x => x.Key == _chasePick))) _chasePick = null;
        DrawChase();
    }

    /// <summary>The college books are under two full seasons old, so nobody's whole career is near 1,000 points yet.</summary>
    private static bool YoungBook(GameSession s) => s.World.College is { } c && (c.LegacyOf(s.HumanTeam.Id).FirstYear is var first && first == 0 || c.Season.Year - first < 2);

    private static bool LowerClub(GameSession s) => s.Employed && !s.InCollege && !s.InNabl && s.World.LeagueOf(s.HumanTeam) is { } l && Hardwood.Core.World.UsaPyramid.IsPyramid(l.Key);

    private IEnumerable<MilestoneChase.Chase> All() => _chase!.Lead == null ? _chase.Others : _chase.Others.Prepend(_chase.Lead);

    private void PickChase(string key) { _chasePick = key; DrawChase(); }

    /// <summary>The player on the card.</summary>
    [RelayCommand] private void OpenChaser() { if (_chasePlayer != null) Shell.ShowPlayerCard(_chasePlayer); }

    private void DrawChase()
    {
        var x = _chase!; var s = Session;
        bool passed = x.Passed != null && (_chasePick is null or PassedKey || x.Lead == null);
        var on = passed ? null : All().FirstOrDefault(c => c.Key == _chasePick) ?? x.Lead!;
        string shown;
        if (passed) { DrawPassed(x.Passed!); shown = $"{PassedKey}|{x.Passed!.Name}|{x.Passed.Stat}|{x.Passed.At}"; }
        else { DrawOn(on!); shown = $"{on!.Key}|{on.Total}"; }
        var rows = All().Where(c => c != on).Take(MilestoneChase.Listed).ToList();
        McRows = rows.Select(c => new ChaseRow(c.You ? "You" : c.Mine ? c.Name : $"{c.Name} · {c.Team.Abbreviation}", c.NeedText, $"{Sentence(c.Label)} · {When(c)}", c.Share,
            $"{(c.You ? "You have" : c.Name + " has")} {c.Total:N0}. The bar runs from {c.From:N0} to {c.At:N0}. Show it on the big card.", new RelayCommand(() => PickChase(c.Key)))).ToList();
        bool college = IsCollege, yours = rows.Any(c => c.Mine);
        McAround = rows.Count == 0 ? "" : yours || college ? "ALSO WITHIN REACH" : LowerClub(s) ? "AROUND YOUR LEAGUE" : $"AROUND THE {Hardwood.Core.Names.Brand.TopShort}";
        // The passed mark and the next chase swap places on one button.
        McButtons = x.Passed is not { } p || x.Lead == null ? Array.Empty<StageTab>()
            : new[] { passed ? new StageTab("Next: " + Next(x.Lead), McGold, McGoldInk, new RelayCommand(() => PickChase(x.Lead.Key)), true, "Show the nearest chase")
                             : new StageTab($"Just passed: {p.Label}", McGold, McGoldInk, new RelayCommand(() => PickChase(PassedKey)), true, $"{p.Name}, {Day(p.On)}") };
        if (shown == _chaseShown) return;
        _chaseShown = shown; McEntranceDue = true; McStamp++;
    }

    private static string Next(MilestoneChase.Chase c) => $"{(c.You ? "you" : c.Player!.LastName)}, {c.NeedText}";

    private void Paint(Team t)
    {
        (McFill, McInk, McAccent, McTrack) = GameNightViewModel.Colours(t);
    }

    private void Named(Player? p, string name)
    {
        _chasePlayer = p; McHasPlayer = p != null;
        // One name a line, as large as the longest fits (the canvas's 56 px at most).
        var words = p != null ? new[] { p.FirstName, p.LastName } : name.Split(' ', 2);
        McName = string.Join("\n", words).ToUpperInvariant();
        McNameSize = Math.Clamp(Math.Floor(310 / (0.5 * Math.Max(1, words.Max(w => w.Length)))), 24, 56);
    }

    private void DrawOn(MilestoneChase.Chase c)
    {
        Paint(c.Team); Named(c.Player, c.Name);
        McDone = false;
        McKicker = $"{What(c.Stat, c.In)} · {c.Total:N0}";
        McNumber = $"{c.Need:N0}"; McNumberSize = McNumber.Length > 4 ? 72 : 96;
        McUnder = "TO GO";
        McShare = c.Share;
        McRingTip = $"The ring runs from {c.From:N0} to {c.At:N0}.";
        string who = c.You ? "You need" : "He needs", rate = c.Stat switch
        {
            "games" => "",
            // The season's own record, not the steadied rate the date is worked out from (review).
            "wins" => Session.CoachingWins() is { SeasonGames: > 0 } w ? $" You're {w.SeasonWins}-{w.SeasonGames - w.SeasonWins} this season." : "",
            _ => $" He averages {c.PerGame.ToString("0.0", CultureInfo.InvariantCulture)} a game.",
        };
        McLine = $"{who} {c.Need:N0} more for {c.Label}.{rate}";
        string when = c.OutUntil is { } back ? $"Out hurt until {Day(back)}. " : "";
        when += c.NextSeason ? $"At this rate it comes about {Games(c.Games)} into next season."
            : c.On is { } d ? $"{(c.Games == 1 ? "It could be" : "At this rate it comes")} {Night(d)}{Against(c.Against, c.AtHome, c.In)}." : $"{(c.You ? "Your" : "His")} next game isn't on the calendar yet.";
        McSmall = (when + " " + c.Place).Trim();
    }

    private void DrawPassed(MilestoneChase.Landed p)
    {
        Paint(p.Team); Named(p.Player, p.Name);
        McDone = true;
        string foe = p.Against == null ? "" : $" {(p.AtHome || p.Neutral ? "VS" : "AT")} {ClubOf(p.Against, p.In).ToUpperInvariant()}";
        McKicker = $"MILESTONE · {Day(p.On).ToUpperInvariant()}{foe}";
        McNumber = $"{p.At:N0}"; McNumberSize = McNumber.Length > 5 ? 72 : 84;
        McUnder = What(p.Stat, p.In);
        McShare = 1; McRingTip = "";
        McLine = p.Line.Length > 0 ? p.Line : $"{Sentence(p.Label)}.";   // the ring says the mark
        McSmall = p.Place;
    }

    private static string What(string stat, MilestoneChase.Ledger l) => l switch
    {
        MilestoneChase.Ledger.College => $"COLLEGE {stat.ToUpperInvariant()}",
        MilestoneChase.Ledger.ProBench or MilestoneChase.Ledger.CollegeBench => "COACHING WINS",
        MilestoneChase.Ledger.Lower => $"{stat.ToUpperInvariant()} BELOW THE {Hardwood.Core.Names.Brand.TopShort}",
        _ => $"CAREER {stat.ToUpperInvariant()}",
    };

    private string Night(DateOnly d) => d == Session.Today ? "tonight" : d == Session.Today.AddDays(1) ? "tomorrow" : $"on {Day(d)}";
    private static string Day(DateOnly d) => d.ToString("MMM d", CultureInfo.InvariantCulture);
    private static string Games(int n) => n == 1 ? "one game" : $"{n} games";
    private static string Sentence(string t) => t.Length == 0 ? t : char.ToUpperInvariant(t[0]) + t[1..];
    private static string ClubOf(Team t, MilestoneChase.Ledger l) => l is MilestoneChase.Ledger.College or MilestoneChase.Ledger.CollegeBench ? t.City : t.Name;
    private static string Against(Team? t, bool home, MilestoneChase.Ledger l) =>
        t == null ? "" : $" {(home ? "against" : "at")} {(l is MilestoneChase.Ledger.College or MilestoneChase.Ledger.CollegeBench ? t.City : t.TheFullName)}";
    private string When(MilestoneChase.Chase c) => c.OutUntil is { } b ? $"out until {Day(b)}" : c.NextSeason ? "next season" : c.On is { } d ? (d == Session.Today ? "tonight" : c.Games == 1 ? "next game" : $"about {Day(d)}") : "";

    /// <summary>The marks passed, newest first: the top league's (and, for a club below it, your players' steps there).</summary>
    private List<string> ProMilestoneLines(RecordBook book)
    {
        var s = Session;
        var lines = book.Milestones.Where(s.RealMark).Select(m => (m.Date, m.Text));
        if (LowerClub(s))
            lines = lines.Concat(s.LowerCareers.Milestones.Where(m => m.TeamId == s.HumanTeam.Id && LowerCareers.Yours(m.Stat, m.Threshold))
                .Select(m => (m.Date, Text: $"{m.PlayerName} ({m.Team}) passed {m.Threshold:N0} {m.Stat} {LowerCareers.Where}")));
        return lines.OrderByDescending(m => m.Date).Take(40).Select(m => $"{m.Date:MMM d, yyyy}  ·  {m.Text}").ToList();
    }

    private List<string> CollegeMilestoneLines(CollegeWorld cw) =>
        cw.Stories.Told.Where(x => x.Key == "1000points" && x.TeamId == Session.HumanTeam.Id).Select(x => (x.Date, x.Text))
            .Concat(cw.MyCareer.Milestones.Select(m => (m.Date, Text: "You: " + m.Text)))
            .OrderByDescending(m => m.Date).Take(40).Select(m => $"{m.Date:MMM d, yyyy}  ·  {m.Text}").ToList();
}
