using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Portraits;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 344: a view you saved on the Squad page's Players table (its name and columns, by key). Kept in settings.json.</summary>
public sealed class SavedSquadView
{
    public string Name { get; set; } = "";
    public List<string> Columns { get; set; } = new();
}

/// <summary>Run 344: one column the Players table can show (the "Columns · N" tick-list).</summary>
public sealed record SquadColumn(string Key, string Header, string Label);

/// <summary>Run 344: a pill (a view, or Table / Cards) or a column's tick in the picker.</summary>
public sealed record SquadPill(string Label, bool On, string Tip, IRelayCommand Pick)
{
    public IBrush Bg => On ? SquadHeaderModel.Gold : PillBg;
    public IBrush Fg => On ? GoldInk : PillFg;
    public IBrush Border => On ? SquadHeaderModel.Gold : PillLine;
    private static readonly IBrush PillBg = new SolidColorBrush(Color.Parse("#1D222C")), PillFg = new SolidColorBrush(Color.Parse("#C8CDD6")),
        PillLine = new SolidColorBrush(Color.Parse("#2C3340")), GoldInk = new SolidColorBrush(Color.Parse("#14110A"));
}

/// <summary>Run 344: a column's tick in the picker ("✓ Age" green when shown, "+ Age" when not).</summary>
public sealed record SquadTick(string Label, bool On, IRelayCommand Toggle)
{
    public string Text => (On ? "✓ " : "+ ") + Label;
    public IBrush Bg => On ? OnBg : OffBg;
    public IBrush Fg => On ? SquadHeaderModel.SoftGreen : SquadHeaderModel.Muted;
    public IBrush Border => On ? OnLine : OffLine;
    private static readonly IBrush OnBg = new SolidColorBrush(Color.Parse("#1E3A2A")), OffBg = new SolidColorBrush(Color.Parse("#1D222C")),
        OnLine = new SolidColorBrush(Color.Parse("#3F8F5F")), OffLine = new SolidColorBrush(Color.Parse("#2C3340"));
}

/// <summary>
/// Run 344 (`danny-squad-mockup-dec5`): what one row of the FM-style Players table shows beyond <see cref="PlayerRow"/>: the
/// rotation slot (PG…C green, B1… blue in minutes order, a grey dash out of the rotation, read from the live depth chart),
/// the squad role under the name, ability and potential in their tier inks, mood as a dot and word, the status and deal chips.
/// </summary>
public sealed class SquadCells
{
    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    private static readonly IBrush StartBg = B("#1F5F3C"), StartFg = B("#C9F5D9"), BenchBg = B("#263247"), BenchFg = B("#CFE0FF"), OutBg = B("#1D222C"), OutFg = B("#6B7383");
    private static readonly IBrush RedBg = B("#3A1F1F"), AmberBg = B("#3A2E14"), GreenBg = B("#1E3A2A"), None = Brushes.Transparent;

    public string Slot { get; init; } = "—";
    public int SlotOrder { get; init; }
    public IBrush SlotBg { get; init; } = OutBg;
    public IBrush SlotFg { get; init; } = OutFg;
    public string SlotTip { get; init; } = "";
    /// <summary>The shirt his picture wears.</summary>
    public Team? Team { get; init; }
    public string Role { get; init; } = "";
    public IBrush CaInk { get; init; } = SquadHeaderModel.Ink;
    public IBrush PaInk { get; init; } = SquadHeaderModel.Ink;
    public string CaTip { get; init; } = "";
    public string PaTip { get; init; } = "";
    /// <summary>The ability bar's fill, 0–56 px (of 200).</summary>
    public double CaBar { get; init; }
    public string Mood { get; init; } = "";
    public int MoodSort { get; init; }
    public IBrush MoodDot { get; init; } = SquadHeaderModel.Muted;
    public string Status { get; init; } = "Fit";
    public int StatusSort { get; init; }
    public IBrush StatusBg { get; init; } = None;
    public IBrush StatusFg { get; init; } = SquadHeaderModel.SoftGreen;
    /// <summary>The status cell's tip: the injury or away line, or (run 505) what his tiredness means.</summary>
    public string StatusTip { get; init; } = "";
    public string Deal { get; init; } = "-";
    public string DealSort { get; init; } = "";
    public IBrush DealBg { get; init; } = None;
    public IBrush DealFg { get; init; } = SquadHeaderModel.Ink;
    public string Grow { get; init; } = "";
    public int GrowSort { get; init; }
    /// <summary>Run 602: the ability he has gained since the season began ("+2"), or a dash.</summary>
    public int GrownSort { get; init; }
    public string Grown => GrownSort > 0 ? $"+{GrownSort}" : "–";
    public IBrush GrownFg => GrownSort > 0 ? SquadHeaderModel.SoftGreen : SquadHeaderModel.Muted;
    public IBrush GrowBg { get; init; } = None;
    public IBrush GrowFg { get; init; } = SquadHeaderModel.Ink;
    public int Gp { get; init; }
    public string Min { get; init; } = "—";
    public double MinSort { get; init; }
    public string Pts { get; init; } = "—";
    public string Reb { get; init; } = "—";
    public string Ast { get; init; } = "—";
    public string Wage { get; init; } = "-";
    public bool Hurt { get; init; }
    public bool Starter { get; init; }

