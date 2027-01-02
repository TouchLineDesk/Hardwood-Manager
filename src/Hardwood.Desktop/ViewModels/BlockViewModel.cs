using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Visual run V14: one of the front office's proposals on a building's card, with the Board page's own approval.</summary>
public sealed record BlockOffer(string Title, string Price, bool CanApprove, string Reason, IRelayCommand Approve)
{
    public IBrush Bg => CanApprove ? SquadHeaderModel.Gold : RecruitingViewModel.PillBg;
    public IBrush Fg => CanApprove ? RecruitingViewModel.GoldInk : RecruitingViewModel.Grey;
}

/// <summary>
/// Visual run V14 (`danny-campus-dec24`, slice 3): a pro club's block, the Board page's second view: one picture of the club as it stands (<see cref="BlockRead"/>), a card for the building picked with its level, its state and the front
/// office's proposals for it, game night on or off, and the banners. It decides nothing: approving goes through <see cref="GameSession.ApproveFacility"/>, as on the Board page.
/// </summary>
public sealed partial class BlockViewModel : PageViewModel
{
    private readonly Team? _visit;
    /// <param name="visit">Another club to look round, or null for your own.</param>
    public BlockViewModel(MainViewModel shell, Team? visit = null) : base(shell) { _visit = visit; }
    public override string Title => _visit == null ? MainViewModel.BlockPage : "Block visit";

    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    private static readonly IBrush Track = B("#1D222C"), Good = B("#7FDCA0"), Refused = B("#FF8A80");

    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private IReadOnlyList<ViewTab> _tabs = Array.Empty<ViewTab>();
    [ObservableProperty] private BlockRead? _read;
    [ObservableProperty] private bool _night;
    [ObservableProperty] private BlockSpot? _picked;
    [ObservableProperty] private IReadOnlyList<CampusPlace> _places = Array.Empty<CampusPlace>();
    [ObservableProperty] private IReadOnlyList<CampusNumber> _numbers = Array.Empty<CampusNumber>();
    [ObservableProperty] private IReadOnlyList<CampusCloth> _banners = Array.Empty<CampusCloth>();
    [ObservableProperty] private string _nextLine = "";
    [ObservableProperty] private string _reply = "";
    [ObservableProperty] private IBrush _replyBrush = Good;
    // The picked building's card.
    [ObservableProperty] private string _cardName = "";
    [ObservableProperty] private string _cardLevel = "";
    [ObservableProperty] private string _cardState = "";
    [ObservableProperty] private IBrush _cardStateBrush = RecruitingViewModel.Grey;
    [ObservableProperty] private string _cardText = "";
    [ObservableProperty] private string _cardNote = "";
    [ObservableProperty] private IReadOnlyList<IBrush> _pips = Array.Empty<IBrush>();
    [ObservableProperty] private IReadOnlyList<BlockOffer> _offers = Array.Empty<BlockOffer>();

    public string PageName => _visit == null ? MainViewModel.BlockPage : _visit.FullName;
    public bool Visiting => _visit != null;
    public bool Own => _visit == null;
    public bool HasCard => Picked != null && IsOpen;
    public bool HasReply => Reply.Length > 0;
    public bool HasNote => CardNote.Length > 0;
    public bool HasState => CardState.Length > 0;
    public bool HasBanners => Banners.Count > 0;
    public string NightLabel => Night ? "Show the day" : "Show game night";
    partial void OnReplyChanged(string value) => OnPropertyChanged(nameof(HasReply));
    partial void OnCardNoteChanged(string value) => OnPropertyChanged(nameof(HasNote));
    partial void OnCardStateChanged(string value) => OnPropertyChanged(nameof(HasState));
    partial void OnBannersChanged(IReadOnlyList<CampusCloth> value) => OnPropertyChanged(nameof(HasBanners));
    partial void OnNightChanged(bool value) => OnPropertyChanged(nameof(NightLabel));
    partial void OnPickedChanged(BlockSpot? value) { Reply = ""; Card(); }
    [RelayCommand] private void ToggleNight() => Night = !Night;
    [RelayCommand] private void CloseCard() => Picked = null;
    [RelayCommand] private void Back() => Shell.GoBack();

