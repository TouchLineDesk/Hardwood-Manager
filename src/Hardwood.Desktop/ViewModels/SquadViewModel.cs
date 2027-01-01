using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

public sealed partial class MoodRow : ObservableObject
{
    public required Player Player { get; init; }
    public Team? Team { get; init; }
    public DateOnly Today { get; init; }
    public string Name => Player.Name;
    public string Pos => Player.PrimaryPosition.ToString();
    public string Mood => PeopleEngine.Mood(Morale);   // the shown number (run 188: rounded down, so 49.6 reads "49 · Unhappy" here and on the Roster)
    public int Morale => PeopleEngine.MoraleShown(Player.Morale);
    /// <summary>Run 74: the face and colour follow the mood word's bands (PeopleEngine.Mood and the chips: Happy 68+,
    /// Content 50+, Unhappy below 50); before, the face turned green at 60, so a "Content" 62 looked happy.</summary>
    public static int Band(double morale) => PeopleEngine.MoraleShown(morale) >= 68 ? 2 : PeopleEngine.MoraleShown(morale) >= 50 ? 1 : 0;
    public static string BandColor(double morale) => Band(morale) switch { 2 => "#3FB950", 1 => "#D29922", _ => "#F85149" };
    public string MoodIcon => Band(Player.Morale) switch { 2 => "Smile", 1 => "Meh", _ => "Frown" };
    public Avalonia.Media.IBrush MoodBrush => new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(BandColor(Player.Morale)));
    public string MainReason { get; init; } = "";
    public string Status { get; init; } = "";
    public bool HasStatus => Status.Length > 0;
    public bool StatusBad => Player.TradeRequested;
    public bool HasWorry => MainReason.Length > 0;
    /// <summary>K76 (run 467): "J. Williams", or the full name when a team-mate has the same surname and initial.</summary>
    public string ShortName => Team != null ? Lineups.Initialled(Player, Team.Roster)
        : Player.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries) is { Length: > 1 } n ? $"{n[0][0]}. {string.Join(' ', n.Skip(1))}" : Player.Name;
    public string CardLine => $"{Pos} · {Player.Age(Today)} · {Mood}";
    public string WorryLine => HasWorry ? MainReason : "Nothing on his mind";
    public string CardTip => $"{Player.Name}: {Mood.ToLower()} ({Morale}/100)" + (HasWorry ? $". Biggest worry: {MainReason}" : "") + (HasStatus ? $". {Status}" : "") + ". Click to talk to him.";
    [ObservableProperty] private bool _picked;
}

/// <summary>Run 74: one lane of the dressing room (unsettled, content or happy), worst first.</summary>
public sealed class MoodLane
{
    public required string Title { get; init; }
    public required string Note { get; init; }
    public required string Color { get; init; }
    public Avalonia.Media.IBrush Brush => new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(Color));
    public List<MoodRow> Rows { get; init; } = new();
}

/// <summary>Run 489 (L6 part 2): one loan of yours on the Squad page: a player you lent (with Recall) or one you borrowed.</summary>
public sealed class LoanRow
{
    public required string Name { get; init; }
    public required string Line { get; init; }
    public string RecallTip { get; init; } = "";
    public bool CanRecallShown { get; init; }
    public RelayCommand? Recall { get; init; }
}

public sealed class TalkButton
{
    public required string Label { get; init; }
    public required IRelayCommand Command { get; init; }
    /// <summary>Why the topic can't be raised now (greyed out with this as its tooltip, review #14 bug #7), or what it does.</summary>
    public string Tip { get; init; } = "";
    /// <summary>Run 601: the talk your assistant would hold with him.</summary>
    public bool Suggested { get; init; }
}

public sealed class FactorRow
{
    public required string Reason { get; init; }
    public required double Effect { get; init; }
    public string EffectText => Effect >= 0 ? $"+{Effect:0}" : $"{Effect:0}";
    public bool Positive => Effect >= 0;
    /// <summary>Run 74: the bar's length, against the biggest factor in the list (0–<see cref="SquadViewModel.FactorBarMax"/> px).</summary>
    public double BarWidth { get; init; }
}

