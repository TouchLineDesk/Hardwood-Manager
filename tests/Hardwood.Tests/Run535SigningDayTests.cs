using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 535, broadcast package item (6), National Signing Day (notebook note <c>danny-broadcast-graphics-dec22</c>): the April
/// signings on the HSN board, one at a time, the best prospect last, the class rankings moving as each one signs; a flip says
/// whom he left, and a card names the schools that were next in line.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run535SigningDayTests
{
    private readonly ITestOutputHelper _out;
    public Run535SigningDayTests(ITestOutputHelper o) => _out = o;

    private static GameSession Career(ulong seed, string program, string path)
    {
        var (_, world) = RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(seed, world.College!.Programs.First(p => p.FullName.StartsWith(program)).Id, path);
    }

    private static void SetToday(GameSession s, DateOnly d) => typeof(GameSession).GetProperty(nameof(GameSession.Today))!.SetValue(s, d);

    /// <summary>The recruiting year run to signing day without its games. The coach courts: two prospects who will come on the day or
    /// just before it, and two of the best, who won't.</summary>
    private static (Player Wanted, Player Lost) ToSigningDay(GameSession s, ulong seed)
    {
        var c = s.World.College!; var me = s.HumanTeam;
        int cls = c.SeniorClass;
        var rng = new Rng(seed);
        c.RecruitingThrough(new DateOnly(cls, 4, 11), rng);
        Assert.Null(SigningDayShow.Build(c, me.Id));   // not before the day
        var free = c.ClassOf(cls).Where(p => c.Recruits[p.Id].CommittedTo == null).OrderBy(p => c.Recruits[p.Id].Rank).ToList();
        Assert.True(c.OpenScholarships(me, cls) > 0);
        void Court(Player p, double interest) { var r = CollegeWorld.Courting(c.Recruits[p.Id], me); r.OnBoard = r.Offered = true; r.Interest = interest; }
        var wanted = free.First(p => c.Recruits[p.Id].Rank > 200);
        Court(wanted, 100);
        var lost = free.First(p => c.Recruits[p.Id].Rank > 40 && p != wanted);
        Court(lost, 3);
        c.RecruitingThrough(CollegeWorld.SigningDay(cls), rng);
        return (wanted, lost);
    }

    [Theory]
    [InlineData(31ul, "Drake")]
    [InlineData(77ul, "Providence")]
    public void The_board_reads_the_class_and_ends_on_its_rankings(ulong seed, string program)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run535a-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = Career(seed, program, path);
            var c = s.World.College!; var me = s.HumanTeam;
            int cls = c.SeniorClass;
            var (wanted, lost) = ToSigningDay(s, seed);
            var show = SigningDayShow.Build(c, me.Id)!;
            Assert.Equal((cls, CollegeWorld.SigningDay(cls)), (show.ClassOf, show.Day));

            // The best last; nobody who signed in November; the day's best twelve are all there.
            Assert.Equal(show.Cards.Select(x => x.Recruit.Rank).OrderByDescending(r => r), show.Cards.Select(x => x.Recruit.Rank));
            Assert.All(show.Cards, x => Assert.True(x.CommittedOn > CollegeWorld.EarlySigningEnd(cls)));
            var today = c.ClassOf(cls).Where(p => c.Recruits[p.Id].CommittedOn > CollegeWorld.EarlySigningEnd(cls)).OrderBy(p => c.Recruits[p.Id].Rank).ToList();
            Assert.Equal(today.Count, show.SigningToday);
            Assert.All(today.Take(SigningDayShow.National), p => Assert.Contains(show.Cards, x => x.Player == p));
            Assert.Contains(show.Cards, x => x.Decided && x.CommittedOn == show.Day);

            // Every one of ours, and a man who turned us down.
            Assert.Equal(today.Count(p => c.Recruits[p.Id].CommittedTo == me.Id), show.Cards.Count(x => x.Mine));
            Assert.Equal(c.Recruits[wanted.Id].CommittedTo == me.Id, show.Cards.Single(x => x.Player == wanted).Mine);
            Assert.True(show.Cards.Single(x => x.Player == wanted).Mine);
            Assert.True(show.Cards.Single(x => x.Player == lost).Lost);
            Assert.DoesNotContain(SigningDayShow.Build(c, null)!.Cards, x => x.Mine || x.Lost);

            // The schools he turned down: never his own, none far below it (the coached program aside).
            foreach (var x in show.Cards)
            {
                Assert.DoesNotContain(x.To, x.Others);
                Assert.True(x.Others.Count <= 3);
                Assert.All(x.Others, o => Assert.True(o == me || c.Prestige[o.Id] >= c.Prestige[x.To.Id] - CollegeWorld.RunnerUpGap));
                Assert.NotEqual(x.To, x.FlippedFrom);
                _out.WriteLine($"{x.Recruit.Rank} {x.Recruit.Stars}* {x.Player.Name} -> {x.To.City} {x.CommittedOn:MMM d} from {x.FlippedFrom?.City} also {string.Join(", ", x.Others.Select(o => o.City))}{(x.Mine ? " MINE" : x.Lost ? " LOST" : "")}");
            }
            Assert.True(show.Cards.Count(x => x.Others.Count > 0) >= SigningDayShow.National / 2);
            Assert.InRange(c.Recruits.Values.Count(r => r.FlippedFrom != null), 5, 80);
            Assert.All(c.Recruits.Values.Where(r => r.RunnersUp != null), r => Assert.True(r.Rank <= CollegeWorld.RunnersUpKept || r.Offered));

            // The rankings: all but the cards at the start, the class rankings themselves at the end, one signing a step.
            int n = show.Cards.Count;
            Assert.Equal(c.ClassRanking(cls).Select(x => (x.Program.Id, x.Points, x.Commits)), show.Standings(n).Select(x => (x.Team, x.Haul.Points, x.Haul.Signed)));
            for (int i = 0; i <= n; i++) Assert.Equal(show.SignedEarly + show.SigningToday - n + i, show.Standings(i).Sum(x => x.Haul.Signed));
            for (int i = 1; i <= n; i++)
            {
                var lines = show.Rankings(i, i - 1);
                Assert.Equal(SigningDayShow.Ranked, lines.Count);
                Assert.All(lines.Where(l => l.Fresh), l => Assert.Equal(show.Cards[i - 1].To.Id, l.Team));
                Assert.All(lines.Where(l => l.Move != null), l => Assert.Equal(show.Standings(i - 1).FindIndex(x => x.Team == l.Team) - (l.Rank - 1), l.Move));
            }
            Assert.All(show.Rankings(n, n), l => Assert.Equal(0, l.Move));
            Assert.Contains(show.Rankings(n, n), l => l.Mine);

            // The same board after a reload; none once the class is in college.
            SetToday(s, show.Day);
            s.SaveNow();
            var again = GameSession.Load(path);
            var b = SigningDayShow.Build(again.World.College!, me.Id)!;
            Assert.Equal(show.Cards.Select(x => (x.Player.Id, x.To.Id, x.FlippedFrom?.Id, string.Join(",", x.Others.Select(o => o.Id)), x.Mine, x.Lost)),
                b.Cards.Select(x => (x.Player.Id, x.To.Id, x.FlippedFrom?.Id, string.Join(",", x.Others.Select(o => o.Id)), x.Mine, x.Lost)));
            foreach (var p in c.ClassOf(cls).ToList()) { c.Prospects.Remove(p); c.Recruits.Remove(p.Id); }
            Assert.Null(SigningDayShow.Build(c, me.Id));
        }
        finally { foreach (var f in new[] { path, path + ".bak" }) try { File.Delete(f); } catch { } }
    }

    [Fact]
    public void A_recruit_from_an_older_save_has_no_flip_and_no_runners_up()
    {
        var r = SaveFile.FromJson<Recruit>("{\"ClassOf\":2027,\"Stars\":5,\"Rank\":3,\"CommittedTo\":7,\"CommittedOn\":\"2027-03-01\"}")!;
        Assert.Null(r.FlippedFrom);
        Assert.Null(r.RunnersUp);
        Assert.DoesNotContain("RunnersUp", System.Text.Json.JsonSerializer.Serialize(r));
    }

    [Fact]
    public void The_finalists_keep_the_best_and_leave_out_the_school_he_took()
    {
        var f = new CollegeWorld.Finalists();
        foreach (var (id, a) in new[] { (1, 10.0), (2, 30.0), (3, 20.0), (4, 5.0), (5, 25.0), (6, 1.0), (7, 2.0), (8, 3.0), (9, 4.0), (10, 28.0) }) f.Add(id, a);
        Assert.Equal(new[] { 10, 5, 3 }, f.Except(2, _ => true));
        Assert.Equal(new[] { 2, 5, 3 }, f.Except(10, _ => true));
        Assert.Equal(new[] { 5, 3, 1 }, f.Except(2, id => id != 10));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task The_commitments_come_one_at_a_time_on_the_college_page()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run535b-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        bool oldMotion = SigningDayView.Motion;
        SigningDayView.Motion = false;
        MainWindow? window = null;
        try
        {
            var s = Career(77, "Providence", path);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            void Snap(string name) { if (dir != null) { Settle(); window.CaptureRenderedFrame(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name)); } }
            void Clean() { Settle(); var bad = LayoutCheck.Scan(window); Assert.True(bad.Count == 0, string.Join("\n", bad)); }

            // Before the day the link goes to the College page, which has no board.
            vm.Navigate(MainViewModel.SigningDayPage); Settle();
            var page = Assert.IsType<CollegeViewModel>(vm.CurrentPage);
            Assert.False(page.HasSigning);
            Assert.NotEqual(CollegeViewModel.SigningTab, page.Tab);

            ToSigningDay(s, 77);
            var c = s.World.College!;
            var show = SigningDayShow.Build(c, s.HumanTeam.Id)!;
            SetToday(s, show.Day);
            // The longest names there are, on a flip and on the last card.
            var longest = c.Programs.OrderByDescending(p => p.City.Length).Take(4).ToList();
            var star = show.Cards[^1];
            typeof(Player).GetProperty(nameof(Player.FirstName))!.SetValue(star.Player, "Shai"); typeof(Player).GetProperty(nameof(Player.LastName))!.SetValue(star.Player, "Gilgeous-Alexander");
            star.Recruit.FlippedFrom = longest[1].Id; star.Recruit.CommittedTo = longest[0].Id; star.Recruit.RunnersUp = longest.Skip(1).Select(x => x.Id).ToList();
            star.Recruit.CourtedBy = s.HumanTeam.Id; star.Recruit.Offered = true;
            show = SigningDayShow.Build(c, s.HumanTeam.Id)!;
            s.Post("National Signing Day: 1 signs with us", "The class.", "Roster");
            Assert.Equal(MainViewModel.SigningDayPage, InboxRules.Link(s, s.Inbox.First(m => m.Title.StartsWith("National Signing Day"))).page);

            vm.Navigate(MainViewModel.SigningDayPage); Settle();
            Assert.Equal(CollegeViewModel.SigningTab, page.Tab);
            var tabs = window.GetVisualDescendants().OfType<TabControl>().Single(t => t.Name == "CollegeTabs");
            Assert.Equal("Signing Day", ((TabItem)tabs.SelectedItem!).Header);
            Assert.Equal("Class rankings", ((TabItem)tabs.Items[CollegeViewModel.ClassRankingsTab]!).Header);
            var board = window.GetVisualDescendants().OfType<SigningDayView>().Single(b => b.IsEffectivelyVisible);
            string Seen() => string.Join(" | ", board.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text));
            var m = page.Signing;
            int n = show.Cards.Count;

            // Nothing is given away before the first announcement.
            Assert.True(m.Opening);
            Assert.Equal($"0 of {n} announced", m.Count);
            foreach (var x in show.Cards) Assert.DoesNotContain(x.Player.LastName + " ", Seen() + " ", StringComparison.OrdinalIgnoreCase);
            Snap("run535-open.png"); Clean();

            m.NextCommand.Execute(null); Settle();
            Assert.Contains(show.Cards[0].Player.Name.ToUpperInvariant(), Seen());
            Assert.Contains(show.Cards[0].To.City.ToUpperInvariant(), Seen());
            Assert.Single(m.Rows);
            Snap("run535-first.png");
            // A refresh keeps the place.
            page.Refresh(); Settle();
            Assert.Equal((1, 0), (m.Shown, m.At));

            // Each man on his card, ours marked as ours.
            while (m.More)
            {
                m.NextCommand.Execute(null); Settle();
                var x = show.Cards[m.At];
                string seen = Seen();
                Assert.Contains(x.Player.Name.ToUpperInvariant(), seen);
                Assert.Equal(x.Mine, seen.Contains("SIGNS WITH YOU"));
                Assert.Equal(x.Lost, seen.Contains("He had your offer."));
                Assert.Equal(x.FlippedFrom != null, seen.Contains("FLIP ALERT"));
                Assert.Equal(x.Decided, seen.Contains("DECIDED ON THE DAY"));
                Assert.All(m.Ranks.Where(r => r.Fresh), r => Assert.Equal(x.To.City, r.School.Replace(" (you)", "")));
                if (x.Mine) Snap("run535-mine.png");
            }
            Assert.Equal($"{n} of {n} announced", m.Count);
            Snap("run535-last.png"); Clean();

            // The list puts a man back on the card and moves nothing in the rankings.
            var before = m.Ranks.Select(r => (r.Rank, r.School)).ToList();
            m.Rows[^1].Go.Execute(null); Settle();
            Assert.Equal(0, m.At);
            Assert.Equal(before, m.Ranks.Select(r => (r.Rank, r.School)));
            Assert.All(m.Ranks, r => Assert.True(r is { Fresh: false, Move: "" }));
            m.OpenManCommand.Execute(null); Settle();
            Assert.Equal(show.Cards[0].Player, vm.PlayerCard!.Player);
            vm.ClosePlayerCard(); Settle();

            m.RestartCommand.Execute(null); Settle();
            Assert.True(m.Opening);
            m.AllCommand.Execute(null); Settle();
            Assert.Equal(n - 1, m.At);

            // The entrance: owed to a new man, played once, and everything ends at rest.
            m.RestartCommand.Execute(null); Settle();
            SigningDayView.Motion = true;
            var card = board.FindControl<Border>("SdCard")!;
            using var moved = new Moved();
            m.NextCommand.Execute(null);
            Assert.True(m.EntranceDue);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.False(m.EntranceDue);
            Assert.True(moved.Did(card));
            var until = DateTime.UtcNow.AddSeconds(15);
            while (card.RenderTransform != null && DateTime.UtcNow < until) { await Task.Delay(30); Settle(); }
            Assert.Null(card.RenderTransform);
            Assert.Equal(1, card.Opacity);
            Assert.All(board.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("sdFlash")), b => Assert.Equal(0, b.Opacity));
            SigningDayView.Motion = false;

            // A narrow page: the rankings go under the card and nothing is cut.
            m.AllCommand.Execute(null);
            window.Width = 1280; Settle();
            Snap("run535-1280.png"); Clean();
            window.Height = 800; UiScale.Set(1.3); Settle();
            Assert.True(board.Narrow);
            Snap("run535-1280-130.png"); Clean();
            m.RestartCommand.Execute(null); Settle();
            Snap("run535-open-1280-130.png"); Clean();
            // Every card at every size: the board settles, whether or not it is taller than the page; the title and the buttons don't meet.
            foreach (var (w, h, scale) in new[] { (1280, 800, 1.3), (1920, 800, 1.3), (1366, 768, 1.0), (1480, 900, 1.0) })
            {
                UiScale.Set(scale); window.Width = w; window.Height = h;
                m.RestartCommand.Execute(null); Settle();
                while (m.More)
                {
                    m.NextCommand.Execute(null); Settle();
                    var bad = LayoutCheck.Scan(window);
                    Assert.True(bad.Count == 0, $"{w}x{h} {scale}, card {m.At}: {string.Join("; ", bad)}");
                    double At(Control x) => x.TranslatePoint(default, board.FindControl<Border>("Board")!)!.Value.X;
                    var title = board.FindControl<TextBlock>("SdTitle")!;
                    Assert.True(At(title) + title.TextLayout.Width + 20 < At(board.FindControl<StackPanel>("SdButtons")!), $"{w}x{h} {scale}: the buttons reach the title");
                }
            }
            // A name far down the list brings the page back up to the card.
            window.Width = 1280; window.Height = 800; Settle();
            var scroll = board.FindControl<ScrollViewer>("SdScroll")!;
            scroll.ScrollToEnd(); Settle();
            Assert.True(scroll.Offset.Y > 0);
            m.Rows[^1].Go.Execute(null); Settle();
            Assert.Equal(0, scroll.Offset.Y);
            window.Width = 1480; window.Height = 900;

            // Half-way through, out of work: the board has other cards, so it starts again. A coach hired later didn't sign them.
            m.RestartCommand.Execute(null); m.NextCommand.Execute(null);
            s.Job.Employed = false; page.Refresh();
            Assert.Equal(0, m.Shown);
            s.Job.Employed = true; page.Refresh();
            int ours = show.Cards.ToList().FindIndex(x => x.Mine);
            show.Cards[ours].Recruit.Offered = false; show.Cards[ours].Recruit.CourtedBy = null;
            while (m.At < ours) m.NextCommand.Execute(null);
            Assert.Equal("SIGNS WITH", m.SignsWith);

            // The class rankings lead to it. A week on, a new visit finds everyone announced.
            page.Tab = CollegeViewModel.ClassRankingsTab; Settle();
            Assert.True(window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "OpenSigning").IsEffectivelyVisible);
            Snap("run535-rankings.png");
            page.OpenSigningCommand.Execute(null);
            Assert.Equal(CollegeViewModel.SigningTab, page.Tab);
            SetToday(s, show.Day.AddDays(SigningDayShow.FreshDays + 1));
            var late = new CollegeViewModel(vm);
            late.Refresh();
            Assert.False(late.Signing.More);
            Assert.All(late.Signing.Ranks, r => Assert.Equal("", r.Move));

            // The class enrols: the tab goes, and the page falls back to the class rankings.
            foreach (var p in c.ClassOf(show.ClassOf).ToList()) { c.Prospects.Remove(p); c.Recruits.Remove(p.Id); }
            page.Refresh(); Settle();
            Assert.False(page.HasSigning);
            Assert.Equal(CollegeViewModel.ClassRankingsTab, page.Tab);
        }
        finally
        {
            UiScale.Set(1.0);
            SigningDayView.Motion = oldMotion;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            foreach (var f in new[] { path, path + ".bak" }) try { File.Delete(f); } catch { }
        }
    }
}