    public static SquadCells For(GameSession s, Team team, Player p, PlayerRow row, DepthChart? chart, IReadOnlyList<int> benchOrder)
    {
        var st = (team == s.HumanTeam ? s.MyStats : s.Stats).GetValueOrDefault(p.Id);
        // The slot: from the rotation the next game will use (the Rotation tab's chart; left automatic, the assistant's five).
        int si = chart?.Starters.IndexOf(p.Id) ?? -1;
        double target = (chart?.MinutesTargets.GetValueOrDefault(p.Id) ?? 0) * RotationViewModel.ScaleFor(s, team);   // K102 (run 562): minutes of a game of his league
        int bi = benchOrder.ToList().IndexOf(p.Id);
        string[] spots = { "PG", "SG", "SF", "PF", "C" };
        var (slot, order, sbg, sfg, stip) = si is >= 0 and < 5 ? (spots[si], si, StartBg, StartFg, $"Starts at {spots[si]}")
            : bi >= 0 ? ($"B{bi + 1}", 10 + bi, BenchBg, BenchFg, $"Off the bench: {target:0} minutes")
            : ("—", 99, OutBg, OutFg, "Not in the rotation");
        bool hurt = p.IsHurt(s.Today);
        var cls = PlayerViewModel.ShownClass(s, p);
        string role = si >= 0 ? "Starter" : bi >= 0 ? "Rotation" : p.Age(s.Today) <= 22 && p.PotentialAbility - p.CurrentAbility >= 15 ? "Prospect" : "Reserve";
        if (s.InCollege && team == s.HumanTeam && s.IsCaptain(p)) role += " · captain";

        int caHigh = AbilityBadge.HighOf(row.CA) ?? p.CurrentAbility, paHigh = AbilityBadge.HighOf(row.PA) ?? p.PotentialAbility;
        var caTier = PortraitTiers.Body(caHigh); var paTier = PortraitTiers.Badge(paHigh);
        int mood = PeopleEngine.MoraleShown(p.Morale);
        string moodWord = PeopleEngine.Mood(mood) + (p.TradeRequested && !s.InCollege ? " · wants out" : "");
        var moodDot = MoodRow.Band(p.Morale) switch { 2 => SquadHeaderModel.Green, 1 => SquadHeaderModel.Muted, _ => mood < 35 ? SquadHeaderModel.Red : SquadHeaderModel.Amber };

        // Status: fit, out (red), or back within two days (amber, as the mock-up's "Back Tue").
        string status = "Fit"; int ssort = 2; IBrush sbg2 = None, sfg2 = SquadHeaderModel.SoftGreen;
        if (p.IsIneligible(s.Today)) { status = $"Ineligible · {p.IneligibleUntil:MMM d}"; ssort = 0; sbg2 = RedBg; sfg2 = SquadHeaderModel.SoftRed; }
        else if (!hurt && p.AwayUntil is { } back && back >= s.Today && p.AwayFrom is { } leaves && leaves <= s.Today.AddDays(3))
        {   // run 471: away with his national team for a FIBA window (amber: he's fit and back within days)
            status = leaves > s.Today ? $"Leaves {leaves:ddd} · {p.AwayWith}" : $"Away · back {back.AddDays(1):ddd}";
            ssort = 1; sbg2 = AmberBg; sfg2 = SquadHeaderModel.SoftAmber;
        }
        else if (hurt)
        {
            int days = p.Injury!.DaysOut(s.Today);
            bool soon = days <= 2;
            status = soon ? $"Back {p.Injury.ReturnDate:ddd}" : $"INJ · {days} days";
            ssort = soon ? 1 : 0; sbg2 = soon ? AmberBg : RedBg; sfg2 = soon ? SquadHeaderModel.SoftAmber : SquadHeaderModel.SoftRed;
        }
        string? statusTip = null;
        var tiredDay = team == s.HumanTeam && status == "Fit" ? s.TirednessDay : s.Today;   // review: worked out once a row
        if (status == "Fit" && team == s.HumanTeam && s.TirednessOf(p, tiredDay) is var tired and >= 0.03)
        {   // S3 part 2 (run 505): fit, but carrying tiredness into the next game (Tiredness.Word). The cell says "Tired" or
            // "Worn out" in amber; "A little tired" stays "Fit" in the cell (it costs little) and is named in the tip.
            string word = Hardwood.Core.Engine.Tiredness.Word(tired);
            if (tired >= GameSession.TiredShownFrom) { status = word; ssort = 1; sbg2 = AmberBg; sfg2 = SquadHeaderModel.SoftAmber; }
            int days = s.DaysToFresh(p, tiredDay);
            statusTip = $"{p.Name}: {word.ToLowerInvariant()} {(tiredDay == s.Today ? "today" : "for " + tiredDay.ToString("ddd, MMM d"))}. "
                + "A night's minutes add tiredness and days off take it away"
                + (days > 0 ? $" (about {days} day{(days == 1 ? "" : "s")} off to be fresh). " : ". ")
                + $"Tired legs shoot and defend a little worse, and he's {(s.TiredRisk(tired) - 1) * 100:0}% likelier to get hurt.";
        }

        // Deal ends: "This summer" in amber (college: the final season), else the year it runs to.
        string deal; string dsort; IBrush dbg = None, dfg = SquadHeaderModel.Ink;
        if (cls != null) { deal = cls.Final ? "Final season" : cls.Long; dsort = cls.Final ? "0" : $"{5 - cls.Year}"; if (cls.Final) { dbg = AmberBg; dfg = SquadHeaderModel.SoftAmber; } }
        else if (p.Contract is { } c)
        {
            bool ends = s.EndsThisSummer(p, team);
            int seasonEnd = s.League.Season + 1 + Math.Max(0, c.Years - (s.ContractsCounted(team) ? 0 : 1));
            deal = ends ? "This summer" : $"{seasonEnd}";
            dsort = ends ? "0" : $"{seasonEnd}";
            if (ends) { dbg = AmberBg; dfg = SquadHeaderModel.SoftAmber; }
        }
        else { deal = "-"; dsort = "9"; }

        int grow = Math.Max(0, paHigh - caHigh);
        var (gtext, gbg, gfg) = grow >= 15 ? ($"+{grow} · high", GreenBg, SquadHeaderModel.SoftGreen) : grow > 0 ? ($"+{grow}", None, SquadHeaderModel.Ink) : ("At peak", None, SquadHeaderModel.Muted);

        return new SquadCells
        {
            Slot = slot, SlotOrder = order, SlotBg = sbg, SlotFg = sfg, SlotTip = stip,
            Team = team,
            Role = role,
            CaInk = B(PortraitTiers.NumberInk(caTier)), PaInk = B(PortraitTiers.NumberInk(paTier)),
            CaTip = $"Ability {row.CA} of 200 · {caTier.Name}", PaTip = $"Potential {row.PA} of 200 · {paTier.Name}",
            CaBar = Math.Clamp(caHigh / 200.0 * 56, 2, 56),
            Mood = moodWord, MoodSort = mood, MoodDot = moodDot,
            Status = status, StatusSort = ssort, StatusBg = sbg2, StatusFg = sfg2, StatusTip = statusTip ?? row.Status,
            Deal = deal, DealSort = dsort, DealBg = dbg, DealFg = dfg,
            Grow = gtext, GrowSort = grow, GrownSort = GameSession.GrownThisSeason(p), GrowBg = gbg, GrowFg = gfg,
            Gp = st?.Games ?? 0,
            Min = target > 0 ? $"{target:0}" : "—", MinSort = target,   // the rotation's minutes for the next game (the Stats view's GP and PTS are the season's)
            Pts = st is { Games: > 0 } ? $"{st.Ppg:0.0}" : "—", Reb = st is { Games: > 0 } ? $"{st.Rpg:0.0}" : "—", Ast = st is { Games: > 0 } ? $"{st.Apg:0.0}" : "—",
            Wage = cls != null ? "Scholarship" : p.Contract is { } k ? Budgets.Money(k.Salary) : "-",
            Hurt = hurt, Starter = si >= 0,
        };
    }
}

