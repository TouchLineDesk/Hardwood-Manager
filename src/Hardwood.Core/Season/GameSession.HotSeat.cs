using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>Run 527: the hot seat board (<see cref="Season.HotSeat"/>), read from the session. No logic of its own: every chance is the
/// firing rule's.</summary>
public sealed partial class GameSession
{
    /// <summary>Games a club has played before its coach's seat is judged (the clubs' own rule in mid-season: ten in the NBA, six elsewhere).</summary>
    private int SeatGames => InNabl ? 10 : 6;

    /// <summary>The hot seat as it stands, or null out of work. <paramref name="outlook"/>: what your board is weighing now
    /// (<see cref="Board.Outlook"/>), null when it isn't judging.</summary>
    public HotSeat? HotSeat(BoardOutlook? outlook)
    {
        if (!Employed) return null;
        // Your confidence a week ago (this season's weeks only); after the review, before it.
        var august = new DateOnly(Today.Month >= 8 ? Today.Year : Today.Year - 1, 8, 1);
        var weeks = Job.History.Where(h => h.Date >= august).ToList();
        // Review: the weekly checks stop with the regular season, so through the playoffs nothing moved "since last week".
        double? before = weeks.Count == 0 ? null : ReviewedThisSeason ? weeks[^1].Confidence
            : weeks.Count > 1 && Today.DayNumber - weeks[^1].Date.DayNumber <= 7 ? weeks[^2].Confidence : null;

        HotSeat.NextGame? next = null;
        if (outlook != null && NextLeagueGame() is { } g)
        {
            var rec = MyBoardRecord; var ctx = ContextOf(HumanTeam); var stats = MyStats; string? last = MyLastInDivision; var race = MyConferenceRace;
            double Level(int w, int l) => Board.Outlook(Job, ctx, HumanTeam, w, l, stats, Today, last, race)?.Level ?? outlook.Level;
            next = new(g.Date, g.Opponent, g.Home, g.Neutral, Level(rec.Wins + 1, rec.Losses), Level(rec.Wins, rec.Losses + 1));
        }

        var state = SeatsSettled ? Season.HotSeat.Stage.Settled : Season.HotSeat.Stage.Early;
        IReadOnlyList<HotSeat.Seat> seats = Array.Empty<HotSeat.Seat>();
        if (state == Season.HotSeat.Stage.Early && Seats() is { Count: > 0 } all)
        {
            state = Season.HotSeat.Stage.Live;
            var hot = all.OrderByDescending(x => x.Chance).ThenByDescending(x => x.Target - x.Heading).ThenBy(x => x.Team.Id).Take(Season.HotSeat.Hottest).ToList();
            // The other end: the coach furthest past his target.
            var safest = all.Except(hot).OrderBy(x => x.Heat).ThenByDescending(x => x.Heading - x.Target).ThenBy(x => x.Team.Id).FirstOrDefault();
            seats = safest == null ? hot : hot.Append(safest).ToList();
        }
        var faces = seats.Count > 0 ? Array.Empty<HotSeat.NewFace>() : NewFaces();
        const int shown = Season.HotSeat.Hottest + 1;
        return new HotSeat(Job.Confidence, before, outlook?.Level, next, state, seats, faces.Take(shown).ToList(), Math.Max(0, faces.Count - shown));
    }

    /// <summary>Whether your league has made this season's coaching changes.</summary>
    private bool SeatsSettled => Phase == SessionPhase.Offseason
        || (InCollege ? World.College!.Season.ChampionId != null && Carousel.Count > 0 && Carousel[0].Year == Today.Year
            : HumanLeague is { } c && LeagueChangesDone.Contains($"{c.Key}:{League.Season}"));

