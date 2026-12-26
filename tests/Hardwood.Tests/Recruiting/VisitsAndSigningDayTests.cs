using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// K75 B (critic review #34, Danny's pick): recruiting gets its moments. An official visit can be hosted at a chosen home game,
/// where the result and the crowd decide how much it sells; National Signing Day is one story with the class reveal and the
/// class-rank race.
/// </summary>
public class VisitsAndSigningDayTests(ITestOutputHelper output)
{
    private static (GameSession s, string dir, string path) Career(string name, ulong seed = 31)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        int id = world.College!.Programs.First(p => p.FullName.StartsWith(name)).Id;
        var dir = Path.Combine(Path.GetTempPath(), $"hw439-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        return (GameSession.NewGame(seed, id, path), dir, path);
    }

    private static List<(Player p, Recruit r)> Seniors(CollegeWorld c, DateOnly today, int n) =>
        c.ClassOf(c.RecruitingClass(today)).Select(x => (x, c.Recruits[x.Id]))
         .Where(x => x.Item2.CommittedTo == null && x.Item2.CourtedBy == null && x.Item2.Stars <= 3)
         .Take(n).ToList();

    [Fact]
    public void A_visit_at_a_home_game_lands_by_the_result_and_the_crowd()
    {
        var (s, _, _) = Career("Duke");
        var c = s.TrailWorld!; var me = s.HumanTeam;
        var picks = Seniors(c, s.Today, 3);
        var games = c.VisitGames(me, picks[0].r, s.Today);
        Assert.NotEmpty(games);
        output.WriteLine($"{games.Count} home games to visit: " + string.Join(", ", games.Take(12).Select(x => $"{x.Date:MMM d}")));
        Assert.All(games, g => { Assert.Equal(me.Id, g.HomeId); Assert.False(g.IsNeutral()); Assert.True(g.Date > s.Today); });
        var g = games[0];
        c.TrailWeek = CollegeWorld.MondayOf(s.Today); c.TrailHours = CollegeWorld.WeeklyHours;

        string said = s.BookVisitProspect(picks[0].p, g.Date);
        output.WriteLine(said);
        Assert.Contains("will take his official visit", said);
        Assert.Equal(g.Date, picks[0].r.VisitGame);
        Assert.True(picks[0].r.OfficialVisit);
        Assert.Equal(CollegeWorld.WeeklyHours - CollegeWorld.OfficialVisitHours, c.TrailHours);
        // A booked visit hasn't happened: his pitch isn't heard until the game (review).
        picks[0].r.Pitch = CollegeWorld.PriorityOf(picks[0].p);
        Assert.False(CollegeWorld.HeardPitch(picks[0].r));
        // Once: no second booking, no weekend visit on top, and an away game can't be booked.
        Assert.Contains("already coming", s.BookVisitProspect(picks[0].p, g.Date));
        Assert.Contains("already coming", s.OfficialVisitProspect(picks[0].p));
        var away = c.GamesOf(me.Id).First(x => x.HomeId != me.Id && !x.Played);
        Assert.Contains("no home game", s.BookVisitProspect(picks[1].p, away.Date));
        s.BookVisitProspect(picks[1].p, g.Date);

        // The game is played: a 12-point win, then the same visit after a 9-point loss for the other recruit.
        var (fill, count) = c.CrowdAt(g);
        double before0 = picks[0].r.Interest, before1 = picks[1].r.Interest;
        foreach (var (_, r) in picks.Take(2)) { r.Pitch = null; r.PitchChosen = true; }
        g.HomePts = 80; g.AwayPts = 68; g.AwayRank = c.Rank(g.AwayId);
        picks[1].r.VisitGame = null; // settle one at a time
        c.SettleVisits(me, g.Date);
        double won = picks[0].r.Interest - before0;
        Assert.Equal(18 * CollegeWorld.ContactScale(picks[0].r) * CollegeWorld.VisitResultLift(12) * CollegeWorld.VisitCrowdLift(fill), won, 2);
        Assert.Null(picks[0].r.VisitGame);
        Assert.Contains($"beat ", picks[0].r.VisitNote);
        Assert.Contains($"{count:N0}", picks[0].r.VisitNote);

        picks[1].r.VisitGame = g.Date;
        g.HomePts = 60; g.AwayPts = 69;
        c.SettleVisits(me, g.Date);
        double lost = picks[1].r.Interest - before1;
        Assert.Equal(18 * CollegeWorld.ContactScale(picks[1].r) * CollegeWorld.VisitResultLift(-9) * CollegeWorld.VisitCrowdLift(fill), lost, 2);
        Assert.True(won > lost * 1.6, $"a win sells the visit far better than a loss ({won:0.0} v {lost:0.0})");
        var notes = c.TakeVisitNotes(me);
        notes.ForEach(output.WriteLine);
        Assert.Equal(2, notes.Count);
        Assert.Contains(notes, n => n.Contains("lose to"));
        // H835 (run 550): a big gain isn't a flop, whatever the game did to it.
        Assert.Contains(lost >= 10 ? "The visit went well; the defeat cost it a little." : lost >= 0 ? "." : "", notes.Single(n => n.Contains("lose to")));
        Assert.Empty(c.TakeVisitNotes(me));
    }

