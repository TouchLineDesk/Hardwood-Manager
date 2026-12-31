using Avalonia.Controls;
using Avalonia.Headless;
using Hardwood.Core.World;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>W5 (run 246, `claude/world-stories-plan.md`): rivalries that grow. A season's meetings, close games and
/// big-stage meetings heat a rivalry; a season without meetings cools it; a real college rivalry has a floor; a star of
/// yours who now plays for a club you meet heats that one. Told once when it turns Heated; kept through a save. No random draw.</summary>
public class Run246RivalryHeatTests
{
    private readonly ITestOutputHelper _out;
    public Run246RivalryHeatTests(ITestOutputHelper output) => _out = output;

    private static readonly DateOnly Opening = new(2026, 10, 21);

    private static MyGame Reg(Team opp, int day, int us, int them) =>
        new(Opening.AddDays(day), opp, day % 2 == 0, "NABL", "Regular season", us, them, null) { Group = ScheduleFilter.Regular };
    private static MyGame Po(Team opp, int day, string round, int us, int them) =>
        new(Opening.AddDays(180 + day), opp, day % 2 == 0, "NABL", round, us, them, null) { Group = ScheduleFilter.Playoffs };

    [Fact]
    public void A_season_of_close_games_and_a_seven_game_series_makes_a_rivalry_heated_and_a_quiet_one_cools_it()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026);
        var us = league.Teams[0]; var a = league.Teams[1]; var b = league.Teams[2];
        var book = new RivalryBook();
        var games = new List<MyGame>
        {
            Reg(a, 1, 101, 99), Reg(a, 30, 88, 104), Reg(a, 60, 110, 108), Reg(a, 90, 98, 100), Reg(b, 5, 120, 90),
        };
        // They beat you 4-3 in the first round.
        int[][] series = { new[] { 100, 98 }, new[] { 90, 99 }, new[] { 97, 101 }, new[] { 110, 100 }, new[] { 88, 95 }, new[] { 104, 99 }, new[] { 93, 96 } };
        for (int i = 0; i < series.Length; i++) games.Add(Po(a, i * 2, "East First Round", series[i][0], series[i][1]));
        // An unplayed game means the season isn't over: nothing is counted.
        Assert.Empty(RivalryRules.FoldSeason(book, us.Id, games.Append(Reg(b, 200, 0, 0) with { Us = null, Them = null }).ToList(), false, _ => 0, t => t.FullName));
        Assert.Empty(book.Pairs);

        var risen = RivalryRules.FoldSeason(book, us.Id, games, false, _ => 0, t => t.FullName);
        var r = Assert.Single(risen);
        Assert.Equal(a.Id, r.OpponentId);
        // 4 meetings (4), 3 close (6), a series (25) that went seven (8) = 43.
        Assert.Equal(43, r.Heat, 3);
        Assert.Equal("Heated", r.Word);
        foreach (var m in r.Moments) _out.WriteLine(m.Line);
        Assert.Contains(r.Moments, m => m.Line == "2026-27: they knocked you out in the East First Round, 4-3");
        Assert.Contains(r.Moments, m => m.Text.StartsWith("the season series went level, 2-2, with 3 games decided by 3 or fewer"));
        Assert.Equal(0, book.Of(us.Id, b.Id)!.Level); // one blowout with b is cool
        // Counted once.
        Assert.Empty(RivalryRules.FoldSeason(book, us.Id, games, false, _ => 0, t => t.FullName));
        Assert.Equal(43, book.Of(us.Id, a.Id)!.Heat, 3);
        r.ToldLevel = r.Level;

        // A season without meeting them cools it to Simmering; a later rise is news again.
        var quiet = new List<MyGame> { new(new DateOnly(2027, 10, 20), b, true, "NABL", "Regular season", 100, 90, null) { Group = ScheduleFilter.Regular } };
        Assert.Empty(RivalryRules.FoldSeason(book, us.Id, quiet, false, _ => 0, t => t.FullName));
        Assert.Equal("Simmering", book.Of(us.Id, a.Id)!.Word);
        Assert.Equal(1, book.Of(us.Id, a.Id)!.ToldLevel);

        // Then you beat them in the Finals, 4-2.
        var finals = new List<MyGame>();
        int[] us6 = { 101, 97, 110, 99, 105, 112 }, them6 = { 95, 99, 100, 104, 100, 108 };
        for (int i = 0; i < 6; i++) finals.Add(new MyGame(new DateOnly(2029, 6, 1 + i * 2), a, i % 2 == 0, "NABL", "Finals", us6[i], them6[i], null) { Group = ScheduleFilter.Playoffs });
        var up = Assert.Single(RivalryRules.FoldSeason(book, us.Id, finals, false, _ => 0, t => t.FullName));
        Assert.Equal("2028-29: you beat them in the Finals, 4-2", up.Latest!.Line);
        Assert.True(up.Level >= 2);
    }

    [Fact]
    public void A_real_college_rivalry_never_goes_cold_and_its_floor_is_not_news()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026);
        var us = league.Teams[0]; var a = league.Teams[1];
        var book = new RivalryBook();
        var one = new List<MyGame> { new(Opening, a, true, "ACC", "Regular season", 70, 50, null) { Group = ScheduleFilter.Conference } };
        Assert.Empty(RivalryRules.FoldSeason(book, us.Id, one, true, _ => 35, t => t.FullName));
        Assert.Equal("Heated", book.Of(us.Id, a.Id)!.Word);
        for (int y = 1; y <= 5; y++)
        {
            var g = new List<MyGame> { new(Opening.AddYears(y), a, true, "ACC", "Regular season", 70, 50, null) { Group = ScheduleFilter.Conference } };
            Assert.Empty(RivalryRules.FoldSeason(book, us.Id, g, true, _ => 35, t => t.FullName));
        }
        Assert.InRange(book.Of(us.Id, a.Id)!.Heat, 35, 40);
        // March: the Sweet 16 heats it past the floor, and that's news.
        var march = new List<MyGame> { new(new DateOnly(2033, 3, 27), a, false, "March Madness", "Sweet 16", 61, 63, null) { Group = Hardwood.Core.College.CollegeWorld.Madness, Neutral = true } };
        var r = Assert.Single(RivalryRules.FoldSeason(book, us.Id, march, true, _ => 35, t => t.FullName));
        Assert.Equal("2032-33: they knocked you out in the Sweet 16 of March Madness, 63-61", r.Latest!.Line);
        Assert.Equal("Fierce", r.Word);
        Assert.Equal("the national championship game", RivalryRules.StageText(Hardwood.Core.College.CollegeWorld.Madness, "Championship", true));
        Assert.Equal("the SEC tournament", RivalryRules.StageText("SEC tournament", "Regular season", true));
        Assert.True(RivalryRules.IsBigStage(new MyGame(Opening, a, true, "x", "Regular season", 1, 0, null) { Group = "SEC tournament" }, true));
        Assert.False(RivalryRules.IsBigStage(new MyGame(Opening, a, true, "x", "Regular season", 1, 0, null) { Group = "Maui Invitational" }, true));
        Assert.False(RivalryRules.IsBigStage(new MyGame(Opening, a, true, "EuroLeague", "Round 12", 1, 0, null) { Group = "EuroLeague" }, false));
        Assert.True(RivalryRules.IsBigStage(new MyGame(Opening, a, true, "EuroLeague", "Final Four semi-finals", 1, 0, null) { Group = "EuroLeague" }, false));
        Assert.Equal("the EuroLeague quarter-finals", RivalryRules.StageText("EuroLeague", "Quarter-finals", false));   // H660 (run 498): a cup round names its cup
        // Review: a play-in isn't a final or an elimination; games you didn't coach don't count.
        Assert.False(RivalryRules.IsFinal("Play-In Final"));
        var pro = new RivalryBook();
        var pin = new List<MyGame>
        {
            new(Opening, a, true, "NABL", "Regular season", 99, 98, null) { Group = ScheduleFilter.Regular },
            new(new DateOnly(2027, 4, 15), a, true, "NABL", "East Play-In 7/8", 100, 104, null) { Group = ScheduleFilter.Playoffs },
        };
        RivalryRules.FoldSeason(pro, us.Id, pin, false, _ => 0, t => t.FullName);
        Assert.Equal("2026-27: they beat you in the East Play-In 7/8, 104-100", pro.Of(us.Id, a.Id)!.Latest!.Line);
        var later = new RivalryBook();
        RivalryRules.FoldSeason(later, us.Id, pin, false, _ => 0, t => t.FullName, g => g.Date > new DateOnly(2027, 1, 1));
        Assert.Equal(25, later.Of(us.Id, a.Id)!.Heat, 3); // only the play-in, coached after a January hire
    }

    [Fact]
    public void A_pro_season_heats_rivalries_once_a_star_who_left_heats_another_and_a_reload_keeps_the_book()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run246-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026);
            int club = probe.Teams.OrderBy(t => QuickSim.Strength(t)).ElementAt(28).Id;   // (run 565: was the 20th, which can go down now)
            var s = GameSession.NewGame(31, club, savePath: null);
            s.Job.Current!.TargetWins = 0;
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
            Assert.Equal(SessionPhase.Offseason, s.Phase);
            var book = s.RivalryBook;
            Assert.Single(book.Folded);
            var mine = book.OfClub(s.HumanTeam.Id).ToList();
            Assert.NotEmpty(mine);
            foreach (var r in mine.OrderByDescending(r => r.Heat).Take(6)) _out.WriteLine($"{r.OpponentName}: {r.Heat:F1} {r.Word} · {string.Join(" | ", r.Moments.Select(m => m.Line))}");
            // Division rivals are at least warm; nobody is over the top after one season.
            var division = s.League.Teams.Where(t => t != s.HumanTeam && t.Division == s.HumanTeam.Division).ToList();
            Assert.All(division, t => Assert.True(book.Of(s.HumanTeam.Id, t.Id)!.Heat >= 10));
            Assert.All(mine, r => Assert.InRange(r.Heat, 0, 100));
            Assert.Equal(RivalryRules.CoreSize, book.Core.Count);
            // Every heated rivalry was told, once.
            var heated = mine.Where(r => r.Level >= RivalryRules.ToldFrom).ToList();
            var told = s.Inbox.Where(m => m.Title.StartsWith("Rivalry with ") || m.Title.EndsWith("rivalries have heated up")).ToList();
            Assert.Equal(heated.Count > 0 ? 1 : 0, told.Count);
            Assert.All(heated, r => Assert.Contains(r.OpponentName, told[0].Body));

            // Pretend a division rival's best player was one of yours: the new season says he left for them.
            var rival = division.First();
            var star = rival.Roster.OrderByDescending(p => p.CurrentAbility).First();
            book.Core = new List<int> { star.Id };
            double before = book.Of(s.HumanTeam.Id, rival.Id)!.Heat;

            s.Save = new Hardwood.Core.Persistence.SaveFile(path);
            s.SaveNow();
            var back = GameSession.Load(path);
            Assert.Equal(book.Folded, back.RivalryBook.Folded);
            Assert.Equal(mine.Select(r => $"{r.OpponentId}:{r.Heat:F3}:{r.Moments.Count}").OrderBy(x => x),
                back.RivalryBook.OfClub(back.HumanTeam.Id).Select(r => $"{r.OpponentId}:{r.Heat:F3}:{r.Moments.Count}").OrderBy(x => x));
            guard = 0;
            while (back.Phase == SessionPhase.Offseason && guard++ < 20) back.AdvanceOffseason();
            Assert.Equal(SessionPhase.Preseason, back.Phase);
            var bk = back.RivalryBook;
            Assert.Single(bk.Folded); // the new season's start didn't count the old season again
            var rv = bk.Of(back.HumanTeam.Id, rival.Id)!;
            // Run 252: the rival may have gone down over the summer (it's then in the world, not the league, and the summer's
            // star-left heat is only for clubs still in your league).
            var rivalNow = back.FindTeam(rival.Id)!;
            _out.WriteLine($"star still there: {rivalNow.Roster.Any(p => p.Id == star.Id)} · {back.RivalryHeatLine(rivalNow)}");
            Assert.True(back.League.Teams.Contains(back.HumanTeam), "your club went down: pick another, or nothing below is checked");
            if (back.League.Teams.Contains(rivalNow) && rivalNow.Roster.Any(p => p.Id == star.Id))
            {
                Assert.Equal(before + RivalryRules.StarLeft, rv.Heat, 3);
                Assert.Equal($"summer {back.League.Season}: {star.Name}, one of your best players, plays for them now", rv.Latest!.Line);
                Assert.Contains("Rivalry heat: ", back.RivalryHeatLine(rivalNow));
            }
            Assert.Empty(bk.Core);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}

