using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;
using static Hardwood.Desktop.ViewModels.TalkViewModel;

namespace Hardwood.Desktop.ViewModels;

/// <summary>A tab of the summer page with its badge ("ON THE CLOCK", the undecided count).</summary>
public sealed record SummerTab(int Index, string Label, bool On, string Badge, IBrush BadgeBg, IRelayCommand Go)
{
    public bool HasBadge => Badge.Length > 0;
    public IBrush Bg => On ? Drawn.Track : Brushes.Transparent;
    public IBrush Fg => On ? Drawn.Ink : Drawn.Muted;
}

/// <summary>A step of the summer path.</summary>
public sealed record SummerStep(string When, string Label, string Note, IBrush Bar, IBrush Fg);

/// <summary>A tile over the contracts, with a bar or the roster's slots.</summary>
public sealed record SummerTile(string Label, string Value, IBrush ValueFg, string Note, string Tip, double Fill = -1, IReadOnlyList<IBrush>? Slots = null)
{
    public bool HasBar => Fill >= 0;
    public bool HasSlots => Slots != null;
}

/// <summary>A plus or a minus on the scouting report.</summary>
public sealed record ReportLine(string Mark, IBrush Fg, string Text);

/// <summary>
/// Run 365 (`danny-summer-mockup-dec5`, `danny-summer-mockup-approved-dec5`): the summer page as drawn: the path, the tabs and, on
/// each, the decision. The path keeps the game's own order (contract decisions, then the draft, then free agency); the calendar
/// stands still in the summer, so steps read Done / Now / Next instead of dates.
/// </summary>
public sealed partial class OffseasonViewModel
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasTabs))] private IReadOnlyList<SummerTab> _tabs = Array.Empty<SummerTab>();
    /// <summary>H827 (run 548): before the summer there are no tabs, and an empty row drew its frame as a dark dot.</summary>
    public bool HasTabs => Tabs.Count > 0;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasPath))] private IReadOnlyList<SummerStep> _path = Array.Empty<SummerStep>();
    public bool HasPath => Path.Count > 0;
    [ObservableProperty] private IReadOnlyList<SummerTile> _tiles = Array.Empty<SummerTile>();
    [ObservableProperty] private string _line = "";
    [ObservableProperty] private IBrush _lineFg = Drawn.Muted;

    public bool IsContracts => InOffseason && Tab == ContractsTab;
    public bool IsFreeAgents => InOffseason && Tab == FreeAgentsTab;
    public bool IsBuyouts => InOffseason && Tab == BuyoutsTab;
    public bool IsRoster => InOffseason && Tab == RosterTab;
    public bool IsDraft => InOffseason && Tab == DraftTab;
    public bool IsDraftNight => InOffseason && Tab == DraftNightTab;
    public bool IsPage => !IsDraftNight && !IsTracker;
    public bool ShowDealLists => IsContracts || IsFreeAgents;

    // ---- the draft
    [ObservableProperty] private string _draftHead = "";
    [ObservableProperty] private string _clockKicker = "";
    [ObservableProperty] private string _clockTitle = "";
    [ObservableProperty] private string _clockText = "";
    [ObservableProperty] private IBrush _clockBg = Drawn.Card;
    [ObservableProperty] private IBrush _clockEdge = Drawn.Line;
    [ObservableProperty] private IBrush _clockFg = Drawn.Muted;
    [ObservableProperty] private string _draftWhy = "";
    [ObservableProperty] private IBrush _draftWhyFg = Drawn.Muted;
    [ObservableProperty] private bool _canDraftPick;
    [ObservableProperty] private bool _canMoveBoard;
    /// <summary>The buyouts drawn at a time ("Show more" adds as many again).</summary>
    public const int BuyoutPage = 12;
    private int _buyoutsShown = BuyoutPage;
    [ObservableProperty] private IReadOnlyList<OverseasRow> _buyoutCards = Array.Empty<OverseasRow>();
    [ObservableProperty] private IReadOnlyList<DrawnPill> _wherePills = Array.Empty<DrawnPill>();
    [ObservableProperty] private string _buyoutHow = "";
    [ObservableProperty] private bool _moreBuyouts;
    [RelayCommand] private void ShowMoreBuyouts() { _buyoutsShown += BuyoutPage; DrawBuyouts(); }

    private void TabFlags()
    {
        foreach (var n in new[] { nameof(IsContracts), nameof(IsFreeAgents), nameof(IsBuyouts), nameof(IsRoster), nameof(IsDraft), nameof(IsDraftNight), nameof(IsTracker), nameof(IsPage), nameof(ShowDealLists), nameof(ShowTalkPanel) }) OnPropertyChanged(n);
    }

    /// <summary>H311 (run 365): the deal beside a list is one of that list's players, not the other tab's.
    /// A man who has just signed stays until you change tabs; coming back opens the player you left.</summary>
    private void TalkOnTab(bool changed)
    {
        if (!ShowDealLists || (Talk.Signed && !changed)) return;
        // Run 506 (H28's promise): a renewal left open into free agency follows its man into the pool, whoever heads the cards.
        if (IsFreeAgents && Talk.IsRenewal && FreeAgentCards.Count > 0)
            Talk.Show((FreeAgentCards.FirstOrDefault(r => r.Player == Talk.Player) ?? FreeAgentCards.FirstOrDefault(r => r.Player == _lastFree) ?? FreeAgentCards[0]).Player);
        else if (IsContracts && !Talk.IsRenewal && Expiring.Count > 0) Talk.Show((Expiring.FirstOrDefault(r => r.Player == _lastRenewal) ?? Expiring[0]).Player);
        else return;
        MarkTalk();
    }

    private Player? _lastRenewal, _lastFree;

    /// <summary>The tabs this career has at this point of the summer, in the order drawn.</summary>
    private IEnumerable<(int Index, string Label)> OpenTabs()
    {
        bool pro = InOffseason && !CollegeSummer && Session.Employed && !SummerClosed;
        if (ShowDraft) yield return (DraftTab, "Draft");
        if (pro) { yield return (ContractsTab, "Contracts up"); yield return (FreeAgentsTab, "Free agents"); }
        if (pro && ShowBuyouts) yield return (BuyoutsTab, "Overseas buyouts");
        yield return (RosterTab, "Your roster");
        if (ShowDraftNight) yield return (DraftNightTab, "Watch draft night");
        // Run 519 (review): the tracker stays through the summer's close (a national tournament's hold), unlike the deal tabs.
        if (InOffseason && !CollegeSummer && Session.Employed && ShowTracker) yield return (TrackerTab, "Free agency tracker");
    }

    /// <summary>The clubs' business is done and your nation's tournament holds the summer (N3a).</summary>
    private bool SummerClosed => Session.Offseason?.Phase == OffseasonPhase.Complete;

    private void DrawTabs()
    {
        if (!InOffseason || !Session.Employed) { Tabs = Array.Empty<SummerTab>(); return; }
        Tabs = OpenTabs().Select(t =>
        {
            string badge = t.Index == DraftTab && OnTheClock ? "ON THE CLOCK" : t.Index == ContractsTab && Expiring.Count > 0 ? Expiring.Count.ToString() : "";
            return new SummerTab(t.Index, t.Label, Tab == t.Index, badge, t.Index == DraftTab ? Drawn.Amber : Drawn.Red, new RelayCommand(() => Tab = t.Index));
        }).ToList();
    }

    /// <summary>Everything drawn over the page's data: called at the end of <see cref="Refresh"/>.</summary>
    private void DrawSummer()
    {
        ReadTracker();   // run 519: before the tabs, which open the tracker's only when it has a board
        if (InOffseason && Session.Employed && OpenTabs().All(t => t.Index != Tab)) Tab = OpenTabs().First().Index;
        DrawTabs(); TabFlags();
        DrawTracker();
        if (!InOffseason || !Session.Employed) { Path = Array.Empty<SummerStep>(); Tiles = Array.Empty<SummerTile>(); Line = ""; return; }
        var s = Session; var o = s.Offseason!;
        DrawPath(s, o);
        DrawLine(s, o);
        if (CollegeSummer || SummerClosed) Tiles = Array.Empty<SummerTile>(); else DrawTiles(s);
        DrawBuyouts();
        DrawClock();
    }

    private static SummerStep Step(int state, string label, string note, string? when = null, IBrush? bar = null, IBrush? fg = null) =>
        state < 0 ? new("DONE", label, note, Drawn.GreenBar, Drawn.Green)
        : state == 0 ? new(when ?? "NOW", label, note, bar ?? Drawn.Gold, fg ?? Drawn.Amber)
        : new(state == 1 ? "NEXT" : "LATER", label, note, Drawn.Track, Drawn.Muted);

    private void DrawPath(GameSession s, Offseason o)
    {
        var steps = new List<SummerStep>();
        bool draft = o.CollegeDraftOn; int picks = o.PickOwners.Count;
        var mine = s.InCollege ? new List<int>() : Enumerable.Range(0, picks).Where(i => o.PickOwners[i] == s.HumanTeam).Select(i => i + 1).ToList();
        int at = o.Phase switch { OffseasonPhase.ReSigning => 0, OffseasonPhase.Draft => 1, OffseasonPhase.FreeAgency => 2, _ => 3 };
        int S(int step) => step - at;
        string drew = mine.Count == 0 ? $"{picks} picks, none for you." : $"Equal odds: you drew {string.Join(" and ", mine.Select(i => "pick " + i))} of {picks}.";
        var took = o.Report.Draft.Where(d => d.Team == s.HumanTeam).Select(d => d.Player.Name).ToList();
        string night = took.Count > 0 ? $"You took {string.Join(" and ", took)}." : OnTheClock ? $"You're on the clock at {o.NextPickIndex + 1}." : mine.Count > 0 ? $"You pick {string.Join(" and ", mine.Select(i => "#" + i))}." : at > 1 ? $"{Drawn.Plural(o.Report.Draft.Count, "player")} drafted." : "One round, college seniors.";
        int open = Expiring.Count;
        SummerStep Stop(int state) => open > 0 && state >= 0
            ? new(state == 0 ? "NOW · STOP" : "STOP", "The summer stop", $"{Drawn.Plural(open, "contract")} to decide.", Drawn.RedBar, Drawn.Red)
            : new("DONE", "The summer stop", "All contracts decided.", Drawn.GreenBar, Drawn.Green);
        var held = s.InSummerTournament;
        SummerStep Season(int state) => held ? Step(0, s.SummerTournamentTitle ?? "Your nation's tournament", "The new season follows.") : Step(state, "New season", s.InCollege ? "Practice opens." : "The window shuts; rosters set.");
        if (s.InCollege)
        {
            steps.Add(Step(-1, "Seniors graduate", "They turn pro."));
            steps.Add(Step(-1, "Your class enrolls", $"{Drawn.Plural(s.HumanTeam.Roster.Count, "player")} for next season."));
            if (draft) { steps.Add(Step(-1, "Draft lottery", $"{picks} picks, equal odds.")); steps.Add(Step(at == 0 ? 1 : S(1), "Draft night", at > 1 ? $"{Drawn.Plural(o.Report.Draft.Count, "player")} drafted." : "Your graduates can be picked.")); }
            steps.Add(Step(S(2), "The pros' free agency", "Undrafted graduates look for clubs."));
        }
        else
        {
            steps.Add(Step(-1, "Budget day", $"{M(s.MySummerBudget)} for wages."));
            if (s.InNabl)
            {
                if (draft) steps.Add(Step(-1, "Draft lottery", drew));
                steps.Add(Stop(at == 0 ? 0 : -1));
                if (draft) steps.Add(Step(S(1), "Draft night", night));
                steps.Add(Step(S(2), "Free agency", "Offers to free agents, and buyouts."));
            }
            else
            {
                if (draft && mine.Count > 0) { steps.Add(Step(-1, "Draft lottery", drew)); steps.Add(Step(at == 0 ? 1 : S(1), "Draft night", night)); }
                if (s.GoingUpToTop)   // H804 (run 597): next season's NBA club shops when the NBA does
                {
                    steps.Add(Step(at < 3 ? 0 : -1, "Renewals", "Open all summer."));
                    steps.Add(Step(S(2), "Free agency", $"{Hardwood.Core.Names.Brand.Top} players will talk to you."));
                }
                else
                {
                    steps.Add(Step(at < 3 ? 0 : -1, "Free agents and renewals", "Open all summer."));
                    steps.Add(Step(at < 3 ? 0 : -1, "The NBA's summer", "The best free agents wait for its offers."));
                }
                steps.Add(Stop(at == 2 ? 0 : at > 2 ? -1 : 1));
            }
        }
        steps.Add(Season(S(3)));
        Path = steps;
    }

    private void DrawLine(GameSession s, Offseason o)
    {
        int open = Expiring.Count;
        var took = o.Report.Draft.Where(d => d.Team == s.HumanTeam).ToList();
        (Line, LineFg) = SummerClosed ? ("The clubs' summer is done. Continue goes on to " + (s.SummerTournamentTitle ?? "the new season") + ".", Drawn.Green)
            : CollegeSummer ? (CapText, Drawn.Grey)
            : OnTheClock ? ($"Draft night: you're on the clock at pick {o.NextPickIndex + 1}.", Drawn.Amber)
            : open > 0 ? ($"{Drawn.Plural(open, "contract")} to decide " + (s.InNabl ? "before the draft." : "before the summer ends."), Drawn.Amber)
            : o.Phase == OffseasonPhase.ReSigning && s.InNabl ? ("Contracts decided. Continue to " + (o.CollegeDraftOn ? "the draft." : "free agency."), Drawn.Green)
            : o.Phase == OffseasonPhase.Draft ? ("The draft is under way.", Drawn.Amber)
            : s.OverRosterMax > 0 && o.Phase == OffseasonPhase.FreeAgency ? ($"Release {Drawn.Plural(s.OverRosterMax, "player", "players")} on Your roster: {s.NextSeasonRosterMax} is the most you can carry.", Drawn.Amber)   // H341 (run 386)
            : s.MyRosterShort > 0 && s.SeasonStartHold() != null ? ($"Sign {Drawn.Plural(s.MyRosterShort, "more player", "more players")} before the season can start.", Drawn.Amber)
            : took.Count > 0 ? ($"Drafted {string.Join(" and ", took.Select(d => $"{d.Player.Name} at #{d.Pick}"))}. Free agency is open.", Drawn.Green)
            : ("Free agency is open.", Drawn.Green);
    }

    private void DrawTiles(GameSession s)
    {
        long committed = s.MyCommittedWages, budget = s.MySummerBudget, room = s.MyWageRoom, kept = s.MyReservedWages + s.MyRosterFillReserve;
        int on = s.HumanTeam.Roster.Count, up = Expiring.Count, signed = on - up, max = Math.Max(s.MyRosterMax, on);
        long asks = s.MyExpiring.Where(p => !Offseason.WontReSign(p)).Sum(p => s.PeekDemand(p).Wage);
        Tiles = new[]
        {
            new SummerTile("WAGE ROOM", room >= 0 ? M(room) : $"{M(-room)} over", room > 0 ? Drawn.Green : Drawn.Amber, $"{M(committed)} of {M(budget)} committed" + (kept > 0 ? $" · {M(kept)} kept back" : ""),
                "What's left for a new deal." + (kept > 0 ? $" {M(kept)} more is kept back for committed seniors and the minimum deals your roster still needs." : ""), Math.Clamp(100.0 * committed / Math.Max(1, budget), 0, 100)),
            new SummerTile("ROSTER", $"{on} / {s.MyRosterMax}", on > s.MyRosterMax ? Drawn.Red : Drawn.Ink, $"{signed} signed · {up} up · need {s.MyRosterMin}", "Grey: signed. Gold: deals up. Dark: free places.",
                Slots: Enumerable.Range(0, max).Select(i => i < signed ? Drawn.Bar : i < on ? Drawn.Gold : Drawn.Track).ToList()),
            new SummerTile("DEALS UP", up.ToString(), up > 0 ? Drawn.Amber : Drawn.Green, up == 0 ? "All decided" : $"asking {M(asks)} a year in all", "Players whose contracts have ended"),
            new SummerTile("DECIDE BY", up == 0 ? "Done" : s.InNabl ? "The draft" : "Summer's end", up > 0 ? Drawn.Ink : Drawn.Green, up == 0 ? "Nothing waits" : "Continue stops until each is decided", "Nobody leaves without your say"),
        };
    }

    /// <summary>Your staff's one line on a deal that is up, read from where he stands in your squad and what the owner allows.</summary>
    public static (string Text, string Role) StaffAdvice(GameSession s, Player p)
    {
        var d = s.PeekDemand(p);
        int rank = s.HumanTeam.Roster.Count(x => x.CurrentAbility > p.CurrentAbility) + 1;
        bool starter = s.IsMyStarter(p), plays = starter || rank <= TransferFit.RotationSize;
        string role = starter ? "starter" : $"your {Drawn.Ord(rank)} man";
        int ninth = s.HumanTeam.Roster.OrderByDescending(x => x.CurrentAbility).Skip(TransferFit.RotationSize - 1).FirstOrDefault()?.CurrentAbility ?? 0;
        bool later = !plays && p.Age(s.Today) <= TransferFit.LaterAge && p.PotentialAbility > ninth;
        bool fits = s.ReSignAtAskBlocked(p) == null, cheap = d.Wage <= s.MyMinimumDeal * 3 / 2;
        bool stretch = fits && d.Wage > s.MyWageRoom;
        string who = starter ? $"He starts for you" : plays ? $"He's {role}" : later ? $"Bench now, but he could reach {p.PotentialAbility}" : $"He's {role}";
        if (Offseason.WontReSign(p)) return ("Let go. He's too unhappy to sign.", role);
        if (s.CannotTalk(p) != null) return ("Let go. His agent has ended the talks.", role);
        if (plays) return (!fits ? $"Keep him if you can. {who}; his ask is over what the owner allows." : $"Re-sign. {who}" + (stretch ? "; the owner would stretch." : "."), role);
        if (later) return (fits ? $"Re-sign. {who}." : $"{who}. His ask is over what the owner allows.", role);
        return (cheap ? $"Your call. {who}, at about the minimum." : $"Let go. {who}; a minimum deal fills that place.", role);
    }

    private void DrawBuyouts()
    {
        WherePills = BuyoutWheres.Select(w => new DrawnPill(w, BuyoutWhere == w, new RelayCommand(() => BuyoutWhere = w))).ToList();
        if (!ShowBuyouts) { BuyoutCards = Array.Empty<OverseasRow>(); MoreBuyouts = false; return; }
        BuyoutHow = $"You pay up to {M(Hardwood.Core.World.WorldMarket.Allowance(Session.League.Finance))} of his buyout clause. He pays the rest, if the move is worth it to him."
            + (Session.FreeAgencyToCome ? " Buyouts open with free agency." : "");
        var rows = Overseas.OrderByDescending(r => r.Possible).ThenByDescending(r => r.WouldPay).ThenByDescending(r => r.Player.CurrentAbility).ToList();
        BuyoutCards = rows.Take(_buyoutsShown).ToList();
        MoreBuyouts = rows.Count > _buyoutsShown;
    }

    [RelayCommand] private void BuyOutRow(OverseasRow? row) { if (row == null) return; SelectedOverseas = row; BuyOut(); }

    // ---- contracts and free agents: the row's own buttons
    /// <summary>Raised when a deal is opened, so a stacked page can bring the panel into view.</summary>
    public event Action? DealOpened;
    [RelayCommand] private void OpenDeal(ExpiringRow? row) { if (row == null) return; PickExpiring(row); DealOpened?.Invoke(); }
    [RelayCommand] private void AskLetGo(ExpiringRow? row) { if (row == null) return; LetAllGoAsking = false; foreach (var r in Expiring) r.Asking = r == row; }
    [RelayCommand] private void KeepHim(ExpiringRow? row) { if (row != null) { row.Asking = false; Status = $"{row.Name} stays on your list."; } }
    [RelayCommand]
    private void LetGo(ExpiringRow? row)
    {
        if (row == null || !Session.MyExpiring.Contains(row.Player)) return;
        Session.ReleaseExpiring(row.Player);
        if (Talk.Player == row.Player) Talk.Show(null);
        Status = $"{row.Name} leaves as a free agent.";
        Shell.AfterTick();
        Refresh();
    }

    // ---- H489 (run 388, panel: Sam): the deals your staff would let go, released together (two presses, like one row)
    /// <summary>The rows your staff wouldn't keep: "Let go" (above the minimum, or he won't sign) and "Your call" (a bench player at
    /// about the minimum, Sam's three on $20–30K). Never a "Re-sign" or "Keep him if you can".</summary>
    public IReadOnlyList<ExpiringRow> AdvisedLetGo => Expiring.Where(r => r.Staff.StartsWith("Let go", StringComparison.Ordinal) || r.Staff.StartsWith("Your call", StringComparison.Ordinal)).ToList();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasLetAllGo))] private string _letAllGoText = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(LetAllGoIdle))] private bool _letAllGoAsking;
    /// <summary>Shown only for two or more: one is the row's own button.</summary>
    public bool HasLetAllGo => LetAllGoText.Length > 0;
    public bool LetAllGoIdle => !LetAllGoAsking;
    [ObservableProperty] private string _letAllGoTip = "";
    [ObservableProperty] private string _letAllGoAsk = "";

    private void DrawLetAllGo()
    {
        var rows = AdvisedLetGo;
        LetAllGoAsking = false;
        LetAllGoText = rows.Count >= 2 ? $"Let go the {rows.Count} your staff didn't say to re-sign" : "";
        string names = string.Join(", ", rows.Select(r => r.Name));
        LetAllGoTip = rows.Count >= 2 ? $"{names}. They become free agents." : "";
        // Review: say what it does to the roster, since several can go at once.
        int left = Session.HumanTeam.Roster.Count - rows.Count, min = Session.MyRosterMin;
        string roster = left < min ? $" That leaves {left} on the roster; you need {min} by the season." : $" That leaves {left} on the roster.";
        LetAllGoAsk = rows.Count >= 2 ? $"Release {names}? They leave at once, and you can't undo it.{roster}" : "";
    }

    [RelayCommand] private void AskLetAllGo() { if (HasLetAllGo) { foreach (var r in Expiring) r.Asking = false; LetAllGoAsking = true; } }
    [RelayCommand] private void KeepAll() { LetAllGoAsking = false; Status = "They stay on your list."; }
    [RelayCommand]
    private void LetAllGo()
    {
        var rows = AdvisedLetGo.Where(r => Session.MyExpiring.Contains(r.Player)).ToList();
        if (rows.Count == 0) { LetAllGoAsking = false; return; }
        foreach (var r in rows)
        {
            Session.ReleaseExpiring(r.Player);
            if (Talk.Player == r.Player) Talk.Show(null);
        }
        Status = rows.Count == 1 ? $"{rows[0].Name} leaves as a free agent." : $"{Drawn.Plural(rows.Count, "player")} leave as free agents: {string.Join(", ", rows.Select(r => r.Name))}.";
        Shell.AfterTick();
        Refresh();
    }
    [RelayCommand] private void OpenOffer(FreeAgentRow? row) { if (row == null) return; PickFreeAgent(row); DealOpened?.Invoke(); }
    [RelayCommand] private void ShortlistRow(FreeAgentRow? row) { if (row != null) row.Listed = Session.ToggleTarget(row.Player); }
    /// <summary>The same finder as Transactions, set to free agents.</summary>
    [RelayCommand]
    private void OpenFinder()
    {
        Shell.Navigate("Transactions");
        if (Shell.CurrentPage is TransactionsViewModel tx) { tx.Tab = TransactionsViewModel.FindTab; tx.Filter = TransactionsViewModel.FreeAgentsOnly; }
    }

    // ---- the draft
    [RelayCommand] private void BoardUp(ProspectRow? row) => MoveBoard(row, -1);
    [RelayCommand] private void BoardDown(ProspectRow? row) => MoveBoard(row, 1);
    private void MoveBoard(ProspectRow? row, int by)
    {
        if (row == null || !Session.MoveOnBoard(row.Player, by)) return;
        var s = Session;
        _boardPick = row.Player;
        FillDraft(s, s.Offseason!, s.HumanTeam);
        DrawClock();
    }

    private void DrawClock()
    {
        if (!ShowDraft || Session.Offseason is not { } o) return;
        var s = Session; int picks = o.PickOwners.Count;
        DraftHead = (s.InCollege ? "THE PROS' BOARD" : "YOUR BOARD") + $" · COLLEGE SENIORS ONLY · ONE ROUND, {picks} PICKS";
        var top = s.InCollege ? null : s.TopOfMyBoard();
        var took = o.Report.Draft.Where(d => d.Team == s.HumanTeam).ToList();
        var left = MyPicksLeft(o);
        IBrush bg = Drawn.Card, edge = Drawn.Line, fg = Drawn.Muted;
        if (s.InCollege)
            (ClockKicker, ClockTitle, ClockText) = ("THE PROS' DRAFT", o.Phase == OffseasonPhase.FreeAgency ? "The draft is over" : "Your graduates can be picked", "College programs don't pick. Watch it on the Watch draft night tab.");
        else if (OnTheClock)
        {
            int gone = s.MyDraftBoard().Take(8).Count(p => !o.Prospects.Contains(p));
            bool full = s.HumanTeam.Roster.Count >= s.MyRosterMax;
            (ClockKicker, ClockTitle) = ($"YOU'RE ON THE CLOCK · PICK {o.NextPickIndex + 1} OF {picks}", "Your pick");
            ClockText = (gone == 8 ? "All of your top eight are gone. " : gone > 0 ? $"{gone} of your top eight {(gone == 1 ? "is" : "are")} gone. " : "") + $"Choose a player, or press Continue and your scouts take {top?.Name}, the top of your board."
                + (full ? $" Your roster goes to {s.HumanTeam.Roster.Count + 1} of {s.MyRosterMax}: release someone before the season." : "");
            (bg, edge, fg) = (Drawn.GoldBg, Drawn.Gold, Drawn.Amber);
        }
        else if (took.Count > 0)
        {
            (ClockKicker, ClockTitle) = ("PICK IN", $"You take {string.Join(" and ", took.Select(d => d.Player.Name))}");
            ClockText = string.Join(" ", took.Select(d => d.Player.Contract is { } c ? $"#{d.Pick}: {M(c.Salary)} a year for {Drawn.Plural(c.Years, "year")}, added to your wage budget." : $"#{d.Pick}."))
                + (o.DraftComplete ? " Free agency is open." : "");
            (bg, edge, fg) = (Drawn.B("#15241B"), Drawn.GreenBar, Drawn.Green);
        }
        else if (left.Count > 0)
            (ClockKicker, ClockTitle, ClockText) = ("DRAFT NIGHT COMES NEXT", $"You pick {string.Join(" and ", left.Select(i => "#" + i))} of {picks}", "Order your board now. " + (o.Phase == OffseasonPhase.Draft ? "Continue brings your turn." : "The draft follows your contract decisions."));
        else
            (ClockKicker, ClockTitle, ClockText) = (o.DraftComplete ? "THE DRAFT IS OVER" : "DRAFT NIGHT COMES NEXT", "No pick for you this year", s.InNabl ? GameSession.NoPickReason : GameSession.NoPickReasonOutsideNba);
        (ClockBg, ClockEdge, ClockFg) = (bg, edge, fg);
        CanMoveBoard = !s.InCollege && left.Count > 0;

        var row = SelectedProspect;
        CanDraftPick = OnTheClock && row is { Taken: null };
        (DraftWhy, DraftWhyFg) = row == null ? ("", Drawn.Muted)
            : row.Mine ? ("He's on your roster now.", Drawn.Green)
            : row.Taken is { } t ? ($"{t.Team.FullName} took him at #{t.Pick}.", Drawn.Red)
            : s.InCollege ? ("College programs don't pick.", Drawn.Muted)
            : OnTheClock ? (row.Player == top ? "Top of your board: the player your scouts take if you press Continue." : "Not the top of your board, but you can take anyone still there.", Drawn.Muted)
            : left.Count > 0 ? ($"Your turn comes at pick {left[0]}.", Drawn.Muted) : ("You have no pick left this year.", Drawn.Muted);
    }

    /// <summary>The picked graduate's report: his senior season, then his best and weakest areas as your scouts see him.</summary>
    private (string Story, IReadOnlyList<ReportLine> Lines) Report(GameSession s, Offseason o, Player p, string school)
    {
        double know = Scouting.Knowledge(s.HumanTeam, p);
        var areas = CollectorCard.AllAreas(p, know);
        var lines = areas.Take(3).Select(a => new ReportLine("+", Drawn.Green, $"{a.Name} {a.Value}"))
            .Concat(areas.Reverse().Take(2).Select(a => new ReportLine("−", Drawn.Red, $"{a.Name} {a.Value}"))).ToList();
        string story = s.World.College is { } c && c.Season.Year == o.Season && c.Season.Stats.TryGetValue(p.Id, out var st) && st.G > 0
            ? $"Senior year at {school}: {st.Ppg:F1} points, {st.Rpg:F1} rebounds and {st.Apg:F1} assists in {st.G} games" + (st.Tpa >= 30 ? $", {100.0 * st.Tpm / st.Tpa:F0}% from three." : ".") : "";
        return (story, lines);
    }
}
