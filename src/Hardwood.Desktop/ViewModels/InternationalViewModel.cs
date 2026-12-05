using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One national team in the ranking.</summary>
public sealed class NationRow
{
    public required NationalTeam Team { get; init; }
    public string Rank => Team.Rank > 0 ? Team.Rank.ToString() : "–";
    public string Code => Team.Nation.Code;
    public string Name => Team.Name;
    public string Zone => NationalTeams.ZoneName(Team.Nation.Zone);
    public string Strength => Team.Strength.ToString("F1");
    /// <summary>I3 (run 210): FIBA ranking points, and the move since the last window or tournament.</summary>
    public string Points => Team.Rank > 0 ? Team.Points.ToString("F0") : "–";
    public string Move { get; init; } = "";
    public int Pool => Team.Pool.Count;
    public string Star => Team.Squad.Count > 0 ? Team.Squad[0].Player.Name : "";
    public string Tip => $"{Name}, {Zone} · best player {Star} · {Pool} eligible players · strength {Strength}" + (Move == "" ? "" : $" ·{Move}");
    public bool Mine { get; init; }
}

/// <summary>One player in the selected nation's twelve, as your scouts see him.</summary>
public sealed class NationPlayerRow
{
    public int No { get; init; }
    public required Player Player { get; init; }
    public Team? Club { get; init; }
    public string ClubText { get; init; } = "";
    public bool HasClub => Club != null;
    public bool NoClub => Club == null;
    public string Pos => Player.PrimaryPosition.ToString();
    public int Age { get; init; }
    public string Ability { get; init; } = "";
    /// <summary>"Philadelphia 76ers · SG · 25".</summary>
    public string Line => $"{ClubText} · {Pos} · {Age}";
    public bool Mine { get; init; }
}

/// <summary>Run 280 (Danny's -flags): a line led by a nation's flag (a medal, a tournament's champion).</summary>
public sealed class FlagLine
{
    /// <summary>A FIBA code, or null for a line with no single nation (the flag is hidden).</summary>
    public string? Code { get; init; }
    public string Text { get; init; } = "";
    public bool HasFlag => !string.IsNullOrEmpty(Code);
    public override string ToString() => Text;
}

/// <summary>Run 280: one knockout game, each side with its flag.</summary>
public sealed class KnockoutRow
{
    public string Label { get; init; } = "";
    public string HomeCode { get; init; } = "";
    public string HomeName { get; init; } = "";
    public string AwayCode { get; init; } = "";
    public string AwayName { get; init; } = "";
    public string Score { get; init; } = "";
    public string Text => $"{Label}: {HomeName} {Score} {AwayName}";
    public override string ToString() => Text;
}

/// <summary>I6a (run 214): a federation's offer of its head coach's job.</summary>
public sealed class NationalOfferRow
{
    public string Code { get; init; } = "";
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    public required IRelayCommand Accept { get; init; }
    public required IRelayCommand Decline { get; init; }
}

/// <summary>I6a (run 214): one player in your nation's pool, with the button that puts him in your twelve or takes him out.</summary>
public sealed class NationPoolRow
{
    public required Player Player { get; init; }
    public Team? Club { get; init; }
    public bool HasClub => Club != null;
    public string Line { get; init; } = "";
    public string Ability { get; init; } = "";
    public bool Picked { get; init; }
    public bool CanPick { get; init; }
    /// <summary>N2 (run 334): the row's place in an open call-up: "12" (in the twelve), "16" (standby) or "" (not called up).</summary>
    public string Tag { get; init; } = "";
    public bool HasTag => Tag != "";
    public string TagTip => Tag == "12" ? "In your twelve" : "Called up (standby): in the sixteen, not the twelve";
    /// <summary>N2: the call-up's own button words and tip (null outside a call-up).</summary>
    public string? CallUpText { get; init; }
    public string? CallUpTip { get; init; }
    public bool? CallUpEnabled { get; init; }
    public string ButtonText => CallUpText ?? (Picked ? "Drop" : "Pick");
    public string ButtonTip => CallUpTip ?? (Picked ? "Take him out of your twelve" : CanPick ? "Put him in your twelve" : "Your twelve is full: drop someone first");
    public bool ButtonEnabled => CallUpEnabled ?? (Picked || CanPick);
    public required IRelayCommand Toggle { get; init; }
    /// <summary>N2: send a standby player home (shown only for a standby row before the deadline).</summary>
    public IRelayCommand? Release { get; init; }
    public bool CanRelease => Release != null;
}

public sealed class FibaEventRow
{
    public required FibaEvent Event { get; init; }
    public string Name => Event.Name;
    public string Dates => Event.Dates;
    public string Where => Event.Where;
    public string Note => Event.Note;
    public string When => $"{Event.Dates} · {Event.Where}";
    public bool Major => Event.Kind is FibaEventKind.WorldCup or FibaEventKind.Olympics;
}

/// <summary>N3b (run 327): one row of your group's table in the summer tournament card.</summary>
public sealed class SummerTableRow
{
    public int Pos { get; init; }
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string Record { get; init; } = "";
    public string Diff { get; init; } = "";
    public bool Mine { get; init; }
    public Avalonia.Media.FontWeight Weight => Mine ? Avalonia.Media.FontWeight.Bold : Avalonia.Media.FontWeight.Normal;
}

