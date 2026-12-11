using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 393 (I2, `danny-invitationals-dec10`): the invitationals' fields are played into the season, each on its own dates
/// (Thanksgiving week, Christmas in Honolulu, the showcase nights); the coached program's answered bids decide where it plays;
/// the appearance fee is paid into the program fund; past champions are kept; a big field softens the AD's target.
/// </summary>
public class Run393InvitationalPlayTests
{
    private readonly ITestOutputHelper _out;
    public Run393InvitationalPlayTests(ITestOutputHelper output) => _out = output;

    private static (CollegeWorld c, Hardwood.Core.Model.Team me) World(string school, ulong seed = 9)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        var c = world.College!;
        var me = c.Programs.First(p => p.FullName.StartsWith(school));
        c.ManagedProgramId = me.Id;
        return (c, me);
    }

    [Fact]
    public void Every_event_is_played_on_its_own_dates_with_a_full_field_and_nobody_twice()
    {
        var (c, _) = World("George Mason");
        c.StartSeason(2027, new Rng(31));
        var s = c.Season;
        var ncDays = CollegeWorld.NonConferenceDates(2027).ToHashSet();
        foreach (var e in CollegeWorld.Catalog)
        {
            var games = s.Games.Where(g => g.Event == e.Name).ToList();
            var dates = CollegeWorld.EventDates(e, 2027);
            Assert.True(s.InvitationalFields.ContainsKey(e.Key), e.Name);
            Assert.Equal(e.Size, s.InvitationalFields[e.Key].Distinct().Count());
            Assert.Equal(e.Size / 2, games.Count); // the first round (or the card)
            Assert.All(games, g => Assert.Equal(dates[0], g.Date));
            Assert.All(dates, d => Assert.DoesNotContain(d, ncDays));
            Assert.Equal(e.IsBracket ? "Invitational" : "Showcase", games[0].Stage);
            _out.WriteLine($"{e.Name}: {string.Join(", ", dates.Select(d => d.ToString("ddd MMM d")))} · {string.Join(", ", s.InvitationalFields[e.Key].Select(c.ShortName))}");
        }
        Assert.Equal(new DateOnly(2027, 11, 25), CollegeWorld.Thanksgiving(2027));
        Assert.Equal(new DateOnly(2027, 12, 24), CollegeWorld.EventDates(CollegeWorld.EventOf("mele")!, 2027)[0]);
        foreach (var kind in new[] { InvitationalKind.Bracket, InvitationalKind.Showcase })
        {
            var all = CollegeWorld.Catalog.Where(e => e.Kind == kind).SelectMany(e => s.InvitationalFields[e.Key]).ToList();
            Assert.Equal(all.Count, all.Distinct().Count()); // nobody plays two events of a kind
        }
        // Nobody plays twice on a day, and every program's regular season is still about 30 games.
        foreach (var g in s.Games.GroupBy(g => g.Date))
        {
            var ids = g.SelectMany(x => new[] { x.HomeId, x.AwayId }).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
        }
        foreach (var t in c.Programs)
        {
            int n = s.Games.Count(g => (g.HomeId == t.Id || g.AwayId == t.Id) && CollegeWorld.IsRegularSeason(g));
            int extra = CollegeWorld.Catalog.Where(e => e.IsBracket && s.InvitationalFields[e.Key].Contains(t.Id)).Sum(e => e.Size == 8 ? 2 : 1); // the later rounds
            Assert.InRange(n + extra, 26, 34);
        }
        // The field played is the one the event page shows.
        foreach (var e in CollegeWorld.Catalog)
        {
            var shown = c.Field(e, 2027, CollegeWorld.FieldsSetOn(2027)).Where(r => r.Status is BidStatus.Accepted or BidStatus.Host or BidStatus.Drawn).Select(r => r.ProgramId).ToHashSet();
            Assert.True(shown.SetEquals(s.InvitationalFields[e.Key]), e.Name);
        }
    }

    [Fact]
    public void The_coached_programs_answered_bids_decide_where_it_plays_and_it_reads_no_random_numbers()
    {
        var (c, _) = World("George Mason");
        var me = c.Programs.Where(t => CollegeWorld.RegionOf(CollegeWorld.HomeState(t)) == "Southeast").OrderBy(t => Math.Abs(c.Prestige[t.Id] - 58)).First();
        c.ManagedProgramId = me.Id;
        var day = new DateOnly(2027, 4, 20);
        var brackets = CollegeWorld.Catalog.Where(e => e.IsBracket && c.EntryBlock(e, me.Id, 40, c.TravelBudget(me.Id)) == null).ToList();
        Assert.True(brackets.Count >= 2);
        Assert.Null(c.PlaceBid(me, brackets[0].Key, BidOffer.ReturnGame, false, day, 40));
        Assert.Null(c.PlaceBid(me, brackets[1].Key, BidOffer.Standard, false, day, 40)); // the backup
        var show = CollegeWorld.Catalog.FirstOrDefault(e => !e.IsBracket && !e.InviteOnly && c.EntryBlock(e, me.Id, 40, c.TravelBudget(me.Id) - c.TravelCommitted(me.Id, 2027)) == null);
        if (show != null) Assert.Null(c.PlaceBid(me, show.Key, BidOffer.Standard, false, day, 40));
        var before = c.MyBids(me.Id, 2027).Select(b => (b.Event, b.Status)).ToList();

        c.StartSeason(2027, new Rng(31));
        // The season answered the bids on a copy: the replies are still the session's to post on their days.
        Assert.Equal(before, c.MyBids(me.Id, 2027).Select(b => (b.Event, b.Status)));
        c.AnswerBids(me.Id, new DateOnly(2027, 8, 14));
        c.SettleWaitlist(me.Id, 2027);
        foreach (var b in c.MyBids(me.Id, 2027))
        {
            var e = CollegeWorld.EventOf(b.Event)!;
            bool plays = c.Season.InvitationalFields[e.Key].Contains(me.Id);
            _out.WriteLine($"{e.Name}: {b.Status} ({b.Reason}) · plays {plays}");
            Assert.Equal(b.Status == BidStatus.Accepted, plays);
        }
        Assert.True(CollegeWorld.Catalog.Count(e => e.IsBracket && c.Season.InvitationalFields[e.Key].Contains(me.Id)) <= 1);
        // Review: once the season is drawn (a national coach's summer walks on into June), no bid or withdrawal changes it.
        var late = CollegeWorld.Catalog.First(e => !c.MyBids(me.Id, 2027).Any(b => b.Event == e.Key));
        Assert.Contains("already drawn", c.PlaceBid(me, late.Key, BidOffer.Standard, false, new DateOnly(2027, 6, 10), 40));
        Assert.Contains("already drawn", c.WithdrawBid(me, brackets[0].Key, new DateOnly(2027, 6, 10)));
        // Review: a season begun on an older build (no fields kept) plays its old events, and no draw is shown for these.
        var keep = c.Season.InvitationalFields;
        c.Season.InvitationalFields = new();
        Assert.True(c.PlayedOldEvents(2027));
        Assert.All(CollegeWorld.Catalog, e => Assert.DoesNotContain(c.Field(e, 2027, CollegeWorld.FieldsSetOn(2027)), r => r.Status == BidStatus.Drawn));
        c.Season.InvitationalFields = keep;

        // The same bids give the same schedule whatever else the world's stream does: fields read no random numbers.
        var (c2, _) = World("George Mason");
        var me2 = c2.Program(me.Id)!;
        c2.ManagedProgramId = me2.Id;
        Assert.Null(c2.PlaceBid(me2, brackets[0].Key, BidOffer.ReturnGame, false, day, 40));
        Assert.Null(c2.PlaceBid(me2, brackets[1].Key, BidOffer.Standard, false, day, 40));
        if (show != null) Assert.Null(c2.PlaceBid(me2, show.Key, BidOffer.Standard, false, day, 40));
        c2.StartSeason(2027, new Rng(777));
        foreach (var e in CollegeWorld.Catalog) Assert.Equal(c.Season.InvitationalFields[e.Key], c2.Season.InvitationalFields[e.Key]);
    }

    [Fact]
    public void A_big_field_softens_the_AD_and_the_invited_four_play_only_the_Crown_Jewel()
    {
        var (c, _) = World("George Mason");
        int duke = c.InvitedFour()[0];
        c.ManagedProgramId = duke;
        var me = c.Program(duke)!;
        Assert.Contains("Crown Jewel", c.PlaceBid(me, "ignition", BidOffer.Standard, false, new DateOnly(2027, 4, 20), 60));
        c.StartSeason(2027, new Rng(31));
        Assert.Contains(duke, c.Season.InvitationalFields["crown"]);
        Assert.Equal(-1, c.ScheduleTargetShift(duke, 2027));
        Assert.Contains("big field", c.ScheduleTargetNote(duke, 2027));
        // The computer's invited four don't bid for another showcase.
        foreach (int i in c.InvitedFour())
            Assert.Single(CollegeWorld.Catalog.Where(e => !e.IsBracket), e => c.Season.InvitationalFields[e.Key].Contains(i));
    }

    [Fact]
    public void Thanksgiving_week_pays_the_fee_once_and_keeps_the_champion()
    {
        // A program in a Thanksgiving bracket in the first season (the world's own fields: no coached program when it was drawn).
        var (pre, _) = World("George Mason", 9);
        var holy = CollegeWorld.EventOf("holycity")!;
        int id = pre.Season.InvitationalFields[holy.Key].First(i => pre.HostOf(holy) != i);
        var s = GameSession.NewGame(9, id, null);
        var c = s.World.College!;
        Assert.Contains(id, c.Season.InvitationalFields[holy.Key]);
        long fund = s.HumanTeam.Money.Program.Fund;
        int guard = 0;
        var t = CollegeWorld.Thanksgiving(c.Season.Year);
        while (s.Today <= t.AddDays(4) && guard++ < 200) s.AdvanceDay();
        var paid = s.Inbox.Where(m => m.Title == $"{holy.Name}: the payout").ToList();
        Assert.Single(paid);
        _out.WriteLine(paid[0].Body);
        Assert.Equal(t, paid[0].Date);
        Assert.Contains(CollegeWorld.Money(holy.Fee), paid[0].Body);
        Assert.True(s.HumanTeam.Money.Program.Fund >= fund + holy.Fee - 1, $"fund {fund} → {s.HumanTeam.Money.Program.Fund}");
        s.AdvanceDay();
        Assert.Single(s.Inbox, m => m.Title == $"{holy.Name}: the payout");

        // The bracket is finished: three rounds on Thursday, Friday and Sunday, and a champion kept for the event's page.
        var games = c.EventGames(holy, c.Season.Year);
        Assert.Equal(7, games.Count);
        Assert.Equal(new[] { t, t.AddDays(1), t.AddDays(3) }, games.Select(g => g.Date).Distinct().OrderBy(d => d));
        var past = c.PastChampions(holy);
        Assert.Single(past);
        Assert.Equal(c.Season.EventWinners[holy.Name], past[0].Result.ChampionId);
        _out.WriteLine($"{past[0].Year}: {past[0].Result.Line}");
        Assert.Contains(c.InvitationalResults(c.Season).Keys, k => k == holy.Key);
    }
}
