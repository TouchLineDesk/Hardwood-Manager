using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Invitationals I3 (`danny-invitationals-dec10`, host your own): the coached program builds its own event once it has prestige 70
/// and $750K in the program fund; computer programs bid for it on their own hashes (the ten events' fields don't move), the host
/// answers the bids, and the event is played into the season in its format, slot and venue; its books and standing settle after.
/// </summary>
public class HostedInvitationalTests
{
    private readonly ITestOutputHelper _out;
    public HostedInvitationalTests(ITestOutputHelper output) => _out = output;

    private static (CollegeWorld c, Hardwood.Core.Model.Team me) Host(double prestige = 74, long fund = 900_000, ulong seed = 9)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        var c = world.College!;
        var me = c.Programs.Where(t => CollegeWorld.RegionOf(CollegeWorld.HomeState(t)) == "Southeast").OrderBy(t => Math.Abs(c.Prestige[t.Id] - prestige)).First();
        c.ManagedProgramId = me.Id;
        c.Prestige[me.Id] = prestige;
        ProgramBuilding.Ensure(me, prestige).Fund = fund;   // run 568 (H923): opened books, or the fund reads as the seeded one
        return (c, me);
    }

    private static HostedEvent Spec(HostFormat format = HostFormat.Bracket8, string city = "", string slot = "december") => new()
    {
        Name = "Lowcountry Lights", Symbol = "star", Shape = "hexagon", Main = "#0E3B7A", Trim = "#F6D58A", Slot = slot, City = city, Format = format,
        Fee = 80_000, Ticket = 35,
    };

    [Fact]
    public void It_unlocks_at_prestige_70_and_750K_and_the_builder_checks_its_spec()
    {
        var (c, me) = Host(prestige: 64, fund: 400_000);
        var day = new DateOnly(2027, 3, 1);
        Assert.Contains("prestige 70", c.SaveHosted(me.Id, Spec(), day));
        Assert.Contains("$750K", c.SaveHosted(me.Id, Spec(), day));
        c.Prestige[me.Id] = 72;
        Assert.Contains("$750K", c.SaveHosted(me.Id, Spec(), day));
        me.Money.Program.Fund = 800_000;
        Assert.Contains("twelve", c.SaveHosted(me.Id, Spec(HostFormat.Bracket12), day));
        var clash = Spec(); clash.Name = "Holy City Classic";
        Assert.Contains("another event", c.SaveHosted(me.Id, clash, day));
        Assert.Null(c.SaveHosted(me.Id, Spec(), day));
        var h = c.Hosted(me.Id)!;
        Assert.Equal(2027, h.FirstSeason);
        Assert.Equal(me.Id, h.Host);
        Assert.Equal("Lowcountry Lights", c.OwnEvent(2027)!.Name);
        Assert.Null(c.OwnEvent(2026)); // the season already drawn doesn't change
        // Locked from the day the field is set until the season is drawn.
        Assert.Contains("field was set", c.SaveHosted(me.Id, Spec(), new DateOnly(2027, 8, 20)));
    }

    [Fact]
    public void A_hosted_bracket_is_played_at_home_without_moving_the_ten_fields()
    {
        var (plain, _) = Host();
        plain.StartSeason(2027, new Rng(31));
        var (c, me) = Host();
        Assert.Null(c.SaveHosted(me.Id, Spec(), new DateOnly(2027, 3, 1)));
        var e = c.OwnEvent(2027)!;
        var bids = c.OwnBids(2027);
        _out.WriteLine($"{bids.Count} bids: {string.Join(", ", bids.Take(10).Select(b => c.ShortName(b.Id)))}");
        Assert.InRange(bids.Count, 3, 120);
        // The host takes three bids before the field is set; the rest wait for the AD on Aug 15.
        foreach (var b in bids.Take(3)) Assert.Null(c.AnswerOwnBid(b.Id, true, new DateOnly(2027, 7, 31)));
        Assert.Null(c.AnswerOwnBid(bids[3].Id, false, new DateOnly(2027, 7, 31)));
        c.StartSeason(2027, new Rng(31));
        var s = c.Season;
        var field = s.InvitationalFields[CollegeWorld.OwnKey];
        _out.WriteLine($"{e.Name}: {string.Join(", ", field.Select(c.ShortName))}");
        Assert.Equal(8, field.Distinct().Count());
        Assert.Contains(me.Id, field);
        foreach (var b in bids.Take(3)) Assert.Contains(b.Id, field);
        Assert.DoesNotContain(bids[3].Id, field);
        var games = s.Games.Where(g => g.Event == e.Name).ToList();
        Assert.Equal(4, games.Count);
        var mine = games.Single(g => g.HomeId == me.Id || g.AwayId == me.Id);
        Assert.Equal(me.Id, mine.HomeId);
        Assert.False(mine.IsNeutral());
        var nc = CollegeWorld.NonConferenceDates(2027).ToHashSet();
        Assert.All(CollegeWorld.EventDates(e, 2027), d => Assert.DoesNotContain(d, nc));
        // The ten events' fields are the ones played without the hosted event, save the host itself.
        foreach (var ev in CollegeWorld.Catalog)
            Assert.Subset(s.InvitationalFields[ev.Key].ToHashSet(), plain.Season.InvitationalFields[ev.Key].Where(i => i != me.Id && !field.Contains(i) || ev.IsBracket && i != me.Id).ToHashSet());
        Assert.DoesNotContain(CollegeWorld.Catalog.Where(x => x.IsBracket), x => s.InvitationalFields[x.Key].Contains(me.Id));
        // Nobody plays twice on a day.
        foreach (var g in s.Games.GroupBy(g => g.Date))
        {
            var ids = g.SelectMany(x => new[] { x.HomeId, x.AwayId }).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
        }
        // A rename after the draw applies from next season; this season keeps the name it was drawn with.
        var later = Spec(); later.Name = "Harbor Lights";
        Assert.Null(c.SaveHosted(me.Id, later, new DateOnly(2027, 12, 30)));
        Assert.Equal("Lowcountry Lights", c.OwnEvent(2027)!.Name);
        Assert.Equal("Harbor Lights", c.OwnEvent(2028)!.Name);
        // Played through: a champion, the books settle once and the standing moves.
        long fund = me.Money.Program.Fund;
        c.PlayThrough(CollegeWorld.EventDates(e, 2027).Last(), new GameSimulator(), new Rng(31));
        Assert.True(s.EventWinners.ContainsKey(e.Name));
        Assert.All(s.Games.Where(g => g.Event == e.Name && (g.HomeId == me.Id || g.AwayId == me.Id)), g => Assert.Equal(me.Id, g.HomeId));
        var settled = c.SettleHosted(2027);
        Assert.NotNull(settled);
        Assert.Null(c.SettleHosted(2027));
        _out.WriteLine($"moved {settled!.Value.Moved}, net {settled.Value.Money.Net}, crowd {settled.Value.Money.Crowd}/{settled.Value.Money.Seats}");
        Assert.Equal(fund + settled.Value.Money.Net, me.Money.Program.Fund);
        Assert.Equal(45 + settled.Value.Moved, c.Hosted(me.Id)!.Standing, 3);
        Assert.Contains(c.InvitationalResults(s).Keys, k => k == CollegeWorld.OwnKey);
        Assert.Single(c.PastChampions(e));
    }

    [Fact]
    public void A_round_robin_in_a_neutral_city_plays_six_games_and_crowns_the_best_record()
    {
        var (c, me) = Host();
        Assert.Null(c.SaveHosted(me.Id, Spec(HostFormat.RoundRobin, "Las Vegas", "thanksgiving"), new DateOnly(2027, 3, 1)));
        c.StartSeason(2027, new Rng(31));
        var e = c.OwnEvent(2027)!;
        var games = c.Season.Games.Where(g => g.Event == e.Name).ToList();
        Assert.Equal(6, games.Count);
        Assert.Equal(3, games.Select(g => g.Date).Distinct().Count());
        Assert.All(games, g => Assert.True(g.IsNeutral()));
        var ids = c.Season.InvitationalFields[CollegeWorld.OwnKey];
        foreach (var a in ids) foreach (var b in ids.Where(b => b != a))
            Assert.Single(games, g => g.HomeId == a && g.AwayId == b || g.HomeId == b && g.AwayId == a);
        // Thanksgiving: no team in a Thanksgiving bracket plays it too.
        var thanks = CollegeWorld.Catalog.Where(x => x.IsBracket).SelectMany(x => c.Season.InvitationalFields[x.Key]).ToHashSet();
        Assert.DoesNotContain(ids, thanks.Contains);
        c.PlayThrough(CollegeWorld.EventDates(e, 2027).Last(), new GameSimulator(), new Rng(31));
        var r = c.InvitationalResults(c.Season)[CollegeWorld.OwnKey];
        int best = ids.Max(i => games.Count(g => g.WinnerId == i));
        Assert.Equal(best, games.Count(g => g.WinnerId == r.ChampionId));
        _out.WriteLine(r.Line);
    }

    [Fact]
    public void The_projection_reads_the_spec_and_invitations_answer_in_a_week()
    {
        var (c, me) = Host();
        var cheap = Spec(); cheap.Fee = 0; cheap.BuyIn = 100_000; cheap.Ticket = 120;
        var rich = Spec(); rich.Fee = 200_000; rich.Ticket = 25;
        var a = c.Project(me.Id, cheap, 2027); var b = c.Project(me.Id, rich, 2027);
        _out.WriteLine($"cheap: {a}\nrich: {b}");
        Assert.True(b.ExpectedBids > a.ExpectedBids);
        Assert.True(b.Crowd > a.Crowd);
        Assert.Equal(Math.Min(7, a.ExpectedBids) * 100_000, a.BuyIns); // only programs that asked to come pay a buy-in
        Assert.True(a.Gate < b.Gate, "a $120 ticket empties the arena");
        var spec = Spec(HostFormat.Bracket4);
        spec.Invites = c.Programs.Where(t => t.Id != me.Id).OrderBy(t => Math.Abs(c.Prestige[t.Id] - 60)).Take(3).Select(t => t.Id).ToList();
        Assert.Null(c.SaveHosted(me.Id, spec, new DateOnly(2027, 5, 1)));
        var e = c.OwnEvent(2027)!;
        Assert.All(c.Field(e, 2027, new DateOnly(2027, 5, 3)).Where(r => spec.Invites.Contains(r.ProgramId)), r => Assert.Equal(BidStatus.Pending, r.Status));
        var answered = c.Field(e, 2027, new DateOnly(2027, 5, 8)).Where(r => spec.Invites.Contains(r.ProgramId)).ToList();
        Assert.Equal(3, answered.Count);
        Assert.All(answered, r => Assert.True(r.Status is BidStatus.Accepted or BidStatus.TurnedDown or BidStatus.Waitlist));
        // A full field turns away one more acceptance.
        int yes = answered.Count(r => r.Status == BidStatus.Accepted);
        foreach (var bid in c.OwnBids(2027).Where(x => x.Sent <= new DateOnly(2027, 7, 1)).Take(3 - yes)) Assert.Null(c.AnswerOwnBid(bid.Id, true, new DateOnly(2027, 7, 1)));
        var extra = c.OwnBids(2027).Where(x => x.Sent <= new DateOnly(2027, 7, 1)).Skip(3 - yes).FirstOrDefault();
        if (extra.Id != 0) Assert.Contains("full", c.AnswerOwnBid(extra.Id, true, new DateOnly(2027, 7, 1)));
    }

    [Fact]
    public void Review_fixes_no_double_days_no_two_events_of_a_kind_and_only_copied_logos()
    {
        // The own event never falls on one of the ten events' days, in any slot or format.
        foreach (var (slot, _) in CollegeWorld.HostSlots)
            foreach (var f in new[] { HostFormat.Bracket4, HostFormat.Bracket8, HostFormat.RoundRobin, HostFormat.Showcase })
            {
                var ten = CollegeWorld.Catalog.SelectMany(e => CollegeWorld.EventDates(e, 2027)).ToHashSet();
                Assert.DoesNotContain(CollegeWorld.OwnDates(slot, f, 2027), ten.Contains);
            }
        var (c, me) = Host();
        var day = new DateOnly(2027, 4, 20);
        var bracket = CollegeWorld.Catalog.First(e => e.IsBracket && c.EntryBlock(e, me.Id, 60) == null && c.HostOf(e) != me.Id);
        Assert.Null(c.PlaceBid(me, bracket.Key, BidOffer.Standard, false, day, 60));
        Assert.Contains("Withdraw your bid", c.SaveHosted(me.Id, Spec(), day));
        Assert.Null(c.SaveHosted(me.Id, Spec(HostFormat.Showcase), day)); // the other kind is fine
        var bad = Spec(HostFormat.Showcase); bad.Logo = "../../etc/passwd";
        Assert.Contains("logo", c.SaveHosted(me.Id, bad, day));
        // A big buy-in with no fee: invitations mostly say no.
        var greedy = Spec(); greedy.Fee = 0; greedy.BuyIn = 200_000; greedy.Host = me.Id;
        greedy.Invites = c.Programs.Where(t => t.Id != me.Id).Take(7).Select(t => t.Id).ToList();
        var p = c.Project(me.Id, greedy, 2027);
        _out.WriteLine(p.ToString());
        Assert.True(p.BuyIns <= 2 * 200_000, $"buy-ins {p.BuyIns}");
    }
}
