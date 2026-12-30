using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 366: one eligible player on the call-up page. Built once; a pick updates the rows in place, so the list keeps its scroll.</summary>
public sealed class PickRow : ObservableObject
{
    public required Player Player { get; init; }
    public string Name => Player.Name;
    public string Club { get; init; } = "";
    public string Pos { get; init; } = "";
    /// <summary>G, W or B.</summary>
    public char Kind { get; init; }
    public int Age { get; init; }
    public int CaSort { get; init; }
    public string Ca { get; init; } = "";
    public string Pa { get; init; } = "";
    public int Caps { get; init; }
    /// <summary>"home", "Europe", "USA" or "".</summary>
    public bool AtHome { get; init; }
    public string Region { get; init; } = "";
    /// <summary>Why he can't be picked ("" when he can).</summary>
    public string Blocked { get; init; } = "";
    public bool Can => Blocked == "";
    /// <summary>Hurt now, back in time.</summary>
    public string Back { get; init; } = "";
    public required IRelayCommand Toggle { get; init; }

    public bool Picked { get; private set; }
    private bool _full, _locked;
    public void Set(bool picked, bool full, bool locked)
    {
        if (Picked == picked && _full == full && _locked == locked) return;
        Picked = picked; _full = full; _locked = locked;
        OnPropertyChanged(string.Empty);
    }

    public string Status => Blocked != "" ? Blocked : Picked ? "In the twelve" : Back != "" ? Back : "Available";
    public IBrush ChipBg => Blocked != "" ? RedBg : Picked ? Drawn.GreenBg : Back != "" ? Drawn.AmberBg : Drawn.Row;
    public IBrush ChipFg => Blocked != "" ? Drawn.Red : Picked ? Drawn.Green : Back != "" ? Drawn.Amber : Drawn.Grey;
    public IBrush Bg => Picked ? PickedBg : Brushes.Transparent;
    public double Dim => Can ? 1 : 0.65;
    public string Button => _locked ? (Picked ? "In" : "–") : Picked ? "Drop" : !Can ? "–" : _full ? "Full" : "Pick";
    public bool Enabled => !_locked && (Picked || Can && !_full);
    private bool Gold => Enabled && !Picked;
    public IBrush ButtonBg => Gold ? Drawn.Gold : Drawn.Track;
    public IBrush ButtonFg => Gold ? Drawn.DarkInk : Drawn.Grey;
    public string Why => _locked ? "Your twelve is confirmed" : !Can ? Blocked : "Your twelve is full: drop someone first";
    private static readonly IBrush RedBg = Drawn.B("#3A1F1F"), PickedBg = Drawn.B("#1B2230");
}

/// <summary>Run 366: a sortable column head.</summary>
public sealed record PickHead(string Label, IBrush Fg, IRelayCommand Sort);

/// <summary>
/// Run 366 (`danny-international-mockup-approved-dec5`): "pick my 12 from EVERY available player". Every eligible player in the
/// world, searched, filtered and sorted; unavailable players stay visible with the reason. With no call-up open it edits the
/// standing twelve (the one the summer starts from).
/// </summary>
public sealed partial class InternationalViewModel
{
    private List<PickRow> _all = new();
    private string _builtFor = "";
    [ObservableProperty] private IReadOnlyList<PickRow> _pickRows = Array.Empty<PickRow>();
    [ObservableProperty] private string _pickHeadline = "Pick your twelve";
    [ObservableProperty] private string _pickSub = "";
    public ObservableCollection<RecruitTile> PickTiles { get; } = new();
    public ObservableCollection<IBrush> Slots { get; } = new();
    [ObservableProperty] private string _pickedText = "";
    [ObservableProperty] private IBrush _pickedBrush = Drawn.Amber;
    public ObservableCollection<DrawnPill> PosPills { get; } = new();
    public ObservableCollection<DrawnPill> AgePills { get; } = new();
    public ObservableCollection<DrawnPill> WherePills { get; } = new();
    public ObservableCollection<PickHead> Heads { get; } = new();
    [ObservableProperty] private string _pickQuery = "";
    [ObservableProperty] private bool _availableOnly;
    [ObservableProperty] private string _pickFoot = "";
    [ObservableProperty] private IBrush _pickFootBrush = Drawn.Amber;
    [ObservableProperty] private string _pickCount = "";
    [ObservableProperty] private bool _canEditTwelve;
    [ObservableProperty] private bool _canChange;
    [ObservableProperty] private bool _showConfirm;
    [ObservableProperty] private bool _canConfirm;
    [ObservableProperty] private string _confirmWhy = "";
    [ObservableProperty] private bool _hasLast;
    private string _pos = "All", _age = "All", _where = "All", _sort = "ca";
    private bool _up;

    partial void OnPickQueryChanged(string value) => Filter();
    partial void OnAvailableOnlyChanged(bool value) => Filter();

