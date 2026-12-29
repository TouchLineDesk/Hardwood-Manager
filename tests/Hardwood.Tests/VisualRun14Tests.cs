using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Visual run V14 (`danny-campus-dec24`, slice 3): a pro club's block shows what the save says, changes nothing, and approves by the Board page's own rules.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun14Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun14Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static GameSession Pro(Func<GameSession, Team>? pick = null, ulong seed = 31)
    {
        var probe = GameSession.NewGame(seed, 1, null);
        return pick == null ? probe : GameSession.NewGame(seed, pick(probe).Id, null);
    }

    /// <summary>Every kind of block, by day and by night, draws without a fault; and every club of the world does.</summary>
    [AvaloniaFact]
    public void Every_block_draws()
    {
        var s = Pro(); int n = 0;
        void Draw(string name, BlockRead r, bool night)
        {
            using var bmp = new RenderTargetBitmap(new PixelSize(1480, 690)); using (var g = bmp.CreateDrawingContext()) BlockPainter.Paint(g, r, night); n++;
            if (Dir is { } dir) { Directory.CreateDirectory(dir); bmp.Save(Path.Combine(dir, $"block-{name}.png")); }
        }
        var d = s.BlockOf(s.HumanTeam) with { Time = CampusTime.Green, Works = Array.Empty<BlockWork>(), Dated = Array.Empty<FacilityKind>() };
        for (int l = 1; l <= 5; l++) Draw($"level{l}", d with { Arena = l, Practice = l, Medical = l, Town = l switch { 1 => BlockTown.Village, 2 => BlockTown.Town, 3 => BlockTown.Downtown, _ => BlockTown.City }, Seats = new[] { 0, 2500, 5000, 9000, 17000, 19000 }[l] }, false);
        Draw("night", d with { Arena = 4, Practice = 4, Medical = 4, NextFill = 1, Tonight = true, Trucks = 3 }, true); Draw("town-night", d with { Arena = 2, Practice = 2, Medical = 1, Seats = 3000, Town = BlockTown.Town, NextFill = .8 }, true);
        BlockWork New(double p, int left) => new(FacilityKind.NewArena, 5, false, p, left, 19400);
        Draw("site-early", d with { Arena = 2, Works = new[] { New(.2, 3) } }, false); Draw("site-late", d with { Arena = 2, Works = new[] { New(.85, 1) }, Time = CampusTime.Winter }, false);
        Draw("moved-across", d with { Arena = 5, ArenasBuilt = 1, Statues = 2 }, false); Draw("moved-back", d with { Arena = 5, ArenasBuilt = 2 }, true);
        Draw("up", d with { Arena = 3, Practice = 2, Medical = 2, Moved = 1, Seats = 11000, Town = BlockTown.Downtown }, false); Draw("down", d with { Arena = 3, Moved = -1, Town = BlockTown.Downtown, Dated = new[] { FacilityKind.Arena, FacilityKind.Practice, FacilityKind.Medical } }, false);
        Draw("works", d with { Arena = 3, Practice = 3, Medical = 2, Works = new[] { new BlockWork(FacilityKind.Practice, 4, false, .5, 1, 0), new BlockWork(FacilityKind.Medical, 3, false, .7, 1, 0), new BlockWork(FacilityKind.Arena, 4, false, .6, 1, 0) }, Time = CampusTime.Fall }, false);
        var clubs = s.League.Teams.Concat(s.World.Clubs).Where(s.HasBlock).Distinct().ToList(); Assert.True(clubs.Count > 200, $"{clubs.Count}");
        foreach (var t in clubs)
        {
            var r = s.BlockOf(t); Assert.True(r.Banners.Count <= 4); Assert.NotEqual("", r.League); Assert.NotEqual("", r.ArenaName);
            using var bmp = new RenderTargetBitmap(new PixelSize(148, 69)); using var g = bmp.CreateDrawingContext(); BlockPainter.Paint(g, r, t.Id % 2 == 0);
        }
        _out.WriteLine($"{n} pictures and {clubs.Count} clubs");
    }

    /// <summary>Reading any club's block sets up nobody's books and moves no result: two careers, one with two blocks read every day, stay the same.</summary>
    [Fact]
    public void Looking_at_a_block_changes_nothing()
    {
        var a = Pro(); var b = Pro(); var other = a.World.Clubs.First(t => a.HasBlock(t) && !t.Money.Facilities.Ready || a.PyramidLevelOf(t) == 3); bool ready = other.Money.Facilities.Ready; int building = other.Money.Facilities.Building.Count;
        while (a.Today < new DateOnly(2026, 11, 20)) { foreach (var t in new[] { a.HumanTeam, other }) a.BlockOf(t); a.AdvanceDay(); b.AdvanceDay(); }
        Assert.Equal(ready, other.Money.Facilities.Ready); Assert.Equal(building, other.Money.Facilities.Building.Count);
        static string All(GameSession s) => string.Join(";", s.League.Teams.Select(t => s.RecordOf(t)).Select(r => $"{r.Team.Id} {r.Wins}-{r.Losses} {r.PointsFor}")) + string.Join(";", s.World.Competitions.SelectMany(c => c.Season.Fixtures).Where(f => f.Played).Select(f => $"{f.HomeId}-{f.AwayId} {f.WinnerId}"));
        Assert.Equal(All(b), All(a)); Assert.True(a.RecordOf(a.HumanTeam).Wins + a.RecordOf(a.HumanTeam).Losses > 5);
    }

    [Fact]
    public void The_place_follows_the_league_and_the_weather_the_country()
    {
        Assert.Equal(new[] { BlockTown.City, BlockTown.Downtown, BlockTown.Town, BlockTown.Village, BlockTown.Village }, new[] { 1, 2, 3, 4, 5 }.Select(l => BlockRead.TownOf(l, 9000)));
        Assert.Equal(BlockTown.City, BlockRead.TownOf(0, 15000)); Assert.Equal(BlockTown.Village, BlockRead.TownOf(0, 1800));
        var jan = new DateOnly(2027, 1, 10); Assert.Equal(CampusTime.Winter, BlockRead.TimeOf(jan, "MA", "")); Assert.Equal(CampusTime.Green, BlockRead.TimeOf(jan, "FL", "")); Assert.Equal(CampusTime.Winter, BlockRead.TimeOf(jan, null, "Lithuania")); Assert.Equal(CampusTime.Green, BlockRead.TimeOf(jan, null, "Australia"));
        // One summer's work from July to July; a new arena over three.
        Assert.Equal(.12, BlockRead.ProgressOn(new(2026, 7, 2), 1, 1)); Assert.InRange(BlockRead.ProgressOn(new(2027, 1, 1), 1, 1), .45, .55); Assert.Equal(.92, BlockRead.ProgressOn(new(2027, 6, 30), 1, 1));
        // The books close in June: a project approved then has only begun, and one with two summers left doesn't run ahead and back.
        Assert.Equal(.12, BlockRead.ProgressOn(new(2027, 6, 15), 1, 1, closed: true)); Assert.Equal(BlockRead.ProgressOn(new(2027, 7, 1), 2, 3), BlockRead.ProgressOn(new(2027, 6, 30), 2, 3, closed: true)); Assert.True(BlockRead.ProgressOn(new(2027, 6, 14), 3, 3) <= BlockRead.ProgressOn(new(2027, 6, 15), 2, 3, closed: true));
        double last = 0; foreach (var (day, left) in new[] { (new DateOnly(2026, 10, 1), 3), (new(2027, 6, 1), 3), (new(2027, 8, 1), 2), (new(2028, 8, 1), 1), (new(2029, 5, 1), 1) }) { double p = BlockRead.ProgressOn(day, left, 3); Assert.True(p > last, $"{day}"); last = p; }
    }

    /// <summary>The save's own state shows: levels, dated buildings, work under way, the arena's move across the street, going up and going down.</summary>
    [Fact]
    public void The_block_reads_the_books()
    {
        var s = Pro(); var t = s.HumanTeam; var f = s.MyFacilities; Assert.True(f.Ready);
        f.Practice.Level = 4; f.Practice.Age = 0; f.Medical.Level = 2; f.Medical.Age = Franchise.Lifespan(FacilityKind.Medical, 2); f.Arena.Level = 3; f.Arena.Age = 0; f.Building.Clear();
        var r = s.BlockOf(t); Assert.True(r.Known); Assert.Equal((4, 2, 3), (r.Practice, r.Medical, r.Arena)); Assert.Equal(new[] { FacilityKind.Medical }, r.Dated); Assert.Null(r.NewArena); Assert.Equal(0, r.Moved); Assert.Equal(BlockTown.City, r.Town);
        Assert.Equal(s.MyGames().First(g => !g.Played && g.Home && !g.Neutral).Date, r.Next!.Date); Assert.Equal(FanCulture.Fill(t.Money.FanBase, s.MyFanMood()!.Value), r.Fill);
        f.Building.Add(new FacilityProject { Kind = FacilityKind.NewArena, ToLevel = 5, SeasonsLeft = 2, Instalments = 3, Capacity = 19400 }); r = s.BlockOf(t); Assert.Equal((2, 19400), (r.NewArena!.SummersLeft, r.NewArena.Seats)); Assert.InRange(r.NewArena.Progress, .33, .67);
        var was = BlockPainter.BlockOf(r, BlockSpot.Arena); var lot = BlockPainter.BlockOf(r, BlockSpot.Site); f.Building.Clear(); f.ArenasBuilt++; r = s.BlockOf(t); var now = BlockPainter.BlockOf(r, BlockSpot.Arena); Assert.True(now.Y < was.Y); Assert.InRange(now.X + now.W / 2, lot.X, lot.X + lot.W);
        (t.Money.SeasonsAtLevel, t.Money.ParachuteYears) = (0, 0); Assert.Equal(1, s.BlockOf(t).Moved); t.Money.ParachuteYears = 2; Assert.Equal(-1, s.BlockOf(t).Moved); t.Money.SeasonsAtLevel = 1; Assert.Equal(0, s.BlockOf(t).Moved);
        Assert.False(s.HasBlock(s.World.College!.Programs[0]));
        // A club that has gone down keeps its building's name.
        string name = r.ArenaName; s.League.Teams.Remove(t); Assert.Equal(name, s.BlockOf(t).ArenaName); Assert.Equal("TD Garden", name);
    }

    [Fact]
    public void Every_building_can_be_clicked_and_its_card_stays_off_it()
    {
        var s = Pro(); var read = s.BlockOf(s.HumanTeam); double k = CampusView.CardOverMin / PlacePainter.W, w = 302 / k;
        foreach (int built in new[] { 0, 1 }) foreach (int seats in new[] { 2500, 6000, 18000 }) for (int l = 1; l <= 5; l++) foreach (double up in new[] { .12, .92 })
        {
            var r = read with { Arena = l, Practice = l, Medical = l, Seats = seats, ArenasBuilt = built, Works = new[] { new BlockWork(FacilityKind.NewArena, 5, false, up, 2, 19000) } };
            foreach (var spot in Enum.GetValues<BlockSpot>())
            {
                var b = BlockPainter.BlockOf(r, spot); Assert.Equal(spot, BlockPainter.At(r, b.Top));
                foreach (var p in b.Outline) { Assert.InRange(p.X, 0, PlacePainter.W); Assert.InRange(p.Y, 0, PlacePainter.H); }
                double left = b.Outline.Min(p => p.X), right = b.Outline.Max(p => p.X); Assert.True(spot is BlockSpot.Practice or BlockSpot.Medical ? left > w : right < PlacePainter.W - w, $"{spot} {l}: {left:0}-{right:0}");
            }
        }
        Assert.Null(BlockPainter.At(read, new Point(5, 5))); var empty = read with { Works = Array.Empty<BlockWork>() }; var site = BlockPainter.BlockOf(empty, BlockSpot.Site); Assert.Null(BlockPainter.At(empty, PlacePainter.Ip(site.X + 3, site.Y + site.D, .3)));
    }

    private static void Ui(GameSession s, Action<MainViewModel, MainWindow, Action> run)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; BlockMap.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false }); MainWindow? w = null;
        void Settle() { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } w!.CaptureRenderedFrame()?.Dispose(); }
        try { var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 960 }; w.Show(); vm.AttachSession(s); run(vm, w, Settle); Assert.Null(BlockMap.LastRenderError); }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
    private static void Shoot(MainWindow w, string name) { if (Dir is not { } dir) return; Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Dispose(); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name + ".png")); }

    /// <summary>Two proposals the owner can fund, and one he can't.</summary>
    internal static void Offer(GameSession s)
    {
        var m = s.HumanTeam.Money; var f = s.MyFacilities; f.Building.Clear(); f.Proposals.Clear(); m.Balance = Franchise.Reserve(s.HumanTeam) + 100_000_000;
        f.Practice.Level = Math.Min(4, f.Practice.Level); f.Proposals.Add(new() { Kind = FacilityKind.Practice, ToLevel = f.Practice.Level + 1, Cost = 60_000_000, SeasonsLeft = 1, Season = s.League.Season });
        f.Proposals.Add(new() { Kind = FacilityKind.Medical, ToLevel = f.Medical.Level, Renewal = true, Cost = 20_000_000, SeasonsLeft = 1, Season = s.League.Season });
        f.Proposals.Add(new() { Kind = FacilityKind.NewArena, ToLevel = 5, Cost = 640_000_000, SeasonsLeft = 3, Instalments = 3, Capacity = 19600, Season = s.League.Season });
    }

    /// <summary>The page: the Board's second view, a click opens a card, and Approve does what the Board page's Approve does.</summary>
    [AvaloniaFact]
    public void The_block_page_shows_the_save_and_approves()
    {
        var s = Pro(); var twin = Pro(); Offer(s); Offer(twin);
        Ui(s, (vm, w, settle) =>
        {
            vm.Navigate("Board"); settle(); var board = Assert.IsType<BoardViewModel>(vm.CurrentPage); Assert.Equal(2, board.ViewTabs.Count); board.ViewTabs[1].Go.Execute(null); settle();
            var page = Assert.IsType<BlockViewModel>(vm.CurrentPage); Assert.True(vm.Nav.First(n => n.Name == "Board").IsActive); Assert.False(vm.Nav.First(n => n.Name == MainViewModel.BlockPage).IsVisible);
            var view = w.GetVisualDescendants().OfType<BlockView>().Last(v => ReferenceEquals(v.DataContext, page)); var map = view.GetVisualDescendants().OfType<BlockMap>().Single(); var card = view.GetVisualDescendants().OfType<Border>().First(b => b.Name == "BlockCard");
            bool Says(string text) => view.GetVisualDescendants().OfType<TextBlock>().Any(b => b.IsEffectivelyVisible && b.Text?.Contains(text, StringComparison.Ordinal) == true);
            Assert.True(map.Painted > 0); Assert.False(card.IsVisible); int painted = map.Painted;
            var at = BlockPainter.BlockOf(page.Read!, BlockSpot.Practice).Top; double k = map.Bounds.Width / PlacePainter.W; var p = map.TranslatePoint(new Point(at.X * k, (at.Y + 20) * k), w)!.Value;
            w.MouseMove(p); w.MouseDown(p, MouseButton.Left); w.MouseUp(p, MouseButton.Left); settle(); Assert.Equal(BlockSpot.Practice, page.Picked); Assert.True(card.IsVisible); Assert.Equal(painted, map.Painted); Assert.Equal(Avalonia.Layout.HorizontalAlignment.Left, card.HorizontalAlignment);
            var f = s.MyFacilities; Assert.True(Says($"Level {f.Practice.Level} of 5")); Assert.True(Says("Approve")); Shoot(w, "v14-page-1480");
            var offer = Assert.Single(page.Offers); Assert.True(offer.CanApprove, offer.Reason); Assert.Null(twin.ApproveFacility(0)); offer.Approve.Execute(null); settle();
            Assert.Equal(twin.HumanTeam.Money.Balance, s.HumanTeam.Money.Balance); Assert.Equal(twin.MyFacilities.Proposals.Select(x => x.Kind), f.Proposals.Select(x => x.Kind)); Assert.True(f.IsBuilding(FacilityKind.Practice)); Assert.True(Says("Approved: ")); Assert.True(map.Painted > painted); Assert.NotNull(page.Read!.WorkOn(FacilityKind.Practice)); Assert.Empty(page.Offers);
            // An old card's button can't approve something else.
            long bank = s.HumanTeam.Money.Balance; offer.Approve.Execute(null); Assert.Equal(bank, s.HumanTeam.Money.Balance); Assert.Contains("gone", page.Reply);
            // A new arena, too dear, then on its way; and the pages at the other sizes.
            s.HumanTeam.Money.Balance = 0; f.Proposals.Add(new() { Kind = FacilityKind.NewArena, ToLevel = 5, Cost = 640_000_000, SeasonsLeft = 3, Instalments = 3, Capacity = 19600 }); page.Refresh(); page.Picked = BlockSpot.Site; settle(); Assert.False(Assert.Single(page.Offers).CanApprove); Assert.True(Says("Nothing going up"));
            f.Proposals.Clear(); f.Building.Add(new() { Kind = FacilityKind.NewArena, ToLevel = 5, Cost = 640_000_000, SeasonsLeft = 2, Instalments = 3, Capacity = 19600 }); page.Refresh(); settle(); Assert.True(Says("19,600 seats, opening in 2 summers")); Assert.Contains("across the street", page.Headline);
            foreach (var (width, scale) in new[] { (1280.0, 1.0), (1280, 1.3) }) { w.ApplyScale(scale); w.Width = width; settle(); Shoot(w, $"v14-page-{width:0}-{scale * 100:0}"); if (Grid.GetRow(card) == 1) Assert.True(card.Bounds.Top >= map.Bounds.Height); }
        });
    }

    /// <summary>Another club's block opens from its page, shows what is there, offers nothing, and Back returns; a college coach and a man out of work have none of their own.</summary>
    [AvaloniaFact]
    public void Another_clubs_block_can_be_visited()
    {
        var s = Pro();
        Ui(s, (vm, w, settle) =>
        {
            var rival = s.MyGames().First(g => !g.Played && !g.Home && !g.Neutral).Opponent; vm.ShowTeam(rival); settle(); var team = Assert.IsType<TeamViewModel>(vm.CurrentPage); Assert.True(team.HasBlock); Assert.False(team.HasCampus); team.SeeBlockCommand.Execute(null); settle();
            var page = Assert.IsType<BlockViewModel>(vm.CurrentPage); Assert.True(page.Visiting); Assert.Equal(rival.FullName, page.PageName); Assert.Contains("You play here", page.NextLine); foreach (var place in page.Places.ToList()) { place.Go.Execute(null); settle(); Assert.Empty(page.Offers); } Assert.DoesNotContain(page.Places, x => x.Label == "New arena"); Shoot(w, "v14-visit");
            page.BackCommand.Execute(null); Assert.Same(team, vm.CurrentPage);
            vm.ShowBlock(s.HumanTeam); Assert.True(Assert.IsType<BlockViewModel>(vm.CurrentPage).Own); Assert.Contains(MainViewModel.BlockPage, MainViewModel.ClosedOutOfWork);
            foreach (var t in s.World.Clubs.Where(s.HasBlock).GroupBy(t => s.World.LeagueOf(t)!.Key).Select(g => g.First())) { vm.ShowBlock(t); Assert.True(((BlockViewModel)vm.CurrentPage!).IsOpen); }
        });
        var college = GameSession.NewGame(31, s.World.College!.Programs[0].Id, null);
        Ui(college, (vm, w, settle) => { vm.Navigate(MainViewModel.BlockPage); settle(); var page = Assert.IsType<BlockViewModel>(vm.CurrentPage); Assert.False(page.IsOpen); Assert.Null(page.Read); });
    }

    /// <summary>The playoffs: the next home game comes from the series, its house is full, and the rival's block has the away game.</summary>
    [AvaloniaFact]
    public void The_playoffs_are_on_the_block()
    {
        var s = Pro(p => p.League.Teams.MaxBy(t => t.Roster.Select(x => (double)x.CurrentAbility).OrderByDescending(x => x).Take(8).Sum())!); int home = 0, away = 0;
        while (s.Phase is SessionPhase.Preseason or SessionPhase.RegularSeason) { s.Job.Confidence = 90; s.AdvanceDay(); }
        Ui(s, (vm, w, settle) =>
        {
            for (int i = 0; i < 40 && s.Phase == SessionPhase.Postseason && (home == 0 || away == 0); i++)
            {
                if (s.NextClubGame is { } g && g.Date == s.Today && g.Group == ScheduleFilter.Playoffs)
                {
                    var r = s.BlockOf(g.Home ? s.HumanTeam : g.Opponent); Assert.True(r.Tonight); Assert.Equal(1, r.NextFill); Assert.Equal(3, r.Trucks);
                    if (g.Home) { home++; vm.Navigate(MainViewModel.BlockPage); var page = (BlockViewModel)vm.CurrentPage!; Assert.True(page.Night); Assert.StartsWith("Tonight: ", page.NextLine); settle(); Shoot(w, "v14-playoffs"); } else { away++; vm.ShowBlock(g.Opponent); Assert.StartsWith("You play here tonight", ((BlockViewModel)vm.CurrentPage!).NextLine); }
                }
                s.Job.Confidence = 90; s.AdvanceDay();
            }
        });
        Assert.True(home > 0 && away > 0, $"{home} at home, {away} away");
    }

    /// <summary>Opt-in: <c>HW_BLOCK=3:4</c> (a US tier and how many seasons) with HW_SCREENSHOT_DIR plays them with the tier's strongest club, approves what the front office proposes, and pictures the block each January and July.</summary>
    [AvaloniaFact]
    public void Years_on_the_block()
    {
        if (Dir is not { } dir || Environment.GetEnvironmentVariable("HW_BLOCK") is not { Length: > 0 } what) return; Directory.CreateDirectory(dir); var bits = what.Split(':'); int tier = int.Parse(bits[0]), years = int.Parse(bits[1]);
        double Best(Team t) => t.Roster.Select(p => (double)p.CurrentAbility).OrderByDescending(x => x).Take(8).Sum();
        var s = Pro(p => tier == 1 ? p.League.Teams.MaxBy(Best)! : p.World.Clubs.Where(t => p.PyramidLevelOf(t) == tier).MaxBy(Best)!); s.Job.Confidence = 100; var seen = new HashSet<string>(); var end = new DateOnly(2026 + years, 10, 1);
        while (s.Today < end && s.Employed)
        {
            foreach (var x in s.MyFacilities.Proposals.ToList()) _out.WriteLine($"{s.Today:yyyy-MM-dd} {Franchise.Describe(x)}: {s.ApproveFacility(s.MyFacilities.Proposals.IndexOf(x)) ?? "approved"}");
            foreach (int m in new[] { 1, 7 }) if (s.Today.Month == m && s.Today.Day >= 15 && seen.Add($"{s.Today.Year}-{m}"))
            {
                var r = s.BlockOf(s.HumanTeam); using var bmp = new RenderTargetBitmap(new PixelSize(2960, 1380)); using (var g = bmp.CreateDrawingContext()) using (g.PushTransform(Matrix.CreateScale(2, 2))) BlockPainter.Paint(g, r, false); bmp.Save(Path.Combine(dir, $"years-{tier}-{s.Today:yyyy-MM}.png"));
                _out.WriteLine($"{s.Today:yyyy-MM-dd} {s.HumanTeam.FullName}, {r.League}, {r.Town}, moved {r.Moved}, {r.Record.W}-{r.Record.L}, arena {r.Arena} practice {r.Practice} medical {r.Medical}, {r.Seats} seats, {r.Fill:0.00}, built {r.ArenasBuilt}, works {string.Join(", ", r.Works.Select(w => $"{w.Kind} {w.Progress:0.00}"))}, dated {string.Join(",", r.Dated)}; {string.Join(", ", r.Banners.Select(b => $"{b.Count} {b.What}"))}");
            }
            s.Job.Confidence = Math.Max(s.Job.Confidence, 80); if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay();
        }
    }
}
