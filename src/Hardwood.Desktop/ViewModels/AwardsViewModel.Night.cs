using System.Runtime.CompilerServices;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One finalist's card on the awards-night board: the club's flat primary colour, its crest medallion, the name,
/// the season line and (once the winner is out) the share of the vote.</summary>
public sealed class NightFinalist
{
    public Player? Player { get; init; }
    public Team? Club { get; init; }
    public string Name { get; init; } = "";
    public string ClubName { get; init; } = "";
    public string Line { get; init; } = "";
    public string Share { get; init; } = "";
    public bool Winner { get; init; }
    public bool Revealed { get; init; }
    public bool Mine { get; init; }
    public IBrush Fill { get; init; } = Brushes.Gray;
    public IBrush Ink { get; init; } = Brushes.White;
    /// <summary>Gold edge on the winner once he's named; none before.</summary>
    public IBrush Edge => Revealed && Winner ? AwardsViewModel.Gold : Brushes.Transparent;
    public double Dim => Revealed && !Winner ? 0.55 : 1.0;
    public string Kicker => Revealed ? (Winner ? "WINNER" : Share + " OF THE VOTE") : "FINALIST";
    public bool ShowShare => Revealed && Winner;
}

/// <summary>
/// Broadcast-graphics package item (2), second half (run 511, notebook note <c>danny-broadcast-graphics-dec22</c>): the
/// people-free awards studio. The season's top award (the MVP; college: National Player of the Year) is revealed as an HSN
/// board in three beats: the title card, the three finalists, then the winner with his acceptance line on a desk plate and
/// gold confetti. It reads the vote already cast (<see cref="AwardsEngine"/>, <see cref="Hardwood.Core.College.CollegeAwards"/>)
/// and <see cref="AwardsNight.Speech"/>'s line; nothing is re-voted or invented for display.
/// </summary>
public sealed partial class AwardsViewModel
{
    public static readonly IBrush Gold = new SolidColorBrush(Color.Parse("#F2B632"));
    public const int NightTitleStep = 0, NightFinalistsStep = 1, NightWinnerStep = 2;

