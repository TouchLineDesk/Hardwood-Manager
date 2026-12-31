using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Bug run B11: March's firsts on their day (H606), a disc on its own painted lane (H855), the playoffs on Home (K54), the title on
/// the Board (K70), and pages that put the board first at large text (H512, H738, H718, H953).</summary>
[Collection(SharedUiState.Name)]
public class BugRun11Tests
{
    private readonly ITestOutputHelper _out;
    public BugRun11Tests(ITestOutputHelper output) => _out = output;

    private static GameSession Nba(ulong seed, string club) => GameSession.NewGame(seed, RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == club).Id, savePath: null);
    private static GameSession College(ulong seed, string program) => GameSession.NewGame(seed, RealWorldData.NewWorld(seed).Item2.College!.Programs.First(t => t.City == program).Id, savePath: null);
    private static void Answer(GameSession s) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); if (s.CallUpStopDue) s.ConfirmCallUp(); }
    private static readonly (double W, double H, double Scale)[] Sizes = { (1480, 900, 1), (1280, 800, 1), (1280, 800, 1.3) };

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is not { Length: > 0 } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"b11-{name}.png"));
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
    private static T Named<T>(Window w, string name) where T : Control => w.GetVisualDescendants().OfType<T>().First(x => x.Name == name);
    private static double Top(Control c, Visual of) => c.TranslatePoint(default, of)!.Value.Y;

    /// <summary>H606: Duke won the final on Apr 5 and heard of "Your first national title" on May 6; Creighton's first bid came five days after
    /// Selection Sunday. H738, H718: the show and the weekend's board come before the tiles.</summary>
    [AvaloniaFact]
    public void March_tells_your_firsts_on_the_day()
    {
        var s = College(31, "Kentucky"); var c = s.World.College!;
        foreach (var p in s.HumanTeam.Roster) foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = Math.Max(p.Attributes[a], 17);
        DateOnly picked = default, won = default;
        int guard = 0;
        while (guard++ < 260 && !(won != default && s.Today > won.AddDays(1)))
        {
            Answer(s); var day = s.Today; s.AdvanceDay();
            if (picked == default && c.Season.Selected) { picked = day; March(s, "Selection Sunday", "sunday"); }
            if (won == default && c.Season.ChampionId != null) { won = day; Assert.Equal(s.HumanTeam.Id, c.Season.ChampionId); March(s, "Final Four", "four"); }
        }
        foreach (var m in s.MyCoachBook.Milestones) _out.WriteLine($"{m.Date} {m.Text}");
        _out.WriteLine($"picked {picked}, won {won}");
        Assert.Equal(picked, s.MyCoachBook.Milestones.Single(m => m.Key == "bid-1").Date);
        Assert.Equal(won, s.MyCoachBook.Milestones.Single(m => m.Key == "title-1").Date);
        Assert.Single(s.Inbox, m => m.Title == "Your first national title"); Assert.Single(s.Inbox, m => m.Title == "Your first NCAA tournament");
    }

    private void March(GameSession s, string view, string shot)
    {
        foreach (var (w, h, k) in Sizes) WithWindow(s, (win, vm) =>
        {
            vm.Navigate("College"); Settle(win);
            var page = (CollegeViewModel)vm.CurrentPage!;
            var tabs = Named<TabControl>(win, "CollegeTabs"); tabs.SelectedItem = tabs.Items.OfType<TabItem>().First(i => Equals(i.Header, "March Madness")); Settle(win);
            page.BracketView = page.BracketViews.First(v => v == view); Settle(win); Shot(win, $"{shot}-{w}-{k * 100:0}");
            var strip = Named<StatStrip>(win, "MarchStrip"); var views = Named<ListBox>(win, "BracketTabs");
            Control board = view == "Final Four" ? win.GetVisualDescendants().OfType<FinalFourBoardView>().First() : win.GetVisualDescendants().OfType<SelectionShowView>().First(x => x.IsEffectivelyVisible);
            _out.WriteLine($"{view} {w}-{k * 100:0}: board at {Top(board, win):0}, tiles at {Top(strip, win):0}");
            Assert.True(Top(views, win) < Top(board, win) && Top(board, win) < Top(strip, win));
            Assert.True(Top(board, win) < h * 0.55, $"the board starts at {Top(board, win):0} of {h}");
        }, w, h, k);
    }

    /// <summary>H855: Atlanta's red disc on Atlanta's red lane was a ring and a number.</summary>
    [AvaloniaFact]
    public void A_home_disc_stands_out_on_its_own_lane()
    {
        var (league, world) = RealWorldData.NewWorld(2026);
        var lost = new List<string>();
        foreach (var t in league.Teams)
        {
            var dress = ArenaDress.ForPro(t, league.Teams.First(x => x != t), "NBA"); var kit = LiveGameViewModel.HomeKits(t.PrimaryColor, t.SecondaryColor).Kit;
            if (MatchCourt.LostOnLane(dress, kit)) lost.Add(t.Abbreviation);
            // H604: the home side is dark and the away side white, whatever the club's colours.
            Assert.True(ThemeService.Contrast(kit, Color.Parse("#F2F4F8")) >= 2.2, $"{t.FullName} looks like the away side");
        }
        foreach (var t in world.Competitions.SelectMany(x => x.Clubs).Concat(world.College!.Programs))
            Assert.True(ThemeService.Contrast(LiveGameViewModel.HomeKits(t.PrimaryColor, t.SecondaryColor).Kit, Color.Parse("#F2F4F8")) >= 2.2, $"{t.FullName} looks like the away side: {t.PrimaryColor} {t.SecondaryColor}");
        _out.WriteLine(string.Join(" ", lost));
        Assert.Contains("ATL", lost); Assert.True(lost.Count < league.Teams.Count);

        var home = league.Teams.First(t => t.Abbreviation == "ATL"); var away = league.Teams.First(t => t.Abbreviation == "MIL");
        var who = home.Roster.Take(5).Concat(away.Roster.Take(5)).ToArray(); var at = new Spot[10];
        for (int i = 0; i < 5; i++) { at[i] = new Spot(i < 2 ? 6 + i * 7 : 20 + i * 12, 25); at[5 + i] = new Spot(24 + i * 12, 38); }
        var (kitH, trimH) = LiveGameViewModel.HomeKits(home.PrimaryColor, home.SecondaryColor);
        var court = new MatchCourt
        {
            Width = 1160, Height = 760, Dress = ArenaDress.ForPro(home, away, "NBA"), HomeKit = kitH, HomeTrim = trimH, AwayKit = Color.Parse("#F2F4F8"), AwayTrim = Color.Parse(away.PrimaryColor),
            Frame = new(at, new double[10], new bool[10], new Spot(60, 40), 0, 0, 600, 0, 0, "", false, null, 0, true, who),
        };
        var w = new Window { Width = 1160, Height = 760, Content = court }; w.Show();
        try
        {
            Shot(w, "atlanta");
            var (scale, o) = MatchCourt.Fit(new Size(1160, 760), court.Reserve); double r = Math.Max(7, scale * 1.05);
            for (int i = 0; i < 3; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); court.InvalidateVisual(); w.CaptureRenderedFrame()?.Dispose(); }
            using var f = w.CaptureRenderedFrame()!; using var buf = f.Lock();
            var px = new byte[4]; int x = (int)Math.Round(o.X + at[0].X * scale), y = (int)Math.Round(o.Y + at[0].Y * scale - r * 1.16);
            System.Runtime.InteropServices.Marshal.Copy(buf.Address + y * buf.RowBytes + x * 4, px, 0, 4);
            Assert.True(px[0] + px[1] + px[2] > 480, $"no ring round him on his lane: {px[0]} {px[1]} {px[2]}");
        }
        finally { w.Close(); }
    }

    /// <summary>H512: the Inbox and the Schedule fit the window, each list with its own bar. H953: the week keeps its size.</summary>
    [AvaloniaFact]
    public void The_inbox_the_schedule_and_the_week_at_large_text()
    {
        var s = Nba(77, "BOS");
        while (s.Today < new DateOnly(2027, 1, 5)) { Answer(s); s.AdvanceDay(); }
        foreach (var (w, h, k) in Sizes.Append((1280, 720, 1.3)).Append((1100, 700, 1.3))) WithWindow(s, (win, vm) =>
        {
            bool tiny = w < 1200;   // the smallest window: the shell may scroll, but nothing may be out of its reach
            string at = $"{w}x{h}-{k * 100:0}"; var shell = Named<ScrollViewer>(win, "PageScroll");
            vm.Navigate("Inbox"); Settle(win); Shot(win, $"inbox-{at}");
            var list = Named<ListBox>(win, "InboxList"); var reader = Named<Border>(win, "ReaderPanel");
            _out.WriteLine($"{at} inbox list {list.Bounds.Height:0}, reader {reader.Bounds.Height:0}");
            void Reached(Control c) { double end = c.TranslatePoint(new Point(0, c.Bounds.Height), (Visual)shell.Content!)!.Value.Y; Assert.True(end <= shell.Extent.Height + 0.5, $"{at}: {c.Name} ends at {end:0} of {shell.Extent.Height:0}"); }
            Assert.True(Named<TextBlock>(win, "InboxHeadline").TextLayout.TextLines.Count <= 2, $"{at}: the headline is squeezed");   // H1067
            Assert.True(tiny || shell.Extent.Height <= shell.Viewport.Height + 0.5); Reached(reader); Assert.True(list.Bounds.Height >= 60 && (tiny || h < 800 || list.Bounds.Height >= 110) && reader.Bounds.Height >= 90, $"{at}: list {list.Bounds.Height:0}, reader {reader.Bounds.Height:0}");
            vm.Navigate("Schedule & Results"); Settle(win); Shot(win, $"schedule-{at}");
            var tiles = Named<ListBox>(win, "GameTiles"); var side = Named<ScrollViewer>(win, "SideScroll");
            _out.WriteLine($"{at} tiles {tiles.Bounds.Height:0}, side {side.Bounds.Height:0} to {Top(side, win) + side.Bounds.Height * k:0}");
            Assert.True(tiny || shell.Extent.Height <= shell.Viewport.Height + 0.5); Reached(side); Reached(tiles); Assert.True(tiles.Bounds.Height >= 128, $"{at}: tiles {tiles.Bounds.Height:0}"); Assert.True(side.Bounds.Height >= 100);
            vm.Navigate("Staff & Training"); Settle(win);
            var staff = (StaffViewModel)vm.CurrentPage!;
            var tabs = win.GetVisualDescendants().OfType<TabControl>().First(t => t.Items.OfType<TabItem>().Any(i => Equals(i.Header, "Training plan"))); tabs.SelectedItem = tabs.Items.OfType<TabItem>().First(i => Equals(i.Header, "Training plan")); Settle(win);
            foreach (bool his in new[] { true, false })
            {
                staff.DelegateTraining = his; Settle(win);
                Assert.Equal(his ? "Your development coach plans training" : "You plan training", Named<TextBlock>(win, "PlannerTitle").Text);
            }
            Named<ScrollViewer>(win, "WeekScroll").BringIntoView(); Settle(win); Shot(win, $"week-{at}");
            Assert.InRange(Named<Viewbox>(win, "WeekBox").Bounds.Width, StaffView.WeekLeast - 0.5, StaffView.WeekDrawn + 0.5);
        }, w, h, k);
    }

    /// <summary>K54: Home had no next-game card in the whole NBA playoffs. K70: the Board named two cups and not the NBA title. H568: a month after the World
    /// Cup the International page says who won it.</summary>
    [AvaloniaFact]
    public void A_champion_sees_his_series_on_home_and_his_title_on_the_board()
    {
        var s = Nba(31, "BOS");
        foreach (var p in s.HumanTeam.Roster) foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = Math.Max(p.Attributes[a], 16);
        bool eve = false, review = false;
        for (int n = 0; n < 460 && s.Today < new DateOnly(2027, 10, 14); n++)
        {
            Answer(s);
            if (!eve && s.Phase == SessionPhase.Postseason)
            {
                eve = true;
                foreach (var (w, h, k) in Sizes) WithWindow(s, (win, vm) =>
                {
                    vm.Navigate("Home"); Settle(win); Shot(win, $"eve-{w}-{k * 100:0}");
                    Assert.True(Named<Border>(win, "NextPanel").IsEffectivelyVisible);
                    var home = (HomeViewModel)vm.CurrentPage!; var next = s.NextClubGame!;
                    Assert.Contains(next.Opponent.FullName, home.NextTitle); Assert.Contains("Game 1 of", Named<TextBlock>(win, "GameTag").Text); Assert.Contains("series 0-0", home.GameTag);
                }, w, h, k);
            }
            if (!review && s.Phase == SessionPhase.Offseason)
            {
                review = true;
                Assert.Contains("NBA champions", s.SeasonHonours());
                WithWindow(s, (win, vm) => { vm.Navigate("Board"); Settle(win); Shot(win, "title"); Assert.StartsWith("You won the NBA title", ((BoardViewModel)vm.CurrentPage!).BoardLine); }, 1480, 900, 1);
            }
            if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay();
        }
        Assert.True(eve && review);
        WithWindow(s, (win, vm) => { vm.Navigate("International"); Settle(win); Assert.StartsWith("FIBA Basketball World Cup 2027", Named<TextBlock>(win, "CeremonyTitleText").Text); }, 1480, 900, 1);
    }

    /// <summary>K62: level after four quarters and won in overtime: "THE DIFFERENCE: A 38-27 first quarter".</summary>
    [Fact]
    public void Overtime_is_the_difference_in_an_overtime_game()
    {
        var (league, _) = RealWorldData.NewWorld(5); var sim = new GameSimulator(EngineConfig.Default);
        int seen = 0;
        for (ulong i = 1; i < 400 && seen < 3; i++)
        {
            var r = sim.Simulate(league.Teams[0], league.Teams[1], Rules.Nba, i); var note = GameNightViewModel.Difference(r)!;
            if (r.Overtimes == 0) { Assert.DoesNotContain("overtime", note.Head); continue; }
            seen++; _out.WriteLine(note.Head); Assert.Contains("overtime", note.Head);
        }
        Assert.Equal(3, seen);
    }
}
