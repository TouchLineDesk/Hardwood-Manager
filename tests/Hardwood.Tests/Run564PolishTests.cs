using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Hardwood.Core.College;
using Hardwood.Core.Guide;
using Hardwood.Core.International;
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

/// <summary>Run 564, a bug-fix run: hunt 119's H908, H909, H912, H913, H914 and H916, hunt 118's H899, H900, H903 to H907, and H583.</summary>
[Collection(SharedUiState.Name)]
public class Run564PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run564PolishTests(ITestOutputHelper output) => _out = output;
    private static GameSession Nba(ulong seed, string abbr) =>
        GameSession.NewGame(seed, RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == abbr).Id, null);
    private static void Hurt(Player p, DateOnly today) => p.Injury = new Injury { Name = "Torn ACL", ReturnDate = today.AddDays(200) };

    // ---- H908

    [Fact]
    public void The_window_eve_is_read_with_a_day_left()
    {
        var s = Nba(31, "PHX");
        while (s.Today < new DateOnly(2027, 1, 30)) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        // One bid that ends tonight and one that runs to the window's last day.
        s.IncomingBids.Clear();
        var (gone, open) = (s.HumanTeam.Roster[0], s.HumanTeam.Roster[1]);
        int buyer = s.League.Teams.First(t => t != s.HumanTeam).Id;
        s.IncomingBids.Add(new IncomingBid { PlayerId = gone.Id, FromTeamId = buyer, Fee = 1_000_000, Expires = s.Today });
        s.IncomingBids.Add(new IncomingBid { PlayerId = open.Id, FromTeamId = buyer, Fee = 2_000_000, Expires = new DateOnly(2027, 1, 31) });
        s.AdvanceDay();
        Assert.Equal(new DateOnly(2027, 1, 31), s.Today);
        Assert.True(s.WindowOpen);
        var eve = Assert.Single(s.Inbox, m => m.Title == "The window closes on January 31");
        _out.WriteLine(eve.Body);
        Assert.Equal(new DateOnly(2027, 1, 30), eve.Date);
        Assert.Contains("closes on the night of January 31", eve.Body);
        Assert.Contains($"bid for {open.Name} is waiting", eve.Body);
        Assert.DoesNotContain($"bid for {gone.Name} is waiting", eve.Body);
        Assert.Contains(s.OpenBids, b => b.PlayerId == open.Id);
        // H899: the after-game read counts the bench as the box score does.
        int read = 0;
        foreach (var g in s.MyGames().Where(g => g.Result != null))
        {
            var us = g.Result!.Home.Team == s.HumanTeam ? g.Result.Home : g.Result.Away; var them = us == g.Result.Home ? g.Result.Away : g.Result.Home;
            foreach (var line in Assistant.Factors(us, them, us.Points > them.Points, live: false).Where(l => l.Contains("bench outscored")))
            {
                int a = PostgameDesk.BenchPoints(us), b = PostgameDesk.BenchPoints(them);
                Assert.Contains(line.StartsWith("The bench") ? $"{a}-{b}" : $"{b}-{a}", line); read++;
            }
        }
        Assert.True(read > 0);
        for (int i = 0; i < 3; i++) s.AdvanceDay();
        Assert.Single(s.Inbox, m => m.Title == "The window closes on January 31");
        Assert.DoesNotContain(s.Inbox, m => m.Title == "The January window has shut");
    }

    // ---- H909

    [Fact]
    public void Only_men_who_are_here_star_in_the_locker_room_and_never_the_same_two_for_ever()
    {
        var s = Nba(31, "PHX");
        var ten = s.HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).Take(10).ToList();
        for (int i = 0; i < ten.Count; i++) { ten[i].Hidden.Ego = 19 - i / 2; ten[i].Hidden.Professionalism = 5 + i / 3; }
        Hurt(ten[0], s.Today); Hurt(ten[3], s.Today);
        var pairs = new Dictionary<string, int>(); var late = new Dictionary<int, int>();
        for (int n = 0; n < 60; n++)
        {
            if (s.NewLocker() is not { } d) continue;
            Assert.DoesNotContain(ten[0].Id, d.PlayerIds); Assert.DoesNotContain(ten[3].Id, d.PlayerIds);
            d.TeamId = s.HumanTeam.Id; d.Created = s.Today; d.Id = 1000 + n; d.Chosen = 0;
            s.Media.Decisions.Add(d);
            if (d.Topic == "feud") { var k = string.Join("-", d.PlayerIds.OrderBy(i => i)); pairs[k] = pairs.GetValueOrDefault(k) + 1; }
            if (d.Topic == "late") late[d.PlayerIds[0]] = late.GetValueOrDefault(d.PlayerIds[0]) + 1;
        }
        _out.WriteLine($"pairs {string.Join(", ", pairs)}; late {string.Join(", ", late)}");
        Assert.True(pairs.Count >= 2 && late.Count >= 2);
        Assert.All(pairs.Values, v => Assert.InRange(v, 1, GameSession.SameMenTimes));
        Assert.All(late.Values, v => Assert.InRange(v, 1, GameSession.SameMenTimes));
        // Two years on, the old quarrels are forgotten.
        foreach (var d in s.Media.Decisions) d.Created = s.Today.AddDays(-GameSession.SameMenDays);
        Assert.Equal(0, s.LockerTimes("feud", ten[1], ten[2]));
    }

    // ---- H583

    [Fact]
    public void A_budget_cut_under_signed_wages_is_judged_against_them()
    {
        var s = Nba(31, "PHX");
        var t = s.HumanTeam; var ctx = s.ContextOf(t);
        t.Owner.Ambition = 5;
        long pay = ContractMarket.Payroll(t);
        Expectations Goal() => Board.NextExpectations(ctx, t, 2026, null, "nabl", 1, 0);
        bool Met(Expectations e) => Board.Meeting(Demand.StayUnderTax, ctx, t, s.MyStats, s.Today, 0, 0, null, e.WagesSigned);

        t.Money.WageBudget = pay + 1_000_000;
        var inside = Goal();
        Assert.Contains(Demand.StayUnderTax, inside.Demands);
        Assert.Null(inside.WagesSigned);
        Assert.Equal("Keep wages within the budget", Board.Describe(Demand.StayUnderTax, inside, t));
        Assert.True(Met(inside));
        Assert.DoesNotContain("WagesSigned", System.Text.Json.JsonSerializer.Serialize(inside));

        t.Money.WageBudget = (long)(pay * 0.8);
        var cut = Goal();
        Assert.InRange(cut.WagesSigned!.Value, pay, pay + 100_000);
        _out.WriteLine(Board.Describe(Demand.StayUnderTax, cut, t));
        Assert.StartsWith("Keep wages to the $", Board.Describe(Demand.StayUnderTax, cut, t));
        Assert.True(Met(cut));       // nothing added: kept
        t.Roster[0].Contract!.Salary += 5_000_000;
        Assert.False(Met(cut));      // a rise on top of it isn't
        // The owner puts the budget back over the wages: the plain words again. A summer's reading is taken again as the season opens.
        long was = t.Money.WageBudget; t.Money.WageBudget = pay * 2;
        Assert.Equal("Keep wages within the budget", Board.Describe(Demand.StayUnderTax, cut, t));
        Board.MarkWages(cut, ctx, t); Assert.Null(cut.WagesSigned);
        t.Money.WageBudget = was;
        // A save from before the field reads as it did.
        var old = System.Text.Json.JsonSerializer.Deserialize<Expectations>("{\"Season\":2026,\"Demands\":[0]}")!;
        Assert.Null(old.WagesSigned);
        Assert.False(Met(old));
    }

    // ---- H900

    [Fact]
    public void Level_on_games_is_not_zero_games_behind()
    {
        var s = GameSession.NewGame(31, RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim).Item2[UsaPyramid.Tier2].Clubs[0].Id, null);
        var c = s.World[UsaPyramid.Tier2];
        var div = UsaPyramid.Divisions(c.Key, c.Clubs).First(d => d.Teams.Contains(s.HumanTeam));
        var clubs = div.Teams.OrderBy(t => t == s.HumanTeam ? 1 : 0).Select((t, i) => new PromotionRace.Club(t, i == 0 || t == s.HumanTeam ? 25 : 12, i == 0 || t == s.HumanTeam ? 15 : 28, 10)).OrderByDescending(x => x.W).ToList();
        var race = new PromotionRace.State(c, "Revolution", clubs, clubs.First(x => x.Team == s.HumanTeam), true, UsaPyramid.Fate.Open);
        Assert.False(race.First); Assert.Equal(0, race.Back);
        var (title, body) = s.RaceStory(race, s.Today);
        _out.WriteLine($"{title}\n{body}");
        Assert.Contains("level with the top of the Revolution", title);
        Assert.Contains($"You're level with {clubs[0].Team.FullName}, behind on point difference.", body);
        Assert.DoesNotContain(" 0 games ", title + " " + body);
        // 24-14 against 25-15: level on games, but not on point difference.
        var share = race with { Order = clubs.Select((x, i) => i == 0 ? x with { W = 24, L = 14 } : x).ToList() };
        Assert.Equal("level with them on games", GameSession.BackOf(share, "them"));
    }

    // ---- H903, H916, H905, H904, H913, H912: the words and the colours

    [Fact]
    public void Small_words()
    {
        Assert.Equal("1 day", GameSession.DayCount(1)); Assert.Equal("2 days", GameSession.DayCount(2));
        Assert.Equal("your bid for Darius Acuff Jr. Now agree terms with Al Sr.", GameSession.OneStop("your bid for Darius Acuff Jr.. Now agree terms with Al Sr.."));
        Assert.Equal("Wait for Acuff Jr...", GameSession.OneStop("Wait for Acuff Jr..."));
        Assert.Equal("Squad", HomeViewModel.ButtonFor("Squad", "room-31-5-2027-1"));
        Assert.Equal("Talk to him", HomeViewModel.ButtonFor("Squad", "mood-31"));
        Assert.Equal("mixed", InboxRules.Tone("His mood lifts. Refuse the next bigger club that bids for him in the summer and he'll be furious"));
    }

    [Fact]
    public void Hometown_heroes_share_a_letter()
    {
        var t = RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim).Item2.College!.Programs.First(x => CollegeWorld.HomeState(x) == "VA");
        var men = Enumerable.Range(1, 4).Select(i => (new Player { Id = i, FirstName = "Al", LastName = $"Man{i}", BirthDate = new DateOnly(2007, 1, 1) },
            new StatLine { G = 12, Pts = 120, Gs = 11, Reb = 40, Ast = 20, Min = 300 })).ToList();
        var (title, body) = PlayerStories.Hometown(men, t);
        _out.WriteLine($"{title}\n{body}");
        Assert.Equal("The hometown heroes: 4 of your players", title);
        Assert.All(men, m => Assert.Contains(m.Item1.Name + ":", body));
        Assert.Equal("The hometown heroes: Al Man1 and Al Man2", PlayerStories.Hometown(men.Take(2).ToList(), t).Title);
    }

    [Fact]
    public void An_mvp_with_a_ring_does_not_ask_for_one_or_repeat_himself()
    {
        for (int i = 0; i < 40; i++)
        {
            var said = Enumerable.Range(2030, 4).Select(y => AwardsNight.Speech($"P {i}", "MVP", y, "Detroit", noRingLine: true)).ToList();
            Assert.Equal(4, said.Distinct().Count());
            Assert.DoesNotContain(said, l => l.Contains("comes with a ring"));
        }
        var s = Nba(31, "DET");
        var c = s.League.Careers.Values.First(x => x.Titles == 0);
        Assert.False(AwardsNight.HasRing(s.League, c.PlayerId));
        c.Titles = 1;
        Assert.True(AwardsNight.HasRing(s.League, c.PlayerId));
    }

    [Fact]
    public void Two_red_clubs_make_two_halves()
    {
        static Team T(string a, string b) => new() { Id = 1, City = "A", Name = "B", Abbreviation = "C", Division = "D", PrimaryColor = a, SecondaryColor = b };
        static Color F((IBrush Fill, IBrush Ink, IBrush Accent, IBrush Card) c) => ((ISolidColorBrush)c.Fill).Color;
        var red = T("#C8102E", "#1D42BA");
        Assert.Equal(Color.Parse("#C8102E"), F(GameNightViewModel.Colours(red)));
        Assert.Equal(Color.Parse("#1D42BA"), F(GameNightViewModel.Colours(red, T("#D00F2F", "#FFFFFF"))));   // his second colour
        Assert.Equal(Color.Parse("#E5E7EB"), F(GameNightViewModel.Colours(T("#C8102E", "#B01020"), T("#D00F2F", "#FFFFFF"))));   // that is red too
        Assert.Equal(Color.Parse("#C8102E"), F(GameNightViewModel.Colours(red, T("#0C2340", "#FFFFFF"))));   // told apart already
        // Every pair in every league: the two halves differ, and the ink reads.
        var (league, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        int close = 0, pairs = 0;
        foreach (var clubs in world.Competitions.Select(c => c.Clubs).Append(league.Teams))
            foreach (var h in clubs) foreach (var a in clubs.Where(a => a != h))
            {
                pairs++;
                var home = GameNightViewModel.Colours(h); var away = GameNightViewModel.Colours(a, h);
                if (GameNightViewModel.Alike(F(home), F(GameNightViewModel.Colours(a)))) close++;
                Assert.False(GameNightViewModel.Alike(F(home), F(away)), $"{h.FullName} v {a.FullName}");
                Assert.True(ThemeService.Contrast(F(away), ((ISolidColorBrush)away.Ink).Color) >= 2.5, $"{h.FullName} v {a.FullName}: {F(away)}");
            }
        _out.WriteLine($"{close} of {pairs} pairs shared a colour");
    }

    /// <summary>The final and the half between two red clubs: the away half is its second colour (pictures with HW_SCREENSHOT_DIR).</summary>
    [AvaloniaFact]
    public void The_boards_of_two_red_clubs_show_two_sides()
    {
        bool motion = GameNightBoard.Motion; GameNightBoard.Motion = false;
        try
        {
            var s = Nba(31, "HOU");
            Team home = s.HumanTeam, away = s.League.Teams.First(t => t.Abbreviation == "TOR");
            var r = new Hardwood.Core.Engine.GameSimulator().Simulate(home, away, Rules.Nba, 5);
            var numbers = new Dictionary<Player, int>();
            foreach (var (name, board) in new[] { ("final", GameNightViewModel.FinalBoard(s, r, home, numbers)), ("half", GameNightViewModel.HalftimeBoard(r)),
                ("tape", GameNightViewModel.Pregame(s, r, home, home.Roster.Take(5).ToList(), away.Roster.Take(5).ToList(), numbers)) })
            {
                Assert.NotEqual(((ISolidColorBrush)board.Home.Fill).Color, ((ISolidColorBrush)board.Away.Fill).Color);
                Assert.False(GameNightViewModel.Alike(((ISolidColorBrush)board.Home.Fill).Color, ((ISolidColorBrush)board.Away.Fill).Color));
                var w = new Avalonia.Controls.Window { Width = 1280, Height = 720, Content = new GameNightBoard { DataContext = board } };
                w.Show();
                for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); }
                Assert.Empty(LayoutCheck.Scan(w));
                if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir)
                {
                    Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Dispose();
                    using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run564-{name}.png"));
                }
                w.Close();
            }
        }
        finally { GameNightBoard.Motion = motion; }
    }

    // ---- H906, H907

    [AvaloniaFact]
    public void A_captain_left_out_is_named_once_and_the_tournament_is_on_now()
    {
        var (s, _) = Run327TournamentLiveTests.HeldAtTheOpener(null);
        var job = s.NationalJobState;
        var outsider = s.HumanTeam.Roster[0];
        job.Setup = new NationalSetup { Captains = { outsider.Id } };
        int guard = 0;
        while (job.Games.Count < 3 && s.InSummerTournament && guard++ < 20) s.AdvanceOffseason();
        Assert.True(job.Games.Count >= 2);
        var told = s.Inbox.Where(m => m.Body.Contains("a captain but isn't in the twelve")).ToList();
        foreach (var m in told) _out.WriteLine($"{m.Date}: {m.Body}");
        Assert.Contains(outsider.Name, Assert.Single(told).Body);

        var vm = new MainViewModel(); vm.AttachSession(s);
        var page = new InternationalViewModel(vm); page.Refresh();
        foreach (var r in page.Coming) _out.WriteLine($"{r}");
        Assert.Equal("On now", page.Coming[0].Tag);
        Assert.Single(page.Coming, r => r.Tag == "Next");
    }

    // ---- H916

    [AvaloniaFact]
    public void A_programs_schedule_gives_the_season_then_the_conference()
    {
        var c = RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim).Item2.College!;
        var s = GameSession.NewGame(9, c.Programs.First(p => p.FullName.StartsWith("William & Mary")).Id, null);
        while (s.Today < new DateOnly(2027, 1, 25)) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        var vm = new MainViewModel(); vm.AttachSession(s);
        var sched = new ScheduleViewModel(vm); sched.Refresh();
        _out.WriteLine(sched.Summary);
        var all = s.MyRecord;
        var conf = s.MyGames().Where(g => g.Played && ScheduleFilter.Matches(g, ScheduleFilter.Conference)).ToList();
        Assert.InRange(conf.Count, 3, all.Games - 5);
        Assert.StartsWith($"Season: {all.Wins}-{all.Losses} · {s.HumanLeagueName}: {conf.Count(g => g.Won)}-{conf.Count(g => !g.Won)} · home ", sched.Summary);
    }
}
