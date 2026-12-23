using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.World;
using Ledger = Hardwood.Core.Season.MilestoneChase.Ledger;
using Chase = Hardwood.Core.Season.MilestoneChase.Chase;

namespace Hardwood.Core.Season;

/// <summary>Run 529: the milestone chase board's facts (<see cref="Season.MilestoneChase"/>). Read only.</summary>
public sealed partial class GameSession
{
    private sealed record GameAhead(DateOnly Date, Team? Opponent, bool Home);

    /// <summary>The round numbers within reach: yours first (the nearest leads), then the league's biggest. In college your program's
    /// only; below the NBA your own league's; abroad and out of work the NBA's, with your own wins while you have a job.</summary>
    public MilestoneChase MilestoneChase()
    {
        var mine = new List<Chase>(); var league = new List<Chase>();
        bool lower = Employed && !InCollege && !InNabl && World.LeagueOf(HumanTeam) is { } own && UsaPyramid.IsPyramid(own.Key);
        if (Employed && InCollege) mine.AddRange(CollegeChases());
        else if (lower)
        {
            var now = LowerSeasonLines();
            foreach (var t in World.LeagueOf(HumanTeam)!.Clubs) (t == HumanTeam ? mine : league).AddRange(LowerChases(t, now, t == HumanTeam));
        }
        else
            foreach (var t in League.Teams) (Employed && t == HumanTeam ? mine : league).AddRange(TopChases(t, Employed && t == HumanTeam));

        // The nearest first; a man out hurt after the men playing.
        mine = mine.OrderBy(x => x.OutUntil != null).ThenBy(x => x.NextSeason).ThenBy(x => x.Games).ThenByDescending(x => x.At).ThenBy(x => x.Player!.Id).ToList();
        league = league.OrderByDescending(x => Landmark(x)).ThenBy(x => x.OutUntil != null).ThenBy(x => x.NextSeason).ThenBy(x => x.Games).ThenBy(x => x.Player!.Id)
            .DistinctBy(x => x.Player!.Id).ToList();   // one chase a man around the league
        var you = WinsChase();
        var lead = mine.FirstOrDefault() ?? league.FirstOrDefault() ?? you;
        var rest = new List<Chase>();
        rest.AddRange(mine.Where(x => x != lead).Take(Season.MilestoneChase.Listed - (you != null && you != lead ? 1 : 0)));
        if (you != null && you != lead) rest.Add(you);
        rest.AddRange(league.Where(x => x != lead).Take(Season.MilestoneChase.Listed - rest.Count));
        Chase Placed(Chase x) => x with { Place = PlaceOf(x.Player?.Id ?? 0, x.Stat, x.At, x.In, null) };
        return new MilestoneChase(lead == null ? null : Placed(lead), rest.Select(Placed).ToList(), JustPassed(lower));
    }

    /// <summary>A mark the league talks about: the digest's own line for another club's player.</summary>
    private static bool Landmark(Chase x) => x.In == Ledger.Lower ? Season.LowerCareers.Landmark(x.Stat, x.At)
        : x.At >= (x.Stat == "points" ? 20_000 : x.Stat == "games" ? 1_000 : 10_000);

    /// <summary>The chase as far as this season's games go (or the next one's, when they're played); null when it's further off.</summary>
    private Chase? Reach(Chase x, List<GameAhead> ahead, int seasonLength)
    {
        if (Season.MilestoneChase.GamesTo(x.Need, x.PerGame) is not { } games) return null;
        DateOnly? back = x.Player is { } p && p.IsHurt(Today) ? p.Injury!.ReturnDate : null;
        if (ahead.Count == 0) return games > seasonLength ? null : x with { Games = games, NextSeason = true, OutUntil = back };
        var his = back is { } b ? ahead.Where(g => g.Date >= b).ToList() : ahead;
        if (games > his.Count) return null;
        var g = his[games - 1];
        return x with { Games = games, On = g.Date, Against = g.Opponent, AtHome = g.Home, OutUntil = back };
    }