/// <summary>N3b (run 327): one of your nation's games in the summer tournament card ("W 85-77" with the opponent's flag).</summary>
public sealed class SummerResultRow
{
    public string Code { get; init; } = "";
    public string Opponent { get; init; } = "";
    public string Score { get; init; } = "";
    public string Day { get; init; } = "";
    public string Round { get; init; } = "";
    public bool Won { get; init; }
    public bool Live { get; init; }
    public string Letter => Won ? "W" : "L";
    private static readonly Avalonia.Media.IBrush WinBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#2E9E5B")),
        LossBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#C8463D"));
    public Avalonia.Media.IBrush LetterBrush => Won ? WinBrush : LossBrush;
    public string Tip => $"{Day} · {Round} · {(Won ? "won" : "lost")} {Score} v {Opponent}" + (Live ? " · you coached it live" : " · your assistant coached it");
}

/// <summary>N4 (run 335): one of your nation's games in its next window, with your club's game that day and who you coach.</summary>
public sealed class WindowGameRow
{
    public string Day { get; init; } = "";
    public string Code { get; init; } = "";
    /// <summary>"v Nigeria" / "at Nigeria".</summary>
    public string Opponent { get; init; } = "";
    /// <summary>"Spurs v BOS", or "" when the club is idle.</summary>
    public string Club { get; init; } = "";
    public bool Clash { get; init; }
    public bool NoClash => !Clash;
    public bool NationPicked { get; init; }
    public bool ClubPicked => Clash && !NationPicked;
    public string NationName { get; init; } = "";
    public string ClubName { get; init; } = "";
    public string Tip => Clash
        ? $"Same day as your club. You coach {(NationPicked ? NationName : ClubName)}; your assistant coaches {(NationPicked ? ClubName : NationName)}."
        : "Your club is idle: you coach this one (Watch games on).";
    public RelayCommand? PickNation { get; init; }
    public RelayCommand? PickClub { get; init; }
}

/// <summary>
/// International plan I1 (run 207): national teams picked from the whole world and ranked, the selected nation's twelve, and the
/// FIBA calendar. Read-only: <see cref="NationalTeams.Build(GameSession)"/> draws nothing and writes nothing.
/// </summary>
public sealed partial class InternationalViewModel : PageViewModel
{
    public override string Title => "International";
    public List<string> Zones { get; } = new() { "All zones", "Africa", "Americas", "Asia-Pacific", "Europe" };
    [ObservableProperty] private string _zone = "All zones";
    public ObservableCollection<NationRow> Nations { get; } = new();
    [ObservableProperty] private NationRow? _selected;
    public ObservableCollection<NationPlayerRow> Squad { get; } = new();
    public ObservableCollection<FibaEventRow> Calendar { get; } = new();
    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private string _squadTitle = "";
    /// <summary>Run 280: the selected nation's FIBA code, for the panel's flag.</summary>
    [ObservableProperty] private string? _squadCode;
    /// <summary>Run 280: the nation you coach (its flag leads the job panel), or null.</summary>
    [ObservableProperty] private string? _jobCode;
    [ObservableProperty] private string _squadNote = "";
    [ObservableProperty] private string _yours = "";

    // N3b (run 327): your nation's summer tournament while it holds the summer.
    [ObservableProperty] private bool _hasSummer;
    [ObservableProperty] private string _summerTitle = "";
    [ObservableProperty] private string _summerGroup = "";
    [ObservableProperty] private string _summerNext = "";
    [ObservableProperty] private string? _summerNextCode;
    public ObservableCollection<SummerTableRow> SummerTable { get; } = new();
    public ObservableCollection<SummerResultRow> SummerResults { get; } = new();

    // I2 (run 209): the latest World Cup played, read from the saved history.
    [ObservableProperty] private bool _hasCup;
    [ObservableProperty] private string _cupTitle = "";
    [ObservableProperty] private string _cupMedals = "";
    [ObservableProperty] private string _cupMvp = "";
    [ObservableProperty] private string _cupFive = "";
    public ObservableCollection<KnockoutRow> CupKnockouts { get; } = new();
    /// <summary>Run 280: gold, silver and bronze, each with its flag.</summary>
    public ObservableCollection<FlagLine> CupPodium { get; } = new();
    public ObservableCollection<string> CupGroups { get; } = new();
    public ObservableCollection<string> CupScorers { get; } = new();

    // I4 (run 211): every tournament played (newest first) and the medal table of the World Cups and Olympics.
    [ObservableProperty] private bool _hasHonours;
    [ObservableProperty] private string _medalNote = "";
    public ObservableCollection<FlagLine> Tournaments { get; } = new();
    public ObservableCollection<FlagLine> Medals { get; } = new();

    // I3 (run 210): the current qualifying cycle's groups and the latest window.
    [ObservableProperty] private bool _hasQualifying;
    [ObservableProperty] private string _qualTitle = "";
    [ObservableProperty] private string _qualNote = "";
    public ObservableCollection<string> QualGroups { get; } = new();

