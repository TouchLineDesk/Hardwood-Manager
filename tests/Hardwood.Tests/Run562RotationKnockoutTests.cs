using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;
using OneGame = Hardwood.Core.Season.GameSession.OneGameAtTip;

namespace Hardwood.Tests;

/// <summary>Run 562, a bug-fix run on critic #44 and hunt 118: K102, K82 (one-game knockouts), K103, K104, H818, H869, the narrow Bubble banner.</summary>
[Collection(SharedUiState.Name)]
public class Run562RotationKnockoutTests
{
    private readonly ITestOutputHelper _out;
    public Run562RotationKnockoutTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly (double W, double H, double Scale)[] Sizes = { (1480, 900, 1), (1280, 800, 1), (1280, 800, 1.3) };

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run562-{name}.png"));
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

    /// <summary>A EuroLeague club: Panathinaikos, the critic's.</summary>
    private static GameSession Panathinaikos(string? path = null)
    {
        var probe = GameSession.NewGame(31, 1, null);
        var club = probe.World[Competitions.Elite].Season.Participants.Select(probe.World.TeamById).OfType<Team>().First(t => t.FullName.Contains("Panathinaikos"));
        return GameSession.NewGame(31, club.Id, path);
    }

    // ---- K102

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Opening_the_rotation_page_changes_no_game(bool abroad)
    {
        var dir = Directory.CreateTempSubdirectory("hw562").FullName;
        try
        {
            List<string> Games(bool look, string name)
            {
                string path = Path.Combine(dir, name + ".hwsave");
                var s = abroad ? Panathinaikos(path) : GameSession.NewGame(31, 1, path);
                WithWindow(s, (win, vm) =>   // both open a page: opening the game itself saves, and a save restarts the streams
                {
                    vm.Navigate("Standings");
                    if (!look) return;
                    foreach (var view in new[] { "Cards", "Full table" })
                    {
                        vm.Navigate("Rotation");
                        Assert.IsType<RotationViewModel>(vm.CurrentPage).View = view;
                        Settle(win);
                        Assert.Null(s.HumanTeam.DepthChart);
                        vm.Navigate("Home");
                    }
                });
                Assert.Null(s.HumanTeam.DepthChart);
                for (int i = 0; i < 60 && s.MyGames().Count(g => g.Played) < 3; i++) s.AdvanceDay();
                return s.MyGames().Where(g => g.Played).Select(g => $"{g.Date} {g.Opponent.Abbreviation} {g.Us}-{g.Them}").ToList();
            }
            var plain = Games(false, "plain"); var looked = Games(true, "looked");
            _out.WriteLine(string.Join("\n", plain));
            Assert.True(plain.Count >= 3);
            Assert.Equal(plain, looked);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [AvaloniaFact]
    public void The_page_says_whose_rotation_it_is_and_switches()
    {
        var s = Panathinaikos();
        foreach (var (w, h, scale) in Sizes)
            WithWindow(s, (win, vm) =>
            {
                s.HumanTeam.DepthChart = null;
                vm.Navigate("Rotation"); Settle(win);
                var rot = Assert.IsType<RotationViewModel>(vm.CurrentPage);
                var view = win.GetVisualDescendants().OfType<RotationView>().First();
                Assert.True(rot.Automatic);
                Assert.Equal("Set it myself", rot.ModeButton);
                Assert.False(view.FindControl<Button>("SuggestButton")!.IsEffectivelyVisible);
                // A 40-minute league: out of 200, and nobody can play more than the game.
                Assert.Equal(200, rot.GameTotal);
                Assert.Equal(200, rot.FitTotal);
                Assert.Equal(30, rot.Rows.Max(r => r.Minutes));
                Assert.Equal(40, rot.Rows[0].Most);
                Shot(win, $"rotation-auto-{w:0}-{scale:0.0}");
                rot.SwitchMode(); Settle(win);
                var chart = s.HumanTeam.DepthChart;
                Assert.NotNull(chart);
                Assert.Equal(240, chart!.MinutesTargets.Values.Sum(), 3);   // stored on the 48-minute scale, as ever
                Assert.Equal("Back to automatic", rot.ModeButton);
                Assert.True(view.FindControl<Button>("SuggestButton")!.IsEffectivelyVisible);
                Shot(win, $"rotation-mine-{w:0}-{scale:0.0}");
                rot.SwitchMode();
                Assert.Null(s.HumanTeam.DepthChart);
                // A five that isn't five men doesn't take it off automatic.
                rot.Starters[0].Selected = rot.Starters[1].Selected; Settle(win);
                Assert.Null(s.HumanTeam.DepthChart);
                rot.Refresh();
                // The first change makes it yours, too.
                rot.Rows[0].LessCommand.Execute(null); Settle(win);
                Assert.NotNull(s.HumanTeam.DepthChart);
                Assert.True(rot.Yours);
                Assert.Equal(28 * 1.2, s.HumanTeam.DepthChart!.MinutesTargets[rot.Rows[0].Player.Id], 3);
            }, scale, w, h);
        var nba = GameSession.NewGame(31, 1, null);
        Assert.Equal(1, RotationViewModel.ScaleFor(nba, nba.HumanTeam));
    }

    // ---- K82: one game

    /// <summary>Puts a one-game knockout of yours on today's calendar.</summary>
    private static (GameSession S, Team Them) OneGameToday(string round, int roundIndex)
    {
        var s = Panathinaikos();
        for (int i = 0; i < 60 && s.MyGames().Count(g => g.Played) < 2; i++) s.AdvanceDay();
        var euro = s.World[Competitions.Elite];
        var them = euro.Season.Participants.Select(s.World.TeamById).OfType<Team>().First(t => t.FullName.Contains("Olympiacos"));
        int us = s.HumanTeam.Id;
        foreach (var c in s.World.Playing) c.Season.Fixtures.RemoveAll(f => !f.Played && Math.Abs(f.Date.DayNumber - s.Today.DayNumber) <= 1 && (f.HomeId == us || f.AwayId == us || f.HomeId == them.Id || f.AwayId == them.Id));
        euro.Season.Series.Add(new SeriesState { Id = 900, RoundIndex = roundIndex, Round = round, BestOf = 1, HighId = them.Id, LowId = us });
        euro.Season.Fixtures.Add(new Fixture { Index = 99000, Date = s.Today, HomeId = them.Id, AwayId = us, Stage = round, SeriesId = 900 });
        return (s, them);
    }

    [AvaloniaTheory]
    [InlineData(GameWorld.PlayInLow, -1, "play-in, one game: the winner plays on for 8th place; the loser is out of the ")]
    [InlineData("Final Four semi-finals", 1, "Final Four semi-final, one game: the winner goes to the final; the loser is out of the ")]
    [InlineData("Final", 2, "final, one game: the winner takes the title.")]
    public void A_one_game_knockout_sounds_like_one(string round, int index, string tip)
    {
        var (s, them) = OneGameToday(round, index);
        string name = s.World[Competitions.Elite].Profile.Name;
        WithWindow(s, (win, vm) =>
        {
            var (game, played) = s.BeginLiveDay();
            var home = game!.Result.Home.Team;
            Assert.Equal(them, home);
            var one = s.OneGameTonight(home, s.HumanTeam)!;
            Assert.Equal(name, one.Event);
            var live = new LiveGameViewModel(vm, game, played);
            for (int i = 0; i < 1200 && !live.Complete; i++) live.StepOne();
            Assert.True(live.Complete);
            var said = live.SaidForTest.Select(l => l.Text).ToList();
            var about = said.Where(t => t.Contains(tip) || t.StartsWith("One half left") || t.StartsWith("Five minutes to play") || t.Contains(one.LosersAre) || t.Contains(one.WinnersGo)).Distinct().ToList();
            _out.WriteLine(string.Join("\n", about) + $"\n{live.Commentary}");
            Assert.Contains(said, t => t.Contains(tip));
            Assert.Contains(said, t => t.StartsWith("One half left in this"));
            Assert.True(about.Count >= 3);

            // The desk and the final board.
            var r = game.Result;
            bool won = r.Winner.Team == s.HumanTeam;
            var post = s.StudioPostgame(r, played);
            var means = post.Beats.First(b => b.Kicker == "WHAT IT MEANS");
            _out.WriteLine($"{means.Title}: {means.Line?.Text} | {string.Join(" / ", means.Rows.Select(x => $"{x.Away} {x.Label} {x.Home}"))}");
            Assert.Equal($"The {name} now", means.Title);
            Assert.Contains(means.Rows, x => x.Label == "Tonight");
            Assert.StartsWith(GameSession.OneGameOutcome(one, s.HumanTeam.FullName, won), means.Line!.Text);
            var board = GameNightViewModel.FinalBoard(s, r, s.HumanTeam, new Dictionary<Player, int>());
            var note = Assert.Single(board.Notes, n => n.Kicker == "WHAT IT MEANS");
            _out.WriteLine($"{note.Head} | {note.Sub}");
            Assert.EndsWith(GameSession.OneGameWord(one, won).ToLowerInvariant(), note.Head);
        });
    }

    /// <summary>Every round and cup, as the session itself words it.</summary>
    [Fact]
    public void Each_competition_words_its_own_rounds()
    {
        var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        OneGame Make(string method, params object?[] args) => (OneGame)typeof(GameSession).GetMethod(method, flags)!.Invoke(null, args)!;
        string Tip(OneGame g) => GameSession.OneGameTipLine(g);
        Assert.Equal("EuroLeague play-in, one game: the winner takes 7th place and a place in the playoffs; the loser gets one more game, for 8th place.", Tip(Make("PlayIn", "EuroLeague", 1, 7, 8, "place", " of the EuroLeague")));
        Assert.Equal("EuroLeague play-in, one game: the winner takes 8th place, the last in the playoffs; the loser is out of the EuroLeague.", Tip(Make("PlayIn", "EuroLeague", 3, 7, 8, "place", " of the EuroLeague")));
        Assert.Equal("NBA play-in, one game: the winner takes the 7th seed and a place in the playoffs; the loser gets one more game, for the 8th seed.", Tip(Make("PlayIn", "NBA", 1, 7, 8, "seed", "")));
        Assert.Equal("NBA Cup quarter-final, one game: the winner goes to the semi-final; the loser is out of the NBA Cup.", Tip(Make("CupGame", "NBA Cup", "quarter-final", "semi-final")));
        Assert.Equal("The National Cup final, one game: the winner lifts the cup.", Tip(Make("CupGame", "National Cup", "final", null)));
        Assert.Equal("EuroCup eighth-final, one game: the winner goes to the quarter-finals; the loser is out of the EuroCup.", Tip(Make("Through", "EuroCup", "eighth-final", "quarter-final", " of the EuroCup", true)));
    }

    [Fact]
    public void The_words_fit_every_round()
    {
        var two = new OneGame("EuroLeague", "play-in", "takes 7th place and a place in the playoffs", "take 7th place and a place in the playoffs", "7th place and the playoffs", "gets one more game, for 8th place", "get one more game, for 8th place", LoserStays: true);
        Assert.Equal("Five minutes to play, and Olympiacos are five minutes from 7th place and the playoffs. Panathinaikos need a run, or it comes down to one more game.", GameSession.OneGameLateLine(two, "Olympiacos", "Panathinaikos", 70, 66));
        Assert.Equal("One more game", GameSession.OneGameWord(two, false));
        Assert.Null(GameSession.OneGameLateLine(two, "A", "B", 80, 60));
        Assert.StartsWith("Five minutes to play, level at 70", GameSession.OneGameLateLine(two, "A", "B", 70, 70));
        var cup = new OneGame("NBA Cup", "final", "lifts the cup", "lift the cup", "the cup", "goes home with nothing", "go home with nothing", Title: true, IsCup: true);
        Assert.Equal(("One game for the cup, and it goes to Boston; Denver go home with nothing", "win the NBA Cup"), GameSession.OneGameResultLine(cup, "Boston", "Denver", true));
        Assert.Equal("The NBA Cup final, one game: the winner lifts the cup.", GameSession.OneGameTipLine(cup));
    }

    // ---- K103

    private static void Score(GameSession s, Func<int, bool> won)
    {
        int us = s.HumanTeam.Id, i = 0;
        foreach (var f in s.HumanLeague!.Season.Fixtures.Where(f => f.Played && f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == us || f.AwayId == us)).OrderBy(f => f.Date))
        {
            bool w = won(i++);
            (f.HomePts, f.AwayPts) = w == (f.HomeId == us) ? (90, 80) : (80, 90);
        }
    }

    [AvaloniaFact]
    public void An_unbeaten_run_in_the_league_is_news_and_so_is_its_end()
    {
        var s = Panathinaikos();
        int us = s.HumanTeam.Id;
        int League() => s.HumanLeague!.Season.Fixtures.Count(f => f.Played && (f.HomeId == us || f.AwayId == us));
        for (int i = 0; i < 160 && !(League() >= 9 && s.HumanLeague!.Season.Fixtures.Any(f => f.Played && f.Date >= s.Today.AddDays(-2) && (f.HomeId == us || f.AwayId == us))); i++)
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            s.AdvanceDay();
        }
        int n = League();
        Assert.True(n >= 9);
        Score(s, _ => true);
        var on = s.MyLeagueRun()!;
        Assert.True(on.Unbeaten); Assert.Equal(n, on.Wins); Assert.Null(on.EndedBy);
        _out.WriteLine($"{s.LeagueRunNews()}\n{s.ContinentalNews()}");
        Assert.Equal($"Still unbeaten: {n}-0 in the {s.HumanLeagueName}.", s.LeagueRunNews()!.Value.Text);
        var euro = s.MyContinental()!;
        Assert.StartsWith($"{euro.Name}: {euro.Wins}-{euro.Losses}, ", s.ContinentalNews());
        foreach (var (w, h, scale) in Sizes)
            WithWindow(s, (win, vm) =>
            {
                vm.Navigate("Home"); Settle(win);
                var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
                Assert.Contains(home.Headlines, x => x.Tag == "RUN" && x.Text.StartsWith("Still unbeaten"));
                Assert.Contains(home.Headlines, x => x.Text == s.ContinentalNews());
                Assert.True(home.Headlines.Count <= 7);
                Shot(win, $"home-run-{w:0}-{scale:0.0}");
                home.Headlines.First(x => x.Tag == "RUN").OpenLink.Execute(null); Settle(win);
                Assert.IsNotType<HomeViewModel>(vm.CurrentPage);
            }, scale, w, h);

        // The last one lost: the end is told.
        Score(s, i => i < n - 1);
        var over = s.MyLeagueRun()!;
        Assert.Equal(n - 1, over.Wins); Assert.NotNull(over.EndedBy);
        _out.WriteLine($"{s.LeagueRunNews()}");
        Assert.StartsWith($"The run is over at {n - 1}: lost 90-80 to ", s.LeagueRunNews()!.Value.Text);
        // A side that wins and loses has no such row.
        Score(s, i => i % 2 == 0);
        Assert.Null(s.LeagueRunNews());

        // The weekly title carries the EuroLeague record too.
        for (int i = 0; i < 10 && s.Today.DayOfWeek != DayOfWeek.Tuesday; i++) s.AdvanceDay();
        var week = s.Inbox.First(m => GameSession.IsResultsTitle(m.Title));
        _out.WriteLine(week.Title);
        Assert.Contains($" in the {euro.Name})", week.Title);
        Assert.Contains($" in the {s.HumanLeagueName}, ", week.Title);
        WithWindow(s, (win, vm) =>
        {
            vm.Navigate("Inbox"); Settle(win);
            var tile = Assert.IsType<InboxViewModel>(vm.CurrentPage).Items.First(x => x.Week != null).Week!;
            Assert.Equal($"{s.MyRecord.Wins}-{s.MyRecord.Losses}", tile.SeasonRecord);
        });
    }

