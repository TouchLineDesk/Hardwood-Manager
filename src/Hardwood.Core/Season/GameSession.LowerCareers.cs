using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 493 (USA depth plan L9): run 454's milestones reach every US league. A man's games in the G League and the tiers below
/// it add up to a lower-league career (<see cref="LowerCareerBook"/>); the round numbers he passes are told like the top
/// league's: your player's on the night (the opponent, his number in the game and the result), watched on Home before the game
/// and called live when it falls; another club's long-career landmarks ride in the digest. News budget (Danny's answer 3, Dec
/// 17): a few messages a season for a lower club's coach, none for anyone else's smaller steps. No random draw.
/// </summary>
public sealed partial class GameSession
{
    public LowerCareerBook LowerCareers => League.Honours.LowerCareers;

    /// <summary>The pyramid's domestic leagues (tier 2 to tier 5, and an older career's regional and local leagues).</summary>
    private IEnumerable<WorldCompetition> PyramidLeagues =>
        World.Competitions.Where(c => UsaPyramid.IsPyramid(c.Key) && c.Profile.Kind == CompetitionKind.Domestic);

    /// <summary>This season's lower-league lines (every pyramid league's, added up), for the seasons not yet in the book.</summary>
    private Dictionary<int, LowerTotals> LowerSeasonLines()
    {
        var book = LowerCareers;
        var now = new Dictionary<int, LowerTotals>();
        foreach (var c in PyramidLeagues)
        {
            if (c.Season.Year <= book.Through) continue;
            foreach (var (pid, st) in c.Season.Stats)
            {
                if (st.G <= 0) continue;
                if (!now.TryGetValue(pid, out var t)) now[pid] = t = new LowerTotals();
                t.Games += st.G; t.Points += st.Pts; t.Rebounds += st.Reb; t.Assists += st.Ast;
            }
        }
        return now;
    }

    /// <summary>A man's lower-league career so far (finished seasons and this one), or null for a man with no game in them.</summary>
    public LowerTotals? LowerCareerOf(int playerId)
    {
        var past = PastOf(playerId);
        var now = LowerSeasonLines().GetValueOrDefault(playerId);
        if (past == null && now == null) return null;
        return Sum(past, now);
    }

    /// <summary>His finished seasons in the book, with the years before it (H957).</summary>
    private LowerTotals? PastOf(int id) =>
        LowerCareers.Before?.GetValueOrDefault(id) is { } before ? Sum(before, LowerCareers.Past.GetValueOrDefault(id)) : LowerCareers.Past.GetValueOrDefault(id);

    /// <summary>H957 (run 576): the day the book opens, every man already a pro below the top league gets the years he had before it. Not a
    /// man with games in the top league's book: his career is told there.</summary>
    private void OpenLowerCareers()
    {
        var before = new Dictionary<int, LowerTotals>();
        foreach (var t in PyramidLeagues.SelectMany(c => c.Clubs))
            foreach (var (id, past) in Season.LowerCareers.YearsBefore(t.Roster, Today))
                if (!(League.Careers.TryGetValue(id, out var top) && top.Games > 0)) before.TryAdd(id, past);
        LowerCareers.Before = before;
    }

    private static LowerTotals Sum(LowerTotals? a, LowerTotals? b) => new()
    {
        Games = (a?.Games ?? 0) + (b?.Games ?? 0), Points = (a?.Points ?? 0) + (b?.Points ?? 0),
        Rebounds = (a?.Rebounds ?? 0) + (b?.Rebounds ?? 0), Assists = (a?.Assists ?? 0) + (b?.Assists ?? 0),
    };

    private static int Of(LowerTotals t, string stat) => t.Of(stat);

    /// <summary>After the day's games (<see cref="EndDay"/>, the world's played first): the round numbers passed today.</summary>
    private void LowerMilestonesDay(List<GameResult> played)
    {
        var book = LowerCareers;
        if (!PyramidLeagues.Any()) return;
        var now = LowerSeasonLines();
        if (!book.Seeded)
        {
            // Review (PR #574): an older save made in the summer after its season was written: fold that season in now.
            if (Phase == SessionPhase.Offseason && Offseason != null && book.Through < Offseason.Season
                && PyramidLeagues.Any(c => c.Season.Year == Offseason.Season)) { KeepLowerCareers(); now = LowerSeasonLines(); }
            // The first day the book is kept (a new world, or an older save): what's already behind a man is noted, not told.
            if (book.Past.Count == 0) OpenLowerCareers();
            foreach (var pid in now.Keys.Union(book.Past.Keys).OrderBy(x => x).ToList())
                foreach (var m in Passed(pid, Sum(PastOf(pid), now.GetValueOrDefault(pid)), null)) book.Add(m);
            book.Seeded = true;
            return;
        }
        Dictionary<int, (Player P, Team T)>? where = null;
        foreach (var (pid, line) in now.OrderBy(kv => kv.Key))
        {
            var total = Sum(PastOf(pid), line);
            if (!Season.LowerCareers.Steps.Any(s => s.At.Any(at => Of(total, s.Stat) >= at && !book.Has(pid, s.Stat, at)))) continue;
            where ??= PyramidLeagues.SelectMany(c => c.Clubs).SelectMany(t => t.Roster.Select(p => (p, t))).GroupBy(x => x.p.Id)
                .ToDictionary(g => g.Key, g => g.First());
            if (!where.TryGetValue(pid, out var pt)) pt = (AnyPlayer(pid)!, null!);
            if (pt.P == null) continue;
            foreach (var m in Passed(pid, total, pt))
            {
                book.Add(m);
                TellLowerMilestone(m, pt.P, pt.T, played);
            }
        }
    }

