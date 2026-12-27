using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 560, a bug-fix run: hunt 117's H888, H889, H687, H276, H751 (the words), H765, H891, H892, H893, H895, H896, the rest of H878,
/// and what became of the last quarrel (H837).</summary>
[Collection(SharedUiState.Name)]
public class Run560PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run560PolishTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly (double W, double H, double Scale)[] Sizes = { (1480, 900, 1), (1280, 800, 1), (1280, 800, 1.3) };

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run560-{name}.png"));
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

    private static GameSession College(ulong seed, string name, string? path = null)
    {
        var (_, world) = RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(seed, world.College!.Programs.First(p => p.FullName.StartsWith(name)).Id, path);
    }
    private static List<GuideTask> Tasks(GameSession s) => Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).ToList();

    // ---- H889

    [Fact]
    public void Winning_fills_a_college_gym()
    {
        var s = College(117, "Murray State");
        var c = s.World.College!;
        CollegeGame Ordinary(Team t) => c.GamesOf(t.Id).First(g => g.HomeId == t.Id && !g.IsNeutral() && !g.Played && !c.IsBigNight(g));
        var day1 = c.Programs.Where(t => c.GamesOf(t.Id).Any(g => g.HomeId == t.Id && !g.IsNeutral() && !g.Played && !c.IsBigNight(g))).Select(t => (t, At: c.CrowdAt(Ordinary(t)))).ToList();
        foreach (var w in day1.GroupBy(x => CollegeWorld.CrowdWord(x.At.Fill))) _out.WriteLine($"{w.Key}: {w.Count()}");
        var full = day1.Where(x => x.At.Fill >= 0.95).Select(x => x.t.FullName).ToList();
        _out.WriteLine(string.Join(", ", full));
        Assert.InRange(full.Count, 5, 16);
        Assert.Contains(full, n => n.StartsWith("Duke")); Assert.Contains(full, n => n.StartsWith("Kansas J"));

        // Murray State's own winter, its record set by hand: 14-2 draws more than November, 2-14 less, and the past stays as it was.
        var me = s.HumanTeam;
        var mine = c.GamesOf(me.Id).Where(g => CollegeWorld.IsRegularSeason(g)).ToList();
        void Play(int upTo, Func<int, bool> won)
        {
            for (int i = 0; i < upTo; i++) { bool home = mine[i].HomeId == me.Id, w = won(i); mine[i].HomePts = home == w ? 80 : 70; mine[i].AwayPts = home == w ? 70 : 80; }
        }
        var next = mine.Skip(16).First(g => g.HomeId == me.Id && !g.IsNeutral() && !c.IsBigNight(g));
        var first = mine.First(g => g.HomeId == me.Id && !g.IsNeutral() && !c.IsBigNight(g));
        var before = c.CrowdAt(first);
        Play(16, i => i is not (3 or 9));
        var good = c.CrowdAt(next);
        Assert.Equal(before, c.CrowdAt(first));
        // The week it changes, the results message says so, once.
        List<string> Told(Func<int, bool> won, int upTo)
        {
            Play(upTo, won);
            var today = typeof(GameSession).GetProperty(nameof(GameSession.Today))!; var now = s.Today; var said = new List<string>();
            for (var monday = new DateOnly(2026, 11, 9); monday <= mine[upTo - 1].Date.AddDays(7); monday = monday.AddDays(7)) { today.SetValue(s, monday); if (s.CollegeStands(7) is { Length: > 0 } l) said.Add($"{monday:MMM d}: {l}"); }
            today.SetValue(s, now);
            return said;
        }
        s.Job.HiredOn = new DateOnly(2026, 10, 1);
        var lines = Told(i => i is not (3 or 9), 16);
        lines.ForEach(_out.WriteLine);
        Assert.Contains(lines, l => l.Contains("(a big crowd), up from"));
        Assert.True(lines.Count <= 2);
        var slow = Told(i => i % 3 != 1, 26);   // a 17-9 winter climbs slowly, and is still told
        slow.ForEach(l => _out.WriteLine("slow " + l));
        Assert.Contains("(a fair crowd), up from", Assert.Single(slow));
        foreach (var g in mine) g.HomePts = g.AwayPts = null;
        Play(16, i => i is 3 or 9);
        var bad = c.CrowdAt(next);
        _out.WriteLine($"November {before}, 14-2 {good}, 2-14 {bad}");
        Assert.True(good.Fill >= before.Fill + 0.15 && bad.Fill < before.Fill);
        Assert.True(CollegeWorld.VisitCrowdLift(good.Fill) > CollegeWorld.VisitCrowdLift(before.Fill));
        // The picture is the same crowd.
        Assert.Equal(bad.Fill, ArenaDress.For(me, next, c.Program(next.AwayId), c).Crowd);
    }

    // ---- H888, H889's line, H892, H893, H895, H765: a whole passive year

    [AvaloniaFact]
    public void A_year_at_middle_tennessee_says_one_thing_about_each_recruit()
    {
        var s = College(77, "Middle Tennessee");
        var me = s.HumanTeam; var c = s.World.College!;
        while (s.Today < new DateOnly(2027, 4, 14)) s.AdvanceDay();
        foreach (var m in s.Inbox.Where(m => m.Title.Contains("flips to you") || m.Body.Contains("chose") && m.Title.StartsWith("Recruiting") || m.Body.Contains("In the stands"))) _out.WriteLine($"{m.Date:MMM d} {m.Title}\n{m.Body}\n");
        var flips = s.Inbox.Where(m => m.Title.EndsWith(" flips to you")).ToList();
        foreach (var f in flips)
        {
            string name = f.Title[..^" flips to you".Length];
            Assert.DoesNotContain(s.Inbox, m => m.Date >= f.Date && m.Body.Contains($"{name} (No.") && m.Body.Contains("whom you were recruiting"));
        }
        // H895: the round, not "Regular season".
        var t = c.GamesOf(me.Id).Where(g => g.Stage == "Conference tournament").ToList();
        Assert.All(t, g => Assert.Matches("^(Final|Semifinal|Quarterfinal|Round \\d)$", c.EventRound(g)));
        _out.WriteLine(string.Join(", ", t.Select(g => $"{g.Event}: {c.EventRound(g)}")));
        foreach (var ev in c.Season.Games.Where(g => g.Stage == "Conference tournament").GroupBy(g => g.Event))   // the full fields of four and eight too
        {
            Assert.Equal("Final", c.EventRound(ev.MaxBy(g => g.Round)!));
            Assert.Equal(2, ev.Count(g => c.EventRound(g) == "Semifinal"));
        }

        var knockout = s.MyGames().Last(g => g.Group != ScheduleFilter.Regular && g.Competition.EndsWith("tournament") && g.Result != null);
        WithWindow(s, (w, vm) =>
        {
            var box = new BoxScoreViewModel(vm, knockout.Result!);
            _out.WriteLine(box.StageLine);
            Assert.DoesNotContain("Regular season", box.StageLine);
            Assert.EndsWith(c.EventRound(t[^1]), box.StageLine);
        });

        // H765: into the autumn, the inbox runs newest first, whatever was told late; and a reload keeps the order.
        for (int i = 0; i < 300 && s.Today < new DateOnly(2027, 11, 5); i++) { if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay(); }
        Assert.True(s.Today >= new DateOnly(2027, 11, 5) && s.HumanTeam == me);
        foreach (var m in s.Inbox.Take(14)) _out.WriteLine($"{m.Date:MMM d yyyy} {m.Title}");
        Assert.Contains(s.Inbox, m => m.Title.StartsWith("World Cup 2027"));
        Assert.Equal(s.Inbox.Select(m => m.Date).OrderByDescending(d => d), s.Inbox.Select(m => m.Date));
        // H892: whoever leads the team can play in its opener.
        var opener = c.FirstGameDay!.Value;
        Assert.NotEmpty(s.MyCaptains);
        Assert.All(s.MyCaptains, p => Assert.False(p.IsIneligible(opener)));
    }

    [Fact]
    public void A_flip_to_you_takes_back_the_line_that_he_was_lost()
    {
        var s = College(77, "Middle Tennessee");
        Assert.True(s.TrailOpen);
        var news = s.World.College!.CoachNews;
        const string who = "4-star PG Craig Dixon (No. 73, Oak Hill, Virginia)", other = "3-star C Craig Dixon-Lee (No. 90, Oak Hill, Virginia)";
        news.Add(("Craig Dixon picks High Point Panthers", $"{who}, whom you were recruiting with a scholarship offer, has committed to High Point Panthers."));
        news.Add(("Craig Dixon-Lee picks Drake Bulldogs", $"{other}, whom you were recruiting with a scholarship offer, has committed to Drake Bulldogs."));
        s.PostCoachNews();
        Assert.Equal(2, s.WeekRecruiting.Count);
        news.Add(("Craig Dixon flips to you", $"{who} has backed out of his commitment to High Point Panthers and committed to you."));
        s.PostCoachNews();
        Assert.StartsWith("3-star C Craig Dixon-Lee", Assert.Single(s.WeekRecruiting));
        Assert.Equal("Craig Dixon flips to you", s.Inbox[0].Title);
    }

    [Fact]
    public void A_player_who_cannot_play_is_not_chosen_captain()
    {
        var s = College(77, "Middle Tennessee");
        var day = new DateOnly(2026, 11, 3);
        var first = Captaincy.Suggest(s.HumanTeam, 2026, day);
        first[0].IneligibleUntil = new DateOnly(2026, 12, 1);
        var now = Captaincy.Suggest(s.HumanTeam, 2026, day);
        Assert.DoesNotContain(first[0], now);
        Assert.Equal(first[1], now[0]);
        first[0].IneligibleUntil = day;   // back for the opener
        Assert.Equal(first, Captaincy.Suggest(s.HumanTeam, 2026, day));
    }

    // ---- H893, H751, H896: the critic's Maine, into the promotion playoff and the summer after it

    [AvaloniaFact]
    public void The_board_waits_for_the_promotion_playoff_and_the_summer_says_what_it_leaves()
    {
        ulong seed = 31;
        var first = GameSession.NewGame(seed, 1, null);
        var s = GameSession.NewGame(seed, first.World[Hardwood.Core.World.UsaPyramid.Tier2].Clubs.OrderByDescending(t => Hardwood.Core.World.QuickSim.Strength(t)).ThenBy(t => t.Id).First().Id, null);
        // (Run 561: made too good for its division, so the playoff doesn't hang on one seed's luck.)
        foreach (var p in s.HumanTeam.Roster) foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = Math.Min(20, p.Attributes[a] + 3);
        for (int i = 0; i < 330 && s.MyPromotionTie == null && s.Phase != SessionPhase.Offseason; i++)
        {
            if (i == 100) { s.Job.Confidence = 30; Assert.Contains(Tasks(s), t => t.Title == "The board is losing patience"); }
            s.AdvanceDay();
        }
        Assert.NotNull(s.MyPromotionTie);
        s.Job.Confidence = 30;
        Assert.DoesNotContain(Tasks(s), t => t.Title == "The board is losing patience");
        // Win it, with money in the bank.
        foreach (var p in s.MyPromotionTie!.Opponent.Roster) foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = 1;
        for (int i = 0; i < 20 && s.PromotedTo() == null; i++) s.AdvanceDay();
        s.Job.Confidence = 30;
        Assert.DoesNotContain(Tasks(s), t => t.Title == "The board is losing patience");   // won: the goal is met, the review is to come
        s.Job.Confidence = 80;
        s.HumanTeam.Money.Balance = 150_000_000;
        for (int i = 0; i < 120 && s.Phase != SessionPhase.Offseason; i++) s.AdvanceDay();
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        var letter = s.Inbox.First(m => m.Category == "Board" && m.Title.StartsWith("The summer's books") || m.Title.StartsWith("Facilities: the summer"));
        _out.WriteLine($"{letter.Title}\n{letter.Body}");
        Assert.Contains("You go up to the NBA with $", letter.Body);
        s.HumanTeam.Money.Balance = 0;
        WithWindow(s, (w, vm) => { vm.Navigate("Board"); Settle(w); Assert.Equal("$0", Assert.IsType<BoardViewModel>(vm.CurrentPage).FacilityChips.First(x => x.Label == "Owner will fund").Value); });
    }

    // ---- H687

    [Fact]
    public void A_locker_room_in_pieces_needs_you()
    {
        var s = College(31, "Wofford");
        while (s.Today < new DateOnly(2026, 11, 25)) s.AdvanceDay();   // past Home's first-week steps
        foreach (var p in s.HumanTeam.Roster) p.Morale = 70;
        s.HumanTeam.Chemistry = 60;
        Assert.DoesNotContain(Tasks(s), t => t.Key.StartsWith("room-"));
        s.HumanTeam.Chemistry = 36;
        foreach (var p in s.HumanTeam.Roster.OrderBy(p => p.Id).Take(7)) p.Morale = 30;
        var card = Assert.Single(Tasks(s), t => t.Key.StartsWith("room-"));
        _out.WriteLine($"{card.Title}\n{card.Detail}");
        Assert.True(card.NeedsYou);
        Assert.Equal("Squad", card.Page);
        Assert.Equal("The locker room is falling apart: chemistry 36", card.Title);
        Assert.Contains(" and 5 more are unhappy", card.Detail);
        // One card about the mood, not two; two days a month, then the unhappy men's own card; never "nothing urgent".
        var progress = new GuideProgress();
        var today = s.Today;
        for (int d = 0; d < 3; d++)
        {
            var advice = Assistant.Advise(s, "Home", GuideLevel.Experienced, progress);
            Assert.Equal(d < 2, advice.Tasks.Any(t => t.Key.StartsWith("room-")));
            Assert.Equal(d == 2, advice.Tasks.Any(t => t.Key.StartsWith("morale-")));
            Assert.DoesNotContain("Nothing urgent", advice.Headline);
            progress.NoteLastDay.Clear();   // the next day, without moving the season
        }
        var mood = s.HumanTeam.Roster.ToDictionary(p => p.Id, p => p.Morale);
        foreach (var p in s.HumanTeam.Roster) p.Morale = 70;
        Assert.DoesNotContain("unhappy", Assert.Single(Tasks(s), t => t.Key.StartsWith("room-")).Detail);
        Assert.Equal("Nothing holds the game, but the locker room needs work.", Assistant.Advise(s, "Home", GuideLevel.StrategyOnly, Quiet(s)).Headline);
        foreach (var p in s.HumanTeam.Roster) p.Morale = mood[p.Id];
        s.HumanTeam.Chemistry = 55;
        Assert.Equal("7 players are unhappy", Assert.Single(Tasks(s), t => t.Key.StartsWith("room-")).Title);
    }

    /// <summary>A coach who has dismissed every card there is today.</summary>
    private static GuideProgress Quiet(GameSession s)
    {
        var g = new GuideProgress { SeasonsPlayed = 1 };
        foreach (var t in Assistant.Tasks(s, GuideStage.Strategy, g).Where(t => t.Priority < 30)) g.Dismissed.Add(t.Key);
        return g;
    }

    // ---- H276, H878

    [AvaloniaFact]
    public void Best_fits_starts_with_the_men_who_would_say_yes()
    {
        var s = College(31, "Wofford");
        while (s.Today < new DateOnly(2026, 12, 7)) s.AdvanceDay();
        var c = s.World.College!; var me = s.HumanTeam;
        int year = c.RecruitingClass(s.Today);
        var board = c.BoardFor(year); var ranks = c.PrestigeRanks();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var (rows, willing) = c.BestFits(me, year, board, 60);
        _out.WriteLine($"{rows.Count} rows, {willing} willing, {clock.ElapsedMilliseconds} ms");
        Assert.InRange(willing, 1, rows.Count - 1);
        bool No((Player p, Recruit r) x) => c.Standing(me, x.p, x.r, board, ranks).Place != 1;   // the board's chip
        Assert.All(rows.Take(willing), x => Assert.False(No(x)));
        Assert.All(rows.Skip(willing), x => Assert.True(No(x)));
        WithWindow(s, (w, vm) =>
        {
            foreach (var (width, height, scale) in Sizes)
            {
                w.ApplyScale(scale); w.Width = width; w.Height = height;
                vm.Navigate("Home"); Settle(w); vm.Navigate("Recruiting"); Settle(w);
                var rp = Assert.IsType<RecruitingViewModel>(vm.CurrentPage);
                rp.Filters.First(f => f.Label == "Best fits").Go.Execute(null); Settle(w);
                Assert.Contains(CollegeWorld.BestFitsLine(willing, rows.Count), OnScreen(w));
                Shot(w, $"fits-{width}-{scale * 100:0}");
                Assert.Empty(LayoutCheck.Scan(w));
                vm.Navigate("College"); Settle(w);
                var col = Assert.IsType<CollegeViewModel>(vm.CurrentPage);
                var tabs = w.GetVisualDescendants().OfType<TabControl>().First(t => t.Items.OfType<TabItem>().Any(i => Equals(i.Header, "Conferences")));
                tabs.SelectedItem = tabs.Items.OfType<TabItem>().First(i => Equals(i.Header, "Conferences")); Settle(w);
                Shot(w, $"conferences-{width}-{scale * 100:0}");
                var grid = w.GetVisualDescendants().OfType<DataGrid>().First(g => g.IsEffectivelyVisible);
                double wide = grid.Columns.Sum(x => x.ActualWidth);
                _out.WriteLine($"{width}/{scale}: columns {wide:0} in {grid.Bounds.Width:0}");
                Assert.True(wide <= grid.Bounds.Width + 1, $"{width}/{scale}: {wide:0} of {grid.Bounds.Width:0}");
                Assert.Empty(LayoutCheck.Scan(w));
            }
        });
    }

    // ---- H891, H837

    [Fact]
    public void The_same_two_men_are_told_what_became_of_their_last_quarrel()
    {
        var s = College(31, "Wofford");
        var (a, b) = (s.HumanTeam.Roster[0], s.HumanTeam.Roster[1]);
        Assert.Equal("", s.LastClash(a, b));
        var d = new PendingDecision { Id = 1, Kind = "locker", Topic = "feud", TeamId = s.HumanTeam.Id, Created = s.Today, PlayerIds = { a.Id, b.Id } };
        s.Media.Decisions.Add(d);
        Assert.Equal("", s.LastClash(a, b));   // still open
        string month = s.Today.ToString("MMMM", System.Globalization.CultureInfo.InvariantCulture);
        d.Chosen = 0;
        Assert.Equal($" It isn't their first: in {month} you sat them down together, and it held until now.", s.LastClash(b, a));
        d.Chosen = 1; d.Auto = true;
        Assert.Equal($" It isn't their first: in {month} your assistant backed {a.LastName}, and the other man hasn't forgotten.", s.LastClash(b, a));
        Assert.Equal("", s.LastClash(a, s.HumanTeam.Roster[2]));
    }
}
