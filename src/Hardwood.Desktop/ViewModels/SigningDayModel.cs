using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 535: a line of the board's class rankings. It opens the program.</summary>
public sealed record SigningRank(string Rank, string School, string Signed, string Move, IBrush MoveInk, IBrush Bg, IBrush Ink, bool Fresh, string Tip, IRelayCommand Go);
/// <summary>Run 535: an announcement already made, in the list under the board. It puts the man back on the card.</summary>
public sealed record SigningRow(string Rank, string Name, string School, IBrush Chip, IBrush Ink, IBrush Ring, string Tip, IRelayCommand Go);

/// <summary>
/// Run 535 (broadcast package item 6, `danny-broadcast-graphics-dec22`; Danny's canvas board "National Signing Day",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the April signing day on an HSN board, a commitment at a time, the best
/// prospect last, the class rankings moving beside him. In the week after signing day it opens before the first announcement
/// (again after a load: what you have seen isn't saved); later it opens with all of them out. Read from <see cref="SigningDayShow"/>.
/// </summary>
public sealed partial class SigningDayModel : ObservableObject
{
    private readonly CollegeViewModel _page;
    public SigningDayModel(CollegeViewModel page) => _page = page;
    private GameSession Session => _page.Shell.Session!;

    [ObservableProperty] private bool _hasBoard;
    [ObservableProperty] private string _kicker = "";
    /// <summary>A man is on the card (else the opening card is).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Opening))] private bool _hasMan;
    public bool Opening => !HasMan;
    [ObservableProperty] private string _openTitle = "";
    [ObservableProperty] private string _openText = "";
    [ObservableProperty] private bool _flip;
    [ObservableProperty] private string _flipText = "";
    [ObservableProperty] private string _when = "";
    [ObservableProperty] private IReadOnlyList<IBrush> _stars = Array.Empty<IBrush>();
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _bio = "";
    [ObservableProperty] private string _others = "";
    [ObservableProperty] private string _yours = "";
    [ObservableProperty] private string _signsWith = "SIGNS WITH";
    [ObservableProperty] private string _school = "";
    [ObservableProperty] private Team? _team;
    [ObservableProperty] private IBrush _back = Brushes.Transparent;
    [ObservableProperty] private IReadOnlyList<SigningRank> _ranks = Array.Empty<SigningRank>();
    [ObservableProperty] private string _count = "";
    [ObservableProperty] private string _nextText = "";
    [ObservableProperty] private bool _more;
    [ObservableProperty] private bool _canRestart;
    [ObservableProperty] private IReadOnlyList<SigningRow> _rows = Array.Empty<SigningRow>();
    [ObservableProperty] private bool _hasRows;
    [ObservableProperty] private string _foot = "";
    /// <summary>Bumped when a man is new to the card, so the view plays his entrance.</summary>
    [ObservableProperty] private int _stamp;
    /// <summary>An entrance the viewer hasn't seen yet (the page is filled before its view exists).</summary>
    public bool EntranceDue { get; set; }

    private SigningDayShow? _show;
    private CollegeWorld? _of;
    private int _class, _shown, _from, _at;
    private int? _mine;

    /// <summary>Announcements made so far, and the one on the card (-1: the opening card).</summary>
    public int Shown => _shown;
    public int At => _at;

    public void Refresh()
    {
        var c = Session.World.College;
        _show = c == null ? null : SigningDayShow.Build(c, Session is { Employed: true, InCollege: true } ? Session.HumanTeam.Id : null);
        if (_show is not { } show) { HasBoard = false; _of = null; Ranks = Array.Empty<SigningRank>(); Rows = Array.Empty<SigningRow>(); HasRows = false; return; }
        if (_of != c || _class != show.ClassOf || _mine != show.Mine)   // another program (or none): other cards, so from the start
        {
            (_of, _class, _mine) = (c, show.ClassOf, show.Mine);
            bool old = Session.Today > show.Day.AddDays(SigningDayShow.FreshDays);
            _shown = _from = old ? show.Cards.Count : 0;
            _at = _shown - 1;
            EntranceDue = true;
        }
        _shown = Math.Min(_shown, show.Cards.Count);
        _from = Math.Min(_from, _shown);
        _at = Math.Min(_at, _shown - 1);
        HasBoard = true;
        Draw();
    }

    [RelayCommand] private void Next() => Announce(_shown + 1);
    [RelayCommand] private void All() { if (_show != null) Announce(_show.Cards.Count); }
    [RelayCommand] private void Restart() { if (_shown == 0) return; _shown = _from = 0; _at = -1; EntranceDue = false; Draw(); }
    [RelayCommand] private void OpenMan() { if (_show is { } s && _at >= 0) _page.Shell.ShowPlayerCard(s.Cards[_at].Player); }

    private void Announce(int n)
    {
        if (_show is not { } s || _shown >= s.Cards.Count) return;
        _from = _shown;
        _shown = Math.Min(n, s.Cards.Count);
        _at = _shown - 1;
        Draw();
        Enter();
    }

    private void Look(int at)
    {
        if (at == _at || at >= _shown) return;
        _at = at;
        _from = _shown;   // looking back announces nothing: the rankings rest
        Draw();
        Enter();
    }

