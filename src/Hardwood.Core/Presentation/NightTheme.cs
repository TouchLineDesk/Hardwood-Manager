using Hardwood.Core.College;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Core.Presentation;

/// <summary>What sort of night it is in the building.</summary>
public enum NightKind { Regular, Opener, Rivalry, WhiteOut, BlackOut, Cup, Playoffs, Final }

/// <summary>
/// Visual run V5 (`claude/danny-pixel-match-view-dec25.md`, PV3): the special nights of the pixel view, read from the real fixture: a final, the playoffs with the series' own score, a cup, a rivalry, the home opener, the one
/// white-out or black-out a club in the USA holds, and the days a country keeps. It decides shirts, signs, the floor's words and the board, and nothing else: no result, no attendance, no draw, nothing saved.
/// </summary>
public sealed record NightTheme(NightKind Kind)
{
    /// <summary>The night's name for the board ("PLAYOFFS · GAME 5"), or "".</summary>
    public string Title { get; init; } = "";
    /// <summary>The same in fewer letters, for a competition whose name is too long for a panel of the board.</summary>
    public string Short { get; init; } = "";
    /// <summary>The board's second line: the series' score ("SERIES TIED 2-2") or the round, or "".</summary>
    public string Score { get; init; } = "";
    /// <summary>The word painted on the floor's two wings, 10 letters at most, or "".</summary>
    public string Floor { get; init; } = "";
    /// <summary>What the home end holds up for it, ahead of its other signs.</summary>
    public IReadOnlyList<string> Signs { get; init; } = Array.Empty<string>();
    /// <summary>A trophy is played for tonight, or can be won.</summary>
    public bool Trophy { get; init; }
    /// <summary>How much of the crowd is in a red winter hat, 0 to 1: the days round Christmas, where the home club's country keeps it.</summary>
    public double Hats { get; init; }
    /// <summary>Visual run V17: the holiday kept tonight, when it is one to celebrate; null on any other night, on a day of remembrance, and in a cup or the playoffs.</summary>
    public HolidayLook? Day { get; init; }

    public static readonly NightTheme Plain = new(NightKind.Regular);

    /// <param name="ours">The home club's season, in date order: the day, the other side, whether it is at home, whether it is the league's own regular season, and its place in the fixture list as it was drawn up.</param>
    internal static NightTheme For(GameSession s, Team home, Team away, CollegeGame? game, bool neutral, bool rival, IReadOnlyList<(DateOnly On, Team? Opp, bool Home, bool League, int Index)> ours)
    {
        var night = Occasion(s, home, away, game, neutral, rival, ours);
        if (neutral || night.Kind is NightKind.Final or NightKind.Playoffs or NightKind.Cup) return night;
        // The day itself: only on a regular night (a playoff, a cup and an event keep their own look, as on the broadcast).
        string country = CountryOf(s, home); var day = s.MyGames().FirstOrDefault(g => g.Date == s.Today && (g.Opponent == home || g.Opponent == away)) is { } mine ? s.HolidayOf(mine) : null;
        double hats = Winter(s.Today, country);
        var signs = night.Signs.Concat(DaySigns(day, hats)).ToList();
        return night with { Day = day != null && Party(day) ? day : null, Hats = hats, Signs = signs, Title = night.Title.Length > 0 || day == null || !Party(day) ? night.Title : day.Greeting, Floor = night.Floor.Length > 0 || day == null ? night.Floor : Word(day) };
    }