/// <summary>Run 344: the closable panel a click on a row opens (Danny's mock-up): ability and potential, the growth line, one
/// note, one main action, and the full profile.</summary>
public sealed class SquadSummary
{
    public required Player Player { get; init; }
    public required Team Team { get; init; }
    public required string Name { get; init; }
    public required string Sub { get; init; }
    public required string Ca { get; init; }
    public required string Pa { get; init; }
    public required IBrush CaInk { get; init; }
    public required IBrush PaInk { get; init; }
    public double CaWidth { get; init; }
    public double PaWidth { get; init; }
    public required string Growth { get; init; }
    public required IBrush GrowthBrush { get; init; }
    public required string Note { get; init; }
    public required IBrush NoteBrush { get; init; }
    public required string Action { get; init; }
    public required string ActionTip { get; init; }
    public required IRelayCommand Act { get; init; }
    public required IRelayCommand OpenFull { get; init; }
    public const double BarWidth = 268;
}

public sealed partial class RosterViewModel
{
    /// <summary>Run 344: the Squad page's top (headline, tiles, tabs).</summary>
    [ObservableProperty] private SquadHeaderModel _header = new();

    /// <summary>Every column the Players table can show, in table order (the name always shows).</summary>
    public static readonly SquadColumn[] Catalogue =
    {
        new("slot", "SLOT", "Slot"), new("name", "PLAYER", "Player"), new("pos", "POS", "Pos"), new("yr", "YR", "Class"), new("age", "AGE", "Age"),
        new("ht", "HT", "Height"), new("ca", "ABILITY", "Ability"), new("pa", "POTENTIAL", "Potential"), new("grow", "ROOM TO GROW", "Room to grow"),
        new("grown", "THIS SEASON", "Growth this season"), /* run 602 */ new("mood", "MOOD", "Mood"),
        new("status", "STATUS", "Status"), new("gp", "GP", "GP"), new("min", "MIN", "Min"), new("pts", "PTS", "Pts"), new("reb", "REB", "Reb"),
        new("ast", "AST", "Ast"), new("fg", "FG%", "FG%"), new("sho", "SHO", "Shooting"), new("ply", "PLY", "Playmaking"), new("def", "DEF", "Defence"),
        new("men", "MEN", "Mental"), new("phy", "PHY", "Physical"), new("wage", "WAGE", "Wage"), new("deal", "DEAL ENDS", "Deal ends"),
        new("role", "SQUAD ROLE", "Squad role"),
    };

