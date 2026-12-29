using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Hardwood.Core.Jobs;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One of the coach's attributes, with what it does.</summary>
public sealed class ProfileAttrRow
{
    public string Label { get; init; } = "";
    public int Value { get; init; }
    public string What { get; init; } = "";
}

/// <summary>
/// Run 278 (Danny's Dec 1 note `-coach-profile`): "not sure why rival coaches and your coaching career is in the board tab.
/// should be a separate profile tab for the user coach with this and any other personal record keeping data." The Profile
/// page is you: who you are, your reputation, your coaching attributes, the jobs you've held, your honours, your college
/// career book and coaching tree, and the rival coaches you face. It reads only, your look on the sideline apart (visual run V7).
/// </summary>
public sealed partial class ProfileViewModel : PageViewModel
{
    public override string Title => "Profile";
    public ProfileViewModel(MainViewModel shell) : base(shell) { }
    public Avalonia.Media.Color Accent => ThemeService.AccentFor(Session.HumanTeam);

    [ObservableProperty] private string _coachName = "";
    [ObservableProperty] private string _coachBio = "";
    /// <summary>Run 280 (Danny's -flags): your nationality, for the flag beside your bio.</summary>
    [ObservableProperty] private string _coachNationality = "";
    [ObservableProperty] private string _currentJob = "";
    [ObservableProperty] private double _reputation;
    [ObservableProperty] private string _reputationText = "";
    [ObservableProperty] private string _reputationNote = "";
    [ObservableProperty] private List<Chip> _summaryChips = new();
    public ObservableCollection<ProfileAttrRow> CoachAttrs { get; } = new();
    [ObservableProperty] private string _attrNote = "";

    /// <summary>Jobs held, newest first (the one you hold first of all).</summary>
    public ObservableCollection<string> Jobs { get; } = new();
    public ObservableCollection<string> Honours { get; } = new();
    [ObservableProperty] private bool _hasHonours;
    [ObservableProperty] private string _honoursNote = "";

    // Slice 10 (run 201), moved from the Board page: your college coaching career.
    [ObservableProperty] private bool _hasMyCareer;
    [ObservableProperty] private string _myCareerHeadline = "";
    [ObservableProperty] private string _myCareerNote = "";
    public ObservableCollection<string> MyCareerSeasons { get; } = new();
    public ObservableCollection<string> MyCareerMilestones { get; } = new();
    public ObservableCollection<string> MyCareerTree { get; } = new();
    [ObservableProperty] private bool _hasMyMilestones;
    [ObservableProperty] private bool _hasMyTree;

    // Slice 9 (run 200), moved from the Board page: the head coaches you face, your rivals' first, then your conference's.
    public ObservableCollection<CarouselRow> RivalCoachRows { get; } = new();
    [ObservableProperty] private bool _hasRivalCoaches;
    [ObservableProperty] private string _rivalCoachesNote = "";

