using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 459 (Danny's `danny-choices-dec16`, STAFF CONTRACT TALKS): coaches and staff negotiate their wage, years and post as
/// players do: an opening ask, a counter 4% lower a round, a signing within 2%, the talks ended after three low offers.
/// </summary>
public class StaffContractTalksTests
{
    private readonly ITestOutputHelper _out;
    public StaffContractTalksTests(ITestOutputHelper output) => _out = output;

    private static Staff Man(StaffRole role, int key, int coaching = 6, int dev = 6, int fit = 6, int med = 6, int scout = 6) => new()
    {
        Id = 9001, FirstName = "Test", LastName = "Coach", Role = role, BirthDate = new DateOnly(1980, 1, 1),
        Coaching = role == StaffRole.AssistantCoach ? key : coaching, Development = role == StaffRole.DevelopmentCoach ? key : dev,
        Fitness = role == StaffRole.StrengthCoach ? key : fit, Medical = role == StaffRole.Physio ? key : med, Scouting = role == StaffRole.Scout ? key : scout,
    };

    [Fact]
    public void He_counters_four_percent_lower_a_round_signs_within_two_and_walks_after_three_low_offers()
    {
        var st = Man(StaffRole.Physio, 14);
        long open = 1_000_000;
        int round = 0;
        // At his ask: signed at once.
        var yes = StaffTalks.Respond(st, open, 3, 980_000, 3, true, ref round);
        Assert.True(yes.Accepted, yes.Text);
        Assert.Equal(0, round);
        // Close: a counter 4% lower, then 8%, then 12% (the floor).
        var c1 = StaffTalks.Respond(st, open, 3, 900_000, 3, true, ref round);
        Assert.False(c1.Accepted); Assert.Equal(960_000, c1.Ask); Assert.Contains("Close", c1.Text);
        var c2 = StaffTalks.Respond(st, open, 3, 900_000, 3, true, ref round);
        Assert.Equal(920_000, c2.Ask);
        var c3 = StaffTalks.Respond(st, open, 3, 870_000, 3, true, ref round);
        Assert.False(c3.Accepted); Assert.Equal(880_000, c3.Ask);
        var c4 = StaffTalks.Respond(st, open, 3, 870_000, 3, true, ref round);
        Assert.True(c4.Accepted, c4.Text);   // 870K ≥ 98% of 880K, his floor
        Assert.Equal(863_000, StaffTalks.LowestAccepted(open));
        // Three offers far below: he ends the talks.
        round = 0;
        StaffReply last = null!;
        for (int i = 0; i < StaffTalks.Patience; i++) last = StaffTalks.Respond(st, open, 3, 400_000, 3, true, ref round);
        Assert.True(last.WalkedAway, last.Text);
    }

    [Fact]
    public void The_years_cost_money_and_must_be_near_what_he_wants_only_where_deals_run_out()
    {
        var st = Man(StaffRole.Physio, 14);
        Assert.Equal(1_060_000, StaffTalks.Ask(1_000_000, 3, 2, true, 0));   // a year short: 6% more
        Assert.Equal(970_000, StaffTalks.Ask(1_000_000, 3, 4, true, 0));     // a year longer: 3% less
        Assert.Equal(1_000_000, StaffTalks.Ask(1_000_000, 3, 1, false, 0));  // no years outside the NBA
        int round = 0;
        var no = StaffTalks.Respond(st, 1_000_000, 3, 2_000_000, 5, true, ref round);
        Assert.False(no.Accepted);
        Assert.StartsWith("He wants 3 years", no.Text);
        Assert.Equal(3, no.Years);
        round = 0;
        Assert.True(StaffTalks.Respond(st, 1_000_000, 3, 1_000_000, 5, false, ref round).Accepted);
    }

    [Fact]
    public void Another_post_needs_his_rating_there_and_pays_by_it()
    {
        var physio = Man(StaffRole.Physio, 15, fit: 12, coaching: 5);
        Assert.Null(StaffTalks.RoleRefusal(physio, StaffRole.StrengthCoach));
        Assert.Contains("Coaching is 5", StaffTalks.RoleRefusal(physio, StaffRole.AssistantCoach));
        Assert.Equal(StaffTalks.SideStep, StaffTalks.Premium(physio, StaffRole.StrengthCoach));
        Assert.True(StaffTalks.PayFor(physio, StaffRole.StrengthCoach) < StaffTalks.PayFor(physio, StaffRole.Physio));
        var asst = Man(StaffRole.AssistantCoach, 13, dev: 14);
        Assert.Equal(StaffTalks.StepDown, StaffTalks.Premium(asst, StaffRole.DevelopmentCoach));
        var dev = Man(StaffRole.DevelopmentCoach, 13, coaching: 12);
        Assert.Equal(0, StaffTalks.Premium(dev, StaffRole.AssistantCoach));   // the assistant's chair is a promotion
        Assert.Equal(Hardwood.Core.Generation.StaffGenerator.SalaryFor(physio), StaffTalks.PayFor(physio, physio.Role));
    }

    internal static GameSession Boston(string? path = null)
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        return GameSession.NewGame(2026, league.Teams.First(t => t.Abbreviation == "BOS").Id, path);
    }

    [Fact]
    public void Ended_talks_survive_a_reload_for_this_club_and_season()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run459-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = Boston(path);
            var him = s.League.FreeStaff.First(x => s.Interview(x).Willing);
            for (int i = 0; i < StaffTalks.Patience; i++) s.OfferStaff(him, 10_000, 3, him.Role);
            Assert.True(s.StaffTalksOver(him));
            var again = GameSession.Load(path);
            var same = again.League.FreeStaff.Single(x => x.Id == him.Id);
            Assert.True(again.StaffTalksOver(same));
            Assert.False(again.Interview(same).Willing);
            // The delegated end-of-summer hiring reads the same book (Offseason.AiHireStaff) for your club only.
            Assert.True(again.League.StaffTalksOff.Bars(same.Id, again.HumanTeam.Id, again.League.Season));
            Assert.False(again.League.StaffTalksOff.Bars(same.Id, again.HumanTeam.Id + 1, again.League.Season));
            Assert.False(again.League.StaffTalksOff.Bars(same.Id, again.HumanTeam.Id, again.League.Season + 1));
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileNameWithoutExtension(path) + "*")) File.Delete(f); }
    }

    [Fact]
    public void A_candidate_signs_for_less_after_two_rounds_and_can_fill_another_post()
    {
        var s = Boston();
        var him = s.League.FreeStaff.Where(x => s.Interview(x).Willing).OrderByDescending(x => x.KeyAttribute).First();
        var open = s.StaffOpening(him);
        Assert.Equal(s.Interview(him).Wage, open.Wage);   // the interview's terms are his opening ask
        long low = (long)(open.Wage * 0.85) / 1000 * 1000;
        var r1 = s.OfferStaff(him, low, open.Years, him.Role);
        var r2 = s.OfferStaff(him, low, open.Years, him.Role);
        Assert.False(r1.Accepted); Assert.False(r2.Accepted);
        Assert.Equal(2, s.StaffTalkRound(him));
        var r3 = s.OfferStaff(him, r2.Ask, open.Years, him.Role);
        Assert.True(r3.Accepted, r3.Text);
        Assert.Contains(him, s.HumanTeam.Staff);
        Assert.Equal(r2.Ask, him.Salary);
        Assert.True(him.Salary < open.Wage);
        Assert.Equal(open.Years, him.ContractYears);
        _out.WriteLine($"{him.Name}: opened {open.Wage}, signed {him.Salary} x {him.ContractYears}");

        // Another post: a candidate with the rating for it fills it, and the man there goes.
        var cand = s.League.FreeStaff.FirstOrDefault(x => x.Role != StaffRole.Physio && StaffTalks.Rating(x, StaffRole.Physio) >= StaffTalks.RoleFloor && s.StaffCannotTalk(x) == null);
        Assert.NotNull(cand);
        var was = s.HumanTeam.Staff.Single(x => x.Role == StaffRole.Physio);
        var asPhysio = s.StaffOpening(cand!, StaffRole.Physio);
        Assert.Equal(StaffRole.Physio, asPhysio.Role);
        var ok = s.OfferStaff(cand!, asPhysio.Wage, asPhysio.Years, StaffRole.Physio);
        Assert.True(ok.Accepted, ok.Text);
        Assert.Equal(StaffRole.Physio, cand!.Role);
        Assert.Same(cand, s.HumanTeam.Staff.Single(x => x.Role == StaffRole.Physio));
        Assert.Contains(was, s.League.FreeStaff);
        // A post he can't do costs no round.
        var weak = s.League.FreeStaff.FirstOrDefault(x => x.Role != StaffRole.AssistantCoach && x.Coaching < StaffTalks.RoleFloor && s.StaffCannotTalk(x) == null);
        if (weak != null)
        {
            var no = s.OfferStaff(weak, 9_000_000, 3, StaffRole.AssistantCoach);
            Assert.False(no.Accepted); Assert.False(no.CostsRound);
            Assert.Equal(0, s.StaffTalkRound(weak));
            Assert.Contains(weak, s.League.FreeStaff);
        }
    }

    [Fact]
    public void Ending_the_talks_closes_him_for_the_season_and_a_renewal_takes_your_terms()
    {
        var s = Boston();
        var him = s.League.FreeStaff.First(x => s.Interview(x).Willing);
        StaffReply r = null!;
        for (int i = 0; i < StaffTalks.Patience; i++) r = s.OfferStaff(him, 10_000, 3, him.Role);
        Assert.True(r.WalkedAway, r.Text);
        Assert.True(s.StaffTalksOver(him));
        Assert.False(s.Interview(him).Willing);
        Assert.Contains("ended the talks", s.HireOnTerms(him));
        Assert.DoesNotContain(him, s.HumanTeam.Staff);
        Assert.Contains(s.Inbox, m => m.Title == $"Talks off: {him.Name}");

        // One of yours in his final year: a new deal on your terms, his post kept.
        var mine = s.HumanTeam.Staff.First(x => x.Role == StaffRole.StrengthCoach);
        mine.ContractYears = 1;
        var renew = s.StaffOpening(mine, StaffRole.AssistantCoach);
        Assert.Equal(StaffRole.StrengthCoach, renew.Role);
        Assert.Equal(s.StaffRenewal(mine).Wage, renew.Wage);
        int years = Math.Max(1, renew.Years - 1);
        long ask = s.StaffAskNow(mine, years, mine.Role);
        var signed = s.OfferStaff(mine, ask, years, StaffRole.AssistantCoach);
        Assert.True(signed.Accepted, signed.Text);
        Assert.Equal(StaffRole.StrengthCoach, mine.Role);
        Assert.Equal(1 + years, mine.ContractYears);
        Assert.Equal(ask, mine.Salary);
        Assert.Contains(s.Inbox, m => m.Title == $"{mine.Name} extends");
    }

}

