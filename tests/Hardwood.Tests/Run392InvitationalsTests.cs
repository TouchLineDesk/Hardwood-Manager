using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 392 (I1, `danny-invitationals-dec10`): ten original invitationals, bidding for the coached program and the computer
/// programs, replies 7-14 days later with a reason, a backup bracket bid that goes out only if the first says no, and fields
/// set on Aug 15 with open places from the conference office's draw. All from stable hashes: no random draws.
/// </summary>
public class Run392InvitationalsTests
{
    private readonly ITestOutputHelper _out;
    public Run392InvitationalsTests(ITestOutputHelper output) => _out = output;

    private static (CollegeWorld c, Hardwood.Core.Model.Team me) World(string school)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        var c = world.College!;
        var me = c.Programs.First(p => p.FullName.StartsWith(school));
        c.ManagedProgramId = me.Id;
        return (c, me);
    }

    [Fact]
    public void The_ten_events_are_original_with_their_slots_and_crests()
    {
        var cat = CollegeWorld.Catalog;
        Assert.Equal(10, cat.Count);
        Assert.Equal(5, cat.Count(e => e.IsBracket));
        Assert.Equal(new[] { 8, 8, 8, 4, 8 }, cat.Where(e => e.IsBracket).Select(e => e.Size));
        Assert.Equal(10, cat.Select(e => e.Name).Distinct().Count());
        Assert.DoesNotContain(cat, e => e.Name.Contains("Women", StringComparison.OrdinalIgnoreCase));
        Assert.All(cat, e => Assert.True(CollegeWorld.CrestPaths.ContainsKey(e.Symbol), e.Name));
        Assert.Single(cat, e => e.InviteOnly);
        Assert.Equal(new DateOnly(2027, 4, 16), CollegeWorld.BidsOpen(2027));
        Assert.Equal(2027, CollegeWorld.InvitationalSeason(new DateOnly(2027, 4, 16)));
        Assert.Equal(2026, CollegeWorld.InvitationalSeason(new DateOnly(2027, 4, 15)));
        Assert.False(CollegeWorld.BiddingOpen(new DateOnly(2027, 8, 1)));
    }

    [Fact]
    public void A_bid_is_answered_in_7_to_14_days_and_the_backup_goes_out_only_if_the_first_says_no()
    {
        var (c, _) = World("George Mason");
        // A mid-major of about the mock-up's prestige (58) in the Southeast: several brackets are open to it.
        var me = c.Programs.Where(t => CollegeWorld.RegionOf(CollegeWorld.HomeState(t)) == "Southeast").OrderBy(t => Math.Abs(c.Prestige[t.Id] - 58)).First();
        c.ManagedProgramId = me.Id;
        var before = new DateOnly(2027, 4, 10);
        Assert.Contains("open from", c.PlaceBid(me, "mele", BidOffer.Standard, false, before, 40));

        var day = new DateOnly(2027, 4, 20);
        var brackets = CollegeWorld.Catalog.Where(e => e.IsBracket && c.EntryBlock(e, me.Id, 40, c.TravelBudget(me.Id)) == null).ToList();
        _out.WriteLine($"{me.Name} prestige {c.Prestige[me.Id]:0}, budget {CollegeWorld.Money(c.TravelBudget(me.Id))}; can enter {string.Join(", ", brackets.Select(e => e.Name))}");
        Assert.True(brackets.Count >= 2);
        Assert.Null(c.PlaceBid(me, brackets[0].Key, BidOffer.Standard, false, day, 40));
        var first = c.MyBids(me.Id, 2027).Single();
        Assert.Equal(BidStatus.Pending, first.Status);
        Assert.InRange(first.ReplyOn.DayNumber - day.DayNumber, 7, 14);
        Assert.Contains("already bid", c.PlaceBid(me, brackets[0].Key, BidOffer.Standard, false, day, 40));

        // A second bracket bid is the backup: it waits for the first.
        Assert.Null(c.PlaceBid(me, brackets[1].Key, BidOffer.ReturnGame, false, day, 40));
        var backup = c.MyBids(me.Id, 2027).Single(b => b.Event == brackets[1].Key);
        Assert.True(backup.Backup);
        Assert.Equal(BidStatus.Queued, backup.Status);

        // A showcase bid, one at a time.
        var show = CollegeWorld.Catalog.First(e => !e.IsBracket && c.EntryBlock(e, me.Id, 40, c.TravelBudget(me.Id) - c.TravelCommitted(me.Id, 2027)) == null);
        Assert.Null(c.PlaceBid(me, show.Key, BidOffer.Standard, false, day, 40));
        var other = CollegeWorld.Catalog.FirstOrDefault(e => !e.IsBracket && e.Key != show.Key && c.EntryBlock(e, me.Id, 40) == null);
        if (other != null) Assert.Contains("One showcase bid", c.PlaceBid(me, other.Key, BidOffer.Standard, false, day, 40));

        // Nothing is answered before its day; then every answer carries a reason.
        Assert.Empty(c.AnswerBids(me.Id, first.ReplyOn.AddDays(-1)).Where(x => x.Bid == first));
        var told = c.AnswerBids(me.Id, new DateOnly(2027, 7, 31));
        foreach (var (b, e, on) in told) _out.WriteLine($"{on:MMM d} {e.Name}: {b.Status} ({b.Reason})");
        Assert.Contains(told, x => x.Bid == first);
        Assert.All(told, x => Assert.False(string.IsNullOrEmpty(x.Bid.Reason)));
        Assert.NotEqual(BidStatus.Pending, first.Status);
        if (first.Status == BidStatus.TurnedDown)
        {
            Assert.NotEqual(BidStatus.Queued, backup.Status); // the backup went out the day the first said no
            Assert.True(backup.Sent == first.ReplyOn || backup.Status == BidStatus.Withdrawn);
        }
        else if (first.Status == BidStatus.Accepted)
            Assert.Equal(BidStatus.Withdrawn, backup.Status);
        // Review: never two live bracket bids. A third bracket bid while one is live is only a backup.
        var third = brackets.Skip(2).FirstOrDefault(e => c.MyBids(me.Id, 2027).All(b => b.Event != e.Key));
        var live = c.MyBids(me.Id, 2027).Where(b => CollegeWorld.EventOf(b.Event)!.IsBracket && b.Status is BidStatus.Pending or BidStatus.Accepted).ToList();
        Assert.True(live.Count <= 1, string.Join(", ", live.Select(b => $"{b.Event} {b.Status}")));
        if (third != null && live.Count == 1 && live[0].Status == BidStatus.Pending)
        {
            Assert.Null(c.PlaceBid(me, third.Key, BidOffer.Standard, false, new DateOnly(2027, 7, 1), 40));
            Assert.Equal(BidStatus.Queued, c.MyBids(me.Id, 2027).Single(b => b.Event == third.Key).Status);
        }
        Assert.True(c.AnswerBids(me.Id, new DateOnly(2027, 8, 14)).Count >= 0);
        Assert.True(c.MyBids(me.Id, 2027).Count(b => CollegeWorld.EventOf(b.Event)!.IsBracket && b.Status == BidStatus.Accepted) <= 1);
        Assert.All(c.MyBids(me.Id, 2027), b => Assert.True(b.ReplyOn < CollegeWorld.FieldsSetOn(2027)));
        // Answers stand: asking again changes nothing.
        Assert.Empty(c.AnswerBids(me.Id, new DateOnly(2027, 8, 14)));
    }

    [Fact]
    public void Fields_fill_by_the_rules_and_are_full_on_Aug_15_from_the_draw()
    {
        var (c, me) = World("Duke");
        var june = new DateOnly(2027, 6, 15);
        int bidsIn = 0;
        foreach (var e in CollegeWorld.Catalog)
        {
            var field = c.Field(e, 2027, june);
            int placed = field.Count(r => r.Status is BidStatus.Accepted or BidStatus.Host);
            bidsIn += field.Count(r => r.Status is not BidStatus.Host);
            Assert.InRange(placed, 0, e.Size);
            Assert.Equal(field, c.Field(e, 2027, june)); // stable
            // A program the rules shut out is never accepted.
            foreach (var r in field.Where(r => r.Status == BidStatus.Accepted && !e.InviteOnly))
                Assert.Null(c.EntryBlock(e, r.ProgramId));
            var set = c.Field(e, 2027, CollegeWorld.FieldsSetOn(2027));
            var inField = set.Where(r => r.Status is BidStatus.Accepted or BidStatus.Host or BidStatus.Drawn).ToList();
            _out.WriteLine($"{e.Name}: {placed} placed and {field.Count(r => r.Status == BidStatus.Pending)} pending in June; {set.Count(r => r.Status == BidStatus.Drawn)} drawn on Aug 15");
            Assert.Equal(e.Size, inField.Count);
            Assert.Equal(inField.Count, inField.Select(r => r.ProgramId).Distinct().Count());
        }
        Assert.InRange(bidsIn, 40, 400);
        // Review: nobody plays two events of a kind (hosts, bidders and the draw together).
        foreach (var kind in new[] { InvitationalKind.Bracket, InvitationalKind.Showcase })
        {
            var ids = CollegeWorld.Catalog.Where(e => e.Kind == kind)
                .SelectMany(e => c.Field(e, 2027, CollegeWorld.FieldsSetOn(2027)).Where(r => r.Status is BidStatus.Accepted or BidStatus.Host or BidStatus.Drawn).Select(r => r.ProgramId)).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
        }
        // The Crown Jewel's four are the four biggest names, and invitation only.
        var crown = CollegeWorld.EventOf("crown")!;
        Assert.Equal(c.InvitedFour(), c.Field(crown, 2027, june).Select(r => r.ProgramId));
        Assert.Contains("Invite only", c.EntryBlock(crown, c.Programs.OrderBy(t => c.Prestige[t.Id]).First().Id) ?? "");
    }

    [Fact]
    public void Bidding_reads_no_random_numbers_and_the_bids_survive_a_save()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run392-{Guid.NewGuid():N}.save");
        try
        {
            var probe = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim).World.College!;
            var gmu = probe.Programs.First(p => p.FullName.StartsWith("George Mason"));
            var s = GameSession.NewGame(2026, gmu.Id, path);
            var c = s.World.College!;
            var games = c.Season.Games.Select(g => (g.Date, g.HomeId, g.AwayId)).ToList();
            var day = new DateOnly(2027, 4, 20);
            var e = CollegeWorld.Catalog.First(x => x.IsBracket && c.EntryBlock(x, s.HumanTeam.Id, 40, c.TravelBudget(s.HumanTeam.Id)) == null);
            Assert.Null(c.PlaceBid(s.HumanTeam, e.Key, BidOffer.WaiveFee, false, day, 40));
            foreach (var x in CollegeWorld.Catalog) c.Field(x, 2027, new DateOnly(2027, 8, 15));
            Assert.Equal(games, c.Season.Games.Select(g => (g.Date, g.HomeId, g.AwayId)).ToList());
            s.SaveNow();
            var back = GameSession.Load(path).World.College!.MyBids(s.HumanTeam.Id, 2027).Single();
            Assert.Equal(e.Key, back.Event);
            Assert.Equal(BidOffer.WaiveFee, back.Offer);
            Assert.Equal(day, back.Sent);
            Assert.Equal(BidStatus.Pending, back.Status);
        }
        finally { try { File.Delete(path); } catch { } }
    }

    [Fact]
    public void The_inbox_hears_bidding_open_each_reply_and_the_fields_once()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run392m-{Guid.NewGuid():N}.save");
        try
        {
            var probe = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim).World.College!;
            var gmu = probe.Programs.First(p => p.FullName.StartsWith("George Mason"));
            var s = GameSession.NewGame(2026, gmu.Id, path);
            var c = s.World.College!;
            var days = typeof(GameSession).GetMethod("InvitationalDays", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            days.Invoke(s, new object[] { new DateOnly(2027, 4, 16), new DateOnly(2027, 4, 16) });
            Assert.Single(s.Inbox, m => m.Title == "Invitational season is open");
            var e = CollegeWorld.Catalog.First(x => x.IsBracket && c.EntryBlock(x, s.HumanTeam.Id, 40, c.TravelBudget(s.HumanTeam.Id)) == null);
            Assert.Null(c.PlaceBid(s.HumanTeam, e.Key, BidOffer.Standard, false, new DateOnly(2027, 4, 20), 40));
            days.Invoke(s, new object[] { new DateOnly(2027, 4, 16), new DateOnly(2027, 8, 20) });
            days.Invoke(s, new object[] { new DateOnly(2027, 4, 16), new DateOnly(2027, 8, 20) }); // once only
            var reply = Assert.Single(s.Inbox, m => m.Title.StartsWith(e.Name + ":"));
            _out.WriteLine($"{reply.Title}\n{reply.Body}");
            Assert.Contains("Why:", reply.Body);
            Assert.Single(s.Inbox, m => m.Title == "Invitational season is open");
            Assert.Single(s.Inbox, m => m.Title == "The holiday fields are set");
        }
        finally { try { File.Delete(path); } catch { } }
    }
}