    private IEnumerable<Chase> TopChases(Team t, bool mine)
    {
        List<GameAhead>? ahead = null;
        foreach (var p in t.Roster.OrderBy(p => p.Id))
        {
            var c = League.Careers.GetValueOrDefault(p.Id);
            // The summer has already added the season to every career (run 361).
            var s = Phase == SessionPhase.Offseason ? null : Stats.GetValueOrDefault(p.Id);
            foreach (var (stat, steps) in RecordBook.MilestoneSteps)
            {
                int before = CareerOf(c, stat), season = SeasonOf(s, stat), total = before + season;
                if (total == 0 || CareerWatch.Next(stat, total) is not { } at) continue;
                if (League.Records.Milestones.Any(m => m.PlayerId == p.Id && m.Stat == stat && m.Threshold == at)) continue;
                double rate = stat == "games" ? 1 : Season.MilestoneChase.Rate(season, s?.Games ?? 0, before, c?.Games ?? 0);
                ahead ??= Schedule.Where(g => (g.Home == t || g.Away == t) && !Results.ContainsKey(g.Index) && g.Date >= Today).OrderBy(g => g.Date)
                    .Select(g => new GameAhead(g.Date, g.Home == t ? g.Away : g.Home, g.Home == t)).ToList();
                if (Reach(new Chase(p, t, p.Name, stat, at, total, Season.MilestoneChase.Behind(steps, total), rate, Ledger.Top, mine), Phase == SessionPhase.Offseason ? new() : ahead, RealRecordChase.SeasonGames) is { } x) yield return x;
            }
        }
    }

    private static int CareerOf(CareerTotals? c, string stat) => c == null ? 0 : stat switch { "points" => c.Points, "rebounds" => c.Rebounds, "assists" => c.Assists, _ => c.Games };
    private static int SeasonOf(PlayerSeasonStats? s, string stat) => s == null ? 0 : stat switch { "points" => s.Points, "rebounds" => s.OReb + s.DReb, "assists" => s.Assists, _ => s.Games };

    private IEnumerable<Chase> LowerChases(Team t, Dictionary<int, LowerTotals> now, bool mine)
    {
        List<GameAhead>? ahead = null;
        foreach (var p in t.Roster.OrderBy(p => p.Id))
        {
            var past = LowerCareers.Past.GetValueOrDefault(p.Id); var season = now.GetValueOrDefault(p.Id);
            var all = Sum(past, season);
            if (all.Games == 0) continue;
            foreach (var (stat, steps) in Season.LowerCareers.Steps)
            {
                int total = Of(all, stat);
                if (Season.LowerCareers.Next(stat, total) is not { } at || LowerCareers.Has(p.Id, stat, at)) continue;
                double rate = stat == "games" ? 1 : Season.MilestoneChase.Rate(season == null ? 0 : Of(season, stat), season?.Games ?? 0, past == null ? 0 : Of(past, stat), past?.Games ?? 0);
                ahead ??= World.FixturesOf(t.Id).Where(x => !x.fixture.Played && x.fixture.Date >= Today && CountsForLower(x.comp, x.fixture))
                    .Select(x => Ahead(t, x.fixture)).ToList();
                if (Reach(new Chase(p, t, p.Name, stat, at, total, Season.MilestoneChase.Behind(steps, total), rate, Ledger.Lower, mine), ahead, LowerSeasonLength) is { } x) yield return x;
            }
        }
    }

    private bool CountsForLower(WorldCompetition c, Fixture f) => UsaPyramid.IsPyramid(c.Key) && c.Profile.Kind == CompetitionKind.Domestic
        && !UsaPyramid.IsPromotion(f.Stage) && c.Season.Year > LowerCareers.Through;

    private GameAhead Ahead(Team t, Fixture f) => new(f.Date, FindTeam(f.HomeId == t.Id ? f.AwayId : f.HomeId), f.HomeId == t.Id);

