using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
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
/// Run 533, broadcast package item (6), the All-Star starters (notebook note <c>danny-broadcast-graphics-dec22</c>): the ten
/// starters turned over card by card on the Awards page, East and West in turn, the captains last; the full teams, the vote
/// tables and the message wait for the reveal.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run533AllStarTests
{
    private readonly ITestOutputHelper _out;
    public Run533AllStarTests(ITestOutputHelper o) => _out = o;

    private static bool Guard(Player p) => p.PrimaryPosition is Position.PG or Position.SG;

    /// <summary>An All-Star weekend for a session that hasn't reached one: the league's longest names start.</summary>
    internal static void Seed(GameSession s)
    {
        List<int> Side(Conference c)
        {
            var men = s.League.Teams.Where(t => t.Conference == c).SelectMany(t => t.Roster).OrderByDescending(p => p.LastName.Length).ThenBy(p => p.Id).ToList();
            var five = men.Where(Guard).Take(2).Concat(men.Where(p => !Guard(p)).Take(3)).ToList();
            return five.Concat(men.Except(five).Take(7)).Select(p => p.Id).ToList();
        }
        var (east, west) = (Side(Conference.East), Side(Conference.West));
        foreach (var t in s.League.Teams) foreach (var p in t.Roster.Where(p => (east.Contains(p.Id) || west.Contains(p.Id)) && !s.Stats.ContainsKey(p.Id)))
            s.Stats[p.Id] = new PlayerSeasonStats { PlayerId = p.Id, TeamId = t.Id, Games = 50, Starts = 50, Points = 1430, Assists = 510, DReb = 520 };
        s.Midseason = new SeasonAwards { Season = s.League.Season, AllStarsEast = east, AllStarsWest = west, AllStarGame = "WEST 181, EAST 174", AllStarMvpId = west[2], AllStarCaptains = new() { east[2], west[0] }, AllStarsOut = new() { east[0], west[3] } };
    }

    private static int IdOf(string abbreviation, ulong seed) => RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == abbreviation).Id;

    [Avalonia.Headless.XUnit.AvaloniaFact]   // it opens the app's view models (run 536: failed when it ran first)
    public void The_board_reads_the_teams_the_season_picked_and_survives_a_reload()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run533a-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(533, IdOf("DEN", 533), path);
            int guard = 0;
            while (s.Midseason == null && guard++ < 200) { Assert.Null(AllStarShow.Build(s)); s.AdvanceDay(); }
            var a = s.Midseason!;
            var show = AllStarShow.Build(s)!;
            Assert.Equal(s.League.Season + 1, show.Year);
            foreach (var (side, ids, conf) in new[] { (show.East, a.AllStarsEast, Conference.East), (show.West, a.AllStarsWest, Conference.West) })
            {
                Assert.Equal(ids.Take(5).OrderBy(i => i), side.Select(x => x.Player.Id).OrderBy(i => i));
                Assert.Equal(2, side.Count(x => x.Pos == "G"));
                Assert.Equal(side.Select(x => "GFC".IndexOf(x.Pos)).OrderBy(i => i), side.Select(x => "GFC".IndexOf(x.Pos)));
                var captain = Assert.Single(side, x => x.Captain);
                Assert.Contains(captain.Player.Id, a.AllStarCaptains);
                foreach (var x in side)
                {
                    var st = s.Stats[x.Player.Id];
                    Assert.Equal(x.Player.TeamId, x.Club!.Id);
                    Assert.Equal(((double)st.Points / st.Games).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " pts", x.Lines[0]);
                    Assert.EndsWith(Guard(x.Player) ? " ast" : " reb", x.Lines[1]);
                    Assert.NotNull(x.Number);
                    Assert.Equal(x.Club == s.HumanTeam, x.Mine);
                    _out.WriteLine($"{conf} {x.Pos} {x.Number} {x.Player.Name} {x.Club.Abbreviation} {string.Join(" ", x.Lines)}{(x.Captain ? " C" : "")}");
                }
            }
            // East and West in turn; the captains are the last two.
            Assert.Equal(10, show.Order.Distinct().Count());
            for (int i = 0; i < 10; i++) Assert.Contains(show.Order[i], i % 2 == 0 ? show.East : show.West);
            Assert.All(show.Order.Take(8), x => Assert.False(x.Captain));
            Assert.All(show.Order.Skip(8), x => Assert.True(x.Captain));
            _out.WriteLine($"{show.Score} MVP {show.Mvp}");

            // The message doesn't name the starters before the show does; it links to the board.
            var m = Assert.Single(s.Inbox, x => x.Title == "All-Star Game");
            Assert.True(AllStarShow.IsStory(s, m));
            Assert.Equal(MainViewModel.AllStarPage, InboxRules.Link(s, m).page);
            Assert.Contains(a.AllStarGame, m.Body);
            foreach (var x in show.Order.Where(x => !x.Mine && x.Player.Id != a.AllStarMvpId)) Assert.DoesNotContain(x.Player.Name, m.Body);

            s.SaveNow();
            // A man who has moved is shown at his new club, with a shirt there, and is yours only while he is.
            var star = show.Order.First(x => !x.Mine);
            star.Club!.Roster.Remove(star.Player); s.HumanTeam.Roster.Add(star.Player); star.Player.TeamId = s.HumanTeam.Id;
            var moved = AllStarShow.Build(s)!.Order.Single(x => x.Player == star.Player);
            Assert.True(moved.Mine);
            Assert.Equal(s.HumanTeam, moved.Club);
            Assert.NotNull(moved.Number);
            s.HumanTeam.Roster.Remove(star.Player); star.Club.Roster.Add(star.Player); star.Player.TeamId = star.Club.Id;

            var again = GameSession.Load(path);
            var b = AllStarShow.Build(again)!;
            Assert.Equal(show.Order.Select(x => (x.Player.Id, x.Captain, x.Number)), b.Order.Select(x => (x.Player.Id, x.Captain, x.Number)));

            // A reveal left half-way opens on all ten once it is old news; the summer has no board.
            var vm = new MainViewModel();
            vm.AttachSession(again);
            var aw = new AwardsViewModel(vm);
            aw.Refresh();
            aw.StarNextCommand.Execute(null);
            Assert.True(aw.StarsHold);
            var other = aw.Seasons.FirstOrDefault(x => x != aw.Season);
            if (other != null) { var live = aw.Season; aw.Season = other; Assert.False(aw.HasStars); Assert.False(aw.StarsHold); aw.Season = live; Assert.Equal("1 OF 10 REVEALED", aw.StarResult); }
            guard = 0;
            while (AllStarShow.Fresh(again) && guard++ < 12) again.AdvanceDay();
            Assert.False(AllStarShow.Fresh(again));
            aw.Refresh();
            Assert.False(aw.StarsLeft);
            Assert.False(aw.StarsHold);
            typeof(GameSession).GetProperty(nameof(GameSession.Phase))!.SetValue(again, SessionPhase.Offseason);
            Assert.Null(AllStarShow.Build(again));
            Assert.False(AllStarShow.IsStory(again, m));
        }
        finally { foreach (var f in new[] { path, path + ".bak" }) try { File.Delete(f); } catch { } }
    }

    [Fact]
    public void A_season_picked_before_captains_were_kept_still_has_its_board()
    {
        var a = SaveFile.FromJson<SeasonAwards>("{\"Season\":2026,\"AllStarsEast\":[1,2],\"AllStarGame\":\"x\"}");
        Assert.Empty(a!.AllStarCaptains);
        var path = Path.Combine(Path.GetTempPath(), $"hw-run533b-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(9, IdOf("BOS", 9), path);
            Seed(s);
            s.Midseason!.AllStarCaptains.Clear();
            var show = AllStarShow.Build(s)!;
            Assert.DoesNotContain(show.Order, x => x.Captain);
            // From the last card back to the first.
            Assert.Equal(show.East.Reverse().Select(x => x.Player.Id), show.Order.Where((_, i) => i % 2 == 0).Select(x => x.Player.Id));
            // A conference that couldn't field five has no board.
            s.Midseason.AllStarsEast.RemoveRange(4, 8);
            Assert.Null(AllStarShow.Build(s));
        }
        finally { foreach (var f in new[] { path, path + ".bak" }) try { File.Delete(f); } catch { } }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task The_starters_turn_over_one_by_one_and_the_rest_of_the_page_waits()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run533c-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        bool oldMotion = AllStarBoard.Motion;
        AllStarBoard.Motion = false;
        MainWindow? window = null;
        try
        {
            var s = GameSession.NewGame(2026, IdOf("OKC", 2026), path);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            void Snap(string name) { if (dir != null) { Settle(); window.CaptureRenderedFrame(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name)); } }

            vm.Navigate("Awards"); Settle();
            Assert.False(((AwardsViewModel)vm.CurrentPage!).HasStars);
            // OpenStars with no weekend yet leaves the page as it is.
            vm.Navigate(MainViewModel.AllStarPage); Settle();
            Assert.IsType<AwardsViewModel>(vm.CurrentPage);

            Seed(s);
            s.Post("All-Star Game", "WEST 181, EAST 174.", "League");
            vm.Navigate(MainViewModel.AllStarPage); Settle();
            var aw = (AwardsViewModel)vm.CurrentPage!;
            var board = window.GetVisualDescendants().OfType<AllStarBoard>().Single(b => b.IsEffectivelyVisible);
            var page = board.FindAncestorOfType<AwardsView>()!;
            string Seen() => string.Join(" | ", page.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text));
            bool Under() => page.FindControl<StackPanel>("SeasonHonours")!.IsEffectivelyVisible;

            // Closed: ten question marks, and nothing on the page names a starter.
            Assert.True(aw.HasStars);
            Assert.True(board.IsEffectivelyVisible);
            Assert.True(aw.StarsHold);
            Assert.False(Under());
            Assert.False(aw.ShowTableButton);
            Assert.Equal("First starter", aw.StarNextText);
            var show = AllStarShow.Build(s)!;
            Assert.Equal(10, board.GetVisualDescendants().OfType<TextBlock>().Count(t => t.IsEffectivelyVisible && t.Text == "?"));
            string closed = Seen();
            foreach (var x in show.Order) Assert.DoesNotContain(x.Player.LastName, closed, StringComparison.OrdinalIgnoreCase);
            Snap("run533-closed.png");

            // One at a time; a refresh keeps the cards that are out.
            aw.StarNextCommand.Execute(null); aw.StarNextCommand.Execute(null); aw.StarNextCommand.Execute(null); Settle();
            Assert.Equal(3, aw.StarEast.Concat(aw.StarWest).Count(c => c.Open));
            Assert.Single(aw.StarEast.Concat(aw.StarWest), c => c.Newest);
            Assert.Single(aw.StarsTurned);
            Assert.Equal("3 OF 10 REVEALED", aw.StarResult);
            aw.Refresh(); Settle();
            Assert.Equal(3, aw.StarEast.Concat(aw.StarWest).Count(c => c.Open));
            Snap("run533-three.png");
            for (int i = 0; i < 5; i++) aw.StarNextCommand.Execute(null);
            Assert.Equal("Reveal the captain", aw.StarNextText);
            Assert.True(aw.StarsHold);
            aw.StarAllCommand.Execute(null); Settle();
            Assert.Equal(2, aw.StarsTurned.Count);
            Assert.All(aw.StarsTurned, c => Assert.True(c.Captain));
            Assert.False(aw.StarsLeft);
            Assert.False(aw.StarsHold);
            Assert.True(Under());
            Assert.StartsWith("WEST 181, EAST 174 · GAME MVP: ", aw.StarResult);
            Snap("run533-all.png");
            Assert.True(LayoutCheck.Scan(window) is { Count: 0 }, string.Join("\n", LayoutCheck.Scan(window)));
            foreach (var c in aw.StarEast.Concat(aw.StarWest)) Assert.Contains(c.Last, Seen());

            // Start over closes the cards; the page under them stays open, and a new visit opens on all ten.
            aw.StarRestartCommand.Execute(null); Settle();
            Assert.All(aw.StarEast.Concat(aw.StarWest), c => Assert.True(c.Closed));
            Assert.True(Under());
            Snap("run533-again.png");
            var fresh = new AwardsViewModel(vm);
            fresh.Refresh();
            Assert.False(fresh.StarsLeft);
            Assert.DoesNotContain(fresh.StarEast.Concat(fresh.StarWest), c => c.Newest);

            // With motion on, a turned card starts edge-on and every card ends at rest.
            AllStarBoard.Motion = true;
            aw.StarNextCommand.Execute(null);
            var holder = board.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().First(p => p.DataContext == aw.StarsTurned[0] && p.TemplatedParent == null);
            Assert.Equal(0, Assert.IsType<Avalonia.Media.ScaleTransform>(holder.RenderTransform).ScaleX);
            var until = DateTime.UtcNow.AddSeconds(15);
            while (holder.RenderTransform != null && DateTime.UtcNow < until) { await Task.Delay(30); Settle(); }
            Assert.Null(holder.RenderTransform);
            Assert.Equal(1, holder.Opacity);
            AllStarBoard.Motion = false;

            // A card opens its man.
            aw.StarAllCommand.Execute(null); Settle();
            aw.StarWest[0].Go.Execute(null); Settle();
            Assert.Equal(show.West[0].Player, vm.PlayerCard!.Player);
            vm.ClosePlayerCard(); Settle();

            // The link lands on the board, whatever tab or view was on show.
            aw.View = "Full table";
            Assert.Equal("Back to the cards", aw.TableToggle);
            aw.HallShown = true;
            vm.Navigate(MainViewModel.AllStarPage); Settle();
            Assert.False(((AwardsViewModel)vm.CurrentPage!).HallShown);
            Assert.True(aw.ShowCards);

            // A narrow page stacks the conferences; nothing is cut.
            aw.StarRestartCommand.Execute(null);
            for (int i = 0; i < 9; i++) aw.StarNextCommand.Execute(null);
            window.Width = 1280; Settle();
            Snap("run533-nine-1280.png");
            aw.StarAllCommand.Execute(null);
            window.Width = 1280; Settle();
            Snap("run533-all-1280.png");
            Assert.True(LayoutCheck.Scan(window) is { Count: 0 }, string.Join("\n", LayoutCheck.Scan(window)));
            window.Height = 800; UiScale.Set(1.3); Settle();
            Snap("run533-all-1280-130.png");
            Assert.True(window.GetVisualDescendants().OfType<AllStarBoard>().Single(b => b.IsEffectivelyVisible).Narrow);
            Assert.True(LayoutCheck.Scan(window) is { Count: 0 }, string.Join("\n", LayoutCheck.Scan(window)));
        }
        finally
        {
            UiScale.Set(1.0);
            AllStarBoard.Motion = oldMotion;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            foreach (var f in new[] { path, path + ".bak" }) try { File.Delete(f); } catch { }
        }
    }
}