    // I6a (run 214): the national-team job: offers, your nation, and your twelve.
    [ObservableProperty] private string _jobTitle = "";
    [ObservableProperty] private string _jobNote = "";
    [ObservableProperty] private string _jobStatus = "";
    [ObservableProperty] private bool _coachingNation;
    [ObservableProperty] private bool _editingMine;
    [ObservableProperty] private string _poolNote = "";
    public ObservableCollection<NationalOfferRow> Offers { get; } = new();
    public ObservableCollection<NationPoolRow> Pool { get; } = new();
    /// <summary>N4 (run 335): your nation's games in its next window, clash days first-class.</summary>
    public ObservableCollection<WindowGameRow> WindowGames { get; } = new();
    [ObservableProperty] private string _windowTitle = "";
    /// <summary>How many of the pool the picker lists (the best by ability, plus every pick).</summary>
    public const int PoolShown = 30;

    private IReadOnlyList<NationalTeam> _teams = Array.Empty<NationalTeam>();

    public InternationalViewModel(MainViewModel shell) : base(shell) { }

    public override void Refresh()
    {
        var s = Session;
        _teams = NationalTeams.Ranked(s);
        int ranked = _teams.Count(t => t.Rank > 0);
        var hist = s.World.International;
        string basis = hist.Ranking.Count == 0
            ? "the FIBA world ranking (seeded from the real ranking and each twelve's strength; results move it from the first window)"
            : $"the FIBA world ranking, from results ({hist.Windows.Count} window{(hist.Windows.Count == 1 ? "" : "s")}, {Plural(hist.WorldCups.Count + hist.Olympics.Count + hist.Continentals.Count, "tournament")})";
        // H224 (run 228): the real ranking has 160-odd nations; the game models those that can field twelve.
        Summary = $"{ranked} nations modelled, ranked in {basis} · a country needs {NationalTeams.MinPool} players aged {NationalTeams.MinAge}+ anywhere in the world"
                  + Suspended(_teams.Where(t => t.Rank == 0).Select(t => t.Name).ToList());

        var mine = s.Employed ? s.HumanTeam.Roster.Select(p => p.Id).ToHashSet() : new HashSet<int>();
        var picked = _teams.SelectMany(t => t.Squad.Where(x => mine.Contains(x.Player.Id)).Select(x => (t, x))).ToList();
        Yours = !s.Employed ? "" : YoursLine(s, mine, picked.Select(z => (z.x.Player, z.t.Nation.Code)).ToList());

        FillJob();
        FillSummer();

        Calendar.Clear();
        foreach (var e in FibaCalendar.From(s.Today, 3)) Calendar.Add(new FibaEventRow { Event = e });
        FillCup(hist.Majors.LastOrDefault());
        FillHonours(hist);
        FillQualifying(hist);

        var keep = Selected?.Team.Name;
        string? pick = _selectCode; _selectCode = null;
        Fill();
        Selected = (pick != null ? Nations.FirstOrDefault(n => n.Code == pick) : null)
                   ?? Nations.FirstOrDefault(n => n.Name == keep)
                   ?? Nations.FirstOrDefault(n => n.Code == s.NationalJobState.Code)
                   ?? Nations.FirstOrDefault(n => n.Mine) ?? Nations.FirstOrDefault();
    }

    /// <summary>
    /// H408 (run 337): which of your players a national team has. While a qualifying window is the next FIBA event, the
    /// window's twelves (an NBA club keeps its players, K42), with any in a summer twelve but kept by your club named apart;
    /// otherwise the summer twelves.
    /// </summary>
    public static string YoursLine(Hardwood.Core.Season.GameSession s, HashSet<int> mine, IReadOnlyList<(Player Player, string Code)> summer)
    {
        // Review (run 337): the window's twelves are a world-wide build; keep the line for the day and its inputs.
        string key = $"{s.Seed}|{s.Today}|{s.NationalJobState.Code}|{string.Join(",", s.NationalJobState.CallUp?.Twelve ?? new())}|{string.Join(",", s.NationalJobState.Picks)}|{string.Join(",", mine.Order())}|{string.Join(",", summer.Select(z => z.Player.Id))}";
        if (_yoursCache is { } c && c.Key == key) return c.Line;
        var line = BuildYoursLine(s, mine, summer);
        _yoursCache = (key, line);
        return line;
    }
    private static (string Key, string Line)? _yoursCache;

    private static string BuildYoursLine(Hardwood.Core.Season.GameSession s, HashSet<int> mine, IReadOnlyList<(Player Player, string Code)> summer)
    {
        static string Names(IEnumerable<(Player Player, string Code)> xs) => string.Join(", ", xs.Select(z => $"{z.Player.Name} ({z.Code})"));
        var next = FibaCalendar.From(s.Today, 1).FirstOrDefault(e => e.End > s.Today);
        if (next is { Kind: FibaEventKind.Window } w)
        {
            var day = w.Start > s.Today ? w.Start : s.Today;
            var called = NationalTeams.For(s, day, window: true)
                .SelectMany(t => t.Squad.Where(x => mine.Contains(x.Player.Id)).Select(x => (x.Player, t.Nation.Code))).ToList();
            var kept = summer.Where(z => called.All(c => c.Player.Id != z.Player.Id)).ToList();
            string month = w.Start.ToString("MMMM", System.Globalization.CultureInfo.InvariantCulture);
            return (called.Count == 0 ? $"{month} window: none of your players called up." : $"{month} window: {Names(called)}.")
                   + (kept.Count > 0 ? $" Kept by your club: {Names(kept)} (in the summer twelve)." : "");
        }
        return summer.Count == 0 ? "None of your players is in a national twelve." : $"In a national twelve: {Names(summer)}.";
    }

