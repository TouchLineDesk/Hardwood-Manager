using Hardwood.Core.College;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.International;

/// <summary>
/// The youth pipeline, part 2 (Danny's queue `danny-queue-428-437-dec14`): a recruit's youth events and medals show on his card, his
/// page and the recruiting page, and add a little to the services' rating (no draws); a national coach gets a monthly scouting
/// report on his pool; the youth news stays inside the summer's one message. Also H579: a pro career's world digest puts the
/// high-school recruiting headlines last.
/// </summary>
[Collection(nameof(Run213InternationalDutyTests))]
public class YouthPipelinePart2Tests
{
    private readonly ITestOutputHelper _out;
    public YouthPipelinePart2Tests(ITestOutputHelper output) => _out = output;

    private static GameSession NewCareer(ulong seed = 31)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
        return GameSession.NewGame(seed, me.Id, null);
    }

    private static string Ranks(CollegeWorld c) =>
        string.Join(";", c.Prospects.OrderBy(p => p.Id).Select(p => $"{p.Id}:{c.Recruits[p.Id].Rank}:{c.Recruits[p.Id].Stars}:{c.Recruits[p.Id].Projection}"));

    [Fact]
    public void Youth_honours_come_from_the_records_and_the_buzz_follows_the_rule()
    {
        var s = NewCareer();
        s.PlayInternationalOverSummer(new DateOnly(2027, 5, 8), new DateOnly(2027, 10, 14));
        var rec = Assert.Single(s.World.International.YouthCups);
        var all = YouthHonours.All(s.World.International);
        var goldTeam = rec.Teams.Single(t => t.Code == rec.Gold);
        foreach (var id in goldTeam.Squad)
        {
            var h = Assert.Single(YouthHonours.Of(s.World.International, id));
            Assert.Equal("gold", h.Medal);
            Assert.Equal(h.Line, Assert.Single(all[id]).Line);
            Assert.StartsWith($"{rec.NameOf(rec.Gold)} U19 World Cup 2027: gold", h.Line);
            Assert.Equal($"{rec.NameOf(rec.Gold)} U19 gold", h.Short);
            Assert.InRange(YouthHonours.Buzz(new[] { h }), 4, YouthHonours.MaxBuzz); // named 1 + gold 3 (+ an award)
        }
        if (rec.Mvp is { } mvp) Assert.True(YouthHonours.Of(s.World.International, mvp.PlayerId).Single().Mvp);
        // A twelve out in the group: named, no medal, buzz 1 (2 with the all-tournament five).
        var groupOut = rec.Teams.First(t => GameSession.Placing(rec, t.Code) == "out in the group");
        var plain = YouthHonours.Of(s.World.International, groupOut.Squad[0]).Single();
        Assert.Equal("", plain.Medal);
        Assert.EndsWith("U19", plain.Short);
        Assert.InRange(YouthHonours.Buzz(new[] { plain }), 1, 2);
        Assert.Equal(YouthHonours.MaxBuzz, YouthHonours.Buzz(new[] { plain, plain, plain, plain, plain, plain })); // capped
        Assert.Empty(YouthHonours.Of(s.World.International, int.MaxValue));
    }

    [Fact]
    public void The_services_rerank_with_the_youth_buzz_without_a_draw_and_only_the_classes_it_touches()
    {
        var s = NewCareer();
        var c = s.World.College!;
        // No youth record yet: the buzz changes nothing.
        string before = Ranks(c);
        Assert.Empty(c.ApplyYouthBuzz(_ => 0));
        Assert.Equal(before, Ranks(c));

        // Give one mid-ranked prospect of one class the full buzz: his class re-ranks on projection + buzz; projections stay; the
        // other classes keep their order.
        var cls = c.Prospects.Select(p => c.Recruits[p.Id].ClassOf).Min();
        var target = c.ClassOf(cls).OrderBy(p => c.Recruits[p.Id].Rank).First(p => c.Recruits[p.Id].Rank == CollegeWorld.FiveStars + CollegeWorld.FourStars + 1); // the best 3-star
        var raised = c.ApplyYouthBuzz(id => id == target.Id ? YouthHonours.MaxBuzz : 0);
        var r = c.Recruits[target.Id];
        Assert.Equal(YouthHonours.MaxBuzz, r.Buzz);
        Assert.True(r.Rank < CollegeWorld.FiveStars + CollegeWorld.FourStars + 1);
        Assert.Equal(4, r.Stars);
        var up = Assert.Single(raised);
        Assert.Equal(target.Id, up.P.Id);
        Assert.Equal(3, up.StarsBefore);
        var order = c.ClassOf(cls).OrderBy(p => c.Recruits[p.Id].Rank).Select(p => c.Recruits[p.Id].Projection + c.Recruits[p.Id].Buzz).ToList();
        Assert.Equal(order.OrderByDescending(x => x).ToList(), order);
        var after = Ranks(c).Split(';').ToDictionary(x => x.Split(':')[0], x => x);
        foreach (var line in before.Split(';'))
        {
            var id = int.Parse(line.Split(':')[0]);
            Assert.Equal(line.Split(':')[3], after[line.Split(':')[0]].Split(':')[3]); // projections never move
            if (c.Recruits[id].ClassOf != cls) Assert.Equal(line, after[line.Split(':')[0]]);
        }
        // The same buzz again: nothing moves.
        string now = Ranks(c);
        Assert.Empty(c.ApplyYouthBuzz(id => id == target.Id ? YouthHonours.MaxBuzz : 0));
        Assert.Equal(now, Ranks(c));
    }

    [Fact]
    public void The_summer_jump_sets_every_prospects_buzz_from_his_youth_events_and_tells_it_in_the_one_message()
    {
        var s = NewCareer();
        s.PlayInternationalOverSummer(new DateOnly(2027, 5, 8), new DateOnly(2027, 10, 14));
        var c = s.World.College!;
        var all = YouthHonours.All(s.World.International);
        int buzzed = 0;
        foreach (var p in c.Prospects)
        {
            int want = all.TryGetValue(p.Id, out var l) ? YouthHonours.Buzz(l) : 0;
            Assert.Equal(want, c.Recruits[p.Id].Buzz);
            if (want > 0) buzzed++;
        }
        _out.WriteLine($"prospects with youth buzz: {buzzed}");
        Assert.True(buzzed > 0, "the USA's U19 twelve takes high-school prospects");
        // Still one youth message (the news budget).
        var youth = s.Inbox.Where(m => m.Title.StartsWith("U19 World Cup 2027")).ToList();
        var msg = Assert.Single(youth);
        _out.WriteLine(msg.Body);
        bool anyRaised = msg.Body.Contains("The recruiting services took note:");
        if (anyRaised) Assert.Matches(@"is now a \d-star, No\. \d+ in the class of \d{4}", msg.Body);
    }

    [Fact]
    public void A_national_coach_gets_a_scouting_report_before_a_window_and_a_college_coach_without_a_nation_does_not()
    {
        var s = NewCareer();
        Assert.Null(s.NationalJobState.Code);
        var day = typeof(GameSession).GetMethod("NationalScoutingDay", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var today = typeof(GameSession).GetProperty(nameof(GameSession.Today))!;
        today.SetValue(s, new DateOnly(2026, 11, 1));
        day.Invoke(s, null);
        Assert.DoesNotContain(s.Inbox, x => x.Title.Contains("scouting report"));

        s.NationalJobState.Offers.Add(new NationalOffer("USA", NationalTeams.ByCode("USA")!.Name, 1, s.Today, s.Today.AddDays(14)));
        Assert.True(s.AcceptNationalOffer("USA"));
        today.SetValue(s, new DateOnly(2026, 11, 2));
        day.Invoke(s, null);
        Assert.DoesNotContain(s.Inbox, x => x.Title.Contains("scouting report")); // only on the first of the month
        // H967 (run B2): no window or tournament within five weeks, no report.
        foreach (var quiet in new[] { new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 1), new DateOnly(2027, 5, 1), new DateOnly(2030, 6, 1) }) { today.SetValue(s, quiet); day.Invoke(s, null); }
        Assert.DoesNotContain(s.Inbox, x => x.Title.Contains("scouting report"));
        today.SetValue(s, new DateOnly(2027, 2, 1));
        day.Invoke(s, null);
        var m = Assert.Single(s.Inbox, x => x.Title == $"{s.NationalJobState.Name} scouting report: February 2027");
        _out.WriteLine(m.Body);
        Assert.Matches(@"^Your twelve for the window: \d+ of 12 fit", m.Body);   // H1019 (run B4)
        Assert.Contains("Youth pool: ", m.Body);
        Assert.Contains("under-19s. The best: ", m.Body);
        today.SetValue(s, new DateOnly(2027, 6, 1));   // the World Cup's summer: once, with no form of a season that is over
        day.Invoke(s, null);
        Assert.DoesNotContain("In form", Assert.Single(s.Inbox, x => x.Title.EndsWith("scouting report: June 2027")).Body);
        today.SetValue(s, new DateOnly(2027, 2, 1));
        // A player of the twelve who gets hurt is named, with his return date.
        var team = NationalTeams.For(s, s.Today, window: true).Single(t => t.Nation.Code == "USA");
        var star = team.Squad[0].Player;
        var old = star.Injury;
        try
        {
            star.Injury = new Hardwood.Core.Model.Injury { Name = "Sprained ankle", Occurred = s.Today, ReturnDate = s.Today.AddDays(20) };
            var body = s.NationalScoutingReport("USA", s.Today)!;
            Assert.Contains($"Hurt: {star.Name} (", body);
            Assert.Contains($"back {s.Today.AddDays(20):MMM d}", body);
        }
        finally { star.Injury = old; }
    }

    [Fact]
    public void A_pro_careers_world_digest_puts_the_high_school_recruiting_headlines_last()
    {
        Assert.True(GameSession.IsRecruitHeadline("5-star Jonah Armstrong commits to UCLA Bruins"));
        Assert.True(GameSession.IsRecruitHeadline("4-star A. B. flips from Duke Blue Devils to Kentucky Wildcats"));
        Assert.False(GameSession.IsRecruitHeadline("Detroit Pistons are champions"));
        Assert.False(GameSession.IsRecruitHeadline("Coach commits to the process"));

        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var club = league.Teams.First(t => t.Abbreviation == "SAS");
        var s = GameSession.NewGame(31, club.Id, null);
        s.WorldDigest.Clear();
        s.PostWorld("5-star Jonah Armstrong commits to UCLA Bruins", "He picked UCLA.");
        s.PostWorld("Real Madrid sign a guard", "A transfer.");
        s.PostWorld("3-star Sam Lee commits to Iona Gaels", "He picked Iona.");
        s.PostWorld("Boston Celtics beat the Knicks by 40", "A rout.");
        var order = (IEnumerable<DigestItem>)typeof(GameSession).GetMethod("DigestInOrder", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(s, null)!;
        Assert.Equal(new[] { "Real Madrid sign a guard", "Boston Celtics beat the Knicks by 40", "5-star Jonah Armstrong commits to UCLA Bruins", "3-star Sam Lee commits to Iona Gaels" },
            order.Select(d => d.Title).ToArray());
        Assert.Equal(4, s.WorldDigest.Count); // nothing dropped
    }
}