    [RelayCommand]
    public void OpenPicker()
    {
        if (Session.NationalJobState.Code == null) return;
        _ceremonyAuto = null; // run 434 (review): a call-up that opens over the ceremony leaves it unseen, for the next visit
        HideViews();
        Picking = true;
        BuildPicker();
    }

    [RelayCommand]
    private void ResetFilters()
    {
        _pos = _age = _where = "All";
        PickQuery = ""; AvailableOnly = false;
        Filter();
    }

    [RelayCommand] private void AssistantTwelve() { if (Session.MyCallUp != null) Session.AssistantCallUp(); else Session.ResetNationalPicks(); AfterPick(); }
    [RelayCommand] private void LastTwelve() { Session.RepeatCallUp(); AfterPick(); }
    [RelayCommand] private void ConfirmTwelve() { Session.ConfirmCallUp(); AfterPick(); Shell.RefreshHeader(); Shell.Guide?.Refresh(); }
    [RelayCommand] private void ChangeTwelve() { Session.ReopenCallUp(); AfterPick(); Shell.RefreshHeader(); Shell.Guide?.Refresh(); }

    private void Pick(int id)
    {
        var s = Session;
        string? why = null;
        if (s.MyCallUp != null) why = s.ToggleCallUpPick(id); else s.ToggleNationalPick(id);
        AfterPick();
        if (why != null) (PickFoot, PickFootBrush) = (why, Drawn.Red);
    }

    private IReadOnlyCollection<int> Chosen => Session.MyCallUp?.Twelve ?? Session.NationalJobState.Picks;

    /// <summary>The whole list, once a day and call-up.</summary>
    private void BuildPicker()
    {
        var s = Session;
        var job = s.NationalJobState;
        if (_teams.FirstOrDefault(t => t.Nation.Code == job.Code) is not { } me) { Picking = false; return; }
        var cu = s.MyCallUp;
        string key = $"{job.Code}|{s.Today.DayNumber}|{cu?.Key}|{s.Phase}|{job.Games.Count}|{(s.Employed ? s.HumanTeam.Id + ":" + string.Join(",", s.HumanTeam.Roster.Select(p => p.Id)) : "")}|{s.Seed}";
        if (_builtFor != key)
        {
            _builtFor = key;
            var day = cu == null ? s.Today : s.CallUpDay(cu, s.Today);
            var places = new Dictionary<Team, (bool Home, string Region)>();
            (bool Home, string Region) Place(NationalPick x)
            {
                if (x.Club == null) return (false, "");
                if (places.TryGetValue(x.Club, out var got)) return got;
                var comp = s.World.Competitions.FirstOrDefault(c => c.Profile.Kind == Hardwood.Core.World.CompetitionKind.Domestic && c.Clubs.Contains(x.Club));
                string region = x.College || s.League.Teams.Contains(x.Club) ? "USA" : comp == null ? "Europe" : Hardwood.Core.World.Competitions.RegionOf(comp.Profile);
                return places[x.Club] = (PlaysAtHome(s, x.Club, x.College, me.Name), region);
            }
            PickRow Row(Player p, Team? club, bool college, int age, (bool Home, string Region) at, string? blocked)
            {
                double k = s.Employed ? Scouting.Knowledge(s.HumanTeam, p, prospect: college) : 1.0;
                int id = p.Id;
                return new PickRow
                {
                    Player = p, Age = age, AtHome = at.Home, Region = at.Region, Caps = job.Caps?.GetValueOrDefault(id) ?? 0,
                    Club = club == null ? (college ? "High school" : YouthCups.IsAcademy(id) ? "Federation academy" : "Free agent") : club.FullName + (college ? " (college)" : ""),
                    Pos = p.PrimaryPosition + (p.SecondaryPosition is { } two && two != p.PrimaryPosition ? $"/{two}" : ""),
                    Kind = p.PrimaryPosition is Position.PG or Position.SG ? 'G' : p.PrimaryPosition == Position.SF ? 'W' : 'B',
                    Ca = Scouting.Ability(p, k).ToString(), Pa = Scouting.Potential(p, k).ToString(), CaSort = p.CurrentAbility,
                    Blocked = blocked ?? "", Back = blocked == null && p.IsHurt(s.Today) && p.Injury is { } inj ? (cu != null ? $"Back {D(inj.ReturnDate)}" : $"Hurt to {D(inj.ReturnDate)}") : "",
                    Toggle = new RelayCommand(() => Pick(id)),
                };
            }
            // Run 420: the U23 Nations Cup's call-up lists the under-23s only (its age limit is on the page).
            var pool = cu is { AgeLimit: not null } ? s.CallUpPool() ?? Array.Empty<NationalPick>() // run 430: the youth event's own pool
                : cu is { Youth: true } ? me.Pool.Where(x => U23Cup.Eligible(x.Player, cu.Deadline.Year)) : me.Pool;
            _all = pool.Select(x => Row(x.Player, x.Club, x.College, x.Age, Place(x), cu == null ? null : s.CallUpBlocked(x.Player, x.Club))).ToList();
            // A pick gone from the world altogether has no row to drop him by.
            foreach (var id in Chosen.Where(id => s.AnyPlayer(id) == null && !YouthCups.IsAcademy(id)).ToList())
                if (cu == null) job.Picks.Remove(id); else if (!cu.Final) cu.Twelve.Remove(id);
            // A pick who has left the pool (retired, gone) stays listed so he can be dropped.
            var ids = _all.Select(r => r.Player.Id).ToHashSet();
            foreach (var id in Chosen.Where(id => !ids.Contains(id)).ToList())
                if (s.AnyPlayer(id) is { } p) _all.Add(Row(p, null, false, p.Age(day), (false, ""), "Not eligible"));
        }
        AfterPick();
        Filter();
    }

