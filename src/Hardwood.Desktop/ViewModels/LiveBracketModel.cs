using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 522: one place on the live bracket board.</summary>
public sealed record LiveSlot(string Seed, string Name, string Tag, IBrush Bg, IBrush Ink, IBrush Ring, double Fade, bool Fresh, bool Upset, bool Mine, string Tip)
{
    public bool HasTag => Tag.Length > 0;
    public bool Filled => Name.Length > 0;
    /// <summary>H1076 (run B14): the name on a narrow board.</summary>
    public string Short { get; init; } = Name;
}

/// <summary>Run 522: a round's column (its title and its places, spaced evenly down the board).</summary>
public sealed record LiveColumn(string Title, IReadOnlyList<LiveSlot> Slots);

/// <summary>
/// Run 522 (broadcast package item 6, `danny-broadcast-graphics-dec22`; Danny's canvas board "March Madness live bracket",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): a region of March Madness as an HSN board, the results coming in one at a
/// time in the order they were played. It opens at the start of the region's last day of games, so that day's results are
/// there to bring in with "Next result"; "All results" shows them at once and "Start over" goes back to the Round of 64's field.
/// The result just in is outlined (an upset flashes red under an UPSET banner), Cinderellas are tagged, and the region's upsets
/// and the perfect brackets left in a 10-million-entry pool run beside the title. Read from <see cref="LiveBracket"/>.
/// </summary>
public sealed partial class LiveBracketModel : ObservableObject
{
    private readonly CollegeViewModel _page;
    public LiveBracketModel(CollegeViewModel page) => _page = page;

    [ObservableProperty] private IReadOnlyList<ViewTab> _regionTabs = Array.Empty<ViewTab>();
    [ObservableProperty] private IReadOnlyList<LiveColumn> _columns = Array.Empty<LiveColumn>();
    [ObservableProperty] private string _kicker = "HSN · MARCH MADNESS";
    [ObservableProperty] private string _roundTitle = "THE BRACKET";
    [ObservableProperty] private string _upsets = "0";
    [ObservableProperty] private string _perfect = LiveBracket.Count(LiveBracket.Pool);
    [ObservableProperty] private string _perfectTip = "";
    [ObservableProperty] private bool _hasBanner;
    [ObservableProperty] private string _bannerText = "";
    [ObservableProperty] private string _lastText = "";
    [ObservableProperty] private string _progress = "";
    [ObservableProperty] private bool _canNext;
    [ObservableProperty] private bool _canAll;
    [ObservableProperty] private bool _canReset;
    /// <summary>Bumped when a new result comes in, so the view plays the flash and the banner.</summary>
    [ObservableProperty] private int _stamp;

    private CollegeSeason? _season;
    private int _region = -1, _shown, _count = -1;

    private GameSession? Session => _page.Shell.Session;

    /// <summary>Fills the board; a new season, region or day of results (re)opens it at the start of the region's last day.</summary>
    public void Refresh()
    {
        if (Session?.World.College is not { } c || !c.Season.Selected) { Clear(); return; }
        var s = c.Season;
        if (!ReferenceEquals(s, _season) || _region < 0)
        {
            _season = s;
            int mine = MyId is { } me ? c.RegionOf(me) : -1;
            _region = mine >= 0 ? mine : 0;
            _count = -1;
        }
        var results = LiveBracket.Results(s, _region);
        if (results.Count != _count) { _count = results.Count; _shown = LiveBracket.Opening(results); }
        Draw(false);
    }

    private int? MyId => Session is { Employed: true, InCollege: true } x ? x.HumanTeam.Id : null;

    [RelayCommand]
    private void Next() { if (!CanNext) return; _shown++; Draw(true); }

    [RelayCommand]
    private void All() { if (!CanAll) return; _shown = _count; Draw(true); }

    [RelayCommand]
    private void Reset() { if (!CanReset) return; _shown = 0; Draw(false); }

    private void Go(int region)
    {
        if (region == _region || _season == null) return;
        _region = region;
        var results = LiveBracket.Results(_season, region);
        _count = results.Count;
        _shown = LiveBracket.Opening(results);
        Draw(false);
    }

    private void Clear()
    {
        _season = null; _region = -1; _count = -1;
        Columns = Array.Empty<LiveColumn>(); RegionTabs = Array.Empty<ViewTab>();
        HasBanner = false; CanNext = CanAll = CanReset = false; LastText = Progress = "";
    }