    // ---- K104

    [Fact]
    public void Abroad_a_bigger_clubs_bid_says_what_he_wants_and_a_refusal_is_heard()
    {
        var s = Panathinaikos();
        while (s.Today < new DateOnly(2027, 1, 6))
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            s.AdvanceDay();
        }
        // The best young man is worth an NBA club's while. (Bids come by chance: ask until one is from a bigger club.)
        var star = s.HumanTeam.Roster.Where(p => p.Contract is { Years: >= 1 }).OrderBy(p => p.Age(s.Today)).ThenBy(p => p.Id).First();
        foreach (var a in Enum.GetValues<Attr>()) star.Attributes[a] = Math.Min(20, star.Attributes[a] + 4);
        var bidFor = typeof(GameSession).GetMethod("MaybeBidForYourPlayer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        IncomingBid? bid = null;
        for (int i = 0; i < 400 && bid == null; i++)
        {
            bidFor.Invoke(s, null);
            bid = s.IncomingBids.FirstOrDefault(b => b.WageThere > 0 && b.WantsToGo);
            if (bid == null) s.IncomingBids.Clear();
        }
        Assert.NotNull(bid);
        var man = s.HumanTeam.Roster.First(p => p.Id == bid!.PlayerId);
        var msg = s.Inbox.First(m => m.Title == $"Bid for {man.Name}");
        _out.WriteLine(msg.Body);
        Assert.Contains($"They'd pay him about {Budgets.Money(bid!.WageThere)} a year", msg.Body);
        Assert.Contains("He wants to go. Turn it down and he'll want a word with you.", msg.Body);
        Assert.Contains($"we're {Hardwood.Core.Presentation.GameCalls.Ordinal(s.MyRank)} in the {s.HumanLeagueName}", msg.Body);
        s.RejectBid(bid);
        var talk = Assert.Single(s.OpenDecisions, d => d.Topic == GameSession.DeniedTopic);
        _out.WriteLine(talk.Text);
        Assert.Equal(man.Id, talk.PlayerIds[0]);
        Assert.DoesNotContain(talk.Options, o => o.Hint.Contains("go up"));   // no promotion in Greece
    }