    public static string NameOf(BlockSpot s) => s switch { BlockSpot.Arena => "Arena", BlockSpot.Practice => "Practice facility", BlockSpot.Medical => "Medical center", _ => "New arena" };
    private static FacilityKind KindOf(BlockSpot s) => s switch { BlockSpot.Arena => FacilityKind.Arena, BlockSpot.Practice => FacilityKind.Practice, BlockSpot.Medical => FacilityKind.Medical, _ => FacilityKind.NewArena };

    /// <summary>The Board page's two views.</summary>
    public static IReadOnlyList<ViewTab> TabsFor(MainViewModel shell, bool block) => new[]
    {
        new ViewTab("Overview", !block, new RelayCommand(() => shell.Navigate("Board"))),
        new ViewTab(MainViewModel.BlockPage, block, new RelayCommand(() => shell.Navigate(MainViewModel.BlockPage))),
    };

    private DateOnly _day; private int _team;
    public override void Refresh()
    {
        var s = Session; var t = _visit ?? s.HumanTeam;
        IsOpen = _visit != null ? s.HasBlock(t) : s.HasFacilities && s.HasBlock(t); Tabs = TabsFor(Shell, true);
        if (!IsOpen) { Headline = "Only a pro coach has a block."; Read = null; Card(); return; }
        var r = s.BlockOf(t);
        // A new day opens on its own hour: game night when there is a game here.
        if (_day != s.Today || _team != t.Id) { Night = r.Tonight; if (_team != t.Id) Picked = null; Reply = ""; (_day, _team) = (s.Today, t.Id); }
        Read = r;
        string up = r.Moved > 0 ? $"First season up in {The(r.League)}." : r.Moved < 0 ? $"Down to {The(r.League)} last summer: some of the shops have closed." : "";
        string site = r.NewArena is { } n ? $"A new arena is going up across the street: {n.Seats:N0} seats, {Opens(n.SummersLeft)}." : "";
        Headline = string.Join(" ", new[] { up, site }.Where(x => x.Length > 0));
        Numbers = new CampusNumber[]
        {
            new($"{r.Record.W}-{r.Record.L}", "Record", "The league's regular season"),
            new($"{r.Seats:N0}", "Seats", r.ArenaName),
            new($"{r.Fill * 100:0}%", "Full, usual night", _visit == null ? "An ordinary home game now. The fan base and your results fill it." : "An ordinary home game, from the club's fan base."),
        };
        NextLine = r.Next is not { } g ? _visit == null ? s.MySeasonDone ? "No more home games this season." : "The next home game isn't set yet." : ""
            : _visit != null ? $"{(r.Tonight ? "You play here tonight" : $"You play here on {g.Date:MMM d}")}: about {Math.Min(r.Seats, FanCulture.Crowd(r.Seats, r.NextFill)):N0} expected."
            : $"{(r.Tonight ? "Tonight" : $"Next at home, {g.Date:MMM d}")}: {g.Opponent.FullName}, about {Math.Min(r.Seats, FanCulture.Crowd(r.Seats, r.NextFill)):N0} expected ({r.NextFill * 100:0}% full).";
        var cloth = B(t.PrimaryColor); var ink = B(Hardwood.Core.Graphics.ClubIdentity.Luma(t.PrimaryColor) > .55 ? "#15181E" : "#FFFFFF");
        Banners = r.Banners.Select(b => new CampusCloth(b.Count, b.What, b.Years, b.Best ? SquadHeaderModel.Gold : cloth, b.Best ? RecruitingViewModel.GoldInk : ink)).ToList();
        Card();
    }

    private static string The(string league) => league.StartsWith("The ", StringComparison.Ordinal) ? "the " + league[4..] : "the " + league;
    private static string Opens(int summers) => summers <= 1 ? "opening next summer" : $"opening in {summers} summers";

