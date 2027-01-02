using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// The Transactions page as drawn (run 364, `danny-transactions-mockup-dec5`): Find players (one list, a condition builder and the
/// deal desk), My bids, Bids for your players and Release. Danny's `danny-no-trades-dec5`: every move is a transfer (the fee with his
/// club, then his contract, then he signs), a free signing or a release. There is no trade builder.
/// </summary>
public sealed partial class TransactionsViewModel : PageViewModel
{
    public override string Title => "Transactions";
    public const int FindTab = 0, BidsTab = 1, IncomingTab = 2, ReleaseTab = 3;

    /// <summary>Contract talks with the player on the deal desk (decision #89).</summary>
    public TalkViewModel Talk { get; }

    /// <summary>H43/H44 (run 81): out of work or at a college program, the page shows why instead of its tabs.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Open))] private bool _closed;
    public bool Open => !Closed;
    [ObservableProperty] private string _closedText = "";
    [ObservableProperty] private string _headline = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsFind), nameof(IsBids), nameof(IsIncoming), nameof(IsRelease), nameof(IsDeadline))] private int _tab;
    public bool IsFind => Tab == FindTab;
    public bool IsBids => Tab == BidsTab;
    public bool IsIncoming => Tab == IncomingTab;
    public bool IsRelease => Tab == ReleaseTab;
    partial void OnTabChanged(int value) => BuildTabs();

    [ObservableProperty] private IReadOnlyList<TxTab> _tabs = Array.Empty<TxTab>();
    [ObservableProperty] private IReadOnlyList<TxTile> _tiles = Array.Empty<TxTile>();

    public TransactionsViewModel(MainViewModel shell) : base(shell)
    {
        // The desk already shows who he is, and is narrow: the talks stack the wage over the years (H435).
        Talk = new TalkViewModel(shell, () => { if (!ReferenceEquals(shell.CurrentPage, this)) Refresh(); }) { Compact = true };
        PickCommandRow = new RelayCommand<TargetRow>(PickTarget);
        AddMenu = FinderCondition.AllFields.Select(f => new MenuPick(f, false, new RelayCommand(() => AddCondition(f)))).ToList();
    }

    /// <summary>The world has moved on since this page was last built (it was hidden).</summary>
    public bool Stale { get; set; }

    public override void Refresh()
    {
        Stale = false;
        if (_repliesOf != Session.Today) { _repliesOf = Session.Today; IncomingReply = ""; }   // run 612: an answer is about its own day
        PendingWaive = null;   // H24: a question left open doesn't outlive the page as it was (code review)
        var s = Session;
        if (s.RosterMovesClosed is { } closed)
        {
            Closed = true;
            ClosedText = closed + (s.Employed ? "" : " Open jobs are on the Board page.");
            Headline = WaiveStatus = IncomingReply = "";
            _all.Clear(); Rows.Clear(); Conditions.Clear(); _team = null; _selected = null; _held = false; TalksOpen = false; Desk = null;
            Ours.Clear(); Incoming.Clear(); ForSale.Clear(); MyBids.Clear(); Feed.Clear(); Tiles = Array.Empty<TxTile>(); Tabs = Array.Empty<TxTab>();
            _deadline = null; if (Tab == DeadlineTab) Tab = FindTab; DrawDeadline();   // run 521
            Talk.Show(null);
            return;
        }
        Closed = false; ClosedText = "";
        if (_team != s.HumanTeam)
        {
            // A new club (or the first look): its own budget and level set the opening conditions.
            bool first = _team == null;
            _team = s.HumanTeam;
            if (!first) { _selected = null; _held = false; TalksOpen = false; Talk.Show(null); WaiveStatus = IncomingReply = ""; }
            BuildPool();
            StartConditions();
        }
        else BuildPool();
        Find();
        Talk.RefreshBudget();   // H84 (run 103): the panel's budget is the page's, after a signing too
        FillIncoming(); FillSale(); FillMyBids(); FillFeed(); FillRelease();
        ReadDeadline(); DrawDeadline();   // run 521: the deadline board, before the tabs (its tab shows only in season)
        BuildTiles(); BuildTabs(); BuildHeadline();
    }
    private Team? _team;
    private DateOnly _repliesOf;

    private void BuildTabs()
    {
        if (Closed) return;
        TxTab T(int i, string label, int n) => new(label, Tab == i, n == 0 ? "" : n.ToString(), new RelayCommand(() => Tab = i));
        Tabs = new[]
        {
            T(FindTab, "Find players", 0), T(BidsTab, "My bids", Session.WindowOpen ? MyBids.Count(b => b.Bid.Open) : 0),
            T(IncomingTab, "Bids for your players", Incoming.Count), T(ReleaseTab, "Release", 0),
        };
        if (_deadline != null) Tabs = Tabs.Append(T(DeadlineTab, "Deadline day", 0)).ToArray();   // run 521
    }

    /// <summary>What waits for you on this page: fees agreed, counters and bids for your players (the sidebar's badge).</summary>
    public static int Waiting(GameSession s) => s.RosterMovesClosed != null ? 0
        : (!s.WindowOpen ? 0 : s.OpenBids.Count(b => s.HumanTeam.Roster.Any(p => p.Id == b.PlayerId)) + s.BidsToShow().Count(b => b.Open)) + s.LoanOffers.Count(o => s.LoanBlocked(o) is not "That loan is no longer on the table.");   // run 488: loan offers come outside the window too

    private void BuildHeadline()
    {
        var s = Session;
        var parts = new List<string>();
        if (s.WindowOpen)
        {
            string by = s.Phase == SessionPhase.Offseason ? "before the summer ends" : "by Jan 31";
            if (s.BidsToShow().FirstOrDefault(b => b.Status == MyBidStatus.FeeAgreed) is { } a) parts.Add($"Fee agreed for {a.Player}: agree his contract {by}.");
            if (s.BidsToShow().FirstOrDefault(b => b.Status == MyBidStatus.Countered) is { } c) parts.Add($"{c.Club} countered for {c.Player}.");
            if (Incoming.FirstOrDefault() is { } i) parts.Add(i.Head + ".");
        }
        Headline = string.Join(" ", parts);
    }

    /// <summary>The window's tile: what it is, when it shuts or opens, and how far through it you are.</summary>
    public static TxTile WindowTile(GameSession s)
    {
        if (s.Phase == SessionPhase.Offseason)
            return new("SUMMER WINDOW", "Open", 100, Drawn.B("#3B82F6"), "Shuts when the new season starts", Drawn.Grey, s.WindowText);
        if (s.Today.Month == 1)
        {
            int left = 31 - s.Today.Day;
            return new("JANUARY WINDOW", left == 0 ? "Shuts tonight" : $"Shuts Jan 31 · {Drawn.Plural(left, "day")}", s.Today.Day / 31.0 * 100, Drawn.B("#3B82F6"), "Next window: the summer", Drawn.Grey, s.WindowText);
        }
        if (s.Today.Month >= 8)
        {
            int days = new DateOnly(s.Today.Year + 1, 1, 1).DayNumber - s.Today.DayNumber;
            return new("TRANSFER WINDOW", $"Opens Jan 1 · {Drawn.Plural(days, "day")}", 0, Drawn.B("#3B82F6"), "Shut: free agents only until then", Drawn.Amber, s.WindowText);
        }
        return new("TRANSFER WINDOW", "Opens in the summer", 0, Drawn.B("#3B82F6"), "Shut: free agents only until then", Drawn.Amber, s.WindowText);
    }

    private void BuildTiles()
    {
        var s = Session; var m = s.HumanTeam.Money;
        long left = s.TransferBudgetLeft();
        long spent = s.TransferLog.Where(t => t.ToTeamId == s.HumanTeam.Id && t.Date >= s.Today.AddDays(-120)).Sum(t => t.Fee);
        long committed = s.MyCommittedWages, budget = s.MySummerBudget, room = s.MyWageRoom, kept = budget - committed - room;
        int n = s.HumanTeam.Roster.Count, max = s.MyRosterMax, shortBy = s.MyRosterShort;
        int ups = s.HumanTeam.Roster.Count(p => s.MyExpiring.Contains(p));   // H1012 (bug run B1): "13 / 15 · 1 short of the minimum" with three deals up
        Tiles = new[]
        {
            new TxTile("TRANSFER BUDGET · FEES", Budgets.Money(left), 100.0 * left / Math.Max(1, m.TransferBudget + s.ContenderFund + spent), Drawn.GreenBar,
                m.Embargo ? "Transfer embargo: free agents only" : s.ContenderFund > 0 ? $"{Budgets.Money(m.TransferBudget)} budget + {Budgets.Money(s.ContenderFund)} contender's push" + (left < m.TransferBudget + s.ContenderFund ? $", {Budgets.Money(m.TransferBudget + s.ContenderFund - left)} kept for agreed fees" : "") : left < m.TransferBudget ? $"{Budgets.Money(m.TransferBudget - left)} kept for agreed fees" : spent > 0 ? $"{Budgets.Money(spent)} spent lately" : "From the owner, for fees", m.Embargo || left <= 0 ? Drawn.Red : Drawn.Green,
                m.Embargo ? "The debt is more than half a season's revenue. Free agents only, within the wage budget, until it recovers." : s.ContenderFund > 0 ? $"What the owner allows for transfer fees: the {Budgets.Money(m.TransferBudget)} budget plus a one-off {Budgets.Money(s.ContenderFund)} he puts up for one upgrade while you're a contender. Half of every fee you receive is added." : "What the owner allows for transfer fees. Half of every fee you receive is added."),
            new TxTile("WAGE ROOM", room >= 0 ? Budgets.Money(room) : $"{Budgets.Money(-room)} over", Math.Clamp(100.0 * room / Math.Max(1, budget), 0, 100), room > 0 ? Drawn.GreenBar : Drawn.RedBar,
                $"{Budgets.Money(committed)} of the {Budgets.Money(budget)} wage budget used" + (kept > 0 ? $" · {Budgets.Money(kept)} kept back" : ""), room > 0 ? Drawn.Green : Drawn.Red,
                s.MyBudgetLine + (kept > 0 ? $" · {Budgets.Money(kept)} of the rest is kept for committed seniors and the minimum deals your roster still needs" : "")),
            new TxTile("ROSTER", $"{n} / {max}", 100.0 * n / Math.Max(1, max), Drawn.AmberBar, shortBy > 0 ? ups > 0 ? $"{n - ups} signed · {ups} up · need {s.MyRosterMin}" : $"{shortBy} short of the minimum" : n >= max ? "Full: release or sell first" : $"{Drawn.Plural(max - n, "spot")} open",
                shortBy > 0 || n >= max ? Drawn.Amber : Drawn.Green, s.RosterFullReason ?? $"The league wants {s.MyRosterMin} to {max} players."),
            WindowTile(s),
        };
    }

    // ---- Around the league ----
    public ObservableCollection<FeedRow> Feed { get; } = new();
    public bool HasFeed => Feed.Count > 0;

    private void FillFeed()
    {
        var s = Session;
        Feed.Clear();
        var mine = new HashSet<int>((s.InNabl ? s.League.Teams : s.HumanLeague?.Clubs ?? s.League.Teams).Select(t => t.Id));
        bool Here(TransferRecord t) => mine.Contains(t.FromTeamId) || mine.Contains(t.ToTeamId);
        var log = s.TransferLog.AsEnumerable().Reverse().ToList();
        var show = log.Where(Here).Take(12).ToList();
        if (show.Count < 12) show = show.Concat(log.Where(t => !Here(t)).Take(12 - show.Count)).OrderByDescending(t => t.Date).ToList();
        foreach (var t in show)
        {
            var (tag, bg, fg) = t.ToTeamId == s.HumanTeam.Id ? ("YOU BOUGHT", Drawn.GreenBg, Drawn.Green) : t.FromTeamId == s.HumanTeam.Id ? ("YOU SOLD", TargetRow.InfoBg, Drawn.Blue)
                : Here(t) ? ("YOUR LEAGUE", Drawn.AmberBg, Drawn.Amber) : ("ELSEWHERE", Drawn.Track, Drawn.Grey);
            var p = s.FindTeam(t.ToTeamId)?.Roster.FirstOrDefault(x => x.Id == t.PlayerId);
            Feed.Add(new FeedRow(t.Date.ToString("MMM d"), tag, bg, fg, p, t.Player, $"{t.From} → {t.To}", Budgets.Money(t.Fee)));
        }
        OnPropertyChanged(nameof(HasFeed));
    }

    // ---- Release ----
    public ObservableCollection<ReleaseRow> Ours { get; } = new();
    /// <summary>H39 (run 81): the Release tab's own status line.</summary>
    [ObservableProperty] private string _waiveStatus = "";
    // H24 (bug hunt, Nov 16): it asks first. One press used to release the player and save at once.
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ConfirmingWaive), nameof(WaiveQuestion))] private ReleaseRow? _pendingWaive;
    public bool ConfirmingWaive => PendingWaive != null;
    public string WaiveQuestion => PendingWaive is { } w
        ? (Session.MyExpiring.Contains(w.Player) ? $"Release {w.Name}? His deal is up: he becomes a free agent at once and any club can sign him. You can't undo it."
           : $"Release {w.Name}? He becomes a free agent at once and any club but yours can sign him for a year. {Session.ReleaseCostLine(w.Player)} You can't undo it.".Replace("  ", " ")) : "";

    private void FillRelease()
    {
        var s = Session; var squad = Squad();
        Ours.Clear();
        bool season = s.RosterMinimumHolds;   // H1091 (bug run B16): in the summer the page releases whom the summer page does
        bool atMin = season && s.HumanTeam.Roster.Count <= s.MyRosterMin;
        foreach (var p in s.HumanTeam.Roster.OrderBy(p => p.CurrentAbility))
        {
            var slot = Enum.GetValues<Position>().Where(x => squad.StarterAt(x) == p).Select(x => (Position?)x).FirstOrDefault();
            string? why = atMin ? $"You need at least {s.MyRosterMin} players." : season && slot is { } at ? $"He's your starting {at}. Release is for players outside your five." : null;
            Ours.Add(new ReleaseRow
            {
                Player = p, Sub = $"{p.PrimaryPosition} · {p.Age(s.Today)}", CA = p.CurrentAbility.ToString(), PA = p.PotentialAbility.ToString(),
                Pay = p.Contract is { } c ? $"{Budgets.Money(c.Salary)} × {Math.Max(1, c.Years)}" : "No deal", Locked = why,
                Note = why ?? (s.MyExpiring.Contains(p) ? "His deal is up: he leaves as a free agent now." : s.ReleaseCostOf(p) is { Charge: > 0 } cost ? (cost.Saved > 0 ? $"Frees a roster spot · costs {Budgets.Money(cost.Charge)}, saves {Budgets.Money(cost.Saved)}." : $"Frees a roster spot · costs {Budgets.Money(cost.Charge)} (this season's wages)." ): "Frees a roster spot.") + (p.TradeRequested ? " He has asked to leave." : ""),
                Press = new RelayCommand(() => Waive(Ours.FirstOrDefault(r => r.Player == p))),
            });
        }
    }

    /// <summary>Release beside a player: asks first (<see cref="ConfirmWaive"/> does it).</summary>
    public void Waive(ReleaseRow? row)
    {
        if (row == null) return;
        if ((Session.RosterMovesClosed ?? row.Locked) is { } why) { PendingWaive = null; WaiveStatus = why; return; }
        WaiveStatus = "";
        PendingWaive = row;
    }

    [RelayCommand]
    public void CancelWaive()
    {
        if (PendingWaive is { } w) WaiveStatus = $"{w.Name} stays.";
        PendingWaive = null;
    }

    [RelayCommand]
    public void ConfirmWaive()
    {
        if (PendingWaive is not { } row) return;
        PendingWaive = null;
        // H44 (run 81): the rules live in GameSession.Waive (closed out of work and at a college program).
        if (Session.Waive(row.Player, ignoreMinimum: !Session.RosterMinimumHolds) is { } why) { WaiveStatus = why; return; }
        WaiveStatus = $"Released {row.Name}.";
        Update();
    }

    /// <summary>After something changed: the whole game's pages, this one once.</summary>
    private void Update()
    {
        Stale = true;
        Shell.AfterTick();
        if (Stale || !ReferenceEquals(Shell.CurrentPage, this)) Refresh();
    }
}