    /// <summary>The steps behind <paramref name="total"/> not yet in the book (oldest first).</summary>
    private List<Milestone> Passed(int pid, LowerTotals total, (Player P, Team T)? who)
    {
        var list = new List<Milestone>();
        foreach (var (stat, steps) in Season.LowerCareers.Steps)
            foreach (int at in steps)
                if (Of(total, stat) >= at && !LowerCareers.Has(pid, stat, at))
                    list.Add(new Milestone
                    {
                        Date = Today, Season = League.Season, PlayerId = pid, PlayerName = who?.P.Name ?? "", TeamId = who?.T?.Id ?? 0,
                        Team = who?.T?.Abbreviation ?? "", Stat = stat, Threshold = at,
                    });
        return list;
    }

    private void TellLowerMilestone(Milestone m, Player p, Team? club, List<GameResult> played)
    {
        string title = $"Milestone: {p.Name} passes {m.Threshold:N0} {m.Stat}";
        bool mine = Employed && club != null && club == HumanTeam;
        if (mine && Season.LowerCareers.Letter(m.Stat, m.Threshold))
        {
            var r = played.FirstOrDefault(g => g.Home.Team == club || g.Away.Team == club);
            var box = r == null ? null : r.Home.Team == club ? r.Home : r.Away;
            var l = box?.Lines.FirstOrDefault(x => x.Player.Id == p.Id && x.Seconds > 0);
            Post(title, l != null ? LowerMilestoneNight(m, p, l, club!, (box == r!.Home ? r.Away : r.Home).Team, r)
                : $"{p.Name} passed {m.Threshold:N0} {m.Stat} {Season.LowerCareers.Where} on {Today:MMM d}.", "League");
        }
        // H680 (run 516): your own man's smaller steps are no longer posted to the digest either.
        // H852 (run 554): only a man you'd know, one a week: from the fifth season these were half the world's news (564 lines of 742).
        else if (!mine && WorthTelling(m) && WeeksPick(m))
            PostWorld(title, $"{p.Name}{(club != null ? $" ({club.FullName})" : "")} passed {m.Threshold:N0} {m.Stat} {Season.LowerCareers.Where} on {Today:MMM d}.");
    }

    /// <summary>One a week: the book read in order, a mark told once seven days have passed since the last one told. A mark left out
    /// doesn't hold back the next (review of PR #649).</summary>
    internal bool WeeksPick(Milestone m)
    {
        int told = int.MinValue / 2;
        foreach (var o in LowerCareers.Milestones)
        {
            if (!WorthTelling(o) || o.Date.DayNumber - told < 7) continue;
            if (o == m) return true;
            told = o.Date.DayNumber;
        }
        return false;
    }

    /// <summary>H852 (run 554): another club's long career that the digest tells you: a man of your own league, or one you coached.</summary>
    internal bool WorthTelling(Milestone m) => Season.LowerCareers.Landmark(m.Stat, m.Threshold) && (!Employed || m.TeamId != HumanTeam.Id)
        && (Employed && !InCollege && HumanLeague is { } c && c.Clubs.Any(t => t.Id == m.TeamId) || Coach.SeasonLog.Any(x => x.Roster?.Contains(m.PlayerId) == true));

