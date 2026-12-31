using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 556, a bug-fix run on hunt 115: H632, H690, H860, H861, H864, H866, H867, H870, H872.</summary>
[Collection(SharedUiState.Name)]
public class Run556PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run556PolishTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly (double W, double H, double Scale)[] Sizes = { (1480, 900, 1), (1280, 800, 1), (1280, 800, 1.3) };

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run556-{name}.png"));
    }
    private static void WithWindow(GameSession s, Action<MainWindow, MainViewModel> body, double scale = 1, double width = 1480, double height = 900)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = width, Height = height };
            window.Show(); vm.AttachSession(s); window.ApplyScale(scale); window.Width = width; window.Height = height; Settle(window);
            body(window, vm);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
    private static GameSession Nba(ulong seed, string club) =>
        GameSession.NewGame(seed, RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == club).Id, savePath: null);
    private static void Answer(GameSession s) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); }
    private static List<string> OnScreen(Window w) => w.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "").ToList();

    // ---- H860

    [Theory]
    [InlineData(1.0, "Fresh")]
    [InlineData(0.91, "Fresh")]
    [InlineData(0.85, "Fresh")]
    [InlineData(0.84, "Tiring")]
    [InlineData(0.70, "Tiring")]
    [InlineData(0.69, "Tired")]
    public void One_rule_says_how_tired_a_man_is(double energy, string state) => Assert.Equal(state, LiveGameViewModel.Legs(energy, 0.70).ToString());

    [AvaloniaFact]
    public void A_man_the_sub_card_calls_fresh_is_not_tired_in_a_play()
    {
        var s = Nba(115, "SAS");
        WithWindow(s, (w, vm) =>
        {
            var game = new GameSimulator().StartLive(s.HumanTeam, s.League.Teams.First(t => t.Abbreviation == "DET"), s.League.Rules, 115, s.Today);
            var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
            vm.InLiveGame = true; vm.CurrentPage = page; Settle(w);
            page.SkipBoardsCommand.Execute(null); Settle(w);
            int fresh = 0, tired = 0, said = 0;
            foreach (int at in new[] { 300, 700, 1000, 1500, 2000, 2500 })
            {
                while (game.Result.Elapsed < at && !game.Complete) page.Play(0.25);
                page.CloseQuick(); page.OpenQuick("sub");
                var subs = page.QuickRows.ToDictionary(r => r.Label, r => r.Tag);
                page.CloseQuick(); page.OpenQuick("play");
                for (int k = 0; k < PlayCalling.All.Count; k++)
                {
                    page.QuickRows[k].Pick.Execute(null);   // who is it for?
                    foreach (var r in page.QuickRows)
                    {
                        if (!subs.TryGetValue(r.Label, out var tag)) continue;
                        if (r.Why.Contains("is tired", StringComparison.OrdinalIgnoreCase)) { tired++; Assert.False(tag is "Fresh" or "Tiring", $"{r.Label} {tag}: {r.Why}"); }
                        if (r.Why.Contains("is tiring", StringComparison.OrdinalIgnoreCase)) Assert.False(tag is "Fresh" or "Tired", $"{r.Label} {tag}: {r.Why}");
                        if (r.Why.Contains("at full energy", StringComparison.OrdinalIgnoreCase)) { said++; Assert.False(tag is "Tiring" or "Tired", $"{r.Label} {tag}: {r.Why}"); }
                        if (tag == "Fresh") fresh++;
                    }
                    if (at == 700 && k == 0) Shot(w, "play-1480");
                    page.CloseQuick(); page.OpenQuick("play");
                }
            }
            _out.WriteLine($"{fresh} rows for a fresh man, {said} say he isn't at full energy, {tired} say tired");
            Assert.True(fresh > 0 && said > 0);
        });
    }

    // ---- H861

    [Fact]
    public void Only_a_real_mark_makes_a_record_in_a_real_career()
    {
        var (league, _) = RealWorldData.NewWorld(31);
        var g = new GameSimulator().Simulate(league.Teams[0], league.Teams[1], Rules.Nba, 7);
        RealRecordChase.EnsureSeeded(league);
        Assert.NotEmpty(league.Records.RealMarks);
        Assert.Empty(league.Records.Consider(g, new DateOnly(2026, 11, 2), 2026));
        foreach (var l in g.Home.Lines.Concat(g.Away.Lines)) l.Points += 2;   // each man's best of the career so far, and nowhere near a hundred
        Assert.Empty(league.Records.Consider(g, new DateOnly(2027, 11, 2), 2027));
        Assert.Equal(2027, league.Records.Top("pts")[0].Season);   // the book still keeps it
    }

    // ---- H632

    [Fact]
    public void A_losing_coach_isnt_coach_of_the_year()
    {
        var (league, _) = RealWorldData.NewWorld(31);
        var teams = league.Teams.OrderByDescending(t => t.Roster.OrderByDescending(p => p.CurrentAbility).Take(8).Average(p => p.CurrentAbility)).ThenBy(t => t.Id).ToList();
        var table = new Standings(league);
        // The weakest squad wins 37 of 82 and climbs far; every other club finishes about where it should, and few of the rest win half.
        for (int i = 0; i < teams.Count; i++)
        {
            var r = table[teams[i]];
            r.Wins = i == teams.Count - 1 ? 37 : i < 14 ? 62 - i : 34 - (i - 14); r.Losses = 82 - r.Wins;
        }
        var ranking = new AwardsEngine(league, table, new(), new Hardwood.Core.Rng(5)).CoachRanking();
        double Pct(Team t) => table[t].WinPct;
        _out.WriteLine(string.Join("\n", ranking.Take(6).Select(x => $"{x.Team.Abbreviation} {x.Score:0.0} {x.Expected} {x.Actual} {Pct(x.Team):0.000}")));
        Assert.True(ranking.MaxBy(x => x.Score).Team is var best && Pct(best) < 0.5);   // on the climb alone a loser wins it
        Assert.True(Pct(ranking[0].Team) >= 0.5);
        int firstLoser = ranking.FindIndex(x => Pct(x.Team) < 0.5);
        Assert.All(ranking.Skip(firstLoser), x => Assert.True(Pct(x.Team) < 0.5));
    }

    // ---- H690, H864: one Spurs season, the hunter's

    [AvaloniaFact]
    public void A_star_out_of_the_playoffs_is_the_headline()
    {
        var s = Nba(115, "SAS");
        var march = new List<string>();
        while (s.Phase is SessionPhase.Preseason or SessionPhase.RegularSeason)
        {
            // H690: a star is hurt on the last night, before the eve's story.
            if (s.Schedule.Count(g => !s.Results.ContainsKey(g.Index)) is > 0 and <= 16 && s.HumanTeam.Roster.All(p => p.Injury?.Name != "Sprained knee"))
            {
                foreach (var p in s.HumanTeam.Roster) p.Injury = null;
                var star = s.HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ElementAt(1);
                star.Injury = new Injury { Name = "Sprained knee", Occurred = s.Today, ReturnDate = new DateOnly(2027, 5, 15) };
            }
            Answer(s); s.AdvanceDay();
        }
        foreach (var m in s.Inbox.Where(m => m.Date >= new DateOnly(2027, 3, 1) && m.Date <= new DateOnly(2027, 3, 31))) march.AddRange(m.Body.Split('\n').Where(l => l.StartsWith("• ")));
        _out.WriteLine(string.Join("\n", march));
        var week = march.Where(l => l.Contains("College Championship Week: ")).ToList();
        Assert.InRange(week.Count, 1, 3);
        Assert.Contains(week, l => l.Contains("all 32 automatic bids to March Madness are won"));
        Assert.DoesNotContain(march, l => l.Contains(CollegeWorld.AutoBidWords));
        Assert.DoesNotContain(s.Inbox, m => m.Title.Contains("New league record"));

        var hurt = Assert.Single(s.PlayoffStarsOut);
        var eve = s.Inbox.First(m => m.Title.StartsWith("The playoffs begin"));
        _out.WriteLine(eve.Body);
        Assert.Contains($"You start without {hurt.Name} (sprained knee, out until May 15)", eve.Body);
        // Run 594: another man can be hurt on the last night too (Harrison Barnes here); the rest is about the star alone.
        foreach (var p in s.HumanTeam.Roster.Where(p => p != hurt)) p.Injury = null;

        Answer(s);   // (a press conference after a heavy defeat would be the headline)
        var advice = Assistant.Advise(s, "Home", GuideLevel.Experienced, new GuideProgress { SeasonsPlayed = 1 });
        _out.WriteLine($"{advice.Headline}\n{string.Join("\n", advice.Tasks.Select(t => $"{t.Priority} {t.Title}: {t.Detail}"))}");
        Assert.Equal($"We play on without {hurt.Name}.", advice.Headline);
        Assert.Equal($"{hurt.Name} is out until May 15", advice.Tasks[0].Title);
        Assert.False(advice.Tasks[0].NeedsYou);
        Assert.DoesNotContain(advice.Tasks, t => t.Key.StartsWith("hurt-") && t.Title.Contains(hurt.Name));
        // With a rotation of your own, the man who comes in for him is named.
        var five = Lineups.StartingFive(s.HumanTeam, s.Today).ToList();
        if (!five.Contains(hurt)) five[4] = hurt;
        s.HumanTeam.DepthChart = new DepthChart { Starters = five.Select(p => p.Id).ToList(), MinutesTargets = five.ToDictionary(p => p.Id, _ => 30.0) };
        var card = Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).First(t => t.Key.StartsWith(Assistant.StarOutKey));
        _out.WriteLine(card.Detail);
        Assert.Contains(" starts instead. Look at who takes his minutes and shots", card.Detail);
        Assert.DoesNotContain(Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()), t => t.Key.StartsWith("hurt-"));
        s.HumanTeam.DepthChart = null;
        // While he holds Continue (left in the rotation you set), only the hold card names him.
        Assert.DoesNotContain(Assistant.Advise(s, "Home", GuideLevel.Experienced, new GuideProgress { SeasonsPlayed = 1 }, rotationHolds: true, heldBy: hurt).Tasks, t => t.Key.StartsWith(Assistant.StarOutKey));
        foreach (var (w, h, scale) in Sizes)
            WithWindow(s, (win, vm) =>
            {
                vm.Navigate("Home"); Settle(win); Shot(win, $"star-home-{w:0}-{scale:0.0}");
                var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
                Assert.Contains(home.Needs, n => n.Tag == "GAME" && n.Title == $"{hurt.Name} is out until May 15");
                if (SquadRules.InjuredInRotation(s) == null) Assert.Equal($"We play on without {hurt.Name}.", home.HomeHeadline);
                Assert.Contains(home.HomeHeadline, OnScreen(win));
            }, scale, w, h);

        // A card dismissed is that injury's only; two stars out share a card, and the hold on one leaves the other named.
        string Key() => Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).First(t => t.Key.StartsWith(Assistant.StarOutKey)).Key;
        string first = Key();
        hurt.Injury = new Injury { Name = "Sprained knee", Occurred = s.Today, ReturnDate = new DateOnly(2027, 5, 20) };
        Assert.NotEqual(first, Key());
        var best = s.HumanTeam.Roster.Where(p => p != hurt).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).First();
        best.Injury = new Injury { Name = "Broken hand", Occurred = s.Today, ReturnDate = new DateOnly(2027, 5, 2) };
        var two = Assistant.Advise(s, "Home", GuideLevel.Experienced, new GuideProgress { SeasonsPlayed = 1 }, rotationHolds: true, heldBy: hurt).Tasks.Single(t => t.Key.StartsWith(Assistant.StarOutKey));
        _out.WriteLine($"{two.Title}: {two.Detail}");
        Assert.Contains($"{best.Name} is out until May 2; {hurt.Name} is out until May 20.", two.Detail);
        // Long gone is no news.
        best.Injury = new Injury { Name = "Broken hand", Occurred = s.Today.AddDays(-120), ReturnDate = new DateOnly(2027, 5, 2) };
        Assert.Equal(new[] { hurt }, s.PlayoffStarsOut);
        best.Injury = null;

        // Out for good, and a short knock.
        hurt.Injury = new Injury { Name = "Torn ACL", Occurred = s.Today, ReturnDate = new DateOnly(2027, 11, 20) };
        Assert.Equal("out for the rest of the season", s.OutWords(hurt));
        hurt.Injury = new Injury { Name = "Sprained ankle", Occurred = s.Today, ReturnDate = s.NextClubGame!.Date.AddDays(3) };
        Assert.Empty(s.PlayoffStarsOut);
    }

    [Fact]
    public void In_the_regular_season_a_hurt_star_is_the_usual_heads_up()
    {
        var s = Nba(115, "SAS");
        while (!s.MyGames().Any(g => g.Played)) { Answer(s); s.AdvanceDay(); }
        s.HumanTeam.Roster.MaxBy(p => p.CurrentAbility)!.Injury = new Injury { Name = "Sprained knee", Occurred = s.Today, ReturnDate = s.Today.AddDays(40) };
        Assert.Empty(s.PlayoffStarsOut);
    }

    // ---- H866

    [Fact]
    public void A_leader_with_no_at_large_case_is_told_so_and_the_nit_is_always_named()
    {
        // The real 32 conferences.
        var rng = new Hardwood.Core.Rng(77); var sim = new GameSimulator();
        var c = RealWorldData.NewWorld(77).Item2.College!;
        c.PlayThrough(new DateOnly(2027, 3, 2), sim, rng);
        var p = c.Bracketology();
        var hope = p.AutoBids.Keys.ToDictionary(id => id, id => c.AtLargeHope(p, id));
        _out.WriteLine($"{hope.Values.Count(x => x)} of {hope.Count} projected champions have an at-large case");
        Assert.True(hope.Values.Any(x => x) && hope.Values.Any(x => !x));
        // The weakest champion hasn't one, a top-four seed has.
        Assert.False(hope[p.Seeds.Where(x => hope.ContainsKey(x.Key)).MaxBy(x => x.Value).Key]);
        Assert.All(p.Seeds.Where(x => x.Value <= 4 && hope.ContainsKey(x.Key)), x => Assert.True(hope[x.Key]));
        c.ManagedProgramId = hope.First(x => !x.Value).Key;
        c.CoachNews.Clear();
        c.PlayThrough(new DateOnly(2027, 3, 16), sim, rng);
        var news = c.CoachNews.Single(n => n.Title.StartsWith("Selection Sunday"));
        _out.WriteLine($"{news.Title}\n{news.Body}");
        // Those without a case who lost their tournament stay out of the field, but for the odd one that a good week lifts.
        var field = c.Bracketology();
        var lost = hope.Where(x => !x.Value && !field.AutoBids.ContainsKey(x.Key)).Select(x => x.Key).ToList();
        _out.WriteLine($"{lost.Count} of them lost their tournament");
        Assert.NotEmpty(lost);
        int inAnyway = lost.Count(field.In);
        _out.WriteLine($"{inAnyway} got in at large");
        Assert.True(inAnyway * 10 <= lost.Count);
        if (news.Title.Contains("left out")) Assert.Contains("NIT", news.Body);
    }

    [Fact]
    public void A_program_left_out_of_both_is_told_about_the_nit()
    {
        var rng = new Hardwood.Core.Rng(41);
        var c = CollegeWorld.Generate(new Hardwood.Core.Generation.PlayerGenerator(new Hardwood.Core.Rng(41 ^ 0x51), 2_000_000), rng, new DateOnly(2026, 10, 1));
        var sim = new GameSimulator();
        c.PlayThrough(new DateOnly(2027, 3, 2), sim, rng);
        var p = c.Bracketology();
        c.ManagedProgramId = p.Waiting[^1];
        c.CoachNews.Clear();
        c.PlayThrough(new DateOnly(2027, 3, 16), sim, rng);
        Assert.EndsWith("The NIT hasn't picked us either.", c.CoachNews.Single(n => n.Title.StartsWith("Selection Sunday")).Body);
    }

    // ---- H867

    [Theory]
    [InlineData(2, "If a scholarship opens up this summer, it's his.")]
    [InlineData(4, "He leaves with the seniors this summer.")]
    public void A_senior_isnt_promised_a_scholarship(int year, string last)
    {
        var (league, _) = RealWorldData.NewWorld(31);
        var t = league.Teams[0]; var p = t.Roster[0];
        var st = new StatLine { G = 20, Gs = 20, Pts = 240, Min = 20 * 30 };
        var story = PlayerStories.InSeason(p, t, st, new ClassYear(year, "", "", year == 4), null, true, false, 0, 0).Single(x => x.Key == "walkon");
        _out.WriteLine(story.Body);
        Assert.EndsWith(last, story.Body);
    }
}
