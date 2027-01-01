using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Hardwood.Core.College;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>A row of the Legacy tab's player list: a former college player of yours and where he is now.</summary>
public sealed record FormerRow(Player Player, string Name, string Years, string YearsTip, Team? Club, string Now, string Drafted, string Note, IBrush NoteFg)
{
    public bool HasNote => Note.Length > 0;
}
/// <summary>A program's Hall of Fame case: the two routes of the coaches' rule, with your numbers against each.</summary>
public sealed record HallCaseRow(Team Program, string Name, string Status, IBrush StatusFg, string Route1, string Route2, string Tip);
/// <summary>A former player of yours who coaches now.</summary>
public sealed record CoachingRow(Player Player, string Name, string Line);

/// <summary>Run 493 (L9): one cell of a climb column: a tier's square, filled where the club played that season.</summary>
public sealed record ClimbCell(IBrush Fill, IBrush Line);
/// <summary>Run 493: a tier's name beside the climb's columns.</summary>
public sealed record ClimbTier(string Name);
/// <summary>Run 493: one season of the climb, drawn as a column of five tiers (the top league at the top).</summary>
public sealed record ClimbColumn(string Season, string Record, string Tip, List<ClimbCell> Cells, IBrush SeasonFg);
/// <summary>Run 493: a man on today's roster who was with you lower down.</summary>
public sealed record CameUpRow(Player Player, string Name, string Line);

/// <summary>Career ties step 4: the Legacy tab of your profile, read-only.</summary>
public sealed partial class ProfileViewModel
{
    public bool IsLegacy => View == 3;
    [ObservableProperty] private List<DrawnFact> _legacyFacts = new();
    [ObservableProperty] private List<FormerRow> _formerRows = new();
    [ObservableProperty] private string _formerEmpty = "";
    [ObservableProperty] private string _formerMore = "";
    [ObservableProperty] private List<HallCaseRow> _hallCaseRows = new();
    [ObservableProperty] private bool _hasHallCases;
    [ObservableProperty] private bool _hasCollegePast = true;
    [ObservableProperty] private List<CoachingRow> _coachingRows = new();
    [ObservableProperty] private bool _hasCoachingRows;
    // Run 493 (L9): the climb.
    [ObservableProperty] private bool _hasClimb;
    [ObservableProperty] private string _climbHeadline = "";
    [ObservableProperty] private string _climbNote = "";
    [ObservableProperty] private List<ClimbTier> _climbTiers = new();
    [ObservableProperty] private List<ClimbColumn> _climbColumns = new();
    [ObservableProperty] private List<CameUpRow> _cameUpRows = new();
    [ObservableProperty] private string _cameUpEmpty = "";

    /// <summary>The list shows this many; the rest are counted below it.</summary>
    public const int FormerShown = 60;