    /// <summary>The built-in views (Danny's four). College swaps the wage for the class year.</summary>
    public IReadOnlyDictionary<string, string[]> Presets => new Dictionary<string, string[]>
    {
        // CS3: a college program's class year sits beside the age.
        ["Overview"] = ShowClassYear ? new[] { "slot", "name", "pos", "yr", "age", "ca", "mood", "status", "min", "pts" } : new[] { "slot", "name", "pos", "age", "ca", "mood", "status", "min", "pts" },
        ["Stats"] = new[] { "slot", "name", "pos", "gp", "min", "pts", "reb", "ast", "fg" },
        ["Contracts"] = ShowClassYear ? new[] { "name", "yr", "age", "role", "deal", "mood", "ca" } : new[] { "name", "age", "role", "wage", "deal", "mood", "ca" },
        ["Development"] = new[] { "name", "age", "pos", "ca", "pa", "grow", "grown", "min", "role" },
    };

    [ObservableProperty] private string _viewName = AppSettings.Current.SquadView;
    /// <summary>The columns shown, by key (the name column always shows).</summary>
    [ObservableProperty] private List<string> _columns = new();
    [ObservableProperty] private bool _edited;
    [ObservableProperty] private bool _showPicker;
    public ObservableCollection<SquadPill> ViewPills { get; } = new();
    public ObservableCollection<SquadPill> LayoutPills { get; } = new();
    public ObservableCollection<SquadTick> Ticks { get; } = new();
    public string ColumnsText => $"Columns · {Columns.Count(k => k != "name") + 1}";
    public string SaveName => $"My view {AppSettings.Current.SquadViews.Count + 1}";
    public string SaveText => $"+ Save as “{SaveName}”";
    public bool CanSave => Edited;