    public override void Refresh()
    {
        var s = Session; var coach = s.Coach;
        CoachName = coach.Name;
        // K14 (run 133): a coaching licence is a pro thing; a college head coach's line leaves it out.
        CoachNationality = coach.Nationality;
        CoachBio = $"Age {coach.Age(s.Today)} · {coach.Nationality} · {BoardViewModel.Bio(coach.Background)}" + (s.InCollege ? "" : $" · licence {coach.Licence}");
        CurrentJob = s.Employed
            ? $"Head coach of {s.HumanTeam.TheFullName} since {(s.Job.HiredOn == default ? JobRecords.Season(s.Job.HiredSeason > 0 ? s.Job.HiredSeason : s.League.Season) : s.Job.HiredOn.ToString("MMM d, yyyy"))}."
            : "Out of work. Open jobs are on the Board page.";
        Reputation = coach.Reputation;
        ReputationText = $"{coach.Reputation:0} ({ReputationWord(coach.Reputation)})";
        // Board.SeasonEnd (the record and the stage reached, weighted by the league's prestige), GameSession's sacking (−5) and
        // Resign (−2), and the national team's windows and tournaments (GameSession.NationalJob).
        ReputationNote = "How the basketball world rates you, 0 to 100. Each season moves it: a winning record lifts it and a losing one lowers it, "
            + "and going deep (a title, a final, a long March) adds more. Success in a smaller league counts for less. "
            + "A sacking costs 5 and resigning 2, and a national team's results move it too. Clubs and programs look at it when you apply.";

        CoachAttrs.Clear();
        foreach (var a in Enum.GetValues<CoachAttr>()) CoachAttrs.Add(new ProfileAttrRow { Label = Coach.Label(a), Value = coach[a], What = Coach.Describe(a) });
        // GameSession.CoachGrowth: one point in up to two attributes a season, never past 20.
        AttrNote = $"{Coach.MinAttr} to {Coach.MaxAttr}; 10 is neutral. The effects are small on purpose: a great coach tilts games, he doesn't win them alone. "
            + "At the end of a season you can gain a point in up to two: Motivation for press conferences and locker-room moments you front yourself, "
            + "Man management for one-on-one talks, Tactics for a season of 20+ games at .600 or better, Development for planning young players' training yourself.";

        Jobs.Clear();
        if (s.Employed)
        {
            // Review of PR #349: your own games (H225: not the club's before you came), and a summer hire's season is next year's (H80).
            if (s.Job.HiredSeason > s.League.Season)
                Jobs.Add($"{s.HumanTeam.FullName}, from {JobRecords.Season(s.Job.HiredSeason)}: current job (starts with the new season)");
            else
            {
                var rec = s.MyRecord;
                bool mid = s.Job.HiredSeason == s.League.Season;
                int w = Math.Max(0, rec.Wins - (mid ? s.Job.HiredWins ?? 0 : 0)), l = Math.Max(0, rec.Losses - (mid ? s.Job.HiredLosses ?? 0 : 0));
                Jobs.Add($"{s.HumanTeam.FullName}, {JobRecords.Season(s.League.Season)}: current job ({w}-{l} this season{(w + l < rec.Wins + rec.Losses ? ", your games" : "")})");
            }
        }
        foreach (var h in coach.History.AsEnumerable().Reverse()) Jobs.Add(JobRecords.Line(h)); // H19 (run 93): season labels
        if (Jobs.Count == 0) Jobs.Add("No jobs yet.");

        Honours.Clear();
        foreach (var h in s.CoachHonours()) Honours.Add(h.Text);
        HasHonours = Honours.Count > 0;
        HonoursNote = HasHonours ? "Titles, cups, finals and Coach of the Year awards with the clubs and programs you coached, and medals with your national teams."
            : "None yet. League titles, cups and college national titles, finals reached and Coach of the Year awards with your clubs and programs, and medals with a national team, are listed here.";

        int seasons = s.SeasonsCoached();
        int jobs = coach.History.Select(h => h.TeamId).Append(s.Employed ? s.HumanTeam.Id : -1).Where(id => id >= 0).Distinct().Count();
        SummaryChips = new List<Chip>
        {
            new("Seasons coached", seasons.ToString(), s.Employed ? "counting this one" : "out of work now"), // H317 (run 408)
            new("Clubs and programs", jobs.ToString()),
            new("Honours", Honours.Count.ToString(), "titles, finals, awards"),
        };

        RefreshMyCareer();
        RefreshRivalCoaches();
        RefreshDrawn();
    }

    /// <summary>The word for a reputation (0-100) on the Profile page.</summary>
    public static string ReputationWord(double r) => r switch
    {
        >= 80 => "world class", >= 65 => "highly respected", >= 50 => "respected", >= 35 => "known", >= 20 => "little known", _ => "unknown",
    };

