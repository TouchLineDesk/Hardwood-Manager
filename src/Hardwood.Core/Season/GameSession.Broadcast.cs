using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 356 (queue item 8, part 2; Danny, Dec 5): who shows your game. National: the best games of a Friday, Saturday or Sunday,
/// opening night, the holidays, the playoffs and the cup; college's ranked games, rivalries with a ranked side, and events.
/// Everything else is on the home club's regional channel (a campus game: its conference's). It reads the season's schedule and
/// the results before the day, plus the clubs' fan bases (so a close call can change when the summer moves those). No random numbers; nothing is saved.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The games a national channel takes on a weekend night: two of a big slate, one of a small one.</summary>
    public const int BigSlate = 8;

    /// <summary>Who shows one of your club's games.</summary>
    public BroadcastNight BroadcastFor(MyGame g)
    {
        var (home, away) = g.Home ? (HumanTeam, g.Opponent) : (g.Opponent, HumanTeam);
        if (InCollege)
        {
            bool ranked = g.OurRank is > 0 and <= 25, theirs = g.OpponentRank is > 0 and <= 25;
            return CollegeNight(home, g.Date, g.Group is ScheduleFilter.Conference or ScheduleFilter.NonConference ? null : g.Competition, g.Stage,
                (ranked && theirs) || (g.Rivalry != null && (ranked || theirs)));
        }
        if (g.Competition == NbaCup.Name) return CupBroadcast(g.Date, g.Stage);
        // Run 499 (review): the lower rounds are the home club's local broadcast; the national network from the NBA's rounds.
        if (g.Competition == NationalCup.Name)
            return Array.IndexOf(NationalCup.Rounds, g.Stage) >= NationalCup.NbaRound ? CupBroadcast(g.Date, g.Stage, NationalCup.Name) : Regional(home);
        if (g.Competition == League.Name) return TopNight(home, away, g.Date, g.Stage);
        var comp = World.Competitions.FirstOrDefault(c => c.Profile.Name == g.Competition);
        return comp == null ? Regional(home) : WorldNight(comp, home, away, g.Date, g.Stage);
    }

    /// <summary>Who shows the game being played live now: your nation's, your club's, or (a game outside the schedule) the home side's channel.</summary>
    public BroadcastNight BroadcastTonight(Team home, Team away)
    {
        if (LiveNational is { } nat)
        {
            string title = (LiveTournamentTitle ?? "FIBA Qualifiers").ToUpperInvariant();
            var o = Broadcasters.Current.National("international")[0];
            return new(BroadcastKind.Event, o, $"{title} · {nat.Group.ToUpperInvariant()}", o.Code, nat.Group.ToUpperInvariant(), Title: title);
        }
        if (_liveCup is { } tie) return CupBroadcast(Today, tie.Round);
        if (_liveNationalCup is { } ntie)   // run 499 (review: the lower rounds are local)
            return ntie.Round >= NationalCup.NbaRound ? CupBroadcast(Today, NationalCup.Rounds[ntie.Round], NationalCup.Name) : Regional(home);
        if (_liveSeries is { } se) return TopNight(home, away, Today, se.Round);
        if (_liveWorld is { } w) return WorldNight(w.comp, home, away, Today, w.fixture.Stage);
        if (Watching) return TopNight(home, away, Today, ScheduleFilter.Regular);   // W1 (run 583)
        var opp = home == HumanTeam ? away : home;
        if ((home == HumanTeam || away == HumanTeam) && MyGames().FirstOrDefault(g => g.Date == Today && g.Opponent == opp && g.Home == (home == HumanTeam)) is { } mine) return BroadcastFor(mine);
        return InCollege ? CollegeNight(home, Today, null, "", false) : Regional(home);
    }

    /// <summary>The broadcast's look for a game, on the floor it's played on.</summary>
    public BroadcastPackage PackageFor(BroadcastNight n, College.ArenaDress dress, Team home)
    {
        bool real = RealWorld.RealWorldData.IsReal(League), top = League.Teams.Contains(home);
        string arena = !real ? "" : (top ? RealWorld.RealWorldData.Teams.FirstOrDefault(r => r.Abbr == home.Abbreviation && r.City == home.City)?.Arena : null) ?? RealClubs.ArenaOf(home) ?? "";
        int titles = top ? League.History.Count(h => h.ChampionTeamId == home.Id) : 0;
        if (top && real && RealWorld.RealWorldData.Teams.Any(r => r.Abbr == home.Abbreviation && r.City == home.City)) titles += RealWorld.RealWorldData.Titles(home.Abbreviation);
        return BroadcastPackage.For(n, dress, home, arena, titles);
    }

    /// <summary>The look of one of your club's games, played or to come (the box score's banner).</summary>
    public BroadcastPackage PackageOf(MyGame g)
    {
        var (home, away) = g.Home ? (HumanTeam, g.Opponent) : (g.Opponent, HumanTeam);
        var n = BroadcastFor(g);
        var dress = InCollege ? College.ArenaDress.For(home, World.College!.GamesOf(HumanTeam.Id).FirstOrDefault(x => x.Date == g.Date && (x.HomeId == home.Id || x.HomeId == away.Id)), away, World.College)
            : College.ArenaDress.ForPro(home, away, Names.Brand.TopShort, cup: n.Kind == BroadcastKind.Event ? g.Competition : null);
        return PackageFor(n, dress, home);
    }

    /// <summary>The look of a played national-team game (review: its box score wore HSN's after a night on the event's feed), or null.</summary>
    public static BroadcastPackage? NationalPackage(Team home, Team away)
    {
        if (home.Division != "FIBA" || away.Division != "FIBA") return null;
        var o = Broadcasters.Current.National("international")[0];
        return BroadcastPackage.For(new(BroadcastKind.Event, o, "FIBA", o.Code), College.ArenaDress.ForPro(home, away, "FIBA", cup: "FIBA"), home);
    }

    /// <summary>The country whose holidays a home club keeps: its own in a league across borders, else its league's.</summary>
    internal static string CountryOf(Team home, string league) => home.City switch
    {
        "Toronto" => "Canada",
        "Monaco" or "New Zealand" => home.City,   // a club in a neighbour's league
        "Dubai" => "United Arab Emirates",   // its roster is drawn as a Serbian club's
        _ => league == "USA" ? "USA" : RealClubs.Of(home)?.Country is { Length: > 0 } own ? own : league,
    };

    /// <summary>The holiday one of your club's games wears, or null: a regular-season game on a day the home club's country keeps.
    /// A playoff, a cup game and an event keep their own look. The same answer as <see cref="BroadcastFor"/>'s, without
    /// working out the channel (the Schedule asks for every game).</summary>
    public HolidayLook? HolidayOf(MyGame g)
    {
        var home = g.Home ? HumanTeam : g.Opponent;
        if (InCollege) return g.Group is ScheduleFilter.Conference or ScheduleFilter.NonConference ? HolidayLook.On(g.Date) : null;
        if (g.Stage != ScheduleFilter.Regular || g.Competition == NbaCup.Name) return null;
        if (g.Competition == League.Name) return HolidayLook.On(g.Date, CountryOf(home, "USA"));
        var p = World.Competitions.FirstOrDefault(c => c.Profile.Name == g.Competition)?.Profile;
        return p == null || p.Kind == CompetitionKind.Continental ? null : HolidayLook.On(g.Date, CountryOf(home, UsaPyramid.IsPyramid(p.Key) ? "USA" : p.Country));
    }

    private static BroadcastNight Regional(Team home)
    {
        var o = Broadcasters.Current.RegionalOf(home);
        return new(BroadcastKind.Regional, o, $"{o.Name} · {(home.Name.Length > 0 ? home.Name : home.City)} Live".ToUpperInvariant(), o.Code.ToUpperInvariant());
    }

    private static BroadcastNight National(string key, DateOnly d, string fallback, BroadcastOutlet? outlet = null)
    {
        var o = outlet ?? Broadcasters.Current.NationalOn(key, d);
        string show = o.Show(d);
        return new(BroadcastKind.National, o, $"{o.Code} {(show.Length > 0 && outlet == null ? show : fallback)}".ToUpperInvariant(), o.Code.ToUpperInvariant());
    }

    private static BroadcastNight Festive(string key, HolidayLook h)
    {
        var o = Broadcasters.Current.National(key)[0];
        return new(BroadcastKind.Holiday, o, $"{o.Code.ToUpperInvariant()} {h.Name}", h.Name, Holiday: h);
    }

    private static BroadcastNight CupBroadcast(DateOnly d, string round, string? name = null)
    {
        var o = Broadcasters.Current.National("top")[0];
        string cup = (name ?? NbaCup.Name).ToUpperInvariant();
        return new(BroadcastKind.Cup, o, $"{cup} · {round.ToUpperInvariant()}", cup, round.ToUpperInvariant(), Title: cup);
    }

    private BroadcastNight TopNight(Team home, Team away, DateOnly d, string stage)
    {
        if (stage == NbaCup.Name) return CupBroadcast(d, CupGroupNight(home, away, d)?.Group.Name ?? "Group play");
        string league = Names.Brand.TopShort.ToUpperInvariant();
        if (stage != ScheduleFilter.Regular) return Knockout("top", league, home, away, d, stage, SeriesBefore(home, away, d, stage));
        var h = HolidayLook.On(d, CountryOf(home, "USA"));
        if (h is { Marquee: true }) return Festive("top", h);
        var night = d == OpeningNight && Spotlit(TopSlate(d), home, away) ? National("top", d, "Opening Night", Broadcasters.Current.National("top")[0])
            : Weekend(d) && Spotlit(TopSlate(d), home, away) ? National("top", d, $"{Names.Brand.TopShort} Basketball") : Regional(home);
        return h != null ? night.For(h) : night;
    }

    private BroadcastNight WorldNight(WorldCompetition comp, Team home, Team away, DateOnly d, string stage)
    {
        var p = comp.Profile;
        if (p.Kind == CompetitionKind.Continental)
        {
            var o = Broadcasters.Current.National("continental")[0];
            // K82 (run 503): a continental series carries its game and score on the bug, as the domestic playoffs do
            // ("EUROLEAGUE · QUARTER-FINALS · GAME 4 · RMA LEAD 2-1"; it read only the round).
            string round = stage;
            if (stage != CompetitionSeason.RegularSeason && WorldSeriesBefore(comp, home, away, d) is { Need: > 1 } cs)
                round = string.Join(" · ", new[] { stage, $"Game {cs.Home + cs.Away + 1}" }.Concat(SeriesWords(cs, home, away)));
            return new(BroadcastKind.Event, o, $"{p.Name} · {round}".ToUpperInvariant(), o.Code.ToUpperInvariant(), round.ToUpperInvariant(), Title: p.Name.ToUpperInvariant());
        }
        bool usa = UsaPyramid.IsPyramid(p.Key);
        string key = usa ? "usa" : p.Country.Length > 0 ? p.Country : p.Short;   // a league across borders (the ABA League) goes by its own name
        if (stage != CompetitionSeason.RegularSeason)
            return Knockout(key, p.Short.ToUpperInvariant(), home, away, d, stage, WorldSeriesBefore(comp, home, away, d));
        var h = HolidayLook.On(d, CountryOf(home, usa ? "USA" : p.Country));
        if (h is { Marquee: true }) return Festive(key, h);
        var night = Weekend(d) && Spotlit(Slate(comp, d), home, away) ? National(key, d, p.Name) : UsaPyramid.BelowSecondTier(p.Key) ? Stream(home, p) : Regional(home);
        return h != null ? night.For(h) : night;
    }

    /// <summary>L10 (run 494, USA depth plan): a lower league's game (tiers 3–5) that no national channel takes is on the home
    /// club's own stream: "MILWAUKEE HOOPS STREAM · ABA", in a smaller, plainer look (<see cref="BroadcastNight.Small"/>).</summary>
    private static BroadcastNight Stream(Team home, CompetitionProfile p)
    {
        var o = Broadcasters.Current.LocalOf(home);
        return new(BroadcastKind.Regional, o, $"{o.Name} · {p.Short}".ToUpperInvariant(), o.Code.ToUpperInvariant(), Small: true);
    }

    private static BroadcastNight CollegeNight(Team home, DateOnly d, string? ev, string stage, bool big, string? conf)
    {
        if (ev != null)
        {
            var o = Broadcasters.Current.National("college")[0];
            string round = stage is "" or "Regular season" ? "" : stage.ToUpperInvariant(), title = ev.ToUpperInvariant();
            return new(BroadcastKind.Event, o, round.Length > 0 ? $"{title} · {round}" : title, o.Code.ToUpperInvariant(), round, Title: title);
        }
        // A holiday doesn't put a small campus game on national TV: it wears the day on its usual channel.
        var h = HolidayLook.On(d);
        if (big && h is { Marquee: true }) return Festive("college", h);
        BroadcastNight night;
        if (big) night = National("college", d, "College Basketball");
        else if (conf == null) night = Regional(home);
        else
        {
            var c = Broadcasters.Current.ConferenceOf(conf);
            night = new(BroadcastKind.Regional, c, $"{c.Name} · {home.City}".ToUpperInvariant(), c.Code.ToUpperInvariant());
        }
        return h != null ? night.For(h) : night;
    }
    private BroadcastNight CollegeNight(Team home, DateOnly d, string? ev, string stage, bool big) =>
        CollegeNight(home, d, ev, stage, big, World.College!.ConferenceOf.TryGetValue(home.Id, out var k) ? College.CollegeWorld.Conferences.FirstOrDefault(c => c.Key == k)?.Short : null);

    /// <summary>A playoff game: national, in black and gold. The channel that owns the night has it; the finals are the lead's.
    /// The third-place tournament is national, but it isn't the playoffs (H269).</summary>
    private static BroadcastNight Knockout(string key, string league, Team home, Team away, DateOnly d, string stage, (int Home, int Away, int Need)? score)
    {
        bool third = Postseason.IsThirdPlace(stage), up = UsaPyramid.IsPromotion(stage);
        bool finals = !third && !up && stage is "Finals" or "Final" or "Grand Final";
        var o = finals ? Broadcasters.Current.National(key)[0] : Broadcasters.Current.NationalOn(key, d);
        var parts = new List<string>();
        if (!finals || score is { Need: 1 }) parts.Add(stage);
        string game = "";
        if (score is { Need: > 1 } s)
        {
            game = $"Game {s.Home + s.Away + 1}"; parts.Add(game);
            parts.AddRange(SeriesWords(s, home, away));
        }
        string line = string.Join(" · ", parts).ToUpperInvariant();
        string title = third || up ? league : $"{league} {(finals ? "FINALS" : "PLAYOFFS")}";
        return new(third || up ? BroadcastKind.National : BroadcastKind.Playoffs, o, line.Length > 0 ? $"{title} · {line}" : title, (game.Length > 0 ? game : o.Code).ToUpperInvariant(), line, Title: title);
    }

    /// <summary>"Series 2-2" or "RMA lead 2-1" (nothing before Game 1).</summary>
    private static IEnumerable<string> SeriesWords((int Home, int Away, int Need) s, Team home, Team away)
    {
        if (s.Home + s.Away > 0)
            yield return s.Home == s.Away ? $"Series {s.Home}-{s.Away}" : $"{(s.Home > s.Away ? home : away).Abbreviation} lead {Math.Max(s.Home, s.Away)}-{Math.Min(s.Home, s.Away)}";
    }

    /// <summary>A world competition's series score before a day's game (a league's playoffs or a continental cup's), or null.</summary>
    private static (int Home, int Away, int Need)? WorldSeriesBefore(WorldCompetition comp, Team home, Team away, DateOnly d)
    {
        if (comp.Season.Fixtures.FirstOrDefault(f => f.Date == d && f.SeriesId != null && f.HomeId == home.Id && f.AwayId == away.Id) is not { } fx
            || comp.Season.Series.FirstOrDefault(x => x.Id == fx.SeriesId) is not { } se) return null;
        var before = comp.Season.Fixtures.Where(f => f.SeriesId == se.Id && f.Played && f.Date < d).ToList();
        return (before.Count(f => f.WinnerId == home.Id), before.Count(f => f.WinnerId == away.Id), se.WinsNeeded);
    }

    /// <summary>The series' score before a day's game, from the top league's bracket.</summary>
    private (int, int, int)? SeriesBefore(Team home, Team away, DateOnly d, string round)
    {
        var se = PlayoffSeries.FirstOrDefault(x => x.Round == round && (x.Higher == home && x.Lower == away || x.Higher == away && x.Lower == home));
        if (se == null) return null;
        var before = se.Games.Where(g => g.Date < d).ToList();
        return (before.Count(g => g.Winner.Team == home), before.Count(g => g.Winner.Team == away), se.WinsNeeded);
    }

    private static bool Weekend(DateOnly d) => d.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>The night's games with each one's spotlight score, best first.</summary>
    private List<(int Home, int Away, double Score)> TopSlate(DateOnly d)
    {
        var last = League.History.Where(h => h.Season < League.Season && h.Records.Count > 0).MaxBy(h => h.Season);
        var won = new Dictionary<int, (int W, int G)>();
        void Add(int id, bool w) { var x = won.GetValueOrDefault(id); won[id] = (x.W + (w ? 1 : 0), x.G + 1); }
        foreach (var g in Schedule.Where(g => g.Date < d))
            if (Results.TryGetValue(g.Index, out var r)) { Add(g.Home.Id, r.Winner.Team == g.Home); Add(g.Away.Id, r.Winner.Team == g.Away); }
        double Draw(Team t)
        {
            var old = last?.Records.FirstOrDefault(r => r.teamId == t.Id) ?? default;
            return SpotlightDraw(won.GetValueOrDefault(t.Id), old.wins + old.losses > 0 ? (double)old.wins / (old.wins + old.losses) : null, t.Money.FanBase);
        }
        return Schedule.Where(g => g.Date == d).Select(g => (g.Home.Id, g.Away.Id, Draw(g.Home) + Draw(g.Away))).OrderByDescending(x => x.Item3).ThenBy(x => x.Item1).ToList();
    }

    private static List<(int Home, int Away, double Score)> Slate(WorldCompetition comp, DateOnly d, Func<int, double>? fans = null)
    {
        var won = new Dictionary<int, (int W, int G)>();
        void Add(int id, bool w) { var x = won.GetValueOrDefault(id); won[id] = (x.W + (w ? 1 : 0), x.G + 1); }
        foreach (var f in comp.Season.Fixtures.Where(f => f.Played && f.Date < d && f.Stage == CompetitionSeason.RegularSeason)) { Add(f.HomeId, f.WinnerId == f.HomeId); Add(f.AwayId, f.WinnerId == f.AwayId); }
        double Draw(int id) => SpotlightDraw(won.GetValueOrDefault(id), null, fans?.Invoke(id) ?? 50);
        return comp.Season.Fixtures.Where(f => f.Date == d && f.Stage == CompetitionSeason.RegularSeason).Select(f => (f.HomeId, f.AwayId, Draw(f.HomeId) + Draw(f.AwayId))).OrderByDescending(x => x.Item3).ThenBy(x => x.Item1).ToList();
    }
    private List<(int Home, int Away, double Score)> Slate(WorldCompetition comp, DateOnly d) => Slate(comp, d, id => FindTeam(id)?.Money.FanBase ?? 50);

    /// <summary>How big a draw a club is, 0–1: its record so far, leaning on last season and its fan base until it has played.</summary>
    public static double SpotlightDraw((int W, int G) now, double? lastSeason, double fanBase)
    {
        double fans = Math.Clamp(fanBase, 0, 100) / 100, prior = lastSeason is { } l ? 0.6 * l + 0.4 * fans : fans;
        return 0.8 * (now.W + 12 * prior) / (now.G + 12) + 0.2 * fans;
    }

    private static bool Spotlit(List<(int Home, int Away, double Score)> slate, Team home, Team away) =>
        slate.Take(slate.Count >= BigSlate ? 2 : 1).Any(x => x.Home == home.Id && x.Away == away.Id);
}