/// <summary>N1b (run 325): one of your national team's twelve on the Squad page: who, where he plays his club basketball, and
/// whether he captains the side.</summary>
public sealed class NationalSquadRow
{
    public required Player Player { get; init; }
    public required string Club { get; init; }
    public required int Age { get; init; }
    public bool Captain { get; init; }
    public bool Starter { get; init; }
    public string? Blocked { get; init; }
    public IRelayCommand? Toggle { get; init; }
    public string Name => Player.Name;
    /// <summary>The twelve he's listed with (K76: the full name when one shares his surname and initial).</summary>
    public IReadOnlyList<Player>? Mates { get; init; }
    public string ShortName => Lineups.Initialled(Player, Mates ?? (IReadOnlyList<Player>)new[] { Player });
    public string Pos => Player.PrimaryPosition + (Player.SecondaryPosition is { } s ? "/" + s : "");
    public string Ovr => Player.CurrentAbility.ToString();   // H135 (run 385): ability (CA), as every page shows it
    public string Role => Starter ? "Starter" : "Bench";
    public bool CanToggle => Blocked == null;
    public string CaptainLabel => Captain ? "C" : "+C";
    public string CaptainTip => Blocked ?? (Captain ? $"Captain: press to take it from {Player.LastName}" : $"Make {Player.LastName} a captain (leadership {Player.Attributes[Attr.Leadership]}/20)");
}

/// <summary>
/// Squad dynamics (decision #64): team chemistry and what drives it, every player's mood and why, and one-on-one
/// talks: praise, criticism, promises of minutes, roles, and handling trade requests.
/// </summary>
public sealed partial class SquadViewModel : PageViewModel
{
    public override string Title => "Squad";
    public SquadViewModel(MainViewModel shell) : base(shell) { }

    // N1b (run 325): with the top bar's switch on the nation, the page shows your national team's twelve instead of the club's
    // dressing room: where each plays, his role in your rotation, and the captaincy. Moods and talks stay with the club.
    /// <summary>N1b: the page is showing your national team.</summary>
    public bool ForNation => !ReferenceEquals(Shell.ActiveTeam, Session.HumanTeam);
    public bool ForClub => !ForNation;
    public string TeamPill => ForNation ? Shell.ActiveTeam.Abbreviation : "";
    /// <summary>Run 421: the pill's text ("ESP", or "ESP U23" for the U23 side).</summary>
    public string PillText => ForNation ? Shell.SidePill(Shell.ActiveTeam) : "";
    private bool IsU23 => Shell.ActiveTeam.Id == Hardwood.Core.Season.GameSession.U23SideId;
    public ObservableCollection<NationalSquadRow> NationRows { get; } = new();
    [ObservableProperty] private List<Hardwood.Desktop.Controls.Chip> _nationChips = new();
    [ObservableProperty] private string _nationReply = "";