    /// <summary>1,000 college points: a player whose whole career the program's book has counted (K74's rule).</summary>
    private IEnumerable<Chase> CollegeChases()
    {
        if (World.College is not { } c) yield break;
        var book = c.LegacyOf(HumanTeam.Id);
        int counting = book.FirstYear == 0 ? c.Season.Year : book.FirstYear;
        bool counted = book.LastYear >= c.Season.Year;   // after the national final the book holds this season too
        var ahead = CollegeAhead(c);
        foreach (var p in HumanTeam.Roster.OrderBy(p => p.Id))
        {
            if (c.OriginOf(p.Id) is not { } o || o.ClassOf < counting || c.Stories.Has(p.Id, "1000points")) continue;
            var past = book.Careers.FirstOrDefault(x => x.PlayerId == p.Id);
            if (past is { Done: true }) continue;
            var st = c.Season.Stats.TryGetValue(p.Id, out var line) && line.TeamId == HumanTeam.Id ? line : null;
            int season = st?.Pts ?? 0, games = st?.G ?? 0;
            int before = Math.Max(0, (past?.Pts ?? 0) - (counted ? season : 0)), beforeG = Math.Max(0, (past?.G ?? 0) - (counted ? games : 0));
            int total = before + season;
            if (total == 0 || total >= ThousandPoints) continue;
            if (Reach(new Chase(p, HumanTeam, p.Name, "points", ThousandPoints, total, 0, Season.MilestoneChase.Rate(season, games, before, beforeG), Ledger.College, true), ahead, CollegeSeasonLength) is { } x) yield return x;
        }
    }

    /// <summary>A season below the top league (S2, run 470), and a college season before the tournaments, about.</summary>
    private const int LowerSeasonLength = 50;
    private const int CollegeSeasonLength = 31;

    private List<GameAhead> CollegeAhead(CollegeWorld c) => c.GamesOf(HumanTeam.Id).Where(g => !g.Played && g.Date >= Today)
        .Select(g => new GameAhead(g.Date, c.Program(g.HomeId == HumanTeam.Id ? g.AwayId : g.HomeId), g.HomeId == HumanTeam.Id && !g.IsNeutral())).ToList();

    /// <summary>Your wins as a head coach, as the Profile page counts them: every season listed, and this one's league games so far. The
    /// pros and college are told apart. Null when the save doesn't hold your whole career.</summary>
    public (int Wins, int SeasonWins, int SeasonGames)? CoachingWins()
    {
        if (!Employed) return null;
        if (InCollege)
        {
            var book = MyCoachBook;
            if (book.Partial) return null;
            // As the inbox counts them (ReportMilestones): the whole record of the program's season.
            bool counted = book.Seasons.Any(x => x.Year == League.Season) || !CoachingThisCollegeSeason;
            return (book.Wins + (counted ? 0 : MyRecord.Wins), counted ? 0 : MyRecord.Wins, counted ? 0 : MyRecord.Games);
        }
        if (!Coach.SeasonLogFromStart) return null;
        var pro = Coach.SeasonLog.Where(x => !x.College).ToList();
        var seen = pro.Select(x => (x.TeamId, x.Season)).ToHashSet();
        bool logged = seen.Contains((HumanTeam.Id, League.Season));
        var (w, l) = OwnSeasonRecord();
        int left = Coach.History.Where(h => !IsCollegeId(h.TeamId) && seen.Add((h.TeamId, h.ToSeason))).Sum(h => h.Wins);
        return (pro.Sum(x => x.Wins) + left + (logged ? 0 : w), logged ? 0 : w, logged ? 0 : w + l);
    }

    private bool IsCollegeId(int teamId) => FindTeam(teamId) == null && World.College?.Program(teamId) != null;