    private void Enter() { EntranceDue = true; Stamp++; }

    private static readonly IBrush Gold = Drawn.B("#F2B632"), Star = Drawn.B("#F2C94C"), NoStar = Drawn.B("#2A3243"), Up = Drawn.B("#34D399"), Down = Drawn.B("#FF7B72"),
        MineBg = Drawn.B("#2A2210"), RowBg = Drawn.B("#1A2030"), Soft = Drawn.B("#D5DBE6"), White = Drawn.B("#FFFFFF");

    private static string Position(Player p) => p.PrimaryPosition switch
    {
        Hardwood.Core.Model.Position.PG => "Point guard", Hardwood.Core.Model.Position.SG => "Shooting guard", Hardwood.Core.Model.Position.SF => "Small forward",
        Hardwood.Core.Model.Position.PF => "Power forward", _ => "Center",
    };

    private static string Day(DateOnly d) => d.ToString("MMM d", CultureInfo.InvariantCulture);

    private void Draw()
    {
        var s = _show!;
        var c = _of!;
        int total = s.Cards.Count;
        Kicker = $"HSN · NATIONAL SIGNING DAY · {s.Day.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture).ToUpperInvariant()}";
        HasMan = _at >= 0;
        OpenTitle = $"THE CLASS OF {s.ClassOf} SIGNS";
        OpenText = $"{Drawn.Plural(s.SigningToday, "senior")} sign today. {s.SignedEarly.ToString("N0", CultureInfo.InvariantCulture)} signed in November, {s.FiveStarsEarly} of the {CollegeWorld.FiveStars} five-stars among them."
            + $"\n\n{Drawn.Plural(total, "announcement")} to come, the best prospect last.";
        if (HasMan)
        {
            var x = s.Cards[_at];
            var (p, r) = (x.Player, x.Recruit);
            Flip = x.FlippedFrom != null;
            FlipText = x.FlippedFrom is { } was ? $"FLIP ALERT · WAS COMMITTED TO {was.City.ToUpperInvariant()}" : "";
            When = x.Decided ? "DECIDED ON THE DAY" : $"{(Flip ? "FLIPPED" : "COMMITTED")} {Day(x.CommittedOn).ToUpperInvariant()} · NOW HE SIGNS";
            Stars = Enumerable.Range(1, 5).Select(k => k <= r.Stars ? Star : NoStar).ToList();
            Name = p.Name.ToUpperInvariant();
            Bio = $"{Position(p)} · {PlayerRow.FormatHeight(p.HeightCm)} · {r.HighSchool}, {CollegeWorld.StateName(r.State)} · No. {r.Rank} nationally";
            Others = x.Others.Count > 0 ? $"Also considered: {string.Join(", ", x.Others.Select(o => o.City))}" : "";
            Yours = x.Lost ? $"He had your offer. His interest in you was {r.Interest:0} of 100." : "";
            // Only a coach who offered him signs him: one hired after signing day finds his predecessor's class.
            SignsWith = x.Mine && r.Offered && r.CourtedBy == x.To.Id ? "SIGNS WITH YOU" : "SIGNS WITH";
            School = x.To.City.ToUpperInvariant();
            Team = x.To;
            Back = Drawn.B(FinalFourShow.Colours(x.To).Back);
        }
        else { Flip = false; Team = null; }

        Ranks = s.Rankings(_shown, _from).Select(l =>
        {
            var t = c.Program(l.Team)!;
            string move = l.Move switch { null => "NEW", > 0 => $"▲{l.Move}", < 0 => $"▼{-l.Move}", _ => "" };
            return new SigningRank(l.Rank.ToString(CultureInfo.InvariantCulture), t.City + (l.Mine ? " (you)" : ""), $"{l.Haul.Signed} signed", move,
                l.Move < 0 ? Down : Up, l.Mine ? MineBg : RowBg, l.Mine ? Gold : White, l.Fresh,
                $"{t.FullName}: {l.Haul.Points} points from {Drawn.Plural(l.Haul.Signed, "signing")}. Open the program.", new RelayCommand(() => _page.Shell.ShowTeam(t)));
        }).ToList();
        Count = $"{_shown} of {total} announced";
        NextText = _shown == 0 ? "First commitment" : _shown == total - 1 ? "Last commitment" : "Next commitment";
        More = _shown < total;
        CanRestart = _shown > 0;
        Rows = Enumerable.Range(0, _shown).Reverse().Select(i =>
        {
            var x = s.Cards[i];
            return new SigningRow($"No. {x.Recruit.Rank}", x.Player.Name, x.To.City + (x.Mine ? " (you)" : ""), Drawn.B(x.To.PrimaryColor), x.Mine ? Gold : Soft, i == _at ? Gold : Brushes.Transparent,
                $"{x.Player.Name}, {CollegeWorld.StarText(x.Recruit.Stars)}, signs with {x.To.FullName}. Put him on the card.", new RelayCommand(() => Look(i)));
        }).ToList();
        HasRows = _shown > 0;
        Foot = "Class points: 100 for a 5-star, 40 for a 4-star, 15 for a 3-star, 5 for a 2-star. The rankings count everyone who has signed except the announcements still to come.";
    }
}
