using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 364: Find players: the pool, the pills, the condition builder, the sorted list and who is on the deal desk.</summary>
public sealed partial class TransactionsViewModel
{
    public const string AllTargets = "All targets", AtClubs = "At other clubs", FreeAgentsOnly = "Free agents", Shortlist = "Your shortlist";
    private static readonly string[] Filters = { AllTargets, AtClubs, FreeAgentsOnly, Shortlist };
    /// <summary>How many rows the list draws at a time ("Show more" adds as many again).</summary>
    public const int PageSize = 50;
    /// <summary>H103 (run 112): the empty pool says when players arrive.</summary>
    public const string FreeAgentsEmptyNote = "No free agents yet. Players reach the pool when clubs release them during the season, and when contracts end in the summer; they'll be listed here.";

    private List<TargetRow> _all = new();
    private List<TargetRow> _found = new();
    private int _shown = PageSize;
    private IRelayCommand<TargetRow> PickCommandRow { get; }

    public ObservableCollection<TargetRow> Rows { get; } = new();
    /// <summary>Everyone who passes, in order; the list draws the first of them.</summary>
    public IReadOnlyList<TargetRow> Found => _found;
    public ObservableCollection<FinderCondition> Conditions { get; } = new();
    public bool NoConditions => Conditions.Count == 0;
    public IReadOnlyList<MenuPick> AddMenu { get; }
    public IReadOnlyList<string> Leagues { get; private set; } = Array.Empty<string>();
    [ObservableProperty] private IReadOnlyList<DrawnPill> _pills = Array.Empty<DrawnPill>();
    [ObservableProperty] private string _filter = AllTargets;
    partial void OnFilterChanged(string value) { _shown = PageSize; _held = false; Find(); }
    [ObservableProperty] private string _countText = "";
    [ObservableProperty] private IBrush _countFg = Drawn.Muted;
    [ObservableProperty] private string _emptyText = "";
    public bool HasEmpty => EmptyText.Length > 0;
    [ObservableProperty] private string _moreText = "";
    public bool HasMore => MoreText.Length > 0;

