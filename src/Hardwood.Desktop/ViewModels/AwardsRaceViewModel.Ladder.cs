using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 526: one name on the ladder, laid out for the board's width. A player opens his card, a coach his club.</summary>
public sealed record LadderRung(string Rank, string Name, string Club, string Tag, string Line, string Case, string Move, IBrush MoveInk, string Tip, IRelayCommand Open,
                               IBrush Bg, IBrush Ring, IBrush Ink, IBrush Sub, IBrush RankInk, IBrush TagBg, IBrush TagFg, double RankSize,
                               double Height, double RankW, double NameW, double LineW, double MoveW)
{
    public bool HasTag => Tag.Length > 0;
}

/// <summary>
/// Run 526 (broadcast package item 6, `danny-broadcast-graphics-dec22`; Danny's canvas board "Awards ladders",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the HSN ladder at the top of the Awards race page: the top five in the
/// MVP, rookie, defense and coach races, the leader in gold, with each man's case and his move in a week. The full top tens
/// stay under it. Read from <see cref="AwardsLadders"/>.
/// </summary>
public sealed partial class AwardsRaceViewModel
{
    public static readonly (string Key, string Tab, string Title)[] LadderNames =
    {
        (AwardsLadders.Mvp, "MVP", "MVP LADDER"), (AwardsLadders.Rookie, "ROOKIE", "ROOKIE OF THE YEAR"),
        (AwardsLadders.Defense, "DEFENSE", "DEFENSIVE PLAYER"), (AwardsLadders.Coach, "COACH", "COACH OF THE YEAR"),
    };

    [ObservableProperty] private bool _hasLadder;
    [ObservableProperty] private int _ladder;
    [ObservableProperty] private string _ladderKicker = "";
    [ObservableProperty] private string _ladderTitle = "";
    [ObservableProperty] private string _ladderNone = "";
    [ObservableProperty] private IReadOnlyList<StageTab> _ladderTabs = Array.Empty<StageTab>();
    [ObservableProperty] private IReadOnlyList<LadderRung> _ladderRows = Array.Empty<LadderRung>();
    /// <summary>Bumped when the ladder is new to the viewer, so the view plays its entrance.</summary>
    [ObservableProperty] private int _stamp;
    /// <summary>An entrance the viewer hasn't seen yet (as the Finals board: the page is filled before its view exists).</summary>
    public bool EntranceDue { get; set; }

    private AwardsLadders? _ladders;
    private GameSession? _ladderOf;
    private bool _narrow;
    /// <summary>Set by the view: the board is 800 wide on a narrow page, with taller rows so the lines can wrap.</summary>
    public bool Narrow { get => _narrow; set { if (_narrow == value) return; _narrow = value; if (_ladders != null) DrawLadder(false); } }

    private void FillLadder()
    {
        var was = _ladders;
        _ladders = AwardsLadders.Build(Session);
        if (_ladders is not { } now) { HasLadder = false; LadderRows = Array.Empty<LadderRung>(); return; }
        bool fresh = was == null || _ladderOf != Session || (was.AsOf, was.Final) != (now.AsOf, now.Final);
        _ladderOf = Session;
        HasLadder = true;
        DrawLadder(fresh);
    }

    private void GoLadder(int i)
    {
        if (i == Ladder || _ladders == null) return;
        Ladder = i;
        DrawLadder(true);
    }

    private static readonly IBrush LGold = Drawn.B("#F2B632"), LGoldInk = Drawn.B("#141007"), LGoldSub = Drawn.B("#3D2F08"), LTile = Drawn.B("#1A2030"),
        LSub = Drawn.B("#AEB7C6"), LUp = Drawn.B("#34D399"), LDown = Drawn.B("#FF7B72"), LSame = Drawn.B("#8E99AD");

    private static string Cap(string s) => char.ToUpperInvariant(s[0]) + s[1..];

