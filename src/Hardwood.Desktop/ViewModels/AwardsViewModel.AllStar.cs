using System.Runtime.CompilerServices;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 533: one starter's card. Closed it is a "?"; open it carries the position, the shirt number as the hero, the
/// name (a double-barrelled one on two lines), the club and his season line. The newest cards are ringed in gold.</summary>
public sealed partial class StarCard : ObservableObject
{
    public string Pos { get; init; } = "";
    public string Number { get; init; } = "";
    public string First { get; init; } = "";
    public string Last { get; init; } = "";
    public string LastMore { get; init; } = "";
    public bool HasMore => LastMore.Length > 0;
    public string Club { get; init; } = "";
    public string Line { get; init; } = "";
    public string LineMore { get; init; } = "";
    public bool Captain { get; init; }
    public bool Mine { get; init; }
    /// <summary>H754 (run 536): picked, but hurt on the day.</summary>
    public bool Hurt { get; init; }
    public string Tip { get; init; } = "";
    public IBrush Accent { get; init; } = Brushes.White;
    public IBrush OpenBg { get; init; } = Brushes.Gray;
    public IRelayCommand Go { get; init; } = new RelayCommand(() => { });

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Closed), nameof(Bg), nameof(TipNow))] private bool _open;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Ring))] private bool _newest;
    public bool Closed => !Open;
    public string TipNow => Open ? Tip : "Not revealed yet.";
    public IBrush Bg => Open ? OpenBg : Shut;
    public IBrush Ring => Newest ? AwardsViewModel.Gold : Brushes.Transparent;
    private static readonly IBrush Shut = Drawn.B("#141A26");
}

/// <summary>
/// Run 533 (broadcast package item 6, Danny's canvas board "All-Star starters",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the season in progress opens on the HSN reveal of the ten All-Star
/// starters, card by card, East and West in turn, the captains last. The full teams and the vote tables wait under it until all
/// ten are out. In the week after the game it opens closed (again after a load: what you have seen isn't saved); later in the
/// season it opens on all ten. In between it stays as you left it.
/// Read from <see cref="AllStarShow"/>.
/// </summary>
public sealed partial class AwardsViewModel
{
    /// <summary>Seasons whose ten starters have been seen in this sitting (not saved).</summary>
    private static readonly ConditionalWeakTable<GameSession, HashSet<int>> StarsSeen = new();

