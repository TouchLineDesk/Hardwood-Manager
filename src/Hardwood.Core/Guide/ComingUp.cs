using System.Globalization;
using Hardwood.Core.College;
using Hardwood.Core.Season;

namespace Hardwood.Core.Guide;

/// <summary>
/// Run 602 (Danny's first session): what a first-season college coach has to look forward to. Between the last step of November and
/// conference play nothing on Home said that anything was coming. On a day without a step it shows the next three dates that matter: the next
/// growth day, recruiting's next date, conference play, the rival, the conference tournament and Selection Sunday. All of it is read from the
/// calendar and the schedule: nothing is saved and no random number is drawn.
/// </summary>
/// <param name="Page">The page it opens.</param>
public sealed record ComingUp(DateOnly Date, string Title, string Why, string Page)
{
    public const int Shown = 3;
    public string When => Date.ToString("ddd, MMM d", CultureInfo.InvariantCulture);

    /// <summary>The next <see cref="Shown"/> dates, soonest first; empty where the first month's guide isn't on, before the first game and from
    /// Selection Sunday on: the bracket tells the rest.</summary>
    public static IReadOnlyList<ComingUp> For(GameSession s, GuideProgress progress, GuideLevel level)
    {
        if (!FirstMonth.On(s, progress, level) || s.MyGamesDone || s.Today >= MarchCalendar.SelectionSunday(s.League.Season) || FirstWeek.GamesCoached(s) == 0) return Array.Empty<ComingUp>();
        var c = s.World.College!; var today = s.Today; int cls = c.RecruitingClass(today), year = s.League.Season;
        var mine = s.MyGames(); var all = new List<ComingUp>();
        var month = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
        if (MonthlyGrowth.FallsOn(month)) all.Add(new(month, "Your players improve", "Young players get a little better on the first of each month, and playing more helps.", "Roster"));
        if (s.TrailOpen && c.OpenScholarships(s.HumanTeam, cls) > 0)
        {
            all.Add(new(CollegeWorld.EarlySigningStart(cls), "Recruits can start signing", "From this day a high-school senior who picks us signs at once.", "Recruiting"));
            all.Add(new(CollegeWorld.EarlySigningEnd(cls), "Last day to sign early", "After this, recruits still pick a school, but fewer of them each week until the spring.", "Recruiting"));
            all.Add(new(new DateOnly(cls, 3, 1), "Recruits decide faster", "Most recruits who are still free pick their school in March and April.", "Recruiting"));
        }
        int? rivalId = FirstMonth.RivalId(s);
        if (FirstMonth.FirstConferenceGame(mine) is { } first)
            all.Add(new(first.Date, "Our first conference game", $"The games against our own league, the {s.MyConference!.Short}, decide our place in its table.", "Standings"));
        if (mine.Where(g => !g.Played && g.Rivalry != null && g.Opponent.Id == rivalId).MinBy(g => g.Date) is { } rival)
            all.Add(new(rival.Date, $"Our rival: {rival.Versus(rival.Opponent.City)}", $"{rival.Opponent.TheFullNameCap}: {rival.Rivalry!.Label}.", "Schedule & Results"));
        if (s.MyConference is { } conf && Plays(c, $"{conf.Short} tournament", s.HumanTeam.Id))
        {
            int places = c.TournamentPlaces(conf.Key), members = s.MyStandings.All().Count;
            all.Add(new(MarchCalendar.ConferenceTournament(c.Season.Year, c.Season.Weekdays, c.TournamentRounds(conf.Key))[0], $"The {conf.Short} tournament", (places < members ? $"The best {places} of {members} play in it. " : "") + "Win it and we're in March Madness, whatever our record is.", "Standings"));
        }
        all.Add(new(MarchCalendar.SelectionSunday(year), "March Madness teams are named", "Selection Sunday: 68 teams get in.", "College"));
        return all.Where(x => x.Date > today).OrderBy(x => x.Date).Take(Shown).ToList();
    }

    /// <summary>Still able to play in it: always before it is drawn, then only a team in the field.</summary>
    private static bool Plays(CollegeWorld c, string tournament, int id) => !c.Season.Games.Any(g => g.Event == tournament) || c.FirstRoundOf(tournament, id) >= 0;
}
