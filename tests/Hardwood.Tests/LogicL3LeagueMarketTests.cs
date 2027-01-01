using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Logic run L3 (H1044; Danny, Dec 31: "During two transfer windows (like European soccer) players can be bought and sold within
/// leagues"): in January and in the summer the computer clubs of every pro league buy from each other. Before, a January
/// brought six deals in the whole world, and no NBA club that stayed up ever sold a man.
/// </summary>
public class LogicL3LeagueMarketTests
{
    private readonly ITestOutputHelper _out;
    public LogicL3LeagueMarketTests(ITestOutputHelper o) => _out = o;

    private static GameSession Career(ulong seed, string? path = null)
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026);
        return GameSession.NewGame(seed, probe.Teams.OrderByDescending(t => QuickSim.Strength(t)).ElementAt(14).Id, path);
    }

    private static string? LeagueOf(GameSession s, int team) => s.League.Teams.Any(t => t.Id == team) ? "top"
        : s.FindTeam(team) is { } t ? s.World.LeagueOf(t)?.Key : null;

    [Fact]
    public void In_january_clubs_buy_within_their_own_leagues_and_pay_their_way()
    {
        var s = Career(130);
        while (s.Today < new DateOnly(2027, 1, 8)) s.AdvanceDay();
        var clubs = s.League.Teams.Concat(s.World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic).SelectMany(c => c.Clubs)).ToList();
        var pay = clubs.SelectMany(t => t.Roster).Where(p => p.Contract != null).ToDictionary(p => p.Id, p => (p.Contract!.Salary, p.Contract.Years));
        var content = clubs.SelectMany(t => t.Roster.Where(p => TransferMarket.Stance(p, t).Stance == TransferStance.WontSell)).Select(p => p.Id).ToHashSet();
        var mine = s.HumanTeam.Roster.Select(p => p.Id).ToHashSet();
        // A man you have agreed a fee for is yours to talk to: nobody takes him meanwhile.
        var held = s.League.Teams.Where(t => t != s.HumanTeam).SelectMany(t => t.Roster).Where(p => p.CurrentAbility is >= 100 and <= 120).Take(60).ToList();
        foreach (var p in held) s.AgreedFees[p.Id] = 1_000_000;
        // A stashed pick isn't for sale, and a club that has bid for one of yours keeps its money and its place for him.
        var stashed = s.World[UsaPyramid.Tier2].Clubs.SelectMany(t => t.Roster).Where(p => p.Age(s.Today) <= 27).ToList();
        foreach (var p in stashed) p.DraftRightsTeamId = s.HumanTeam.Id;
        var bidders = s.World.Competitions.First(c => c.Key == "esp").Clubs.Select(t => t.Id).ToHashSet();
        foreach (int id in bidders) s.IncomingBids.Add(new IncomingBid { PlayerId = s.HumanTeam.Roster[0].Id, FromTeamId = id, Fee = 1, Expires = new DateOnly(2027, 1, 31) });
        int before = s.TransferLog.Count;
        s.AdvanceDay();   // the 8th
        Assert.All(stashed, p => Assert.Equal(s.HumanTeam.Id, p.DraftRightsTeamId));
        foreach (var p in stashed) p.DraftRightsTeamId = null;
        Assert.DoesNotContain(s.TransferLog.Skip(before), r => bidders.Contains(r.ToTeamId));
        s.IncomingBids.Clear();
        var day = s.TransferLog.Skip(before).ToList();
        Assert.True(day.Count >= 15, $"{day.Count} deals");
        foreach (var r in day)
        {
            Assert.Equal(LeagueOf(s, r.FromTeamId), LeagueOf(s, r.ToTeamId));
            Assert.DoesNotContain(r.PlayerId, mine);
            Assert.DoesNotContain(r.PlayerId, content);
            Assert.DoesNotContain(held, p => p.Id == r.PlayerId);
            var to = s.FindTeam(r.ToTeamId)!; var from = s.FindTeam(r.FromTeamId)!;
            var p = to.Roster.Single(x => x.Id == r.PlayerId);
            Assert.True(r.Fee > 0);
            Assert.True(to.Money.Balance >= 0);
            Assert.True(p.Contract!.Salary >= (long)(pay[p.Id].Salary * 0.9));
            bool top = s.League.Teams.Contains(to);
            Assert.InRange(to.Roster.Count, 5, top ? s.League.Finance.RosterMax : GameWorld.RosterMaximum);
            Assert.True(from.Roster.Count >= (top ? s.League.Finance.RosterMin : GameWorld.RosterMinimum));
        }
        // One sale and one purchase a club at most in a round, and no man moves twice.
        Assert.Equal(day.Count, day.Select(r => r.FromTeamId).Distinct().Count());
        Assert.Equal(day.Count, day.Select(r => r.ToTeamId).Distinct().Count());
        s.AgreedFees.Clear();

        while (s.Today < new DateOnly(2027, 2, 1)) s.AdvanceDay();
        var january = s.TransferLog.Where(r => r.Date.Month == 1).ToList();
        var leagues = january.Where(r => LeagueOf(s, r.FromTeamId) == LeagueOf(s, r.ToTeamId)).GroupBy(r => LeagueOf(s, r.ToTeamId)).ToDictionary(g => g.Key!, g => g.Count());
        _out.WriteLine(string.Join(", ", leagues.Select(l => $"{l.Key} {l.Value}")));
        Assert.True(leagues.Count >= 20, $"{leagues.Count} leagues");
        Assert.InRange(leagues.GetValueOrDefault("top"), 1, 7);
        Assert.Equal(january.Count, january.Select(r => r.PlayerId).Distinct().Count());
        Assert.Contains(january, r => r.Date.Day == 31);
        // The digest tells them, not a message each.
        Assert.InRange(s.Inbox.Count(m => m.Title.StartsWith("Transfer: ") && m.Date.Month == 1), 0, 3);

        // February: shut.
        int shut = s.TransferLog.Count;
        for (int i = 0; i < 10; i++) s.AdvanceDay();
        Assert.Equal(shut, s.TransferLog.Count);
    }

    [Fact]
    public void In_the_summer_clubs_that_stay_up_sell_to_each_other_and_every_squad_is_filled()
    {
        var s = Career(77);
        for (int i = 0; i < 400 && s.Phase != SessionPhase.Offseason; i++) s.AdvanceDay();
        for (int i = 0; i < 12 && s.Offseason!.Phase != OffseasonPhase.FreeAgency; i++) { foreach (var x in s.MyExpiring.ToList()) s.ReleaseExpiring(x); s.AdvanceOffseason(); }
        var relegated = s.RelegationSold.Select(x => x.Player.Id).Concat(s.RelegationLeft.Select(x => x.Player.Id)).ToHashSet();
        var summer = s.TransferLog.Where(r => r.Fee > 0 && r.Date.Month >= 6 && r.Date.Year == s.Today.Year && !relegated.Contains(r.PlayerId)).ToList();
        var nba = summer.Where(r => LeagueOf(s, r.FromTeamId) == "top" && LeagueOf(s, r.ToTeamId) == "top").ToList();
        foreach (var r in nba) _out.WriteLine($"{r.Player}: {r.From} (No. {r.OldRank}) to {r.To} (No. {r.NewRank}), {r.Fee / 1e6:F1}M");
        Assert.InRange(nba.Count, 2, 11);
        Assert.All(nba, r => Assert.False(s.SummerGoingDown(s.FindTeam(r.ToTeamId)!)));
        Assert.True(summer.Count > 80, $"{summer.Count}");
        Assert.Equal(summer.Count, summer.Select(r => r.PlayerId).Distinct().Count());   // nobody is sold on the same summer
        int opened = s.TransferLog.Count;
        s.AdvanceOffseason();
        Assert.True(s.TransferLog.Count >= opened + 25, $"{s.TransferLog.Count - opened} in the window's last days");
        foreach (var t in s.League.Teams.Where(t => t != s.HumanTeam)) Assert.InRange(t.Roster.Count, s.League.Finance.RosterMin, s.League.Finance.RosterMax);
        foreach (var t in s.World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic).SelectMany(c => c.Clubs).Where(t => t != s.HumanTeam))
        {
            Assert.InRange(t.Roster.Count, GameWorld.RosterMinimum, GameWorld.RosterMaximum);
            Assert.All(t.Roster, p => Assert.Equal(t.Id, p.TeamId));
        }
    }

    [Fact]
    public void A_target_of_yours_who_moves_is_told_to_you()
    {
        var s = Career(130);
        while (s.Today < new DateOnly(2027, 1, 8)) s.AdvanceDay();
        foreach (var t in s.League.Teams.Where(t => t != s.HumanTeam)) foreach (var p in t.Roster) s.TransferTargets.Add(p.Id);
        while (s.Today < new DateOnly(2027, 2, 1)) s.AdvanceDay();
        var moved = s.TransferLog.Where(r => r.Date.Month == 1 && LeagueOf(s, r.FromTeamId) == "top").ToList();
        Assert.NotEmpty(moved);
        Assert.All(moved, r => Assert.Contains(s.Inbox, m => m.Title.StartsWith($"Transfer: {r.Player} to ")));
    }

    [Fact]
    public void A_reload_before_a_deal_day_brings_the_same_deals()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-l3-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var s = Career(31, path);
            while (s.Today < new DateOnly(2027, 1, 7)) s.AdvanceDay();
            s.SaveNow();
            var copy = Path.Combine(dir, "copy.hwsave");
            File.Copy(path, copy);
            var l = GameSession.Load(copy);
            while (s.Today < new DateOnly(2027, 1, 20)) s.AdvanceDay();
            while (l.Today < new DateOnly(2027, 1, 20)) l.AdvanceDay();
            Assert.True(s.TransferLog.Count > 20);
            Assert.Equal(s.TransferLog.Select(r => (r.Date, r.PlayerId, r.ToTeamId, r.Fee)), l.TransferLog.Select(r => (r.Date, r.PlayerId, r.ToTeamId, r.Fee)));
        }
        finally { Directory.Delete(dir, true); }
    }
}