/// <summary>A tab of the page with its count.</summary>
public sealed record TxTab(string Label, bool On, string Badge, IRelayCommand Go)
{
    public bool HasBadge => Badge.Length > 0;
    public IBrush Bg => On ? Drawn.Track : Brushes.Transparent;
    public IBrush Fg => On ? Drawn.Ink : Drawn.Muted;
}

/// <summary>One of the four tiles: your room to move.</summary>
public sealed record TxTile(string Label, string Value, double Fill, IBrush Bar, string Note, IBrush Fg, string Tip);

/// <summary>A finished transfer in "Around the league".</summary>
public sealed record FeedRow(string Day, string Tag, IBrush TagBg, IBrush TagFg, Player? Player, string Name, string Move, string Fee);

/// <summary>One of your players on the Release tab.</summary>
public sealed class ReleaseRow
{
    public required Player Player { get; init; }
    public string Name => Player.Name;
    public string Sub { get; init; } = "";
    public string CA { get; init; } = "";
    public string PA { get; init; } = "";
    public string Pay { get; init; } = "";
    public string Note { get; init; } = "";
    /// <summary>Why he can't be released here, or null.</summary>
    public string? Locked { get; init; }
    public bool CanRelease => Locked == null;
    public IBrush NoteFg => Locked == null ? Drawn.Grey : Drawn.Muted;
    public required IRelayCommand Press { get; init; }
}
