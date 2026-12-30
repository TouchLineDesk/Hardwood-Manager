using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 529, broadcast package item (6), the milestone chase (notebook note <c>danny-broadcast-graphics-dec22</c>): the career round
/// numbers in reach this season, from the totals and the schedule the game keeps.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run529MilestoneChaseTests
{
    private readonly ITestOutputHelper _out;
    public Run529MilestoneChaseTests(ITestOutputHelper o) => _out = o;

    private static string Line(MilestoneChase.Chase x) => $"{x.Name} ({x.Team.Abbreviation}) {x.Total} → {x.Label}, {x.Need} to go at {x.PerGame:0.00}: {x.Games} games, {(x.NextSeason ? "next season" : x.On?.ToString("MMM d"))} {x.Against?.Abbreviation} out:{x.OutUntil} | {x.Place}";

    /// <summary>Puts a player <paramref name="need"/> points short of a mark.</summary>
    private static Player Short(GameSession s, Player p, int at, int need)
    {
        if (!s.League.Careers.TryGetValue(p.Id, out var c)) s.League.Careers[p.Id] = c = new CareerTotals { PlayerId = p.Id, Seasons = 8, Games = 600 };
        c.Points = at - need - (s.Stats.GetValueOrDefault(p.Id)?.Points ?? 0);
        c.Games = 610; c.Rebounds = 100; c.Assists = 100;
        s.League.Records.Milestones.RemoveAll(m => m.PlayerId == p.Id);
        return p;
    }

    private static Player Star(GameSession s) => s.HumanTeam.Roster.Where(p => !p.IsHurt(s.Today)).OrderByDescending(p => p.CurrentAbility).First();

    [Fact]
    public void The_sums()
    {
        Assert.Equal(3, MilestoneChase.GamesTo(41, 20));
        Assert.Equal(2, MilestoneChase.GamesTo(40, 20));
        Assert.Null(MilestoneChase.GamesTo(40, 0));
        Assert.Equal(20, MilestoneChase.Rate(100, 5, 9000, 900));
        Assert.Equal(10.0, MilestoneChase.Rate(40, 1, 8970, 900), 1);   // one big night isn't his rate
        Assert.Equal(0, MilestoneChase.Rate(0, 0, 0, 0));
        Assert.Equal(5_000, MilestoneChase.Behind(new[] { 5_000, 10_000 }, 9_988));
        Assert.Equal(0, MilestoneChase.Behind(new[] { 5_000, 10_000 }, 4_000));
    }

    [Fact]
    public void The_chase_reads_the_careers_and_ends_on_the_night_it_lands()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run529a-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(529, 1, path);
            var star = Short(s, Star(s), 10_000, 12);
            foreach (var p in s.HumanTeam.Roster.Where(p => p != star)) if (s.League.Careers.TryGetValue(p.Id, out var c) && c.Games is > 700 and < 760) c.Games = 600;
            var x = s.MilestoneChase();
            _out.WriteLine(Line(x.Lead!)); foreach (var o in x.Others) _out.WriteLine("  " + Line(o));
            Assert.Equal(star, x.Lead!.Player);
            Assert.Equal((12, 10_000, 5_000), (x.Lead.Need, x.Lead.At, x.Lead.From));
            Assert.Equal(1, x.Lead.Games);
            Assert.Equal(s.NextMyGame!.Date, x.Lead.On);
            Assert.Equal(s.NextMyGame.Opponent, x.Lead.Against);
            Assert.Null(x.Passed);
            Assert.True(x.Others.Count <= MilestoneChase.Listed);
            Assert.All(x.Others, o => Assert.True(o.Need > 0 && (o.You || CareerWatch.Big(o.Stat, o.At))));
            // The count beside it, counted again.
            int have = s.League.Teams.SelectMany(t => t.Roster).Count(p => p != star && s.League.Careers.TryGetValue(p.Id, out var c) && c.Points + (s.Stats.GetValueOrDefault(p.Id)?.Points ?? 0) >= 10_000);
            Assert.StartsWith($"{have} others in the NBA today have 10,000", x.Lead.Place);
            // Hurt: counted from his return.
            star.Injury = new Injury { Name = "Ankle", ReturnDate = s.NextMyGame.Date.AddDays(1) };
            var hurt = s.MilestoneChase(); var his = hurt.Others.Prepend(hurt.Lead!).First(o => o.Player == star);
            Assert.True(his.On > s.NextMyGame.Date);
            star.Injury = null;
            // Reading changes nothing.
            Assert.Equal(Line(x.Lead), Line(s.MilestoneChase().Lead!));

            int guard = 0;
            while (!s.League.Records.Milestones.Any(m => m.PlayerId == star.Id && m.Threshold == 10_000) && guard++ < 40) s.AdvanceDay();
            var done = s.MilestoneChase().Passed!;
            _out.WriteLine($"{done.Name} {done.Label} {done.On} {done.Against?.FullName} home:{done.AtHome} | {done.Line} | {done.Place}");
            Assert.Equal((star, 10_000), (done.Player, done.At));
            Assert.NotNull(done.Against);
            Assert.Contains(" point", done.Line);
            s.SaveNow();
            var again = GameSession.Load(path).MilestoneChase();
            Assert.Equal((done.Name, done.At, done.On, done.Line, done.Place), (again.Passed!.Name, again.Passed.At, again.Passed.On, again.Passed.Line, again.Passed.Place));
            Assert.Equal(Line(s.MilestoneChase().Lead!), Line(again.Lead!));
            Assert.DoesNotContain(s.MilestoneChase().Others.Prepend(s.MilestoneChase().Lead!), o => o.Player == star && o.At == 10_000);
            var until = s.Today.AddDays(MilestoneChase.Fresh + 1);
            while (s.Today < until) s.AdvanceDay();
            Assert.NotEqual(star, s.MilestoneChase().Passed?.Player);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void From_30000_points_his_place_on_the_real_list_is_known()
    {
        var s = GameSession.NewGame(529, 1, null);
        var star = Short(s, Star(s), 30_000, 5);
        var x = s.MilestoneChase().Lead!;
        Assert.Equal(star, x.Player);
        int n = 1 + RealCareers.ScoringLadder.Count(l => l.Points >= 30_000) + s.League.Careers.Count(c => c.Key != star.Id && c.Value.Points + (s.Stats.GetValueOrDefault(c.Key)?.Points ?? 0) >= 30_000);
        _out.WriteLine(x.Place);
        Assert.Equal($"He'd be the {CareerWatch.Ordinal(n)} player to score 30,000.", x.Place);
        Short(s, star, 25_000, 5);   // review: the kept list isn't whole down there (Moses Malone)
        Assert.Contains("in the NBA today", s.MilestoneChase().Lead!.Place);
    }

    [Fact]
    public void A_man_who_misses_games_gets_there_later()
    {
        var s = GameSession.NewGame(529, 1, null);
        while (s.MyRecord.Games < 12) s.AdvanceDay();
        var p = s.HumanTeam.Roster.Where(p => !p.IsHurt(s.Today) && RealCareers.Counted(p.Name, s.League.Careers.GetValueOrDefault(p.Id)) && s.Stats.GetValueOrDefault(p.Id)?.Games >= 6).OrderByDescending(p => p.CurrentAbility).First();
        s.Stats[p.Id].Games = 6;   // half of the club's twelve
        Short(s, p, 10_000, 5_000); s.League.Careers[p.Id].Games = 1_000 - 6 - 10;
        var x = s.MilestoneChase(); var his = x.Others.Prepend(x.Lead!).First(c => c.Player == p && c.Stat == "games");
        _out.WriteLine(Line(his));
        Assert.Equal(10, his.Games);
        var left = s.Schedule.Where(g => (g.Home == s.HumanTeam || g.Away == s.HumanTeam) && !s.Results.ContainsKey(g.Index)).OrderBy(g => g.Date).ToList();
        Assert.Equal(left[19].Date, his.On);
    }

    [Fact]
    public void A_college_man_in_his_last_year_has_no_next_season()
    {
        var s = GameSession.NewGame(529, RealWorldData.NewWorld(529).Item2.College!.Programs.OrderBy(p => p.Roster.Sum(x => x.CurrentAbility)).First().Id, null);
        Assert.True(s.InCollege);
        var c = s.World.College!;
        while (c.Season.ChampionId == null && c.GamesOf(s.HumanTeam.Id).Any(g => !g.Played)) s.AdvanceDay();
        Assert.Null(c.Season.ChampionId);   // his season is over before the national final
        var senior = c.FinalYear(s.HumanTeam)[0]; var young = s.HumanTeam.Roster.First(p => !c.FinalYear(s.HumanTeam).Contains(p) && !p.IsHurt(s.Today));
        var book = c.LegacyOf(s.HumanTeam.Id);
        if (!c.Legacy.Contains(book)) c.Legacy.Add(book);
        book.FirstYear = c.Season.Year - 6;
        book.Careers.RemoveAll(x => x.PlayerId == senior.Id || x.PlayerId == young.Id);
        foreach (var p in new[] { senior, young })
            book.Careers.Add(new LegacyCareer { PlayerId = p.Id, Name = p.Name, First = c.Season.Year - 1, Last = c.Season.Year - 1, G = 90, Pts = 990 - (c.Season.Stats.TryGetValue(p.Id, out var st) ? st.Pts : 0) });
        var x = s.MilestoneChase(); var all = x.Others.Prepend(x.Lead!).ToList();
        foreach (var o in all) _out.WriteLine(Line(o));
        Assert.DoesNotContain(all, o => o.Player == senior);
        var his = all.Single(o => o.Player == young);
        Assert.False(his.NextSeason);
        Assert.Null(his.On);
    }

    [Fact]
    public void Your_own_wins_are_the_profile_pages()
    {
        var s = GameSession.NewGame(529, 1, null);
        Assert.Equal(0, s.CoachingWins()!.Value.Wins);
        while (s.MyRecord.Games < 12) s.AdvanceDay();
        Assert.Equal(s.MyRecord.Wins, s.CoachingWins()!.Value.Wins);
        s.Coach.SeasonLog.Add(new Hardwood.Core.Jobs.CoachLogSeason(s.League.Season - 1, s.HumanTeam.Id, "BOS", false, "NBA", 95 - s.MyRecord.Wins, 20, 1, "East", Hardwood.Core.Jobs.SeasonGoal.Playoffs, "x", 50));
        var x = s.MilestoneChase();
        var you = x.Others.Prepend(x.Lead!).Single(o => o.You);
        _out.WriteLine(Line(you));
        Assert.Equal((95, 100, 0), (you.Total, you.At, you.From));
        // Review: the hundredth is told for a week, on its own night.
        int wins = s.MyRecord.Wins, guard = 0;
        while (s.MyRecord.Wins < wins + 5 && guard++ < 60) s.AdvanceDay();
        var hundred = s.MilestoneChase().Passed!;
        _out.WriteLine($"{hundred.Name} {hundred.Label} {hundred.On} {hundred.Against?.FullName} {hundred.Line}");
        Assert.Equal((null, 100), (hundred.Player, hundred.At));
        var night = s.MyGames().Last(g => g.Played && g.Won);
        Assert.Equal((night.Date, night.Opponent), (hundred.On, hundred.Against));
        s.Coach.SeasonLogFromStart = false;   // an older save doesn't hold the whole career
        Assert.Null(s.CoachingWins());
        s.Fire();
        Assert.Null(s.MilestoneChase().Passed);
        Assert.All(s.MilestoneChase().Others, o => Assert.False(o.Mine));
    }

    [Avalonia.Headless.XUnit.AvaloniaTheory]
    [InlineData("OKC")]
    [InlineData("LAL")]
    [InlineData("tier")]
    [InlineData("abroad")]
    [InlineData("college")]
    public void The_board_is_on_the_milestones_tab_and_fits(string who)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run529-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        MilestoneChaseBoard.Motion = false;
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
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            if (who == "abroad") start.PlayLeague = start.PlayLeagues.First(x => x.Contains("ACB") || x.Contains("Spain"));
            if (who == "tier") start.PlayLeague = start.PlayLeagues.First(x => x.Contains("G League"));
            if (who == "college") start.PlayLeague = start.PlayLeagues.First(x => x.StartsWith("College"));
            start.SelectedTeam = start.Teams.FirstOrDefault(t => t.Team.Abbreviation == who) ?? start.Teams[0];
            start.NewGame();
            var s = vm.Session!;
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            if (dir != null) Directory.CreateDirectory(dir);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            MilestoneChaseBoard View() => window!.GetVisualDescendants().OfType<MilestoneChaseBoard>().Last();
            HistoryViewModel Look(string when, bool shots = true)
            {
                vm.AfterTick(); vm.Navigate("Home"); vm.Navigate(MainViewModel.MilestonesPage);
                Settle();
                var h = Assert.IsType<HistoryViewModel>(vm.CurrentPage);
                Assert.True(h.ShowMilestones);
                _out.WriteLine($"{who} {when} {s.Today}: {h.McKicker} | {h.McName.Replace('\n', ' ')} {h.McNameSize} | {h.McNumber} {h.McUnder} {h.McShare:0.00} | {h.McLine} | {h.McSmall} | {h.McAround} | {string.Join(" / ", h.McButtons.Select(b => b.Label))}{h.McEmpty}");
                foreach (var r in h.McRows) _out.WriteLine($"     {r.Who}: {r.Left} · {r.What} {r.Bar:0.00} || {r.Tip}");
                if (h.HasChase) Assert.Equal(360 * h.McShare, View().Sweep, 3);
                if (shots) Shoot(when);
                return h;
            }
            void Shoot(string when)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    Settle();
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{who} {when} {w} {scale} | {p}");
                    if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run529-{who}-{when}-{w}-{scale * 100:0}.png")); }
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
            }

            var h = Look("first-day");
            if (who == "college")
            {
                Assert.False(h.HasChase);
                var c = s.World.College!;
                // A freshman the book has counted from his first day, 1,000 points in reach.
                var p = s.HumanTeam.Roster.First(p => c.OriginOf(p.Id)?.ClassOf == c.Season.Year);
                var book = c.LegacyOf(s.HumanTeam.Id);
                if (!c.Legacy.Contains(book)) c.Legacy.Add(book);
                book.Careers.Add(new LegacyCareer { PlayerId = p.Id, Name = p.Name, First = c.Season.Year - 1, Last = c.Season.Year - 1, G = 40, Pts = 955 });
                for (int i = 0; i < 4; i++) c.MyCareer.Seasons.Add(new CoachSeason { Year = s.League.Season - 4 + i, ProgramId = s.HumanTeam.Id, Program = "x", Wins = 24, Losses = 8 });
                h = Look("chase");
                Assert.Equal("45", h.McNumber);
                Assert.Equal("You", Assert.Single(h.McRows).Who);
                while (s.Today < new DateOnly(2027, 1, 20) && s.MilestoneChase().Passed?.Player != p) s.AdvanceDay();
                h = Look("landed");
                Assert.True(h.McDone);
                Assert.NotEmpty(h.Milestones);
                return;
            }
            if (who == "tier")
            {
                while (s.MyRecord.Games < 14) s.AdvanceDay();
                h = Look("december");
                Assert.True(h.HasChase);
                return;
            }
            Assert.True(h.HasChase);
            if (who == "abroad") { Assert.All(h.McRows, r => Assert.True(r.Who == "You" || r.Who.Contains('·'))); return; }

            // Picking a row puts it on the card, and it stays there.
            var row = h.McRows[0]; string first = h.McName;
            row.Pick.Execute(null); Settle();
            Assert.NotEqual(first + h.McKicker, h.McName + h.McRows[0].What);
            Assert.StartsWith(row.Left.Split(' ')[0], h.McNumber);
            h.Refresh(); Assert.StartsWith(row.Left.Split(' ')[0], h.McNumber);

            // The longest name the league has, and the mark landing.
            var star = who == "OKC" ? s.HumanTeam.Roster.First(p => p.LastName == "Gilgeous-Alexander") : Star(s);
            Short(s, star, 30_000, 3);
            h = Look("three-away", false);
            h.McRows.First(r => r.Left == "3 to go").Pick.Execute(null); Settle();
            Shoot("three-away");
            int guard = 0;
            while (s.MilestoneChase().Passed?.Player != star && guard++ < 40) s.AdvanceDay();
            // The entrance: owed until the tab is on screen, then played once.
            vm.Navigate("History"); ((HistoryViewModel)vm.CurrentPage!).Tab = 0; Settle();
            vm.AfterTick(); h.Refresh();
            Assert.True(h.McEntranceDue);
            MilestoneChaseBoard.Motion = true;
            Settle();
            Assert.True(h.McEntranceDue);
            h.Tab = HistoryViewModel.MilestonesTab; Settle();
            Assert.False(h.McEntranceDue);
            int stamp = h.McStamp; h.Refresh();
            Assert.Equal(stamp, h.McStamp);
            MilestoneChaseBoard.Motion = false;
            h = Look("landed", false);
            window.Close(); window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; window.Show(); Settle();
            Shoot("landed");
            Assert.True(h.McDone);
            Assert.Equal("30,000", h.McNumber);
            Assert.Contains("player to score 30,000", h.McSmall);
            // The button brings the next chase up, and the message links here.
            Assert.Single(h.McButtons).Go.Execute(null); Settle();
            Assert.False(h.McDone);
            var m = s.Inbox.First(m => m.Title.StartsWith($"Milestone: {star.Name}"));
            Assert.Equal(MainViewModel.MilestonesPage, InboxRules.Link(s, m).page);
        }
        finally
        {
            UiScale.Set(1.0);
            MilestoneChaseBoard.Motion = false;
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            File.Delete(path);
            foreach (var p in problems) _out.WriteLine(p);
        }
        Assert.Empty(problems);
        Assert.Empty(sink.Errors);
    }
}
