using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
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

/// <summary>Visual run V28 (`claude/danny-pixel-100-ideas-dec28.md`, group 11: 53, 80): the side all over the man who won it at the horn, and a ball caught in the stands and thrown back.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun28Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun28Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);
    private static readonly PixelKit Green = PixelKit.Of(0xFF007A33, 0xFFBA9653), White = PixelKit.Of(0xFFF2F4F8, 0xFF00538C);
    private static PixelMatch Match(ArenaNight? night = null, ArenaDress? dress = null, CourtMarkings lines = CourtMarkings.Nba) => new(new PixelArena(PixelCourt.House(dress ?? new ArenaDress("#007A33", "#BA9653", "#F4F1EA", "BOSTON", "CELTICS", "", null, "BOS", false), lines, 0xFF007A33, 0xFFF2F4F8, night)), Green, White, p => PlayerLook.Of(p, Day), p => p.Id % 55);
    private static readonly Dictionary<int, List<Choreography>> _games = new();
    private static List<Choreography> Trips(int seed) { if (_games.TryGetValue(seed, out var all)) return all; all = new(); MovementProbe.Play(seed, all.Add, stoppages: true, farBenches: true); return _games[seed] = all; }
    private static readonly int[] Seeds = { 3, 5, 8, 13 };

    private static void Save(PixelCanvas c, string name, int k = 1, int x0 = 0, int y0 = 0, int w = 0, int h = 0)
    {
        if (Dir == null) return; if (w == 0) (w, h) = (c.W, c.H); var px = new int[w * k * h * k]; for (int y = 0; y < h * k; y++) for (int x = 0; x < w * k; x++) px[y * w * k + x] = (int)(c.Get(x0 + x / k, y0 + y / k) | 0xFF000000);
        using var b = new SKBitmap(new SKImageInfo(w * k, h * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); Directory.CreateDirectory(Dir); using var f = File.Create(Path.Combine(Dir, $"v28-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }

    // ---------------------------------------------------------------- 80: the ball in the stands
    /// <summary>Only a ball the game had go out over a baseline; it leaves the line where it crossed, is in his hands while he has it, comes back into the hands of the man who takes it out as he is ready for it, and never jumps. Nobody's feet are moved, and a paused picture drawn again is the same.</summary>
    [Fact]
    public void A_ball_in_the_stands_comes_back()
    {
        int outs = 0, ends = 0, caught = 0, back = 0; double worst = 0, least = 99, most = 0, off = 0; string at = "";
        foreach (int seed in Seeds)
        {
            var all = Trips(seed); var m = Match(); m.Marks.Show = 0;
            for (int i = 0; i + 1 < all.Count; i++)
            {
                var c = all[i]; outs += c.OutOfBounds.Count; if (c.OutOfBounds.Count == 0) { Assert.Null(PixelThrowback.Of(c, m.Arena, false)); continue; }
                double cross = c.OutOfBounds[^1]; bool line = c.Drawn!.At(cross).Ball.X is < 1 or > 93; if (line) ends++; var toss = PixelThrowback.Of(c, m.Arena, false); if (toss == null) continue; caught++; Assert.True(line);
                var n = all[i + 1]; var w = PixelThrowback.Next(toss, c.Length, n); Assert.True(w.Leaves >= w.Caught + PixelThrowback.Keeps - 1e-9); least = Math.Min(least, w.Leaves - w.Caught); most = Math.Max(most, w.Leaves - w.Caught); if (n.InboundFrom != null && n.HuddleAt == null) { back++; Assert.True(n.Drawn!.At(w.Lands + 0.06).Holder == n.Inbounder, $"{seed} {i}"); }
                (double X, double Y)? was = null; int k = 0; void Play(Choreography s, double from, double to, double shift)
                {
                    for (double t = from; t <= to; t += 1 / 60.0)
                    {
                        var f = s.Sample(t); m.Draw(f); double own = t - shift; for (int q = 0; q < 10; q++) Assert.Equal(PixelArena.Sx(f.Players[q].X), m.Feet[q].X, 6);
                        if (was is { } p && Math.Sqrt(Math.Pow(m.BallAt.X - p.X, 2) + Math.Pow(m.BallAt.Y - p.Y, 2)) is var d && own > 0.01 && d > worst) (worst, at) = (d, $"{seed} {i} {own:0.00} after it crossed, caught {PixelThrowback.Flies}, back {w.Leaves - w.Crossed:0.00}"); was = m.BallAt;
                        if (own > PixelThrowback.Flies + 0.02 && own < w.Leaves - w.Crossed - 0.02) { Assert.True(m.InTheCrowd(t) != null && m.Crowd.Catch is { Done: false }); off = Math.Max(off, Math.Abs(m.BallAt.X - toss.Who.X - (PixelThrowback.Out + 7) * toss.Who.Dir)); Assert.InRange(toss.Who.Y - m.BallAt.Y, 22, 46); }
                        if (k++ % 12 == 0) { var px = m.Frame.Px.ToArray(); m.Draw(s.Sample(t)); Assert.True(px.AsSpan().SequenceEqual(m.Frame.Px), $"{seed} {i} {own:0.00}"); }
                    }
                }
                Play(c, cross - 0.5, c.Length, cross); was = null; m.Draw(c.Sample(c.Length)); was = m.BallAt; Play(n, 0, Math.Min(n.Length, w.Lands + 1.2), w.Crossed); Assert.Null(m.Crowd.Catch);
            }
        }
        _out.WriteLine($"{outs} misses out of bounds in four games, {ends} of them over a baseline, {caught} caught in the stands, {back} thrown to a man taking it out; he keeps it {least:0.0} to {most:0.0} s; the ball moves at most {worst:0.0} px in a sixtieth of a second ({at}), and is within {off:0.0} px of his hands");
        Assert.InRange(caught, 4, 14); Assert.True(back >= 3 && worst < 7 && off < 8);
    }

    /// <summary>One skipped over isn't in anybody's hands in the next trip: it lies where the choreography has it.</summary>
    [Fact]
    public void A_trip_opened_by_itself_has_no_ball_in_the_stands()
    {
        var all = Trips(8); var m = Match(); int i = Enumerable.Range(0, all.Count - 1).First(k => PixelThrowback.Of(all[k], m.Arena, false) != null); m.Draw(all[i].Sample(0.5)); m.Draw(all[i + 1].Sample(0.2)); Assert.Null(m.InTheCrowd(0.2)); Assert.Null(m.Crowd.Catch);
        // (And one opened at its end, by a step, has.)
        m = Match(); m.Draw(all[i].Sample(all[i].Length)); m.Draw(all[i + 1].Sample(0.2)); Assert.NotNull(m.InTheCrowd(0.2));
    }

    /// <summary>A man already at the line has the ball in his hands early: it is there by then, however long there was for it.</summary>
    [Fact]
    public void It_is_back_before_he_needs_it()
    {
        var all = Trips(8); var m = Match(); int n = 0; for (int i = 0; i + 1 < all.Count; i++) if (PixelThrowback.Of(all[i], m.Arena, false) is { } toss && all[i + 1] is var x && x.InboundFrom != null && x.HuddleAt == null)
        {
            var was = x.Ball.ToList(); foreach (double has in new[] { 0.6, 0.9, 1.3, was[2].T0 }) { x.Ball[0] = was[0] with { T1 = Math.Max(0.01, has - 0.8) }; x.Ball[1] = was[1] with { T0 = x.Ball[0].T1, T1 = has }; x.Ball[2] = was[2] with { T0 = has }; var k = PixelThrowback.Next(toss, all[i].Length, x); n++; Assert.True(k.Lands <= has + 1e-6 && k.Leaves >= k.Caught && k.Takes > 0.2, $"{has}: caught {k.Caught:0.00}, leaves {k.Leaves:0.00}, lands {k.Lands:0.00}"); }
            for (int q = 0; q < 3; q++) x.Ball[q] = was[q];
        }
        Assert.True(n > 0);
    }

    /// <summary>At a timeout's still picture a man on the floor has the ball: nobody in the stands holds his arms round nothing, then or after it.</summary>
    [Fact]
    public void A_timeouts_still_picture_ends_it()
    {
        var all = Trips(8); var m = Match(); int i = Enumerable.Range(0, all.Count - 1).First(k => PixelThrowback.Of(all[k], m.Arena, false) != null); for (double t = all[i].Length - 1; t < all[i].Length; t += 0.05) m.Draw(all[i].Sample(t)); m.Draw(all[i].Sample(all[i].Length)); Assert.NotNull(m.Crowd.Catch);
        var next = all[i + 1]; var still = PossessionChoreographer.Build(next.Input with { Events = Array.Empty<PlayEvent>() }); m.Draw(still.Sample(0)); Assert.Null(m.Crowd.Catch); m.Draw(next.Sample(0)); Assert.Null(m.Crowd.Catch); m.Draw(next.Sample(0.4)); Assert.Null(m.InTheCrowd(0.4));
    }

    /// <summary>A view made again while the ball is up there has it there still.</summary>
    [Fact]
    public void A_view_made_again_keeps_it()
    {
        var all = Trips(8); var m = Match(); int i = Enumerable.Range(0, all.Count - 1).First(k => PixelThrowback.Of(all[k], m.Arena, false) != null); m.Draw(all[i].Sample(all[i].Length)); m.Draw(all[i + 1].Sample(0.1)); var at = m.BallAt;
        var again = new PixelMatch(m.Arena, Green, White, p => PlayerLook.Of(p, Day), p => p.Id % 55); again.TakeOver(m); again.Draw(all[i + 1].Sample(0.1)); Assert.Equal(at, again.BallAt); Assert.NotNull(again.Crowd.Catch);
    }

    // ---------------------------------------------------------------- 53: won at the horn
    private static GameResult Quick(int seed) { var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1)); var (h, a) = (l.Teams[seed % 10], l.Teams[seed % 10 + 1]); h.Tactic = new Tactic(); a.Tactic = new Tactic(); var live = new GameSimulator(MovementProbe.NoRest).StartLive(h, a, Rules.Nba, (ulong)seed, Day); while (!live.Complete) live.Step(); return live.Result; }
    private static (int Home, int Away)? _won;
    /// <summary>The first probe games won at the horn by the home side and by the visitors.</summary>
    private static (int Home, int Away) Won() { if (_won is { } w) return w; int h = -1, a = -1; for (int s = 1; (h < 0 || a < 0) && s < 900; s++) { var r = Quick(s); if (PixelMob.Winner(r.Plays, r.Periods) is { } x) { if (x.Home && h < 0) h = s; else if (!x.Home && a < 0) a = s; } } return (_won = (h, a)).Value; }

    /// <summary>He is the winning side's man, his was the last basket, and without it they hadn't won. Most games have nobody.</summary>
    [Fact]
    public void Only_a_shot_that_won_it_at_the_horn()
    {
        int n = 0, games = 150; for (int s = 1; s <= games; s++)
        {
            var r = Quick(s); if (PixelMob.Winner(r.Plays, r.Periods) is not { } won) continue; n++; Assert.Equal(r.Home.Points > r.Away.Points, won.Home); int k = r.Plays.FindLastIndex(e => e.Made); var e = r.Plays[k]; Assert.True(e.Actor == won.Who && e.Clock <= 1.3); Assert.True((won.Home ? r.Away : r.Home).Points >= (won.Home ? r.Home : r.Away).Points - 3);
            Assert.DoesNotContain(r.Plays.Skip(k + 1), x => x.Kind is not (PlayKind.PeriodEnd or PlayKind.OffensiveRebound or PlayKind.DefensiveRebound));
        }
        _out.WriteLine($"{n} of {games} games won at the horn"); Assert.InRange(n, 1, games / 10);
    }

    /// <summary>Until the shot is in, the last trip is the same as with a miss; from then on his side has its arms up, the other hasn't, and nobody's feet are moved.</summary>
    [Fact]
    public void Arms_go_up_when_it_is_in_and_not_before()
    {
        foreach (var (seed, home) in new[] { (Won().Home, true), (Won().Away, false) })
        {
            var c = Trips(seed)[^1]; var (t, e) = c.Moments.Last(x => x.E.Kind == PlayKind.Shot); Assert.True(e.Made); var beats = new PixelBeats(c); Assert.Equal(5, beats.All.Count(b => b.Act == Act.Cheer && b.To > c.Length)); Assert.All(beats.All.Where(b => b.Act == Act.Cheer && b.To > c.Length), b => Assert.True(b.Slot < 5 == home && b.From > t));
            var m = Match(); int up = 0; for (double at = 0; at < c.Length; at += 1 / 30.0) { var f = c.Sample(at); m.Draw(f); for (int i = 0; i < 10; i++) { Assert.Equal(PixelArena.Sx(f.Players[i].X), m.Feet[i].X, 6); if (m.Acts[i] == Act.Cheer) { Assert.True(at > t && i < 5 == home); up++; } } } Assert.True(up > 40, $"{up}");
        }
    }

    /// <summary>He is at half court first, his side is round him within three seconds, the bench too, nobody goes through him, all of them at a man's pace; then the two lines form as they do after any game, with nobody twice on the floor. After a title the trophy follows; without such a shot there is no such act.</summary>
    [AvaloniaFact]
    public void His_side_is_all_over_him()
    {
        var s = Boston(); int N(Player p) => p.Id % 55;
        foreach (bool home in new[] { true, false }) foreach (string end in new[] { "hands", "prize", "podium", "storm" })
        {
            var c = Trips(home ? Won().Home : Won().Away)[^1]; var (m0, n) = Floor(s, s.HumanTeam, Guest(s), null, x => end switch { "prize" => x with { HomePrize = "NBA CHAMPIONS", AwayPrize = "NBA CHAMPIONS" }, "podium" => x with { HomePrize = "GOLD", AwayPrize = "GOLD", Games = 2028 }, "storm" => x with { Upset = true, Students = true, StudentSize = 1 }, _ => x }); var m = m0;
            // (The probe's games have no benches: the two real squads sit on them.)
            var squads = s.HumanTeam.Roster.Take(12).Concat(Guest(s).Roster.Take(12)).ToList(); var c2 = PossessionChoreographer.Build(c.Input with { Dressed = c.Players.Concat(squads).ToArray(), HomeDressed = c.Players.Take(5).Concat(squads.Take(12)).ToHashSet() });
            var f = c2.Sample(c2.Length); var hero = PixelMob.Winner(c.Input.Events, 4)!.Value.Who; Assert.Contains(hero, f.Who); var star = new PixelStar(hero, home, "BOS", new[] { ("31", "POINTS"), ("9", "REBOUNDS"), ("7", "ASSISTS"), ("4-9", "THREES") });
            var show = PixelProgram.Closing(n, home, f.Who, N, star, hero)!; bool storm = PixelProgram.Storms(n, home); Assert.Equal(end == "prize" ? new[] { MomentKind.Mob, MomentKind.Trophy } : end == "podium" ? new[] { MomentKind.Mob, MomentKind.Podium } : storm ? new[] { MomentKind.Mob, MomentKind.Star } : new[] { MomentKind.Mob, MomentKind.Handshake, MomentKind.Star }, show.Parts.Select(p => p.Kind)); Assert.DoesNotContain(PixelProgram.Closing(n, home, f.Who, N, star)!.Parts, p => p.Kind == MomentKind.Mob); Assert.DoesNotContain(PixelProgram.Closing(n, !home, f.Who, N, star, hero)!.Parts, p => p.Kind == MomentKind.Mob);
            Assert.Contains(hero.Name, show.Says(1)); for (double t = Math.Max(0, c2.Length - 4); t < c2.Length; t += 0.05) m.Draw(c2.Sample(t)); m.Draw(f); double first = -1, full = -1, fast = 0, hop = 0; int round = 0; var was = new Dictionary<PixelMan, Spot>();
            for (double t = 0; t < show.Length; t += 1 / 30.0)
            {
                m.Draw(f, show, t); var cast = m.Stage!.Cast; var men = cast.Where(a => a.Home == home && a.Who != null && a.On(t)).ToList(); Assert.Equal(cast.Count(a => a.Who != null), cast.Where(a => a.Who != null).Select(a => a.Who).Distinct().Count());
                var him = men.Single(a => a.Who == hero); foreach (var a in cast) { var p = a.Place(t); if (was.TryGetValue(a.Art, out var q)) { fast = Math.Max(fast, p.DistanceTo(q) * 30); } was[a.Art] = p; Assert.InRange(p.X, 0, 100); }
                if (t < show.Main.From) { if (first < 0 && him.Place(t).DistanceTo(new(47, storm ? 43 : 27)) < 0.3) first = t; int near = men.Count(a => a != him && a.Place(t).DistanceTo(him.Place(t)) < 7); round = Math.Max(round, near); if (full < 0 && near >= 8) full = t; if (first >= 0) foreach (var a in men.Where(a => a != him)) Assert.True(a.Place(t).DistanceTo(him.Place(t)) > 1.5, $"{t}"); }
                // (Whoever has a trophy or a medal faces us with it.)
                if (end is "prize" or "podium" && t > show.Length - 1) foreach (var a in men.Where(a => a.Slot >= 0)) Assert.True(a.Looks.Where(l => t >= l.T).Select(l => l.X).DefaultIfEmpty(0).Last() == 0, $"{end} {t}");
                if (Dir != null && ((int)Math.Round(t * 30)) % 15 == 0 && t < show.Main.From + 2.6) Save(m.Frame, $"mob-{(home ? "home" : "away")}-{end}-{t:0.0}", 2, 285, 68, 430, 280);
            }
            _out.WriteLine($"{(home ? "home" : "away")} {end}: he is there after {first:0.0} s, eight round him after {full:0.0}, {round} at most; top speed {fast:0} ft/s; {show.Length:0.0} s in all"); Assert.InRange(first, 0.4, 2.4); Assert.InRange(full, first, 3.3); Assert.True(round >= 10 && fast < 45, $"{round} {fast}"); Assert.True(show.Length <= 19);
        }
    }

    /// <summary>Wherever the last trip leaves them, and with a man hurt, nobody is hurried into the act after it, and nobody hurt is in it.</summary>
    [AvaloniaFact]
    public void The_next_act_waits_for_them()
    {
        var s = Boston(); int N(Player p) => p.Id % 55; int games = 0; double top = 0;
        for (int seed = 1; seed < 400 && games < 6; seed++)
        {
            if (Quick(seed) is not { } r || PixelMob.Winner(r.Plays, r.Periods) is not { } won) continue; games++; var c = Trips(seed)[^1]; var f = c.Sample(c.Length); var (m, n) = Floor(s, s.HumanTeam, Guest(s)); var hurt = f.Who.Skip(won.Home ? 0 : 5).Take(5).First(p => p != f.Who[Array.FindIndex(f.Who, q => q.Id == won.Who.Id)]); m.People = new CourtPeople { Hurt = new Dictionary<Player, Knock> { [hurt] = Knock.Leg } };
            var show = PixelProgram.Closing(n, won.Home, f.Who, N, null, f.Who.First(q => q.Id == won.Who.Id))!; m.Draw(f); var was = new Dictionary<PixelMan, Spot>();
            for (double t = 0; t < show.Main.From + 2.5; t += 1 / 30.0) { m.Draw(f, show, t); foreach (var a in m.Stage!.Cast) { var p = a.Place(t); if (was.TryGetValue(a.Art, out var q)) top = Math.Max(top, p.DistanceTo(q) * 30); was[a.Art] = p; if (a.Who == hurt && t < show.Main.From) Assert.Empty(a.Does); } }
        }
        _out.WriteLine($"{games} games, top speed {top:0} ft/s"); Assert.True(games >= 5 && top < 42, $"{games} {top}");
    }

    private static GameSession? _boston;
    private static GameSession Boston() { if (_boston != null) return _boston; var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams.First(t => t.Abbreviation == "BOS").Id, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home)) s.AdvanceDay(); return _boston = s; }
    private static Team Guest(GameSession s) => s.MyGames().First(g => g.Date == s.Today).Opponent;
    private static (PixelMatch Match, ArenaNight Night) Floor(GameSession s, Team home, Team away, CollegeGame? game = null, Func<ArenaNight, ArenaNight>? change = null)
    { var dress = LiveGameViewModel.DressFor(s, home, away, game); var night = ArenaNight.For(s, home, away, game, dress); if (change != null) night = change(night); return (Match(night, dress, s.IsCollegeProgram(home) ? CourtMarkings.College : CourtMarkings.Nba), night); }

    // ---------------------------------------------------------------- for looking at
    [AvaloniaFact]
    public void Look()
    {
        if (Dir == null) return; var s = Boston(); var cw = s.World.College!; Team C(string a) => cw.Programs.First(t => t.City == a); const int w = 150, h = 130, n = 8;
        foreach (var (name, home, away) in new[] { ("nba", s.HumanTeam, Guest(s)), ("college", C("Duke"), C("Virginia")) })
        {
            var (m, _) = Floor(s, home, away); m.Marks.Show = 0; int got = 0;
            foreach (int seed in Seeds) for (int i = 0; i + 1 < Trips(seed).Count && got < 7; i++)
            {
                var (c, x) = (Trips(seed)[i], Trips(seed)[i + 1]); if (i < 6 || PixelThrowback.Of(c, m.Arena, false) is not { } toss) continue; got++; var back = PixelThrowback.Next(toss, c.Length, x); double cross = toss.Crossed, until = back.Lands - back.Crossed; var strip = new PixelCanvas(w * n, h); int k = 0;
                double[] when = { 0.05, 0.4, 0.72, 1.2, until - 0.95, until - 0.72, until - 0.35, until + 0.1 };
                for (double t = cross - 0.6; k < n; t += 1 / 60.0) { bool one = t <= c.Length; double own = t - cross; if (!one && t - c.Length > x.Length) break; m.Draw(one ? c.Sample(t) : x.Sample(t - c.Length)); if (own < when[k]) continue; int x0 = toss.Who.Dir > 0 ? toss.Who.X - 40 : toss.Who.X - w + 40; for (int j = 0; j < h; j++) for (int q = 0; q < w - 2; q++) strip.Set(k * w + q, j, m.Frame.Get(x0 + q, toss.Who.Y - 80 + j)); k++; }
                Save(strip, $"ball-{name}-{got}", 2);
            }
        }
    }

    /// <summary>For looking at, only when asked: a real career on the page, both cameras. HW_CROWD: clubs' abbreviations or names (DEN,NYK,Duke). A season is played a game at a time, club by club, until one of them wins one at the horn; that one is watched from the start: the first two balls in the stands, and the end.</summary>
    [AvaloniaFact]
    public void A_real_game_won_at_the_horn()
    {
        if (Environment.GetEnvironmentVariable("HW_CROWD") is not { Length: > 0 } ask || Dir == null) return; string club = "";
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? w = null; PixelCourt.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            GameSession New() { var teams = RealWorldData.NewWorld(2026, 2026); var me = teams.League.Teams.Concat(teams.World.Clubs).Concat(teams.World.College!.Programs).First(t => t.Abbreviation == club && teams.League.Teams.Contains(t) || t.FullName.Contains(club) || t.City == club); return GameSession.NewGame(2026, me.Id, null); }
            DateOnly night = default; int games = 0;
            foreach (string one in ask.Split(','))
            {
                club = one; games = 0; for (var s = New(); games < 82 && night == default && s.Today < new DateOnly(2027, 4, 1);) { if (!s.MyGames().Any(g => g.Date == s.Today && !g.Played)) { s.AdvanceDay(); continue; } var (l, p) = s.BeginLiveDay(); var on = s.Today; while (!l!.Complete) l.Step(); games++; if (PixelMob.Winner(l.Result.Plays, l.Result.Periods) is { } won && (won.Home ? l.Result.Home.Team : l.Result.Away.Team) == s.HumanTeam) night = on; s.FinishLiveDay(l, p); }
                _out.WriteLine($"{club}: {games} games, won at the horn on {night}"); if (night != default) break;
            }
            if (night == default) return;
            var c = New(); while (c.Today < night) { if (!c.MyGames().Any(g => g.Date == c.Today && !g.Played)) { c.AdvanceDay(); continue; } var (l, p) = c.BeginLiveDay(); while (!l!.Complete) l.Step(); c.FinishLiveDay(l, p); }
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); var (live, played) = c.BeginLiveDay(); vm.AttachSession(c); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; page.Play(0.05); if (page.MomentUp) page.SkipMomentCommand.Execute(null);
            PixelCourt? court = null; using var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900));
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            // (The page's own clock runs on while it settles: a moment is put back to its time.)
            void Shot(string name, double? at = null) { foreach (bool whole in new[] { false, true }) { page.PixelWhole = whole; Settle(); if (at is { } x) { page.MomentAt = x; b.Render(court!); } using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); f.Render(w!); Directory.CreateDirectory(Dir!); f.Save(Path.Combine(Dir!, $"v28-page-{club.ToLowerInvariant()}-{name}{(whole ? "-whole" : "")}.png")); } page.PixelWhole = false; Settle(); if (at is { } y) page.MomentAt = y; }
            Settle(); court = w.GetVisualDescendants().OfType<PixelCourt>().First(x => x.Name == "PixelMatch"); int balls = 0, steps = 0; Choreography? was = null; bool watching = false; double left = 0;
            for (; steps < 120_000 && !page.Complete; steps++)
            {
                page.Play(0.05); if (page.Complete) break; if (page.MatchFrame is not { Script: { } script } now) continue; if (was != script) { was = script; watching = script.OutOfBounds.Count > 0; }
                if (left > 0) { left -= 0.05; b.Render(court); if (balls < 6 && left is > 0.4 and < 0.46 or > 2.1 and < 2.16) { balls++; Shot($"ball-{balls}"); } }
                else if (watching && now.Time > script.OutOfBounds[^1] - 0.5) { b.Render(court); if (court.Match!.InTheCrowd(now.Time) != null) left = 3.2; }
                else if (script.HornAt != null && script.Input.Events[0].Period >= script.Input.Periods && now.Time > script.HornAt - 0.6) b.Render(court);
            }
            Settle(); _out.WriteLine($"{page.AwayTeam.FullName} {live!.Result.Away.Points} at {page.HomeTeam.FullName} {live.Result.Home.Points}; {page.Commentary}; acts {string.Join(", ", page.Moment?.Parts.Select(p => p.Kind.ToString()) ?? Array.Empty<string>())}"); Assert.Equal(MomentKind.Mob, page.Moment!.Parts[0].Kind);
            for (int i = 0; page.MomentUp && page.MomentAt < 5; i++) { page.Play(0.05); b.Render(court); if (i is 14 or 30 or 60 or 86) Shot($"mob-{i}", page.MomentAt); }
            var ms = court.FrameMs.Skip(5).OrderBy(x => x).ToList(); _out.WriteLine($"{ms.Count} frames, median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms"); Assert.Null(PixelCourt.LastRenderError);
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
