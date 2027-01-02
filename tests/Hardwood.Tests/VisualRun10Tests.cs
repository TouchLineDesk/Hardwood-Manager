using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.PixelArt;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Visual run V10 (`claude/danny-pixel-match-view-dec25.md`, PV8): the big moments: a banner on opening night, the seniors, a former star's return, the fives introduced, the trophy.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun10Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun10Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);

    private static void Save(PixelCanvas c, string name, int k = 1)
    {
        if (Dir is not { } dir) return; Directory.CreateDirectory(dir); using var b = new SKBitmap(new SKImageInfo(c.W * k, c.H * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); var px = new int[c.W * k * c.H * k];
        for (int y = 0; y < c.H * k; y++) for (int x = 0; x < c.W * k; x++) px[y * c.W * k + x] = (int)c.Px[y / k * c.W + x / k];
        System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); using var f = File.Create(Path.Combine(dir, $"v10-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }

    private static ArenaNight Night(NightKind kind = NightKind.Regular) => new()
    {
        AwayShare = 0.06, HomeColour = "#007A33", HomeTrim = "#F4F1EA", AwayColour = "#5A2D81", AwayTrim = "#F4F1EA", HomeCode = "BOS", AwayCode = "SAC", HomeName = "Celtics", AwayName = "Kings", Theme = new(kind) { Trophy = kind == NightKind.Final },
        HomeArt = Hardwood.Core.Graphics.ClubIdentity.AllArt.ElementAt(2), AwayArt = Hardwood.Core.Graphics.ClubIdentity.AllArt.ElementAt(5), Signs = new[] { "BEAT|SAC", "DEFENSE" }, AwaySigns = new[] { "GO KINGS" },
    };
    private static PixelMatch Match(ArenaNight night) => new(
        new PixelArena(PixelCourt.House(new ArenaDress("#007A33", "#F4F1EA", "#F4F1EA", "BOSTON", "CELTICS", "", null, "B", false) { Crowd = 0.95 }, CourtMarkings.Nba, 0xFF007A33, 0xFFF2F4F8, night)),
        PixelKit.Of(0xFF007A33, 0xFFF4F1EA), PixelKit.Of(0xFFF2F4F8, 0xFF5A2D81), p => PlayerLook.Of(p, Day), p => p.Id % 55);

    private static List<Choreography>? _game;
    private static List<Choreography> Game() { if (_game == null) { var all = new List<Choreography>(); MovementProbe.Play(3, all.Add, stoppages: true, farBenches: true); _game = all; } return _game; }
    /// <summary>The ten as the tip has them, with the two squads on their benches as the page has them.</summary>
    private static ChoreoFrame Tip() => Squads(Game()[0]).Sample(0);
    private static Choreography Squads(Choreography c)
    {
        if (c.Input.Dressed != null) return c; var home = Game().SelectMany(x => x.Players[..5]).Distinct().ToList(); var away = Game().SelectMany(x => x.Players[5..]).Distinct().ToList();
        typeof(Choreography).GetProperty(nameof(Choreography.Input))!.SetValue(c, c.Input with { Dressed = home.Concat(away).ToList(), HomeDressed = home.ToHashSet() }); return c;
    }
    private static List<Player> Bench(ChoreoFrame f, bool home) => f.Script!.Input.Dressed!.Where(p => f.Script.Input.HomeDressed!.Contains(p) == home && !f.Who.Contains(p)).ToList();

    private static void Run(PixelMatch m, ChoreoFrame f, PixelProgram p, double to, Action<double>? each = null, double dt = 0.05) { for (double t = 0; t <= to + 1e-9; t += dt) { m.Draw(f, p, t); each?.Invoke(t); } }

    /// <summary>Danny's rule: big games only, 15 seconds or so at most, never twice as long because two things fall on one night.</summary>
    [Fact]
    public void A_regular_night_starts_right_away_and_no_show_is_long()
    {
        var f = Tip(); int N(Player p) => p.Id % 55; PixelProgram? P(ArenaNight n) => PixelProgram.Before(n, f.Who, N); Assert.Null(P(Night())); Assert.Null(P(null!)); Assert.Null(PixelProgram.After(Night(), true, f.Who, N));
        var raise = new[] { new TitleWon("NBA", "CHAMPIONS", "2025-26") }; var seniors = Bench(f, true).Take(3).Append(f.Who[2]).ToList(); var back = new Comeback(f.Who[7], 412);
        foreach (bool b in new[] { false, true }) foreach (bool sn in new[] { false, true }) foreach (bool r in new[] { false, true }) foreach (bool l in new[] { false, true }) foreach (bool split in new[] { false, true })
        {
            var n = Night() with { Raise = b ? raise : Array.Empty<TitleWon>(), Seniors = sn ? seniors : Array.Empty<Player>(), Back = r ? back : null, Lineups = l, Split = split, Shared = split }; if (P(n) is not { } p) { Assert.False(b || sn || r || l); continue; }
            Assert.True(p.Length <= PixelProgram.Longest, $"{p.Length}: {string.Join(" ", p.Parts.Select(x => x.Kind))}"); Assert.InRange(p.Parts.Count(x => x.Kind != MomentKind.Versus), 1, 2); if (b) Assert.Equal(MomentKind.Banner, p.First); if ((b ? 1 : 0) + (sn ? 1 : 0) + (r ? 1 : 0) < 2) Assert.Equal(l, p.Parts.Any(x => x.Kind == MomentKind.Lineups));
            if (p.OneByOne && p.First == MomentKind.Lineups) Assert.Equal(split ? 10 : 5, p.Cards.Select(c => c.Slot).Distinct().Count()); Assert.All(p.Cards, c => { Assert.True(c.To - c.From > 0.6, $"{c.To - c.From}"); Assert.Contains(c.Who.LastName, c.Line); });
        }
        Assert.Null(PixelProgram.After(Night() with { AwayPrize = "NBA CHAMPIONS" }, true, f.Who, N)); Assert.False(PixelProgram.After(Night() with { AwayPrize = "NBA CHAMPIONS" }, false, f.Who, N)!.HomeWon);
    }

    [Fact]
    public void Every_show_is_drawn_and_the_ten_end_where_the_tip_has_them()
    {
        var f = Tip(); int N(Player p) => p.Id % 55; var seniors = Bench(f, true).Take(3).Append(f.Who[2]).Append(f.Who[0]).ToList();
        foreach (var (name, n, shots) in new (string, ArenaNight, double[])[]
        {
            ("lineups", Night(NightKind.Rivalry) with { Lineups = true, Rivalry = true }, new[] { 1.8, 4.4, 8.0, 11.9, 13.2 }),
            ("neutral", Night(NightKind.Cup) with { Lineups = true, Split = true, Shared = true, AwayShare = 0.45 }, new[] { 2.0, 9.0 }),
            ("banner", Night(NightKind.Opener) with { Lineups = true, Raise = new[] { new TitleWon("NBA", "CHAMPIONS", "2025-26"), new TitleWon("NBA CUP", "WINNERS", "2025-26") } }, new[] { 1.6, 4.0, 6.1, 10.0 }),
            ("seniors", Night() with { Seniors = seniors, Students = true }, new[] { 1.4, 4.0, 7.0 }),
            ("return", Night() with { Back = new Comeback(f.Who[7], 412) }, new[] { 1.5, 4.5 }),
            ("return-bench", Night() with { Back = new Comeback(Bench(f, false)[^1], 412) }, new[] { 4.5 }), ("eight", Night() with { Seniors = Bench(f, true).Take(6).Concat(f.Who.Take(2)).ToList() }, new[] { 5.0 }),
        })
        {
            var m = Match(n); m.Draw(f); var p = PixelProgram.Before(n, f.Who, N)!; int shot = 0; double fastest = 0; var last = new Dictionary<Player, Spot>();
            Run(m, f, p, p.Length, t =>
            {
                foreach (var a in m.Stage!.Cast.Where(a => a.On(t) && !a.Gone.Any(g => t >= g.From && t < g.To))) { var v = a.Speed(t); fastest = Math.Max(fastest, Math.Sqrt(v.X * v.X + v.Y * v.Y)); }
                // (Whoever stands for him: nobody is drawn twice, or jumps from one place to another.)
                foreach (var g in m.Stage!.Cast.Where(a => a.Who != null && a.On(t) && !a.Gone.Any(x => t >= x.From && t < x.To)).GroupBy(a => a.Who!)) { var at = Assert.Single(g).Place(t); if (last.TryGetValue(g.Key, out var was)) Assert.True(at.DistanceTo(was) < 1.5, $"{name} {t:0.00}: {g.Key.LastName} {was} to {at}"); last[g.Key] = at; }
                if (shot < shots.Length && t >= shots[shot]) Save(m.Frame, $"{name}-{shot++}", 2);
            });
            for (int i = 0; i < 10; i++) { var at = m.Stage!.Cast.First(a => a.Slot == i).Place(p.Length); Assert.True(at.DistanceTo(f.Players[i]) < 0.05, $"{name}: {i} at {at}, not {f.Players[i]}"); }
            foreach (var a in m.Stage!.Cast.Where(a => a.Slot < 0 && a.On(p.Length))) Assert.InRange(a.Place(p.Length).Y, -2, 0);   // (back at his chair)
            _out.WriteLine($"{name}: {p.Length:0.0} s, {m.Stage!.Cast.Count} on the floor, {fastest:0} ft/s at most"); Assert.True(fastest < 27, $"{name} {fastest}");
            m.Draw(f); Assert.Null(m.Stage); Assert.Empty(m.Benches.Out);
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void The_winners_lift_the_trophy(bool home, bool split)
    {
        var end = Squads(Game().Last(c => c.HornAt != null)); var f = end.Sample(end.Length) with { HomeScore = home ? 101 : 94, AwayScore = 97 }; var n = Night(NightKind.Final) with { HomePrize = "NBA CHAMPIONS", AwayPrize = "NBA CHAMPIONS", Split = split, Shared = split, AwayShare = split ? 0.45 : 0.06 }; var m = Match(n); m.Draw(f); var p = PixelProgram.After(n, home, f.Who, x => x.Id % 55)!; int shot = 0; var shots = new[] { 1.2, 3.3, 5.5, 8.6, 13.0 };
        Run(m, f, p, p.Length, t => { if (shot < shots.Length && t >= shots[shot]) Save(m.Frame, $"trophy-{(home ? "home" : split ? "neutral" : "away")}-{shot++}", 2); });
        var s = m.Stage!; Assert.Equal(home, s.Prize[1].Who.Home); Assert.True(s.Prize[1].High && s.Prize.Count == 5); Assert.Contains(s.Prize, x => x.Who.Art == m.Sideline.CoachOf(home ? 0 : 1)); Assert.All(s.Cast.Where(a => a.Slot >= 0 && a.Slot < 5 != home), a => Assert.False(a.On(p.Length)));
        Assert.All(s.Cast.Where(a => a.On(p.Length)), a => Assert.True(a.Home == home || a.Who == null)); var spots = s.Cast.Where(a => a.On(p.Length)).Select(a => a.Place(p.Length)).ToList(); Assert.True(spots.Count >= 8); for (int i = 0; i < spots.Count; i++) for (int j = 0; j < i; j++) Assert.True(spots[i].DistanceTo(spots[j]) > 2.5, $"{spots[i]} {spots[j]}");
    }

    // ---------------------------------------------------------------- the rules, over a year of a real world
    /// <summary>Every game of the colleges and the NBA for a year, and the next opening night: who is introduced, honoured, welcomed back, and what a win wins.</summary>
    [Fact]
    public void A_year_has_its_big_nights_and_only_those()
    {
        var s = GameSession.NewGame(2026, 5, null); var cw = s.World.College!; int year = s.League.Season; int games = 0, shown = 0, pro = 0, proShown = 0, raised = 0; var seniors = new Dictionary<int, int>(); var backs = new List<string>(); var prizes = new List<string>(); var openers = new List<string>(); var welcomed = new HashSet<int>(); (int Year, HashSet<int> Ids) champs = (0, new());
        ArenaNight Of(Team h, Team a, CollegeGame? g) => ArenaNight.For(s, h, a, g, LiveGameViewModel.DressFor(s, h, a, g));
        for (int day = 0; day < 2600 && (s.League.Season == year || !openers.Any(o => o.StartsWith("2027") && o.Contains("Event = NATIONAL,")) && !(s.Phase == SessionPhase.RegularSeason && s.Today.Month == 12)); day++, Next())
        {
            foreach (var g in cw.Season.Games.Where(g => g.Date == s.Today && !g.Played).ToList())
            {
                var (home, away) = (cw.Program(g.HomeId)!, cw.Program(g.AwayId)!); if (home.Id % 5 != 0 && g.Event == null && !Champion(home)) continue; var n = CollegeArena(s, home, away, g); if (s.League.Season == year) { games++; if (n.Lineups) shown++; } Assert.Null(n.Back);
                if (n.Seniors.Count > 0) { seniors[home.Id] = seniors.GetValueOrDefault(home.Id) + 1; Assert.Equal(cw.FinalYear(home).Take(ArenaNight.SeniorsMost), n.Seniors); Assert.False(g.IsNeutral()); }
                if (n.HomePrize.Length > 0) { Assert.Equal(n.HomePrize, n.AwayPrize); prizes.Add(n.HomePrize); Assert.True(n.Theme.Trophy, n.HomePrize); } else Assert.False(n.Theme.Trophy, $"{g.Event} {g.Round}");
                foreach (var t in n.Raise) { raised++; openers.Add($"{s.Today:yyyy-MM-dd} {home.FullName}: {t}"); Assert.Contains(s.League.Season, cw.PastOf(home).TitleYears); }
            }
            foreach (var g in s.Schedule.Where(g => g.Date == s.Today && !s.Results.ContainsKey(g.Index)).ToList())
            {
                var n = Of(g.Home, g.Away, null); Assert.Empty(n.Seniors); Assert.Equal(("", ""), (n.HomePrize, n.AwayPrize)); if (s.League.Season == year) { pro++; if (n.Lineups) proShown++; } if (n.Back is { } b) { var c = s.League.Careers[b.Who.Id]; Assert.True(b.Games >= c.GamesByTeam[g.Home.Id] && b.Games >= ArenaNight.OwnGames && g.Away.Roster.Contains(b.Who)); Assert.DoesNotContain(s.Results.Values, x => x.Home.Team == g.Home && x.Away.Lines.Any(l => l.Player == b.Who && l.Seconds > 0)); Assert.DoesNotContain(b.Who.Id, welcomed); welcomed.Add(b.Who.Id); backs.Add($"{s.Today} {b.Who.Name} of {g.Away.Abbreviation} at {g.Home.Abbreviation}, {b.Games} games"); }
                foreach (var t in n.Raise) { raised++; openers.Add($"{s.Today:yyyy-MM-dd} {g.Home.FullName}: {t}"); }
            }
        }
        _out.WriteLine($"colleges: {games} games looked at, fives introduced in {shown}; NBA: {proShown} of {pro}; {seniors.Count} senior nights; prizes {string.Join(", ", prizes)}"); _out.WriteLine(string.Join("\n", openers)); _out.WriteLine($"{backs.Count} returns: {string.Join("; ", backs.Take(12))}");
        Assert.InRange((double)shown / games, 0.02, 0.4); Assert.InRange((double)proShown / pro, 0.03, 0.4); Assert.All(seniors.Values, v => Assert.InRange(v, 1, 2)); Assert.True(seniors.Count > 50); Assert.Contains("NATIONAL CHAMPIONS", prizes); Assert.Contains("NIT CHAMPIONS", prizes); Assert.True(prizes.Count >= 30);
        Assert.Contains(openers, o => o.StartsWith("2026") && o.Contains("Event = NBA,")); Assert.Contains(openers, o => o.StartsWith("2027") && o.Contains("Event = NBA,")); Assert.Contains(openers, o => o.StartsWith("2027") && o.Contains("Event = NATIONAL,")); Assert.Equal(openers.Count, openers.Distinct().Count()); Assert.InRange(backs.Count, 1, 30);
        bool Champion(Team t) { if (champs.Year != s.League.Season) champs = (s.League.Season, cw.Programs.Where(p => cw.PastOf(p).TitleYears.Contains(s.League.Season)).Select(p => p.Id).ToHashSet()); return champs.Ids.Contains(t.Id); }
        void Next() { if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay(); }
        static ArenaNight CollegeArena(GameSession s, Team h, Team a, CollegeGame g) => ArenaNight.For(s, h, a, g, ArenaDress.For(h, g, a, s.World.College));
    }

    /// <summary>A series is won only by the side a win away; a promotion is no title.</summary>
    [Fact]
    public void A_series_prize_is_for_the_side_that_can_finish_it()
    {
        var s = GameSession.NewGame(2026, 5, null); var (h, a) = (s.League.Teams[0], s.League.Teams[1]); var at = typeof(GameSession).GetField("_liveSeries", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!; var made = new Series { Round = "Finals", Higher = h, Lower = a, WinsNeeded = 4 };
        (string, string) Prize(string round, int won, int lost) { var se = new Series { Round = round, Higher = h, Lower = a, WinsNeeded = 4 }; typeof(Series).GetProperty("HigherWins")!.SetValue(se, won); typeof(Series).GetProperty("LowerWins")!.SetValue(se, lost); at.SetValue(s, se); var n = ArenaNight.For(s, h, a, null, LiveGameViewModel.DressFor(s, h, a, null)); Assert.True(n.Lineups); Assert.Empty(n.Raise); return (n.HomePrize, n.AwayPrize); }
        Assert.Equal(("", ""), Prize("Finals", 0, 0)); Assert.Equal(("NBA CHAMPIONS", ""), Prize("Finals", 3, 1)); Assert.Equal(("", "NBA CHAMPIONS"), Prize("Finals", 2, 3)); Assert.Equal(("NBA CHAMPIONS", "NBA CHAMPIONS"), Prize("Finals", 3, 3)); Assert.Equal(("", ""), Prize("East Semifinals", 3, 3));
    }

    // ---------------------------------------------------------------- on the page
    private void OnPage(string club, Action<MainWindow, LiveGameViewModel, GameSession, PixelCourt, Action, Action<string>> body, bool pixels = true, int width = 1480, int height = 900, double scale = 1, bool shows = false, Func<GameSession, bool>? until = null)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? window = null; PixelCourt.ForgetError();
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = shows, PixelMatch = pixels, UiScale = scale });
        try
        {
            var l = RealWorldData.NewWorld(2026, 2026); var s = GameSession.NewGame(2026, l.League.Teams.FirstOrDefault(t => t.Abbreviation == club)?.Id ?? l.World.College!.Programs.First(p => p.FullName.Contains(club)).Id, null); until ??= x => x.MyGames().Any(g => g.Date == x.Today && !g.Played && g.Home); while (!until(s)) s.AdvanceDay();
            var (live, played) = s.BeginLiveDay(); var vm = new MainViewModel(); var w = window = new MainWindow { DataContext = vm, Width = width, Height = height }; w.Show(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name) { Settle(); if (Dir is not { } dir) { w.CaptureRenderedFrame()?.Dispose(); return; } Directory.CreateDirectory(dir); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(width, height)); f.Render(w); f.Save(Path.Combine(dir, $"v10-page-{name}.png")); }
            Settle(); body(w, page, s, w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"), Settle, Shot); Assert.Null(PixelCourt.LastRenderError);
        }
        catch (Exception e) when (PixelCourt.LastRenderError is { } drawing && !e.Message.Contains(drawing)) { throw new InvalidOperationException("The picture failed to draw: " + drawing, e); }   // (run 610: else only "Match is null")
        finally { window?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
    private static string Box(LiveGameViewModel p) => $"{p.Result.Away.Points}-{p.Result.Home.Points}|{string.Join(",", p.Result.Home.Lines.Concat(p.Result.Away.Lines).Select(l => $"{l.Player.Id}:{l.Points}:{l.Rebounds}:{l.Seconds:0.0}"))}|{p.Result.Plays.Count}";
    private static void Give(LiveGameViewModel page, Func<ArenaNight, ArenaNight> with) => typeof(LiveGameViewModel).GetField("_pixelNight", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(page, with(page.PixelNight!));

    [AvaloniaTheory]
    [InlineData(1480, 900, 1.0)]
    [InlineData(1280, 800, 1.3)]
    public void The_opener_introduces_the_fives_and_the_game_is_the_same_without(int width, int height, double scale)
    {
        string with = "", skipped = "", discs = "", simmed = "";
        OnPage("BOS", (w, page, s, court, settle, shot) =>
        {
            Assert.Equal(NightKind.Opener, page.PixelNight!.Theme.Kind); Assert.True(page.PixelNight.Lineups); double t = 0; int plays = page.Result.Plays.Count; var skip = w.GetVisualDescendants().OfType<Avalonia.Controls.Button>().First(b => b.Name == "MomentSkip"); settle(); Assert.False(skip.IsEffectivelyVisible); var said = new HashSet<string>();
            page.Play(0.05); Assert.True(page.MomentUp); int k = 0; double length = page.Moment!.Length;
            while (page.MomentUp) { page.Play(0.1); t += 0.1; said.Add(page.Commentary); Assert.Equal(plays, page.Result.Plays.Count); if (page.MomentUp && k < 5 && t > new[] { 1.8, 4.6, 6.3, 9.6, 12.6 }[k]) { settle(); Assert.True(skip.IsEffectivelyVisible); page.PixelWhole = k == 3; shot($"lineups-{width}-{k++}"); page.PixelWhole = false; } }
            Assert.InRange(t, length - 0.2, length + 0.2); Assert.All(page.MatchFrame!.Who.Take(5), p => Assert.Contains(said, x => x.Contains(p.Name))); settle(); Assert.False(skip.IsEffectivelyVisible); page.Play(0.1); Assert.True(page.Result.Plays.Count > plays); settle(); Assert.Null(court.Match!.Stage); page.PlayThrough(0.5); with = Box(page); Assert.Equal(MomentKind.Handshake, page.Moment!.First);   // (visual run V19)
        }, width: width, height: height, scale: scale); if (scale > 1) return;
        OnPage("BOS", (w, page, s, court, settle, shot) => { page.Play(0.1); Assert.True(page.MomentUp); page.SkipMomentCommand.Execute(null); Assert.False(page.MomentUp); page.PlayThrough(0.5); skipped = Box(page); });
        OnPage("BOS", (w, page, s, court, settle, shot) => { page.Play(0.1); Assert.False(page.MomentUp); page.PixelView = true; page.Play(0.1); Assert.False(page.MomentUp); page.PlayThrough(0.5); discs = Box(page); }, pixels: false);
        OnPage("BOS", (w, page, s, court, settle, shot) => { page.Play(0.1); page.SimToEnd(); Assert.False(page.MomentUp); Assert.True(page.Complete); simmed = Box(page); });
        Assert.Equal(with, skipped); Assert.Equal(with, discs); Assert.Equal(with, simmed);
    }

    [AvaloniaFact]
    public void Play_step_and_the_views_treat_it_as_part_of_the_night() => OnPage("BOS", (w, page, s, court, settle, shot) =>
    {
        // Play starts it (under the pregame boards first), Pause holds it, a step begins the game without it.
        Assert.True(page.PregameUp); page.TipOffCommand.Execute(null); Assert.True(page.Running); page.Play(0.5); Assert.True(page.MomentUp && !page.PregameUp); page.PlayPause(); Assert.False(page.Running); Assert.True(page.MomentUp); double at = page.MomentAt; page.StepOne(); Assert.False(page.MomentUp); Assert.True(page.Result.Plays.Count > 0); Assert.True(at < page.MomentAt + 1e-9);
        // The last horn with nothing won: straight to the boards.
        page.SimToEnd(); Assert.False(page.MomentUp); Assert.True(page.FinalUp);
    }, shows: true);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_title_won_brings_the_trophy_before_the_boards(bool played) => OnPage("BOS", (w, page, s, court, settle, shot) =>
    {
        Give(page, n => n with { HomePrize = "NBA CHAMPIONS", AwayPrize = "NBA CHAMPIONS", Theme = n.Theme with { Trophy = true } }); page.PauseAtBreaks = false;
        if (played) page.PlayThrough(0.5); else page.SimToEnd();
        // (The test turns the clock itself.)
        ((Avalonia.Threading.DispatcherTimer)typeof(LiveGameViewModel).GetField("_timer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(page)!).Stop(); Assert.True(page.Complete && page.MomentUp && !page.BoardUp && !page.ShowBreak); Assert.Equal(page.HomeScore > page.AwayScore, page.Moment!.HomeWon); Assert.Equal((page.HomeScore, page.AwayScore), (page.MatchFrame!.HomeScore, page.MatchFrame.AwayScore)); string box = Box(page), said = page.Commentary; int k = 0;
        for (double t = 0; page.MomentUp; t += 0.1) { page.Play(0.1); if (page.MomentUp && k < 3 && page.MomentAt > new[] { 3, 6.0, 12.5 }[k]) { page.PixelWhole = k == 2; shot($"trophy-{played}-{k++}"); page.PixelWhole = false; } if (!played && t > 5) page.SkipMomentCommand.Execute(null); }
        Assert.True(page.FinalUp); if (played && Dir != null) Assert.Equal(3, k); Assert.Equal((box, said), (Box(page), page.Commentary));
    }, shows: true);

    /// <summary>In real careers, as they come: the champions of 2025-26 raise their banner on opening night, and a college honours its seniors at its last home game.</summary>
    [AvaloniaTheory]
    [InlineData("NYK", MomentKind.Banner, 4.1)]
    [InlineData("Duke", MomentKind.Seniors, 4.6)]
    public void A_careers_own_nights_come_as_they_should(string club, MomentKind kind, double at) => OnPage(club, (w, page, s, court, settle, shot) =>
    {
        page.Play(0.05); Assert.True(page.MomentUp); Assert.Equal(kind, page.Moment!.Parts[0].Kind); if (kind == MomentKind.Seniors) Assert.Equal(s.World.College!.FinalYear(s.HumanTeam), page.PixelNight!.Seniors); else Assert.Equal(new TitleWon("NBA", "CHAMPIONS", "2025-26"), Assert.Single(page.PixelNight!.Raise));
        while (page.MomentUp && page.MomentAt < at) page.Play(0.05); shot($"{club}-close"); page.PixelWhole = true; shot($"{club}-whole"); page.PixelWhole = false; while (page.MomentUp) page.Play(0.1); page.Play(0.1); Assert.True(page.Result.Plays.Count > 0);
    }, until: kind == MomentKind.Seniors ? s => s.World.College!.LastHomeGame(s.HumanTeam.Id) is { Played: false } g && g.Date == s.Today : null);
}
