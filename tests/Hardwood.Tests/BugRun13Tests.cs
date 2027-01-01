using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Bug run B13: the caption above the play's floor (H1073), one word for how pressing a job is (H388), a loan offer taken back when its
/// club can't make it (H700), shot charts and role chips that don't lean on colour (H344, H703), and boards whose small print can be read at
/// large text (H703, H711, H750, H419).</summary>
[Collection(SharedUiState.Name)]
public class BugRun13Tests
{
    private readonly ITestOutputHelper _out;
    public BugRun13Tests(ITestOutputHelper output) => _out = output;

    private static GameSession Nba(ulong seed, string club) => GameSession.NewGame(seed, RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == club).Id, savePath: null);
    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is not { Length: > 0 } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"b13-{name}.png"));
    }
    private static void WithWindow(GameSession s, Action<MainWindow, MainViewModel> body, double width, double height, double scale)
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

    /// <summary>H1073: "1 / 4 Push it up the floor" covered the man at the top, name and role.</summary>
    [AvaloniaTheory]
    [InlineData(320, 300)]
    [InlineData(262, 300)]
    [InlineData(200, double.PositiveInfinity)]
    public void The_plays_caption_stands_above_the_floor(double width, double most)
    {
        var chips = new[] { "Gilgeous-Alexander", "Willis", "Alexander-Walker", "Antetokounmpo", "Porziņģis" }.Select(n => new DiagramChip(n, "Floor gen", Colors.Green)).ToList();
        foreach (var system in Enum.GetValues<OffensiveSystem>())
        {
            var d = new PlayDiagram { System = system, Chips = chips, Animate = false, MaxHeight = most };
            var w = new Window { Width = width, Height = 500, Content = d, SizeToContent = SizeToContent.Height }; w.Show();
            try
            {
                int beats = PlayBook.For(system).Count;
                for (double phase = 0; phase < beats; phase += 0.5)
                {
                    d.Phase = phase; Settle(w); w.CaptureRenderedFrame()?.Dispose(); using var f = w.CaptureRenderedFrame();
                    Assert.True(d.FloorTop > 15 && d.Bounds.Height <= most + 0.1, $"{system}: floor at {d.FloorTop}, {d.Bounds.Height} tall");
                    for (int i = 0; i < 5; i++)
                    {
                        Assert.True(d.DotOf(i).Y > d.FloorTop, $"{system} {phase}: {i + 1}'s dot at {d.DotOf(i).Y:0}, the floor at {d.FloorTop:0}");
                        Assert.True(d.LabelOf(i).Top >= d.FloorTop && d.LabelOf(i).Bottom <= d.Bounds.Height + 0.5, $"{system} {phase}: {i + 1}'s name at {d.LabelOf(i)}, the floor at {d.FloorTop:0}");
                        Assert.InRange(d.HitPlayer(d.DotOf(i)), 0, i);   // a name can lie over a later man's dot
                    }
                }
                if (system == OffensiveSystem.PaceAndSpace) { d.Phase = 0; Shot(w, $"play-{width}"); }
            }
            finally { w.Close(); }
        }
    }

    /// <summary>H388: Home said SOON where the assistant's card said NEEDS YOU, and "The rest can wait" stood over a board at 12.</summary>
    [AvaloniaFact]
    public void Home_and_the_assistant_use_one_word()
    {
        var s = Nba(31, "WAS");
        while (s.Today < new DateOnly(2026, 12, 20)) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
        s.Job.Confidence = 12;
        WithWindow(s, (w, vm) =>
        {
            vm.Guide.On = true; vm.Guide.Collapsed = false; vm.AfterTick(); vm.Navigate("Home"); Settle(w); Shot(w, "one-word");
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            var rows = vm.Guide.Tasks.ToDictionary(t => t.Title, t => t);
            int both = 0;
            foreach (var n in home.Needs.Where(n => rows.ContainsKey(n.Title))) { both++; _out.WriteLine($"{n.Tag} | {rows[n.Title].Tag} | {n.Title}"); Assert.Equal(n.Tag, rows[n.Title].Tag); }
            Assert.True(both > 0);
            Assert.Contains(home.Needs, n => n.Title == "The board is losing patience" && n.Tag == "SOON");
            Assert.DoesNotContain(w.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == "NEEDS YOU" && t.FindAncestorOfType<GuidePanel>() != null);
            Assert.DoesNotContain("rest can wait", home.HomeHeadline);
            _out.WriteLine(home.HomeHeadline);
            Assert.Equal(vm.Guide.Headline, home.HomeHeadline);
        }, 1480, 900, 1);
    }

    [Fact]
    public void A_question_due_tomorrow_is_urgent_for_the_assistant_too()
    {
        var t = new GuideTask("decision-4", 18, "Press", "", "Inbox");
        Assert.Equal("SOON", t.Tag); Assert.Equal("URGENT", (t with { DueToday = true }).Tag);
        Assert.Equal("GAME", new GuideTask("scout-1", 2, "", "", null).Tag); Assert.Equal("INFO", new GuideTask("inbox-1", 22, "", "", null).Tag);
        Assert.Equal("URGENT", new GuideTask("bids-1", 8, "", "", null).Tag); Assert.Equal("INFO", new GuideTask("fund-1", 35, "", "", null).Tag);
    }

    /// <summary>H700: Memphis's offer of Oct 18 was open to Oct 25, and refused on Oct 19: "Memphis Grizzlies can't spare him now."</summary>
    [Fact]
    public void A_club_that_cant_spare_him_takes_its_loan_offer_back()
    {
        var probe = GameSession.NewGame(31, 1, null);
        int id = probe.World.Competitions.First(c => c.Key == UsaPyramid.Tier4).Clubs.OrderByDescending(t => QuickSim.Strength(t)).ThenBy(t => t.Id).ElementAt(20).Id;
        var s = GameSession.NewGame(31, id, null);
        int guard = 0;
        while (guard++ < 200 && !s.LoanOffers.Any(x => !x.ForYourPlayer && s.LoanBlocked(x) == null)) s.AdvanceDay();
        var o = s.LoanOffers.First(x => !x.ForYourPlayer);
        var parent = s.FindTeam(o.ParentId)!; var man = parent.Roster.First(p => p.Id == o.PlayerId);
        s.AdvanceDay();
        Assert.Contains(o, s.LoanOffers); Assert.Null(s.LoanBlocked(o));   // it stands while the club can make it
        foreach (var p in parent.Roster.Where(p => p != man).OrderBy(p => p.CurrentAbility).ThenBy(p => p.Id).Take(parent.Roster.Count - 8).ToList()) parent.Roster.Remove(p);
        s.AdvanceDay();
        Assert.DoesNotContain(o, s.LoanOffers);
        var told = Assert.Single(s.Inbox, m => m.Title == $"Loan offer withdrawn: {man.Name}");
        _out.WriteLine(told.Body); Assert.Contains("can't spare", told.Body);
    }

    /// <summary>H700, as it happened: the offering club lent another man the same night, so the letter was refused from the morning it was read.
    /// No offer waits that can't be taken for the club's sake, on any morning of the windows.</summary>
    [Fact]
    public void No_loan_offer_arrives_already_refused()
    {
        const int seed = 77;   // Long Island: Oklahoma City lent another man on the night of the letter
        var probe = GameSession.NewGame((ulong)seed, 1, null); int offers = 0;
        var clubs = probe.World[UsaPyramid.Tier2].Clubs.OrderBy(t => t.Id).Where((_, i) => i % 8 == 0).Select(t => t.Id).Append(probe.World[UsaPyramid.Tier2].Clubs.FirstOrDefault(t => t.City == "Long Island")?.Id ?? 0).Where(x => x != 0).Distinct();
        foreach (var id in clubs)
        {
            var s = GameSession.NewGame((ulong)seed, id, null);
            while (s.Today < new DateOnly(2026, 10, 26))
            {
                s.AdvanceDay();
                foreach (var o in s.LoanOffers.Where(o => !o.ForYourPlayer)) { offers++; Assert.DoesNotContain("can't spare", s.LoanBlocked(o) ?? ""); }
                foreach (var m in s.Inbox.Where(m => m.Date == s.Today.AddDays(-1) && m.Title.StartsWith("Loan offer"))) _out.WriteLine($"{s.HumanTeam.FullName} {m.Date} {m.Title}");
            }
        }
        Assert.True(offers > 0);
    }

    /// <summary>Deadline day's rail: the tag beside a long name ran under the fee.</summary>
    [AvaloniaFact]
    public void Deadline_days_tags_stay_clear_of_the_fee()
    {
        var s = Nba(31, "BOS"); while (s.Today < new DateOnly(2027, 1, 20)) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        int id = 0;
        foreach (var name in new[] { "Gilgeous-Alexander", "Alexander-Walker", "Caldwell-Pope", "Finney-Smith" })
        {
            var p = s.League.Teams[id].Roster[0]; var (a, b) = (s.League.Teams[id++], s.League.Teams[id + 8]);

            s.TransferLog.Add(new TransferRecord(new DateOnly(2027, 1, 18), p.Id, "Nickeil " + name, a.Id, a.FullName, b.Id, b.FullName, 112_500_000, 2, 1));
        }
        foreach (var (width, scale) in new[] { (1480d, 1d), (1280, 1.3) }) WithWindow(s, (w, vm) =>
        {
            vm.Navigate("Transactions"); Settle(w); var tx = (TransactionsViewModel)vm.CurrentPage!;
            tx.Tab = TransactionsViewModel.DeadlineTab; Settle(w); Shot(w, $"deadline-{width}");
            var view = w.GetVisualDescendants().OfType<DeadlineDayView>().First(v => v.IsEffectivelyVisible);
            int seen = 0;
            foreach (var row in Words(view).Where(t => t.DataContext is DeadlineRow { HasTag: true }).GroupBy(t => t.DataContext))
            {
                Rect On(TextBlock t) => new Rect(t.Bounds.Size).TransformToAABB(t.TransformToVisual(view)!.Value);
                var r = (DeadlineRow)row.Key!; var tag = On(row.First(t => t.Text == r.Tag)); var fee = On(row.First(t => t.Text == r.FeeText)); var who = On(row.First(t => t.Text == r.Name));
                Assert.True(tag.Right <= fee.Left && who.Right <= tag.Left, $"{r.Name}: name to {who.Right:0}, tag {tag.Left:0} to {tag.Right:0}, fee from {fee.Left:0}"); seen++;
            }
            Assert.True(seen > 0);
        }, width, width == 1480 ? 900 : 800, scale);
    }

    /// <summary>H344, H703: hot and cold were told by colour alone.</summary>
    [Fact]
    public void The_shot_chart_says_hot_and_cold_without_colour()
    {
        Assert.Equal("▲ ", ShotChart.Cue(8, 10, 0)); Assert.Equal("▼ ", ShotChart.Cue(5, 10, 0)); Assert.Equal("", ShotChart.Cue(13, 20, 0)); Assert.Equal("", ShotChart.Cue(0, 0, 3));
        Assert.Equal("▼POST", new DiagramChip("A", "Post", Colors.Red) { Poor = true }.Words); Assert.Equal("POST", new DiagramChip("A", "Post", Colors.Red).Words);
    }

    private static double Px(TextBlock t, Visual of) => t.FontSize * (t.TransformToVisual(of)?.M22 ?? 1);
    private static IEnumerable<TextBlock> Words(Visual v) => v.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Text is { Length: > 0 });

    /// <summary>H703, H419: the halftime board's labels were 6 to 7 px, and the desk's table didn't follow the text size. In a live game, as it is
    /// played: the sidebar and the assistant fold away.</summary>
    [AvaloniaFact]
    public void Halftime_can_be_read_at_every_size()
    {
        bool motion = GameNightBoard.Motion; GameNightBoard.Motion = false;
        try
        {
            foreach (var (width, height, scale) in new[] { (1480d, 900d, 1d), (1280, 800, 1), (1280, 800, 1.3) })
            {
                var s = Nba(31, "BOS");
                WithWindow(s, (w, vm) =>
                {
                    AppSettings.Current.StudioShow = true;   // the boards come with the shows
                    var game = new GameSimulator().StartLive(s.HumanTeam, s.League.Teams.First(t => t.Abbreviation == "OKC"), s.League.Rules, 9, s.Today);
                    var live = new LiveGameViewModel(vm, game, new()); vm.InLiveGame = true; vm.CurrentPage = live; live.SkipBoardsCommand.Execute(null);
                    int guard = 0;
                    while (!live.HalfUp && guard++ < 800) live.StepOne();
                    Assert.True(live.HalfUp); Settle(w); Shot(w, $"half-{width}-{scale * 100:0}");
                    var board = w.GetVisualDescendants().OfType<GameNightBoard>().Single();
                    var least = Words(board).MinBy(t => Px(t, w))!;
                    _out.WriteLine($"{width} {scale:P0}: the board's smallest is {Px(least, w):0.0} px, \"{least.Text}\"");
                    Assert.True(Px(least, w) >= 10, $"{width}/{scale}: {least.Text} at {Px(least, w):0.0} px");   // 7 to 8 before
                    Assert.Empty(LayoutCheck.Scan(w));
                    live.ToHalftimeShowCommand.Execute(null); Settle(w);
                    var desk = live.HalftimeReel!;
                    guard = 0; while (desk.Shot != StudioCamera.Graphic && desk.CanNext && guard++ < 40) { desk.NextCommand.Execute(null); Settle(w); }
                    var set = w.GetVisualDescendants().OfType<StudioDeskView>().First(v => v.IsEffectivelyVisible);
                    var box = set.FindControl<Viewbox>("GraphicBox")!; Shot(w, $"desk-{width}-{scale * 100:0}");
                    var small = Words(box).MinBy(t => Px(t, w))!;
                    Assert.True(Px(small, w) >= 12, $"{width}/{scale}: {small.Text} at {Px(small, w):0.0} px");   // 9.4 at 1280 and 130% before
                    _out.WriteLine($"   the desk's smallest is {Px(small, w):0.0} px, \"{small.Text}\"");
                }, width, height, scale);
            }
        }
        finally { GameNightBoard.Motion = motion; }
    }

    /// <summary>H1074: on the promotion playoff's days "Promotion playoff · v Las Vegas Aces (best of 3)" took the top bar to two rows at 1280 and 130%.</summary>
    [AvaloniaFact]
    public void The_top_bar_keeps_one_row_in_the_promotion_playoff()
    {
        var s = GameSession.NewGame(31, GameSession.NewGame(31, 1, null).World[UsaPyramid.Tier2].Clubs.OrderByDescending(t => QuickSim.Strength(t)).ThenBy(t => t.Id).First().Id, null);
        foreach (var p in s.HumanTeam.Roster) foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = Math.Min(20, p.Attributes[a] + 3);
        for (int i = 0; i < 330 && s.MyPromotionTie == null && s.Phase != SessionPhase.Offseason; i++) s.AdvanceDay();
        Assert.NotNull(s.MyPromotionTie);
        WithWindow(s, (w, vm) =>
        {
            int days = 0;
            while (s.MyPromotionTie != null && days++ < 10)
            {
                vm.AfterTick(); Settle(w); var (l, r, bar) = w.TopBarWidths;
                _out.WriteLine($"{s.Today:MMM d}: {vm.PhaseText} | {vm.PhaseShort} | {vm.ContinueShort} | {l:0} + {r:0} of {bar:0}");
                Assert.False(w.TopBarStacked, $"{vm.PhaseShort}: {l:0} + {r:0} of {bar:0}");
                Assert.StartsWith("Promotion playoff", vm.PhaseShort); Assert.DoesNotContain("best of", vm.PhaseShort);
                if (days == 1) Shot(w, "promotion-bar");
                s.AdvanceDay();
            }
        }, 1280, 800, 1.3);
    }
}
