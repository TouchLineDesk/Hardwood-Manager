namespace Hardwood.Core.Season;

/// <summary>One of your honours as a head coach: the season it belongs to and how it reads.</summary>
public sealed record CoachHonour(int Season, string Text);

/// <summary>Run 361: one attribute's growth this season (see <see cref="GameSession.GrowthSoFar"/>).</summary>
public sealed record CoachGrowthLine(Jobs.CoachAttr Attr, bool Met, int Weight, string Why, bool Picked = false);

/// <summary>
/// Run 278 (Danny's Dec 1 note `-coach-profile`): your own record as a coach, for the Profile page. Read-only and no random
/// draw: it reads your job history, the job you hold, and the champions and awards the game already keeps.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Every (club, season) you were its head coach, from your job history and the job you hold. A season is a
    /// start year (2026 for 2026-27). With <paramref name="toTheEnd"/>, a job's last season counts only if you were still
    /// there when its regular season was over (review of PR #349: a coach sacked in January isn't credited with the title his
    /// successor wins in June), and a job taken for a season you never reached counts for nothing.</summary>
    public HashSet<(int TeamId, int Season)> CoachedSeasons(bool toTheEnd = false)
    {
        var set = new HashSet<(int, int)>();
        foreach (var h in Coach.History)
        {
            for (int y = h.FromSeason; y < h.ToSeason; y++) set.Add((h.TeamId, y));
            // The record's games are the club's last season when you left (your own plus any before you came, H225).
            int clubGames = h.Wins + h.Losses + h.HiredWins + h.HiredLosses;
            int seasonGames = FindTeam(h.TeamId) is { } t ? ContextOf(t).SeasonGames : 1;
            // Run 580: or its review was written (a club that has gone up since is measured by its new league's length).
            bool reviewed = Coach.SeasonLog.Any(x => x.TeamId == h.TeamId && x.Season == h.ToSeason);
            if (toTheEnd ? clubGames >= seasonGames || reviewed : h.Wins + h.Losses > 0) set.Add((h.TeamId, h.ToSeason));
        }
        if (Employed)
        {
            int from = Job.HiredSeason > 0 ? Job.HiredSeason : League.Season;
            // A job taken once this club's games were over isn't a season coached (a title still counts: a club in the
            // playoffs is not "over", ClubSeasonOver).
            if (!toTheEnd && from == League.Season && HiredAfterSeason()) from++;
            for (int y = from; y <= League.Season; y++) set.Add((HumanTeam.Id, y));
        }
        return set;
    }

    /// <summary>The seasons you've been a head coach (any club), counting the one under way.</summary>
    public int SeasonsCoached() => CoachedSeasons().Where(x => !BetweenSeasons || x.Season < League.Season).Select(x => x.Season).Distinct().Count();

    /// <summary>H979 (run 580): the summer's business is done, so the clubs' year has moved on, but the new season hasn't begun: your nation's
    /// tournament can hold it here for weeks. <see cref="MyRecord"/> is still last season's.</summary>
    public bool BetweenSeasons => Phase == SessionPhase.Offseason && Offseason is { Phase: OffseasonPhase.Complete };

    /// <summary>Your honours, newest first: titles and finals in the NBA, the leagues below and abroad and college, and Coach
    /// of the Year awards, each for a club you coached that season, and the medals of the national teams you coached.</summary>
    public List<CoachHonour> CoachHonours()
    {
        var mine = CoachedSeasons(toTheEnd: true);
        // Coach of the Year is named for the coach who won it (empty in saves before v0.99.3: then the club and season decide).
        var any = CoachedSeasons();
        bool Me(string name, int club, int season) => name.Length > 0 ? name == Coach.Name && any.Contains((club, season)) : mine.Contains((club, season));
        var list = new List<(int Season, int Order, string Text)>();
        string Name(int id) => FindTeam(id)?.FullName ?? "your club";

        foreach (var h in League.History)
        {
            string league = League.Name;
            if (mine.Contains((h.ChampionTeamId, h.Season))) list.Add((h.Season, 0, $"{league} champions with {Name(h.ChampionTeamId)}"));
            else if (mine.Contains((h.RunnerUpTeamId, h.Season))) list.Add((h.Season, 1, $"Reached the {league} final with {Name(h.RunnerUpTeamId)}"));
            if (h.Awards?.CoachOfYearTeamId is { } coy && Me(h.Awards.CoachOfYearName, coy, h.Season))
                list.Add((h.Season, 2, $"{league} Coach of the Year with {Name(coy)}"));
        }
        foreach (var c in World.Competitions)
            foreach (var h in c.History)
            {
                if (mine.Contains((h.ChampionId, h.Season))) list.Add((h.Season, 0, $"{c.Profile.Name} champions with {h.ChampionName}"));
                else if (mine.Contains((h.RunnerUpId, h.Season))) list.Add((h.Season, 1, $"Reached the {c.Profile.Name} final with {h.RunnerUpName}"));
            }
        if (World.College is { } cw)
        {
            foreach (var h in cw.History)
            {
                if (mine.Contains((h.ChampionId, h.Year))) list.Add((h.Year, 0, $"National champions with {h.Champion}"));
                else if (mine.Contains((h.RunnerUpId, h.Year))) list.Add((h.Year, 1, $"Reached the national title game with {h.RunnerUp}"));
            }
            foreach (var a in cw.Awards)
                if (a.CoachProgramId is { } p && Me(a.CoachName, p, a.Year))
                    list.Add((a.Year, 2, $"College Coach of the Year with {Name(p)}"));
        }
        if (World.College is { } college)   // K106 (run 578): a conference title is an honour, the regular season's and the tournament's
            foreach (var (club, year) in mine.Where(x => college.Program(x.TeamId) != null).OrderBy(x => x.Season).ThenBy(x => x.TeamId))
            {
                var won = college.ConferenceHonourOf(club, year);
                if (won.Regular) list.Add((year, 1, $"{won.Conference} {(won.Shared ? "co-champions" : "champions")} with {Name(club)}"));
                if (won.Tournament) list.Add((year, 1, $"{won.Conference} tournament champions with {Name(club)}"));
            }
        foreach (var c in CoachCups()) list.Add((c.Season, 0, $"{c.Cup} winners with {c.Team}"));   // K95 (run 546)
        // K98 (run 554): a promotion is an honour, from the night it is won. An older save's log says "go up" without the league's name.
        foreach (var l in Coach.SeasonLog)
            if (l.UpTo is { Length: > 0 } || l.UpTo == null && !l.College && l.Result.Contains("division and go up", StringComparison.Ordinal))
                list.Add((l.Season, 0, $"Promoted {(l.UpTo != null ? $"to {l.UpTo}" : $"from {l.League}")} with {l.Team}"));
        if (YourPromotion() is { } up && mine.Contains((HumanTeam.Id, League.Season)) && !Coach.SeasonLog.Any(l => l.Season == League.Season && l.TeamId == HumanTeam.Id))
            list.Add((League.Season, 0, $"Promoted to {up} with {HumanTeam.FullName}"));
        list.AddRange(NationalMedals());
        return list.Distinct().OrderByDescending(x => x.Season).ThenBy(x => x.Order)
            .Select(x => new CoachHonour(x.Season, $"{Jobs.JobRecords.Season(x.Season)} · {x.Text}")).ToList();
    }

    /// <summary>H792 (run 544): the medals your national teams won under you. The federation's verdict on each tournament
    /// ("World Cup 2027: gold, seeded …") is kept for the nation you coached that day, so it says which were yours. The Olympic
    /// qualifying tournaments give a place, not a medal, and aren't here.</summary>
    private IEnumerable<(int Season, int Order, string Text)> NationalMedals()
    {
        var h = World.International;
        foreach (var rec in h.WorldCups.Concat(h.Olympics).Concat(h.Continentals).Concat(h.YouthCups))
            foreach (var (code, medal, order) in new[] { (rec.Gold, "gold", 0), (rec.Silver, "silver", 1), (rec.Bronze, "bronze", 1) })
                if (code != "" && h.Coaching.Verdicts.Any(v => v.StartsWith($"{rec.Short}: {medal}, ", StringComparison.Ordinal)))
                    yield return (rec.Year - 1, order, $"{rec.Short} {medal} medal with {rec.NameOf(code)}");
    }

    /// <summary>Run 361: the season begins: your reputation now is the one "this season" is counted from.</summary>
    private void MarkSeasonStart() { Coach.SeasonStartYear = League.Season; Coach.SeasonStartReputation = Coach.Reputation; if (Coach.CupsKeptFrom == 0) Coach.CupsKeptFrom = League.Season; }

    /// <summary>Run 361 (review): this season counts as yours and its record can be told from your predecessor's. A coach hired once
    /// the regular season was over has no kept "record when you came", so the club's whole season isn't written down as his.</summary>
    public bool OwnSeasonKnown() => Employed && CoachedSeasons().Contains((HumanTeam.Id, League.Season))
        && !(Job.HiredSeason == League.Season && Job.HiredWins is null && MyGames().Any(g => g.Played && g.NotCoached));

    /// <summary>H509 (run 371): this season's record in the games you coached. A mid-season hire's leaves out what he inherited, and a
    /// coach hired once the regular season was over has none.</summary>
    public (int Wins, int Losses) OwnSeasonRecord()
    {
        var rec = MyRecord;
        if (Job.HiredSeason > League.Season) return (0, 0);   // hired in the spring for next season
        if (Job.HiredSeason < League.Season) return (rec.Wins, rec.Losses);
        var before = MyGames().Where(g => g.Played && g.Date <= Job.HiredOn).ToList();
        if (before.Count == 0) return (rec.Wins, rec.Losses);
        if (InCollege)   // a college hire keeps no "record when you came": count the games since
        {
            var since = MyGames().Where(g => g.Played && g.Date > Job.HiredOn).ToList();
            return (since.Count(g => g.Won), since.Count(g => !g.Won));
        }
        if (before.All(g => g.Competition != HumanLeagueName)) return (rec.Wins, rec.Losses);   // only a cup game had been played
        if (Job.HiredWins is null) return (0, 0);   // hired once the regular season was over
        return (Math.Max(0, rec.Wins - (Job.HiredWins ?? 0)), Math.Max(0, rec.Losses - (Job.HiredLosses ?? 0)));
    }

    /// <summary>Run 361: your season as the review judged it, with your own games only (a mid-season hire's, H225).</summary>
    private Jobs.CoachLogSeason? LogSeason(Jobs.SeasonGoal achieved, bool wonDivision)
    {
        if (!OwnSeasonKnown()) return null;
        var ctx = ContextOf(HumanTeam);
        var rec = MyRecord;
        bool mid = Job.HiredSeason == League.Season;
        string result = Jobs.Board.DescribeResult(achieved, ctx, GoingDown(), wonDivision, InCollege ? World.College!.MadnessReached(HumanTeam.Id) : -1, GoingUp());
        if (InCollege && World.College!.ConferenceHonourOf(HumanTeam.Id, League.Season) is { Any: true } conf) result += $"; {conf.Line}";   // K106
        return new(League.Season, HumanTeam.Id, HumanTeam.FullName, InCollege, InCollege ? "" : HumanLeagueName,
            Math.Max(0, rec.Wins - (mid ? Job.HiredWins ?? 0 : 0)), Math.Max(0, rec.Losses - (mid ? Job.HiredLosses ?? 0 : 0)),
            MyRank, InCollege ? MyConference!.Short : MyTableName, achieved, result, 0, InCollege || ctx.IsNabl || ctx.PlayoffTeams > 1,
            InCollege ? null : HumanTeam.Roster.Select(p => p.Id).OrderBy(x => x).ToList(),   // run 493 (L9): the climb's "came up with you"
            PromotedTo() is null ? null : YourPromotion() ?? "");   // "": the club went up, but not under you (null in an older save)
    }
}