    /// <summary>Your player's lower-league milestone night, told as run 454 tells the top league's.</summary>
    internal string LowerMilestoneNight(Milestone m, Player p, PlayerLine l, Team us, Team opp, GameResult r)
    {
        int game = m.Stat switch { "points" => l.Points, "rebounds" => l.Rebounds, "assists" => l.Assists, _ => 0 };
        bool home = r.Home.Team == us;
        int usPts = home ? r.Home.Points : r.Away.Points, themPts = home ? r.Away.Points : r.Home.Points;
        string at = home ? "at home" : opp.InTheirCity;
        string result = usPts > themPts ? $"{Presentation.GameCalls.Article(usPts)} {usPts}-{themPts} win" : $"{Presentation.GameCalls.Article(themPts)} {themPts}-{usPts} loss";
        var total = LowerCareerOf(p.Id);
        string first = m.Stat == "games"
            ? $"{p.Name} played the {CareerWatch.Ordinal(m.Threshold)} game of his career {Season.LowerCareers.Where} tonight, against {opp.TheFullName} {at} ({result})."
            : $"{p.Name} passed {m.Threshold:N0} {m.Stat} {Season.LowerCareers.Where} tonight against {opp.TheFullName} {at}, with {game} in the game ({result}).";
        string career = total == null ? "" : $" In all: {total.Games:N0} games, {total.Points:N0} points, {total.Rebounds:N0} rebounds and {total.Assists:N0} assists in the leagues below the {Hardwood.Core.Names.Brand.TopShort}.";
        string crowd = home ? " The building stood for him, and his teammates met him at the bench."
            : " His teammates met him at the bench.";   // H680 (run 516): no home ovation for a visitor
        return first + crowd + career;
    }

    /// <summary>The summer (with the clubs' books): every pyramid league's season just played joins its men's lower-league
    /// careers, once.</summary>
    internal void KeepLowerCareers()
    {
        var book = LowerCareers;
        int season = Offseason!.Season;
        if (book.Through >= season) return;
        foreach (var c in PyramidLeagues.Where(c => c.Season.Year == season))
            foreach (var (pid, st) in c.Season.Stats.Where(kv => kv.Value.G > 0))
            {
                if (!book.Past.TryGetValue(pid, out var t)) book.Past[pid] = t = new LowerTotals();
                t.Games += st.G; t.Points += st.Pts; t.Rebounds += st.Reb; t.Assists += st.Ast;
            }
        book.Through = season;
        // Review (PR #574): the book keeps the men still playing; a retired man's career is finished and his steps told.
        var retired = League.Retired.Select(p => p.Id).ToHashSet();
        foreach (var id in book.Past.Keys.Where(retired.Contains).ToList()) book.Past.Remove(id);
        if (book.Before is { } before) foreach (var id in before.Keys.Where(retired.Contains).ToList()) before.Remove(id);
        if (book.Milestones.RemoveAll(m => retired.Contains(m.PlayerId)) > 0) book.Reindex();
    }

    /// <summary>A lower-league game on <paramref name="date"/> between the two that counts toward their lower-league careers:
    /// a pyramid league's game (the promotion playoff's don't count), in a season the book hasn't closed.</summary>
    private bool CountsForLowerCareers(Team home, Team away, DateOnly date) =>
        !League.Teams.Contains(home) && World.LeagueOf(home) is { } hc && UsaPyramid.IsPyramid(hc.Key)   // review: no fixture scan for a top-league game
        && World.GameOn(home.Id, date) is { } g && g.fixture.HomeId == home.Id && g.fixture.AwayId == away.Id
        && UsaPyramid.IsPyramid(g.comp.Key) && g.comp.Profile.Kind == CompetitionKind.Domestic && !UsaPyramid.IsPromotion(g.fixture.Stage)
        && g.comp.Season.Year > LowerCareers.Through;

    /// <summary>One lower club's players within reach of a lower-league step in their next game (fit players only).</summary>
    public List<CareerMark> LowerMarksFor(Team t)
    {
        var list = new List<CareerMark>();
        if (World.LeagueOf(t) is not { } c || !UsaPyramid.IsPyramid(c.Key)) return list;
        var now = LowerSeasonLines();
        foreach (var p in t.Roster.Where(p => !p.IsHurt(Today)).OrderBy(p => p.Id))
        {
            var past = PastOf(p.Id);
            var season = now.GetValueOrDefault(p.Id);
            var total = Sum(past, season);
            if (total.Games == 0) continue;
            double Per(Func<LowerTotals, int> of) => total.Games == 0 ? 0 : (double)of(total) / total.Games;
            foreach (var (stat, _) in Season.LowerCareers.Steps)
            {
                int have = Of(total, stat);
                if (Season.LowerCareers.Next(stat, have) is not { } at || LowerCareers.Has(p.Id, stat, at)) continue;
                double per = stat switch { "points" => Per(x => x.Points), "rebounds" => Per(x => x.Rebounds), "assists" => Per(x => x.Assists), _ => 1 };
                if (CareerWatch.InReach(stat, at - have, per)) list.Add(new CareerMark(p.Id, p.Name, stat, at, have, Lower: true));
            }
        }
        return list;
    }
}
