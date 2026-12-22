using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 512 (a polish run): hunt 96's new findings.
/// H692: a refused bid named the base transfer budget, not the ceiling the check uses (the contender's pot included).
/// H691: a G League division winner's top bar read "conference semi-finals" on the eve of its promotion playoff.
/// H686: whatever holds Continue is the assistant's first card, with the reason; Squad doesn't say "ready" over hurt starters.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run512PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run512PolishTests(ITestOutputHelper o) => _out = o;

    private static string M(long v) => $"${v / 1e6:F2}M";

    [Fact]
    public void A_refused_bid_names_the_ceiling_the_owner_will_fund()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, probe.Teams.First(t => t.Abbreviation == "OKC").Id, savePath: null);
        // Before the push: the plain budget.
        Assert.StartsWith("your transfer budget is " + M(s.HumanTeam.Money.TransferBudget), s.FeeCeilingLine());
        int guard = 0;
        while (!(s.Today.Month == 1 && s.Today.Day >= 3) && guard++ < 200) s.AdvanceDay();
        Assert.True(s.WindowOpen);
        if (!s.Contender) { var r = s.Standings[s.HumanTeam]; r.Wins += r.Losses; r.Losses = 0; r.PointsFor = r.PointsAgainst + 300; }
        Assert.True(s.Contender);
        long pot = s.ContenderFund, budget = s.HumanTeam.Money.TransferBudget;
        Assert.True(pot > 0);
        var fin = s.League.Finance;
        var target = s.League.Teams.Where(t => t != s.HumanTeam).SelectMany(t => t.Roster.Select(p => (p, t)))
            .Select(x => (x.p, ask: TransferMarket.Ask(x.p, x.t, s.Today, s.ScaleOf(x.t), fin, s.PaidFor(x.p))))
            .Where(x => x.ask > s.TransferBudgetLeft(x.p)).OrderBy(x => x.ask).First();
        var bid = s.Bid(target.p, target.ask);
        _out.WriteLine($"budget {M(budget)}, pot {M(pot)}; {target.p.Name} at {M(target.ask)}: {bid.Text}");
        Assert.Equal(BidAnswer.Rejected, bid.Answer);
        Assert.Contains(M(s.TransferBudgetLeft(target.p)), bid.Text);   // the number the check uses
        Assert.Contains(M(budget), bid.Text);
        Assert.Contains(M(pot), bid.Text);
        Assert.Contains("contender", bid.Text);
        Assert.DoesNotContain($"your transfer budget is {M(budget)}.", bid.Text);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_tier_two_division_winner_s_top_bar_names_its_promotion_playoff()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            int clubId = GameSession.NewGame(2026, humanTeamId: 1, savePath: null).World[UsaPyramid.Tier2].Clubs[0].Id;
            var s = GameSession.NewGame(2026, humanTeamId: clubId, savePath: null);
            foreach (var p in s.HumanTeam.Roster) { foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = 20; p.CurrentAbility = 190; }
            int guard = 0;
            while (UsaPyramid.PromotionSeriesOf(s.World, clubId) == null && guard++ < 400) s.AdvanceDay();
            var ps = UsaPyramid.PromotionSeriesOf(s.World, clubId);
            Assert.NotNull(ps);
            Assert.False(ps!.Complete);
            var vm = new MainViewModel();
            vm.AttachSession(s);
            vm.RefreshHeader();
            _out.WriteLine($"{s.Today}: {vm.PhaseText} | {vm.PhaseShort}");
            Assert.StartsWith("Promotion playoff · v ", vm.PhaseText);
            Assert.DoesNotContain("semi-final", vm.PhaseShort);
            // Once the series is decided, the line goes back to the club's league (review).
            for (int d = 0; d < 20 && !ps.Complete; d++) s.AdvanceDay();
            Assert.True(ps.Complete);
            vm.RefreshHeader();
            _out.WriteLine($"{s.Today}: {vm.PhaseText}");
            Assert.DoesNotContain("Promotion playoff · v", vm.PhaseText);
        }
        finally { AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void What_holds_Continue_is_the_assistant_s_first_card_and_Squad_doesn_t_say_ready_over_the_hurt()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, savePath: null);
            var vm = new MainViewModel();
            vm.AttachSession(s);
            var team = s.HumanTeam;
            var next = s.NextClubGame!;
            // A rotation of your own (not the assistant's pick) with a hurt starter: it holds the game.
            var chart = RotationViewModel.Suggest(team);
            var hurt = team.Roster.First(p => chart.Starters.Contains(p.Id));
            chart.MinutesTargets[hurt.Id] = 30;
            team.DepthChart = new DepthChart { Starters = chart.Starters.ToList(), MinutesTargets = chart.MinutesTargets.ToDictionary(k => k.Key, v => v.Value + 0.5) };
            hurt.Injury = new Injury { Name = "Ankle sprain", Occurred = s.Today, ReturnDate = next.Date.AddDays(3) };
            Assert.Equal(hurt, SquadRules.InjuredInRotation(s));
            var advice = Assistant.Advise(s, "Home", GuideLevel.Beginner, new GuideProgress(), true, hurt);
            Assert.Equal("One thing needs you before we play on.", advice.Headline);
            var first = advice.Tasks[0];
            _out.WriteLine($"{first.Title}: {first.Detail}");
            Assert.Contains(hurt.Name, first.Title);
            Assert.True(first.NeedsYou);
            Assert.Contains($"out until {hurt.Injury.ReturnDate:MMM d}", first.Detail);
            Assert.Equal("Rotation", first.Page);
            Assert.DoesNotContain(advice.Tasks, t => t.Key.StartsWith("hurt-"));   // review: no "Y starts instead" beside it
            var head = SquadHeaderModel.Build(vm, "Squad");
            Assert.Contains("still in your rotation", head.Headline);
            // H697 (run 516): a second hurt starter is named too.
            var hurt2 = team.Roster.First(p => chart.Starters.Contains(p.Id) && p != hurt);
            hurt2.Injury = new Injury { Name = "Knock", Occurred = s.Today, ReturnDate = next.Date.AddDays(3) };
            head = SquadHeaderModel.Build(vm, "Squad");
            Assert.Contains(hurt.LastName, head.Headline);
            Assert.Contains(hurt2.LastName, head.Headline);
            Assert.Contains("are hurt and still in your rotation", head.Headline);

            // The assistant's own chart with too few fit players to leave the hurt out: nothing holds, but Squad isn't "ready".
            foreach (var p in team.Roster.Skip(4)) p.Injury = new Injury { Name = "Knock", Occurred = s.Today, ReturnDate = next.Date.AddDays(3) };
            Assert.Null(SquadRules.InjuredInRotation(s));
            Assert.NotNull(SquadRules.HurtInChart(s));
            head = SquadHeaderModel.Build(vm, "Squad");
            _out.WriteLine(head.Headline);
            Assert.DoesNotContain("Squad ready", head.Headline);
            Assert.Contains("short-handed", head.Headline);
        }
        finally { AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