    /// <summary>Your next game that counts for the board's record (a cup tie, a conference tournament or a playoff game doesn't).</summary>
    private (DateOnly Date, Team Opponent, bool Home, bool Neutral)? NextLeagueGame()
    {
        var me = HumanTeam;
        if (InCollege)
        {
            var cw = World.College!;
            return cw.GamesOf(me.Id).Where(g => !g.Played && g.Date >= Today && College.CollegeWorld.IsRegularSeason(g)).OrderBy(g => g.Date).FirstOrDefault() is { } g
                && cw.Program(g.HomeId == me.Id ? g.AwayId : g.HomeId) is { } o ? (g.Date, o, g.HomeId == me.Id, g.IsNeutral()) : null;
        }
        if (HumanLeague is { } c)
            return c.Season.Fixtures.Where(f => !f.Played && f.Date >= Today && f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == me.Id || f.AwayId == me.Id))
                .OrderBy(f => f.Date).FirstOrDefault() is { } f && World.TeamById(f.HomeId == me.Id ? f.AwayId : f.HomeId) is { } opp ? (f.Date, opp, f.HomeId == me.Id, false) : null;
        return Schedule.Where(g => (g.Home == me || g.Away == me) && g.Date >= Today && !Results.ContainsKey(g.Index)).OrderBy(g => g.Date).FirstOrDefault() is { } n
            ? (n.Date, n.Home == me ? n.Away : n.Home, n.Home == me, false) : null;
    }

    /// <summary>Every computer coach in your league (your conference, in college) with games enough to judge.</summary>
    internal IReadOnlyList<HotSeat.Seat> Seats()
    {
        var list = new List<HotSeat.Seat>();
        var form = SeatForm();
        if (InCollege)
        {
            var cw = World.College!;
            if (!cw.ConferenceOf.TryGetValue(HumanTeam.Id, out var key)) return list;
            var ctx = LeagueContext.College(cw, cw.Programs[0]);   // as the carousel judges every program
            var field = new Lazy<HashSet<int>>(() => cw.Season.Selected ? cw.Season.Seeds.Keys.ToHashSet() : cw.Bracketology().Field.ToHashSet());
            foreach (var t in cw.InConference(key).Where(t => t != HumanTeam && t.CoachName is not ("" or "Interim coach")))
            {
                var (w, l) = cw.RegularSeasonRecord(t.Id);
                if (w + l < SeatGames) continue;
                int games = Math.Max(w + l, cw.RegularSeasonGames(t.Id));
                int target = Board.SetExpectations(ctx, t, League.Season).TargetWins;
                double ahead = Season.HotSeat.WinsAhead(w, l, games, target);
                double shortfall = Math.Max(0, target - ahead) * 82.0 / Math.Max(1, ctx.SeasonGames);
                var b = cw.BenchOf(t.Id);
                int poor = shortfall >= CarouselPoorShortfall ? (b?.PoorRun ?? 0) + 1 : 0, year = b?.Seasons + 1 ?? 3;
                int wins = (int)Math.Round(ahead);
                double p = CarouselFireChance(year, wins, games - wins, field.Value.Contains(t.Id), shortfall, poor, t.Owner.Patience, LongCredit(b));
                list.Add(Seat(t, w, l, target, ahead, games, p, poor, year <= 2 && poor > 0 ? $"in his {College.RivalCoaches.Ordinal(year)} season, so he gets time"
                    : poor == 1 && LongCredit(b) ? "his record here buys him a poor season" : ""));   // H919
            }
            return list;
        }
        {
            var ctx = ContextOf(HumanTeam);
            var table = MyStandings;
            foreach (var t in ctx.Teams.Where(t => t != HumanTeam && t.CoachName is not ("" or "Interim coach")))
            {
                var rec = table[t];
                if (rec.Games < SeatGames) continue;
                int target = Board.SetExpectations(ctx, t, League.Season).TargetWins;
                double ahead = Season.HotSeat.WinsAhead(rec.Wins, rec.Losses, ctx.SeasonGames, target);
                list.Add(Seat(t, rec.Wins, rec.Losses, target, ahead, ctx.SeasonGames, WonATitle(t) ? 0 : Board.SeasonSackChance(ctx, t, target, ahead), 0, ""));
            }
        }
        return list;

        HotSeat.Seat Seat(Team t, int w, int l, int target, double ahead, int games, double chance, int poor, string note)
        {
            int streak = form.GetValueOrDefault(t.Id);
            bool final = w + l >= games;
            var why = new List<string>();
            if (!final && Math.Abs(streak) >= Season.HotSeat.StreakNamed) why.Add(streak < 0 ? $"{-streak} straight losses" : $"{streak} straight wins");
            if (poor >= 2) why.Add($"{(final ? "" : "heading for ")}{poor} poor seasons in a row");
            why.Add(final ? $"{w} wins against a target of {target}" : $"on course for {ahead:0} wins, target {target}");
            if (note.Length > 0) why.Add(note);
            return new(t, t.CoachName, w, l, target, ahead, final, chance, Season.HotSeat.HeatOf(chance), streak, poor, Board.Upper(string.Join(" · ", why)));
        }
    }

    /// <summary>Each club's run in your league: wins in a row, or losses in a row below zero.</summary>
    private Dictionary<int, int> SeatForm()
    {
        IEnumerable<(DateOnly Date, int Win, int Lose)> games =
            InCollege ? World.College!.Season.Games.Where(g => g.Played).Select(g => (g.Date, g.WinnerId!.Value, g.WinnerId == g.HomeId ? g.AwayId : g.HomeId))
            : HumanLeague is { } c ? c.Season.Fixtures.Where(f => f.Played && f.Stage == CompetitionSeason.RegularSeason)
                .Select(f => (f.Date, f.HomePts > f.AwayPts ? f.HomeId : f.AwayId, f.HomePts > f.AwayPts ? f.AwayId : f.HomeId))
            : Schedule.Where(g => Results.ContainsKey(g.Index)).Select(g => (g.Date, Results[g.Index].Winner.Team.Id, Results[g.Index].Loser.Team.Id));
        var run = new Dictionary<int, int>();
        // Review: a coach hired in mid-season is credited with his own games only (the hire comes after that day's games).
        bool His(int team, DateOnly date) => InCollege || !Job.CoachSince.TryGetValue(team, out var since) || date > since;
        foreach (var (date, win, lose) in games.OrderBy(g => g.Date))
        {
            if (His(win, date)) run[win] = Math.Max(0, run.GetValueOrDefault(win)) + 1;
            if (His(lose, date)) run[lose] = Math.Min(0, run.GetValueOrDefault(lose)) - 1;
        }
        return run;
    }

    /// <summary>The coaches who came in with the latest changes, newest first, for the months nobody's seat is judged. Review: a job
    /// still open (one you may apply for) is listed too, with no coach.</summary>
    private IReadOnlyList<HotSeat.NewFace> NewFaces()
    {
        if (InCollege)
        {
            var cw = World.College!;
            if (Carousel.Count == 0 || Carousel[0].Year != Today.Year || !cw.ConferenceOf.TryGetValue(HumanTeam.Id, out var key)) return Array.Empty<HotSeat.NewFace>();
            var mine = cw.InConference(key).ToDictionary(t => t.Id);
            return LatestCarousel.Where(m => m.ProgramId != HumanTeam.Id && mine.ContainsKey(m.ProgramId)).Select(m =>
            {
                var t = mine[m.ProgramId];
                string gone = m.Why switch { "retired" => "retired", "left" => "left for another program", "nba" => "left for the NBA", _ => "was let go" };
                return t.CoachName is "" or "Interim coach" ? new HotSeat.NewFace(t, "", $"{m.Out} {gone}")
                    : new HotSeat.NewFace(t, t.CoachName, m.Why == "you" ? "Took your old job" : $"Takes over from {m.Out}, who {gone}");
            }).ToList();
        }
        return ContextOf(HumanTeam).Teams.Where(t => t != HumanTeam && Job.CoachSince.ContainsKey(t.Id))
            .Select(t => (Team: t, Since: Job.CoachSince[t.Id])).Where(x => Today.DayNumber - x.Since.DayNumber < 240)
            .OrderByDescending(x => x.Since).ThenBy(x => x.Team.Id)
            .Select(x => (x.Team, Open: x.Team.CoachName is "" or "Interim coach", On: x.Since.ToString("MMMM d", System.Globalization.CultureInfo.InvariantCulture)))
            .Select(x => new HotSeat.NewFace(x.Team, x.Open ? "" : x.Team.CoachName, x.Open ? $"Looking for a coach since {x.On}" : $"Hired {x.On}")).ToList();
    }
}
