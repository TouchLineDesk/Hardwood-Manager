using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Jobs;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 527: one stretch of the confidence gauge.</summary>
public sealed record GaugeArc(Geometry Shape, IBrush Ink, string Tip);

/// <summary>Run 527: one coach on the hot seat board (or one new to his bench, without a heat). Opens his club.</summary>
public sealed record SeatRow(string Name, string Club, string Why, string Heat, IBrush HeatBg, IBrush HeatFg, IReadOnlyList<IBrush> Bars, bool OnFire, string Tip, IRelayCommand Open)
{
    public bool HasHeat => Heat.Length > 0;
}

/// <summary>
/// Run 527 (broadcast package item 6, `danny-broadcast-graphics-dec22`; Danny's canvas board "Hot seat and board confidence",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the HSN board on the Board page: your board's confidence on a gauge with
/// the game's own zones, where the next game would send it, and the coaches around your league by how hot their seats are.
/// Read from <see cref="HotSeat"/>.
/// </summary>
public sealed partial class BoardViewModel
{
    [ObservableProperty] private bool _hasHotSeat;
    [ObservableProperty] private string _hsYours = "";
    [ObservableProperty] private string _hsNumber = "";
    [ObservableProperty] private IBrush _hsInk = Brushes.White;
    [ObservableProperty] private string _hsMood = "";
    [ObservableProperty] private string _hsLine = "";
    [ObservableProperty] private string _hsMove = "";
    [ObservableProperty] private IReadOnlyList<GaugeArc> _hsArcs = Array.Empty<GaugeArc>();
    [ObservableProperty] private Geometry? _hsTick;
    [ObservableProperty] private string _hsTickText = "";
    /// <summary>The needle: degrees from straight up, −90 at 0 and 90 at 100.</summary>
    [ObservableProperty] private double _hsNeedle = -90;
    [ObservableProperty] private IReadOnlyList<StageTab> _hsNext = Array.Empty<StageTab>();
    [ObservableProperty] private string _hsAround = "";
    [ObservableProperty] private string _hsAroundNote = "";
    [ObservableProperty] private IReadOnlyList<SeatRow> _hsRows = Array.Empty<SeatRow>();
    /// <summary>Bumped when there is news on the board, so the view plays its entrance.</summary>
    [ObservableProperty] private int _hsStamp;
    /// <summary>Where the needle starts its entrance: last week's confidence.</summary>
    public double HsNeedleFrom { get; private set; } = -90;
    /// <summary>An entrance the viewer hasn't seen yet (the page is filled before its view exists).</summary>
    public bool HsEntranceDue { get; set; }

    private HotSeat? _seat;
    private GameSession? _seatOf;
    private (double, DateOnly?) _seatKey;
    private (DateOnly, int)? _peekGame;
    private int _peek;   // 0 now, 1 after a win, 2 after a loss
    private string _moodWord = "", _paceWhy = "";
    private Color _moodInk;

    private static readonly IBrush HsGold = Drawn.B("#F2B632"), HsGoldInk = Drawn.B("#141007"), HsOff = Drawn.B("#2A3243"),
        HsHotBg = Drawn.B("#3A1D22"), HsHot = Drawn.B("#FF7B72"), HsHotBar = Drawn.B("#FF5E5E"), HsWarmBg = Drawn.B("#3A2F12"), HsWarm = Drawn.B("#F2C94C"),
        HsCoolBg = Drawn.B("#13392A"), HsCool = Drawn.B("#34D399");

    public static double NeedleAt(double confidence) => Math.Clamp(confidence, 0, 100) * 1.8 - 90;

    private static (double X, double Y) OnGauge(double confidence, double radius)
    {
        double a = Math.PI * (1 - Math.Clamp(confidence, 0, 100) / 100);
        return (220 + radius * Math.Cos(a), 220 - radius * Math.Sin(a));
    }

    private static Geometry Arc(double from, double to)
    {
        var (a, b) = (OnGauge(from, 190), OnGauge(to, 190));
        return Geometry.Parse(string.Create(CultureInfo.InvariantCulture, $"M{a.X:0.##},{a.Y:0.##} A190,190 0 0 1 {b.X:0.##},{b.Y:0.##}"));
    }

    /// <summary>H885 (bug run B10): a final warning sets the rating to its line, which lifts a man below it: "Season review: +7" after 5-45.</summary>
    public static bool WarnedRise(GameSession s, double moved) => moved >= 0.5 && s.Job.WarnedSeason != 0 && s.Job.WarnedSeason == s.League.Season;