    // ---- words and widths

    [Fact]
    public void Stars_and_words_that_disagree_say_why()
    {
        Assert.Equal("Throw it inside. The stars are for your players: it suits them, but it's bad against DET.", PlanRows.Line("Throw it inside. More.", -1, "DET", 1));
        Assert.Equal("Throw it inside. Bad against DET.", PlanRows.Line("Throw it inside. More.", -1, "DET", 0.5));
        Assert.Equal("Throw it inside. Few stars: it doesn't suit your players. But it's good against DET.", PlanRows.Line("Throw it inside. More.", 1, "DET", 0.3));
        Assert.Equal("Throw it inside.", PlanRows.Line("Throw it inside. More.", -1, null, 1));
    }

    [AvaloniaFact]
    public void Delighted_stays_in_one_piece()
    {
        var s = GameSession.NewGame(31, 1, null);
        var p = s.HumanTeam.Roster[0]; p.Morale = 95;
        foreach (var (w, h, scale) in Sizes)
            WithWindow(s, (win, vm) =>
            {
                vm.ShowPlayer(p); Settle(win);
                var word = win.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible && t.Text == "Delighted" && t.FontSize == 18);
                Assert.True(word.TextLayout.TextLines.Count == 1, $"{w}/{scale}: {word.Bounds.Width}");
var box = (Control)word.GetVisualAncestors().OfType<Viewbox>().First();
                var tile = (Control)box.GetVisualParent()!;
                Assert.True(box.Bounds.Width <= tile.Bounds.Width + 0.5, $"{w}/{scale}: {box.Bounds.Width} in {tile.Bounds.Width}");
                Assert.True(box.Bounds.Height > 13, $"{w}/{scale}: too small to read");
                Shot(win, $"player-{w:0}-{scale:0.0}");
            }, scale, w, h);
    }
}
