using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 558, a bug-fix run: K100 (a star told no), and hunt 116's H874, H875, H876, H878 to H884, H886 and H819.</summary>
[Collection(SharedUiState.Name)]
public class Run558DeniedMoveTests
{
    private readonly ITestOutputHelper _out;
    public Run558DeniedMoveTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly (double W, double H, double Scale)[] Sizes = { (1480, 900, 1), (1280, 800, 1), (1280, 800, 1.3) };

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run558-{name}.png"));
    }
    private static void WithWindow(GameSession s, Action<MainWindow, MainViewModel> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show(); vm.AttachSession(s); Settle(window);
            body(window, vm);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
    private static List<string> OnScreen(Window w) => w.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "").ToList();

    // ---- K100: the critic's club, Maine (tier 2, seed 31), on the first January day a bigger club bids

    private static GameSession Maine(string? path = null)
    {
        int id = GameSession.NewGame(31, 1, null).World[UsaPyramid.Tier2].Clubs.First(t => t.FullName == "Maine Celtics").Id;
        var s = GameSession.NewGame(31, id, path);
        while (!s.IncomingBids.Any(b => b.WantsToGo) && s.Today < new DateOnly(2027, 1, 31)) { Quiet(s); s.AdvanceDay(); }
        Assert.Contains(s.IncomingBids, b => b.WantsToGo);
        return s;
    }
    private static void Quiet(GameSession s) { foreach (var d in s.OpenDecisions.Where(d => d.Topic != GameSession.DeniedTopic).ToList()) s.Answer(d.Id, d.SafeOption); }
    private static (IncomingBid Bid, Player Star) Wanted(GameSession s)
    {
        var bid = s.IncomingBids.First(b => b.WantsToGo);
        return (bid, s.HumanTeam.Roster.Single(p => p.Id == bid.PlayerId));
    }
    private static PendingDecision Moment(GameSession s) => Assert.Single(s.OpenDecisions, d => d.Topic == GameSession.DeniedTopic);
    private static int Of(PendingDecision d, string key) => d.Options.FindIndex(o => o.Key == key);
    /// <summary>Room for a raise, and a deal that runs past the summer, so all three answers are possible.</summary>
    private static void AllThree(GameSession s, Player star)
    {
        s.HumanTeam.Money.WageBudget = ContractMarket.Payroll(s.HumanTeam) + star.Contract!.Salary * 2;
        star.Contract.Years = 3;
        // Run 572: nor may he already be waiting on another promise, or have stopped believing you (another season's story).
        star.DistrustUntil = null; s.Promises.RemoveAll(p => p.PlayerId == star.Id);
    }

    [Fact]
    public void Refusing_a_star_who_wants_to_go_opens_one_moment_with_three_answers()
    {
        var s = Maine();
        var (bid, star) = Wanted(s);
        AllThree(s, star);
        string letter = s.Inbox.First(m => m.Title == $"Bid for {star.Name}").Body;
        _out.WriteLine(letter);
        Assert.Contains("He wants to go. Turn it down and he'll want a word with you.", letter);
        double before = star.Morale;
        Assert.Equal($"{star.LastName} wants a word: it's in your Inbox.", s.RejectBid(bid));
        var d = Moment(s);
        _out.WriteLine($"{d.Title}\n{d.Text}\n{string.Join("\n", d.Options.Select(o => $"[{o.Label}] {o.Hint}"))}");
        Assert.Equal(new[] { "promise", "raise", "no" }, d.Options.Select(o => o.Key));
        Assert.Equal(2, d.SafeOption);
        Assert.Contains(d, s.WaitingQuestions());   // it holds Continue, as every question does
        Assert.Contains(star.Name, d.Text);
        Assert.Equal(before, star.Morale);          // nothing lands before the answer
        // One a window: a second refusal the same month brings no second moment.
        s.Answer(d.Id, Of(d, "no"));
        var again = new IncomingBid { PlayerId = star.Id, FromTeamId = bid.FromTeamId, Fee = bid.Fee, Expires = bid.Expires, WantsToGo = true, WageThere = bid.WageThere };
        s.IncomingBids.Add(again);
        Assert.Null(s.RejectBid(again));
        Assert.Empty(s.OpenDecisions.Where(x => x.Topic == GameSession.DeniedTopic));
    }

    [Fact]
    public void A_settled_man_gives_none_and_a_bid_left_alone_counts_as_a_no()
    {
        var s = Maine();
        var (bid, star) = Wanted(s);
        AllThree(s, star);
        var other = s.HumanTeam.Roster.First(p => p != star);
        var settled = new IncomingBid { PlayerId = other.Id, FromTeamId = bid.FromTeamId, Fee = 100_000, Expires = bid.Expires };
        s.IncomingBids.Add(settled);
        Assert.Null(s.RejectBid(settled));
        Assert.DoesNotContain(s.OpenDecisions, d => d.Topic == GameSession.DeniedTopic);
        while (s.Today <= bid.Expires.AddDays(1)) { s.IncomingBids.RemoveAll(b => b != bid); Quiet(s); AllThree(s, star); s.AdvanceDay(); }   // run 572: his bid only (one moment a window, and a second star had a bid too)
        var d = Moment(s);
        _out.WriteLine($"{s.Today}: {d.Text}\n{string.Join("\n", d.Options.Select(o => $"[{o.Label}] {o.Hint}"))}");
        Assert.Contains("in the summer", d.Options[0].Label);
        s.Answer(d.Id, 0);
        Assert.Equal(new DateOnly(2027, 9, 30), s.MovePromise(star)!.Until);
    }

    [Fact]
    public void A_no_weighs_on_him_and_a_kind_word_doesnt_lift_it()
    {
        var s = Maine();
        var (bid, star) = Wanted(s);
        AllThree(s, star);
        s.RejectBid(bid);
        var d = Moment(s);
        double before = star.Morale;
        _out.WriteLine(s.Answer(d.Id, Of(d, "no")));
        Assert.InRange(before - star.Morale, 3, 18);
        Assert.Equal(PeopleEngine.DeniedReason, star.BoostReason);
        Assert.InRange(star.MoodBoost, -18, -3);
        Assert.Equal(new DateOnly(2027, 9, 30), star.BoostUntil);
        PeopleEngine.Boost(star, 10, s.Today.AddDays(28), "Encouraged by your talk", s.Today);
        Assert.Equal(PeopleEngine.DeniedReason, star.BoostReason);
        PeopleEngine.Boost(star, 20, s.Today.AddDays(90), "Has accepted his situation", s.Today);   // but he can make his peace with it
        Assert.Equal("Has accepted his situation", star.BoostReason);
    }

    [Fact]
    public void A_raise_costs_the_wage_it_says_and_isnt_offered_without_the_room()
    {
        var s = Maine();
        var (bid, star) = Wanted(s);
        AllThree(s, star);
        long wage = star.Contract!.Salary, payroll = ContractMarket.Payroll(s.HumanTeam);
        s.RejectBid(bid);
        var d = Moment(s);
        Assert.InRange(d.Amount, (long)(wage * 1.15), (long)(wage * 1.5) + 1);
        s.HumanTeam.Money.WageBudget = payroll;   // the room has gone since
        Assert.Contains("no longer has room", s.Answer(d.Id, Of(d, "raise")));
        Assert.True(d.Open); Assert.Equal(wage, star.Contract.Salary);
        s.HumanTeam.Money.WageBudget = payroll + wage;
        double before = star.Morale;
        _out.WriteLine(s.Answer(d.Id, Of(d, "raise")));
        Assert.Equal(d.Amount, star.Contract.Salary);
        Assert.Equal(payroll + d.Amount - wage, ContractMarket.Payroll(s.HumanTeam));
        Assert.True(star.Morale > before || star.Morale == 100);

        s.HumanTeam.Money.WageBudget = payroll;
        Assert.Null(s.RaiseFor(star, bid.WageThere));
    }

    [Fact]
    public void A_raise_or_a_promise_ends_an_earlier_no()
    {
        foreach (string key in new[] { "raise", "promise" })
        {
            var s = Maine();
            var (bid, star) = Wanted(s);
            AllThree(s, star);
            star.BoostReason = PeopleEngine.DeniedReason; star.MoodBoost = -10; star.BoostUntil = s.Today.AddDays(100);
            s.RejectBid(bid);
            var d = Moment(s);
            s.Answer(d.Id, Of(d, key));
            Assert.NotEqual(PeopleEngine.DeniedReason, star.BoostReason);
            Assert.Equal(key == "raise" ? 10 : 0, star.MoodBoost);
        }
    }

    [Fact]
    public void A_promise_is_judged_by_the_next_bid()
    {
        foreach (bool sell in new[] { true, false })
        {
            var s = Maine();
            var (bid, star) = Wanted(s);
            AllThree(s, star);
            s.RejectBid(bid);
            var d = Moment(s);
            s.Answer(d.Id, Of(d, "promise"));
            Assert.NotNull(s.MovePromise(star));
            var next = new IncomingBid { PlayerId = star.Id, FromTeamId = bid.FromTeamId, Fee = bid.Fee, Expires = s.Today.AddDays(3), WantsToGo = true, WageThere = bid.WageThere };
            s.IncomingBids.Add(next);
            if (sell)
            {
                // One sale in seven falls through on his own terms; the promise then stands. Bid again until he goes.
                for (int i = 0; i < 20 && s.HumanTeam.Roster.Contains(star); i++)
                {
                    if (!s.IncomingBids.Contains(next)) s.IncomingBids.Add(next);
                    Assert.NotNull(s.MovePromise(star));
                    _out.WriteLine(s.AcceptBid(next));
                }
                Assert.DoesNotContain(star, s.HumanTeam.Roster);
                Assert.Empty(s.Promises);
                Assert.Contains(s.SpiritFactors(), f => f.reason == $"You kept your word to {star.LastName}" && f.effect > 0);
            }
            else
            {
                double before = star.Morale;
                // You promised the summer: another bid this January doesn't test it.
                Assert.Null(s.RejectBid(next)); Assert.NotNull(s.MovePromise(star)); Assert.Equal(before, star.Morale);
                s.MovePromise(star)!.Until = new DateOnly(s.Today.Year, 1, 31);   // as a summer promise stands in January
                s.IncomingBids.Add(next);
                Assert.Contains("broke your promise", s.RejectBid(next));
                Assert.True(star.Morale <= Math.Max(0, before - 25));
                Assert.True(star.DistrustUntil > s.Today);
                Assert.Contains(s.Inbox, m => m.Title == $"Promise broken: {star.Name}");
                Assert.Empty(s.Promises);
            }
        }
    }

    [Fact]
    public void A_promise_no_club_tested_lapses_without_blame()
    {
        var s = Maine();
        var (_, star) = Wanted(s);
        s.Promises.Add(new Promise { PlayerId = star.Id, TeamId = s.HumanTeam.Id, Kind = Promise.Move, Made = s.Today, Until = s.Today.AddDays(2) });
        s.IncomingBids.Clear();
        for (int i = 0; i < 10; i++) { Quiet(s); s.AdvanceDay(); }
        Assert.Null(s.MovePromise(star));
        Assert.Contains(s.Inbox, m => m.Body.Contains($"No bigger club came for {star.Name}"));
        Assert.DoesNotContain(s.Inbox, m => m.Title.StartsWith("Promise broken"));
    }

    [Fact]
    public void The_question_and_the_promise_survive_a_reload()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hw-558-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = Maine(path);
            var (bid, star) = Wanted(s);
            AllThree(s, star);
            s.SaveNow();
            var back = GameSession.Load(path);
            Assert.Contains(back.IncomingBids, b => b.PlayerId == star.Id && b.WantsToGo && b.WageThere == bid.WageThere);
            back.RejectBid(back.IncomingBids.First(b => b.PlayerId == star.Id));
            back = GameSession.Load(path);
            var d = Moment(back);
            Assert.True(d.Amount > 0);
            back.Answer(d.Id, Of(d, "promise")); back.SaveNow();
            back = GameSession.Load(path);
            var him = back.HumanTeam.Roster.Single(p => p.Id == star.Id);
            Assert.Equal(new DateOnly(2027, 9, 30), back.MovePromise(him)!.Until);
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) try { File.Delete(f); } catch { } }
    }

    [Fact]
    public void Going_up_clears_the_air()
    {
        // The strongest clubs of tier 4 (seed 31), in turn, until one goes up. Run 572: it was Kansas City only, one season's luck.
        GameSession s = null!; int id = 0;
        foreach (int club in GameSession.NewGame(31, 1, null).World[UsaPyramid.Tier4].Clubs.OrderByDescending(t => Hardwood.Core.World.QuickSim.Strength(t)).ThenBy(t => t.Id).Take(6).Select(t => t.Id).ToList())
        {
            id = club; s = GameSession.NewGame(31, id, null);
            for (int i = 0; i < 400 && s.Phase != SessionPhase.Offseason; i++) { Quiet(s); s.AdvanceDay(); }
            if (s.MyPromotion() != null) break;
        }
        Assert.NotNull(s.MyPromotion());
        var men = s.HumanTeam.Roster.OrderBy(p => p.Id).Take(3).ToList();
        men[0].BoostReason = PeopleEngine.DeniedReason; men[0].MoodBoost = -10; men[0].BoostUntil = new DateOnly(2027, 9, 30);
        s.Promises.Add(new Promise { PlayerId = men[1].Id, TeamId = id, Kind = Promise.Move, Made = s.Today, Until = new DateOnly(2027, 9, 30) });
        double other = men[2].MoodBoost;
        s.AdvanceOffseason();
        Assert.All(men.Take(2), m => Assert.Contains(s.Inbox, x => x.Title == $"{m.Name}: \"You were right\""));
        Assert.True(men[0].MoodBoost > 0); Assert.Null(s.MovePromise(men[1])); Assert.Equal(other, men[2].MoodBoost);
        int told = s.Inbox.Count(x => x.Title.EndsWith("\"You were right\""));
        // A bid he wanted, ignored all summer: the club goes up, the new season opens, and nobody asks why.
        var late = s.HumanTeam.Roster.First(p => p.Contract is { Years: >= 2 });
        s.IncomingBids.Add(new IncomingBid { PlayerId = late.Id, FromTeamId = 1, Fee = 100_000, Expires = new DateOnly(2027, 7, 15), WantsToGo = true, WageThere = 9_000_000 });
        for (int i = 0; i < 200 && s.Phase == SessionPhase.Offseason; i++) { Quiet(s); s.AdvanceOffseason(); }
        Assert.Equal(SessionPhase.Preseason, s.Phase); Assert.Equal(UsaPyramid.Tier3, s.HumanLeague!.Key);
        Assert.DoesNotContain(s.OpenDecisions, x => x.Topic == GameSession.DeniedTopic);
        Assert.Equal(told, s.Inbox.Count(x => x.Title.EndsWith("\"You were right\"")));   // told once
        Assert.DoesNotContain(s.Inbox, x => x.Date.Month >= 5 && x.Body.Contains("he'll want a word"));          // the summer's bids don't ask it either
    }

    [AvaloniaFact]
    public void The_moment_is_answered_in_the_inbox()
    {
        var s = Maine();
        var (bid, star) = Wanted(s);
        AllThree(s, star);
        WithWindow(s, (w, vm) =>
        {
            vm.Navigate("Transactions"); Settle(w); Shot(w, "bid");
            s.RejectBid(bid);
            foreach (var (width, height, scale) in Sizes)
            {
                w.ApplyScale(scale); w.Width = width; w.Height = height;
                vm.Navigate("Home"); Settle(w);
                Assert.True(vm.HoldForQuestions()); Settle(w);
                var words = OnScreen(w);
                Assert.Contains(words, t => t.Contains("Promise he can go in the summer"));
                Assert.Contains(words, t => t.Contains("Give him a raise to"));
                Assert.Contains(words, t => t.Contains("We need you here"));
                var bad = LayoutCheck.Scan(w); Shot(w, $"moment-{width}-{scale * 100:0}");
                Assert.True(!bad.Any(), string.Join("\n", bad));
            }
        });
    }

    // ---- H874, H875: a Spurs spring

    [AvaloniaFact]
    public void The_playoff_calendar_has_its_games_and_the_round_you_lost_in_its_name()
    {
        var s = GameSession.NewGame(77, RealWorldData.NewWorld(77).Item1.Teams.First(t => t.Abbreviation == "SAS").Id, null);
        while (s.Phase != SessionPhase.Postseason && s.Phase != SessionPhase.Offseason) { Quiet(s); s.AdvanceDay(); }
        int checkedSeries = 0;
        while (s.Phase == SessionPhase.Postseason && s.SeriesGamesAhead().Count == 0) { Quiet(s); s.AdvanceDay(); }
        WithWindow(s, (w, vm) =>
        {
            vm.Navigate("Schedule & Results"); Settle(w);
            Assert.Contains(OnScreen(w), t => t.Contains("Next game", StringComparison.OrdinalIgnoreCase)); Shot(w, "schedule-playoffs");
            vm.Navigate("Staff & Training"); Settle(w); Shot(w, "training-playoffs");
            var staff = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            var ahead = s.SeriesGamesAhead();
            var sunday = s.Today.AddDays((7 - (int)s.Today.DayOfWeek) % 7);
            if (ahead[0].Date <= sunday) Assert.Contains(staff.WeekTiles, t => t.Label.EndsWith(ahead[0].Opponent.Abbreviation));
        });
        while (s.Phase == SessionPhase.Postseason)
        {
            var ahead = s.SeriesGamesAhead();
            if (ahead.Count > 0)
            {
                Assert.Equal(s.NextClubGame!.Date, ahead[0].Date); Assert.Equal(s.NextClubGame.Home, ahead[0].Home);
                // What it says is certain is played on the day it says.
                while (s.Phase == SessionPhase.Postseason && s.Today <= ahead[^1].Date) { Quiet(s); s.AdvanceDay(); }
                foreach (var g in ahead) Assert.Contains(s.MyGames(), x => x.Played && x.Date == g.Date && x.Home == g.Home && x.Opponent == g.Opponent);
                checkedSeries++;
            }
            else { Quiet(s); s.AdvanceDay(); }
            if (MainViewModel.SeasonOverText(s) is { } over)
            {
                var last = s.Postseason!.Series.Last(x => x.Higher == s.HumanTeam || x.Lower == s.HumanTeam);
                _out.WriteLine($"{s.Today}: lost in {last.Round}: {over}");
                Assert.Equal(last.Round.EndsWith(" Finals"), over == "out in the conference finals");
                break;
            }
        }
        Assert.True(checkedSeries > 0);
    }

    // ---- H876

    [Fact]
    public void A_champion_keeps_its_coach()
    {
        int champions = 0, changed = 0;
        foreach (ulong seed in new[] { 31UL, 116UL })
        {
            var s = GameSession.NewGame(seed, 1, null);
            var coach = new Dictionary<int, string>(); var seen = new HashSet<int>();
            while (s.Phase != SessionPhase.Offseason)
            {
                foreach (var c in s.World.Competitions) foreach (var t in c.Clubs) coach[t.Id] = t.CoachName;
                Quiet(s); s.AdvanceDay();
                foreach (var c in s.World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic && s.LeagueChangesDone.Contains($"{c.Key}:{s.League.Season}") && seen.Add(c.Profile.Name.GetHashCode())))
                {
                    if (c.Season.ChampionId is not { } id || c.Clubs.FirstOrDefault(t => t.Id == id) is not { } champ) continue;
                    champions++;
                    if (champ.CoachName != coach[id]) { changed++; _out.WriteLine($"{seed}: {champ.FullName} changed coach"); }
                }
            }
            var title = s.League.Teams.Single(s.WonATitle);
            Assert.Equal(s.League.History.Last().ChampionTeamId, title.Id);
        }
        _out.WriteLine($"{champions} champions, {changed} changed coach");
        Assert.True(champions > 30); Assert.Equal(0, changed);
    }

    // ---- H819

    [AvaloniaFact]
    public void All_four_plays_can_be_read_at_large_text()
    {
        var s = GameSession.NewGame(115, RealWorldData.NewWorld(115).Item1.Teams.First(t => t.Abbreviation == "SAS").Id, null);
        WithWindow(s, (w, vm) =>
        {
            var game = new GameSimulator().StartLive(s.HumanTeam, s.League.Teams.First(t => t.Abbreviation == "DET"), s.League.Rules, 115, s.Today);
            var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
            vm.InLiveGame = true; vm.CurrentPage = page; Settle(w);
            page.SkipBoardsCommand.Execute(null); Settle(w);
            while (game.Result.Elapsed < 900) page.Play(0.25);
            foreach (var (width, height, scale) in Sizes)
            {
                page.CloseQuick(); Settle(w);   // so the card opens fresh at each size
                w.ApplyScale(scale); w.Width = width; w.Height = height; Settle(w);
                foreach (string q in new[] { "play", "offence" })
                {
                    page.CloseQuick(); page.OpenQuick(q); Settle(w); Settle(w);
                    var view = w.GetVisualDescendants().OfType<LiveGameView>().Single(v => v.IsEffectivelyVisible);
                    var list = view.FindControl<ScrollViewer>("QuickPage")!;
                    _out.WriteLine($"{q} {width}/{scale}: {page.QuickRows.Count} choices need {list.Extent.Height:0}, have {list.Viewport.Height:0}; counts shown {view.FindControl<Border>("QuickSinceBox")!.IsVisible}");
                    Shot(w, $"{q}-{width}-{scale * 100:0}");
                    // It fits here; CI's wider fonts may wrap a reason once more, which still leaves every play readable.
                    if (q == "play") Assert.True(list.Extent.Height <= list.Viewport.Height + 18, $"{q} at {width}/{scale}");
                }
            }
        });
    }

    // ---- the small ones

    [Fact]
    public void A_cup_tie_before_you_came_says_so_and_the_news_names_the_club()
    {
        var s = GameSession.NewGame(31, GameSession.NewGame(31, 1, null).World[UsaPyramid.Tier4].Clubs[0].Id, null);
        while (s.Today < new DateOnly(2026, 11, 20)) { Quiet(s); s.AdvanceDay(); }
        var tie = s.NationalCupNow!.Ties.First(t => t.Played && t.Has(s.HumanTeam.Id));
        Assert.All(s.NationalCupGamesOf(s.HumanTeam), g => Assert.False(g.NotCoached));
        tie.Result = null; s.Job.HiredOn = s.Today;   // as it looks to a coach hired today: a score and no box score
        Assert.True(s.NationalCupGamesOf(s.HumanTeam).First(g => g.Date == tie.Date).NotCoached);
        s.CoachLeaves(s.World[UsaPyramid.Tier4].Clubs.First(t => t != s.HumanTeam));
        Assert.DoesNotContain(s.WorldDigest, d => System.Text.RegularExpressions.Regex.IsMatch(d.Title, "^[A-Z]{3} change coach"));
        Assert.Contains(s.WorldDigest, d => d.Title.EndsWith(" change coach"));
    }

    [AvaloniaFact]
    public void The_prospects_table_shows_the_potential_at_large_text()
    {
        var s = GameSession.NewGame(77, RealWorldData.NewWorld(77).Item1.Teams.First(t => t.Abbreviation == "SAS").Id, null);
        WithWindow(s, (w, vm) =>
        {
            w.ApplyScale(1.3); w.Width = 1280; w.Height = 800; Settle(w);
            vm.Navigate("College"); Settle(w);
            var tabs = w.GetVisualDescendants().OfType<TabControl>().First(t => t.Items.OfType<TabItem>().Any(i => i.Header as string == "Prospects"));
            tabs.SelectedItem = tabs.Items.OfType<TabItem>().First(i => i.Header as string == "Prospects"); Settle(w);
            var college = (CollegeViewModel)vm.CurrentPage!;
            college.Age = "College (18-22)"; Settle(w); Shot(w, "prospects-1280-130");
            var grid = w.GetVisualDescendants().OfType<DataGrid>().First(g => g.IsEffectivelyVisible);
            double upTo = grid.Columns.OrderBy(c => c.DisplayIndex).TakeWhile(c => c.Header as string != "Program or high school").Sum(c => c.ActualWidth);
            Assert.True(upTo < grid.Bounds.Width, $"{upTo:0} of {grid.Bounds.Width:0}");
            Assert.Contains(grid.Columns, c => c.Header as string == "PA" && c.DisplayIndex < 5);
        });
    }
}