    private void FillHotSeat(BoardOutlook? outlook, bool reviewed, bool hiredAfter)
    {
        var s = Session;
        _seat = s.HotSeat(outlook);
        if (_seat is not { } x) { HasHotSeat = false; _seatOf = null; return; }
        var o = s.HumanTeam.Owner;
        bool college = s.InCollege;
        string boss = college ? "athletic director" : "board";
        double sack = Board.SackLine(o);
        string low = LowWord(s);
        bool oneBand = low == "Under pressure"; string both = $"{sack:0}–50 Under pressure, with a winning record (below 35 critical with a losing one)";   // H1071 (bug run B12): as the bar
        HsArcs = new GaugeArc[]
        {
            new(Arc(0, sack), Ink("#8E2B2B"), $"0–{sack:0} {low}, sack zone: after a season review below {sack:0} the job itself is in question"),
            new(Arc(sack, 35), Ink(oneBand ? "#F2B632" : "#FF5E5E"), oneBand ? both : $"{sack:0}–35 {low} (under pressure, with a winning record)"), new(Arc(35, 50), Ink("#F2B632"), oneBand ? both : "35–50 Under pressure"),
            new(Arc(50, 70), Ink("#A3D977"), "50–70 Stable"), new(Arc(70, 100), Ink("#34D399"), "70+ Secure"),
        };
        (_moodWord, string colour) = MoodNow(s);
        _moodInk = C(colour);
        _paceWhy = reviewed ? "The season is reviewed. The next goal comes with the new season."
            : outlook?.Drivers.FirstOrDefault(d => d.Label == "Pace") is { } pace ? pace.Text + "."
            : hiredAfter && !s.HiredForNextSeason ? "The regular season is done. The review comes when your season ends."   // hired before a playoff (run 550)
            : hiredAfter || s.NotYetJudged || s.MyBoardRecord.Games < 5 ? $"The {boss} starts judging you after five {LeagueGames(s)}."
            : "The regular season is done. The review comes when your season ends.";
        HsYours = college ? "AD APPROVAL RATING" : "BOARD APPROVAL RATING";
        double moved = x.Before is { } was ? x.Confidence - was : 0;
        HsMove = Math.Abs(moved) < 0.5 ? "" : reviewed && WarnedRise(s, moved) ? "Final warning" : $"{(moved > 0 ? "▲" : "▼")} {Math.Abs(moved):0} {(reviewed ? "at the review" : "since last week")}";

        var key = (Math.Round(x.Confidence, 1), s.Job.History.Count > 0 ? s.Job.History[^1].Date : (DateOnly?)null);
        bool fresh = _seatOf != s || _seatKey != key;
        (_seatOf, _seatKey) = (s, key);
        // Review: a preview belongs to one game; once it is played the needle is back on today.
        var game = x.Next is { } g ? (g.Date, g.Opponent.Id) : ((DateOnly, int)?)null;
        if (fresh || game == null || game != _peekGame) _peek = 0;
        _peekGame = game;
        if (fresh) HsEntranceDue = true;
        HsNeedleFrom = NeedleAt(x.Before ?? x.Confidence);
        HasHotSeat = true;
        DrawGauge();
        DrawSeats(x, college);
        if (fresh) HsStamp++;
    }

    private void Peek(int which)
    {
        _peek = _peek == which ? 0 : which;
        DrawGauge();
    }

    private static string HsDay(DateOnly d, DateOnly today) => d == today ? "tonight" : d == today.AddDays(1) ? "tomorrow" : "on " + d.ToString("ddd, MMM d", CultureInfo.InvariantCulture);