    private void DrawLadder(bool fresh)
    {
        var x = _ladders!;
        var (key, _, title) = LadderNames[Ladder];
        LadderTitle = title;
        LadderKicker = $"HSN · THE {(Session.Employed && !Session.InNabl ? Hardwood.Core.Names.Brand.TopShort + " " : "")}LADDER · "
            + (x.Final ? "THE VOTE IS IN" : x.AsOf != null ? $"WEEK {x.Week}" : "BEFORE THE VOTE");
        LadderTabs = LadderNames.Select((n, i) => new StageTab(n.Tab, i == Ladder ? LGold : LTile, i == Ladder ? LGoldInk : Brushes.White, new RelayCommand(() => GoLadder(i)), true,
            $"The top {AwardsLadders.Rungs} for {n.Key switch { AwardsLadders.Mvp => "Most Valuable Player", AwardsLadders.Rookie => "Rookie of the Year", AwardsLadders.Defense => "Defensive Player of the Year", _ => "Coach of the Year" }}.")).ToList();
        var rows = x.Ladders.First(l => l.Key == key).Rows;
        LadderNone = rows.Count > 0 ? "" : key == AwardsLadders.Rookie ? "No rookie has played enough to be in the running." : "Nobody is in the running.";
        var (rankW, nameW, lineW, moveW) = Narrow ? (56.0, 226.0, 264.0, 98.0) : (90.0, 380.0, 490.0, 110.0);
        LadderRows = rows.Select((r, i) =>
        {
            bool first = i == 0;
            string share = r.Share is { } v ? v < 0.005 ? "<1%" : string.Create(CultureInfo.InvariantCulture, $"{v * 100:0}%") : "";
            string move = x.Final ? first ? "WINNER" : share.Length > 0 ? $"{share} of vote" : "" : r.New ? "NEW" : r.Move is not { } m || m == 0 ? "—" : m > 0 ? $"▲ {m}" : $"▼ {-m}";
            IBrush ink = first ? LGoldInk : x.Final ? Brushes.White : r.New ? LGold : r.Move > 0 ? LUp : r.Move < 0 ? LDown : LSame;
            // The coaches' list ranks clubs, by results against the roster: a week's movement is what the results did. Once the
            // regular season is over the last edition is its last Monday's, however long ago that is.
            string since = x.AsOf != null ? "since last Monday" : "since the season's last Monday";
            string who = key == AwardsLadders.Coach ? "On results, the club is " : "";
            string moved = x.Final ? "" : r.New ? $"Not in the running {(x.AsOf != null ? "last Monday" : "on the season's last Monday")}. " : r.Move is not { } n ? ""
                : Cap($"{who}{(n == 0 ? "level" : $"{(n > 0 ? "up" : "down")} {Math.Abs(n)} {(Math.Abs(n) == 1 ? "place" : "places")}")} {since}. ");
            var player = r.PlayerId is { } id ? Session.AnyPlayer(id) : null;
            string tip = moved + (share.Length > 0 ? $"{share} of the vote. " : "") + (player != null ? "Open his card." : r.Team != null ? "Open the club." : "");
            // The record is the coach's own first number, so his club line leaves it out.
            string club = r.Team == null ? "" : key == AwardsLadders.Coach || r.Record.Length == 0 ? r.Team.FullName : $"{r.Team.FullName} · {r.Record}";
            return new LadderRung(r.Rank.ToString(CultureInfo.InvariantCulture), r.Name.ToUpperInvariant(), club, r.Mine ? key == AwardsLadders.Coach ? "YOUR CLUB" : "YOURS" : "", r.Line, r.Case, move, ink, tip.Trim(),
                new RelayCommand(() => { if (player != null) Shell.ShowPlayerCard(player); else if (r.Team != null) Shell.ShowTeam(r.Team); }),
                first ? LGold : LTile, r.Mine ? first ? Brushes.White : LGold : Brushes.Transparent, first ? LGoldInk : Brushes.White, first ? LGoldSub : LSub, first ? LGoldInk : LGold,
                first ? LGoldInk : LGold, first ? LGold : LGoldInk, first ? 72 : 44, Narrow ? first ? 132 : 104 : first ? 128 : 92, rankW, nameW, lineW, moveW);
        }).ToList();
        if (fresh) { EntranceDue = true; Stamp++; }
    }
}