    /// <summary>Picks a view by name (a built-in one or one you saved).</summary>
    public void PickView(string name)
    {
        var cols = ViewColumns(name);
        if (cols == null) return;
        ViewName = name;
        Columns = cols.ToList();
        Edited = false;
        AppSettings.Current.SquadView = name;
        AppSettings.Current.Save();
        CardView = false;
        BuildPills();
    }

    private IReadOnlyList<string>? ViewColumns(string name) =>
        Presets.TryGetValue(name, out var p) ? p : AppSettings.Current.SquadViews.FirstOrDefault(v => v.Name == name)?.Columns;

    /// <summary>Ticks or unticks a column; the view then reads "(edited)" and can be saved as your own.</summary>
    public void ToggleColumn(string key)
    {
        if (key == "name") return;
        var order = Catalogue.Select(c => c.Key).ToList();
        var next = Columns.Contains(key) ? Columns.Where(k => k != key).ToList() : Columns.Append(key).OrderBy(order.IndexOf).ToList();
        Columns = next;
        Edited = !(ViewColumns(ViewName) ?? Array.Empty<string>()).SequenceEqual(next);
        BuildPills();
    }

    [RelayCommand]
    public void SaveView()
    {
        if (!Edited) return;
        var name = SaveName;
        AppSettings.Current.SquadViews.Add(new SavedSquadView { Name = name, Columns = Columns.ToList() });
        AppSettings.Current.SquadView = name;
        AppSettings.Current.Save();
        ViewName = name;
        Edited = false;
        BuildPills();
    }

    [RelayCommand]
    private void TogglePicker() { ShowPicker = !ShowPicker; }

    partial void OnColumnsChanged(List<string> value) { OnPropertyChanged(nameof(ColumnsText)); }
    partial void OnEditedChanged(bool value) { OnPropertyChanged(nameof(CanSave)); OnPropertyChanged(nameof(SaveName)); OnPropertyChanged(nameof(SaveText)); }

    private void BuildPills()
    {
        ViewPills.Clear();
        foreach (var name in Presets.Keys.Concat(AppSettings.Current.SquadViews.Select(v => v.Name)))
        {
            var n = name;
            bool on = n == ViewName && !CardView;
            ViewPills.Add(new SquadPill(on && Edited ? $"{n} (edited)" : n, on, $"Show the {n} columns", new RelayCommand(() => PickView(n))));
        }
        LayoutPills.Clear();
        LayoutPills.Add(new SquadPill("Table", !CardView, "The table", new RelayCommand(() => { CardView = false; BuildPills(); })));
        LayoutPills.Add(new SquadPill("Cards", CardView, "The players as cards (click a card to flip it)", new RelayCommand(() => { CardView = true; BuildPills(); })));
        Ticks.Clear();
        foreach (var c in Catalogue.Where(c => c.Key != "name" && (c.Key != "yr" || ShowClassYear)))
        {
            var k = c.Key;
            Ticks.Add(new SquadTick(c.Label, Columns.Contains(k), new RelayCommand(() => ToggleColumn(k))));
        }
        OnPropertyChanged(nameof(ColumnsText));
    }

    // ------------------------------------------------------------------ the summary panel

    [ObservableProperty] private SquadSummary? _summaryPanel;
    public bool HasSummary => SummaryPanel != null;
    partial void OnSummaryPanelChanged(SquadSummary? value) => OnPropertyChanged(nameof(HasSummary));
    [RelayCommand] private void CloseSummary() { SummaryPanel = null; Selected = null; }

    partial void OnSelectedChanged(PlayerRow? value) => SummaryPanel = value == null ? null : BuildSummary(value);