    private void DrawGauge()
    {
        var x = _seat!; var s = Session;
        string foe = "", day = "";
        if (x.Next is { } n)
        {
            foe = (n.Home || n.Neutral ? "vs " : "at ") + (s.InCollege ? n.Opponent.City : Hardwood.Core.Presentation.ClubNames.Alone(n.Opponent, s.HumanTeam));
            day = HsDay(n.Date, s.Today);
            bool cupFirst = s.NextClubGame is { } soon && soon.Date < n.Date;   // review: a EuroLeague or cup tie comes first
            string tip = $"Where confidence would head after your next league game, {foe} {day}, with everything else as it is today. Each weekly check closes part of the gap.";
            StageTab Side(int i, string word, double to, IBrush bg, IBrush fg) => new($"{word} {(n.Date == s.Today ? "tonight" : cupFirst ? "next league game" : "next game")}: {(cupFirst ? "" : "heading for ")}{to:0}", _peek == i ? HsGold : bg, _peek == i ? HsGoldInk : fg, new RelayCommand(() => Peek(i)), true, tip);
            // H735 (run 532): two buttons with the same number say nothing; one line says the game won't change it.
            HsNext = $"{n.IfWin:0}" == $"{n.IfLose:0}" ? new[] { Side(1, "Win or lose", n.IfWin, HsCoolBg, HsCool) }
                : new[] { Side(1, "Win", n.IfWin, HsCoolBg, HsCool), Side(2, "Lose", n.IfLose, HsHotBg, HsHot) };
        }
        else HsNext = Array.Empty<StageTab>();

        double show = _peek == 0 || x.Next == null ? x.Confidence : _peek == 1 ? x.Next.IfWin : x.Next.IfLose;
        HsNumber = $"{show:0}";
        HsInk = _peek == 0 ? new SolidColorBrush(_moodInk) : HsGold;
        HsMood = _peek == 0 ? _moodWord : _peek == 1 ? "Heading for, with a win" : "Heading for, with a loss";
        HsLine = _peek == 0 ? _paceWhy : $"{Upper(foe)} {day}. Confidence is {x.Confidence:0} now and moves a little each week.";
        if (x.Heading is { } h && Math.Abs(h - x.Confidence) >= 0.5)
        {
            var (a, b) = (OnGauge(h, 166), OnGauge(h, 214));
            HsTick = Geometry.Parse(string.Create(CultureInfo.InvariantCulture, $"M{a.X:0.##},{a.Y:0.##} L{b.X:0.##},{b.Y:0.##}"));
            HsTickText = $"The white mark: heading for {h:0} at this pace";
        }
        else { HsTick = null; HsTickText = ""; }
        HsNeedle = NeedleAt(show);
    }

    private static string Upper(string t) => Board.Upper(t);

    private void DrawSeats(HotSeat x, bool college)
    {
        var s = Session;
        string place = college ? $"THE {s.MyConference?.Short.ToUpperInvariant() ?? "CONFERENCE"}" : s.InNabl ? $"THE {Hardwood.Core.Names.Brand.TopShort}" : "THE LEAGUE";
        HsAround = $"AROUND {place}";
        string more = x.MoreFaces > 0 ? $" (and {x.MoreFaces} more)" : "";
        HsAroundNote = x.State switch
        {
            HotSeat.Stage.Live => "",
            HotSeat.Stage.Settled => x.NewFaces.Count > 0 ? $"The season's coaching changes{more}:" : "No coaching changes to report.",
            _ => (x.NewFaces.Count > 0 ? $"New on the bench{more}. " : "") + "The seats warm up once clubs have played " + (s.InNabl ? "ten" : "six") + " games.",
        };
        // A school or an NBA city (the nickname when two clubs share one); a club elsewhere goes by its own name.
        string Club(Hardwood.Core.Model.Team t) => college ? t.City : !s.InNabl ? t.FullName : s.League.Teams.Count(o => o.City == t.City) > 1 ? t.Name : t.City;
        string end = college ? "in the spring" : "at the season's end";
        HsRows = x.Seats.Select(r =>
        {
            var (bg, fg, bar) = r.Heat >= 4 ? (HsHotBg, HsHot, HsHotBar) : r.Heat == 3 ? (HsWarmBg, HsWarm, HsGold) : (HsCoolBg, HsCool, HsCool);
            string odds = r.Chance < 0.01 ? "under 1%" : $"about {r.Chance * 100:0}%";
            return new SeatRow(r.Coach, $"{Club(r.Team)} · {r.Wins}-{r.Losses}", r.Why, HotSeat.HeatNames[r.Heat], bg, fg, Enumerable.Range(1, 5).Select(k => k <= r.Heat ? bar : HsOff).ToList(), r.Heat == 5,
                $"{r.Team.FullName}: {odds} to be let go {end} if the season {(r.Final ? "stands" : "goes on like this")}. {(college ? "Athletic director" : "Owner")} {r.Team.Owner.Name}: {r.Team.Owner.Style.ToLowerInvariant()}. Open the {(college ? "program" : "club")}.",
                new RelayCommand(() => Shell.ShowTeam(r.Team)));
        }).Concat(x.NewFaces.Select(f => new SeatRow(f.Coach.Length > 0 ? f.Coach : "Job open", Club(f.Team), f.Line, "", HsOff, HsCool, Array.Empty<IBrush>(), false, $"{f.Team.FullName}. Open the {(college ? "program" : "club")}.", new RelayCommand(() => Shell.ShowTeam(f.Team))))).ToList();
    }
}