    private void Card()
    {
        var spots = Enum.GetValues<BlockSpot>().Where(p => p != BlockSpot.Site || _visit == null || Read?.NewArena != null);
        Places = spots.Select(p => new CampusPlace(NameOf(p), Picked == p, new RelayCommand(() => Picked = Picked == p ? null : p))).ToList();
        OnPropertyChanged(nameof(HasCard));
        if (Picked is not { } spot || Read is not { } r) return;
        var s = Session; var kind = KindOf(spot); bool mine = _visit == null; var f = r.Club.Money.Facilities;
        CardName = spot == BlockSpot.Arena ? r.ArenaName : NameOf(spot); Offers = Array.Empty<BlockOffer>(); CardNote = "";
        if (spot == BlockSpot.Site)
        {
            Pips = Array.Empty<IBrush>(); CardState = "";
            if (r.NewArena is { } n) { CardLevel = $"{n.Seats:N0} seats, {Opens(n.SummersLeft)}"; CardText = "It opens at level 5. The club moves across the street, and the old lot becomes a park."; }
            else { CardLevel = "Nothing going up"; CardText = (r.ArenasBuilt > 0 ? $"Seasons in the arena: {Math.Max(1, r.ArenaYears)}. The owner thinks of a new one after about {Franchise.ArenaLife}, or sooner for a small building or a rich club."
                : r.ArenaYears >= Franchise.ArenaLife ? "The owner is ready to think of a new one." : $"The owner thinks of a new one in about {Drawn.Plural(Franchise.ArenaLife - r.ArenaYears, "year")}, or sooner for a small building or a rich club."); }
        }
        else
        {
            int level = spot switch { BlockSpot.Arena => r.Arena, BlockSpot.Practice => r.Practice, _ => r.Medical };
            CardLevel = r.Known ? $"Level {level} of 5" : "Its level isn't known yet"; Pips = r.Known ? Enumerable.Range(0, 5).Select(i => i < level ? SquadHeaderModel.Gold : Track).ToList() : Array.Empty<IBrush>();
            var (state, tone) = r.Known ? BoardViewModel.FacilityState(f, kind) : ("", "#8B949E"); CardState = state; CardStateBrush = B(tone);
            CardText = (spot == BlockSpot.Arena ? $"{r.Seats:N0} seats. " : "") + (mine ? Franchise.ClubEffect(kind, f.Get(kind).Edge) : Franchise.Info(kind).Effect) + ".";
        }
        if (!mine) return;
        Offers = f.Proposals.Where(p => p.Kind == kind).Select(p =>
        {
            var (title, price) = BoardViewModel.ProposalWords(p); string? why = f.IsBuilding(p.Kind) ? "Building work is already under way." : p.Instalment > s.FacilityBudget ? s.FacilityBudget > 0 ? $"The owner has {Franchise.Money(s.FacilityBudget)} to spend above the reserve." : "The owner has nothing to spend above the reserve now." : null;
            return new BlockOffer(title, price, why == null, why ?? "", new RelayCommand(() => Approve(p, title), () => why == null));
        }).ToList();
        if (Offers.Count == 0 && r.WorkOn(kind) == null) CardNote = f.IsBuilding(kind) ? spot == BlockSpot.Site ? "The arena is being worked on. A new one can't start until that is done." : "A new arena is on its way, so nothing more goes into this one." : s.Delegated.Facilities ? "Your general manager decides on projects each summer." : "No proposal for it now. The front office brings new ones each summer.";
        else if (Offers.Count > 0) CardNote = "The owner pays. You can also turn it down on the Board page.";
    }

    private void Approve(FacilityProject p, string title)
    {
        // By the proposal itself: the list may have changed since the card was drawn.
        string? refused = Session.ApproveFacility(Session.MyFacilities.Proposals.IndexOf(p));
        Refresh(); ReplyBrush = refused == null ? Good : Refused; Reply = refused ?? $"Approved: {title}."; Shell.RefreshHeader();
    }
}