    /// <summary>Slice 9 (run 200): the other benches in your world: each coach's style, his record at the program and in his
    /// career, his reputation, and your series with his program.</summary>
    private void RefreshRivalCoaches()
    {
        var s = Session;
        RivalCoachRows.Clear();
        HasRivalCoaches = s.Employed && s.InCollege && s.World.College != null;
        if (!HasRivalCoaches) return;
        var cw = s.World.College!;
        int me = s.HumanTeam.Id;
        string conf = cw.ConferenceOf[me];
        string confShort = Hardwood.Core.College.CollegeWorld.Conferences.First(c => c.Key == conf).Short;
        var rivals = cw.RivalsOf(me).Select(r => r.RivalId).ToList();
        var mates = cw.Programs.Where(p => p.Id != me && cw.ConferenceOf.GetValueOrDefault(p.Id) == conf && !rivals.Contains(p.Id))
            .Select(p => (p, b: cw.BenchOf(p.Id))).Where(x => x.b != null)
            .OrderByDescending(x => cw.ReputationOf(x.b!)).Select(x => x.p.Id);
        // The season-end review books the season into every bench (GameSession.SeasonEndCoaching → CollegeCoachingChanges, the
        // day the summer begins); until then it's added here. The review of PR #281: not judged by the carousel's moves, since a
        // spring with no changes posts none.
        bool booked = cw.Season.ChampionId != null && s.Phase == Hardwood.Core.Season.SessionPhase.Offseason;
        foreach (int id in rivals.Concat(mates).Distinct())
        {
            if (cw.Program(id) is not { } t || cw.BenchOf(id) is not { } c) continue;
            int rep = cw.ReputationOf(c);
            // H213 (run 212): the book counts completed seasons only (it adds a season each spring), so the games played this
            // season are added here: Virginia's coach read "in his first season: 0-0 here" after a 32-5 season.
            var (nw, nl) = booked ? (0, 0) : cw.RegularSeasonRecord(id); // the book counts the regular season
            string here = $"{c.Wins + nw}-{c.Losses + nl}";
            string career = c.CareerWins + c.CareerLosses > c.Wins + c.Losses ? $"; {c.CareerWins + nw}-{c.CareerLosses + nl} in his career" : "";
            string honours = (c.Bids > 0 ? $", {c.Bids} NCAA bid{(c.Bids == 1 ? "" : "s")}" : "") + (c.Titles > 0 ? $", {c.Titles} title{(c.Titles == 1 ? "" : "s")}" : "");
            string series = cw.SeriesLine(me, id) is { } line ? $" {UpperFirst(line)}." : "";
            RivalCoachRows.Add(new CarouselRow
            {
                Team = t,
                Detail = $"{c.Name}, {Hardwood.Core.College.RivalCoaches.StyleText(c.Style)}, {c.SeasonText}: {here} here{career}{honours}. "
                    + $"Reputation {rep} ({Hardwood.Core.College.RivalCoaches.ReputationWord(rep)}).{series}",
                Tag = rivals.Contains(id) ? "Rival" : confShort,
            });
        }
        HasRivalCoaches = RivalCoachRows.Count > 0;
        RivalCoachesNote = "The men on the other benches: your rivals first, then your conference by reputation. A coach's style is how he wins "
            + "and how he recruits; his quotes follow your rivalry games, and he's named when he beats you to a recruit.";
    }