    /// <summary>The tiles, the buttons and every row's state after a pick.</summary>
    private void AfterPick()
    {
        var s = Session;
        var cu = s.MyCallUp;
        var chosen = Chosen.ToHashSet();
        const int size = NationalTeams.SquadSize;
        bool full = chosen.Count >= size, locked = cu != null && (cu.Final || cu.Confirmed);
        foreach (var r in _all) r.Set(chosen.Contains(r.Player.Id), full, locked);
        var sel = _all.Where(r => r.Picked).ToList();
        int g = sel.Count(r => r.Kind == 'G'), w = sel.Count(r => r.Kind == 'W'), b = sel.Count(r => r.Kind == 'B'), gone = chosen.Count - sel.Count(r => r.Can);
        string nation = s.NationalJobState.Name;
        string u23 = cu is { AgeLimit: { } lim } ? $"U{lim} " : cu is { Youth: true } ? "U23 " : "";
        PickHeadline = cu == null ? "Your standing twelve" : locked ? $"Your {u23}twelve" : $"Pick your {u23}twelve";
        PickSub = cu == null ? $"The twelve {nation} start the summer from. The next call-up asks you again."
            : cu.Final ? $"Named for {cu.Event}."
            : (cu.AgeLimit is { } al ? $"Under-{al}s only ({YouthCups.EligibleLine(cu.Deadline.Year, al)}), for {cu.Event}. "
               : cu.Youth ? $"Under-23s only ({U23Cup.EligibleLine(cu.Deadline.Year)}), for {cu.Event}. " : $"From every eligible player, for {cu.Event}. ")
              + (cu.BeforeJump ? "Due before the summer ends." : $"{(cu.Summer || s.Today > cu.Deadline ? "Due " + Due(s, cu) : $"Locked on {D(cu.Deadline)}")}.");
        PickedText = $"{chosen.Count} / {size}";
        PickedBrush = full && gone == 0 ? Drawn.Green : Drawn.Amber;
        Slots.Clear();
        for (int i = 0; i < size; i++) Slots.Add(i >= chosen.Count ? Drawn.Track : i >= chosen.Count - gone ? Drawn.RedBar : full ? Drawn.GreenBar : Drawn.Gold);
        string shortOf = sel.Count == 0 ? "" : b < NationalTeams.MinBigs ? $"Short of bigs: pick {NationalTeams.MinBigs - b} more" : g < NationalTeams.MinGuards ? $"Short of guards: pick {NationalTeams.MinGuards - g} more" : "";
        PickTiles.Clear();
        PickTiles.Add(new("POSITIONS", $"{g} G · {w} W · {b} B", Drawn.Ink, sel.Count == 0 ? "pick to see the balance" : shortOf != "" ? shortOf : "balanced",
            shortOf != "" ? Drawn.GoldLine : Drawn.Line, "Guards (PG, SG), wings (SF) and bigs (PF, C)"));
        PickTiles.Add(new("YOUR TWELVE", sel.Count == 0 ? "–" : $"{sel.Average(r => r.CaSort):0} · {sel.Average(r => r.Age).ToString("0.0", Inv)} yrs", Drawn.Ink, "average ability (of 200) and age", Drawn.Line, "The average of the players you've picked"));
        PickTiles.Add(new("ELIGIBLE", _all.Count.ToString("N0", Inv), Drawn.Ink, $"worldwide · {PickRows.Count.ToString("N0", Inv)} match your filters", Drawn.Line, cu is { AgeLimit: { } yl } ? $"Every {nation} player {YouthCups.EligibleLine(cu.Deadline.Year, yl)}: high-school prospects, college players, young pros and the federation's academy"
            : cu is { Youth: true } ? $"Every {nation} player {U23Cup.EligibleLine(cu.Deadline.Year)} and aged {NationalTeams.MinAge} or over: pros, college players and free agents"
            : $"Every {nation} player aged {NationalTeams.MinAge} or over: pros, college players and free agents"));
        CanEditTwelve = !locked;
        CanChange = cu is { Final: false, Confirmed: true };
        ShowConfirm = cu is { Final: false, Confirmed: false };
        CanConfirm = full && gone == 0;
        HasLast = ShowConfirm && s.LastCallUp.Count > 0;
        (PickFoot, PickFootBrush) =
            gone > 0 && cu is not { Final: true } ? (gone == 1 ? "One of your twelve can't play: drop him and pick another." : $"{gone} of your twelve can't play: drop them and pick others.", Drawn.Red)
            : !full ? ($"Pick {size - chosen.Count} more" + (cu == null ? ": your assistant's best fill the empty places." : " to confirm."), Drawn.Amber)
            : cu is { Final: true } ? ("The twelve are named.", Drawn.Green)
            : cu is { Confirmed: true } ? ("Confirmed.", Drawn.Green)
            : shortOf != "" ? ("Twelve picked, but the balance is off.", Drawn.Amber)
            : (cu == null ? "Twelve picked." : "Twelve picked. Confirm to lock them in.", Drawn.Green);
        ConfirmWhy = PickFoot;
        if (AvailableOnly || _sort == "status") Filter();
    }

