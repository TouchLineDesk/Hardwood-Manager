using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 350 (queue item 6, Tactics part 3; Danny's `danny-assistant-decides-dec5`, item 1): the human's assistant plans with
/// his Coaching rating. At 20 he makes today's calls; lower ratings miss calls (misread them, the second-best system or
/// scheme, the second-best stopper, a missed double), each with (20 − Coaching) × 3%. Seeded from the career, never the
/// game's stream; only the team you coach is touched, so every computer bench plans exactly as before.
/// </summary>
public class Run350AssistantRatingTests
{
    private readonly ITestOutputHelper _out;
    public Run350AssistantRatingTests(ITestOutputHelper output) => _out = output;

    private static readonly int AbGames = int.TryParse(Environment.GetEnvironmentVariable("HW_AB_GAMES"), out var n) ? n : 200;

    private static void SetCoaching(Team t, int c)
    {
        foreach (var st in t.Staff.Where(x => x.Role == StaffRole.AssistantCoach)) st.Coaching = c;
    }

    [Fact]
    public void Miss_chance_follows_the_rating()
    {
        Assert.Equal(0, CoachAi.MissChance(20));
        Assert.Equal(0.15, CoachAi.MissChance(15), 6);
        Assert.Equal(0.45, CoachAi.MissChance(5), 6);
        Assert.Equal(0, CoachAi.MissChance(25));
        Assert.Equal("always makes the right call, rarely misreads", CoachAi.CoachingWord(20)); Assert.Equal("solid, rarely misreads", CoachAi.CoachingWord(19));
        Assert.Equal("solid, sometimes misreads", CoachAi.CoachingWord(14));
    }

    [Fact]
    public void Only_the_team_you_coach_has_an_eye_and_it_follows_the_job()
    {
        var s = GameSession.NewGame(2026, 5, null);
        Assert.NotNull(s.HumanTeam.Eye);
        Assert.All(s.League.Teams.Where(t => t != s.HumanTeam), t => Assert.Null(t.Eye));
        var opp = s.NextMyGame!.Opponent;
        // A computer bench misses nothing, whatever its staff.
        SetCoaching(opp, 1);
        for (int d = 0; d < 50; d++) Assert.Equal(default, CoachAi.Misses(opp, s.HumanTeam, s.Today.AddDays(d)));
    }

    [Fact]
    public void A_top_assistant_makes_todays_calls_and_a_weak_one_misses_reproducibly()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var us = s.HumanTeam; var next = s.NextMyGame!;
        SetCoaching(us, 20);
        for (int d = 0; d < 60; d++)
        {
            var on = next.Date.AddDays(d);
            // K88 (run 532): his own calls are never wrong; his read of their plan still can be (8% a side).
            Assert.False(CoachAi.Misses(us, next.Opponent, on).WrongCall);
            var call = CoachAi.HisCall(us, next.Opponent, on);
            var (sys, sch) = CoachAi.TheirPlan(next.Opponent, us, on);
            var rot = CoachAi.Rotation(us, on);
            Assert.Equal(CoachAi.RankSystems(rot, sch, FitLevel.Of(us, false), us.Lean)[0], call.System);   // the best answer to the read he shows you
            Assert.Equal(CoachAi.RankSchemes(rot, sys, FitLevel.Of(us, false), us.Lean)[0], call.Scheme);
        }
        SetCoaching(us, 5);
        int misses = 0, rolls = 0;
        foreach (var opp in s.League.Teams.Where(t => t != us))
            for (int d = 0; d < 20; d++)
            {
                var m = CoachAi.Misses(us, opp, next.Date.AddDays(d));
                Assert.Equal(m, CoachAi.Misses(us, opp, next.Date.AddDays(d)));   // the same call every time it's asked
                misses += new[] { m.WrongSystem, m.WrongScheme, m.Stopper, m.Double }.Count(x => x); rolls += 4;
            }
        double rate = (double)misses / rolls;
        _out.WriteLine($"Coaching 5: {misses} of {rolls} calls missed ({rate:P1}; expected 45%)");
        Assert.InRange(rate, 0.42, 0.48);
    }

    [Fact]
    public void The_page_the_report_and_the_tip_off_play_the_same_plan()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var us = s.HumanTeam; SetCoaching(us, 4);
        var t = us.Tactic; t.Auto = false; t.AssistantPlans = true;
        int checkedGames = 0, differed = 0;
        foreach (var opp in s.League.Teams.Where(x => x != us).Take(20))
        {
            var on = s.Today.AddDays(checkedGames);
            var call = CoachAi.HisCall(us, opp, on);
            CoachAi.Prepare(us, opp, on);
            Assert.Equal(call, (t.System, t.Scheme, t.StarStopperId, t.DoubleStar));
            var report = CoachAi.ScoutingReport(us, opp, on);
            Assert.Contains($"Assistant's suggestion: {Systems.Name(call.System).ToLower()} on offense, {Systems.Name(call.Scheme).ToLower()} on defense", report);
            us.Eye = null;
            if (CoachAi.HisCall(us, opp, on) != call) differed++;
            us.Eye = new CoachAi.AssistantEye(s.AssistantEyeSeed);
            checkedGames++;
        }
        _out.WriteLine($"Coaching 4: his plan differed from a perfect one in {differed} of {checkedGames} games");
        Assert.True(differed > 0);
    }

    [Fact]
    public void A_reload_gives_the_eye_back_to_your_team_only()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run350-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(2026, 5, path);
            s.SaveNow();
            var back = GameSession.Load(path);
            Assert.NotNull(back.HumanTeam.Eye);
            Assert.Equal(s.HumanTeam.Eye, back.HumanTeam.Eye);
            Assert.All(back.League.Teams.Where(t => t != back.HumanTeam), t => Assert.Null(t.Eye));
            back.Resign(); back.SaveNow();
            var gone = GameSession.Load(path);
            Assert.False(gone.Employed);
            Assert.All(gone.League.Teams, t => Assert.Null(t.Eye));
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f); if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void Out_of_work_nobody_has_an_eye()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var club = s.HumanTeam;
        s.Resign();
        Assert.False(s.Employed);
        Assert.Null(club.Eye);
    }

    /// <summary>
    /// Danny's tuning target: a 20 assistant plays today's auto; a 5 assistant is measurably worse (aim about 1–2 net points
    /// per 100). 200 paired games (same opponents, same game seeds; only the assistant's rating differs), on copies of the
    /// teams with no date (no injuries), the assistant deciding. Run 350 measured it at 3000 games: 20 = today's auto
    /// exactly; 5 costs about 0.2 per 100 (the engine's plans span about 1 point per 100).
    /// </summary>
    [Fact]
    public void Ab_200_games_rating_20_vs_5()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var us = s.HumanTeam;
        var opps = s.League.Teams.Where(t => t != us).ToList();
        us.Tactic.Auto = false; us.Tactic.AssistantPlans = true;
        var sim = new GameSimulator();
        double Net(int coaching, bool eye, out int planDiffers)
        {
            SetCoaching(us, coaching);
            double sum = 0; planDiffers = 0;
            for (int g = 0; g < AbGames; g++)
            {
                var opp = opps[g % opps.Count];
                us.Eye = eye ? new CoachAi.AssistantEye((ulong)g * 7919UL + 11) : null;
                var snap = TacticProjection.Take(us, us.Tactic, opp, null)!;
                var me = TacticProjection.Copy(snap.Us, snap.Plan, snap.Us.Roster);
                var them = TacticProjection.Copy(snap.Them, snap.TheirTactic, snap.Them.Roster);
                var m = CoachAi.Misses(me, them, null);
                if (m.WrongCall) planDiffers++;
                ulong seed = 0xC0FFEEUL + (ulong)g * 0x9E3779B97F4A7C15UL;
                bool home = g % 2 == 0;
                var r = home ? sim.Simulate(me, them, s.League.Rules, seed) : sim.Simulate(them, me, s.League.Rules, seed);
                var mine = home ? r.Home : r.Away; var theirs = home ? r.Away : r.Home;
                sum += (mine.Points - theirs.Points) / (double)Math.Max(1, mine.Possessions) * 100;
            }
            return sum / AbGames;
        }
        double none = Net(20, false, out _);
        double top = Net(20, true, out int d20);
        double weak = Net(5, true, out int d5);
        us.Eye = new CoachAi.AssistantEye(s.AssistantEyeSeed);
        _out.WriteLine($"net per 100: today's auto {none:+0.00;-0.00}, Coaching 20 {top:+0.00;-0.00} ({d20} games with a miss), Coaching 5 {weak:+0.00;-0.00} ({d5} games with a miss); cost {top - weak:0.00}");
        // K88 (run 532): a 20 assistant reads the counter a computer bench plans (92% a side), so he is no longer today's auto
        // game for game; at 3000 games the better read is worth about 0.6 net points per 100 (none +3.65, 20 +4.25, 5 +3.56).
        Assert.InRange(top - none, -2, 4);
        Assert.Equal(0, d20);
        // A 5 assistant misses a call in most games. What that costs is the engine's: with HW_AB_GAMES=3000 it measured
        // about 0.2 net points per 100 (run 350's file), because the engine's whole range of plans spans about 1 point per
        // 100; 200 games can't resolve that, so it is logged, not asserted (Danny's decision item on plan weight).
        Assert.InRange(d5, AbGames * 8 / 10, AbGames);
    }
}

/// <summary>Run 350: the Staff card's chip (a card is built on the UI thread, run 274's lesson).</summary>
[Collection(SharedUiState.Name)]
public class Run350StaffChipTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void An_assistant_coachs_card_says_how_he_runs_your_tactics()
    {
        var a = new Hardwood.Desktop.ViewModels.StaffRow { Staff = new Staff { FirstName = "Al", LastName = "Hale", Role = StaffRole.AssistantCoach, Coaching = 14 } };
        Assert.True(a.HasTacticsRead);
        Assert.Equal("Tactics: solid, sometimes misreads", a.TacticsChip);
        Assert.Contains("Runs your tactics when you let him: Coaching 14 = solid, sometimes misreads", a.TacticsTip);
        Assert.Contains("18% of the time", a.TacticsTip);
        var physio = new Hardwood.Desktop.ViewModels.StaffRow { Staff = new Staff { FirstName = "Bo", LastName = "Lane", Role = StaffRole.Physio } };
        Assert.False(physio.HasTacticsRead);
    }
}