    private static NightTheme Occasion(GameSession s, Team home, Team away, CollegeGame? game, bool neutral, bool rival, IReadOnlyList<(DateOnly On, Team? Opp, bool Home, bool League, int Index)> ours)
    {
        // A national side's night.
        if (s.LiveNational is { } nat)
            return s.LiveTournamentTitle is { } tour ? RivalryRules.IsFinal(nat.Group) ? Final($"{tour} FINAL", "FINAL") with { Short = "THE FINAL" } : new(NightKind.Cup) { Title = tour, Short = tour.Replace("FIBA ", "").Replace("Basketball ", "") } : new(NightKind.Cup) { Title = "FIBA QUALIFIERS", Floor = "QUALIFIERS" };
        if (game?.Event is { } ev && s.World.College is { } cw)
        {
            if (ev == CollegeWorld.Madness)
                return game.Round >= 6 ? Final("NATIONAL CHAMPIONSHIP", "FINAL", "ONE MORE|WIN") : new(NightKind.Playoffs) { Title = game.Round == 5 ? "NATIONAL SEMIFINAL" : CollegeWorld.RoundName(game.Round), Floor = "", Signs = Knockout };
            string round = cw.EventRound(game);
            if (game.Stage == "Conference tournament") return round == "Final" ? Final($"{ev} FINAL", "FINAL", "ONE MORE|WIN") with { Short = $"{ev.Replace(" tournament", "")} FINAL" } : new(NightKind.Playoffs) { Title = ev, Short = ev.Replace(" tournament", ""), Score = round };   // (no "go home": a good side that loses here may still dance)
            if (ev == CollegeWorld.Nit) return game.Round >= 4 ? Final("NIT FINAL", "FINAL", "ONE MORE|WIN") : new(NightKind.Playoffs) { Title = "NIT", Score = CollegeWorld.NitRoundName(game.Round), Signs = Knockout };
            return game.IsNeutral() ? new(NightKind.Cup) { Title = ev } : Campus(s, home, away, rival, ours);
        }
        // A series: its game, its score, and what tonight can do.
        if (s.LiveSeriesAtTip(home, away) is { } se) return Postseason.IsThirdPlace(se.Round) ? Third(se.Round, se.Game, se.HomeWins, se.AwayWins, se.Need, home.Abbreviation, away.Abbreviation) : Series(se.Title ? NightKind.Final : NightKind.Playoffs, se.Round, se.Game, se.HomeWins, se.AwayWins, se.Need, home.Abbreviation, away.Abbreviation);
        if (s.LiveSeries is { } one) return Postseason.IsThirdPlace(one.Round) ? new(NightKind.Cup) { Title = "3RD PLACE", Floor = "3RD PLACE" } : RivalryRules.IsPlayIn(one.Round) ? new(NightKind.Playoffs) { Title = one.Round, Floor = "PLAY-IN", Signs = GoesHome(one.Round) ? Knockout : Array.Empty<string>() } : new(NightKind.Playoffs) { Title = one.Round, Floor = "PLAYOFFS", Signs = Knockout };
        if (s.LiveCup is { } tie) return RivalryRules.IsFinal(tie.Round) ? Final($"{NbaCup.Name} {tie.Round}", "CUP FINAL") : new(NightKind.Cup) { Title = NbaCup.Name, Score = tie.Round, Floor = "CUP NIGHT", Signs = Knockout };
        if (s.LiveNationalCup is { } nt) return RivalryRules.IsFinal(NationalCup.Rounds[nt.Round]) ? Final($"{NationalCup.Name} FINAL", "CUP FINAL") : new(NightKind.Cup) { Title = NationalCup.Name, Score = NationalCup.Rounds[nt.Round], Floor = "CUP NIGHT", Signs = Knockout };
        // A league abroad or the pyramid, or a continental night: the fixture's own stage.
        if (s.World.FixturesOf(home.Id).FirstOrDefault(x => x.fixture.Date == s.Today && (x.fixture.AwayId == away.Id || x.fixture.HomeId == away.Id)) is { comp: { } comp } w)
        {
            string stage = w.fixture.Stage; bool league = stage == CompetitionSeason.RegularSeason;
            if (comp.Profile.Kind == CompetitionKind.Continental) return !league && RivalryRules.IsFinal(stage) ? Final($"{comp.Profile.Name} FINAL", "FINAL") with { Short = $"{comp.Profile.Short} FINAL" } : new(NightKind.Cup) { Title = comp.Profile.Name, Short = comp.Profile.Short, Score = league ? "" : stage };
            if (!league) return Postseason.IsThirdPlace(stage) ? new(NightKind.Cup) { Title = "3RD PLACE", Floor = "3RD PLACE" } : RivalryRules.IsFinal(stage) ? Final($"{comp.Profile.Short} FINAL", "FINAL") : new(NightKind.Playoffs) { Title = "PLAYOFFS", Score = stage, Floor = "PLAYOFFS", Signs = GoesHome(stage) ? Knockout : Array.Empty<string>() };
        }
        if (s.InNabl && s.CupGroupNight(home, away, s.Today) is { } group) return new(NightKind.Cup) { Title = NbaCup.Name, Score = group.Group.Name, Floor = "CUP NIGHT" };
        return neutral ? Plain : Campus(s, home, away, rival, ours);
    }