    /// <summary>Slice 10 (run 201): your college career as the coaching book keeps it (read-only: nothing here writes the book).</summary>
    private void RefreshMyCareer()
    {
        var s = Session;
        MyCareerSeasons.Clear(); MyCareerMilestones.Clear(); MyCareerTree.Clear();
        var cw = s.World.College;
        var book = s.MyCoachBook;
        bool live = s.CoachingThisCollegeSeason && cw != null;
        HasMyCareer = cw != null && (s.Employed && s.InCollege || book.Seasons.Count > 0);
        HasMyMilestones = HasMyTree = false;
        if (!HasMyCareer) return;
        int w = book.Wins, l = book.Losses, n = book.Seasons.Count;
        string Plural(int k, string one, string many) => k == 1 ? $"1 {one}" : $"{k} {many}";
        MyCareerHeadline = n == 0 ? (book.Partial ? $"{s.Coach.Name}: your seasons count from this one (the book is newer than this save)."
                : live && cw!.Season.ChampionId != null ? $"{s.Coach.Name}: your first college season is over; it goes in the book at the athletic director's review."
                : live ? $"{s.Coach.Name}: your first college season is under way." : $"{s.Coach.Name}: your first college season starts in the fall.")
            : $"{s.Coach.Name}: {w}-{l} ({(w / (double)Math.Max(1, w + l)):.000}) in {Plural(n, "season", "seasons")}"
              + $" · {Plural(book.Bids, "NCAA bid", "NCAA bids")}" + (book.FinalFours > 0 ? $" · {Plural(book.FinalFours, "Final Four", "Final Fours")}" : "")
              + (book.Titles > 0 ? $" · {Plural(book.Titles, "national title", "national titles")}" : "");
        if (live && !book.Seasons.Any(x => x.Year == s.League.Season))
        {
            var rec = s.MyRecord;
            MyCareerSeasons.Add($"{Hardwood.Core.College.CollegeAwards.SeasonText(s.League.Season)} · {s.HumanTeam.FullName} · {rec.Wins}-{rec.Losses}{(cw!.Season.ChampionId != null ? " (season over; counted at the review)" : " so far")}");
        }
        foreach (var x in book.Seasons.OrderByDescending(x => x.Year))
            MyCareerSeasons.Add($"{Hardwood.Core.College.CollegeAwards.SeasonText(x.Year)} · {x.Program} · {x.Wins}-{x.Losses}"
                + (x.Seed > 0 ? $" · {x.Seed} seed, {Hardwood.Core.College.CollegeAwardsText.Reached(x.Reached)}" : ""));
        foreach (var m in book.Milestones.OrderByDescending(m => m.Date).Take(8))
            MyCareerMilestones.Add($"{m.Date:MMM d, yyyy} · {m.Text}");
        foreach (var b in book.Tree)
        {
            var now = cw!.BenchNamed(b.Name);
            string runs = s.LeanedBenchOf(b.Name) is { } lb ? $" Runs your {s.LeanText(lb)}."   // career ties step 6
                : b.System is { } bs && b.Scheme is { } bd ? $" Took your {Hardwood.Core.Season.GameSession.LeanWords(bs, bd)}." : "";
            MyCareerTree.Add(now != null && cw.Program(now.ProgramId) is { } t
                ? $"{b.Name}: head coach at {t.FullName}, {now.SeasonText} ({now.Record}; reputation {cw.ReputationOf(now)}). From your staff, spring {b.Year}.{runs}"
                : $"{b.Name}: left your staff for {b.Program} in spring {b.Year}; no longer a head coach.{runs}");
        }
        HasMyMilestones = MyCareerMilestones.Count > 0;
        HasMyTree = MyCareerTree.Count > 0;
        MyCareerNote = "Your college seasons count the day the athletic director reviews them. Milestones are told once, in your inbox and the news. "
            + $"Once you've had {Hardwood.Core.College.CoachingLegacy.TreeSeasons} seasons at your program, an assistant of yours (coaching {Hardwood.Core.College.CoachingLegacy.TreeCoaching}+) may take a head job in the spring. "
            + $"A coach who leaves a program after {Hardwood.Core.College.CoachingLegacy.HallSeasons}+ winning seasons with {Hardwood.Core.College.CoachingLegacy.HallBids}+ NCAA bids, "
            + $"or {Hardwood.Core.College.CoachingLegacy.TitleSeasons}+ seasons with a national title, joins its Hall of Fame ({Hardwood.Core.College.CoachingLegacy.LetGoWait} years later, unless he retired there). You too.";
    }

    private static string UpperFirst(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}