    [Fact]
    public void A_booked_visit_is_told_in_the_results_message_and_survives_a_reload()
    {
        var (s, dir, path) = Career("Duke");
        var c = s.TrailWorld!; var me = s.HumanTeam;
        var (p, r) = Seniors(c, s.Today, 1)[0];
        var g = c.VisitGames(me, r, s.Today)[0];
        c.TrailWeek = CollegeWorld.MondayOf(s.Today); c.TrailHours = CollegeWorld.WeeklyHours;
        s.BookVisitProspect(p, g.Date);

        s.SaveNow();
        SqliteConnection.ClearAllPools();
        var copy = Path.Combine(dir, "copy.hwsave");
        File.Copy(path, copy, true);
        var back = GameSession.Load(copy);
        var br = back.World.College!.Recruits[p.Id];
        Assert.Equal(g.Date, br.VisitGame);
        Assert.True(br.OfficialVisit);

        int guard = 0;
        while (back.Today <= g.Date.AddDays(8) && guard++ < 120) back.AdvanceDay();
        Assert.Null(br.VisitGame);
        var msg = back.Inbox.FirstOrDefault(m => GameSession.IsResultsTitle(m.Title) && m.Body.Contains("Official visits:\n• "));
        Assert.NotNull(msg);
        Assert.Contains(p.Name, msg!.Body);
        output.WriteLine(msg.Body);
    }

    [Fact]
    public void National_signing_day_is_one_story_with_the_reveal_and_the_race()
    {
        var (s, _, _) = Career("Duke");
        var c = s.TrailWorld!; var me = s.HumanTeam;
        int cls = c.RecruitingClass(s.Today);
        var signing = CollegeWorld.SigningDay(cls);
        int guard = 0;
        while (s.Today <= signing && guard++ < 400) s.AdvanceDay();

        var marks = c.RaceOf(me.Id, cls);
        Assert.True(marks.Count >= 20, $"a mark every Monday from the autumn ({marks.Count})");
        Assert.All(marks, m => Assert.Equal(DayOfWeek.Monday, m.Date.DayOfWeek));
        var day = s.Inbox.Where(m => m.Title.StartsWith("National Signing Day")).ToList();
        Assert.Single(day);
        Assert.True(SigningDayShow.IsStory(s, day[0]));   // run 535: its link opens the board
        Assert.Equal(day[0].Date, SigningDayShow.Build(c, me.Id)!.Day);
        output.WriteLine(day[0].Title + "\n" + day[0].Body);
        Assert.Contains("The race tonight", day[0].Body);
        Assert.Contains("Our class", day[0].Body);
        // The next class's road calendar rides the story instead of a message of its own the next morning (news budget).
        Assert.Contains($"Next: the Class of {cls + 1}", day[0].Body);
        s.AdvanceDay(); s.AdvanceDay();
        Assert.DoesNotContain(s.Inbox, m => m.Title == $"On the road: the Class of {cls + 1}");
        // The day's signatures are in the story, not a message each.
        Assert.DoesNotContain(s.Inbox, m => m.Body.Contains("signed with you on signing day"));
        int rank = CollegeWorld.RankIn(c.ClassRanking(cls), me.Id);
        if (rank > 0) Assert.Contains($"No. {rank} tonight", day[0].Body);
    }
}