    private void RefreshNation()
    {
        var side = Shell.ActiveTeam;
        // H383 (run 332): the twelve shown is the one the next games call on (the window's, while a window is next).
        bool u23 = IsU23;   // run 421: the U23 side's twelve, captains and clubs, never the senior team's
        var picks = (u23 ? Session.U23Team : Session.MyNationNow ?? Session.MyNation)?.Squad.ToDictionary(x => x.Player.Id) ?? new();
        IReadOnlyList<Hardwood.Core.International.NationalPick> held = u23 ? Array.Empty<Hardwood.Core.International.NationalPick>() : Session.MyNationHeld;
        var chart = side.DepthChart ?? RotationViewModel.Suggest(side, RotationViewModel.SuggestDate(Session, side)); // the five the Rotation page shows left automatic (H397)
        NationRows.Clear();
        foreach (var p in side.Roster.OrderByDescending(p => chart.Starters.Contains(p.Id)).ThenByDescending(p => p.CurrentAbility).ThenByDescending(p => p.Overall))
        {
            var pick = picks.GetValueOrDefault(p.Id);
            var who = p;
            var why = Session.NationalCaptaincyBlocked(p, side);
            NationRows.Add(new NationalSquadRow
            {
                Player = p,
                Mates = side.Roster,
                Club = pick?.Club?.FullName ?? "Free agent",
                Age = p.Age(Session.Today),
                Captain = side.CaptainIds.Contains(p.Id),
                Starter = chart.Starters.Contains(p.Id),
                Blocked = why,
                Toggle = new RelayCommand(() => { NationReply = Session.ToggleNationalCaptain(who, side); Refresh(); }, () => why == null),
            });
        }
        int captains = NationRows.Count(r => r.Captain);
        var next = u23 ? null : Session.MyNationalNextGame;
        NationChips = new List<Hardwood.Desktop.Controls.Chip>
        {
            held.Count > 0
                ? new("Called up", side.Roster.Count.ToString(), $"{held.Count} kept by NBA clubs", "warn",
                    "The window's twelve: NBA clubs keep their players through the FIBA windows. Kept: "
                    + string.Join(", ", held.Select(x => $"{x.Player.Name} ({x.Club?.Abbreviation})")) + ". They're back for the summer tournaments.")
                : new("Called up", side.Roster.Count.ToString(), u23 ? (Session.NationalJobState.U23Picks is { Count: > 0 } || Session.MyCallUp is { Youth: true, Twelve.Count: > 0 } ? "your U23 twelve" : "your assistant's U23 twelve") : Session.NationalJobState.Picks.Count > 0 ? "your twelve" : "your assistant's twelve", side.Roster.Count >= 12 ? "good" : "warn", "Players in your national squad for its next games: a full squad is twelve"),
            new("Avg CA", side.Roster.Count == 0 ? "-" : side.Roster.Average(p => p.CurrentAbility).ToString("0"), "the twelve's average", "", "The average current ability (CA) of the players called up"),
            new("Captains", $"{captains}/{Hardwood.Core.College.Captaincy.Count}", captains == 0 ? "none named" : string.Join(", ", NationRows.Where(r => r.Captain).Select(r => r.Player.LastName)), captains > 0 ? "good" : "", $"Captains named, out of {Hardwood.Core.College.Captaincy.Count}. Your national captains aren't your club's"),
            u23 ? new("Next", "U23", Session.U23SummerYear is { } uy ? $"Nations Cup {uy}" : "Nations Cup", "info", "The U23 Nations Cup is played whole at the summer's end, with this side's tactic, rotation and captains")
                : new("Next game", next == null ? "-" : next.Opponent.Abbreviation, next == null ? "no qualifier drawn" : $"{(next.Neutral ? next.Competition : next.Home ? "home" : "away")} · {next.Date:MMM d}", next == null ? "" : "info", next is { Neutral: true } ? "Your nation's next game in the tournament" : "Your nation's next qualifier"),
        };
    }