    [ObservableProperty] private bool _hasStars;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowTableButton), nameof(HonoursShown))] private bool _starsHold;
    [ObservableProperty] private string _starKicker = "";
    [ObservableProperty] private IReadOnlyList<StarCard> _starEast = Array.Empty<StarCard>();
    [ObservableProperty] private IReadOnlyList<StarCard> _starWest = Array.Empty<StarCard>();
    [ObservableProperty] private string _starNextText = "";
    [ObservableProperty] private bool _starsLeft;
    [ObservableProperty] private bool _canStarRestart;
    [ObservableProperty] private string _starResult = "";
    /// <summary>Bumped when cards turn over, so the view flips the newest.</summary>
    [ObservableProperty] private int _starBeat;
    /// <summary>The cards the last beat turned over, in order.</summary>
    public IReadOnlyList<StarCard> StarsTurned { get; private set; } = Array.Empty<StarCard>();
    /// <summary>The honours under the boards wait for whichever reveal is on.</summary>
    public bool HonoursShown => !NightHolds && !StarsHold;

    private AllStarShow? _stars;
    private List<StarCard> _starOrder = new();
    private int _starsOut;
    private GameSession? _starsOf;
    private int _starsYear;

    /// <summary>Rebuilds the board for the season on show; a refresh keeps the cards already out.</summary>
    private void BuildStars()
    {
        bool inProgress = !IsCollege && Season?.EndsWith("(in progress)") == true;
        _stars = inProgress ? AllStarShow.Build(Session) : null;
        HasStars = _stars != null;
        if (_stars is not { } show) { StarsHold = false; return; }
        bool seen = StarsSeen.GetOrCreateValue(Session).Contains(show.Year);
        if (!seen && !AllStarShow.Fresh(Session)) _starsOut = show.Order.Count;   // old news: a reveal left half-way doesn't hide the teams for good
        else if (_starsOf != Session || _starsYear != show.Year) _starsOut = seen ? show.Order.Count : 0;
        (_starsOf, _starsYear) = (Session, show.Year);
        StarKicker = $"HSN · {Hardwood.Core.Names.Brand.TopShort} ALL-STAR {show.Year}";
        var cards = show.Order.ToDictionary(x => x, x => Star(x, show.East.Contains(x)));
        StarEast = show.East.Select(x => cards[x]).ToList();
        StarWest = show.West.Select(x => cards[x]).ToList();
        _starOrder = show.Order.Select(x => cards[x]).ToList();
        ShowStars(_starsOut);
    }

    private static readonly IBrush EastInk = Drawn.B("#6EA8FF"), WestInk = Drawn.B("#FF8A8A"), EastBg = Drawn.B("#13233F"), WestBg = Drawn.B("#2A1420");

    private StarCard Star(AllStarShow.Starter x, bool east)
    {
        string last = x.Player.LastName.ToUpperInvariant();
        int cut = last.Length > 11 ? last.IndexOfAny(new[] { '-', ' ' }) : -1;
        string club = x.Club == null ? "" : Session.League.Teams.Count(t => t.City == x.Club.City) > 1 ? x.Club.Name : x.Club.City;
        string conf = east ? "East" : "West";
        return new StarCard
        {
            Pos = x.Pos switch { "G" => "GUARD", "C" => "CENTER", _ => "FORWARD" }, Number = x.Number?.ToString() ?? "–", First = x.Player.FirstName,
            Last = cut > 0 ? last[..(cut + 1)].TrimEnd() : last, LastMore = cut > 0 ? last[(cut + 1)..] : "",
            Club = club, Line = x.Lines.Count > 0 ? x.Lines[0] : "", LineMore = x.Lines.Count > 1 ? x.Lines[1] : "",
            Captain = x.Captain, Mine = x.Mine, Hurt = x.Out,
            Tip = $"{x.Player.Name}{(x.Club != null ? $", {x.Club.FullName}" : "")}{(x.Lines.Count > 0 ? $": {string.Join(", ", x.Lines)} a game this season" : "")}."
                + (x.Captain ? $" Captain: the {conf}'s top-ranked fit starter when the teams were picked." : "") + (x.Mine ? " He plays for you." : "")
                + (x.Out ? $" Picked, but out injured on the day{(x.StandIn is { } sub ? $": {sub.Name} started in his place" : "")}." : ""),
            Accent = east ? EastInk : WestInk, OpenBg = east ? EastBg : WestBg,
            Go = new RelayCommand(() => Shell.ShowPlayerCard(x.Player)),
        };
    }

    private void ShowStars(int n, int from = -1)
    {
        if (_stars is not { } show) return;
        _starsOut = Math.Clamp(n, 0, _starOrder.Count);
        for (int i = 0; i < _starOrder.Count; i++)
        {
            _starOrder[i].Open = i < _starsOut;
            _starOrder[i].Newest = _starsOut < _starOrder.Count ? i == _starsOut - 1 : from >= 0 && i == _starsOut - 1;
        }
        bool all = _starsOut == _starOrder.Count;
        if (all) StarsSeen.GetOrCreateValue(Session).Add(show.Year);
        StarsHold = !StarsSeen.GetOrCreateValue(Session).Contains(show.Year);
        if (StarsHold && ShowTable) View = "Cards";
        StarsLeft = !all;
        CanStarRestart = _starsOut > 0;
        StarNextText = all ? "" : show.Order[_starsOut].Captain ? "Reveal the captain" : _starsOut == 0 ? "First starter" : "Next starter";
        StarResult = all ? show.Score + (show.Mvp.Length > 0 ? $" · GAME MVP: {show.Mvp.ToUpperInvariant()}" : "") : $"{_starsOut} OF {_starOrder.Count} REVEALED";
        if (from < 0 || _starsOut <= from) return;
        StarsTurned = _starOrder.GetRange(from, _starsOut - from);
        StarBeat++;
    }

    [RelayCommand] private void StarNext() { if (StarsLeft) ShowStars(_starsOut + 1, _starsOut); }
    [RelayCommand] private void StarAll() { if (StarsLeft) ShowStars(_starOrder.Count, _starsOut); }
    [RelayCommand] private void StarRestart() => ShowStars(0);
    /// <summary>The All-Star message's link: this season's page, on its board.</summary>
    public void OpenStars()
    {
        HallShown = false;
        if (Seasons.FirstOrDefault(x => x.EndsWith("(in progress)")) is { } live) Season = live;
        View = "Cards";
    }
}