    /// <summary>N3b (run 327): your group's table, your results and the next game, while your nation's tournament holds the summer.</summary>
    private void FillSummer()
    {
        var s = Session;
        SummerTable.Clear(); SummerResults.Clear();
        var card = s.MySummerTournament;
        HasSummer = card != null;
        if (card == null) { SummerTitle = SummerGroup = SummerNext = ""; SummerNextCode = null; return; }
        string code = s.NationalJobState.Code ?? "";
        string NameOf(string c) => _teams.FirstOrDefault(t => t.Nation.Code == c)?.Name ?? c;
        SummerTitle = $"{card.Title} · {s.NationalJobState.Name}";
        SummerGroup = card.Group;
        int i = 0;
        foreach (var r in card.Table)
            SummerTable.Add(new SummerTableRow { Pos = ++i, Code = r.Code, Name = r.Name, Record = $"{r.Won}-{r.Lost}", Diff = r.Diff > 0 ? $"+{r.Diff}" : r.Diff.ToString(), Mine = r.Mine });
        foreach (var g in card.Results)
        {
            string opp = g.Home == code ? g.Away : g.Home;
            int us = g.Home == code ? g.HomePts : g.AwayPts, them = g.Home == code ? g.AwayPts : g.HomePts;
            SummerResults.Add(new SummerResultRow
            {
                Code = opp, Opponent = NameOf(opp), Score = $"{us}-{them}", Day = g.Day.ToString("MMM d"), Round = g.Group, Won = g.Won(code), Live = g.Live,
            });
        }
        SummerNextCode = card.Next is { } n ? (n.Home == code ? n.Away : n.Home) : null;
        SummerNext = card.Next is { } f ? $"Next: {card.NextOpponent} · {f.Day:ddd, MMM d} · {f.Group}" : "No game left: the medals come at the summer's end";
    }

    /// <summary>I6a (run 214): the job panel: the nation you coach (and the Resign and Reset buttons), the open offers, or who
    /// would call a coach of your reputation.</summary>
    private void FillJob()
    {
        var s = Session;
        var job = s.NationalJobState;
        Offers.Clear();
        FillWindowGames();
        CoachingNation = job.Code != null;
        JobCode = job.Code;
        if (job.Code != null)
        {
            var t = _teams.FirstOrDefault(x => x.Nation.Code == job.Code);
            string rank = t is { Rank: > 0 } ? $"No. {t.Rank} in the world" : "unranked";
            JobTitle = $"Head coach of {job.Name}";
            // I6b (run 215): you coach the window games yourself on a day your club is idle (your assistant on a club day).
            string next = s.MyNationalGameToday is { } f ? $" · today: {(f.Home == job.Code ? "v" : "at")} {(f.Home == job.Code ? f.Away : f.Home)} ({f.Group}), live when you press Continue" : "";
            string earned = job.ReputationEarned == 0 ? "" : $" · national results have {(job.ReputationEarned > 0 ? "added" : "cost")} {Math.Abs(job.ReputationEarned):0.0} reputation";
            string verdict = job.Verdicts.Count > 0 ? $"\nLast verdict: {job.Verdicts[^1]}." : "";
            JobNote = $"Since {job.Since:MMM d, yyyy} · {rank}, alongside your club job{next}{earned}. "
                      + "Your twelve play the windows' qualifiers and the summer tournaments. A tournament far below the seeding can cost you the job."
                      + verdict;
            return;
        }
        foreach (var o in job.Offers)
        {
            string code = o.Code;
            Offers.Add(new NationalOfferRow
            {
                Code = code,
                Title = $"{o.Name} (No. {o.Rank} in the world)",
                Detail = $"Offered {o.Made:MMM d} · answer by {o.Expires:MMM d} · coach them alongside " + (s.Employed ? "your club job" : "your next club job"),
                Accept = new RelayCommand(() =>
                {
                    bool took = s.AcceptNationalOffer(code);
                    JobStatus = took ? $"You're the head coach of {o.Name}." : "That offer is no longer open.";
                    if (took) _selectCode = code; // K45 (run 216): open on your new nation, not the row you had selected
                    Refresh();
                }),
                Decline = new RelayCommand(() => { s.DeclineNationalOffer(code); JobStatus = $"You turned down {o.Name}."; Refresh(); }),
            });
        }
        int best = NationalJob.BestRankFor(s.Coach.Reputation);
        JobTitle = Offers.Count > 0 ? "National team offers" : "National team job";
        string sacked = job.Past.LastOrDefault() is { Sacked: true } last ? $" {last.Name} let you go on {last.To:MMM d, yyyy}." : "";
        JobNote = Offers.Count > 0
            ? "A national team is coached alongside your club job: you pick its twelve for the windows and the summer tournaments."
            : $"No federation is waiting on you. Federations call once a year, from Oct 15, by reputation: at {s.Coach.Reputation:0}/100, "
              + $"nations ranked about {Ordinal(best)} and below would call. Win, and bigger nations will." + sacked;
    }