    [ObservableProperty] private string _chemistryHeadline = "";
    /// <summary>Run 344: the Squad page's top (headline, tiles, tabs); this page is its Morale tab.</summary>
    [ObservableProperty] private SquadHeaderModel _header = new();
    [ObservableProperty] private string _talkTitle = "Talk to him";
    /// <summary>Run 489: your loans (players away and players borrowed).</summary>
    public ObservableCollection<LoanRow> Loans { get; } = new();
    [ObservableProperty] private bool _hasLoans;
    [ObservableProperty] private string _loanReply = "";
    public const double FactorBarMax = 90;
    /// <summary>Run 74 (review #13 rank 11): the page opens on the dressing room as cards; the table is one switch away.</summary>
    public string[] Views { get; } = { "Cards", "Full table" };
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowCards), nameof(ShowTable))] private string _view = "Cards";
    public bool ShowCards => View == "Cards";
    public bool ShowTable => !ShowCards;
    public ObservableCollection<MoodLane> Lanes { get; } = new();
    [ObservableProperty] private double _chemistry;
    [ObservableProperty] private string _chemistryWord = "";
    [ObservableProperty] private string _chemistryNumber = "";
    [ObservableProperty] private Avalonia.Media.Color _chemistryColor;
    [ObservableProperty] private string _moraleSummary = "";
    /// <summary>Roadmap 1: the dressing room at a glance (chemistry, moods, trade requests, promises).</summary>
    [ObservableProperty] private List<Hardwood.Desktop.Controls.Chip> _chips = new();
    public Avalonia.Media.Color Accent => ThemeService.AccentFor(Session.HumanTeam);
    public ObservableCollection<FactorRow> ChemistryFactors { get; } = new();
    public ObservableCollection<MoodRow> Players { get; } = new();
    [ObservableProperty] private MoodRow? _selected;
    partial void OnSelectedChanged(MoodRow? value)
    {
        foreach (var r in Players) r.Picked = r == value;
        ShowPlayer();
    }
    /// <summary>A card was clicked: he's the one in the side panel (talk to him there).</summary>
    public void Pick(MoodRow row) => Selected = row;
    /// <summary>Run 601: "Talk to him" was pressed somewhere: the page shows his talks at once, also where they sit under the cards.</summary>
    public void AskTalk() { TalkAsked = true; TalkOpened?.Invoke(); }
    public event Action? TalkOpened;
    /// <summary>Kept until a page on screen has shown them (the view may not exist yet).</summary>
    public bool TalkAsked { get; set; }
    public ObservableCollection<FactorRow> PlayerFactors { get; } = new();
    public ObservableCollection<TalkButton> Topics { get; } = new();
    [ObservableProperty] private string _playerHeadline = "";
    [ObservableProperty] private string _playerScore = "";
    [ObservableProperty] private string _reply = "";
    [ObservableProperty] private string _talkNote = "";
    /// <summary>Run 601: which talk your assistant would hold with an unhappy man, and why ("" when he has nothing to add).</summary>
    [ObservableProperty] private string _talkAdvice = "";
    [ObservableProperty] private string _promisesText = "";
    [ObservableProperty] private IReadOnlyList<Hardwood.Desktop.Controls.LineSeries>? _trend;
    [ObservableProperty] private string[]? _trendLabels;
    [ObservableProperty] private bool _hasTrend;

    private double WinPct => Session.MyRecord.Games > 0 ? Session.MyRecord.WinPct : 0.5;

    public List<Hardwood.Desktop.Controls.Chip> BuildChips(Hardwood.Core.Model.Team team, string chemistryLabel)
    {
        var roster = team.Roster;
        // The same bands as the Mood column (PeopleEngine.Mood): Happy 68+, Unhappy below 50.
        int happy = roster.Count(p => MoodRow.Band(p.Morale) == 2), unhappy = roster.Count(p => MoodRow.Band(p.Morale) == 0 && !p.TradeRequested && !Session.CollegeCareerOver(p)),
            requests = roster.Count(p => p.TradeRequested), promises = Session.Promises.Count(pr => roster.Any(p => p.Id == pr.PlayerId));
        var lowest = roster.Where(p => !Session.CollegeCareerOver(p)).OrderBy(p => p.Morale).FirstOrDefault();
        var chips = new List<Hardwood.Desktop.Controls.Chip>
        {
            new("Chemistry", $"{team.Chemistry:0}", chemistryLabel + " · out of 100", team.Chemistry >= 62 ? "good" : team.Chemistry >= 48 ? "" : "bad"),
            new("Happy", happy.ToString(), $"of {roster.Count} players", happy >= roster.Count / 2 ? "good" : ""),
            new("Unhappy", unhappy.ToString(), unhappy == 0 ? "nobody unsettled" : lowest != null ? $"lowest {PeopleEngine.MoraleShown(lowest.Morale)}: {lowest.Name.Split(' ').Last()}" : "",
                lowest is { Morale: < 35 } && roster.Any(p => p.Morale < 35 && !p.TradeRequested && !Session.CollegeCareerOver(p)) ? "bad" : unhappy > 0 ? "warn" : "good"),
        };
        // Danny, Nov 22: no college transfers, so a college program has no "wants out" count.
        if (!Session.InCollege) chips.Add(new("Want to leave", requests.ToString(), requests == 0 ? "nobody wants out" : "want out", requests > 0 ? "bad" : "good"));
        chips.Add(new("Promises", promises.ToString(), promises == 0 ? "none outstanding" : "you must keep them", promises > 0 ? "info" : ""));
        return chips;
    }

    public override void Refresh()
    {
        OnPropertyChanged(nameof(ForNation)); OnPropertyChanged(nameof(ForClub)); OnPropertyChanged(nameof(TeamPill)); OnPropertyChanged(nameof(PillText));
        Header = SquadHeaderModel.Build(Shell, "Squad", ForNation);
        if (ForNation) { RefreshNation(); return; }
        var team = Session.HumanTeam;
        string label = team.Chemistry >= 75 ? "excellent" : team.Chemistry >= 62 ? "good" : team.Chemistry >= 48 ? "average" : "poor";
        ChemistryHeadline = $"Team chemistry: {label} ({team.Chemistry:0}/100)";
        Chemistry = team.Chemistry;
        ChemistryWord = char.ToUpper(label[0]) + label[1..];
        ChemistryNumber = $"{team.Chemistry:0} / 100";
        ChemistryColor = Avalonia.Media.Color.Parse(team.Chemistry >= 62 ? "#3FB950" : team.Chemistry >= 48 ? "#D29922" : "#F85149");
        ChemistryFactors.Clear();
        var factors = PeopleEngine.ChemistryFactors(team, Session.InCollege).Concat(Session.SpiritFactors()).OrderByDescending(x => Math.Abs(x.effect)).ToList();
        double big = factors.Count == 0 ? 1 : Math.Max(1, factors.Max(x => Math.Abs(x.effect)));
        foreach (var (r, e) in factors)
            ChemistryFactors.Add(new FactorRow { Reason = r, Effect = e, BarWidth = Math.Max(3, FactorBarMax * Math.Abs(e) / big) });

        var keep = Selected?.Player;
        Players.Clear();
        foreach (var p in team.Roster.OrderBy(p => p.Morale))
        {
            var st = Session.MoodStats(p); // H258: no minutes reason once a senior's college career is over
            var worst = PeopleEngine.Factors(p, team, WinPct, st, Session.League.Finance, Session.Today, Session.HumanLeague?.Profile.SalaryScale ?? 1, Session.InCollege).OrderBy(x => x.effect).FirstOrDefault();
            var promise = Session.Promises.FirstOrDefault(x => x.PlayerId == p.Id);
            var loan = Session.LoanOf(p);
            Players.Add(new MoodRow
            {
                Player = p,
                Team = team,
                Today = Session.Today,
                MainReason = worst.reason != null && worst.effect < 0 ? worst.reason : "",
                Status = p.TradeRequested && !Session.InCollege ? "Wants to leave"
                    : loan != null ? (loan.PromisedMinutes > 0 ? $"On loan · {loan.PromisedMinutes:0} min" : "On loan")   // run 489
                    : promise != null ? (promise.Kind is "trade" or Hardwood.Core.People.Promise.Move ? "Promised a move" : $"Promised {promise.TargetMpg:0} min")
                    : Session.IsCaptain(p) ? "Captain" : "", // run 196
            });
        }
        Lanes.Clear();
        foreach (var (band, title, note) in new[]
        {
            (0, "Unsettled", Session.InCollege && Session.MyGamesDone ? "below 50" : "below 50: talk to them before it spreads"),
            (1, "Content", "50 to 67"),
            (2, "Happy", "68 and up"),
        })
        {
            var rows = Players.Where(r => MoodRow.Band(r.Player.Morale) == band && !Session.CollegeCareerOver(r.Player)).ToList();
            if (rows.Count > 0)
                Lanes.Add(new MoodLane { Title = $"{title} ({rows.Count})", Note = note, Color = MoodRow.BandColor(band switch { 2 => 100, 1 => 50, _ => 0 }), Rows = rows });
        }
        // H1098 (bug run B16): the seniors whose college careers are over, apart: the tile above doesn't count them, and there's nothing to talk over.
        if (Players.Where(r => Session.CollegeCareerOver(r.Player)).ToList() is { Count: > 0 } leaving)
            Lanes.Add(new MoodLane { Title = $"Leaving ({leaving.Count})", Note = "their college careers are over", Color = "#9AA3B2", Rows = leaving });
        MoraleSummary = team.Roster.Count == 0 ? "" : $"Average morale {PeopleEngine.MoraleShown(team.Roster.Average(p => p.Morale))} · " +
            string.Join(" · ", Lanes.Select(l => l.Title.ToLower()));
        Selected = Players.FirstOrDefault(r => r.Player == keep) ?? Players.FirstOrDefault();
        PromisesText = Session.Promises.Count == 0 ? "No promises outstanding." : string.Join("\n", Session.Promises.Select(pr =>
        {
            var p = team.Roster.FirstOrDefault(x => x.Id == pr.PlayerId);
            return p == null ? "" : pr.Kind == "trade" ? $"{p.Name}: sell him by {pr.Made.AddDays(30):MMM d}"
                : pr.Kind == Hardwood.Core.People.Promise.Move ? $"{p.Name}: let him go when a bigger club bids (until {pr.Until:MMM d})" : $"{p.Name}: about {pr.TargetMpg:0} minutes a game over his next {pr.Games} games";
        }).Where(x => x.Length > 0));
        var loanPromises = Session.MyLoans.Where(l => l.BorrowerId == team.Id && l.PromisedMinutes > 0)   // run 489
            .Select(l => team.Roster.FirstOrDefault(x => x.Id == l.PlayerId) is { } lp ? $"{lp.Name}: about {l.PromisedMinutes:0} minutes a game while he's here on loan" : "")
            .Where(x => x.Length > 0).ToList();
        if (loanPromises.Count > 0) PromisesText = string.Join("\n", (Session.Promises.Count == 0 ? new List<string>() : new List<string> { PromisesText }).Concat(loanPromises));
        FillLoans();
        Chips = BuildChips(team, label);
        var h = Session.MoodHistory;
        HasTrend = h.Count >= 2;
        Trend = HasTrend ? new[]
        {
            new Hardwood.Desktop.Controls.LineSeries { Name = "Chemistry", Values = h.Select(x => x.Chemistry).ToArray(), Color = ThemeService.Accent, Emphasis = true },
            new Hardwood.Desktop.Controls.LineSeries { Name = "Average morale", Values = h.Select(x => x.Morale).ToArray(), Color = Avalonia.Media.Color.Parse("#58A6FF") },
        } : null;
        TrendLabels = HasTrend ? h.Select((x, i) => i % 4 == 0 ? x.Date.ToString("MMM d") : "").ToArray() : null;
        ShowPlayer();
    }

    /// <summary>Run 489: your loans, with Recall for a player you lent.</summary>
    private void FillLoans()
    {
        Loans.Clear();
        foreach (var l in Session.MyLoans.ToList())
        {
            var p = Session.FindTeam(l.BorrowerId)?.Roster.FirstOrDefault(x => x.Id == l.PlayerId);
            if (p == null) continue;
            var deal = l;
            if (l.ParentId == Session.HumanTeam.Id)
            {
                var club = Session.FindTeam(l.BorrowerId)!;
                string? why = Session.RecallBlocked(l);
                Loans.Add(new LoanRow
                {
                    Name = p.Name,
                    Line = $"Away at {club.FullName} since {l.Since:MMM d} · they pay {Budgets.Money(l.BorrowerPays)} of {Budgets.Money(l.FullSalary)}",
                    CanRecallShown = true, RecallTip = why ?? $"Bring {p.LastName} back now: you give back their part of his wages for the games left",
                    Recall = new RelayCommand(() => { LoanReply = Session.RecallLoan(deal); Refresh(); }, () => why == null),
                });
            }
            else
            {
                var parent = Session.FindTeam(l.ParentId);
                var (minutes, games) = Session.LoanMinutesSinceCheck(l, p);
                string since = games > 0 ? $" · {minutes / games:0} a game over your last {games}" : "";
                Loans.Add(new LoanRow
                {
                    Name = p.Name,
                    Line = $"On loan from {parent?.FullName ?? "his club"}" + (l.PromisedMinutes > 0 ? $" · promised {l.PromisedMinutes:0} min{since}" : "") + (l.Warned ? " · warned" : ""),
                });
            }
        }
        HasLoans = Loans.Count > 0;
        if (!HasLoans) LoanReply = "";
    }

    private void ShowPlayer()
    {
        PlayerFactors.Clear(); Topics.Clear();
        // The grid can clear its selection when it first binds: show the unhappiest player rather than nothing.
        var p = Selected?.Player ?? Players.FirstOrDefault()?.Player;
        if (p == null) { PlayerHeadline = ""; PlayerScore = ""; TalkAdvice = ""; TalkTitle = "Talk to him"; return; }
        TalkTitle = $"Talk to {p.Name}";
        var st = Session.MoodStats(p); // H258: no minutes reason once a senior's college career is over
        // Bug list #14: the score is its own unwrapped text, so "(61/100)" never breaks mid-number in the narrow panel.
        PlayerHeadline = $"{p.Name}: {PeopleEngine.Mood(p.Morale).ToLower()}" + (p.TradeRequested && !Session.InCollege ? ", wants to leave" : "");
        PlayerScore = $"{PeopleEngine.MoraleShown(p.Morale)}/100";
        foreach (var (r, e) in PeopleEngine.Factors(p, Session.HumanTeam, WinPct, st, Session.League.Finance, Session.Today, Session.HumanLeague?.Profile.SalaryScale ?? 1, Session.InCollege).OrderBy(x => x.effect))
            PlayerFactors.Add(new FactorRow { Reason = r, Effect = e });
        var blocked = Talks.Unavailable(p, Session.Today);
        TalkTopic? suits = blocked == null ? Hardwood.Core.Guide.RoomTalk.TopicFor(Session, p) : null;
        TalkAdvice = suits is { } say ? $"I'd {Hardwood.Core.Guide.RoomTalk.Say(say)}." : "";
        foreach (var topic in Talks.Available(p, Session.InCollege))
        {
            var t = topic;
            var why = Talks.Unavailable(p, t, Session.Today);
            Topics.Add(new TalkButton { Label = Talks.Label(t), Command = new RelayCommand(() => Talk(p, t), () => why == null), Suggested = t == suits,
                Tip = why ?? (t == TalkTopic.PromiseMinutes && Session.AssistantRunsGames ? Hardwood.Core.Guide.RoomTalk.MinutesTip : $"Talk to {p.Name.Split(' ').Last()}") });
        }
        if (Session.InCollege)
        {
            // Run 196: captains. The button names what it does; a blocked one says why in its tooltip.
            var why = Session.CaptaincyBlocked(p);
            bool captain = Session.IsCaptain(p);
            Topics.Add(new TalkButton
            {
                Label = captain ? "Take away the captaincy" : "Make captain",
                Command = new RelayCommand(() => { Reply = Session.ToggleCaptain(p); Refresh(); }, () => why == null),
                Tip = why ?? (captain ? $"{p.Name.Split(' ').Last()} takes it badly for about a month" : $"Captains lead the locker room: {p.Name.Split(' ').Last()}'s leadership is {p.Attributes[Hardwood.Core.Model.Attr.Leadership]} of 20"),
            });
        }
        TalkNote = blocked ?? "Personality matters: professionals take criticism well, hot-heads don't, and a broken promise costs his trust for three months.";
    }

    private void Talk(Player p, TalkTopic topic)
    {
        var r = Session.Talk(p, topic);
        Reply = r.Reply;
        Refresh();
        Shell.Guide.Refresh();   // run 601: the card that sent you to him goes, and the next man's comes
    }
}