    private Chase? WinsChase()
    {
        if (CoachingWins() is not { } x) return null;
        int at = CoachingLegacy.WinMarks.FirstOrDefault(m => m > 1 && m > x.Wins);
        if (at == 0) return null;
        var career = InCollege ? Ledger.CollegeBench : Ledger.ProBench;
        List<GameAhead> ahead;
        if (InCollege) ahead = World.College is { } c && CoachingThisCollegeSeason ? CollegeAhead(c) : new();
        else if (InNabl) ahead = Phase == SessionPhase.Offseason ? new() : Schedule.Where(g => (g.Home == HumanTeam || g.Away == HumanTeam) && !Results.ContainsKey(g.Index) && g.Date >= Today)
            .OrderBy(g => g.Date).Select(g => new GameAhead(g.Date, g.Home == HumanTeam ? g.Away : g.Home, g.Home == HumanTeam)).ToList();
        else ahead = World.LeagueOf(HumanTeam) is { } lg ? World.FixturesOf(HumanTeam.Id).Where(f => f.comp == lg && !f.fixture.Played && f.fixture.Date >= Today && f.fixture.Stage == CompetitionSeason.RegularSeason)
            .Select(f => Ahead(HumanTeam, f.fixture)).ToList() : new();
        // Your rate: this season's, steadied by ten even games.
        double rate = (x.SeasonWins + 5.0) / (x.SeasonGames + 10.0);
        int length = InCollege ? CollegeSeasonLength : InNabl ? RealRecordChase.SeasonGames : LowerSeasonLength;
        return Reach(new Chase(null, HumanTeam, Coach.Name, "wins", at, x.Wins, Season.MilestoneChase.Behind(CoachingLegacy.WinMarks.Where(m => m > 1), x.Wins), rate, career, true), ahead, length);
    }

    /// <summary>What the mark means. From 25,000 points the real all-time list is complete, so his place is known; below it, how many
    /// playing in the league today have it.</summary>
    private string PlaceOf(int playerId, string stat, int at, Ledger career, DateOnly? passedOn)
    {
        if (career != Ledger.Top) return "";
        bool Has(int id, CareerTotals c) => id != playerId && CareerOf(c, stat) + (Phase == SessionPhase.Offseason ? 0 : SeasonOf(Stats.GetValueOrDefault(id), stat)) >= at;
        if (stat == "points" && at >= 25_000 && RealWorldData.IsReal(League))
        {
            // A man who got there after him doesn't count ahead of him.
            var later = passedOn is { } d ? League.Records.Milestones.Where(m => m.Stat == stat && m.Threshold == at && m.Date > d).Select(m => m.PlayerId).ToHashSet() : new HashSet<int>();
            int n = 1 + RealCareers.ScoringLadder.Count(x => x.Points >= at) + League.Careers.Count(kv => Has(kv.Key, kv.Value) && !later.Contains(kv.Key));
            string nth = $"the {CareerWatch.Ordinal(n)} player to score {at:N0}";
            return passedOn == null ? $"He'd be {nth}." : $"He's {nth}.";
        }
        int playing = League.Teams.SelectMany(t => t.Roster).Count(p => League.Careers.TryGetValue(p.Id, out var c) && Has(p.Id, c));
        string top = Names.Brand.TopShort;
        return playing == 0 ? $"Nobody else in the {top} today has {at:N0}." : $"{playing} other{(playing == 1 ? "" : "s")} in the {top} today {(playing == 1 ? "has" : "have")} {at:N0}.";
    }