    /// <summary>N4 (run 335): the next window's games for your nation, each with your club's game that day; on a clash day the
    /// Club / Nation buttons choose who you coach (your assistant takes the other).</summary>
    private void FillWindowGames()
    {
        var s = Session;
        WindowGames.Clear();
        var games = s.MyNationalWindowGames;
        if (s.NationalJobState.Code == null || games.Count == 0) { WindowTitle = ""; return; }
        string nation = s.NationalJobState.Name;
        string club = s.Employed ? s.HumanTeam.City : "Club";
        int clashes = games.Count(g => g.Clash);
        WindowTitle = $"{games[0].Fixture.Group} · next window" + (clashes > 0 ? $" · {clashes} same day as {club}" : "");
        foreach (var g in games)
        {
            var f = g.Fixture;
            WindowGames.Add(new WindowGameRow
            {
                Day = f.Day.ToString("ddd MMM d"), Code = g.Home ? f.Away : f.Home,
                Opponent = $"{(g.Home ? "v" : "at")} {g.Opponent}",
                Club = g.Club is { } c ? $"{club} {(c.Home ? "v" : "at")} {c.Opponent.Abbreviation}" : "",
                Clash = g.Clash, NationPicked = g.CoachNation, NationName = nation, ClubName = club,
                PickNation = g.Clash ? new RelayCommand(() => { JobStatus = s.ChooseClash(f, nation: true); Refresh(); }) : null,
                PickClub = g.Clash ? new RelayCommand(() => { JobStatus = s.ChooseClash(f, nation: false); Refresh(); }) : null,
            });
        }
    }

    [RelayCommand]
    private void ResignNation()
    {
        string name = Session.NationalJobState.Name;
        if (Session.ResignNationalJob()) JobStatus = $"You stepped down as head coach of {name}.";
        Refresh();
    }

    [RelayCommand]
    private void ResetPicks()
    {
        Session.ResetNationalPicks();
        JobStatus = "Your twelve is the federation's best twelve again.";
        Refresh();
    }

    /// <summary>K45 (run 216): the nation to select on the next refresh (set when you accept a job).</summary>
    private string? _selectCode;

