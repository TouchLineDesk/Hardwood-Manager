using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 254: H124 (#933). A coach sacked by a pro club with a low reputation waits: no club decides on an application
/// for four weeks (a sacking at the season review waits out the summer, whose date stands still), and the top clubs at his
/// old level are long shots until his name recovers.</summary>
public class Run254SackedCoachTests
{
    private readonly ITestOutputHelper _out;
    public Run254SackedCoachTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A_top_club_at_his_level_is_a_long_shot_and_a_weaker_one_is_not()
    {
        var (_, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var club = world.Clubs.First(t => t.FullName.Contains("Lietkabelis"));
        var s = GameSession.NewGame(31, club.Id, null);
        s.Coach.Reputation = 30;
        var mine = s.HumanTeam;
        s.Fire();
        Assert.Equal(3, s.SackedFromLevel);
        var league = s.ContextOf(mine).Teams.Where(t => t != mine).OrderByDescending(t => s.JobPrestige(t)).ToList();
        var top = league.First();
        var weak = league.Last();
        Assert.True(s.IsTopClub(top));
        Assert.False(s.IsTopClub(weak));
        double Base(Team t) => Board.HireChance(s.Coach, s.ContextOf(t), t);
        _out.WriteLine($"{top.FullName}: {Base(top):P0} → {s.HireChanceFor(top):P1}; {weak.FullName}: {Base(weak):P0} → {s.HireChanceFor(weak):P1}");
        Assert.Equal(Base(top) * GameSession.SackedProTopClubFactor, s.HireChanceFor(top), 9);
        Assert.Equal(Base(weak), s.HireChanceFor(weak), 9);
        // The top third, no more.
        int topCount = league.Count(s.IsTopClub);
        Assert.InRange(topCount, 1, (league.Count + 1) / 3 + 1);
        // A high reputation gets a top club's ear again.
        s.Coach.Reputation = GameSession.SackedProReputation;
        Assert.Equal(Base(top), s.HireChanceFor(top), 9);
    }

    [Fact]
    public void Sacked_in_the_season_no_club_decides_for_four_weeks()
    {
        var s = GameSession.NewGame(31, 3, null);
        s.Coach.Reputation = 40;
        int guard = 0;
        while ((s.Phase != SessionPhase.RegularSeason || s.MyRecord.Games < 12) && guard++ < 200) s.AdvanceDay();
        var sackedOn = s.Today;
        s.Fire();
        Assert.Equal(sackedOn.AddDays(GameSession.SackedWaitDays), s.Job.ClubsWaitUntil);
        Assert.True(s.ClubsWaiting);
        var outOfWork = s.Inbox.First(m => m.Title == "Out of work");
        _out.WriteLine(outOfWork.Body);
        Assert.Contains($"none will decide on an application before {s.Job.ClubsWaitUntil:MMM d}", outOfWork.Body);
        Assert.Contains("top clubs at your old level are long shots", outOfWork.Body);

        var target = s.League.Teams.Where(t => t != s.HumanTeam).OrderBy(t => s.JobPrestige(t)).First();
        s.CoachLeaves(target, "fired");
        Assert.Null(s.Apply(target.Id));
        var v = s.Job.Vacancies.First(x => x.TeamId == target.Id);
        Assert.Equal(s.Job.ClubsWaitUntil, v.DecideOn);
        Assert.Equal($"Applied · decision by {v.DecideOn:MMM d}", s.WaitingStatus(v));
        while (s.Today < s.Job.ClubsWaitUntil!.Value) { Assert.Equal("applied", v.Status); s.AdvanceDay(); }
        Assert.False(s.ClubsWaiting);
        Assert.Null(s.WaitingStatus(v));
        for (int i = 0; i < 3 && v.Status == "applied"; i++) s.AdvanceDay();
        _out.WriteLine($"Sacked {sackedOn}, answered by {s.Today}: {v.Status}");
        Assert.True(v.Status is "offered" or "rejected", v.Status);
        Assert.True(s.Today.DayNumber - sackedOn.DayNumber >= GameSession.SackedWaitDays);
    }

    /// <summary>The review of PR #322: a sacking in the season's last weeks (or at the season review, still in the
    /// Postseason phase) would have promised a date the summer never reaches. The wait is then the summer.</summary>
    [Fact]
    public void Sacked_in_the_run_in_the_wait_is_the_summer_and_says_so()
    {
        var s = GameSession.NewGame(31, 3, null);
        s.Coach.Reputation = 40;
        int guard = 0;
        var late = new DateOnly(s.League.Season + 1, 4, 10);
        while (s.Today < late && s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
        Assert.NotEqual(SessionPhase.Offseason, s.Phase);
        s.Fire();
        Assert.True(s.WaitsOutSummer);
        Assert.Equal(new DateOnly(s.League.Season + 1, 9, 1), s.Job.ClubsWaitUntil);
        var outOfWork = s.Inbox.First(m => m.Title == "Out of work");
        _out.WriteLine($"{s.Today} ({s.Phase}): {outOfWork.Body}");
        Assert.Contains("none will decide on an application before the summer is over", outOfWork.Body);
    }

    [Fact]
    public void A_high_reputation_coach_and_a_resignation_do_not_wait()
    {
        var s = GameSession.NewGame(31, 3, null);
        s.Coach.Reputation = GameSession.SackedProReputation + 10;
        s.Fire();
        Assert.Null(s.Job.ClubsWaitUntil);
        Assert.False(s.ClubsWaiting);
        Assert.Equal("", s.SackingNote());

        var r = GameSession.NewGame(31, 3, null);
        r.Coach.Reputation = 20;
        Assert.Null(r.Resign());
        Assert.Null(r.Job.ClubsWaitUntil);
        Assert.Equal("", r.SackingNote());
    }

    [Fact]
    public void Sacked_at_the_season_review_the_summer_passes_before_any_answer_and_a_new_job_clears_the_wait()
    {
        var s = GameSession.NewGame(9, 1, null);
        s.Coach.Reputation = 35;
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        if (s.Employed) s.Fire();
        Assert.True(s.ClubsWaiting);
        Assert.True(s.WaitsOutSummer);
        Assert.Equal(new DateOnly(s.League.Season + 1, 9, 1), s.Job.ClubsWaitUntil);
        var summerDay = s.Today;
        foreach (var t in s.League.Teams.Where(t => t != s.HumanTeam).OrderBy(t => s.JobPrestige(t)).Take(3)) s.CoachLeaves(t, "fired");
        var applied = s.Job.Vacancies.Where(v => v.Status == "open").Take(3).ToList();
        Assert.NotEmpty(applied);
        foreach (var v in applied) Assert.Null(s.Apply(v.TeamId));
        Assert.Contains(s.Inbox, m => m.Title.StartsWith("Application sent") && m.Body.Contains("they'll answer once the summer is over"));
        Assert.Equal("Applied · clubs answer once the summer is over", s.WaitingStatus(applied[0]));
        Assert.Contains("before the summer is over", s.SackingNote());

        while (s.Phase == SessionPhase.Offseason && guard++ < 900)
        {
            Assert.All(applied, v => Assert.Equal("applied", v.Status));
            Assert.Equal(summerDay, s.Today);
            if (s.Offseason!.Phase == OffseasonPhase.Draft && !s.Offseason.DraftComplete) s.Offseason.AutoDraftUntil(null);
            s.AdvanceOffseason();
        }
        Assert.Equal(SessionPhase.Preseason, s.Phase);
        Assert.False(s.ClubsWaiting);
        for (int i = 0; i < 5 && applied.Any(v => v.Status == "applied"); i++) s.AdvanceDay();
        _out.WriteLine(string.Join("; ", applied.Select(v => $"{s.FindTeam(v.TeamId)!.FullName}: {v.Status}")));
        Assert.All(applied, v => Assert.True(v.Status is "offered" or "rejected", v.Status));

        if (applied.FirstOrDefault(v => v.Status == "offered") is { } offer)
        {
            Assert.Null(s.AcceptOffer(offer.TeamId));
            Assert.Null(s.Job.ClubsWaitUntil);
        }
    }
}