    /// <summary>Seasons whose winner has been revealed in this career (per session, not saved): they open on the winner.</summary>
    private static readonly ConditionalWeakTable<GameSession, HashSet<string>> Revealed = new();

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanNightNext), nameof(CanNightBack))] private bool _hasNight;
    /// <summary>The rest of the season's honours wait under the board until its winner has been named once, so the
    /// trophy cards and the vote don't give the reveal away.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowTableButton), nameof(HonoursShown))] private bool _nightHolds;
    /// <summary>The vote tables would name the winner, so their switch waits with the cards (review, run 511).</summary>
    public bool ShowTableButton => HasSeason && HonoursShown;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NightOnTitle), nameof(NightOnFinalists), nameof(NightOnWinner), nameof(NightNextText), nameof(CanNightNext), nameof(CanNightBack))]
    private int _nightStep;
    /// <summary>Bumped only when a new beat lands (a step or a season), so the view plays its snap-in once per beat.</summary>
    [ObservableProperty] private int _nightBeat;
    [ObservableProperty] private string _nightKicker = "";
    [ObservableProperty] private string _nightAward = "";
    [ObservableProperty] private string _nightPlate = "";
    [ObservableProperty] private string _nightLine = "";
    [ObservableProperty] private List<NightFinalist> _finalists = new();
    [ObservableProperty] private NightFinalist? _nightWinner;
    [ObservableProperty] private List<NightFinalist> _runnersUp = new();

    public bool NightOnTitle => NightStep == NightTitleStep;
    public bool NightOnFinalists => NightStep == NightFinalistsStep;
    public bool NightOnWinner => NightStep == NightWinnerStep;
    public string NightNextText => NightStep == NightTitleStep ? "Meet the finalists" : "Reveal the winner";
    public bool CanNightNext => HasNight && NightStep < NightWinnerStep;
    public bool CanNightBack => HasNight && NightStep > NightTitleStep;

    private string? _nightFor;
    private List<VoteRow> _top = new();
    private string _award = "";

    [RelayCommand] private void NightNext() { if (CanNightNext) GoNight(NightStep + 1); }
    [RelayCommand] private void NightBack() { if (CanNightBack) GoNight(NightStep - 1); }
    [RelayCommand] private void NightRevealAll() { if (HasNight && NightStep != NightWinnerStep) GoNight(NightWinnerStep); }

    /// <summary>Rebuilds the board from <see cref="Mvp"/> after a season is shown. A finished season with a vote gets the
    /// show; the season in progress (All-Star weekend) and a season with no vote don't. The newest season opens on the title
    /// card until its winner has been revealed once; older or revealed seasons open on the winner.</summary>
    private void BuildNight()
    {
        bool inProgress = Season?.EndsWith("(in progress)") == true;
        _top = Mvp.Take(3).ToList();
        HasNight = Season != null && !inProgress && _top.Count > 0;
        if (!HasNight)
        {
            // A refresh clears the season list, so the season goes null for a moment: that keeps the beat. Only a real
            // season without a show forgets it.
            if (Season != null) _nightFor = null;
            NightHolds = false;
            Finalists = new(); NightWinner = null; RunnersUp = new(); NightPlate = NightLine = "";
            return;
        }
        _award = IsCollege ? "National Player of the Year" : "Most Valuable Player";
        string key = (IsCollege ? "c:" : "p:") + Season;
        if (key == _nightFor) { Fill(NightStep, bump: false); return; }   // a refresh of the same season keeps the beat
        _nightFor = key;
        var seen = Revealed.GetOrCreateValue(Session);
        // H698 (run 516): the reveal is kept per session, so after a reload the season's honours hid again months later.
        // Once the summer the votes came in is over, the season opens on the winner.
        int step = Season == Seasons.FirstOrDefault() && !seen.Contains(key) && StillAwardsSummer(Season!) ? NightTitleStep : NightWinnerStep;
        Fill(step, bump: true);
    }

    private void GoNight(int step) => Fill(step, bump: true);

    /// <summary>H698 (run 516): whether today is still the summer that season's awards were given in ("2026-27" → before
    /// Aug 1 2027). An unreadable season label counts as fresh.</summary>
    public bool StillAwardsSummer(string season) => !(season.Length >= 4 && int.TryParse(season[..4], out int y))
        || (TodayForTests ?? Session.Today) < new DateOnly(y + 1, 8, 1);

    /// <summary>Tests only: the day the summer check reads (a fresh world's seeded awards are last season's).</summary>
    public static DateOnly? TodayForTests;

    private void Fill(int step, bool bump)
    {
        if (step == NightWinnerStep && _nightFor != null) Revealed.GetOrCreateValue(Session).Add(_nightFor);
        bool revealed = step == NightWinnerStep;
        var winner = _top[0];
        // The finalists stand in name order until the winner is named, so the order gives nothing away.
        var cards = _top.OrderBy(v => v.Name, StringComparer.Ordinal).Select(v => Finalist(v, v == winner, revealed)).ToList();
        string season = Season!.Length >= 7 ? Season[..7] : Season;
        NightKicker = $"HSN AWARDS NIGHT · {season}";
        NightAward = _award.ToUpperInvariant();
        string names = cards.Count switch
        {
            1 => cards[0].Name,
            2 => $"{cards[0].Name} and {cards[1].Name}",
            _ => $"{cards[0].Name}, {cards[1].Name} and {cards[2].Name}",
        };
        switch (step)
        {
            case NightTitleStep:
                NightPlate = "HSN DESK · AWARDS NIGHT";
                NightLine = cards.Count == 1 ? $"One name on the ballot this year. The {season} {_award}, live from the HSN studio."
                    : $"{cards.Count} finalists, one trophy. The {season} {_award}, live from the HSN studio.";
                break;
            case NightFinalistsStep:
                NightPlate = $"THE FINALISTS · {NightAward}";
                NightLine = $"{names}. The ballots are counted.";
                break;
            default:
                NightPlate = $"{NightAward} · {winner.Name.ToUpperInvariant()}";
                NightLine = Speech(winner);
                break;
        }
        Finalists = cards;
        NightWinner = cards.First(c => c.Winner);
        RunnersUp = _top.Skip(1).Select(v => Finalist(v, false, true)).ToList();
        NightStep = step;
        NightHolds = _nightFor != null && !Revealed.GetOrCreateValue(Session).Contains(_nightFor);
        if (NightHolds && ShowTable) View = "Cards";   // a held season opens on the show, not the tables
        if (bump) NightBeat++;
    }

    private NightFinalist Finalist(VoteRow v, bool winner, bool revealed)
    {
        var club = v.Club;
        var fill = club != null && Color.TryParse(club.PrimaryColor, out var c) ? c : Color.Parse("#1A1F2A");
        double luma = (0.2126 * fill.R + 0.7152 * fill.G + 0.0722 * fill.B) / 255.0;
        return new NightFinalist
        {
            Player = v.Player, Club = club, Name = v.Name, ClubName = club?.FullName ?? v.Team, Line = v.StatLine, Share = v.Share,
            Winner = winner, Revealed = revealed, Mine = club != null && club == Session.HumanTeam && Session.Employed,
            Fill = new SolidColorBrush(fill), Ink = luma > 0.55 ? new SolidColorBrush(Color.Parse("#101318")) : Brushes.White,
        };
    }

    /// <summary>The winner's acceptance line, as the season's awards message gives it (<see cref="AwardsNight.Speech"/>):
    /// no ring line for a champion or a man with no club.</summary>
    private string Speech(VoteRow w)
    {
        var s = Session;
        int year = int.TryParse(Season![..4], out var y) ? y : s.League.Season;
        bool champ;
        string? city;
        if (IsCollege)
        {
            var cw = s.World.College!;
            champ = w.Club != null && cw.History.FirstOrDefault(h => h.Year == year)?.ChampionId == w.Club.Id;
            city = w.Club?.Name;
            return AwardsNight.Speech(w.Name, "Player of the Year", year, city, champ || AwardsNight.CollegeRing(cw, w.Club?.Id, year));
        }
        var summary = s.League.History.FirstOrDefault(h => h.Season == year);
        champ = w.Club != null && summary?.ChampionTeamId == w.Club.Id;
        city = w.Club?.City;
        // The club he played for that season (as the awards message had it), never where he is today (review, run 511).
        return AwardsNight.Speech(w.Name, "MVP", year, city, champ || AwardsNight.HasRing(s.League, w.Player?.Id) || w.Club == null);
    }
}
