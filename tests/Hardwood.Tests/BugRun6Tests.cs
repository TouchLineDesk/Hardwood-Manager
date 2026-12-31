using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Generation;
using Hardwood.Core.Guide;
using Hardwood.Core.International;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Bug run B6.</summary>
[Collection(SharedUiState.Name)]
public class BugRun6Tests
{
    private readonly ITestOutputHelper _out;
    public BugRun6Tests(ITestOutputHelper output) => _out = output;

    private static readonly Dictionary<int, PlayerSeasonStats> None = new();
    private static GameSession Nba(ulong seed, string club) => GameSession.NewGame(seed, RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == club).Id, savePath: null);
    private static GameSession College(ulong seed, string program) => GameSession.NewGame(seed, RealWorldData.NewWorld(seed).Item2.College!.Programs.First(t => t.City == program).Id, savePath: null);
    private static void Answer(GameSession s) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); if (s.CallUpStopDue) s.ConfirmCallUp(); }

    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly (double W, double H, double Scale)[] Sizes = { (1480, 900, 1), (1280, 800, 1), (1280, 800, 1.3) };

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"b6-{name}.png"));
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

    private void Fits(MainWindow win, string what, bool hard = true)
    {
        var shell = win.FindControl<ScrollViewer>("PageScroll")!;
        var inner = win.GetVisualDescendants().OfType<Control>().Where(x => x.IsEffectivelyVisible && x is ScrollViewer or DataGrid && x.Name != "PageScroll" && x.Name != "NavScroll" && shell.IsVisualAncestorOf(x)).Select(x => $"{x.GetType().Name} {x.Name} {x.Bounds.Height:0}");
        _out.WriteLine($"{what}: shell {shell.Extent.Height:0} of {shell.Viewport.Height:0} | {string.Join("; ", inner.Take(5))}");
        if (hard) Assert.True(shell.Extent.Height <= shell.Viewport.Height + 0.5, $"{what} scrolls twice");
    }

    /// <summary>H512: one bar moves a page. H868: the Prospects table shows a man's program at any size. H336, H284: the Board's and Home's lower cards.</summary>
    [AvaloniaFact]
    public void One_scroll_bar_a_page_in_season()
    {
        var s = Nba(31, "MIL");
        while (s.Today < new DateOnly(2027, 1, 20)) { Answer(s); s.AdvanceDay(); }
        foreach (var (w, h, k) in Sizes) WithWindow(s, (win, vm) =>
        {
            string at = $"{w}-{k * 100:0}";
            foreach (var page in new[] { "Leagues", "College", "Roster", "Rotation", "Squad" })
            {
                vm.Navigate(page);
                if (vm.CurrentPage is CollegeViewModel) { Settle(win); var t = win.GetVisualDescendants().OfType<TabControl>().First(x => x.Name == "CollegeTabs"); t.SelectedItem = t.Items.OfType<TabItem>().First(i => Equals(i.Header, "Prospects")); }
                Settle(win); Shot(win, $"{page}-{at}");
                var shell = win.FindControl<ScrollViewer>("PageScroll")!;
                bool moves = shell.Extent.Height > shell.Viewport.Height + 0.5;
                // A list inside that still has more to show, under a shell that scrolls too: two bars.
                var lists = win.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>().Where(b => b.IsEffectivelyVisible && b.Orientation == Avalonia.Layout.Orientation.Vertical && b.Maximum > b.Minimum + 0.5
                    && b.TemplatedParent != shell && shell.IsVisualAncestorOf(b)).ToList();
                _out.WriteLine($"{at} {page}: shell {shell.Extent.Height:0} of {shell.Viewport.Height:0}, {lists.Count} list bars");
                Assert.False(moves && lists.Count > 0, $"{page} at {at} has two scroll bars");
                if (page is "Leagues" or "College") Assert.False(moves, $"{page} at {at} scrolls twice");
                if (page == "Roster" && moves)
                {
                    // The wheel over the table moves the page, down to the last man.
                    var grid = win.GetVisualDescendants().OfType<DataGrid>().First(x => x.Name == "RosterGrid");
                    var p = grid.TranslatePoint(new Avalonia.Point(120, 60), win)!.Value;
                    for (int i = 0; i < 40; i++) { win.MouseWheel(p, new Avalonia.Vector(0, -1)); Settle(win); }
                    Shot(win, $"{page}-end-{at}");
                    Assert.True(shell.Offset.Y + shell.Viewport.Height >= shell.Extent.Height - 1, $"the wheel stops at {shell.Offset.Y:0} of {shell.Extent.Height - shell.Viewport.Height:0}");
                    Assert.Equal(s.HumanTeam.Roster.Count, grid.GetVisualDescendants().OfType<DataGridRow>().Count(r => r.IsVisible));
                }
                if (page == "College")
                {
                    var grid = win.GetVisualDescendants().OfType<DataGrid>().First(x => x.Name == "ProspectGrid");
                    var man = ((CollegeViewModel)vm.CurrentPage!).Prospects[0];
                    var said = grid.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible && t.Text == man.Program);
                    var right = said.TranslatePoint(new Avalonia.Point(said.Bounds.Width, 0), grid)!.Value.X;
                    Assert.True(right <= grid.Bounds.Width + 0.5 && !said.TextLayout.TextLines[0].HasCollapsed, $"{man.Program} is cut at {at}");
                    Assert.Contains(grid.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text?.StartsWith(man.Line) == true && !t.TextLayout.TextLines[0].HasCollapsed && t.TranslatePoint(new Point(t.Bounds.Width, 0), grid)!.Value.X <= grid.Bounds.Width);
                }
            }
            foreach (var page in new[] { "Home", "Board" })
            {
                vm.Navigate(page); Settle(win);
                if (page == "Home")
                    foreach (var row in win.GetVisualDescendants().OfType<ItemsControl>().First(x => x.Name == "StandRows").GetVisualDescendants().OfType<Grid>())
                    {
                        // Each cell ends before the next begins, and the name is whole.
                        var cells = row.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Text?.Length > 0).Select(t => (t, X: t.TranslatePoint(default, row)!.Value.X)).OrderBy(c => c.X).ToList();
                        for (int i = 1; i < cells.Count; i++) Assert.True(cells[i - 1].X + cells[i - 1].t.Bounds.Width <= cells[i].X + 0.5, $"{cells[i - 1].t.Text} runs into {cells[i].t.Text} at {at}");
                        var name = cells.Single(c => c.t.TextTrimming != Avalonia.Media.TextTrimming.None).t;
                        _out.WriteLine($"{at} {name.Text}: {name.Bounds.Width:0}{(name.TextLayout.TextLines[0].HasCollapsed ? ", cut" : "")}");
                        // At large text beside the assistant the longest may end in "…" (it has a tooltip), but never before 150 px.
                        Assert.True(!name.TextLayout.TextLines[0].HasCollapsed || k > 1 && name.Bounds.Width > 150, $"{name.Text} is cut at {at}");
                    }
                var inner = win.FindControl<ScrollViewer>("PageScroll")!.GetVisualDescendants().OfType<ScrollViewer>().First(x => x.IsEffectivelyVisible);
                for (int i = 1; i <= 5 && inner.Offset.Y + inner.Viewport.Height < inner.Extent.Height - 1; i++) { inner.Offset = new(0, inner.Offset.Y + inner.Viewport.Height * 0.9); Settle(win); Shot(win, $"{page}-down{i}-{at}"); }
            }
        }, w, h, k);
    }

    /// <summary>H512, every page the menu opens and every page under Standings, in every kind of job: never a list's bar beside the shell's.</summary>
    [AvaloniaTheory]
    [InlineData("nba")]
    [InlineData("college")]
    [InlineData("abroad")]
    public void No_page_scrolls_twice(string kind)
    {
        var s = kind == "nba" ? Nba(31, "BOS") : kind == "college" ? College(77, "Providence")
            : GameSession.NewGame(6, RealWorldData.NewWorld(6).Item2.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName == "Real Madrid").Id, savePath: null);
        while (s.Today < new DateOnly(2026, 12, 14)) { Answer(s); s.AdvanceDay(); }
        var twice = new List<string>();
        foreach (var (w, h, k) in Sizes) WithWindow(s, (win, vm) =>
        {
            var pages = vm.Nav.Where(n => n.IsVisible).Select(n => n.Name).Concat(new[] { MainViewModel.LeadersPage, MainViewModel.AwardsRacePage, MainViewModel.PlayoffRacePage, MainViewModel.PowerRankingsPage, MainViewModel.SeasonPreviewPage,
                MainViewModel.MilestonesPage, MainViewModel.BubbleWatchPage, MainViewModel.CollegeStandingsPage, MainViewModel.YearPage, "Rotation", "Squad" }).Append("Team").Distinct().Where(n => !vm.IsClosed(n)).ToList();
            foreach (var page in pages)
            {
                if (page == "Team") vm.ShowTeam(s.HumanTeam); else vm.Navigate(page);
                Settle(win);
                var shell = win.FindControl<ScrollViewer>("PageScroll")!;
                bool moves = shell.Extent.Height > shell.Viewport.Height + 0.5;
                int lists = win.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>().Count(b => b.IsEffectivelyVisible && b.Orientation == Avalonia.Layout.Orientation.Vertical && b.Maximum > b.Minimum + 0.5 && b.TemplatedParent != shell && shell.IsVisualAncestorOf(b));
                _out.WriteLine($"{kind} {w}-{k * 100:0} {page}: {vm.CurrentPage!.GetType().Name} shell {shell.Extent.Height:0} of {shell.Viewport.Height:0}, {lists} list bars");
                Shot(win, $"all-{kind}-{page.Replace(' ', '-')}-{w}-{k * 100:0}");
                if (moves && lists > 0 && page is not ("Inbox" or "Schedule & Results")) twice.Add($"{kind} {page} {w}-{k * 100:0}");   // a list over its detail, each with a bar of its own, needs the shell's height at large text
            }
        }, w, h, k);
        Assert.True(twice.Count == 0, string.Join("; ", twice));
    }

    [AvaloniaFact]
    public void One_scroll_bar_in_the_summer()
    {
        var s = Nba(31, "MIL");
        while (s.Phase != SessionPhase.Offseason) { Answer(s); s.AdvanceDay(); }
        int guard = 0; var seen = new HashSet<string>();
        while (s.Phase == SessionPhase.Offseason && guard++ < 12)
        {
            string phase = $"{s.Offseason?.Phase}";
            if (seen.Add(phase)) foreach (var (w, h, k) in Sizes) WithWindow(s, (win, vm) => { vm.Navigate("Offseason"); Settle(win); Shot(win, $"Summer-{phase}-{w}-{k * 100:0}"); Fits(win, $"Summer {phase} {w}-{k * 100:0}"); }, w, h, k);
            Answer(s); s.AdvanceOffseason();
        }
        Assert.True(seen.Count >= 2);
    }

    // ---- words

    /// <summary>H1031: your assistant's new job, and a coach in your own Hall, are one letter; another program's Hall is a headline.</summary>
    [Fact]
    public void Your_own_coaching_news_is_told_once()
    {
        var s = College(77, "Providence"); var c = s.World.College!;
        c.News.Clear(); int before = s.Inbox.Count;
        var other = c.Programs.First(t => t.Id != s.HumanTeam.Id);
        var hall = new List<(Team, LegacyInductee)> { (s.HumanTeam, new LegacyInductee { Name = "Old Coach" }), (other, new LegacyInductee { Name = "Their Coach" }) };
        s.PostCoachingLegacy(c, hall, new TreeBranch { Name = "Terrence Schmidt", Program = other.FullName, FromProgram = s.HumanTeam.FullName });
        foreach (var m in s.Inbox) _out.WriteLine($"{m.Category} {m.Title}");
        Assert.Single(s.Inbox, m => m.Title.Contains("Terrence Schmidt")); Assert.Single(s.Inbox, m => m.Title.Contains("Old Coach"));
        Assert.DoesNotContain(c.News, n => n.Item1.Contains("Terrence Schmidt") || n.Item1.Contains("Old Coach"));
        Assert.Single(c.News, n => n.Item1.Contains("Their Coach"));
        Assert.Equal(before + 2, s.Inbox.Count);
    }

    /// <summary>H719: the eve of the window's end is no "Latest" once it has shut.</summary>
    [Fact]
    public void A_shut_windows_eve_is_not_worth_reading()
    {
        var s = Nba(31, "MIL");
        InboxMessage Eve(DateOnly on) => new() { Id = 900_000, Date = on, Title = GameSession.WindowEveTitle, Body = "x", Category = "Transactions" };
        s.Inbox.Clear(); s.Inbox.Add(Eve(s.Today)); Assert.Single(Assistant.WorthReading(s));
        s.Inbox.Clear(); s.Inbox.Add(Eve(s.Today.AddDays(-1))); Assert.Single(Assistant.WorthReading(s));
        s.Inbox.Clear(); s.Inbox.Add(Eve(s.Today.AddDays(-2))); Assert.Empty(Assistant.WorthReading(s));
    }

    /// <summary>H703: the assistant's line between periods.</summary>
    [Theory]
    [InlineData(2, 4, "Halftime")]
    [InlineData(1, 2, "Halftime")]
    [InlineData(3, 4, "End of the 3rd quarter")]
    [InlineData(2, 2, "End of the 2nd half")]
    [InlineData(5, 4, "End of overtime")]
    [InlineData(6, 4, "End of overtime 2")]
    public void A_break_is_named_in_a_sentence(int ended, int periods, string said) => Assert.Equal(said, LiveGameViewModel.BreakSaid(ended, periods));

    [Fact]
    public void The_assistant_reads_a_game_at_halftime()
    {
        var s = Nba(31, "MIL"); var other = s.League.Teams.First(t => t != s.HumanTeam);
        var live = new Hardwood.Core.Engine.GameSimulator().StartLive(s.HumanTeam, other, Rules.College, 5);
        for (int i = 0; i < 70; i++) live.Step();
        Assert.StartsWith("Halftime: ", Assistant.LiveRead(live.Result, s.HumanTeam, "Halftime", "", false).Headline);
        Assert.StartsWith("Live, Q3 6:12: ", Assistant.LiveRead(live.Result, s.HumanTeam, "Q3", "6:12", false).Headline);
    }

    /// <summary>H1013: a mark is told only for a man whose career it can count, and never "nobody else" where a man's past isn't on record.</summary>
    [Fact]
    public void Marks_and_places_leave_out_the_men_whose_past_isnt_on_record()
    {
        var s = Nba(31, "MIL");
        var men = s.League.Teams.SelectMany(t => t.Roster).ToList();
        var gone = men.First(p => RealCareers.Unrecorded(p.Name)); var known = men.First(p => !RealCareers.Unrecorded(p.Name));
        Milestone Mark(Player p) => new() { PlayerId = p.Id, PlayerName = p.Name, Stat = "points", Threshold = 1000, Date = s.Today.AddDays(-365), Season = s.League.Season - 1 };
        Assert.False(s.RealMark(Mark(gone))); Assert.True(s.RealMark(Mark(known)));
        gone.TeamId = null; s.League.Teams.First(t => t.Roster.Contains(gone)).Roster.Remove(gone); Assert.False(s.RealMark(Mark(gone)));   // gone from every list: still not told
        s.League.Records.Milestones.Add(Mark(gone)); s.League.Records.Milestones.Add(Mark(known));
        Assert.Contains(known.Name, Assert.Single(s.League.Records.OnThisDay(s.Today, tells: s.RealMark).Where(m => m.Text.Contains("passed 1,000 career points"))).Text);
        // 5,000 points: a man missing from the top-100 list may have them (it stops at 6,938). 10,000: he can't.
        Assert.Equal("", s.PlaceOf(known.Id, "points", 5_000, Hardwood.Core.Season.MilestoneChase.Ledger.Top, null));
        Assert.NotEqual("", s.PlaceOf(known.Id, "points", 10_000, Hardwood.Core.Season.MilestoneChase.Ledger.Top, null));
    }

    /// <summary>H1016: a line never ends inside a number.</summary>
    [AvaloniaFact]
    public void Numbers_stay_whole_at_a_lines_end()
    {
        foreach (var (text, whole) in new[]
        {
            ("Watch: Owen Harper (16.2 a game)", "Watch: Owen Harper (1~6.2 a game)"), ("No. (16)", "No. (1~6)"), ("Fee: ($16.5M) now", "Fee: ($~16.5M) now"),
            ("Swing: -16", "Swing: -~16"), ("a well-16 b", "a well-16 b"), ("Lost, 20-16", "Lost, 20-16"), ("lowest (55)", "lowest (55)"), ("", ""),
        }) Assert.Equal(whole, WholeNumbers.Whole(text).Replace(WholeNumbers.Joiner, '~'));
        // On screen, however wide the line: no line ends in a digit with a digit after it.
        var t = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap, Text = "Watch: Owen Harper (16.2 a game)" };
        var win = new Window { Content = t, Width = 400, Height = 300 }; win.Show();
        for (int w = 60; w < 240; w += 3)
        {
            t.Width = w; Settle(win);
            foreach (var line in t.TextLayout.TextLines.SkipLast(1))
            {
                int end = line.FirstTextSourceIndex + line.Length;
                Assert.False(char.IsAsciiDigit(t.Text![end - 1]) && char.IsAsciiDigit(t.Text[end].Equals(WholeNumbers.Joiner) ? t.Text[end + 1] : t.Text[end]), $"cut at {w}");
            }
        }
        // The joiner takes no room and no other font: the line is as tall and as wide as without it.
        t.Width = double.NaN; Settle(win); var with = t.TextLayout;
        var bare = new Avalonia.Media.TextFormatting.TextLayout(t.Text!.Replace(WholeNumbers.Joiner.ToString(), ""), new Avalonia.Media.Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch), t.FontSize, null);
        Assert.Contains(WholeNumbers.Joiner, t.Text!);
        Assert.Equal(bare.Height, with.Height, 1); Assert.Equal(bare.Width, with.Width, 1);
        win.Close();
    }
}
