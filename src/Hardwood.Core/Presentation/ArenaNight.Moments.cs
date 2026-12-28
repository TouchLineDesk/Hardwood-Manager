using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Names;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Core.Presentation;

/// <summary>A title the home club won last season, for the cloth it raises on opening night: "NBA" over "CHAMPIONS" over "2026-27".</summary>
public sealed record TitleWon(string Event, string Word, string Season);

/// <summary>A man on the visitors' side who was one of the home club's own until last season, on his first visit since.</summary>
/// <param name="Games">League games he played for the home club, this season's before he was sold included.</param>
public sealed record Comeback(Player Who, int Games);

/// <summary>
/// Visual run V10 (`claude/danny-pixel-match-view-dec25.md`, PV8): the big moments of the pixel view, read from the fixture and the books: whether the fives are introduced tonight, the banner raised on opening night, the seniors
/// honoured, a former star's return, and what each side wins if it wins tonight. Nothing here is drawn at random, changes the game or is saved.
/// </summary>
public sealed partial record ArenaNight
{
    /// <summary>A night the two fives are introduced on: a rivalry, a cup, the playoffs or the home opener. Regular nights start right away.</summary>
    public bool Lineups { get; init; }
    /// <summary>What goes up before the home opener, the biggest first.</summary>
    public IReadOnlyList<TitleWon> Raise { get; init; } = Array.Empty<TitleWon>();
    /// <summary>The home side's players in their last season, before a college's last home game.</summary>
    public IReadOnlyList<Player> Seniors { get; init; } = Array.Empty<Player>();
    public Comeback? Back { get; init; }
    /// <summary>What the side has won if it wins tonight ("NBA CHAMPIONS"), or "": nothing is settled tonight, or not for it.</summary>
    public string HomePrize { get; init; } = "";
    public string AwayPrize { get; init; } = "";

    /// <summary>The most cloths raised in one night, and the most seniors the floor has room for in a row.</summary>
    public const int RaiseMost = 3, SeniorsMost = 8;
    /// <summary>What makes a man one of the club's own: games for it in the top league (about two seasons), with a star's honours or a long stay; in the books of a smaller club, games and points a game.</summary>
    public const int OwnGames = 150, LongStay = 400, BookGames = 60; public const double BookPoints = 12;

    private ArenaNight WithMoments(GameSession s, Team home, Team away, CollegeGame? game, bool college, bool nation, bool neutral, bool rival, List<Line> ours)
    {
        var (h, a) = PrizesOf(s, home, away, game, college, nation); bool own = !neutral && !nation;
        return this with
        {
            Lineups = Introduces(s, home, away, game, college, rival), HomePrize = h, AwayPrize = a,
            Raise = own && ours.FirstOrDefault(g => g.Home && !g.Neutral && g.League) is { Opp: not null } first && first.On == s.Today ? TitlesOf(s, home, college) : Array.Empty<TitleWon>(),
            Seniors = own && college && game != null && s.World.College is { } cw && ReferenceEquals(cw.LastHomeGame(home.Id), game) ? cw.FinalYear(home).Take(SeniorsMost).ToList() : Array.Empty<Player>(),
            Back = own && !college ? ComebackOf(s, home, away, ours) : null,
        };
    }

    private bool Introduces(GameSession s, Team home, Team away, CollegeGame? game, bool college, bool rival)
    {
        if (rival || Theme.Kind is NightKind.Playoffs or NightKind.Final or NightKind.Opener) return true;
        if (Theme.Kind != NightKind.Cup) return false;
        // The long league phase of a continental cup is a club's ordinary week, and so is a college's early event.
        if (college) return false;
        return s.LiveCompetition?.Kind != CompetitionKind.Continental || !s.World.FixturesOf(home.Id).Any(x => x.fixture.Date == s.Today && (x.fixture.AwayId == away.Id || x.fixture.HomeId == away.Id) && x.fixture.Stage == CompetitionSeason.RegularSeason);
    }

    /// <summary>What a win tonight wins, for each side. A promotion is no title.</summary>
    private static (string Home, string Away) PrizesOf(GameSession s, Team home, Team away, CollegeGame? game, bool college, bool nation)
    {
        (string, string) Both(string p) => (p.ToUpperInvariant(), p.ToUpperInvariant());
        if (nation) return s.LiveTournamentTitle is { } tour && RivalryRules.IsFinal(s.LiveNational!.Group) ? Both($"{tour} CHAMPIONS") : ("", "");
        if (college)
        {
            if (game?.Event is not { } ev || s.World.College is not { } cw) return ("", "");
            if (ev == CollegeWorld.Madness) return game.Round >= 6 ? Both("NATIONAL CHAMPIONS") : ("", "");
            if (ev == CollegeWorld.Nit) return game.Round >= 4 ? Both("NIT CHAMPIONS") : ("", "");
            return game.Stage == "Conference tournament" && cw.EventRound(game) == "Final" ? Both($"{ev.Replace(" tournament", "")} CHAMPIONS") : ("", "");
        }
        if (s.LiveSeriesAtTip(home, away) is { } se)
        {
            if (!se.Title || se.Promotion != null || Postseason.IsThirdPlace(se.Round)) return ("", "");
            string won = $"{(s.LiveSeries != null ? Brand.TopShort : s.LiveCompetition?.Short ?? "LEAGUE")} CHAMPIONS".ToUpperInvariant();
            return (se.HomeWins == se.Need - 1 ? won : "", se.AwayWins == se.Need - 1 ? won : "");
        }
        return s.OneGameTonight(home, away) is { Title: true } one ? Both(one.IsCup ? $"{one.Event} WINNERS" : $"{s.LiveCompetition?.Short ?? one.Event} CHAMPIONS") : ("", "");
    }