/// <summary>W5 (run 246): the Schedule's head-to-head card and Home's next game say how hot a rivalry is.</summary>
[Collection(SharedUiState.Name)]
public class Run246RivalryHeatPageTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_head_to_head_card_and_homes_next_game_show_the_heat()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var path = Path.Combine(Path.GetTempPath(), $"hw-run246-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var next = s.NextMyGame!;
            var opp = next.Opponent;
            var r = new RivalryHeat { ClubId = s.HumanTeam.Id, OpponentId = opp.Id, OpponentName = opp.FullName, Heat = 64, ToldLevel = 3 };
            r.Moments.Add(new RivalryMoment { When = "2025-26", Text = "they knocked you out in the East Semifinals, 4-3", Heat = 25 });
            s.RivalryBook.Pairs[RivalryBook.Key(s.HumanTeam.Id, opp.Id)] = r;

            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
            Settle();
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            Assert.Equal("Fierce rivalry: they knocked you out in the East Semifinals, 4-3 (2025-26)", home.GameTag);
            var tag = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.Name == "GameTag" && t.IsEffectivelyVisible);
            Assert.Equal(home.GameTag, tag.Text);

            vm.Navigate("Schedule & Results"); Settle();
            var page = Assert.IsType<ScheduleViewModel>(vm.CurrentPage);
            page.Selected = page.Games.First(g => g.OpponentTeam == opp); Settle();
            Assert.Equal("Rivalry heat: Fierce · 2025-26: they knocked you out in the East Semifinals, 4-3", page.RivalryLine);
            var line = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.Name == "RivalryLine" && t.IsEffectivelyVisible);
            Assert.True(line.Bounds.Width > 100);
            if (Environment.GetEnvironmentVariable("HW_SHOTS") is { Length: > 0 } dir) { Settle(); window.CaptureRenderedFrame()?.Save(Path.Combine(dir, "run246-schedule.png")); }
            // A cool rivalry says nothing.
            r.Heat = 5;
            page.Selected = page.Games.Last(g => g.OpponentTeam != opp); page.Selected = page.Games.First(g => g.OpponentTeam == opp); Settle();
            Assert.Equal("", page.RivalryLine);
        }
        finally
        {
            window?.Close();
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            try { File.Delete(path); } catch { }
        }
    }
}