    private static readonly string[] Knockout = { "WIN OR|GO HOME" };
    /// <summary>Whether losing a single game ends it: not in the first play-in game (7 against 8), whose loser plays again.</summary>
    public static bool GoesHome(string round) => !round.Contains("7/8", StringComparison.Ordinal);
    /// <summary>The third-place series: its own games and score, but nobody's playoffs and no trophy.</summary>
    public static NightTheme Third(string round, int game, int homeWins, int awayWins, int need, string homeCode, string awayCode)
    {
        var t = Series(NightKind.Playoffs, round, game, homeWins, awayWins, need, homeCode, awayCode);
        return t with { Kind = NightKind.Cup, Title = $"3RD PLACE · GAME {game}", Floor = "3RD PLACE", Signs = t.Signs.Where(x => x != "PLAYOFFS|BABY").ToList() };
    }
    private static NightTheme Final(string title, string floor, params string[] signs) => new(NightKind.Final) { Title = title, Floor = floor, Trophy = true, Signs = signs.Append("BRING IT|HOME").ToArray() };

    /// <summary>A playoff game's night: whoever can finish it or go out tonight is what the results say.</summary>
    public static NightTheme Series(NightKind kind, string round, int game, int homeWins, int awayWins, int need, string homeCode, string awayCode)
    {
        bool win = homeWins == need - 1, lose = awayWins == need - 1; var signs = new List<string>();
        if (win && lose) signs.Add("WINNER|TAKES ALL"); else if (win) signs.Add("ONE MORE|WIN"); else if (lose) signs.Add("WIN OR|GO HOME");
        signs.Add(kind == NightKind.Final ? "BRING IT|HOME" : "PLAYOFFS|BABY");
        return new(kind)
        {
            Title = $"{(kind == NightKind.Final ? "FINALS" : "PLAYOFFS")} · GAME {game}", Score = homeWins + awayWins == 0 ? round : homeWins == awayWins ? $"SERIES TIED {homeWins}-{awayWins}" : homeWins > awayWins ? $"{homeCode} LEAD {homeWins}-{awayWins}" : $"{awayCode} LEAD {awayWins}-{homeWins}",
            Floor = kind == NightKind.Final ? "FINALS" : "PLAYOFFS", Signs = signs, Trophy = kind == NightKind.Final && (win || lose),
        };
    }

    /// <summary>An ordinary home night of the league season, or a special one.</summary>
    private static NightTheme Campus(GameSession s, Team home, Team away, bool rival, IReadOnlyList<(DateOnly On, Team? Opp, bool Home, bool League, int Index)> ours)
    {
        if (OutNight(s, home, ours) == s.Today)
            return WearsBlack(home) ? new(NightKind.BlackOut) { Title = "BLACK OUT", Floor = "BLACK OUT", Signs = new[] { "LIGHTS|OUT", "BLACK|OUT" } } : new(NightKind.WhiteOut) { Title = "WHITE OUT", Floor = "WHITE OUT", Signs = new[] { "WHITE|OUT", "SO LOUD" } };
        if (rival) return new(NightKind.Rivalry) { Title = "RIVALRY NIGHT", Floor = "RIVALRY" };
        return ours.FirstOrDefault(g => g.Home && g.League) is { Opp: not null } first && first.On == s.Today ? new(NightKind.Opener) { Title = "HOME OPENER", Floor = "OPENER", Signs = new[] { "WE'RE|BACK" } } : Plain;
    }

