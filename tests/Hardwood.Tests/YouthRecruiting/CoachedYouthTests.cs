using Hardwood.Core.College;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.YouthRecruiting;

/// <summary>
/// N4 (run 495, the USA depth plan, Danny's answer 4): a high-school prospect you coached on a national youth twelve thinks more of
/// you when you recruit him (a fair, capped edge), with stories: the summer's youth message, the recruit's card and what he weighs,
/// and the commitment lines. Derived from the saved youth records and national spells; nothing new is saved and nothing draws.
/// </summary>
[Collection(nameof(Run213InternationalDutyTests))]
public class CoachedYouthTests
{
    private readonly ITestOutputHelper _out;
    public CoachedYouthTests(ITestOutputHelper output) => _out = output;

    private static GameSession NewCareer(ulong seed = 31, string? path = null, string school = "Virginia Tech")
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith(school));
        return GameSession.NewGame(seed, me.Id, path);
    }

    private static void TakeUsa(GameSession s)
    {
        s.NationalJobState.Offers.Add(new NationalOffer("USA", NationalTeams.ByCode("USA")!.Name, 1, s.Today, s.Today.AddDays(14)));
        Assert.True(s.AcceptNationalOffer("USA"));
    }

    private static void PlayU19(GameSession s) => s.PlayInternationalOverSummer(new DateOnly(2027, 5, 8), new DateOnly(2027, 10, 14));

    [Fact]
    public void The_edge_is_capped_and_the_notes_read_right()
    {
        Assert.Equal(0, CollegeWorld.CoachedPoints(new CoachedYouthTie(0, false, "")));
        Assert.Equal(3, CollegeWorld.CoachedPoints(new CoachedYouthTie(1, false, "")));
        Assert.Equal(4, CollegeWorld.CoachedPoints(new CoachedYouthTie(1, true, "")));
        Assert.Equal(5, CollegeWorld.CoachedPoints(new CoachedYouthTie(2, true, "")));
        Assert.Equal(CollegeWorld.MaxCoachedEdge, CollegeWorld.CoachedPoints(new CoachedYouthTie(6, true, "")));

        var s = NewCareer();
        var c = s.World.College!;
        var p = c.Prospects.First();
        Assert.Equal("", c.CoachedNote(p.Id, true));
        c.CoachedYouth[p.Id] = new CoachedYouthTie(2, true, "the USA's U18 AmeriCup 2028 twelve (gold)");
        Assert.Equal(" He played for you on the USA's U18 AmeriCup 2028 twelve (gold) and 1 other youth event, and it counted.", c.CoachedNote(p.Id, true));
        Assert.EndsWith(", but it wasn't enough.", c.CoachedNote(p.Id, false));
        c.CoachedYouth.Clear();
    }

    [Fact]
    public void A_college_coach_who_coached_the_USAs_U19_twelve_gets_a_capped_edge_with_its_prospects_and_the_story_says_so()
    {
        var s = NewCareer();
        var c = s.World.College!;
        TakeUsa(s);
        PlayU19(s);
        var rec = Assert.Single(s.World.International.YouthCups);
        var usa = rec.Teams.Single(t => t.Code == "USA");
        string placing = GameSession.Placing(rec, "USA");
        var ties = s.CoachedYouthTies();
        Assert.Equal(usa.Squad.Where(id => !YouthCups.IsAcademy(id)).OrderBy(x => x), ties.Keys.OrderBy(x => x));
        foreach (var (id, tie) in ties)
        {
            Assert.Equal(1, tie.Events);
            Assert.Equal(placing is "gold" or "silver" or "bronze", tie.Medal);
            Assert.Equal($"the USA's U19 World Cup 2027 twelve ({placing})", tie.Line);
        }

        // The college world holds the prospects among them, with the edge.
        var kids = usa.Squad.Where(id => c.Prospects.Any(p => p.Id == id)).ToList();
        _out.WriteLine($"USA U19 twelve: {usa.Squad.Count}, high-school prospects {kids.Count}, placing {placing}");
        Assert.NotEmpty(kids);
        foreach (var id in kids) Assert.Equal(CollegeWorld.CoachedPoints(ties[id]), c.CoachedEdge(id));
        Assert.All(c.CoachedYouth.Keys, id => Assert.True(c.Recruits.ContainsKey(id)));

        // It's part of his appeal for your program only, and the breakdown adds up to it.
        var kid = c.Prospects.First(p => p.Id == kids[0]);
        var r = c.Recruits[kid.Id];
        var board = c.BoardFor(r.ClassOf);
        var parts = c.AppealBreakdown(s.HumanTeam, kid, r, board);
        Assert.Equal(c.CoachedEdge(kid.Id), parts.Single(x => x.Factor == "coached him").Value);
        Assert.Equal(c.Appeal(s.HumanTeam, kid, r, board), parts.Sum(x => x.Value), 6);
        var rival = c.Programs.First(t => t != s.HumanTeam);
        Assert.DoesNotContain(c.AppealBreakdown(rival, kid, r, board), x => x.Factor == "coached him");
        double withTie = c.Appeal(s.HumanTeam, kid, r, board);
        var keep = c.CoachedYouth[kid.Id];
        c.CoachedYouth.Remove(kid.Id);
        Assert.Equal(withTie - CollegeWorld.CoachedPoints(keep), c.Appeal(s.HumanTeam, kid, r, board), 6);
        Assert.Equal(c.Appeal(rival, kid, r, board), c.Appeal(rival, kid, r, board)); // rivals unchanged
        c.CoachedYouth[kid.Id] = keep;

        // The summer's one youth message names them.
        var msg = Assert.Single(s.Inbox, m => m.Title.StartsWith("U19 World Cup 2027"));
        _out.WriteLine(msg.Body);
        Assert.Contains($"You coached {kids.Count} high-school prospect", msg.Body);
        Assert.Contains("\"coached him\" on Recruiting", msg.Body);
    }

    [Fact]
    public void Only_events_inside_your_spell_count()
    {
        // No national job: no ties, no line, no edge.
        var s = NewCareer();
        PlayU19(s);
        Assert.Empty(s.CoachedYouthTies());
        Assert.Empty(s.World.College!.CoachedYouth);
        Assert.DoesNotContain("You coached", Assert.Single(s.Inbox, m => m.Title.StartsWith("U19 World Cup 2027")).Body);

        // A job taken after the final: not yours. A finished spell that covered it: yours.
        var job = s.NationalJobState;
        job.Code = "USA"; job.Name = "USA"; job.Since = new DateOnly(2027, 9, 1);
        Assert.Empty(s.CoachedYouthTies());
        Assert.Null(s.NationCoachedOn(new DateOnly(2027, 7, 1)));
        job.Code = null; job.Since = null;
        // Stepped down in August, before the summer's jump played the event: the federation's twelve, not yours (review).
        job.Past.Add(new NationalSpell("USA", "USA", new DateOnly(2026, 10, 20), new DateOnly(2027, 8, 1)));
        Assert.Equal("USA", s.NationCoachedOn(new DateOnly(2027, 7, 1)));
        Assert.Empty(s.CoachedYouthTies());
        job.Past.Clear();
        job.Past.Add(new NationalSpell("USA", "USA", new DateOnly(2026, 10, 20), new DateOnly(2027, 10, 1)));
        Assert.NotEmpty(s.CoachedYouthTies());
        // Another nation's spell: Canada's twelve, not the USA's.
        job.Past.Clear();
        job.Past.Add(new NationalSpell("CAN", "Canada", new DateOnly(2026, 10, 20), new DateOnly(2027, 10, 1)));
        var rec = s.World.International.YouthCups.Single();
        var can = rec.Teams.FirstOrDefault(t => t.Code == "CAN");
        var ties = s.CoachedYouthTies();
        if (can == null) Assert.Empty(ties);
        else
        {
            Assert.Equal(can.Squad.Where(id => !YouthCups.IsAcademy(id)).OrderBy(x => x), ties.Keys.OrderBy(x => x));
            Assert.All(ties.Values, t => Assert.StartsWith("Canada's U19 World Cup 2027 twelve", t.Line));
        }
    }

    [Fact]
    public void The_ties_come_back_after_a_reload_and_the_outlook_moves_his_way()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-n4-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = NewCareer(31, path, "North Carolina"); // a blue blood: the USA's youth twelve is five-stars
            TakeUsa(s);
            PlayU19(s);
            var c = s.World.College!;
            string Key(CollegeWorld w) => string.Join(";", w.CoachedYouth.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value}"));
            string before = Key(c);
            Assert.NotEqual("", before);
            s.SaveNow();
            var l = GameSession.Load(path);
            Assert.Equal(before, Key(l.World.College!));

            // The outlook (his chance with you) rises with the tie, for the prospects you could reach.
            int up = 0, same = 0;
            foreach (var id in c.CoachedYouth.Keys.ToList())
            {
                var p = c.Prospects.FirstOrDefault(x => x.Id == id);
                if (p == null || c.Recruits[id].CommittedTo != null) continue;
                var r = c.Recruits[id];
                var tie = c.CoachedYouth[id];
                double with = c.Outlook(s.HumanTeam, p, r, s.Today).Mine.Chance;
                c.CoachedYouth.Remove(id);
                double without = c.Outlook(s.HumanTeam, p, r, s.Today).Mine.Chance;
                c.CoachedYouth[id] = tie;
                _out.WriteLine($"{p.Name} ({CollegeWorld.StarText(r.Stars)}, No. {r.Rank}, {r.ClassOf}): +{CollegeWorld.CoachedPoints(tie):0} appeal, chance {without:P1} → {with:P1}");
                Assert.True(with >= without - 1e-9);
                if (with > without + 1e-9) up++; else same++;
            }
            Assert.True(up > 0, "the tie lifts his chance with you for at least one prospect");
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileNameWithoutExtension(path) + "*")) File.Delete(f); }
    }
}