    private SquadSummary BuildSummary(PlayerRow row)
    {
        var s = Session; var p = row.Player; var team = Team ?? s.HumanTeam;
        bool mine = team == s.HumanTeam && s.Employed;
        var cells = row.Squad ?? new SquadCells();
        int ca = AbilityBadge.HighOf(row.CA) ?? p.CurrentAbility, pa = AbilityBadge.HighOf(row.PA) ?? p.PotentialAbility;
        int grow = Math.Max(0, pa - ca);
        string growth = grow >= 15 ? $"Room to grow: +{grow}" : grow > 0 ? $"Near his peak: +{grow} left" : "At his peak";
        if (GameSession.GrownThisSeason(p) is > 0 and var grown) growth += $" · +{grown} this season";   // K110 B (run 581)
        string note; IBrush noteBrush; string action; string tip; Action act;
        if (mine && p.IsHurt(s.Today))
        {
            note = $"{p.Injury!.Name}: out {GameSession.DayCount(p.Injury.DaysOut(s.Today))}."; noteBrush = SquadHeaderModel.SoftRed;
            action = "Go to Rotation"; tip = "Who starts and the minutes"; act = () => Shell.Navigate("Rotation");
        }
        else if (mine && (MoodRow.Band(p.Morale) == 0 || p.TradeRequested))
        {
            note = $"{PeopleEngine.Mood(p.Morale)} ({PeopleEngine.MoraleShown(p.Morale)}/100)" + (p.TradeRequested && !s.InCollege ? ": he wants out." : "."); noteBrush = SquadHeaderModel.SoftAmber;
            action = "Talk to him"; tip = "Morale: his reasons and the talks"; act = () => TalkTo(p);
        }
        else if (mine && !s.InCollege && s.EndsThisSummer(p, team))
        {
            note = "His deal ends this summer."; noteBrush = SquadHeaderModel.SoftAmber;
            action = "Talk to him"; tip = "Morale: his mood and the talks. New deals are offered in the summer"; act = () => TalkTo(p);
        }
        else if (mine && grow >= 15)
        {
            note = "Growing: minutes and training speed it up."; noteBrush = SquadHeaderModel.SoftGreen;
            action = "Set his training"; tip = "Staff & Training"; act = () => Shell.Navigate("Staff & Training");
        }
        else if (mine)
        {
            note = "No issues."; noteBrush = SquadHeaderModel.SoftGreen;
            action = "Talk to him"; tip = "Morale: his mood and the talks"; act = () => TalkTo(p);
        }
        else
        {
            note = $"{team.FullName}"; noteBrush = SquadHeaderModel.Muted;
            action = "Open full profile"; tip = "His page"; act = () => Shell.ShowPlayer(p);
        }
        return new SquadSummary
        {
            Player = p, Team = team, Name = p.Name,
            Sub = $"{row.Pos} · age {row.Age}" + (cells.Role.Length > 0 ? $" · {cells.Role}" : ""),
            Ca = row.CA, Pa = row.PA, CaInk = cells.CaInk, PaInk = cells.PaInk,
            CaWidth = Math.Clamp(ca / 200.0, 0, 1) * SquadSummary.BarWidth, PaWidth = Math.Clamp(pa / 200.0, 0, 1) * SquadSummary.BarWidth,
            Growth = growth, GrowthBrush = grow >= 15 ? SquadHeaderModel.SoftGreen : SquadHeaderModel.Muted,
            Note = note, NoteBrush = noteBrush, Action = action, ActionTip = tip,
            Act = new RelayCommand(act), OpenFull = new RelayCommand(() => Shell.ShowPlayer(p)),
        };
    }

    private void TalkTo(Player p) => Shell.OpenTalk(p);

    /// <summary>Fills each row's Squad cells and rebuilds the header and pills (called at the end of Refresh).</summary>
    private void RefreshSquad(Team team)
    {
        var chart = team.DepthChart ?? (team.Roster.Count > 0 ? RotationViewModel.Suggest(team, RotationViewModel.SuggestDate(Session, team)) : null);
        var bench = chart == null ? new List<int>() : chart.MinutesTargets.Where(kv => kv.Value > 0 && !chart.Starters.Contains(kv.Key))
            .OrderByDescending(kv => kv.Value).Select(kv => kv.Key).ToList();
        foreach (var row in Rows) row.Squad = SquadCells.For(Session, team, row.Player, row, chart, bench);
        // FM's "Pkd" order: the five PG to C, the bench in minutes order, then the rest by ability.
        var ordered = Rows.OrderBy(r => r.Squad!.SlotOrder).ThenByDescending(r => r.Player.CurrentAbility).ToList();
        if (!ordered.SequenceEqual(Rows)) { Rows.Clear(); foreach (var r in ordered) Rows.Add(r); }
        if (Columns.Count == 0) Columns = (ViewColumns(ViewName) ?? Presets["Overview"]).ToList();
        if (ViewColumns(ViewName) == null) { ViewName = "Overview"; Columns = Presets["Overview"].ToList(); }
        if (!ShowClassYear && Columns.Contains("yr")) Columns = Columns.Where(k => k != "yr").ToList();
        Header = SquadHeaderModel.Build(Shell, "Roster");
        BuildPills();
        if (Selected != null && !Rows.Contains(Selected)) Selected = null;   // review: never a panel for a row that's gone
        if (Selected != null) SummaryPanel = BuildSummary(Selected);
    }
}
