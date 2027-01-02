using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 537, broadcast package item (6), jersey retirement (notebook note <c>danny-broadcast-graphics-dec22</c>): the retired numbers
/// of a club, from its own honours, on the board over the Team page's Legacy tab.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run537JerseyBoardTests
{
    private readonly ITestOutputHelper _out;
    public Run537JerseyBoardTests(ITestOutputHelper o) => _out = o;

    private static string Day(DateOnly d) => d.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture);

    private static Player Retire(GameSession s, Team club, Player p, int year, int games, HonourNight? night = null)
    {
        s.League.Careers[p.Id] = new CareerTotals { PlayerId = p.Id, Seasons = 14, Games = 1010, Points = 21_204, Rebounds = 8_930, Assists = 5_412, Titles = 1, AllStars = 9, RealHonours = true, GamesByTeam = { [club.Id] = games } };
        s.League.HallOfFame.Add(new HallOfFamer(p.Id, year, 90));
        club.RetiredNumbers.Add(p.Id);
        if (night != null) { night.Kind = "jersey"; night.ClubId = club.Id; night.PlayerIds.Add(p.Id); night.Year = year; s.League.Honours.Nights.Add(night); }
        return p;
    }

    [Fact]
    public void A_franchises_numbers_are_told_from_its_own_honours_and_nobody_is_given_one()
    {
        var s = GameSession.NewGame(537, 1, null);
        var me = s.HumanTeam;
        Assert.Empty(JerseyShow.Build(s, me).Men);
        // The first of them had a number one of your men has on his card.
        var mine = me.Roster.Select(p => JerseySpec.NumberFor(p.Id)).ToHashSet();
        var others = s.League.Teams.Where(t => t != me).SelectMany(t => t.Roster).ToList();
        var men = others.Where(p => mine.Contains(JerseySpec.NumberFor(p.Id))).Take(1).ToList();
        men.AddRange(others.Except(men).Take(2));
        var foe = s.League.Teams.Last(t => t != me);
        var old = Retire(s, me, men[0], 2025, 700);   // his night is no longer kept
        var raised = Retire(s, me, men[1], 2026, 612, new HonourNight { From = s.Today.AddDays(-20), On = s.Today.AddDays(-3), OpponentId = foe.Id });
        var waiting = Retire(s, me, men[2], 2026, 420, new HonourNight { From = s.Today });
        s.League.Honours.Statues[me.Id] = new() { raised.Id };

        var show = JerseyShow.Build(s, me);
        foreach (var m in show.Men) _out.WriteLine($"{m.Number} {m.Name} | {m.Under} | {m.Line} | {m.When} | {string.Join(", ", m.Stats)}");
        Assert.False(show.College);
        Assert.Equal(new[] { waiting.Id, raised.Id, old.Id }, show.Men.Select(m => m.PlayerId));
        var home = s.Schedule.Where(g => g.Home == me && g.Date >= s.Today).OrderBy(g => g.Date).First();
        Assert.True(show.Men[0].Waiting);
        Assert.Equal($"It goes up before the next home game: {Day(home.Date)}, against {home.Away.TheFullName}.", show.Men[0].When);
        Assert.Equal($"Raised on {Day(s.Today.AddDays(-3))}, before the game against {foe.TheFullName}.", show.Men[1].When);
        Assert.Contains("He played 612 games for them", show.Men[1].Line);
        Assert.Contains("class of 2026", show.Men[1].Line);
        Assert.True(show.Men[1].Statue);
        Assert.Equal("", show.Men[2].When);
        // Only his games are the club's own: the rest is his career, and says so.
        Assert.Equal(("612", "GAMES HERE"), show.Men[1].Stats[0]);
        Assert.All(show.Men[1].Stats.Skip(1), x => Assert.Matches("CAREER|ALL-STAR|MVP", x.Label));
        Assert.Equal(JerseyShow.Tiles, show.Men[1].Stats.Count);

        // The number on the banner is the one on his card, and nobody at the club is given it on the court.
        Assert.All(show.Men, m => Assert.Equal(JerseySpec.NumberFor(m.PlayerId), m.Number));
        var off = s.RetiredShirtsOf(me);
        Assert.Equal(show.Men.Select(m => m.Number).ToHashSet(), off);
        var worn = ShirtNumbers.For(me, off);
        Assert.Equal(me.Roster.Count, worn.Values.Distinct().Count());
        Assert.DoesNotContain(worn.Values, off.Contains);
        var before = ShirtNumbers.For(me);
        Assert.Contains(before.Values, off.Contains);
        // Every man wears his card's number where it isn't retired and no man before him has it.
        foreach (var p in me.Roster)
            if (JerseySpec.NumberFor(p.Id) is var own && !off.Contains(own) && !me.Roster.Any(o => o.Id < p.Id && JerseySpec.NumberFor(o.Id) == own)) Assert.Equal(own, worn[p]);

        // A career begun before v0.359.0 counts a real man's clubs and honours from its first day: the tiles leave those out.
        s.League.Careers[raised.Id].RealHonours = false;
        var part = JerseyShow.Build(s, me).Men.Single(m => m.PlayerId == raised.Id);
        Assert.Contains("in this career", part.Line);
        Assert.DoesNotContain(part.Stats, x => x.Label.Contains("TITLE") || x.Label.Contains("ALL-STAR") || x.Label.Contains("HERE"));
        s.League.Careers[raised.Id].RealHonours = true;

        // The night comes: it's told, its message is his, and the board says it has happened.
        while (s.Today <= home.Date) s.AdvanceDay();
        var now = JerseyShow.Build(s, me).Men.Single(m => m.PlayerId == waiting.Id);
        Assert.False(now.Waiting);
        Assert.StartsWith($"Raised on {Day(home.Date)}", now.When);
        var mail = s.Inbox.Single(m => m.Title.Contains($"{waiting.Name}'s jersey"));
        Assert.Equal((me, waiting.Id), JerseyShow.Story(s, mail));
        Assert.All(s.Inbox.Where(m => m != mail), m => Assert.Null(JerseyShow.Story(s, m)));
    }

    [Fact]
    public void A_lower_clubs_legend_has_his_line_from_the_clubs_book()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var club = world.Competitions.First(c => c.Key == UsaPyramid.Tier4).Clubs[0];
        var s = GameSession.NewGame(31, club.Id, null);
        var me = s.HumanTeam;
        var p = s.League.Teams[0].Roster[0];
        var book = s.ClubBookOf(me)!;
        book.Men[p.Id] = new ClubMan { Name = p.Name, Seasons = 7, Games = 352, Points = 5600, Rebounds = 1200, Assists = 900 };
        book.Retired.Add(p.Id);
        var m = Assert.Single(JerseyShow.Build(s, me).Men);
        Assert.Equal("352 GAMES", m.Under);
        Assert.Contains("over 7 seasons, with 5,600 points", m.Line);
        Assert.DoesNotContain("Hall of Fame", m.Line);
        Assert.Equal(new[] { "7", "352", "5,600", "1,200", "900" }, m.Stats.Select(x => x.Value));
        // The book drops old names in time: the number stays, with no line made up for him.
        book.Men.Remove(p.Id);
        m = Assert.Single(JerseyShow.Build(s, me).Men);
        Assert.Equal(("", "", 0), (m.Line, m.Under, m.Stats.Count));
    }

    [Fact]
    public void A_franchise_down_the_pyramid_keeps_its_numbers_through_a_reload()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run537c-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(537, 1, path);
            var down = s.World.Competitions.First(c => c.Key == UsaPyramid.Tier2).Clubs[0];
            var p = Retire(s, down, s.League.Teams[2].Roster[0], 2026, 612, new HonourNight { From = s.Today, On = s.Today, OpponentId = 1 });
            var mail = new InboxMessage { Id = 1, Date = s.Today, Title = $"{down.FullName} raise {p.Name}'s jersey to the rafters", Body = "", Category = "Awards" };
            Assert.Equal((down, p.Id), JerseyShow.Story(s, mail));
            s.SaveNow();
            var r = GameSession.Load(path);
            var back = r.World.TeamById(down.Id)!;
            Assert.Equal(new[] { p.Id }, back.RetiredNumbers);
            Assert.Equal(JerseyShow.Build(s, down).Men.Select(m => (m.Name, m.Number, m.Line)), JerseyShow.Build(r, back).Men.Select(m => (m.Name, m.Number, m.Line)));
            // Saved and loaded again, it's there once; an older save has no such list.
            r.SaveNow();
            Assert.Single(GameSession.Load(path).World.TeamById(down.Id)!.RetiredNumbers);
            Assert.Empty(Hardwood.Core.Persistence.SaveFile.FromJson<HonourBook>("{\"Nights\":[]}")!.Outside);
            // A message never opens another man's banner.
            down.RetiredNumbers.Clear();
            Assert.Null(JerseyShow.Story(s, mail));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Avalonia.Headless.XUnit.AvaloniaTheory]
    [InlineData("OKC")]
    [InlineData("tier")]
    [InlineData("college")]
    public async Task The_board_is_on_the_legacy_tab_and_fits(string who)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run537-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = JerseyBoard.Motion;
        JerseyBoard.Motion = false;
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
            if (who == "college") start.PlayLeague = start.PlayLeagues.First(x => x.StartsWith("College"));
            if (who == "tier") start.PlayLeague = start.PlayLeagues.First(x => x.Contains("G League"));
            start.SelectedTeam = who == "tier" ? start.Teams[0] : who == "college" ? start.Teams.First(t => t.Team.FullName.StartsWith("Mississippi Valley")) : start.Teams.First(t => t.Team.Abbreviation == who);
            start.NewGame();
            var s = vm.Session!;
            var me = s.HumanTeam;
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            if (dir != null) Directory.CreateDirectory(dir);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            JerseyBoard Board() => window!.GetVisualDescendants().OfType<JerseyBoard>().Last();
            string Seen() => string.Join(" | ", Board().GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text));
            void Shoot(string when)
            {
                foreach (var (w, h, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.0), (1366, 768, 1.0), (1920, 800, 1.3), (1280, 800, 1.3) })
                {
                    window!.Width = w; window.Height = h; UiScale.Set(scale); Settle();
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{who} {when} {w} {scale} | {p}");
                    if (dir != null && w is 1480 or 1280) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir!, $"run537-{who}-{when}-{w}-{scale * 100:0}.png")); }
                }
                Assert.True(Board().Narrow);
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
                Assert.False(Board().Narrow);
            }

            // Nothing retired: no board, and the tab is as it was.
            vm.ShowTeam(me);
            var page = Assert.IsType<TeamViewModel>(vm.CurrentPage);
            page.SelectedTab = TeamViewModel.LegacyTab; Settle();
            Assert.False(page.Raised.HasBoard);
            Assert.False(Board().IsEffectivelyVisible);
            Assert.Equal(0, window.GetVisualDescendants().OfType<Border>().Single(x => x.Name == "RaftersPanel").TranslatePoint(default, window.GetVisualDescendants().OfType<ScrollViewer>().Single(x => x.Name == "LegacyScroll"))!.Value.Y);

            string link;
            if (who == "college")
            {
                var book = new ProgramLegacy { TeamId = me.Id, FirstYear = 2026, LastYear = 2029 };
                book.Hall.Add(new LegacyInductee { PlayerId = 900000, Name = "Marcus Whitfield-Oyelaran", Pos = "SG", Class = 2030, First = 2026, Last = 2029, G = 128, Pts = 2210, Reb = 980, Ast = 610, Score = 23.5, Jersey = 23,
                    Why = new() { "National Player of the Year 2029-30", "All-America first team 2029-30", "All-America second team 2028-29", "2,210 career points" } });
                book.Hall.Add(new LegacyInductee { PlayerId = 900001, Name = "Dee Carter", Pos = "PF", Class = 2029, First = 2025, Last = 2028, G = 122, Pts = 1980, Reb = 890, Ast = 540, Score = 15, Jersey = 4, Why = new() { "Most Outstanding Player 2028-29" } });
                s.World.College!.Legacy.Add(book);
                var title = s.LegacyTitle(book.Hall.Where(h => h.Class == 2030).ToList());
                link = InboxRules.Link(s, new InboxMessage { Id = 1, Date = s.Today, Title = title, Body = "", Category = "Roster" }).page!;
            }
            else if (who == "tier")
            {
                var p = s.League.Teams[0].Roster[0];
                var book = s.ClubBookOf(me)!;
                book.Men[p.Id] = new ClubMan { Name = p.Name, Seasons = 7, Games = 352, Points = 5600, Rebounds = 1200, Assists = 900 };
                book.Retired.Add(p.Id);
                s.League.Honours.Nights.Add(new HonourNight { Kind = "jersey", ClubId = me.Id, PlayerIds = { p.Id }, From = s.Today, On = s.Today, OpponentId = s.League.Teams[3].Id });
                link = InboxRules.Link(s, new InboxMessage { Id = 1, Date = s.Today, Title = $"{me.FullName} raise {p.Name}'s jersey to the rafters", Body = "", Category = "Awards" }).page!;
            }
            else
            {
                var men = s.League.Teams.SelectMany(t => t.Roster).Where(p => p.LastName != "Gilgeous-Alexander").OrderByDescending(p => p.Name.Length).ThenBy(p => p.Id).Take(5).ToList();
                men.Insert(0, me.Roster.First(p => p.LastName == "Gilgeous-Alexander"));
                for (int i = 0; i < men.Count; i++)
                    Retire(s, me, men[i], 2026 - i, 700 - i, new HonourNight { From = s.Today.AddDays(-9), On = i == 1 ? null : s.Today.AddDays(-2 - i), OpponentId = s.League.Teams[3].Id });
                link = InboxRules.Link(s, new InboxMessage { Id = 1, Date = s.Today.AddDays(-2), Title = $"{me.FullName} raise {men[0].Name}'s jersey to the rafters", Body = "", Category = "Awards" }).page!;
            }

            // The message opens the club's page on his banner, and Back returns.
            vm.Navigate("Inbox"); Settle();
            vm.Navigate(link); Settle();
            page = Assert.IsType<TeamViewModel>(vm.CurrentPage);
            Assert.True(page.IsLegacy);
            var b = page.Raised;
            Assert.True(b.HasBoard);
            Assert.Contains(who == "college" ? "MARCUS WHITFIELD-OYELARAN · NO. 23" : who == "tier" ? "1 number retired in this career" : "SHAI GILGEOUS-ALEXANDER · NO. ", Seen());
            _out.WriteLine(Seen());
            Shoot("raised");
            if (who == "college")
            {
                Assert.False(b.HasPlayer);   // the save has let him go: no dead button
                Assert.Single(b.LeftSide); Assert.Empty(b.RightSide);
            }
            else if (who == "OKC")
            {
                Assert.Equal((2, 2), (b.LeftSide.Count, b.RightSide.Count));
                b.OpenManCommand.Execute(null); Settle();
                Assert.Equal("Gilgeous-Alexander", vm.PlayerCard!.Player.LastName);
                vm.ClosePlayerCard(); Settle();
            }

            if (who == "tier") { Assert.False(b.HasMore); Assert.Equal(5, b.Stats.Count); return; }

            // Next goes round every banner and back to the first; a refresh keeps the place.
            var names = new List<string>();
            for (int i = 0; i < JerseyShow.Build(s, me).Men.Count; i++) { names.Add(b.Title); b.NextCommand.Execute(null); }
            Assert.Equal(names.Count, names.Distinct().Count());
            Assert.Equal(names[0], b.Title);
            var side = b.LeftSide[0];
            side.Pick.Execute(null); Settle();
            Assert.Contains(side.Name, b.Title);
            string on = b.Title; int stamp = b.Stamp;
            page.Refresh(); Settle();
            Assert.Equal((on, stamp), (b.Title, b.Stamp));
            if (who == "OKC")
            {
                while (!b.Waiting) b.NextCommand.Execute(null);
                Settle();
                Assert.Contains("ON HIS WAY TO THE RAFTERS", Seen());
                Assert.False(Board().FindControl<Avalonia.Controls.Shapes.Path>("JbBeam")!.IsVisible);
                Shoot("waiting");
            }

            // The banner goes up when the tab is first on screen, once, and ends at rest.
            page.SelectedTab = 0; Settle();
            JerseyBoard.Motion = true;
            b.RaiseCommand.Execute(null); Settle();
            Assert.True(b.EntranceDue);
            using var moved = new Moved();
            page.SelectedTab = TeamViewModel.LegacyTab; Settle();
            Assert.False(b.EntranceDue);
            var banner = Board().FindControl<Panel>("JbBanner")!;
            Assert.True(moved.Did(banner));
            var until = DateTime.UtcNow.AddSeconds(20);
            while (banner.RenderTransform != null && DateTime.UtcNow < until) { await Task.Delay(40); Settle(); }
            Assert.Null(banner.RenderTransform);
            Assert.Equal(1, Board().FindControl<StackPanel>("JbText")!.Opacity);
            Assert.All(Board().FindControl<ItemsControl>("JbStats")!.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>(), x => Assert.Equal(1, x.Opacity));
            JerseyBoard.Motion = false;
            vm.GoBack(); Settle();
            Assert.IsType<InboxViewModel>(vm.CurrentPage);
        }
        finally
        {
            UiScale.Set(1.0);
            JerseyBoard.Motion = oldMotion;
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
