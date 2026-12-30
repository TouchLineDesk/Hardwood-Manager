using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>The lines drawn on the floor: college (a 22' 1¾" arc), NBA or FIBA.</summary>
public enum CourtMarkings { College, Nba, Fiba }

/// <summary>
/// M1 of the 2D match engine (run 148, `claude/match-engine-2d-design.md`): the live game plays out in real time on a
/// full-screen court. The engine is stepped one possession ahead; that possession's plays are choreographed and played
/// over their real game-clock time (1×, 2×, 4×, 8× or Key moments). The score bar, the commentary bar and the drawers
/// follow what's on screen. Presentation only: the engine decides every result, and its random stream is never touched.
/// </summary>
public sealed partial class LiveGameViewModel
{
    private Choreography? _script;
    private double _scriptT;
    private bool _scriptEndsPeriod;
    private int _possIndex;
    private Dictionary<Player, Spot>? _spots;
    /// <summary>Run 290 (B1): how everyone was running as the last possession ended, so the next one carries on.</summary>
    private Dictionary<Player, (double X, double Y)>? _velocities;
    /// <summary>K25: the result call and its context, for the play-by-play log once the last possession has played out.</summary>
    private List<string> _finalCalls = new();
    private PossessionStart _nextStart = PossessionStart.PeriodStart;
    /// <summary>Run 414 (D91 C part 2): where the ball was as the last possession on screen ended (null: none played yet).</summary>
    private Spot? _deadAt;
    private double _deadZ;   // run 559
    private bool _afterSteal;   // run 379: the last trip ended on a steal
    private readonly Stopwatch _sw = new();
    private TimeSpan _lastFrame;

    /// <summary>Playback speeds: 1×, 2×, 4×, 8×, then Key moments (makes, blocks, steals and late, close possessions at
    /// 2×; the rest at 16×).</summary>
    public static readonly double[] Speeds = { 1, 2, 4, 8 };
    public const int KeySpeed = 4;
    public const double KeyWatch = 2, KeySkip = 16;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Speed1), nameof(Speed2), nameof(Speed4), nameof(Speed8), nameof(SpeedKey))]
    private int _speedIndex;
    public bool Speed1 => SpeedIndex == 0;
    public bool Speed2 => SpeedIndex == 1;
    public bool Speed4 => SpeedIndex == 2;
    public bool Speed8 => SpeedIndex == 3;
    public bool SpeedKey => SpeedIndex == KeySpeed;
    partial void OnSpeedIndexChanged(int value) { SpeedLabel = value == KeySpeed ? "Key moments" : $"{Speeds[value]:0}×"; UpdateBed(); }

    /// <summary>The moment on screen: ten players, the ball, the clock, the score and the commentary.</summary>
    [ObservableProperty] private ChoreoFrame? _matchFrame;
    [ObservableProperty] private string _commentary = "";
    [ObservableProperty] private bool _commentaryBig;
    [ObservableProperty] private int _barAwayScore;
    [ObservableProperty] private int _barHomeScore;
    [ObservableProperty] private string _barClock = "";
    /// <summary>The period on the score bar: the possession on screen's (review, run 148: it read the last break's name
    /// through the next period's first possession).</summary>
    [ObservableProperty] private string _barPeriod = "";
    /// <summary>The shirt numbers on the discs (the game keeps none, so they're made up once per game).</summary>
    public IReadOnlyDictionary<Player, int> Numbers { get; private set; } = new Dictionary<Player, int>();
    /// <summary>Run 541: your players' energy as the possession on screen began, for their rims on the court. The engine is a
    /// possession ahead, so this is read before it steps: the same moment the panel's bars show.</summary>
    [ObservableProperty] private IReadOnlyDictionary<Player, double>? _courtEnergy;
    private void ReadEnergy() => CourtEnergy = (Watching ? HomeTeam.Roster.Concat(AwayTeam.Roster).Distinct() : Us.Roster).ToDictionary(p => p, _live.EnergyOf);
    /// <summary>How the floor is dressed: the home side's colours and names, or the event's floor (every game, M1).</summary>
    public Hardwood.Core.College.ArenaDress FloorDress { get; private set; } = null!;
    public CourtMarkings Markings { get; private set; }
    /// <summary>H604 (run 456): the home side wears a dark kit, so its discs never look like the away side's white. A light
    /// primary (the Spurs' silver) wears its secondary when that is dark, else the primary darkened.</summary>
    public Avalonia.Media.Color HomeKit => HomeKits(HomeTeam.PrimaryColor, HomeTeam.SecondaryColor).Kit;
    public Avalonia.Media.Color HomeKitTrim => HomeKits(HomeTeam.PrimaryColor, HomeTeam.SecondaryColor).Trim;
    public static (Avalonia.Media.Color Kit, Avalonia.Media.Color Trim) HomeKits(string primary, string secondary)
    {
        var p = Avalonia.Media.Color.Parse(primary); var s = Avalonia.Media.Color.Parse(secondary);
        static double L(Avalonia.Media.Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255;
        if (L(p) < HomeKitLight) return (p, s);
        return L(s) < HomeKitDark ? (s, p) : (Darken(p), p);
    }
    /// <summary>H604: a home primary this light (or lighter) would read as the away side's white.</summary>
    public const double HomeKitLight = 0.6, HomeKitDark = 0.45;
    /// <summary>The away side wears white with its colour as trim (or its own colour if it's light), like the reference.</summary>
    public Avalonia.Media.Color AwayKit => Avalonia.Media.Color.Parse("#F2F4F8");
    public Avalonia.Media.Color AwayKitTrim => Distinct(AwayTeam, Avalonia.Media.Color.Parse("#F2F4F8"));
    /// <summary>The possession on screen, for tests and the drawers.</summary>
    public Choreography? Script => _script;
    public double ScriptTime => _scriptT;
    public bool HasStatus => !string.IsNullOrEmpty(Status);
    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasStatus));
    partial void OnCommentaryBigChanged(bool value) => OnPropertyChanged(nameof(CommentaryWeight));
    public Avalonia.Media.FontWeight CommentaryWeight => CommentaryBig ? Avalonia.Media.FontWeight.Bold : Avalonia.Media.FontWeight.Normal;
    public Avalonia.Media.IBrush HomeTrimBrush => new Avalonia.Media.SolidColorBrush(HomeKitTrim);
    /// <summary>The commentary bar wears the home colour, darkened until white text reads on it.</summary>
    public Avalonia.Media.IBrush CommentaryBrush => new Avalonia.Media.SolidColorBrush(Darken(HomeKit));
    public static Avalonia.Media.Color Darken(Avalonia.Media.Color c)
    {
        double lum = (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255;
        double k = lum <= 0.32 ? 1 : 0.32 / lum;
        return Avalonia.Media.Color.FromRgb((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * k));
    }
    /// <summary>Run 305 (Danny's note A): while the offence's play call is up on the floor, its tag says the call
    /// ("PLAY: HORNS") instead of the system, so the call reads even when the court is small.</summary>
    private string? CallTag => MatchFrame is { Call.Length: > 0 } f ? $"PLAY: {f.Call}" : null;
    // H471 (run 382): after the final horn the clutch plan is over; the header names the plan YOUR PLAN shows.
    public string OffenceTagHome => (MatchFrame?.HomeOffense ?? true) ? CallTag ?? $"OFF: {Systems.Name(Playing(HomeTeam, _clutchHome && !Complete).System).ToUpperInvariant()}" : $"DEF: {Systems.Name(Playing(HomeTeam, _clutchHome && !Complete).Scheme).ToUpperInvariant()}";
    public string OffenceTagAway => (MatchFrame?.HomeOffense ?? true) ? $"DEF: {Systems.Name(Playing(AwayTeam, _clutchAway && !Complete).Scheme).ToUpperInvariant()}" : CallTag ?? $"OFF: {Systems.Name(Playing(AwayTeam, _clutchAway && !Complete).System).ToUpperInvariant()}";
    /// <summary>M5: the system and scheme in play: the clutch plan's while it's on, else the tactic's.</summary>
    private static (OffensiveSystem System, DefensiveScheme Scheme) Playing(Team t, bool clutch) =>
        clutch && t.Tactic.Presets.FirstOrDefault(p => p.Name == t.Tactic.LateGamePreset) is { } pre ? (pre.System, pre.Scheme) : (t.Tactic.System, t.Tactic.Scheme);

    private void InitMatch()
    {
        var numbers = new Dictionary<Player, int>();
        foreach (var t in new[] { HomeTeam, AwayTeam }) foreach (var kv in ShirtNumbers.For(t, Session.RetiredShirtsOf(t))) numbers[kv.Key] = kv.Value;
        Numbers = numbers;
        var game = CollegeGameNow ? Session.World.College?.GameOn(Us.Id, Session.Today) : null;
        // Run 356: who shows tonight's game, and the floor, score bug and strip in that broadcast's look.
        var bare = DressFor(Session, HomeTeam, AwayTeam, game);
        Night = Session.BroadcastTonight(HomeTeam, AwayTeam);
        Look = new BroadcastLook(Session.PackageFor(Night, bare, HomeTeam));
        FloorDress = BroadcastPackage.Dress(bare, Look.Package);
        Brand = Session.BrandTonight(HomeTeam, AwayTeam);
        Markings = _live.Result.Periods == 2 ? CourtMarkings.College : _live.MinutesPerPeriod == 10 ? CourtMarkings.Fiba : CourtMarkings.Nba;
        BarAwayScore = _live.AwayScore; BarHomeScore = _live.HomeScore;
        BarClock = BugClock; BarPeriod = BugPeriod;
        var cupNight = CollegeGameNow ? null : Session.CupGroupNight(HomeTeam, AwayTeam, Session.Today);
        // N3b (run 327): a summer tournament game is at a neutral site: the tournament, not the home side's country.
        Commentary = (Session.LiveTournamentTitle is { } tour && Session.LiveNational is { } tf
                ? $"Welcome to the {tour}: {ClubNames.Call(AwayTeam, HomeTeam)} v {ClubNames.Call(HomeTeam, AwayTeam)}, {tf.Group}."
                // H956 (run 576): nobody's home on a neutral floor: the host city and the event.
                : Session.LiveFinalFour is { } four ? $"Welcome to {four.City} and the Final Four: {ClubNames.Call(AwayTeam, HomeTeam)} v {ClubNames.Call(HomeTeam, AwayTeam)}."
                : Session.LiveCup is { Neutral: true } cupTie ? $"Welcome to {Hardwood.Core.Season.NbaCup.Venue} and the {Hardwood.Core.Season.NbaCup.Name} {cupTie.Round.ToLowerInvariant()}: {ClubNames.Call(AwayTeam, HomeTeam)} v {ClubNames.Call(HomeTeam, AwayTeam)}."
                : $"Welcome to {HomeTeam.City}: {ClubNames.Call(AwayTeam, HomeTeam)} at {ClubNames.Call(HomeTeam, AwayTeam)}.") +
            (cupNight != null ? $" {Hardwood.Core.Season.NbaCup.Name} night: {cupNight.Group.Name}, {Hardwood.Core.Season.GameSession.CupNightWords(cupNight)}." : "") +
            " Press Play.";
        // K48 (run 250): the tip's first line names the cup and what's at stake for your side.
        _cupNote = cupNight == null ? null
            : $"{Hardwood.Core.Season.NbaCup.Name} night. {Session.CupStakes(cupNight, Us, Them)}";
        // Run 499: your National Cup tie's tip names the round, the tiers and the stakes.
        if (Session.NationalCupTip(Us) is { } natCup) _cupNote = natCup;
        // N5a (run 337): a national game's tip names the tournament's round and its stakes, or the qualifying group's record.
        if (IsNationalGame && Session.LiveNationalNight(Short(Us)) is { } night) _cupNote = night.Tip;
        // K61 C (run 440): college's big nights: a neutral floor (March, an event) has no home crowd; March names the seeds
        // and the stakes; a rivalry is named with its series; Senior Night introduces the seniors before the tip.
        _bigNight = game;
        _tipNotes.Clear();
        if (CollegeGameNow && !IsNationalGame && game != null && Session.World.College is { } cw)
        {
            NeutralFloor = game.IsNeutral();
            if (Hardwood.Core.College.CollegeNights.Welcome(cw, game, HomeTeam, AwayTeam, Short(HomeTeam), Short(AwayTeam), Nick(HomeTeam), Nick(AwayTeam)) is { } welcome)
                Commentary = welcome + " Press Play.";
            _section = NeutralFloor ? null : Hardwood.Core.College.StudentSection.Of(HomeTeam); _bounced = 0; _keysOut = false;   // visual run V16
            _tipNotes.AddRange(Session.SeniorNightTip(game, _live.HomeOnCourt.Select(p => p.Id).ToHashSet(), Short(HomeTeam), Short(AwayTeam)));
            _tipNotes.AddRange(Hardwood.Core.College.CollegeNights.Stakes(cw, game, HomeTeam, AwayTeam, Short(HomeTeam), Short(AwayTeam)));
        }
        // Run 453 (honours at the arena): a jersey raised or a statue unveiled by the home club tonight.
        else if (!IsNationalGame)
        {
            // K82 (run 502): a playoff series game names the game, the series and what tonight does.
            NeutralFloor = Session.LiveFinalFour != null || Session.LiveCup is { Neutral: true };   // H934 (run 570): nobody is at home at the EuroLeague's Final Four
            _seriesTip = Session.LiveSeriesAtTip(HomeTeam, AwayTeam); _seriesLateSaid = false;
            if (_seriesTip != null) _tipNotes.Add(Hardwood.Core.Season.GameSession.SeriesTipLine(_seriesTip, Short(HomeTeam), Short(AwayTeam)));
            // K82 (run 562): a one-game knockout says what the winner and the loser get (a National Cup tie's tip already does).
            _oneGame = _seriesTip == null ? Session.OneGameTonight(HomeTeam, AwayTeam) : null;
            if (_oneGame != null && _cupNote == null) _tipNotes.Add(Hardwood.Core.Season.GameSession.OneGameTipLine(_oneGame));
            _tipNotes.AddRange(Session.DerbyTip(HomeTeam, AwayTeam));   // L2 (run 475, K81): a derby is named, with your record in it
            _tipNotes.AddRange(Session.TableTip(HomeTeam, AwayTeam));   // L10 (run 494): what tonight does to the table
            _tipNotes.AddRange(Session.HonourNightTip(HomeTeam, AwayTeam));
            if (Session.LiveSeries == null && Session.LiveCup == null && Session.LiveNationalCup == null) _tipNotes.AddRange(Session.FanTip(HomeTeam, AwayTeam));   // run 455: tonight's league home night only (FanTip asks)
            // Run 454 (milestones on the night): a big career step in reach is named at the tip and called when it falls.
            var watch = Session.CareerMarksTonight(HomeTeam, AwayTeam);
            _calls.Watch = watch;
            _pops.Watch = watch;   // run 514: and its pop-up under the bug
            _tipNotes.AddRange(watch.Take(2).Select(Hardwood.Core.Season.CareerWatch.TipLine));
        }
        // N2 (run 585): two nations' past before the tip, and a knockout's stakes in the second half and with five minutes left.
        if (IsNationalGame)
        {
            _tipNotes.AddRange(Session.NationTip());
            _oneGame = Session.NationKnockout(); _seriesLateSaid = false;
        }
        ReadEnergy();
        MatchFrame = TipFrame();
        InitShouts();
        KeepPlan();   // run 378
        TickShouts();   // run 545: a plan that already does what a shout would
        // Fight songs A (review): start the home band's song rendering now, so it's ready by the tip.
        if (BandFor() is { } band) System.Threading.Tasks.Task.Run(() => { try { Hardwood.Desktop.Audio.FightSongLibrary.For(band.School, band.Spec); } catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("LiveGame.BandWarm", e); } });
        // Run 296 (A3, review): Danny's private band opens with the page, so the walk-in tune is decoded by the tip.
        if (BandFor() != null)
            try { _privateBand = Hardwood.Desktop.Audio.PrivateBand.Open(_live.Result.Seed); }
            catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("LiveGame.PrivateBand", e); }
    }

    /// <summary>M4 (run 151): the floor for this game: the college program's or the event's, or the pro club's with the
    /// playoffs', the Finals' or a continental cup's dressing.</summary>
    public static Hardwood.Core.College.ArenaDress DressFor(Hardwood.Core.Season.GameSession s, Team home, Team away, Hardwood.Core.College.CollegeGame? game)
    {
        // I6b (run 215): your nation's qualifier: the FIBA event floor, both nations' fans.
        // N3b (run 327): a summer tournament game: the tournament's name on the floor (a neutral site).
        if (s.LiveNational is { } tn && s.LiveTournamentTitle is { } tt)
            return Hardwood.Core.College.ArenaDress.ForPro(home, away, "FIBA", cup: tt)
                with { Sideline = $"{tt.ToUpperInvariant()} · {tn.Group.ToUpperInvariant()}" };
        if (s.LiveNational is { } nat)
            return Hardwood.Core.College.ArenaDress.ForPro(home, away, "FIBA", cup: "FIBA Qualifiers")
                with { Sideline = $"{home.City.ToUpperInvariant()} · {nat.Group.ToUpperInvariant()}" };
        if (s.InCollege && !s.Watching) return Hardwood.Core.College.ArenaDress.For(home, game, away, s.World.College);
        // Run 223: a cup knockout game: the cup's floor, both clubs' fans; Las Vegas for the semi-finals and final.
        if (s.LiveCup is { } tie)
            return Hardwood.Core.College.ArenaDress.ForPro(home, away, Hardwood.Core.Names.Brand.TopShort, cup: Hardwood.Core.Season.NbaCup.Name)
                with { Sideline = $"{(tie.Neutral ? Hardwood.Core.Season.NbaCup.Venue.ToUpperInvariant() : home.City.ToUpperInvariant())} · {tie.Round.ToUpperInvariant()}", Neutral = tie.Neutral };
        // Run 499: a National Cup tie: the cup's floor at the smaller club's arena, both clubs' fans.
        if (s.LiveNationalCup is { } ntie)
            return Hardwood.Core.College.ArenaDress.ForPro(home, away, s.World.LeagueOf(home)?.Profile.Short ?? Hardwood.Core.Names.Brand.TopShort, cup: Hardwood.Core.Season.NationalCup.Name)
                with { Sideline = $"{home.City.ToUpperInvariant()} · {Hardwood.Core.Season.NationalCup.Rounds[ntie.Round].ToUpperInvariant()}" };
        // K48 (run 250): a cup group night: the home floor with the cup's trim, sideline and boards.
        // Fan culture (run 455): your club's league home night (a cup group night, abroad too) fills to its fans' mood; the
        // playoffs, cup knockouts and continental nights keep their own houses (FanFillTonight is null for them).
        Hardwood.Core.College.ArenaDress Fans(Hardwood.Core.College.ArenaDress d) => s.LiveSeries == null && s.FanFillTonight(home) is { } fill ? d with { Crowd = fill } : d;
        if (s.CupGroupNight(home, away, s.Today) is { } night)
            return Fans(Hardwood.Core.College.ArenaDress.ForCupNight(home, away, Hardwood.Core.Names.Brand.TopShort, Hardwood.Core.Season.NbaCup.Name, night.Group.Name));
        // H934 (run 570): the EuroLeague's Final Four: the cup's floor in the host city, nobody's home.
        if (s.LiveFinalFour is { } host && s.LiveCompetition is { } four)
            return Hardwood.Core.College.ArenaDress.ForPro(home, away, four.Short, cup: four.Name)
                with { Sideline = $"{host.City.ToUpperInvariant()} · FINAL FOUR", Neutral = true };
        if (s.LiveCompetition is { } comp)
            return comp.Kind == Hardwood.Core.World.CompetitionKind.Continental
                ? Hardwood.Core.College.ArenaDress.ForPro(home, away, comp.Short, cup: comp.Name)
                : Derby(s, home, away, Fans(Hardwood.Core.College.ArenaDress.ForPro(home, away, comp.Short)));
        return Derby(s, home, away, Fans(Hardwood.Core.College.ArenaDress.ForPro(home, away, Hardwood.Core.Names.Brand.TopShort, s.LiveSeries)));
    }

    /// <summary>L2 (run 475, K81): a derby's house is a step louder and fuller, and a same-city derby has the visitors' fans in
    /// it too (they only came across town).</summary>
    private static Hardwood.Core.College.ArenaDress Derby(Hardwood.Core.Season.GameSession s, Team home, Team away, Hardwood.Core.College.ArenaDress d) =>
        s.LiveSeries == null && s.DerbyOf(home, away) is { } derby
            ? d with { Crowd = Math.Min(1.0, d.Crowd + 0.1), AwayCrowdColour = derby.SameMetro ? away.PrimaryColor : d.AwayCrowdColour }
            : d;

    /// <summary>The ten at the centre circle before the tip.</summary>
    private ChoreoFrame TipFrame()
    {
        var c = PossessionChoreographer.Build(Input(Array.Empty<PlayEvent>(), _live.MinutesPerPeriod * 60.0, _live.MinutesPerPeriod * 60.0, true));
        return c.Sample(0);
    }

    /// <summary>The side's name as the commentary says it. K25 (run 174): a broadcast name ("Miami", not "Miami (FL)").</summary>
    private string Short(Team t) => CollegeGameNow
        ? GameCalls.BroadcastName(t.City, (t == HomeTeam ? AwayTeam : HomeTeam).City)
        : ClubNames.Call(t, t == HomeTeam ? AwayTeam : HomeTeam);   // K97 (run 546): never "Nets 99, Nets 83"
    /// <summary>The side's nickname, or (a national team, run 215) its country.</summary>
    internal static string Nick(Team t) => ClubNames.Nick(t);

    /// <summary>K25 (run 174): every commentary line of the game so far, in order, and the late live-ball sub lines (for tests).</summary>
    public List<CommentaryLine> SaidForTest { get; } = new();
    public int LateLiveSubLinesForTest { get; private set; }

    /// <summary>K48 (run 250): the cup group night's line for the tip, or null.</summary>
    private string? _cupNote;
    /// <summary>K61 C (run 440): a college big night's lines before the tip (Senior Night, March's stakes, a rivalry's series).</summary>
    private readonly List<string> _tipNotes = new();
    /// <summary>K61 C: today's college game (null for the pros), for the seeds on the bug and March's second-half line.</summary>
    private Hardwood.Core.College.CollegeGame? _bigNight;
    private bool _secondHalfSaid;
    /// <summary>K82 (run 502): tonight's series as it stood at the tip (null: not a series game), and whether the five-minute
    /// line has been said.</summary>
    private Hardwood.Core.Season.GameSession.SeriesAtTip? _seriesTip;
    private bool _seriesLateSaid;
    /// <summary>K82 (run 562): tonight's one-game knockout, or null.</summary>
    private Hardwood.Core.Season.GameSession.OneGameAtTip? _oneGame;
    /// <summary>K61 C (run 440): the game is on a neutral floor (March, an invitational): no home crowd or student section.</summary>
    public bool NeutralFloor { get; private set; }
    /// <summary>K61 C: a side's March seed on the score bug (in place of its Top 25 rank), or null.</summary>
    private string? BugSeed(Team t) => _bigNight != null && Session.World.College is { } cw
        && Hardwood.Core.College.CollegeNights.SeedIn(cw, _bigNight, t.Id) is > 0 and var s ? s.ToString() : null;

    /// <summary>K25: who had the ball as the last possession ended.</summary>
    private Player? _ballWith;
    /// <summary>Run 555: the plays each side has run on the court so far, so the next one called isn't the last one again.</summary>
    private readonly List<RanPlay> _homeRan = new(), _awayRan = new();

    /// <summary>K25 (run 174): what this game means, for the result call: the March round and seeds, the Top 25 ranks and
    /// the rivalry (college only).</summary>
    private GameCalls.Occasion? FinalOccasion(bool homeWon)
    {
        // K48 (run 250): a cup group night's result says what it meant for the group.
        if (!CollegeGameNow && Session.CupGroupNight(HomeTeam, AwayTeam, Session.Today) is { } night)
        {
            var (w, l) = homeWon ? (HomeTeam, AwayTeam) : (AwayTeam, HomeTeam);
            return new GameCalls.Occasion(Cup: Session.CupResult(night, w, l, Short(w), Short(l)));
        }
        // N5a (run 337): a national game's result says what it meant: through, out, a medal, or the group's record.
        if (IsNationalGame)
        {
            var (line, crown) = Session.LiveNationalResult(homeWon, Short(HomeTeam), Short(AwayTeam), _live?.HomeScore, _live?.AwayScore);
            string? after = Session.NationAfter(homeWon);   // N2 (run 585)
            return line == null && crown == null && after == null ? null : new GameCalls.Occasion(Cup: line, Crown: crown, Meeting: after);
        }
        // K82 (run 502): a series game's result says where the series stands (or who took it).
        if (_seriesTip is { } st)
        {
            var (sLine, crown) = Hardwood.Core.Season.GameSession.SeriesResultLine(st, Short(HomeTeam), Short(AwayTeam), homeWon);
            return new GameCalls.Occasion(Cup: sLine, Crown: crown);
        }
        // K82 (run 562): a one-game knockout's says who goes through and who is out; a derby keeps its name after it.
        if (_oneGame is { } og)
        {
            var (oLine, oCrown) = Hardwood.Core.Season.GameSession.OneGameResultLine(og, Short(HomeTeam), Short(AwayTeam), homeWon);
            return new GameCalls.Occasion(Cup: oLine, Crown: oCrown, Rivalry: Session.DerbyTitle(HomeTeam, AwayTeam));
        }
        // L2 (run 475): a derby's result is named ("The Milwaukee derby: this one goes to …").
        // L10 (run 494): a lower league's night also says what it did to the table ("That takes the United top of the Great Lakes").
        if (!CollegeGameNow)
        {
            string? derby = Session.DerbyTitle(HomeTeam, AwayTeam), table = Session.TableResult(HomeTeam, AwayTeam, homeWon);
            if (derby != null || table != null) return new GameCalls.Occasion(Rivalry: derby, Table: table);
        }
        if (!CollegeGameNow || Session.World.College is not { } cw) return null;
        var g = cw.GameOn(Us.Id, Session.Today);
        if (g == null) return null;
        int wId = homeWon ? HomeTeam.Id : AwayTeam.Id, lId = homeWon ? AwayTeam.Id : HomeTeam.Id;
        bool march = g.Event == Hardwood.Core.College.CollegeWorld.Madness;
        string? stage = march ? Hardwood.Core.College.CollegeWorld.RoundName(g.Round) : null;
        string? next = march && g.Round < 6 ? Hardwood.Core.College.CollegeWorld.RoundName(g.Round + 1) : null;
        // Review (run 174): the game's stamped ranks are written when the day is recorded, after the live game, so read
        // the poll as it stands at the tip.
        int? Rank(int id) => (id == g.HomeId ? g.HomeRank : id == g.AwayId ? g.AwayRank : null) ?? cw.Rank(id);
        return new GameCalls.Occasion(stage, next, march ? cw.SeedOf(wId) : 0, march ? cw.SeedOf(lId) : 0,
            Rank(wId), Rank(lId), cw.RivalryOf(HomeTeam.Id, AwayTeam.Id)?.Title);
    }

    private PossessionInput Input(IReadOnlyList<PlayEvent> events, double start, double end, bool homeBall, IReadOnlyList<string>? notes = null, IReadOnlyList<string>? calls = null)
    {
        var r = _live.Result;
        bool late = _live.Period >= r.Periods && end < 120 && Math.Abs(_live.HomeScore - _live.AwayScore) <= 6;
        return new PossessionInput(_possIndex, r.Seed, events, start, end, _live.HomeOnCourt.ToList(), _live.AwayOnCourt.ToList(), _spots,
            BarHomeScore, BarAwayScore, homeBall, Short(HomeTeam), Short(AwayTeam), Playing(HomeTeam, _clutchHome).Scheme, Playing(AwayTeam, _clutchAway).Scheme,
            _nextStart, r.Periods, late)
        {
            // M2 (run 149): the sets by system and role, the defence's aggression, transition by pace, tired legs.
            HomeSystem = Playing(HomeTeam, _clutchHome).System, AwaySystem = Playing(AwayTeam, _clutchAway).System,   // M5: the clutch plan's set while it plays
            RoleOf = p => (HomeTeam.Roster.Contains(p) ? HomeTeam : AwayTeam).Tactic.RoleOf(p),
            EnergyOf = _live.EnergyOf,
            Dressed = HomeTeam.Roster.Concat(AwayTeam.Roster).ToList(),   // H215 (run 224)
            HomeDressed = HomeTeam.Roster.ToHashSet(),   // K85 (run 502): a national side's players carry their clubs' ids
            HomePace = HomeTeam.Tactic.Pace, AwayPace = AwayTeam.Tactic.Pace,
            HomeAggression = HomeTeam.Tactic.DefensiveAggression, AwayAggression = AwayTeam.Tactic.DefensiveAggression,
            HomePress = HomeTeam.Tactic.FullCourtPress, AwayPress = AwayTeam.Tactic.FullCourtPress,
            // M3 (run 150): the shouts' levers show in the shape, and the commentary names what changed.
            HomeThrees = HomeTeam.Tactic.ThreePointEmphasis, AwayThrees = AwayTeam.Tactic.ThreePointEmphasis,
            HomeGlass = HomeTeam.Tactic.CrashGlass, AwayGlass = AwayTeam.Tactic.CrashGlass,
            HomeDouble = HomeTeam.Tactic.DoubleStar, AwayDouble = AwayTeam.Tactic.DoubleStar,
            Notes = notes ?? Array.Empty<string>(),
            Calls = calls ?? Array.Empty<string>(),
            BallWith = _ballWith, AfterSteal = _afterSteal,   // run 379
            HomeRan = _homeRan.ToList(), AwayRan = _awayRan.ToList(),   // run 555
            Section = _section,   // visual run V16
            Neutral = NeutralFloor,   // K61 C (run 440): no home crowd
            FarBenches = PixelView,   // visual run V7
            StartVelocity = _velocities,
            // Run 237: the most the home side trailed by before this possession (the crowd goes quiet once a game).
            ShotClock = ShotClockRules.For(_live.Rules), HomeGuards = (d, o) => GuardsOf(HomeTeam, d, o), AwayGuards = (d, o) => GuardsOf(AwayTeam, d, o),   // run 542
            HomeDeepestDeficit = r.Plays.Take(Math.Max(0, r.Plays.Count - events.Count)).Select(e => e.AwayScore - e.HomeScore).DefaultIfEmpty(0).Max(),
        };
    }

    /// <summary>Step the engine one possession and choreograph it (the play then runs on screen).</summary>
    private void BeginPossession()
    {
        if (_live.Complete) { _script = null; return; }
        // K32 (run 186): the game is under way, so the tip-off hint goes (however play began).
        if (Status?.StartsWith("Press Play to tip off", StringComparison.Ordinal) == true || Status?.StartsWith("Set your five", StringComparison.Ordinal) == true) Status = "";
        var r = _live.Result;
        int homeBefore = _live.HomeScore, awayBefore = _live.AwayScore;
        // Run 549: the dead ball first, then the trip: your timeout holds the game between the two.
        bool held = _open != null;
        if (_open == null)
        {
            // M5 (run 152): the clutch plan, read as the engine reads it at the start of the possession (GameSimulator.SetTactics).
            _open = (r.Plays.Count, r.Elapsed, r.Timeouts.Count, r.MediaTimeouts.Count, ClutchNotes());
            _playsShown = r.Plays.Count;
            ReadEnergy();
            KeepShown();   // run 542
            WearOffShouts();   // run 545
            _live.OpenTrip();
            if (StopsForBoard(_open.Value.Timeouts)) { OpenWhiteboard(); return; }
        }
        var (before, elapsed, timeoutsBefore, mediaBefore, clutchNotes) = _open!.Value;
        _open = null;
        if (held) { LeaveTimeout(); ReadEnergy(); KeepShown(); }   // rested
        var (askedPlay, playsBefore) = (_live.PlayPending(Us), _live.Result.CalledPlays.Count);
        _live.Step();
        TripPlayed();   // run 543
        PlayRan(askedPlay, playsBefore);   // run 547
        SyncRead();   // K65: the read goes on as the second half opens when no halftime card was shown
        SettleMatchups();   // run 378: the five now on the floor
        var events = r.Plays.Skip(before).ToList();
        double duration = Math.Max(0, r.Elapsed - elapsed);
        // D91 C (run 412): the engine runs the clock through a last shot's flight, so a possession ends where the clock is
        // (a period's end is its horn, 0).
        double end = events.Count > 0 && events[^1].Kind == PlayKind.PeriodEnd ? events[^1].Clock : _live.Clock;
        double start = end + duration;
        _scriptEnd = end;
        _scriptEndsPeriod = events.Any(e => e.Kind == PlayKind.PeriodEnd);
        BarHomeScore = _startHome = homeBefore; BarAwayScore = _startAway = awayBefore;
        _scriptPeriod = 0;
        if (events.FirstOrDefault() is { } first && first.Period > 0) { BarPeriod = BugPeriodName(first.Period, r.Periods); _scriptPeriod = first.Period; }
        // M3: the levers the engine just played with are the ones drawn, and any change since the last possession is said.
        // #1064 (run 168): a timeout comes first, at the dead ball before the possession.
        var notes = MediaNotes(mediaBefore);
        if (_possIndex == 0 && _cupNote != null) notes.Insert(0, _cupNote);
        if (_possIndex == 0) notes.InsertRange(_cupNote != null ? 1 : 0, _tipNotes);   // K61 C (run 440)
        if (_possIndex == 0 && _section?.Tip(_live.HomeOnCourt) is { } roll) notes.Insert((_cupNote != null ? 1 : 0) + _tipNotes.Count, roll);   // visual run V16: the five in the picture, whoever was picked before the tip
        // K61 C: March's second half opens with the seeds and the score.
        if (!_secondHalfSaid && _bigNight != null && events.FirstOrDefault() is { Period: 2 } && r.Periods == 2 && Session.World.College is { } cw2
            && Hardwood.Core.College.CollegeNights.SecondHalf(cw2, _bigNight, HomeTeam, AwayTeam, Short(HomeTeam), Short(AwayTeam), homeBefore, awayBefore) is { } half)
        { notes.Insert(0, half); _secondHalfSaid = true; }
        // K82 (run 562): a one-game knockout's second half, before a derby's: a season is bigger than the bragging rights.
        if (!_secondHalfSaid && _oneGame is { } og && events.FirstOrDefault() is { Period: 3 } && r.Periods == 4)
        { notes.Insert(0, Hardwood.Core.Season.GameSession.OneGameSecondHalfLine(og, Short(HomeTeam), Short(AwayTeam), homeBefore, awayBefore)); _secondHalfSaid = true; }
        // N2 (run 585): a named rivalry between two nations, in a group or in qualifying.
        if (!_secondHalfSaid && IsNationalGame && events.FirstOrDefault() is { Period: 3 } && r.Periods == 4
            && Session.NationSecondHalf(Short(HomeTeam), Short(AwayTeam), homeBefore, awayBefore) is { } nationHalf)
        { notes.Insert(0, nationHalf); _secondHalfSaid = true; }
        // L2 (run 475): a derby's second half opens with the score and what's at stake.
        if (!_secondHalfSaid && !CollegeGameNow && !IsNationalGame && events.FirstOrDefault() is { Period: 3 } && r.Periods == 4
            && Session.DerbySecondHalf(HomeTeam, AwayTeam, homeBefore, awayBefore) is { } derbyHalf)
        { notes.Insert(0, derbyHalf); _secondHalfSaid = true; }
        // K82 (run 502): a series game's second half opens with the series and the score; five minutes from the end, what the
        // side ahead is about to take.
        if (!_secondHalfSaid && _seriesTip is { } st && events.FirstOrDefault() is { Period: 3 } && r.Periods == 4)
        { notes.Insert(0, Hardwood.Core.Season.GameSession.SeriesSecondHalfLine(st, Short(HomeTeam), Short(AwayTeam), homeBefore, awayBefore)); _secondHalfSaid = true; }
        // Review (run 502): tried once, on the first trip at or under 5:00, so it can't be said with 40 seconds left.
        if (!_seriesLateSaid && _seriesTip is { } sl && events.FirstOrDefault() is { } fe && fe.Period == r.Periods && start <= 300)
        {
            _seriesLateSaid = true;
            if (Hardwood.Core.Season.GameSession.SeriesLateLine(sl, Short(HomeTeam), Short(AwayTeam), homeBefore, awayBefore) is { } late) notes.Add(late);
        }
        if (!_seriesLateSaid && _oneGame is { } ol && events.FirstOrDefault() is { } fo && fo.Period == r.Periods && start <= 300)
        {
            _seriesLateSaid = true;
            if (Hardwood.Core.Season.GameSession.OneGameLateLine(ol, Short(HomeTeam), Short(AwayTeam), homeBefore, awayBefore) is { } lateOne) notes.Add(lateOne);
        }
        notes.AddRange(TimeoutNotes(timeoutsBefore));
        SectionNotes(notes, r.Timeouts.Count > timeoutsBefore || r.MediaTimeouts.Count > mediaBefore, start, homeBefore - awayBefore);   // visual run V16
        notes.AddRange(TakeChangeNotes($"{PeriodShort(_scriptPeriod > 0 ? _scriptPeriod : Math.Max(1, _live.Period))} {GameFlow.ClockText(start)}"));
        notes.AddRange(clutchNotes);
        // M5: the calls on the last possession are said as this one starts; this one's are kept for the next.
        var calls = _pendingCalls;
        _pendingCalls = _calls.For(events, r.Home, r.Away, homeBefore, awayBefore, Short(HomeTeam), Short(AwayTeam), r.Periods, _live.FoulsToFoulOut);
        _pendingPop = _pops.For(events, r.Home, r.Away, homeBefore, awayBefore);   // run 514: shown when this possession has played out
        // D91 C part 2 (run 414): the dead ball before this trip is played out on the court (a timeout's huddle, the
        // walk back and the inbound from where the ball went dead, the clock stopped until the catch).
        bool timeout = r.Timeouts.Count > timeoutsBefore || r.MediaTimeouts.Count > mediaBefore;
        _script = PossessionChoreographer.Build(Input(events, start, end, true, notes, calls) with { ShowStoppages = true, Timeout = timeout, DeadBallAt = _deadAt, DeadBallZ = _deadZ, Called = _ranPlay });
        // The log gets this possession's calls when it has played out (after its plays), not before.
        _logCalls = _pendingCalls.ToList();
        // Review (run 152): a possession that ends a period or the game has no next possession to say its calls, so
        // they follow the period's last line, 2 s each.
        // Run 380: not after the game's last horn, where only the result call and what it meant are said (a 31-point
        // milestone on the last trip came between the horn and "Final"); the log still gets them after the plays.
        if (_live.Complete) _pendingCalls = new();
        if (_scriptEndsPeriod && _pendingCalls.Count > 0)
        {
            foreach (var line in _pendingCalls) { _script.Lines.Add(new CommentaryLine(_script.Length, line, true)); _script.Length += PossessionChoreographer.NoteTime; }
            _pendingCalls = new();
        }
        // K25 (run 174): the game's over: the result call, then what it meant (2 s each), last on the bar.
        if (_live.Complete)
        {
            var final = GameCalls.Final(r.Plays, Short(HomeTeam), Short(AwayTeam), _live.HomeScore, _live.AwayScore, r.Periods,
                FinalOccasion(_live.HomeScore > _live.AwayScore));
            for (int n = 0; n < final.Count; n++) { _script.Lines.Add(new CommentaryLine(_script.Length, final[n], n == 0)); _script.Length += PossessionChoreographer.NoteTime; }
            // K25's leftover (run 186): the result is said once; it goes back on the bar when the possession has played
            // out (FinishPossession), not as a second line.
            _finalCalls = final;
        }
        // K25 (run 174): what was said, for tests (the whole game's lines in order).
        SaidForTest.AddRange(_script.Lines);
        if (_script.Input.How == PossessionStart.AfterStop && events.FirstOrDefault() is { } fb && fb.Period >= r.Periods && start <= PossessionChoreographer.LateLiveClock
            && _script.Lines.Any(l => l.Text.StartsWith("Substitution"))) LateLiveSubLinesForTest++;
        _scriptT = 0;
        _possIndex++;
        // Run 542: for the five now in the picture, with the shots seen so far (nothing of this possession's yet).
        UpdateStar();
        if (IsMatchups) UpdateMatchups();
        BuildPlan(); BuildQuick(); RaiseWaiting();   // run 543: for the five in the picture, not the next trip's
        FindTip(); UpdateBenchRow();   // run 545
        PlanSound();   // M6 (run 153): the crowd's reactions to this possession's events, at their playback times
        ShowFrame();
    }

    /// <summary>
    /// K25's leftover (run 182): simmed to the end, the game still gets its result call. The bar kept the last line it had
    /// said ("RUTLEDGE! He finishes at the rim. George Mason lead 39-37" under FINAL); now it says the result, and the log
    /// gets the result and what it meant, as a game watched to the end does.
    /// </summary>
    private void CallTheResult()
    {
        var r = _live.Result;
        _pendingCalls = new(); _logCalls = new(); _finalCalls = new();
        var final = GameCalls.Final(r.Plays, Short(HomeTeam), Short(AwayTeam), _live.HomeScore, _live.AwayScore, r.Periods,
            FinalOccasion(_live.HomeScore > _live.AwayScore));
        if (final.Count == 0) return;
        Commentary = final[0]; CommentaryBig = true;
        if (Log.Any(l => l.EndsWith(final[0], StringComparison.Ordinal))) return; // already said: the last possession had played out
        foreach (var c in final) Log.Insert(0, $"{_live.PeriodText} {_live.ClockText}  >> {c}");
        SaidForTest.AddRange(final.Select((t, n) => new CommentaryLine(0, t, n == 0)));
    }

    /// <summary>The possession on screen has played out: hand everything else the engine's state, then go on.</summary>
    private void FinishPossession()
    {
        if (_script == null) return;
        _spots = _script.FinalSpots();
        _velocities = _script.FinalVelocities();
        if (_script.Ran is { } ran) (_script.HomeOffense ? _homeRan : _awayRan).Add(ran);   // run 555
        _ballWith = _script.EndHolder; _afterSteal = _script.EndedOnSteal;
        _nextStart = _script.Next;
        (_deadAt, _deadZ) = _script.Length > 0 && _script.Sample(_script.Length) is var last ? ((Spot?)last.Ball, last.BallZ) : (null, 0.0);   // run 414 (review): where the ball went dead
        KeepShots(_script); _playsShown = _live.Result.Plays.Count;   // run 542
        bool periodEnded = _scriptEndsPeriod, homeTrip = _script.HomeOffense;
        if (periodEnded) _velocities = null;   // run 290 review: a new period starts everyone still
        _script = null;
        ReadEnergy();   // run 541: with the panel's bars
        CountTrip(homeTrip);   // run 543
        PlayDone();   // run 547
        Refresh();
        foreach (var c in _logCalls) Log.Insert(0, $"{_live.PeriodText} {_live.ClockText}  >> {c}");
        _logCalls = new();
        if (!Running) PopUp = false;   // review: stepping, the last trip's pop doesn't stay on over the next
        if (!_live.Complete) ShowPop(_pendingPop);   // run 514: the bug's pop-up, never ahead of the picture (the final has its board)
        _pendingPop = null;
        foreach (var c in _finalCalls) Log.Insert(0, $"{_live.PeriodText} {_live.ClockText}  >> {c}");
        if (_finalCalls.Count > 0) { Commentary = _finalCalls[0]; CommentaryBig = true; }   // the result is what stays on the bar
        _finalCalls = new();
        if (IsPlays) UpdatePlays();   // review: with this possession's calls
        AfterStep(periodEnded);
        UpdateCall();   // run 357: his pop-up, never ahead of the picture
    }

    private void ShowFrame()
    {
        if (_script == null) return;
        var f = _script.Sample(_scriptT);
        MatchFrame = f;
        if (f.HomeScore != BarHomeScore) BarHomeScore = f.HomeScore;
        if (f.AwayScore != BarAwayScore) BarAwayScore = f.AwayScore;
        string clock = GameFlow.ClockText(f.Clock);
        if (clock != BarClock) { BarClock = clock; TickShouts(); }
        ShowShotClock();
        if (f.Line.Length > 0 && f.Line != Commentary) { Commentary = f.Line; CommentaryBig = f.LineBig; }
        OnPropertyChanged(nameof(OffenceTagHome)); OnPropertyChanged(nameof(OffenceTagAway)); OnPropertyChanged(nameof(OurTag)); OnPropertyChanged(nameof(TheirTag));
    }

    /// <summary>The playback rate now: the chosen speed, or Key moments' watch or skip rate for this possession.</summary>
    public double Rate => SpeedIndex == KeySpeed ? (_script?.Key == true ? KeyWatch : KeySkip) : Speeds[Math.Clamp(SpeedIndex, 0, Speeds.Length - 1)];

    private void FrameTick()
    {
        var now = _sw.Elapsed;
        double dt = Math.Min(0.1, (now - _lastFrame).TotalSeconds);
        _lastFrame = now;
        TickPop();   // run 514
        Play(dt);
    }

    /// <summary>Advance the picture by <paramref name="realSeconds"/> of real time at the current speed (the frame
    /// timer calls this; tests call it directly).</summary>
    public void Play(double realSeconds)
    {
        if (PlayMoment(realSeconds)) return;   // visual run V10
        if (Complete) return;
        if (_script == null)
        {
            BeginPossession();
            if (_script == null) return;
        }
        _scriptT += realSeconds * Rate;
        if (_scriptT >= _script.Length)
        {
            _scriptT = _script.Length;
            FireSound(_scriptT);
            ShowFrame();
            FinishPossession();
            UpdateBed();
            return;
        }
        FireSound(_scriptT);
        ShowFrame();
        UpdateBed();
    }

    /// <summary>Play the rest of the game on screen at the given rate, frame by frame (tests: proves the viewer changes
    /// no result). Stops at breaks only if the game is set to.</summary>
    public int PlayThrough(double frame = 1.0 / 60, int maxFrames = 5_000_000)
    {
        int frames = 0;
        bool pause = PauseAtBreaks;
        PauseAtBreaks = false;
        while (!Complete && frames < maxFrames) { Play(frame); frames++; }
        PauseAtBreaks = pause;
        return frames;
    }

    [RelayCommand]
    private void SetSpeed(string which)
    {
        int i = which == "key" ? KeySpeed : double.TryParse(which, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x) ? Array.IndexOf(Speeds, x) : -1;
        SpeedIndex = Math.Clamp(i, 0, KeySpeed);
    }

    // M5 (run 152): the commentary's calls across the game (runs, lead changes, milestones, foul trouble).
    private readonly GameCalls _calls = new();
    private List<string> _pendingCalls = new();
    private List<string> _logCalls = new();

    /// <summary>The clutch plan (a team's late-game preset) is on when the engine plays it: the last period or overtime,
    /// five minutes or less to go, within six points (GameSimulator.SetTactics).</summary>
    public static bool ClutchOn(Team t, int period, int periods, double clock, int homeScore, int awayScore) =>
        t.Tactic.LateGamePreset is { } name && period >= periods && clock <= 300 && Math.Abs(homeScore - awayScore) <= 6
        && t.Tactic.Presets.Any(p => p.Name == name);
    private bool _clutchHome, _clutchAway;
    /// <summary>The chip under the shouts while our clutch plan plays: shouts move the base plan, which comes back if the game opens up.</summary>
    [ObservableProperty] private string _clutchChip = "";
    public bool HasClutchChip => ClutchChip.Length > 0;
    partial void OnClutchChipChanged(string value) => OnPropertyChanged(nameof(HasClutchChip));

    private List<string> ClutchNotes()
    {
        var notes = new List<string>();
        // Between periods the engine has moved to the next period but the clock reads 0:00 until it opens: judge with the
        // full clock the period opens with (5 minutes in overtime), or the plan would flash on at every break.
        int period = Math.Max(1, _live.Period);
        double clock = _live.Clock > 0 ? _live.Clock : period <= _live.Result.Periods ? _live.MinutesPerPeriod * 60.0 : 300;
        foreach (var home in new[] { true, false })
        {
            var t = home ? HomeTeam : AwayTeam;
            bool on = ClutchOn(t, period, _live.Result.Periods, clock, _live.HomeScore, _live.AwayScore);
            ref bool was = ref home ? ref _clutchHome : ref _clutchAway;
            if (on && !was) notes.Add($"{Short(t)} go to their clutch plan, {t.Tactic.LateGamePreset}");
            else if (!on && was && !_live.Complete) notes.Add($"{Short(t)} go back to their base plan");
            was = on;
            if (t == Us && !Watching) ClutchChip = on ? $"Clutch plan on: {t.Tactic.LateGamePreset}. Roles, matchups and plays count now; other changes wait for your main plan, which comes back if the game opens up." : "";
        }
        return notes;
    }

    [RelayCommand] private void SpeedUp() => SpeedIndex = Math.Min(KeySpeed, SpeedIndex + 1);
    [RelayCommand] private void SpeedDown() => SpeedIndex = Math.Max(0, SpeedIndex - 1);
}