    private void Filter()
    {
        if (!Picking) return;
        var s = Session;
        string nation = s.NationalJobState.Name;
        string q = PickQuery.Trim();
        var cmp = Inv.CompareInfo;
        bool Has(string text) => cmp.IndexOf(text, q, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
        IEnumerable<PickRow> rows = _all.Where(r =>
            (_pos == "All" || r.Kind == _pos[0]) &&
            (_age == "All" || (_age == "Under 23" ? r.Age < 23 : _age == "23–30" ? r.Age is >= 23 and <= 30 : r.Age > 30)) &&
            (_where == "All" || (_where == "home" ? r.AtHome : r.Region == _where)) &&
            (!AvailableOnly || r.Can || r.Picked) && (q == "" || Has(r.Name) || Has(r.Club)));
        IOrderedEnumerable<PickRow> By<T>(Func<PickRow, T> f) => _up ? rows.OrderBy(f) : rows.OrderByDescending(f);
        PickRows = (_sort switch
        {
            "name" => By(r => r.Player.LastName), "club" => By(r => r.Club), "pos" => By(r => (int)r.Player.PrimaryPosition), "age" => By(r => r.Age),
            "caps" => By(r => r.Caps), "status" => By(r => r.Picked ? 2 : r.Can ? 1 : 0), _ => By(r => r.CaSort),
        }).ThenByDescending(r => r.CaSort).ThenBy(r => r.Player.Id).ToList();
        if (PickTiles.Count == 3) PickTiles[2] = PickTiles[2] with { Sub = $"worldwide · {PickRows.Count.ToString("N0", Inv)} match your filters" };
        PickCount = $"{PickRows.Count.ToString("N0", Inv)} of {_all.Count.ToString("N0", Inv)} players";

        void Pills(ObservableCollection<DrawnPill> into, string now, Action<string> set, params (string Key, string Label)[] list)
        {
            into.Clear();
            foreach (var (key, label) in list) into.Add(new(label, now == key, new RelayCommand(() => { set(key); Filter(); }), Solid: true));
        }
        Pills(PosPills, _pos, v => _pos = v, ("All", "All"), ("G", "Guards"), ("W", "Wings"), ("B", "Bigs"));
        Pills(AgePills, _age, v => _age = v, ("All", "Any age"), ("Under 23", "Under 23"), ("23–30", "23–30"), ("Over 30", "Over 30"));
        var where = new List<(string, string)> { ("All", "Anywhere") };
        if (_all.Any(r => r.AtHome)) where.Add(("home", nation.Length <= 12 ? (nation == "USA" ? "In the USA" : $"In {nation}") : "At home"));
        if (_all.Any(r => r.Region == "Europe")) where.Add(("Europe", "Europe"));
        if (nation != "USA" && _all.Any(r => r.Region == "USA")) where.Add(("USA", "In the US"));
        Pills(WherePills, _where, v => _where = v, where.ToArray());
        Heads.Clear();
        foreach (var (key, label) in new[] { ("name", "PLAYER"), ("club", "CLUB"), ("pos", "POS"), ("age", "AGE"), ("ca", "ABILITY"), ("caps", "CAPS"), ("status", "STATUS") })
            Heads.Add(new(label + (_sort != key ? "" : _up ? " ▴" : " ▾"), _sort == key ? Drawn.SoftGold : Drawn.Muted, new RelayCommand(() =>
            {
                if (_sort == key) _up = !_up; else { _sort = key; _up = key is "name" or "club" or "pos"; }
                Filter();
            })));
    }
}
