using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 523: a game on a Final Four team's road ("beat Norfolk St" · "93-49").</summary>
public sealed record FourLeg(string Opponent, string Score, string Tip);

/// <summary>Run 523: a Final Four card in the team's colours.</summary>
public sealed record FourCard(string Kicker, string Name, string Record, IBrush Back, IBrush Ink, IReadOnlyList<FourLeg> Road,
                              string Semi, string Tag, double Fade, IBrush Ring, string Tip)
{
    public bool HasSemi => Semi.Length > 0;
    public bool HasTag => Tag.Length > 0;
}

/// <summary>Run 523: one half of the title-game board.</summary>
public sealed record TitleHalf(string Kicker, string Name, string Line, IBrush Back, IBrush Ink, string Tag)
{
    /// <summary>Before the title game is set: an empty half (never null, so the board's bindings always have a source).</summary>
    public static readonly TitleHalf Empty = new("", "", "", Brushes.Transparent, Brushes.White, "");
    public bool HasTag => Tag.Length > 0;
}

/// <summary>Run 523: a stage button along the board's foot (gold when on; a stage still to come is greyed and can't be pressed).</summary>
public sealed record StageTab(string Label, IBrush Bg, IBrush Fg, IRelayCommand Go, bool Open, string Tip);

/// <summary>Run 523: one bit of confetti (its column, width, colour and head start in the fall).</summary>
public sealed record ConfettiBit(double X, double W, IBrush Fill, double Delay);

/// <summary>
/// Run 523 (broadcast package item 6, `danny-broadcast-graphics-dec22`; Danny's canvas board "Final Four and the champion",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the last weekend of March Madness as an HSN board with three stages:
/// Final Four (four cards in the teams' colours with the road there), Title game (both halves, VS) and Champion (the champion's
/// colour, confetti, the score, the program's title count and the Most Outstanding Player). A stage opens once it has happened;
/// the board lands on the latest. Read from <see cref="FinalFourShow"/>.
/// </summary>
public sealed partial class FinalFourBoardModel : ObservableObject
{
    private readonly CollegeViewModel _page;
    public FinalFourBoardModel(CollegeViewModel page) => _page = page;

    public static readonly string[] Stages = { "Final Four", "Title game", "Champion" };

    [ObservableProperty] private bool _hasBoard;
    [ObservableProperty] private int _stage;
    [ObservableProperty] private IReadOnlyList<StageTab> _tabs = Array.Empty<StageTab>();
    [ObservableProperty] private string _kicker = "";
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private IReadOnlyList<FourCard> _four = Array.Empty<FourCard>();
    [ObservableProperty] private TitleHalf _left = TitleHalf.Empty;
    [ObservableProperty] private TitleHalf _right = TitleHalf.Empty;
    [ObservableProperty] private IBrush _champBack = Drawn.B("#13294B");
    [ObservableProperty] private string _champName = "";
    [ObservableProperty] private double _champSize = 170;
    [ObservableProperty] private string _champScore = "";
    [ObservableProperty] private string _champLine = "";
    [ObservableProperty] private string _champTag = "";
    [ObservableProperty] private IReadOnlyList<ConfettiBit> _confetti = Array.Empty<ConfettiBit>();
    /// <summary>Bumped when a stage is shown, so the view plays its entrance.</summary>
    [ObservableProperty] private int _stamp;
    /// <summary>Run 528: an entrance the viewer hasn't seen yet; the view plays it once the board is on screen.</summary>
    public bool EntranceDue { get; set; }

    public bool ShowFour => HasBoard && Stage == 0;
    public bool ShowTitle => HasBoard && Stage == 1;
    public bool ShowChamp => HasBoard && Stage == 2;
    public bool HasChampTag => ChampTag.Length > 0;
    partial void OnStageChanged(int value) => Notify();
    partial void OnHasBoardChanged(bool value) => Notify();
    partial void OnChampTagChanged(string value) => OnPropertyChanged(nameof(HasChampTag));
    private void Notify() { OnPropertyChanged(nameof(ShowFour)); OnPropertyChanged(nameof(ShowTitle)); OnPropertyChanged(nameof(ShowChamp)); }

    private FinalFourShow? _show;
    private CollegeSeason? _season;
    private int _latest = -1;

    private GameSession? Session => _page.Shell.Session;
    private int? MyId => Session is { Employed: true, InCollege: true } x ? x.HumanTeam.Id : null;

    /// <summary>Fills the board. A new season, or a stage newly reached, moves it to the latest stage; otherwise the stage the
    /// viewer picked stays.</summary>
    public void Refresh()
    {
        if (Session?.World.College is not { } c) { HasBoard = false; return; }
        var show = FinalFourShow.Build(c, MyId);
        _show = show;
        if (!show.HasFour) { HasBoard = false; _latest = -1; _season = null; return; }
        bool moved = !ReferenceEquals(_season, c.Season) || show.Latest != _latest;
        _season = c.Season;
        _latest = show.Latest;
        bool fresh = moved || Stage > show.Latest || !HasBoard;
        if (moved || Stage > show.Latest) Stage = show.Latest;
        HasBoard = true;
        // Run 523 review: the entrance plays when a stage is new to the viewer, not on every refresh of the page.
        Draw(c, fresh);
    }

