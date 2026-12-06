using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.Graphics;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 357 (queue item 8, part 3): the competitions' marks, and the assistant's call on the court.</summary>
[Collection(SharedUiState.Name)]
public class Run357BrandingTests
{
    private readonly ITestOutputHelper _out;
    public Run357BrandingTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Every_competition_has_a_readable_badge_and_a_line_in_the_list()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        var all = new List<CompetitionBrand> { CompetitionBrand.League("NBA", "NBA", true), CompetitionBrand.Cup(), CompetitionBrand.Ncaa(), CompetitionBrand.CollegeEvent(CollegeWorld.Madness, 2027), CompetitionBrand.CollegeEvent("Island Classic", 2026), CompetitionBrand.CollegeEvent("ACC tournament", 2027) };
        foreach (var st in new[] { "East Semifinals", "Finals", Postseason.ThirdFinal, UsaPyramid.PromotionRound }) all.Add(CompetitionBrand.Playoffs("NBA", "NBA", st, true));
        foreach (var c in world.Competitions) all.Add(c.Profile.Kind == CompetitionKind.Continental ? CompetitionBrand.Continental(c.Profile.Name, c.Profile.Short) : CompetitionBrand.League(c.Profile.Name, c.Profile.Short));
        foreach (var c in world.College!.Active) all.Add(CompetitionBrand.Conference(c));
        foreach (var t in new[] { "World Cup 2027", "Olympics 2028", "EuroBasket 2029", "AmeriCup 2029", "FIBA Qualifiers", "U23 Nations Cup 2030", "FIBA" }) all.Add(CompetitionBrand.National(t));
        foreach (var b in all)
        {
            Assert.True(BroadcastPackage.Contrast(b.Ink, b.Back) >= 4.5, b.Title);
            Assert.InRange(b.Small.Length, 2, 7);
            Assert.InRange(b.Text.Length, 2, 9);
        }
        _out.WriteLine(string.Join("\n", all.Select(b => $"{b.Title}: {b.Text}/{b.Line}/{b.Small} <- {b.Names}").Distinct()));
        // A file never stands for two competitions.
        var twice = CompetitionBrand.Files().SelectMany(f => f.Names).SelectMany(n => n.Split('|').Distinct()).Select(LogoPack.Key).GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(twice.All(k => k is "fiba" || k.EndsWith("playoffs") || k.StartsWith("nbaconference")), string.Join(", ", twice));   // FIBA's events; a league's Finals fall back on its Playoffs; East and West share a round's file
        Assert.Equal("NBA Playoffs", CompetitionBrand.Playoffs("NBA", "NBA", "East Semifinals", true).Names);   // never the plain league logo: a playoff game must look like one
        Assert.Contains("Eastern Conference Semifinals", CompetitionBrand.RoundNames("NBA", "East Semifinals"));
        Assert.Contains("FIBA World Cup", CompetitionBrand.National("World Cup 2027").Names);
        var list = CompetitionBrand.Files().SelectMany(f => f.Names).SelectMany(n => n.Split('|')).ToHashSet();
        foreach (var name in new[] { "NBA", "NBA Playoffs", "NBA Finals", "NBA Cup", "EuroLeague", "NCAA", "March Madness", "Sweet 16", "Final Four", "Big Ten", "FIBA World Cup", "Olympics", "EuroBasket", "Eastern Conference Semifinals" })
            Assert.Contains(name, list);
    }

    [AvaloniaFact]
    public void A_logo_file_replaces_the_badge_and_a_dark_one_gets_a_plate()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run357-{Guid.NewGuid():N}"); Directory.CreateDirectory(dir);
        var saved = AppSettings.Current; var savedPath = AppSettings.FilePath;
        void Png(string name, SKColor c, int w, int h) { using var b = new SKBitmap(w, h); b.Erase(c); using var f = File.Create(Path.Combine(dir, name + ".png")); b.Encode(f, SKEncodedImageFormat.Png, 100); }
        try
        {
            AppSettings.FilePath = Path.Combine(dir, "settings.json");
            AppSettings.Use(new AppSettings { LogoFolder = dir, FaceFolder = dir });
            LogoPackService.Reload();
            var mark = new CompetitionMark { Brand = CompetitionBrand.League("NBA", "NBA", true), Size = 40 };
            var round = new CompetitionMark { LogoNames = "Sweet 16", Size = 40 };
            var w = new Avalonia.Controls.Window { Width = 300, Height = 100, Content = new Avalonia.Controls.StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { mark, round } } };
            w.Show(); w.UpdateLayout();
            Assert.True(mark.Bounds.Width >= 40); Assert.Equal(0, round.Bounds.Width);   // a round has no drawn badge
            Png("nba", new SKColor(10, 12, 40), 100, 50); Png("Sweet 16", SKColors.Orange, 50, 50);
            LogoPackService.Reload(); w.UpdateLayout();
            Assert.Equal(80, mark.Bounds.Width); Assert.Equal(40, round.Bounds.Width);
            Assert.True(LogoPackService.IsDark(CourtLogos.Named("NBA").Image!));
            Assert.False(LogoPackService.IsDark(CourtLogos.Named("Sweet 16").Image!));
            w.CaptureRenderedFrame()?.Dispose();
            w.Close();
            Assert.Contains("NBA Cup.png", File.ReadAllText(LogoPack.WriteTeamList(dir, Array.Empty<(string, IEnumerable<Team>)>())));
        }
        finally { AppSettings.Use(saved); AppSettings.FilePath = savedPath; LogoPackService.Reload(); Directory.Delete(dir, true); }
    }

    private static PlayEvent Shot(Player by, Player on, bool made) => new(1, 600, PlayKind.Shot, false, by, null, ShotZone.LongMid, made, 0, 0) { Defender = on };

    [Fact]
    public void He_speaks_after_three_straight_on_the_same_man_and_only_with_a_better_one_out_there()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        List<Player> Five(Team t) => Enumerable.Range(0, 5).Select(i => t.Roster.First(p => (int)p.PrimaryPosition == i)).ToList();
        var full = league.Teams.Where(t => Enumerable.Range(0, 5).All(i => t.Roster.Any(p => (int)p.PrimaryPosition == i))).Take(2).ToList();
        var us = Five(full[0]); var them = Five(full[1]);
        foreach (var p in us.Concat(them)) foreach (var a in new[] { Attr.PerimeterDefense, Attr.InteriorDefense }) p.Attributes[a] = 10;
        us[1].Attributes[Attr.PerimeterDefense] = 17;   // the better guard
        them[0].Attributes[Attr.ThreePoint] = 18; them[1].Attributes[Attr.ThreePoint] = them[1].Attributes[Attr.ShotCreation] = them[1].Attributes[Attr.Layup] = 8;
        var hot = them[0]; var beaten = us[0]; var plan = new Tactic();
        SwitchCall? Ask(params PlayEvent[] e) => LiveGameViewModel.FindSwitch(e, plan, DefensiveScheme.Man, us, them, null);
        var yes = Shot(hot, beaten, true);
        Assert.Null(Ask(yes, yes));
        Assert.Null(Ask(yes, yes, yes, Shot(hot, beaten, false)));
        Assert.Null(Ask(yes, Shot(hot, us[1], true), yes));   // two on him; the third was on someone else
        var call = Ask(yes, Shot(them[3], us[3], false), yes, yes);
        Assert.Equal((hot, beaten, us[1], them[1], 3), (call!.Hot, call.Out, call.In, call.Other, call.Straight));
        us[1].Attributes[Attr.PerimeterDefense] = 11;
        Assert.Null(Ask(yes, yes, yes));   // nobody clearly better
        us[1].Attributes[Attr.PerimeterDefense] = 17; them[1].Attributes[Attr.ThreePoint] = 20;
        Assert.Null(Ask(yes, yes, yes));   // the other man is the bigger threat
        them[1].Attributes[Attr.ThreePoint] = 8;
        Assert.Null(LiveGameViewModel.FindSwitch(new[] { yes, yes, yes }, plan, DefensiveScheme.Zone23, us, them, null));
    }

    /// <summary>Games watched with nobody pressing anything are the games Continue plays, his calls included; a call pressed
    /// puts the new man on him, and the tactics are yours again after the game.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_pages_wear_the_competition_and_his_call_is_for_one_game(bool college)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } sd ? sd : null;
        MainWindow? window = null;
        try
        {
            var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
            int id = college ? world.College!.Programs.First(t => t.FullName.StartsWith("Duke")).Id : league.Teams.First(t => t.Abbreviation == "BOS").Id;
            var s = GameSession.NewGame(2026, id, null);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show(); vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Sizes(string name)
            {
                foreach (var (size, scale) in new[] { (new Size(1280, 800), 1.3), (new Size(1480, 900), 1.0) })
                {
                    w.ApplyScale(scale); w.Width = size.Width; w.Height = size.Height; Settle(); Settle();
                    w.CaptureRenderedFrame()?.Dispose();
                    if (dir != null) { Directory.CreateDirectory(dir); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run357-{(college ? "college" : "pro")}-{name}-{size.Width}.png")); }
                    var cut = LayoutCheck.Scan(w).Select(x => x.ToString()).ToList();
                    Assert.True(cut.Count == 0, $"{name} {size.Width}: " + string.Join("\n", cut));
                }
            }
            var sched = (ScheduleViewModel)vm.Page("Schedule & Results"); vm.CurrentPage = sched; Settle();
            Assert.All(sched.Games, g => Assert.NotNull(g.Brand));
            Sizes("schedule"); sched.GameView = "Full table"; Sizes("schedule-table");
            vm.Navigate("Home"); Settle();
            Assert.NotNull(((HomeViewModel)vm.CurrentPage).NextBrand);
            Sizes("home");

            int games = 0, calls = 0; bool pressed = false;
            while (games < (dir != null ? 12 : 5) || !pressed && games < 25)
            {
                if (!s.HumanPlaysToday || s.NextClubGame is not { } next || next.Date != s.Today) { s.AdvanceDay(); continue; }
                if (games == 0)
                {
                    var pre = new PreGameViewModel(vm); vm.CurrentPage = pre; pre.Refresh(); Settle();
                    pre.ProjectionTask.Wait(); Settle();
                    Assert.Equal(s.BrandFor(next), pre.Brand);
                    Sizes("pregame");
                }
                var brand = s.BrandFor(next);
                var (game, played) = s.BeginLiveDay();
                if (game == null) continue;
                vm.InLiveGame = true;
                var page = new LiveGameViewModel(vm, game, played) { PauseAtBreaks = false };
                vm.CurrentPage = page; Settle();
                Assert.Equal(brand, page.Brand);
                string before = System.Text.Json.JsonSerializer.Serialize(s.HumanTeam.Tactic.Matchups); int? stopper = s.HumanTeam.Tactic.StarStopperId;
                var said = new HashSet<SwitchCall>();
                for (int f = 0; !page.Complete && f < 200000; f++)
                {
                    page.Play(3);
                    if (page.Call is not { } c || !said.Add(c)) continue;
                    calls++;
                    _out.WriteLine($"{s.Today:MMM d} {page.BarPeriod} {page.BarClock}: {c.Text} (+ {c.Plus}; − {c.Minus})");
                    if (pressed) continue;
                    Assert.True(page.HasCall);
                    Sizes("call");
                    var card = w.GetVisualDescendants().OfType<Avalonia.Controls.Border>().First(b => b.Name == "CallCard");
                    Assert.True(card.IsEffectivelyVisible && card.Bounds.Width > 100);
                    page.DoCall(); pressed = true;
                    Assert.Null(page.Call);
                    Assert.Equal(c.In.Id, s.HumanTeam.Tactic.Matchups![c.Hot.Id]);
                    Assert.Equal(c.Out.Id, s.HumanTeam.Tactic.Matchups[c.Other.Id]);
                }
                Assert.True(page.Complete); Assert.False(page.HasCall);
                var result = game.Result;
                page.ContinueCommand.Execute(null); Settle();
                Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(s.HumanTeam.Tactic.Matchups));
                Assert.Equal(stopper, s.HumanTeam.Tactic.StarStopperId);
                if (games == 0)
                {
                    vm.ShowBoxScore(result); Settle();
                    Assert.Equal(brand, Assert.IsType<BoxScoreViewModel>(vm.CurrentPage).Brand);
                    Sizes("box");
                }
                games++;
            }
            _out.WriteLine($"{calls} calls in {games} games");
            Assert.True(pressed, "no call in 25 games");
        }
        finally { window?.Close(); AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