/// <summary>Run 459: the offer strip on the Staff page (Staff search and the Overview's renewal).</summary>
[Collection(SharedUiState.Name)]
public class StaffContractTalksUiTests
{
    private static GameSession Boston() => StaffContractTalksTests.Boston();

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Staff_search_and_the_renewal_carry_the_offer_strip()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var s = Boston();
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            w.Show(); vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            T Named<T>(string name) where T : Control => w.GetVisualDescendants().OfType<T>().Single(c => c.Name == name && c.IsEffectivelyVisible);
            var problems = new List<string>();
            void Scan(string what)
            {
                foreach (var scale in new[] { 1.0, 1.3 })
                {
                    w.ApplyScale(scale); Settle();
                    problems.AddRange(LayoutCheck.Scan(w).Select(x => $"{what} {scale}: {x}"));
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } dir)
                    {
                        Directory.CreateDirectory(dir);
                        w.Height = 1300; Settle(); w.CaptureRenderedFrame(); Settle();
                        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run459-{what}{(scale > 1 ? "-130" : "")}.png"));
                        w.Height = 800; Settle();
                    }
                }
                w.ApplyScale(1); Settle();
            }

            vm.Navigate("Staff & Training"); Settle();
            var st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            st.Tab = StaffViewModel.SearchTab; Settle();
            st.SetFilter(StaffViewModel.ComeFilter); Settle();
            var row = st.Market.First();
            st.PickMarket(row); Settle();
            Assert.Null(st.SearchTalk);   // no terms before the interview
            st.InterviewCandidate(); Settle();
            var talk = Assert.IsType<StaffTalkViewModel>(st.SearchTalk);
            Assert.True(Named<Button>("StaffOfferButton").IsEffectivelyEnabled);
            Assert.Equal(5, talk.RolePicks.Count);
            Assert.Equal(5, talk.YearPicks.Count);
            Assert.StartsWith("He asks $", talk.AskLine);
            Assert.Equal("Yes, he'd sign", talk.AcceptText);
            Scan("search-offer");
            // A low offer: a counter in the strip, the strip stays on him.
            talk.Wage = Math.Round(talk.Wage!.Value * 0.85m, 2);
            Assert.Equal("Close: he'd counter", talk.AcceptText);
            talk.OfferCommand.Execute(null); Settle();
            Assert.Same(talk, st.SearchTalk);
            Assert.Contains("wants $", talk.Reply);
            Assert.Contains("round 2", talk.AskLine);
            Assert.Equal("Yes, he'd sign", talk.AcceptText);   // the box now holds his counter
            talk.OfferCommand.Execute(null); Settle();
            Assert.Contains(row.Staff, s.HumanTeam.Staff);
            Assert.Null(st.SearchTalk);
            Assert.Equal("✓ Hired", st.HirePanel!.Button);

            // The Overview: a man in his final year gets a new-deal strip, without the post.
            var mine = s.HumanTeam.Staff.First(x => x.Role == StaffRole.StrengthCoach);
            mine.ContractYears = 1;
            st.Tab = 0; st.Refresh(); Settle();
            st.PickOurs(st.Ours.First(r => r.Staff == mine)); Settle();
            var renew = Assert.IsType<StaffTalkViewModel>(st.RenewTalk);
            Assert.False(renew.ShowRoles);
            Assert.Equal("NEW DEAL", renew.Title);
            Scan("renewal");
            renew.OfferCommand.Execute(null); Settle();
            Assert.True(mine.ContractYears > 1);
            Assert.Null(st.RenewTalk);
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
}