    /// <summary>The newest mark one of your players (or you) passed in the last week.</summary>
    private MilestoneChase.Landed? JustPassed(bool lower)
    {
        if (!Employed) return null;
        bool New(DateOnly d) => d <= Today && Today.DayNumber - d.DayNumber <= Season.MilestoneChase.Fresh;
        var me = HumanTeam;
        MilestoneChase.Landed? Of(Milestone? m, Ledger career)
        {
            if (m == null) return null;
            var p = AnyPlayer(m.PlayerId);
            Team? foe = null; bool home = false; string line = "";
            if (career == Ledger.Top && Schedule.FirstOrDefault(g => g.Date == m.Date && (g.Home == me || g.Away == me) && Results.ContainsKey(g.Index)) is { } g)
            {
                var r = Results[g.Index];
                home = g.Home == me; foe = home ? g.Away : g.Home;
                line = NightLine(home ? r.Home.Points : r.Away.Points, home ? r.Away.Points : r.Home.Points, (home ? r.Home : r.Away).Lines.FirstOrDefault(l => l.Player.Id == m.PlayerId), m.Stat);
            }
            else if (career == Ledger.Lower && World.FixturesOf(me.Id).FirstOrDefault(x => x.fixture.Date == m.Date && x.fixture.Played && UsaPyramid.IsPyramid(x.comp.Key)) is { fixture: { } f })
            {
                home = f.HomeId == me.Id; foe = FindTeam(home ? f.AwayId : f.HomeId);
                line = NightLine((home ? f.HomePts : f.AwayPts) ?? 0, (home ? f.AwayPts : f.HomePts) ?? 0, null, m.Stat);
            }
            return new(p, me, m.PlayerName, m.Stat, m.Threshold, career, m.Date, foe, home, false, line, PlaceOf(m.PlayerId, m.Stat, m.Threshold, career, m.Date));
        }
        if (InCollege)
        {
            if (World.College is not { } c) return null;
            MilestoneChase.Landed Night(Player? p, string name, string stat, int at, Ledger career, DateOnly on)
            {
                var g = c.GamesOf(me.Id).FirstOrDefault(x => x.Played && x.Date == on);
                bool home = g != null && g.HomeId == me.Id;
                string line = g == null ? "" : NightLine((home ? g.HomePts : g.AwayPts) ?? 0, (home ? g.AwayPts : g.HomePts) ?? 0, null, stat);
                return new(p, me, name, stat, at, career, on, g == null ? null : c.Program(home ? g.AwayId : g.HomeId), home, g?.IsNeutral() ?? false, line, "");
            }
            var story = c.Stories.Told.Where(x => x.Key == "1000points" && x.TeamId == me.Id && New(x.Date)).OrderByDescending(x => x.Date).FirstOrDefault();
            var win = c.MyCareer.Milestones.Where(x => x.Key.StartsWith("win-") && x.Key != "win-1" && New(x.Date)).OrderByDescending(x => x.Date).FirstOrDefault();
            if (story != null && (win == null || story.Date >= win.Date) && AnyPlayer(story.PlayerId) is { } sp) return Night(sp, sp.Name, "points", ThousandPoints, Ledger.College, story.Date);
            return win == null ? null : Night(null, Coach.Name, "wins", int.Parse(win.Key[4..]), Ledger.CollegeBench, win.Date);
        }
        if (lower) return Of(LowerCareers.Milestones.Where(m => m.TeamId == me.Id && New(m.Date) && Season.LowerCareers.Yours(m.Stat, m.Threshold)).OrderByDescending(m => m.Date).ThenByDescending(m => m.Threshold).FirstOrDefault(), Ledger.Lower);
        return InNabl ? Of(League.Records.Milestones.Where(m => m.TeamId == me.Id && New(m.Date) && CareerWatch.Big(m.Stat, m.Threshold)).OrderByDescending(m => m.Date).ThenByDescending(m => m.Threshold).FirstOrDefault(), Ledger.Top) : null;
    }

    /// <summary>"31 points in a 112-104 win."</summary>
    private static string NightLine(int us, int them, PlayerLine? l, string stat)
    {
        string result = us > them ? $"a {us}-{them} win" : $"a {them}-{us} loss";
        int n = l == null ? 0 : stat switch { "points" => l.Points, "rebounds" => l.Rebounds, "assists" => l.Assists, _ => 0 };
        return n > 0 ? $"{n} {CareerWatch.Unit(stat, n)} in {result}." : $"It came in {result}.";
    }
}