    /// <summary>Your transfer budget in $M, as the fee conditions start.</summary>
    public double BudgetM => Math.Floor(Session.TransferBudgetLeft() / 10_000.0) / 100;
    /// <summary>The fee condition's step: half a million in the NBA, less where fees are small.</summary>
    public double FeeStep => Session.MySalaryScale >= 0.5 ? 0.5 : 0.05;
    /// <summary>Your ninth man's ability to the nearest 5: where the ability condition starts.</summary>
    public double UsualAbility => Math.Clamp(Math.Floor((Session.HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).Skip(TransferFit.RotationSize - 1).FirstOrDefault()?.CurrentAbility ?? 100) / 5.0) * 5, 40, 200);

    private TransferFit Squad() => TransferFit.Of(Session);

    private void BuildPool()
    {
        var s = Session; var squad = Squad();
        var rows = new List<TargetRow>(8000);
        TargetRow Row(Player p, Team? club, string league, double scale) => new() { Player = p, Club = club, League = league, Age = p.Age(s.Today), Session = s, Scale = scale, Squad = squad, Pick = PickCommandRow };
        var leagues = new List<string> { Hardwood.Core.Names.Brand.Top };
        foreach (var t in s.League.Teams.Where(t => t != s.HumanTeam)) rows.AddRange(t.Roster.Select(p => Row(p, t, Hardwood.Core.Names.Brand.Top, 1)));
        foreach (var c in s.World.Competitions.Where(c => c.Profile.Kind != Hardwood.Core.World.CompetitionKind.Continental))
        {
            leagues.Add(c.Profile.Name);
            foreach (var t in c.Clubs.Where(t => t != s.HumanTeam)) rows.AddRange(t.Roster.Select(p => Row(p, t, c.Profile.Name, s.SummerGoingUp(t) ? 1 : c.Profile.SalaryScale)));   // H804: a club going up asks top-league prices
        }
        rows.AddRange(s.League.FreeAgents.DistinctBy(p => p.Id).Select(p => Row(p, null, "", 1)));
        _all = rows.OrderByDescending(r => r.Player.CurrentAbility).ThenByDescending(r => r.Player.PotentialAbility).ThenBy(r => r.Player.Id).ToList();
        var names = leagues.Distinct().ToList();
        if (!names.SequenceEqual(Leagues)) Leagues = names;
    }

    /// <summary>The page opens on players you could really get: they'd come, the fee is in your budget,
    /// they'd play for you and the owner would fund their wages.
    /// If nobody is all four, the last row starts switched off.</summary>
    private void StartConditions()
    {
        Conditions.Clear();
        _quiet = true;
        foreach (var f in new[] { FinderCondition.Come, FinderCondition.Fee, FinderCondition.Fits, FinderCondition.Wages }) Conditions.Add(new FinderCondition(this, f));
        for (int i = Conditions.Count - 1; i > 1 && !_all.Any(r => Conditions.All(c => !c.On || c.Test(r))); i--) Conditions[i].On = false;
        _quiet = false;
    }
    private bool _quiet;

    public FinderCondition AddCondition(string field)
    {
        var c = new FinderCondition(this, field);
        Conditions.Add(c);
        Changed();
        return c;
    }
    public void RemoveCondition(FinderCondition c) { if (Conditions.Remove(c)) Changed(); }
    public void MoveCondition(FinderCondition c, int by)
    {
        int i = Conditions.IndexOf(c), j = i + by;
        if (i < 0 || j < 0 || j >= Conditions.Count) return;
        Conditions.Move(i, j);
        Changed();
    }
    [RelayCommand] private void ClearAll() { Conditions.Clear(); _sort = ""; Changed(); }
    private void Changed() { _shown = PageSize; _held = false; Find(); }

    // ---- sorting: click a heading, click again to flip
    private string _sort = ""; private bool _down;
    [RelayCommand]
    private void Sort(string? key)
    {
        if (key == null) return;
        if (_sort == key) _down = !_down; else { _sort = key; _down = key == "ability"; }
        _shown = PageSize;
        Find();
    }
    private string Head(string key, string label) => _sort == key ? label + (_down ? " ↓" : " ↑") : label;
    private IBrush HeadFg(string key) => _sort == key ? Drawn.Gold : Drawn.Muted;
    public string AgeHead => Head("age", "AGE");
    public string AbilityHead => Head("ability", "ABILITY / POT");
    public string FeeHead => Head("fee", "LIKELY FEE");
    public IBrush AgeHeadFg => HeadFg("age");
    public IBrush AbilityHeadFg => HeadFg("ability");
    public IBrush FeeHeadFg => HeadFg("fee");

    private bool InFilter(TargetRow r, HashSet<int> targets) => Filter switch { AtClubs => !r.Free, FreeAgentsOnly => r.Free, Shortlist => targets.Contains(r.Player.Id), _ => true };

    /// <summary>Run the pills and the conditions over the pool, top row to bottom, And / Or as each row says.</summary>
    internal void Find()
    {
        if (_quiet || Closed || _team == null) return;
        var targets = Session.TransferTargets.ToHashSet();
        var pool = _all.Where(r => InFilter(r, targets)).ToList();
        var pass = new bool[pool.Count];
        Array.Fill(pass, true);
        bool any = false;
        for (int i = 0; i < Conditions.Count; i++)
        {
            var c = Conditions[i];
            if (c.On)
            {
                for (int k = 0; k < pool.Count; k++)
                    pass[k] = !any ? c.Test(pool[k]) : c.Or ? pass[k] || c.Test(pool[k]) : pass[k] && c.Test(pool[k]);
                any = true;
            }
            c.Place(i == 0, i == Conditions.Count - 1, pass.Count(x => x));
        }
        IEnumerable<TargetRow> list = pool.Where((_, k) => pass[k]);
        Func<TargetRow, double>? by = _sort switch { "age" => r => r.Age, "ability" => r => r.Player.CurrentAbility, "fee" => r => r.Fee.Low, _ => null };
        if (by != null) list = _down ? list.OrderByDescending(by) : list.OrderBy(by);
        _found = list.ToList();

        int on = Conditions.Count(c => c.On);
        CountText = $"{_found.Count:N0} of {pool.Count:N0} players" + (on > 0 ? $" · {Drawn.Plural(on, "condition")} on" : "");
        CountFg = on > 0 ? Drawn.Gold : Drawn.Muted;
        EmptyText = _found.Count > 0 ? ""
            : pool.Count == 0 && Filter == FreeAgentsOnly ? FreeAgentsEmptyNote
            : pool.Count == 0 && Filter == Shortlist ? "Your shortlist is empty. Pick a player and press Add to shortlist."
            : "No one matches all of these. Switch a condition off, or Clear all.";
        Pills = Filters.Select(f => new DrawnPill(f, f == Filter, new RelayCommand(() => Filter = f), true)).ToList();
        foreach (var n in new[] { nameof(NoConditions), nameof(HasEmpty), nameof(AgeHead), nameof(AbilityHead), nameof(FeeHead), nameof(AgeHeadFg), nameof(AbilityHeadFg), nameof(FeeHeadFg) }) OnPropertyChanged(n);
        Draw();
        KeepSelection();
    }

    private void Draw()
    {
        Rows.Clear();
        foreach (var r in _found.Take(_shown)) Rows.Add(r);
        int left = _found.Count - Rows.Count;
        MoreText = left > 0 ? $"Show {Math.Min(left, PageSize)} more of {left:N0}" : "";
        OnPropertyChanged(nameof(HasMore));
    }
    [RelayCommand] private void More() { _shown += PageSize; Draw(); }

    // ---- who is on the desk
    private TargetRow? _selected;
    /// <summary>He stays on the desk whatever the list shows: opened from My bids, or in contract talks.</summary>
    private bool _held;
    public TargetRow? Selected => _selected;
    /// <summary>You picked someone (the view brings the desk into sight when it sits under the list).</summary>
    public event Action? PickedByYou;

    public void PickTarget(TargetRow? row)
    {
        if (row == null) return;
        _held = false;
        Select(row);
        PickedByYou?.Invoke();
    }

    private void Select(TargetRow? row)
    {
        bool same = row != null && _selected?.Player == row.Player;
        if (_selected != null) _selected.Picked = false;
        _selected = row;
        if (row != null) row.Picked = true;
        if (!same) { TalksOpen = false; Talk.Show(null); DealReply = ""; StartBid(row); }
        OnPropertyChanged(nameof(Selected));
        BuildDesk();
    }

    /// <summary>After the list is rebuilt: the same man if he's still in it (or held), else the first who matches.</summary>
    private void KeepSelection()
    {
        var p = _selected?.Player;
        // Talks he can't have any more (he joined another club, the window shut) close; a signing or his last word stays up.
        if (TalksOpen && Talk.Player is { } t && !Talk.Signed && Talk.CanTalk && Session.CannotTalk(t) != null) { TalksOpen = false; Talk.Show(null); DealReply = ""; _held = false; }
        if (TalksOpen && Talk.Player == p) _held = true;
        var again = p == null ? null : (_held ? _all : _found).FirstOrDefault(r => r.Player == p);
        // He has just signed (he's in nobody's pool now): his answer stays up until you pick someone else.
        if (again == null && p != null && _held && Talk.Player == p) { BuildDesk(); return; }
        if (again == null) _held = false;
        Select(again ?? _found.FirstOrDefault());
    }
}
