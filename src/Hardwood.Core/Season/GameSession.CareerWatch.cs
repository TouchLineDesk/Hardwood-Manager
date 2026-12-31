using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Milestones celebrated on the night (Danny's `danny-choices-dec16`, run 454). The record book still finds every career
/// milestone after each game (<see cref="RecordBook.CheckMilestones"/>); this adds the night around the big ones: who is in
/// reach before a game (the live tip and Home's milestone watch), the live call (<see cref="Presentation.GameCalls"/>'s
/// watch) and the inbox story told as the night it was. News budget (`danny-safeguards-dec14`): no new message; your
/// player's milestone message already existed, it now says how the night went.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>H1013 (run B6): a mark a career from before v0.603.0 recorded for a real man whose earlier seasons aren't on record ("passed 1,000
    /// points" of a tenth-season man): kept in the save, but no page tells it until the career played here is most of his (<see cref="RealWorld.RealCareers.Counted"/>).</summary>
    public bool RealMark(Milestone m) => RealWorld.RealCareers.Counted(m.PlayerName, League.Careers.GetValueOrDefault(m.PlayerId));


    /// <summary>The big career steps the players in tonight's top-league game could pass in it, home side first. Empty for
    /// a game outside the top league (its careers are the top league's), college and national games.</summary>
    public List<CareerMark> CareerMarksTonight(Team home, Team away)
    {
        var list = new List<CareerMark>();
        // Run 493 (L9): a lower-league game watches its men's lower-league careers.
        if (CountsForLowerCareers(home, away, Today)) { list.AddRange(LowerMarksFor(home)); list.AddRange(LowerMarksFor(away)); return list; }
        // Review (PR #535): only a regular-season game counts toward careers (the playoffs and the cup's knockouts don't).
        if (!CountsForCareers(home, away, Today)) return list;
        foreach (var t in new[] { home, away })
            list.AddRange(CareerMarksFor(t));
        return list;
    }

    /// <summary>One club's players within reach of a big career step in their next game (fit players only).</summary>
    public List<CareerMark> CareerMarksFor(Team t)
    {
        var list = new List<CareerMark>();
        // Review: in the summer the careers already hold last season's stats (until the new season is drawn).
        if (!League.Teams.Contains(t) || Phase is not (SessionPhase.Preseason or SessionPhase.RegularSeason)) return list;
        foreach (var p in t.Roster.Where(p => !p.IsHurt(Today)).OrderBy(p => p.Id))
        {
            var career = League.Careers.GetValueOrDefault(p.Id);
            if (!RealWorld.RealCareers.Counted(p.Name, career)) continue;   // H1006
            var s = Stats.GetValueOrDefault(p.Id);
            int games = (career?.Games ?? 0) + (s?.Games ?? 0);
            if (games == 0) continue;
            var totals = new (string stat, int total, double perGame)[]
            {
                ("points", (career?.Points ?? 0) + (s?.Points ?? 0), PerGame(s?.Points, s?.Games, career?.Points, career?.Games)),
                ("rebounds", (career?.Rebounds ?? 0) + (s == null ? 0 : s.OReb + s.DReb), PerGame(s == null ? null : s.OReb + s.DReb, s?.Games, career?.Rebounds, career?.Games)),
                ("assists", (career?.Assists ?? 0) + (s?.Assists ?? 0), PerGame(s?.Assists, s?.Games, career?.Assists, career?.Games)),
                ("games", games, 1),
            };
            foreach (var (stat, total, perGame) in totals)
            {
                if (stat == "games" && career != null && !RealWorld.RealCareers.GamesKnown(p.Name, career)) continue;   // H971
                if (CareerWatch.Next(stat, total) is not { } at) continue;
                if (League.Records.Milestones.Any(m => m.PlayerId == p.Id && m.Stat == stat && m.Threshold == at)) continue;
                if (CareerWatch.InReach(stat, at - total, perGame)) list.Add(new CareerMark(p.Id, p.Name, stat, at, total));
            }
        }
        return list;
    }

    /// <summary>A top-league regular-season game on <paramref name="date"/> between the two (the games career totals count).</summary>
    internal bool CountsForCareers(Team home, Team away, DateOnly date) =>
        Phase is (SessionPhase.Preseason or SessionPhase.RegularSeason) && League.Teams.Contains(home) && League.Teams.Contains(away)
        && Schedule.Any(x => x.Date == date && x.Home == home && x.Away == away && !Results.ContainsKey(x.Index));

    private static double PerGame(int? seasonTotal, int? seasonGames, int? careerTotal, int? careerGames) =>
        seasonGames is > 0 ? (double)seasonTotal!.Value / seasonGames.Value
        : careerGames is > 0 ? (double)careerTotal!.Value / careerGames.Value : 0;

    /// <summary>Home's milestone watch: your players within reach of a big career step in your next game (today's included),
    /// with that game. Empty out of work, in college, or with no top-league game next.</summary>
    public (MyGame Game, List<CareerMark> Marks)? MilestoneWatch()
    {
        if (!Employed || InCollege || NextMyGame is not { } g) return null;
        var home = g.Home ? HumanTeam : g.Opponent; var away = g.Home ? g.Opponent : HumanTeam;
        bool lower = CountsForLowerCareers(home, away, g.Date);   // run 493 (L9)
        if (!lower && !CountsForCareers(home, away, g.Date)) return null;
        var marks = lower ? LowerMarksFor(HumanTeam) : CareerMarksFor(HumanTeam);
        return marks.Count == 0 ? null : (g, marks);
    }

    /// <summary>The inbox story of your player's milestone night: who it was against, what he had in the game and how it
    /// finished (the game is over when it's told).</summary>
    internal string MilestoneNight(Milestone m, PlayerLine l, Team us, Team opp, GameResult r)
    {
        int game = m.Stat switch { "points" => l.Points, "rebounds" => l.Rebounds, "assists" => l.Assists, _ => 0 };
        bool home = r.Home.Team == us;
        int usPts = home ? r.Home.Points : r.Away.Points, themPts = home ? r.Away.Points : r.Home.Points;
        string where = home ? "at home" : opp.InTheirCity;
        string result = usPts > themPts ? $"{Presentation.GameCalls.Article(usPts)} {usPts}-{themPts} win" : $"{Presentation.GameCalls.Article(themPts)} {themPts}-{usPts} loss";
        string first = m.Stat == "games"
            ? $"{m.PlayerName} played the {CareerWatch.Ordinal(m.Threshold)} game of his career tonight, against the {opp.FullName} {where} ({result})."
            : $"{m.PlayerName} passed {m.Threshold:N0} career {m.Stat} tonight against the {opp.FullName} {where}, with {game} in the game ({result}).";
        string crowd = home ? "The game stopped for a moment while the building stood, and his teammates met him at the bench."
            : "The home crowd stood to applaud him, and his teammates met him at the bench.";
        return $"{first} {crowd}";
    }
}