    private void Go(int stage)
    {
        if (_show == null || stage > _show.Latest || stage == Stage || Session?.World.College is not { } c) return;
        Stage = stage;
        Draw(c, true);
    }

    private static readonly IBrush Gold = Drawn.B("#F2B632"), Off = Drawn.B("#141B2E"), GoldInk = Drawn.B("#141007"), Muted = Drawn.B("#5E6878"), Clear = Brushes.Transparent;

    private void Draw(CollegeWorld c, bool fresh)
    {
        var show = _show!;
        string School(int id) => c.Program(id)?.City ?? "?";
        string Upper(int id) => School(id).ToUpperInvariant();
        var R = MadnessBracket.Regions;
        Tabs = Stages.Select((label, i) => new StageTab(label, i == Stage ? Gold : Off, i == Stage ? GoldInk : i <= show.Latest ? Brushes.White : Muted,
            new RelayCommand(() => Go(i)), i <= show.Latest,
            i <= show.Latest ? $"Show the {label.ToLowerInvariant()} board." : i == 1 ? "Opens once both national semi-finals are played." : "Opens once the title game is played.")).ToList();

        switch (Stage)
        {
            case 0:
                Kicker = $"HSN · FINAL FOUR · {show.HostCity.ToUpperInvariant()}";
                Title = show.Four.Count(x => !x.Out) switch { 4 => "FOUR LEFT", 3 => "THREE LEFT", _ => "TWO LEFT" };
                Four = show.Four.Select(t =>
                {
                    var road = t.Road.Select(l => new FourLeg((l.Round == 0 ? "First Four: beat " : "beat ") + School(l.Opponent), l.Score,
                        $"{CollegeWorld.RoundName(l.Round)}: beat No. {l.OpponentSeed} {c.Program(l.Opponent)?.FullName}, {l.Score}")).ToList();
                    string tag = t.Mine ? "YOU" : t.Seed >= 10 ? "CINDERELLA" : "";
                    string tip = $"No. {t.Seed} {c.Program(t.Team)?.FullName}, {R[t.Region]} champions: {t.Wins}-{t.Losses} going into the Final Four."
                                 + (t.Semi.Length > 0 ? $" National semi-final: {t.Semi.ToLowerInvariant()}." : "");
                    return new FourCard($"{R[t.Region].ToUpperInvariant()} · NO. {t.Seed} SEED", Upper(t.Team), $"{t.Wins}-{t.Losses}",
                        Drawn.B(t.Back), Drawn.B(t.Ink), road, t.Semi, tag, t.Out ? 0.5 : 1, t.Mine ? Gold : Clear, tip);
                }).ToList();
                break;
            case 1:
                Kicker = $"HSN · NATIONAL CHAMPIONSHIP{(show.TitleDay.Length > 0 ? " · " + show.TitleDay : "")}";
                Title = "FOR IT ALL";
                TitleHalf Half(FinalFourShow.Side x) => new(
                    $"{(x.Region >= 0 ? R[x.Region].ToUpperInvariant() + " · " : "")}NO. {x.Seed}", Upper(x.Team), $"{x.Wins}-{x.Losses} · {x.Line}",
                    Drawn.B(x.Back), Drawn.B(x.Ink), x.Mine ? "YOU" : "");
                Left = show.Left is { } l ? Half(l) : TitleHalf.Empty;
                Right = show.Right is { } r ? Half(r) : TitleHalf.Empty;
                break;
            case 2:
                var k = show.Champion!;
                Kicker = "";
                Title = "";
                ChampBack = Drawn.B(k.Back);
                ChampName = Upper(k.Team);
                // The name fills the board at 170 px; a long one steps down so it stays on one line in 1184 px.
                ChampSize = ChampName.Length <= 9 ? 170 : ChampName.Length <= 12 ? 130 : ChampName.Length <= 16 ? 100 : 76;
                ChampScore = k.Score(School);
                ChampLine = string.Join(" · ", new[] { k.TitleLine, k.Outstanding.Length > 0 ? "Most Outstanding Player: " + k.Outstanding : "" }.Where(x => x.Length > 0));
                ChampTag = k.Mine ? "YOUR PROGRAM" : "";
                var colours = k.Confetti.Select(Drawn.B).ToList();
                Confetti = Enumerable.Range(0, 36).Select(i => new ConfettiBit(20 + (i * 353) % 1240, 6 + (i % 3) * 4, colours[i % colours.Count], (i % 9) * 0.35)).ToList();
                break;
        }
        if (fresh) { EntranceDue = true; Stamp++; }
    }
}