    /// <summary>
    /// The one night a season a college or a club of the USA's leagues asks everybody to dress alike: its biggest home game of the second half, before the last weeks (in college from January), a rival first, then the school with the longest tradition (in the pros the biggest
    /// house). Chosen by a game's place in the fixture list, not its day: an NBA game can be given another day for a cup tie, and then the night goes with it.
    /// </summary>
    internal static DateOnly? OutNight(GameSession s, Team home, IReadOnlyList<(DateOnly On, Team? Opp, bool Home, bool League, int Index)> ours)
    {
        if (s.World.College is { } cw && cw.Programs.Contains(home))
            return cw.GamesOf(home.Id).Where(g => g.HomeId == home.Id && !g.IsNeutral() && CollegeWorld.IsRegularSeason(g) && g.Date.Month is 1 or 2 or 3)
                .OrderByDescending(g => (cw.RivalryOf(home.Id, g.AwayId) != null ? 1000 : 0) + cw.Tradition.GetValueOrDefault(g.AwayId)).ThenBy(g => g.Date).Select(g => (DateOnly?)g.Date).FirstOrDefault();
        if (!s.League.Teams.Contains(home) && s.PyramidLevelOf(home) <= 0) return null;
        return ours.Where(g => g.Home && g.League && g.Opp != null && g.Index >= 0).OrderBy(g => g.Index).ToList() is { Count: > 3 } all ? all.Skip(all.Count * 11 / 20).Take(all.Count * 7 / 20)
            .OrderByDescending(g => (s.DerbyOf(home, g.Opp!) != null ? 1_000_000 : 0) + g.Opp!.ArenaCapacity).ThenBy(g => g.Index).Select(g => (DateOnly?)g.On).FirstOrDefault() : null;
    }

    /// <summary>A club in dark colours may choose black; everybody else wears white.</summary>
    public static bool WearsBlack(Team t) => ClubIdentity.Luma(t.PrimaryColor) is var l && (l < 0.1 || l < 0.35 && ClubIdentity.Pick(t, "blackout", 3) == 0);

    private static string CountryOf(GameSession s, Team home) => s.IsCollegeProgram(home) || s.League.Teams.Contains(home) || s.PyramidLevelOf(home) > 0 ? GameSession.CountryOf(home, "USA") : GameSession.CountryOf(home, s.World.LeagueOf(home)?.Profile.Country ?? "");

    /// <summary>The red hats: a few in the ten days before a country's Christmas and the day after, most of the house on the day.</summary>
    public static double Winter(DateOnly on, string country)
    {
        for (int ahead = -1; ahead <= 10; ahead++) if (HolidayLook.On(on.AddDays(ahead), country) is { Motif: "snow" }) return ahead == 0 ? 0.6 : 0.22;
        return 0;
    }

    /// <summary>A day to celebrate, whose greeting goes on the board among the advertisements; a day of remembrance's doesn't.</summary>
    public static bool Party(HolidayLook h) => Word(h).Length > 0 || h.Greeting.StartsWith("HAPPY ", StringComparison.Ordinal) || h.Greeting.StartsWith("MERRY ", StringComparison.Ordinal) || h.Greeting.StartsWith("BUON", StringComparison.Ordinal);
    /// <summary>A day's word for the floor. A day of remembrance has none: it is no party.</summary>
    private static string Word(HolidayLook h) => h.Motif switch { "snow" => "HOLIDAYS", "leaf" => "THANKS", "pumpkin" => "HALLOWEEN", "heart" => "FEB 14", "clover" => "MARCH 17", "lantern" => "NEW YEAR", "star" when h.Greeting == "HAPPY NEW YEAR" => "NEW YEAR", _ => "" };
    private static IEnumerable<string> DaySigns(HolidayLook? h, double hats)
    {
        if (hats > 0) { yield return "HO HO|HOOPS"; if (h != null) yield return "ALL I WANT|IS A WIN"; yield break; }
        string sign = h?.Motif switch { "leaf" => "THANKFUL|FOR HOOPS", "pumpkin" => "TRICK OR|THREES", "heart" => "WE LOVE|THIS TEAM", "clover" => "LUCKY|US", "lantern" => "NEW YEAR|SAME US", "star" when h.Greeting == "HAPPY NEW YEAR" => "NEW YEAR|SAME US", _ => "" };
        if (sign.Length > 0) yield return sign;
    }
}