    private void Draw(bool fresh)
    {
        if (Session?.World.College is not { } c || _season == null) { Clear(); return; }
        int? me = MyId;
        int mineRegion = me is { } m ? c.RegionOf(m) : -1;
        var b = LiveBracket.Build(_season, _region, _shown, me);
        _shown = b.Shown;
        // Run 522 review: the result just in is marked (and an upset bannered) only when it was just brought in, not when the
        // board opens on an earlier day's last game.
        if (!fresh && b.Last != null)
            b = b with { Columns = b.Columns.Select(col => col with { Slots = col.Slots.Select(x => x with { Fresh = false, Upset = false }).ToList() }).ToList() };
        var last = fresh ? b.Last : null;
        RegionTabs = MadnessBracket.Regions.Select((r, i) =>
            new ViewTab(i == mineRegion ? $"{r.ToUpperInvariant()} · YOURS" : r.ToUpperInvariant(), i == _region, new RelayCommand(() => Go(i)))).ToList();
        Kicker = $"HSN · MARCH MADNESS · {MadnessBracket.Regions[_region].ToUpperInvariant()} REGION";
        RoundTitle = b.Round;
        Upsets = b.Upsets.ToString();
        Perfect = LiveBracket.Count(b.Perfect);
        PerfectTip = $"Of a {LiveBracket.Count(LiveBracket.Pool)}-entry national pool, picked the way fans fill in brackets "
                     + "(the better seed most of the time, more often the bigger the gap). It counts every game in the field on earlier days, "
                     + "and this region's results so far on the day shown.";
        string School(int id) => c.Program(id)?.City ?? "?";
        HasBanner = last is { Upset: true };
        BannerText = last is { Upset: true } u ? $"({u.WinnerSeed}) {School(u.Winner)} beat ({u.LoserSeed}) {School(u.Loser)}, {u.Score}" : "";
        LastText = b.Last is { } shownLast && last == null
            ? $"Last in: {School(shownLast.Winner)} {shownLast.Score} over {School(shownLast.Loser)} · {CollegeWorld.RoundName(shownLast.Round)} · {shownLast.Date.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}"
            : last != null
            ? $"Final: {School(last.Winner)} {last.Score} over {School(last.Loser)} · {CollegeWorld.RoundName(last.Round)} · {last.Date.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}"
            : b.Total == 0 ? "The region's first games are still to come."
            : $"{Drawn.Plural(b.Total, "result")} to bring in.";
        Progress = b.Total == 0 ? "" : $"{b.Shown} of {Drawn.Plural(b.Total, "result")}" + (b.Shown < b.Total ? $" · {b.Total - b.Shown} still to come" : "");
        CanNext = b.Shown < b.Total;
        CanAll = b.Shown < b.Total;
        CanReset = b.Shown > 0;
        Columns = b.Columns.Select((col, k) => new LiveColumn(col.Title, col.Slots.Select(sl => Slot(sl, k, c)).ToList())).ToList();
        if (fresh && last != null) Stamp++;
    }

    private static readonly IBrush Empty = Drawn.B("#141B2E"), EmptyRing = Drawn.B("#1D2433"), Plain = Drawn.B("#1D2433"), Cinder = Drawn.B("#3A1D22"),
        MineBg = Drawn.B("#262016"), Gold = Drawn.B("#F2B632"), UpsetRing = Drawn.B("#FF5E5E"), None = Brushes.Transparent, Muted = Drawn.B("#7D889C");
    private static readonly string[] Into = { "", "into the Round of 32", "into the Sweet 16", "into the Elite Eight", "into the Final Four" };

    private static LiveSlot Slot(LiveBracket.Slot sl, int column, CollegeWorld c)
    {
        if (sl.Team is not { } id)
            return column == 0   // run 522 review: a First Four line not yet played
                ? new LiveSlot("", "First Four winner", "", Empty, Muted, EmptyRing, 1, false, false, false, "This line goes to the winner of a First Four game.") { Short = "First Four" }
                : new LiveSlot("", "", "", Empty, Brushes.White, EmptyRing, 1, false, false, false, "");
        var t = c.Program(id);
        string name = t?.City ?? "?";
        string tag = sl.Cinderella && sl.Mine ? "YOU · CINDERELLA" : sl.Cinderella ? "CINDERELLA" : sl.Mine ? "YOU" : "";
        var bg = sl.Mine ? MineBg : sl.Cinderella ? Cinder : Plain;
        var ring = sl.Fresh ? (sl.Upset ? UpsetRing : Gold) : sl.Mine ? Gold : None;
        string where = Into[column];
        string tip = $"({sl.Seed}) {t?.FullName ?? name}" + (column > 0 ? $": through {where}" : "") + (sl.Out ? ", then knocked out" : "")
                     + (sl.Cinderella ? ". A Cinderella: a double-digit seed in the Sweet 16 or beyond." : ".");
        return new LiveSlot(sl.Seed.ToString(), name, tag, bg, sl.Mine ? Gold : Brushes.White, ring, sl.Out ? 0.45 : 1, sl.Fresh, sl.Upset, sl.Mine, tip) { Short = name.Length > 10 && t != null ? t.Abbreviation : name };
    }
}
