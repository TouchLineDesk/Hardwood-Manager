using System.Text.RegularExpressions;
using Avalonia.Headless;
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

/// <summary>
/// Run 534, broadcast package item (6), the season preview (notebook note <c>danny-broadcast-graphics-dec22</c>): every club's
/// projection from the league's own fixtures, who came and who left, and words that are true of the squads they're read from.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run534SeasonPreviewTests
{
    private readonly ITestOutputHelper _out;
    public Run534SeasonPreviewTests(ITestOutputHelper o) => _out = o;

    private static int IdOf(string abbreviation, ulong seed) => RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == abbreviation).Id;
    private static string Text(SeasonPreview.Club c) => $"{c.Rank} {c.Team.FullName} [{c.Last}{(c.Champions ? " champions" : "")}] {c.Mean:0.0} ({c.Low}-{c.High}) of {c.Games}, {c.Place}, playoffs {c.Playoffs:0.00}, mine {c.Mine} | {c.Line}"
        + $" | IN {string.Join("; ", c.Ins.Select(m => $"{m.Player.Name}, {m.Note}"))} | OUT {string.Join("; ", c.Outs.Select(m => $"{m.Player.Name}, {m.Note}"))} | + {c.Best} | - {c.Worst}";

    /// <summary>What holds of any board: the numbers add up, and each fact is read a second time.</summary>
    private static void Truthful(GameSession s, SeasonPreview x)
    {
        var games = PowerRankings.BookOf(s)!.Games().Where(g => g.Stage == CompetitionSeason.RegularSeason).ToList();
        Assert.Equal(games.Count, x.Clubs.Sum(c => c.Mean), 3);   // every game has one winner
        Assert.Equal(x.Clubs.OrderByDescending(c => c.Mean).ThenBy(c => c.Team.Id).Select(c => c.Team), x.Clubs.Select(c => c.Team));
        var strong = x.Clubs.OrderByDescending(c => QuickSim.Strength(c.Team)).ThenBy(c => c.Team.Id).Select(c => c.Team).ToList();
        foreach (var c in x.Clubs)
        {
            Assert.Equal(games.Count(g => g.Involves(c.Team)), c.Games);
            Assert.True(c.Low <= c.Mean && c.Mean <= c.High && c.Low < c.High);
            Assert.EndsWith(".", c.Line);
            Assert.DoesNotContain("..", c.Line + c.Best + c.Worst);
            foreach (var m in c.Ins) Assert.Contains(m.Player, c.Team.Roster);
            foreach (var m in c.Outs)
            {
                Assert.DoesNotContain(m.Player, c.Team.Roster);
                if (m.Note is "retired" or "out of the league")   // H769 (run 540): a young man without a club hasn't retired
                {
                    Assert.Contains(s.League.Retired, p => p.Id == m.Player.Id);
                    Assert.Equal(m.Player.Age(s.Today) >= 33, m.Note == "retired");
                }
                else if (m.Note == "still a free agent") Assert.Contains(m.Player, s.League.FreeAgents);
                else { Assert.StartsWith("to ", m.Note); Assert.Contains(m.Player, s.FindTeam(m.Player.TeamId!.Value)!.Roster); }
            }
            if (Regex.Match(c.Line, @"the (?:(\d+)\w+-)?(strongest|weakest) rotation", RegexOptions.IgnoreCase) is { Success: true } r)
            {
                int n = r.Groups[1].Success ? int.Parse(r.Groups[1].Value) : 1;
                Assert.Equal(c.Team, r.Groups[2].Value == "strongest" ? strong[n - 1] : strong[^n]);
            }
            var eight = c.Team.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(8).ToList();
            int room = eight.Where(p => p.Age(s.Today) <= 24).Select(p => p.PotentialAbility - p.CurrentAbility).DefaultIfEmpty(0).Max();   // H771 (run 540)
            if (Regex.Match(c.Best, @"\. (.+) \(\d+\) has the most room to grow") is { Success: true } g) Assert.Equal(room, eight.Where(p => p.Name == g.Groups[1].Value).Max(p => p.PotentialAbility - p.CurrentAbility));
            else Assert.True(room < SeasonPreview.Room);
            if (Regex.Match(c.Line, @"(\d+) of last season's (\d+) men") is { Success: true } b)
            {
                var then = s.ClosingSquads!.Clubs.Single(k => k.TeamId == c.Team.Id).Players;
                Assert.Equal((then.Count(id => c.Team.Roster.Any(p => p.Id == id)), then.Count), (int.Parse(b.Groups[1].Value), int.Parse(b.Groups[2].Value)));
            }
            Assert.DoesNotContain(c.Ins, m => m.Note == "free agent");
            if (Regex.Match(c.Worst, @"Without (.+) all season, they project to (\d+)\.") is { Success: true } w)
            {
                Assert.Equal(c.Team.Roster.Where(p => !p.IsHurt(s.Today)).Max(p => p.CurrentAbility), c.Team.Roster.Single(p => p.Name == w.Groups[1].Value).CurrentAbility);
                Assert.True(int.Parse(w.Groups[2].Value) < c.Wins);
            }
        }
        // Two clubs in three or so are above or below the middle, and the range is a range, not the whole table.
        Assert.True(x.Clubs[0].Mean - x.Clubs[^1].Mean > x.Clubs[0].Games * 0.2);
        Assert.InRange(x.Clubs.Average(c => (double)(c.High - c.Low) / c.Games), 0.12, 0.32);
        if (x.Clubs[0].Playoffs != null) { double places = x.Clubs.Sum(c => c.Playoffs!.Value); Assert.Equal(x.Clubs.Count == 32 ? 16 : Math.Round(places), places, 6); }
    }

    [Fact]
    public void A_first_season_reads_the_real_year_before_and_the_next_one_reads_the_summer()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run534a-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(534, IdOf("MIA", 534), path);
            var x = SeasonPreview.Build(s)!;
            foreach (var c in x.Clubs) _out.WriteLine(Text(c));
            Truthful(s, x);
            Assert.Equal(32, x.Clubs.Count);
            // The real 2025-26: the Knicks' title, the clubs the men played for, nothing for the two expansion clubs.
            Assert.Equal("New York Knicks", x.Clubs.Single(c => c.Champions).Team.FullName);
            Assert.Contains(x.Clubs.Single(c => c.Mine).Ins, m => m.Player.Name == "Giannis Antetokounmpo" && m.Note == "from the Milwaukee Bucks");
            Assert.Contains(x.Clubs.Single(c => c.Team.Abbreviation == "MIL").Outs, m => m.Player.Name == "Giannis Antetokounmpo" && m.Note == "to the Miami Heat");
            Assert.All(x.Clubs.Where(c => c.Team.Abbreviation is "SEA" or "LVA"), c => { Assert.False(c.Moves); Assert.Equal("", c.Last); Assert.Equal(3, c.Core.Count); });
            Assert.Equal(x.Clubs.Select(Text), SeasonPreview.Build(GameSession.Load(path))!.Clubs.Select(Text));

            // Up until a week after the first game, whatever the first results.
            int guard = 0;
            while (SeasonPreview.Drawn(s) && guard++ < 60) s.AdvanceDay();
            Assert.Equal(x.Opens.AddDays(SeasonPreview.DaysUp), s.Today);
            Assert.Null(SeasonPreview.Build(s));

            while (s.Phase != SessionPhase.Offseason && guard++ < 500) s.AdvanceDay();
            var kept = s.ClosingSquads!;
            Assert.Equal(2026, kept.Season);
            var last = s.League.History.Last();
            Assert.Equal(last.ChampionTeamId, kept.Clubs.Single(c => c.Champion && c.League == LeagueBook.NablKey).TeamId);
            foreach (var (id, w, l) in last.Records) Assert.Equal((w, l), kept.Clubs.Where(c => c.TeamId == id).Select(c => (c.W, c.L)).Single());
            _out.WriteLine($"{kept.Clubs.Count} clubs kept, {Hardwood.Core.Persistence.SaveFile.ToJson(kept).Length / 1000} kB");
            // It survives a reload in mid-summer.
            s = GameSession.Load(path);
            Assert.Equal(Hardwood.Core.Persistence.SaveFile.ToJson(kept), Hardwood.Core.Persistence.SaveFile.ToJson(s.ClosingSquads));

            while (s.Phase == SessionPhase.Offseason && guard++ < 900) s.AdvanceOffseason();
            Assert.Equal(SessionPhase.Preseason, s.Phase);
            x = SeasonPreview.Build(s)!;
            foreach (var c in x.Clubs) _out.WriteLine(Text(c));
            Truthful(s, x);
            Assert.All(x.Clubs, c => Assert.True(c.Moves));
            foreach (var c in x.Clubs)
            {
                var then = kept.Clubs.Single(k => k.TeamId == c.Team.Id);
                Assert.Equal(c.Team.Roster.Select(p => p.Id).Except(then.Players).Order(), c.Ins.Select(m => m.Player.Id).Order());
                Assert.StartsWith($"{then.W}-{then.L}", c.Last);
                if (then.League != LeagueBook.NablKey) { Assert.Contains("Promoted from the G League", c.Line); Assert.Contains("G League", c.Last); }
                foreach (var m in c.Ins.Where(m => m.Note.StartsWith("from "))) Assert.Contains(kept.Clubs, k => k.Players.Contains(m.Player.Id) && $"from {s.FindTeam(k.TeamId)!.TheFullName}" == m.Note);
            }
            Assert.Contains(x.Clubs, c => c.Outs.Any(m => m.Note == "retired"));
            s.SaveNow();
            Assert.Equal(x.Clubs.Select(Text), SeasonPreview.Build(GameSession.Load(path))!.Clubs.Select(Text));
            // The kept squads leave the save once every league's board is down, and the board reads the same until then.
            var later = GameSession.Load(path);
            while (later.Today < later.OpeningNight.AddDays(31)) later.AdvanceDay();
            later.SaveNow();
            Assert.Null(GameSession.Load(path).ClosingSquads);
            // A career saved before v0.520.0: no squads kept, so the board shows the core and the rising men instead.
            s.ClosingSquads = null;
            var old = SeasonPreview.Build(s)!;
            Assert.All(old.Clubs, c => { Assert.False(c.Moves); Assert.Empty(c.Ins); Assert.Equal("", c.Last); Assert.NotEmpty(c.Core); });
            Assert.Equal(x.Clubs.Select(c => c.Mean), old.Clubs.Select(c => c.Mean));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_second_season_in_the_g_league_knows_who_went_up_and_down()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run534b-{Guid.NewGuid():N}.hwsave");
        try
        {
            var club = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim).Item2.Competitions.First(c => c.Key == UsaPyramid.Tier2).Clubs.First();
            var s = GameSession.NewGame(31, club.Id, path);
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 600) s.AdvanceDay();
            while (s.Phase == SessionPhase.Offseason && guard++ < 900) s.AdvanceOffseason();
            if (SeasonPreview.Build(s) is not { } x) { Assert.False(s.Employed && !s.InCollege); return; }
            foreach (var c in x.Clubs) _out.WriteLine(Text(c));
            Truthful(s, x);
            int here = GameSession.LevelOf(x.LeagueKey), up = 0, down = 0;
            foreach (var c in x.Clubs)
            {
                var then = s.ClosingSquads!.Clubs.Single(k => k.TeamId == c.Team.Id);
                int was = GameSession.LevelOf(then.League);
                Assert.Equal(was > here, c.Line.Contains("Promoted from the "));
                Assert.Equal(was < here, c.Line.Contains("Relegated from the "));
                if (was > here) up++; if (was < here) down++;
            }
            _out.WriteLine($"{x.LeagueKey}: {up} up, {down} down");
            Assert.True(up + down > 0);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Reading_the_board_moves_no_result()
    {
        var a = GameSession.NewGame(77, IdOf("DET", 77), null); var b = GameSession.NewGame(77, IdOf("DET", 77), null);
        for (int i = 0; i < 25; i++)
        {
            SeasonPreview.Build(a);
            a.AdvanceDay(); b.AdvanceDay();
        }
        string Scores(GameSession s) => string.Join(",", s.Results.OrderBy(r => r.Key).Select(r => $"{r.Key}:{r.Value.Home.Points}-{r.Value.Away.Points}"));
        Assert.NotEmpty(a.Results);
        Assert.Equal(Scores(b), Scores(a));
    }

    [Fact]
    public void An_injured_man_counts_from_the_day_he_is_back()
    {
        var s = GameSession.NewGame(9, IdOf("DEN", 9), null);
        double before = SeasonPreview.Build(s)!.Clubs.Single(c => c.Mine).Mean;
        var star = s.HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).First();
        double Out(DateOnly until) { star.Injury = new Injury { Name = "Knee", Occurred = s.Today, ReturnDate = until }; return SeasonPreview.Build(s)!.Clubs.Single(c => c.Mine).Mean; }
        double month = Out(new DateOnly(2026, 11, 20)), year = Out(new DateOnly(2027, 7, 1));
        _out.WriteLine($"{star.Name}: {before:0.0} fit, {month:0.0} out a month, {year:0.0} out all season");
        Assert.True(before > month && month > year);
        Assert.Contains($"{star.Name} is out for the season", SeasonPreview.Build(s)!.Clubs.Single(c => c.Mine).Line);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_board_is_a_standings_tab_until_the_season_is_a_week_old_and_fits()
    {
        var files = new List<string>();
        string Save() { var p = Path.Combine(Path.GetTempPath(), $"hw-run534-{Guid.NewGuid():N}.hwsave"); files.Add(p); return p; }
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = SeasonPreviewView.Motion;
        SeasonPreviewView.Motion = false;
        var problems = new List<string>();
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var sink = new BugFinder.BindingSink();
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            Avalonia.Logging.Logger.Sink = sink;
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            if (dir != null) Directory.CreateDirectory(dir);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            void Look(string name, Action? each = null)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    Settle();
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {w} {scale} | {p}");
                    if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run534-{name}-{w}-{scale * 100:0}.png")); }
                    each?.Invoke();
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
            }
            SeasonPreviewViewModel Open()
            {
                vm.AfterTick(); vm.Navigate("Home"); vm.Navigate(MainViewModel.SeasonPreviewPage);
                Settle();
                return Assert.IsType<SeasonPreviewViewModel>(vm.CurrentPage);
            }

            var s = GameSession.NewGame(2026, IdOf("OKC", 2026), Save());
            vm.AttachSession(s);
            var page = Open();
            var x = SeasonPreview.Build(s)!;
            Assert.True(page.HasBoard);
            Assert.Contains(LeagueTabs.Preview, LeagueTabs.For(vm, LeagueTabs.Table).Select(t => t.Label));
            // Yours first; every club in turn, on every size, with its own words.
            Assert.True(page.Mine);
            Assert.False(page.CanGoMine);
            Assert.Equal("OKLAHOMA CITY THUNDER", page.Team);
            Look("yours");
            int mine = page.At;
            for (int i = 0; i < 32; i++)
            {
                var c = x.Clubs[page.At];
                Assert.Equal((c.Team.FullName.ToUpperInvariant(), c.Wins.ToString(), c.Line, c.Best, c.Worst), (page.Team, page.Wins, page.Line, page.Best, page.Worst));
                Assert.InRange(page.BarAt.Left, 0, SeasonPreviewViewModel.Track);
                Assert.InRange(page.BarAt.Left + page.BarWidth, page.BarAt.Left + 20, SeasonPreviewViewModel.Track);
                Assert.InRange(page.DotAt.Left, page.BarAt.Left, page.BarAt.Left + page.BarWidth - 18);
                if (i is 3 or 17 or 25) Look($"club-{i}");
                else foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{c.Team.FullName} | {p}");
                page.NextCommand.Execute(null);
                Settle();
            }
            Assert.Equal(mine, page.At);
            UiScale.Set(1.3); window.Width = 1280; window.Height = 800; Settle();
            for (int i = 0; i < 32; i++) { page.PreviousCommand.Execute(null); Settle(); foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{page.Team} 130% | {p}"); }
            UiScale.Set(1.0); window.Width = 1480; window.Height = 900; Settle();
            page.Rows[31].Go.Execute(null);
            Assert.Equal((31, true), (page.At, page.CanGoMine));
            page.ShowMineCommand.Execute(null);
            Assert.Equal(mine, page.At);

            // The entrance: owed until the page is on screen, again for another club, not for a refresh.
            vm.Navigate("Home"); Settle();
            page.NextCommand.Execute(null);
            Assert.True(page.EntranceDue);
            SeasonPreviewView.Motion = true;
            int at = page.At;
            page = Open();
            Assert.False(page.EntranceDue);
            int stamp = page.Stamp;
            page.Refresh();
            Assert.Equal((at, stamp), (page.At, page.Stamp));
            SeasonPreviewView.Motion = false;
            Settle();

            // A name opens his card, the club's name its page; the columnists' picks open the board.
            page.Left[0].Open.Execute(null); Settle();
            Assert.NotNull(vm.PlayerCard);
            vm.ClosePlayerCard(); Settle();
            int guard = 0;
            while (!s.Inbox.Any(m => m.Title.StartsWith(SeasonPreview.PicksTitle)) && guard++ < 10) s.AdvanceDay();
            var msg = s.Inbox.First(m => m.Title.StartsWith(SeasonPreview.PicksTitle));
            Assert.Equal(MainViewModel.SeasonPreviewPage, InboxRules.Link(s, msg).page);
            while (SeasonPreview.Drawn(s) && guard++ < 60) s.AdvanceDay();
            Assert.NotEqual(MainViewModel.SeasonPreviewPage, InboxRules.Link(s, msg).page);
            page = Open();
            Assert.False(page.HasBoard);
            Assert.Contains("a week after", page.None);
            Assert.DoesNotContain(LeagueTabs.Preview, LeagueTabs.For(vm, LeagueTabs.Table).Select(t => t.Label));
            Look("closed");

            // Abroad and in the lower tiers: your own league, with the core and the rising men in a first season.
            foreach (var key in new[] { "esp", UsaPyramid.Tier2, "aus" })
            {
                var world = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim).Item2;
                var away = GameSession.NewGame(31, world.Competitions.First(c => c.Key == key).Clubs.First().Id, Save());
                vm.AttachSession(away);
                page = Open();
                Assert.True(page.HasBoard);
                var board = SeasonPreview.Build(away)!;
                Truthful(away, board);
                Assert.Equal(1, board.Clubs.Count(c => c.Mine));
                Assert.DoesNotContain("NBA ·", page.Kicker);
                Assert.Equal("THE CORE", page.LeftHead);
                _out.WriteLine($"{key} {page.Kicker}\n" + string.Join("\n", board.Clubs.Select(Text)));
                Look($"away-{key}");
            }
            // Out of work: the NBA's, nobody's club marked. College: its own polls.
            var free = GameSession.NewGame(31, IdOf("CHI", 31), Save(), outOfWork: true);
            vm.AttachSession(free);
            page = Open();
            Assert.True(page.HasBoard && !page.Mine && !page.CanGoMine);
            Assert.DoesNotContain(SeasonPreview.Build(free)!.Clubs, c => c.Mine);
            var college = GameSession.NewGame(31, RealWorldData.NewWorld(31).Item2.College!.Programs.First().Id, Save());
            Assert.Null(SeasonPreview.Build(college));
            Assert.False(SeasonPreview.Drawn(college));
        }
        finally
        {
            UiScale.Set(1.0);
            SeasonPreviewView.Motion = oldMotion;
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            foreach (var f in files) File.Delete(f);
        }
        foreach (var p in problems.Distinct()) _out.WriteLine(p);
        Assert.Empty(problems);
        Assert.Empty(sink.Errors);
    }
}