    /// <summary>The titles of the season before this one: the national title; the league, then the cups. (The game keeps no record of last year's conference tournaments, so a college raises none for one.)</summary>
    private static List<TitleWon> TitlesOf(GameSession s, Team home, bool college)
    {
        int last = (college ? s.World.College!.Season.Year : s.League.Season) - 1; string season = Almanac.SeasonLabel(last); var x = new List<TitleWon>();
        if (college) { if (s.World.College!.PastOf(home).TitleYears.Contains(last + 1)) x.Add(new("NATIONAL", "CHAMPIONS", season)); return x; }
        if (s.League.Teams.Contains(home) && Eras.ProTitleYears(s, home).Contains(last + 1)) x.Add(new(Brand.TopShort, "CHAMPIONS", season));
        foreach (var c in s.World.Competitions.OrderBy(c => c.Profile.Kind == CompetitionKind.Domestic ? 0 : 1).ThenBy(c => c.Key, StringComparer.Ordinal))
            if (c.History.Any(r => r.Season == last && r.ChampionId == home.Id)) x.Add(new(c.Profile.Short, "CHAMPIONS", season));
        if (s.League.Cup.Winners.Any(w => w.Season == last && w.WinnerId == home.Id)) x.Add(new(NbaCup.Name, "WINNERS", season));
        if (s.League.NationalCup.Winners.Any(w => w.Season == last && w.WinnerId == home.Id)) x.Add(new(NationalCup.Name, "WINNERS", season));
        return x.Select(t => t with { Event = t.Event.ToUpperInvariant() }).Take(RaiseMost).ToList();
    }

    /// <summary>The visitors' man who was a star of the home club's and left it since last season, the first time he is back: the one with the most games here.</summary>
    private static Comeback? ComebackOf(GameSession s, Team home, Team away, List<Line> ours)
    {
        s.League.Honours.Clubs.TryGetValue(home.Id, out var book); bool top = s.League.Teams.Contains(home); var found = new List<Comeback>();
        foreach (var p in away.Available(s.Today))
        {
            int games = 0;
            if (top) { if (s.League.Careers.TryGetValue(p.Id, out var c) && c.GamesByTeam.TryGetValue(home.Id, out int here) && here >= OwnGames && (c.AllStars + c.AllLeague + c.Mvps + c.FinalsMvps > 0 || here >= LongStay)) games = here; }
            else if (book?.Men.TryGetValue(p.Id, out var m) == true && m.Games >= BookGames && (double)m.Points / m.Games >= BookPoints) games = m.Games;
            if (games > 0 && LeftOn(s, p, home, book) is { } left && !ours.Any(g => g.Home && g.Opp?.Id == away.Id && g.On < s.Today && g.On > left))
                // (The career book counts whole seasons: one sold in the middle of this one has played for them in it too.)
                found.Add(new(p, games + (top && left != DateOnly.MinValue ? s.Results.Values.Count(x => (x.Home.Team == home ? x.Home : x.Away.Team == home ? x.Away : null)?.Lines.Any(l => l.Player == p && l.Seconds > 0) == true) : 0)));
        }
        return found.OrderByDescending(f => f.Games).ThenBy(f => f.Who.Id).FirstOrDefault();
    }

    /// <summary>When he left the club, if it was since last season (a summer's move: before anything this season); null when he left it longer ago, or the game no longer knows. (Last season's squads are kept in a save for the first
    /// month only; after that a career loaded again knows the sales, and the clubs outside the NBA their own men.)</summary>
    private static DateOnly? LeftOn(GameSession s, Player p, Team club, ClubLegacy? book)
    {
        if (s.TransferLog.LastOrDefault(r => r.PlayerId == p.Id && r.FromTeamId == club.Id && r.Date > s.Today.AddDays(-365)) is { } sale) return sale.Date;
        bool was = book?.Men.TryGetValue(p.Id, out var m) == true && m.LastSeason == s.League.Season - 1
            || s.ClosingSquads is { } then && then.Season == s.League.Season - 1 && then.Clubs.Any(c => c.TeamId == club.Id && c.Players.Contains(p.Id))
            || s.League.History.Count == 0 && s.League.Season == RealPlayers.RookieYear && s.League.Teams.Contains(club) && RealPlayers.Lines.Any(l => l.Name == p.Name && l.PrevTeam == club.Abbreviation);
        return was ? DateOnly.MinValue : null;
    }
}