    internal static string Ordinal(int n) => n + ((n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    partial void OnZoneChanged(string value)
    {
        var keep = Selected?.Team.Name;
        Fill();
        FillQualifying(Session.World.International);
        Selected = Nations.FirstOrDefault(n => n.Name == keep) ?? Nations.FirstOrDefault();
    }

    private void Fill()
    {
        Nations.Clear();
        var s = Session;
        var mine = s.Employed ? s.HumanTeam.Roster.Select(p => p.Id).ToHashSet() : new HashSet<int>();
        foreach (var t in _teams.Where(t => Zone == "All zones" || NationalTeams.ZoneName(t.Nation.Zone) == Zone))
            Nations.Add(new NationRow { Team = t, Mine = t.Squad.Any(x => mine.Contains(x.Player.Id)), Move = GameSession.Move(s.World.International, t) });
    }

    partial void OnSelectedChanged(NationRow? value)
    {
        Squad.Clear();
        FillPool(value);
        if (value == null) { SquadTitle = ""; SquadNote = ""; SquadCode = null; return; }
        var s = Session;
        var t = value.Team;
        var today = s.Today;
        bool employed = s.Employed;
        int no = 0;
        foreach (var x in t.Squad)
        {
            double k = employed ? Scouting.Knowledge(s.HumanTeam, x.Player, prospect: x.College) : 1.0;
            Squad.Add(new NationPlayerRow
            {
                No = ++no, Player = x.Player, Club = x.Club, Age = x.Age,
                ClubText = x.Club == null ? "Free agent" : x.College ? $"{x.Club.FullName}, college" : x.Club.FullName,
                Ability = Scouting.Ability(x.Player, k).ToString(),
                Mine = employed && x.Club == s.HumanTeam,
            });
        }
        string rank = t.Rank > 0 ? $"No. {t.Rank} in the world ({t.Points:F0} points), No. {t.ZoneRank} in {NationalTeams.ZoneName(t.Nation.Zone)}" : "suspended by FIBA";
        SquadTitle = $"{t.Name} ({t.Nation.Code}) · {rank}";
        SquadCode = t.Nation.Code;
        int abroad = t.Squad.Count(x => x.Club != null && !PlaysAtHome(s, x.Club, x.College, t.Nation.Name));
        int colleges = t.Pool.Count(x => x.College);
        SquadNote = (t.CoachPicked ? $"Your twelve (you're the head coach) from {t.Pool.Count} eligible players" : $"The federation's best twelve from {t.Pool.Count} eligible players")
                    + (colleges > 0 ? $" ({colleges} in college)" : "")
                    + (abroad > 0 ? $" · {abroad} play abroad" : "") + $" · strength {t.Strength:F1}" + CupLine(t.Nation.Code) + " · ability as your scouts believe";
    }

    /// <summary>I6a (run 214): when the selected nation is yours, its pool (the best <see cref="PoolShown"/> and every pick) with
    /// Pick and Drop buttons.</summary>
    private void FillPool(NationRow? value)
    {
        Pool.Clear();
        var s = Session;
        var job = s.NationalJobState;
        EditingMine = value != null && job.Code != null && value.Code == job.Code;
        if (!EditingMine) { PoolNote = ""; PoolTitle = "Pick your twelve"; return; }
        if (s.MyCallUp is { } cu) { FillCallUp(cu); return; }
        PoolTitle = "Pick your twelve";
        var t = value!.Team;
        var picks = job.Picks.ToHashSet();
        bool employed = s.Employed;
        int inPool = t.Pool.Count(x => picks.Contains(x.Player.Id));
        foreach (var x in t.Pool.Where((x, i) => i < PoolShown || picks.Contains(x.Player.Id)))
        {
            double k = employed ? Scouting.Knowledge(s.HumanTeam, x.Player, prospect: x.College) : 1.0;
            int id = x.Player.Id;
            string club = x.Club == null ? "Free agent" : x.College ? $"{x.Club.FullName}, college" : x.Club.FullName;
            Pool.Add(new NationPoolRow
            {
                Player = x.Player, Club = x.Club, Picked = picks.Contains(id), CanPick = inPool < NationalTeams.SquadSize,
                Line = $"{club} · {x.Player.PrimaryPosition} · {x.Age}" + (NationalTeams.HeldForWindows(s, x.Club) ? " · summers only" : "") + (x.Player.Injury is { } inj && inj.ReturnDate > s.Today ? $" · injured until {inj.ReturnDate:MMM d}" : ""),
                Ability = Scouting.Ability(x.Player, k).ToString(),
                Toggle = new RelayCommand(() => { JobStatus = ""; s.ToggleNationalPick(id); Refresh(); }),
            });
        }
        int gone = job.Picks.Count - inPool;
        int held = t.Pool.Count(x => picks.Contains(x.Player.Id) && NationalTeams.HeldForWindows(s, x.Club));
        PoolNote = $"{inPool} of {NationalTeams.SquadSize} picked"
                   + (inPool < NationalTeams.SquadSize ? " · the federation's next best fill the empty places" : "")
                   + (gone > 0 ? $" · {gone} of your picks {(gone == 1 ? "is" : "are")} no longer eligible (their places are open)" : "")
                   + (held > 0 ? $" · {held} of your picks play in the NBA, whose clubs don't release players for the qualifying windows: the federation's next best take their places then" : "")
                   + " · the best " + Math.Min(PoolShown, t.Pool.Count) + $" of {t.Pool.Count} shown, ability as your scouts believe";
    }

    [ObservableProperty] private string _poolTitle = "Pick your twelve";

    /// <summary>N2 (run 334): an open call-up: the sixteen first (the twelve marked), then the best of the rest of the pool.</summary>
    private void FillCallUp(NationalCallUp cu)
    {
        var s = Session;
        var team = s.MyNationNow ?? s.MyNation;
        if (team == null) { PoolNote = ""; return; }
        bool employed = s.Employed;
        var prov = cu.Provisional.ToHashSet();
        var twelve = cu.Twelve.ToHashSet();
        bool open = !cu.Final;
        PoolTitle = $"Call-up: {Cap(cu.Event)}";
        var rows = team.Pool.Where(x => prov.Contains(x.Player.Id))
            .Concat(team.Pool.Where(x => !prov.Contains(x.Player.Id)).Take(open ? PoolShown - prov.Count : 0)).ToList();
        foreach (var x in rows)
        {
            double k = employed ? Scouting.Knowledge(s.HumanTeam, x.Player, prospect: x.College) : 1.0;
            int id = x.Player.Id;
            bool inTwelve = twelve.Contains(id), inSixteen = prov.Contains(id);
            string club = x.Club == null ? "Free agent" : x.College ? $"{x.Club.FullName}, college" : x.Club.FullName;
            string text, tip; bool enabled;
            if (!open) { text = inTwelve ? "In" : inSixteen ? "Cut" : "–"; tip = $"The twelve for {cu.Event} are named"; enabled = false; }
            else if (inTwelve) { text = "Drop"; tip = "Out of the twelve (he stays on standby)"; enabled = true; }
            else if (inSixteen) { enabled = twelve.Count < NationalTeams.SquadSize; text = "Pick"; tip = enabled ? "Into the twelve" : "Your twelve is full: drop someone first"; }
            else { enabled = prov.Count < NationalCallUp.Max; text = "Call up"; tip = enabled ? "Add him to the sixteen" : $"{NationalCallUp.Max} are called up: release a standby player first"; }
            Pool.Add(new NationPoolRow
            {
                Player = x.Player, Club = x.Club, Picked = inTwelve, CanPick = enabled,
                Tag = inTwelve ? "12" : inSixteen ? "16" : "",
                CallUpText = text, CallUpTip = tip, CallUpEnabled = enabled,
                Line = $"{club} · {x.Player.PrimaryPosition} · {x.Age}" + (x.Player.Injury is { } inj && inj.ReturnDate > s.Today ? $" · injured until {inj.ReturnDate:MMM d}" : ""),
                Ability = Scouting.Ability(x.Player, k).ToString(),
                Toggle = new RelayCommand(() => { JobStatus = s.ToggleCallUpPick(id) ?? ""; Refresh(); }),
                Release = open && inSixteen && !inTwelve ? new RelayCommand(() => { JobStatus = s.ReleaseFromCallUp(id) ?? ""; Refresh(); }) : null,
            });
        }
        // N2 review (run 334): a called-up player who can't play now (hurt, gone) isn't in today's pool: list him so he can be
        // dropped or sent home before the deadline.
        var shown = rows.Select(x => x.Player.Id).ToHashSet();
        foreach (var id in cu.Provisional.Concat(cu.Twelve).Distinct().Where(id => !shown.Contains(id)))
        {
            if (s.AnyPlayer(id) is not { } p) continue;
            bool inTwelve = twelve.Contains(id);
            Pool.Add(new NationPoolRow
            {
                Player = p, Club = null, Picked = inTwelve, Tag = inTwelve ? "12" : "16",
                CallUpText = !open ? (inTwelve ? "In" : "Cut") : inTwelve ? "Drop" : "Pick",
                CallUpTip = !open ? $"The twelve for {cu.Event} are named" : inTwelve ? "Out of the twelve (he stays on standby)" : "He can't play now",
                CallUpEnabled = open && inTwelve,
                Line = (p.OutShort(s.Today) is { Length: > 0 } why ? why : "Not available") + " · " + p.PrimaryPosition,
                Ability = "–",
                Toggle = new RelayCommand(() => { JobStatus = s.ToggleCallUpPick(id) ?? ""; Refresh(); }),
                Release = open && !inTwelve ? new RelayCommand(() => { JobStatus = s.ReleaseFromCallUp(id) ?? ""; Refresh(); }) : null,
            });
        }
        PoolNote = open
            ? $"{twelve.Count}/{NationalTeams.SquadSize} picked · {prov.Count}/{NationalCallUp.Max} called up · deadline {cu.Deadline:MMM d}"
            : $"Twelve named {cu.Deadline:MMM d}" + (cu.Withdrawn.Count > 0 ? $" · {cu.Withdrawn.Count} withdrawn" : "") + (cu.Cut.Count > 0 ? $" · {cu.Cut.Count} cut" : "");
    }

    private static string Cap(string t) => t.Length > 0 && char.IsLower(t[0]) ? char.ToUpperInvariant(t[0]) + t[1..] : t;

    /// <summary>I2 (run 209): the latest World Cup: medals, the knockouts, the group tables, the top scorers and the all-star five.</summary>
    private void FillCup(WorldCupRecord? rec)
    {
        CupKnockouts.Clear(); CupGroups.Clear(); CupScorers.Clear(); CupPodium.Clear();
        HasCup = rec?.Final != null;
        if (rec?.Final == null) { CupTitle = CupMedals = CupMvp = CupFive = ""; return; }
        CupTitle = $"{rec.Title} · {rec.Host}";
        CupMedals = $"Gold {rec.NameOf(rec.Gold)} · Silver {rec.NameOf(rec.Silver)} · Bronze {rec.NameOf(rec.Bronze)}";
        foreach (var (medal, code) in new[] { ("Gold", rec.Gold), ("Silver", rec.Silver), ("Bronze", rec.Bronze) })
            if (code != "") CupPodium.Add(new FlagLine { Code = code, Text = $"{medal} {rec.NameOf(code)}" });
        CupMvp = rec.Mvp is { } m ? $"MVP: {m.Name} ({m.Code}), {m.Ppg:0.0} pts, {m.Rpg:0.0} reb, {m.Apg:0.0} ast a game" : "";
        CupFive = rec.AllStarFive.Count > 0 ? "All-star five: " + string.Join(", ", rec.AllStarFive.Select(p => $"{p.Name} ({p.Code})")) : "";
        foreach (var g in rec.Games.Where(g => g.Round is Tournament.RoundOf16 or WorldCup.QuarterRound or WorldCup.SemiRound or WorldCup.BronzeRound or WorldCup.FinalRound))
            CupKnockouts.Add(new KnockoutRow
            {
                Label = $"{g.Round}, {g.Day}", HomeCode = g.Home, HomeName = rec.NameOf(g.Home),
                AwayCode = g.Away, AwayName = rec.NameOf(g.Away), Score = $"{g.HomePts}-{g.AwayPts}",
            });
        for (int i = 0; i < rec.Groups.Count; i++)
        {
            string round = WorldCup.GroupName(i);
            CupGroups.Add($"{round}: " + string.Join(", ", WorldCup.Table(rec, rec.Groups[i], g => g.Round == round)
                .Select(c => { var r = WorldCup.Record(rec, c, g => g.Round == round); return $"{c} {r.W}-{r.L}"; })));
        }
        int n = 0;
        foreach (var p in rec.TopScorers.Take(5)) CupScorers.Add($"{++n}. {p.Name} ({p.Code}) {p.Ppg:0.0} a game in {p.Games}");
    }

    /// <summary>I4 (run 211): one line for every tournament played, newest first, and the medal table (World Cups and Olympics:
    /// gold, then silver, then bronze).</summary>
    private void FillHonours(InternationalHistory h)
    {
        Tournaments.Clear(); Medals.Clear();
        var lines = new List<(int Year, int Order, string Text, string? Code)>();
        foreach (var r in h.Majors.Where(r => r.Final != null))
            lines.Add((r.Year, 0, $"{r.Short}, {r.Host}: gold {r.NameOf(r.Gold)}, silver {r.NameOf(r.Silver)}, bronze {r.NameOf(r.Bronze)}", r.Gold));
        foreach (var g in h.OlympicQualifiers.GroupBy(q => q.Year))
            lines.Add((g.Key, 1, $"Olympic qualifying {g.Key}: " + Joined(g.Select(q => $"{q.NameOf(q.Gold)} (in {q.Host})").ToList()) + " went through", null));
        foreach (var r in h.Continentals.Where(r => r.Final != null))
            lines.Add((r.Year, 2, $"{r.Short}: gold {r.NameOf(r.Gold)}, silver {r.NameOf(r.Silver)}, bronze {r.NameOf(r.Bronze)} ({r.Teams.Count} teams)", r.Gold));
        foreach (var r in h.U23Cups.Where(r => r.Final != null)) // I5 (run 213): a game event, not in the medal table
            lines.Add((r.Year, 3, $"{r.Short} (under-23s): gold {r.NameOf(r.Gold)}, silver {r.NameOf(r.Silver)}, bronze {r.NameOf(r.Bronze)}", r.Gold));
        foreach (var l in lines.OrderByDescending(l => l.Year).ThenBy(l => l.Order)) Tournaments.Add(new FlagLine { Code = l.Code, Text = l.Text });
        var table = h.Majors.Where(r => r.Final != null)
            .SelectMany(r => new[] { (r.NameOf(r.Gold), 0, r.Gold), (r.NameOf(r.Silver), 1, r.Silver), (r.NameOf(r.Bronze), 2, r.Bronze) })
            .Where(x => x.Item1 != "")
            .GroupBy(x => x.Item1)
            .Select(g => (Name: g.Key, Code: g.First().Item3, G: g.Count(x => x.Item2 == 0), S: g.Count(x => x.Item2 == 1), B: g.Count(x => x.Item2 == 2)))
            .OrderByDescending(x => x.G).ThenByDescending(x => x.S).ThenByDescending(x => x.B).ThenBy(x => x.Name, StringComparer.Ordinal).ToList();
        foreach (var m in table.Take(10)) Medals.Add(new FlagLine { Code = m.Code, Text = $"{m.Name}: {m.G} gold, {m.S} silver, {m.B} bronze" });
        HasHonours = Tournaments.Count > 0;
        int majors = h.Majors.Count();
        MedalNote = majors == 0 ? ""
            : $"Medal table: {h.WorldCups.Count} World Cup{(h.WorldCups.Count == 1 ? "" : "s")} and {h.Olympics.Count} Olympics played in this career";
    }

    private static string Plural(int n, string word) => $"{n} {word}{(n == 1 ? "" : "s")}";

    private static string Joined(IReadOnlyList<string> items) => items.Count <= 1 ? string.Join("", items)
        : string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1];

    /// <summary>I3 (run 210): the latest qualifying cycle's group tables (W-L and point difference, in order), with the last window's
    /// results for each group.</summary>
    private void FillQualifying(InternationalHistory h)
    {
        QualGroups.Clear();
        var last = h.Windows.LastOrDefault();
        var cycle = last == null ? null : h.Cycles.FirstOrDefault(c => c.Target == last.Target);
        HasQualifying = cycle != null;
        if (last == null || cycle == null) { QualTitle = QualNote = ""; return; }
        int windows = h.Windows.Count(w => w.Target == last.Target);
        QualTitle = $"Qualifying for the {last.Target}";
        QualNote = $"{windows} window{(windows == 1 ? "" : "s")} played, the latest {last.Dates}. Quick results; each zone's places go to its group winners first, then the runners-up."
                   + (last.Target.EndsWith("World Cup", StringComparison.Ordinal) ? " Europe has 12 places, Asia-Pacific 8 (with the host), the Americas 7 and Africa 5." : "");
        var games = Qualifying.GamesOf(h, last.Target);
        foreach (var (name, codes) in cycle.Groups.OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            if (Zone != "All zones" && !name.StartsWith(Zone + " ", StringComparison.Ordinal)) continue;
            var table = WorldCup.Table(games, codes, g => g.Round == name);
            QualGroups.Add($"{name}: " + string.Join(", ", table.Select(c => { var r = WorldCup.Record(games, c, g => g.Round == name); return $"{c} {r.W}-{r.L} ({r.Diff:+0;-0;0})"; })));
        }
    }

    /// <summary>The selected nation's last World Cup and Olympics (I4): " · World Cup 2027: silver · Olympics 2028: gold".</summary>
    internal string CupLine(string code)
    {
        var h = Session.World.International;
        string line = "";
        foreach (var w in new[] { h.WorldCups.LastOrDefault(w => w.Teams.Any(t => t.Code == code)), h.Olympics.LastOrDefault(w => w.Teams.Any(t => t.Code == code)) })
            if (w != null) line += $" · {w.Short}: {GameSession.Placing(w, code)}";
        return line;
    }

    /// <summary>Review (run 207): a club in the nation's own country. The NBA, the US pyramid and college are home for the USA;
    /// a club abroad is home when its league's country (or local nationalities) is the nation's.</summary>
    internal static bool PlaysAtHome(GameSession s, Team club, bool college, string nation)
    {
        bool usa = nation == "USA";
        if (college || s.League.Teams.Contains(club)) return usa;
        var comp = s.World.Competitions.FirstOrDefault(c => c.Clubs.Contains(club));
        if (comp == null) return false;
        if (Hardwood.Core.World.UsaPyramid.IsPyramid(comp.Key)) return usa;
        return comp.Profile.Country == nation || comp.Profile.LocalNationalities.Contains(nation);
    }

    /// <summary>" · Russia is suspended by FIBA", " · Russia and Belarus are suspended by FIBA".</summary>
    internal static string Suspended(IReadOnlyList<string> names) => names.Count switch
    {
        0 => "",
        1 => $" · {names[0]} is suspended by FIBA",
        _ => $" · {string.Join(", ", names.Take(names.Count - 1))} and {names[^1]} are suspended by FIBA",
    };
}