    private void BuildLegacy()
    {
        if (View != 3) return; // built when the tab is open (it reads every former player's roots)
        var s = Session; var cw = s.World.College;
        BuildClimb(s);
        var former = s.FormerPlayers();
        int top = former.Count(x => x.Level == 0), pros = former.Count(x => x.Level is 0 or 1), drafted = former.Count(x => x.Player.Draft != null);
        int halls = former.Count(x => x.Hall.Length > 0);
        string topName = Hardwood.Core.Names.Brand.TopShort;
        // H1095 (bug run B16): for a coach who never had a college job the counts are all 0 and can't be anything else: one line instead.
        HasCollegePast = s.InCollege || former.Count > 0 || cw?.MyCareer.Seasons.Count > 0;
        LegacyFacts = !HasCollegePast ? new() : new()
        {
            new("PLAYED FOR YOU", former.Count.ToString(), Drawn.Ink, "Players you coached in college, counted by your finished seasons at their program. Your roster today isn't counted."),
            new(topName.ToUpperInvariant(), top.ToString(), top > 0 ? Drawn.Gold : Drawn.Ink, $"Of them, on a {topName} roster today."),
            new("PROS", pros.ToString(), Drawn.Ink, $"On a pro roster today: the {topName}, its lower tiers or abroad."),
            new("DRAFTED", drafted.ToString(), Drawn.Ink, "Taken in a draft, whenever and wherever they are now."),
            new("HALL OF FAME", halls.ToString(), halls > 0 ? Drawn.Gold : Drawn.Ink, "In the league's Hall of Fame or their program's."),
        };
        FormerRows = former.Take(FormerShown).Select(x =>
        {
            var f = x.For;
            string note = x.Hall.Length > 0 ? x.Hall : x.After ?? "";
            return new FormerRow(x.Player, x.Player.Name, $"{cw?.Program(f.ProgramId)?.City ?? f.Program} {f.Years}",
                $"Played for you at {f.Program}: {Drawn.Plural(f.Seasons, "season")} ({f.Years}).", x.Club, x.Now, x.Drafted, note, x.Hall.Length > 0 ? Drawn.Gold : Drawn.Grey);
        }).ToList();
        FormerMore = former.Count > FormerShown ? $"And {former.Count - FormerShown} more." : "";
        FormerEmpty = former.Count > 0 ? ""
            : cw == null ? "This world has no college game: the players you coach in college are listed here."
            : !HasCollegePast ? "This list starts with a college job: everyone who plays for you there is kept here, with where he is now."
            : cw.MyCareer.Seasons.Count == 0 ? "Your players are listed here from your first finished college season."
            : "None of your former players are on record yet: they're listed once they leave your program.";

        // Your Hall of Fame case at each program you coached, by the rule that decides it when you leave.
        HallCaseRows = s.HallCases().Select(h =>
        {
            string status = h.In ? "IN THE HALL" : h.GoesIn is { } goesIn ? $"GOES IN {goesIn}" : h.Earned ? "ON TRACK" : "NOT YET";
            var fg = h.In ? Drawn.Gold : h.GoesIn != null || h.Earned ? Drawn.Green : Drawn.Grey;
            string r1 = $"Long road: {h.Seasons}/{CoachingLegacy.HallSeasons} seasons · {h.Pct:.000}/{CoachingLegacy.HallPct:.000} · {h.Bids}/{CoachingLegacy.HallBids} bids";
            string r2 = $"Or a title: {h.Seasons}/{CoachingLegacy.TitleSeasons} seasons · {h.Titles}/1 titles";
            string tip = $"{h.Program.FullName}: {CoachingLegacy.CoachLine(h.Seasons, h.Wins, h.Losses, h.Bids, h.Titles)} (finished seasons). "
                + $"A coach goes in after {CoachingLegacy.HallSeasons}+ seasons at {CoachingLegacy.HallPct:.000}+ with {CoachingLegacy.HallBids}+ NCAA bids, "
                + $"or after {CoachingLegacy.TitleSeasons}+ seasons with a national title ({CoachingLegacy.LetGoWait} years later, unless he retired there)."
                + (h.In ? " You're in." : h.GoesIn is { } on ? $" You've left, so you go in in the spring of {on}." : h.Earned ? " Your finished seasons meet it; the season you leave in counts too, so a bad last season can still cost the long road." : "");
            return new HallCaseRow(h.Program, h.Program.FullName, status, fg, r1, r2, tip);
        }).ToList();
        HasHallCases = HallCaseRows.Count > 0;

        // Former players of yours who coach now: from college (played for you), or who played their last season for you.
        var rows = new List<CoachingRow>();
        var retired = s.League.Retired.GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var sc in s.SecondCareerBook.People.Where(x => x.Job != null))
        {
            if (!retired.TryGetValue(sc.PlayerId, out var p)) continue;
            if (!sc.IsYours && s.PlayedForYou(p) == null) continue;
            if (s.SecondCareerLine(p) is not { } line) continue;
            string what = line.Replace("After playing: ", "");
            // Career ties step 6: a head coach who played for you runs what you ran then.
            if (s.LeanedBenchOf(sc.Name) is { } lb) what += $" Runs your {s.LeanText(lb)}.";
            rows.Add(new CoachingRow(p, p.Name, char.ToUpperInvariant(what[0]) + what[1..]));
        }
        CoachingRows = rows.OrderBy(r => r.Name, StringComparer.Ordinal).ToList();
        HasCoachingRows = rows.Count > 0;
    }

    /// <summary>Run 493 (L9): your US club's climb through the tiers under you, and the men who came up with you.</summary>
    private void BuildClimb(GameSession s)
    {
        var climb = s.TheClimb();
        HasClimb = climb != null;
        if (climb == null) return;
        ClimbHeadline = $"{climb.Club.FullName}: {char.ToLowerInvariant(climb.Headline[0])}{climb.Headline[1..]}";
        ClimbTiers = Enumerable.Range(1, 5).Select(t => new ClimbTier(s.UsTierShort(t) is { Length: > 0 } n ? n : $"Tier {t}")).ToList();
        ClimbColumns = climb.Steps.Select((st, i) =>
        {
            // Up or down: the next season's tier (a summer moves the club after the season it went up in).
            int next = i + 1 < climb.Steps.Count ? climb.Steps[i + 1].Tier : st.Tier;
            var fill = st.Now ? Drawn.Blue : next < st.Tier ? Drawn.Green : next > st.Tier ? Drawn.Red : Drawn.Gold;
            var cells = Enumerable.Range(1, 5).Select(t => t == st.Tier ? new ClimbCell(fill, fill) : new ClimbCell(Drawn.Track, Drawn.Line)).ToList();
            string season = JobRecords.Season(st.Season);
            string record = st.Now ? $"{st.Wins}-{st.Losses} now" : $"{st.Wins}-{st.Losses}";
            string tip = $"{JobRecords.Season(st.Season)}: {st.League} (tier {st.Tier}), {st.Wins}-{st.Losses}" + (st.Now ? ", this season so far." : st.Result.Length > 0 ? $": {st.Result}." : ".");
            return new ClimbColumn(season, record, tip, cells, st.Now ? Drawn.Blue : Drawn.Grey);
        }).ToList();
        ClimbNote = "Each column is a season of yours at the club, in the tier it played: green went up, red went down, blue is this season.";
        CameUpRows = climb.CameUp.Select(m => new CameUpRow(m.Player, m.Player.Name,
            $"With you since {JobRecords.Season(m.Since)}, in the {(s.UsTierShort(m.Tier) is { Length: > 0 } sh ? sh : m.League)} (tier {m.Tier})")).ToList();
        CameUpEmpty = CameUpRows.Count > 0 ? "" : climb.Steps.Count(x => !x.Now) == 0
            ? "Your first season here: the men who go up with you are listed here."
            : "Nobody on today's roster was with you in a lower tier here.";
    }
}
