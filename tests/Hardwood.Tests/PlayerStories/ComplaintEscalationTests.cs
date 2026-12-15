using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// K37 A (run 442, Danny's `danny-choices-dec14-evening`): an unhappy player whose club can't let him go (college: no
/// transfers) raised it every fortnight all season. Now his complaint escalates once (he takes it to the dressing room, and
/// the chemistry pays), and about three weeks later he settles or sours for the rest of the season.
/// </summary>
public class ComplaintEscalationTests
{
    private static readonly DateOnly On = new(2026, 12, 7);

    private static (League league, Team team, Player ego, Dictionary<int, PlayerSeasonStats> stats) Benched(ulong seed = 3)
    {
        var league = new WorldGenerator(new Rng(seed)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var team = league.Teams[0];
        var ego = team.Roster.MaxBy(p => p.CurrentAbility)!;
        ego.Hidden.Ego = 17; ego.Hidden.Ambition = 17; ego.Hidden.Professionalism = 8;
        var stats = new Dictionary<int, PlayerSeasonStats>
        {
            [ego.Id] = new() { PlayerId = ego.Id, TeamId = team.Id, Season = 2026, Games = 15, Minutes = 15 * 5 },
        };
        return (league, team, ego, stats);
    }

    private static List<PeopleEvent> Week(League league, Team team, Dictionary<int, PlayerSeasonStats> stats, int w) =>
        PeopleEngine.Weekly(new[] { team }, league.Finance, 1, id => league.Teams.FirstOrDefault(t => t.Id == id), On.AddDays(7 * w),
            _ => 0.3, stats, team.Id, new List<Promise>(), allowRequests: false);

    [Fact]
    public void A_complaint_nobody_answers_escalates_once_then_sours_and_goes_quiet()
    {
        var (league, team, ego, stats) = Benched();
        var events = new List<(int week, PeopleEvent e)>();
        int longest = 0;
        double chemBefore = 0, chemAfter = 0;
        for (int w = 0; w < 24; w++)
        {
            double chem = team.Chemistry;
            foreach (var e in Week(league, team, stats, w).Where(e => e.Player == ego)) events.Add((w, e));
            if (events.Any(x => x.week == w && x.e.Kind == PeopleEventKind.Soured)) { chemBefore = chem; chemAfter = team.Chemistry; }
            longest = Math.Max(longest, ego.UnhappyWeeks);
        }
        Assert.True(events.Count(x => x.e.Kind == PeopleEventKind.WantsTalk) <= 1, string.Join(" | ", events.Select(x => $"{x.week} {x.e.Kind}")));
        Assert.Single(events, x => x.e.Kind == PeopleEventKind.Escalated);
        var sour = Assert.Single(events, x => x.e.Kind == PeopleEventKind.Soured);
        var esc = events.First(x => x.e.Kind == PeopleEventKind.Escalated);
        Assert.Equal(PeopleEngine.ResolveWeeks, sour.week - esc.week);
        // Nothing after he soured: no more "wants a word" all season.
        Assert.DoesNotContain(events, x => x.week > sour.week);
        Assert.True(longest <= PeopleEngine.DecideWeeks + PeopleEngine.ResolveWeeks + 1, $"longest spell {longest}");
        // The real consequence: a lasting drag on his mood till the summer, and the room pays.
        Assert.Equal(PeopleEngine.SouredReason, ego.BoostReason);
        Assert.Equal(PeopleEngine.SourDrag, ego.MoodBoost);
        Assert.Equal(new DateOnly(2027, 6, 30), ego.BoostUntil);
        Assert.Contains(PeopleEngine.Factors(ego, team, 0.3, stats[ego.Id], league.Finance, On.AddDays(7 * 20)), f => f.reason == PeopleEngine.SouredReason && f.effect < 0);
        Assert.True(chemAfter < chemBefore, $"chemistry {chemBefore:F1} -> {chemAfter:F1}");
        Assert.Contains("chemistry", esc.e.Text);
    }

    [Fact]
    public void A_word_after_the_escalation_lets_him_settle_instead()
    {
        var (league, team, ego, stats) = Benched();
        var kinds = new List<PeopleEventKind>();
        for (int w = 0; w < 16; w++)
        {
            var today = On.AddDays(7 * w);
            // You talk to him the week after he takes it to the room (the talk itself isn't the test: only that it happened).
            if (ego.ComplaintStage == 2 && ego.ComplaintDate is { } d && today.DayNumber - d.DayNumber == 7) { ego.LastTalk = today; ego.Morale = Math.Max(ego.Morale, 20); PeopleEngine.Boost(ego, 8, today.AddDays(28), "Encouraged by your talk", today); }
            kinds.AddRange(Week(league, team, stats, w).Where(e => e.Player == ego).Select(e => e.Kind));
        }
        Assert.Contains(PeopleEventKind.Escalated, kinds);
        Assert.Contains(PeopleEventKind.Settled, kinds);
        Assert.DoesNotContain(PeopleEventKind.Soured, kinds);
        Assert.NotEqual(PeopleEngine.SouredReason, ego.BoostReason);
    }

    [Fact]
    public void A_good_week_after_the_escalation_doesnt_start_a_second_one()
    {
        var (league, team, ego, stats) = Benched();
        int w = 0;
        while (ego.ComplaintStage < 2 && w < 12) Week(league, team, stats, w++);
        Assert.Equal(2, ego.ComplaintStage);
        // One good week lifts him out of the spell; then he's benched again.
        ego.Morale = 70;
        Week(league, team, stats, w++);
        Assert.Equal(0, ego.UnhappyWeeks);
        var kinds = new List<PeopleEventKind>();
        for (int i = 0; i < 14; i++) kinds.AddRange(Week(league, team, stats, w++).Where(e => e.Player == ego).Select(e => e.Kind));
        Assert.DoesNotContain(PeopleEventKind.Escalated, kinds);
        Assert.DoesNotContain(PeopleEventKind.WantsTalk, kinds);
        Assert.Single(kinds, k => k is PeopleEventKind.Soured or PeopleEventKind.Settled);
    }

    [Fact]
    public void A_talk_or_kept_promise_after_he_soured_doesnt_lift_the_drag()
    {
        var (league, team, ego, stats) = Benched();
        int w = 0;
        while (ego.BoostReason != PeopleEngine.SouredReason && w < 20) Week(league, team, stats, w++);
        Assert.Equal(PeopleEngine.SouredReason, ego.BoostReason);
        var today = On.AddDays(7 * w);
        PeopleEngine.Boost(ego, 8, today.AddDays(28), "Encouraged by your talk", today);
        PeopleEngine.Boost(ego, 10, today.AddDays(56), "Trusts you after a kept promise", today);
        Assert.Equal(PeopleEngine.SouredReason, ego.BoostReason);
        Assert.Equal(PeopleEngine.SourDrag, ego.MoodBoost);
        Assert.Equal(new DateOnly(2027, 6, 30), ego.BoostUntil);
    }

    [Fact]
    public void The_pros_keep_their_route_a_request_to_leave_is_the_escalation()
    {
        var (league, team, ego, stats) = Benched();
        var kinds = new List<PeopleEventKind>();
        for (int w = 0; w < 16; w++)
            kinds.AddRange(PeopleEngine.Weekly(league, On.AddDays(7 * w), _ => 0.3, stats, team.Id).Where(e => e.Player == ego).Select(e => e.Kind));
        Assert.True(kinds.Count(k => k == PeopleEventKind.WantsTalk) <= 1, string.Join(",", kinds));
        Assert.Contains(PeopleEventKind.TradeRequest, kinds);
        Assert.DoesNotContain(PeopleEventKind.Escalated, kinds);
        Assert.DoesNotContain(PeopleEventKind.Soured, kinds);
    }
}
