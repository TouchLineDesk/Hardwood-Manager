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

/// <summary>Visual run V19 (`claude/danny-pixel-100-ideas-dec28.md`, group 3: 47, 49, 51, 93, 94, 95): the big moments.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun19Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun19Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static readonly Dictionary<int, List<Choreography>> _games = new();
    private static List<Choreography> Trips(int seed = 3) { if (_games.TryGetValue(seed, out var all)) return all; all = new(); MovementProbe.Play(seed, all.Add, stoppages: true, farBenches: true); return _games[seed] = all; }

    private static void Save(PixelCanvas c, string name, int k = 1, int x0 = 0, int y0 = 0, int w = 0, int h = 0)
    {
        if (Dir == null) return; if (w == 0) (w, h) = (c.W, c.H); var px = new int[w * k * h * k]; for (int y = 0; y < h * k; y++) for (int x = 0; x < w * k; x++) px[y * w * k + x] = (int)(c.Get(x0 + x / k, y0 + y / k) | 0xFF000000);
        using var b = new SKBitmap(new SKImageInfo(w * k, h * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); Directory.CreateDirectory(Dir); using var f = File.Create(Path.Combine(Dir, $"v19-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }

    private static (PixelMatch Match, ArenaNight Night) Floor(GameSession s, Team home, Team away, CollegeGame? game = null, Func<ArenaNight, ArenaNight>? change = null)
    {
        var dress = LiveGameViewModel.DressFor(s, home, away, game); var night = ArenaNight.For(s, home, away, game, dress); if (change != null) night = change(night);
        var (kit, trim) = LiveGameViewModel.HomeKits(home.PrimaryColor, home.SecondaryColor); uint U(Avalonia.Media.Color c) => PixelCanvas.Rgb(c.R, c.G, c.B); uint white = 0xFFF2F4F8, at = PixelCanvas.Hex(away.PrimaryColor);
        return (new PixelMatch(new PixelArena(PixelCourt.House(dress, s.IsCollegeProgram(home) ? CourtMarkings.College : CourtMarkings.Nba, U(kit), white, night)), PixelKit.Of(U(kit), U(trim)), PixelKit.Of(white, PixelKit.Contrast(at, white) > 2 ? at : PixelHead.Ink), p => PlayerLook.Of(p, s.Today), p => p.Id % 55), night);
    }

    private static GameSession? _boston;
    private static GameSession Boston() { if (_boston != null) return _boston; var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams.First(t => t.Abbreviation == "BOS").Id, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home)) s.AdvanceDay(); return _boston = s; }
    private static Team Guest(GameSession s) => s.MyGames().First(g => g.Date == s.Today).Opponent;

    // ---------------------------------------------------------------- in play
    /// <summary>In a rivalry game a man who has dunked over the man guarding him looks at him: only then, only at that man, on his own feet where the frame has them; on any other night nobody does.</summary>
    [AvaloniaFact]
    public void A_stare_after_a_dunk_over_a_rival()
    {
        var s = Boston(); int dunks = 0, over = 0, looks = 0, frames = 0; bool shot = false; var hard = new List<double>();
        foreach (int seed in new[] { 3, 4, 10 })   // run 588: with 10, where the look begins before the trip is over (3 and 4 have one such dunk, at the very end of its trip)
        {
            var (m, _) = Floor(s, s.HumanTeam, Guest(s), null, n => n with { Rivalry = true }); var game = Trips(seed);
            for (int g = 0; g < game.Count; g++)
            {
                var c = game[g]; if (!c.Moments.Any(x => Choreography.IsDunk(x.E) && x.E.Made)) continue; var plain = new PixelBeats(c); dunks += plain.All.Count(b => b.Act == Act.Dunk); Assert.DoesNotContain(plain.All, b => b.Act == Act.Stare);
                foreach (var (_, e) in c.Moments) if (Choreography.IsDunk(e) && e.Made && e.Contest is { } x) hard.Add(x);
                PixelGestures.Stares(plain); var said = plain.All.Where(b => b.Act == Act.Stare).ToList(); over += said.Count; if (said.Count == 0) continue;
                foreach (var b in said) { var e = c.Moments.Select(x => x.E).Last(e => e.Actor == c.Players[b.Slot] && Choreography.IsDunk(e)); Assert.True(e.Made && e.Defender == c.Players[b.With] && e.Contest >= PixelGestures.OverHim && b.With / 5 != b.Slot / 5); Assert.DoesNotContain(plain.All, x => x.Act == Act.Cheer && x.Slot == b.Slot && x.At == b.At); }
                foreach (var t in new[] { c, g + 1 < game.Count ? game[g + 1] : null }) if (t != null) for (double at = 0; at < (t == c ? t.Length : 2); at += 1 / 30.0)
                {
                    var f = t.Sample(Math.Min(at, t.Length)); m.Draw(f); int who = Array.IndexOf(m.Acts, Act.Stare); if (who < 0) continue; frames++; Assert.Equal(PixelArena.Sx(f.Players[who].X), m.Feet[who].X, 6); if (t == c && at >= c.Length - 0.2) looks++;
                    if (said.Count > 0 && (int)Math.Round(at * 30) % 6 == 0) { int x = (int)m.Feet[who].X, y = (int)m.Feet[who].Y; Save(m.Frame, $"stare-{seed}-{g:000}-{(t == c ? 0 : 1)}{at:0.0}", 3, x - 70, y - 60, 140, 80); shot = true; }
                }
            }
        }
        _out.WriteLine($"{dunks} dunks, contests {string.Join(" ", hard.OrderBy(x => x).Select(x => x.ToString("0")))}; {over} over a man, {frames / 30.0 / Math.Max(1, over):0.0} s each"); Assert.True(over > 0 && looks > 0 && over < dunks); Assert.True(frames > 0 && (shot || Dir == null));
        var (calm, _) = Floor(s, s.HumanTeam, Guest(s), null, n => n with { Rivalry = false }); foreach (var c in Trips(3).Where(c => c.Moments.Any(x => Choreography.IsDunk(x.E) && x.E.Made && x.E.Contest >= PixelGestures.OverHim))) for (double at = 0; at < c.Length; at += 0.2) { calm.Draw(c.Sample(at)); Assert.DoesNotContain(Act.Stare, calm.Acts); }
    }

    /// <summary>Two men of the side on a run jump into each other at the timeout after it: after eight points without an answer, never the other side's, their feet where the huddle has them and their chests together at the top.</summary>
    [AvaloniaFact]
    public void Two_men_jump_into_each_other_after_a_run()
    {
        var s = Boston(); var (m, _) = Floor(s, s.HumanTeam, Guest(s)); int stops = 0, bumps = 0; bool shot = false;
        foreach (int seed in new[] { 3, 4 }) foreach (var c in Trips(seed).Where(c => c.HuddleAt != null)) foreach (int run in new[] { 9, -8, 7 })
        {
            m.People = new CourtPeople { Run = run }; m.Draw(Trips(seed)[0].Sample(0)); var seen = new HashSet<int>(); double near = 99; stops++;
            for (double t = c.HuddleAt!.Value - 0.5; t < c.HuddleAt.Value + 1.4; t += 1 / 30.0)
            {
                var f = c.Sample(t); m.Draw(f); var two = Enumerable.Range(0, 10).Where(i => m.Acts[i] == Act.Bump).ToList(); if (two.Count == 0) continue; Assert.Equal(2, two.Count); foreach (int i in two) { seen.Add(i); Assert.Equal(run > 0, i < 5); Assert.Equal(PixelArena.Sx(f.Players[i].X), m.Feet[i].X, 6); }
                if (m.Poses[two[0]].Air > 6) { near = Math.Min(near, Math.Abs(m.Feet[two[0]].X + m.Poses[two[0]].Rock - m.Feet[two[1]].X - m.Poses[two[1]].Rock)); if (!shot && run > 0 && m.Poses[two[0]].Air > 10.5) { shot = true; Save(m.Frame, "bump", 2); } }
            }
            if (Math.Abs(run) < PixelGestures.RunFrom) Assert.Empty(seen); else if (seen.Count > 0) { bumps++; Assert.True(near is > 5 and < 12, $"{near} {seed} {run}"); }
        }
        _out.WriteLine($"{stops} timeouts looked at, {bumps} with a jump"); Assert.True(bumps >= stops * 2 / 3 * 0.8);
    }

    /// <summary>The points without an answer are the commentary's own count.</summary>
    [Fact]
    public void The_run_is_the_one_the_commentary_counts()
    {
        var w = RealWorldData.NewWorld(2026, 2026); var (home, away) = (w.League.Teams[3], w.League.Teams[8]); var r = new GameSimulator().Simulate(home, away, w.League.Rules, 77, keepLog: true, date: new DateOnly(2026, 11, 5)); var calls = new GameCalls(); int far = 0, h = 0, a = 0;
        for (int i = 0; i < r.Plays.Count; i++) { calls.For(new[] { r.Plays[i] }, r.Home, r.Away, h, a, "A", "B", 4, 6); (h, a) = (r.Plays[i].HomeScore, r.Plays[i].AwayScore); int run = CourtPeople.Read(home, away, r.Plays.Take(i + 1).ToList(), r.Home.Lines, r.Injuries, new DateOnly(2026, 11, 5)).Run; Assert.Equal(calls.Run, run); far = Math.Max(far, Math.Abs(run)); }
        _out.WriteLine($"{r.Plays.Count} plays, longest run {far}"); Assert.True(far >= 8);
    }

    // ---------------------------------------------------------------- the board
    /// <summary>The other games' scores are the ones the page's own line gives at every break, and their finals after regulation; the board gives them a page in three once a period is over, never one of tonight's two sides and no other league's.</summary>
    [AvaloniaFact]
    public void The_board_has_the_nights_other_scores()
    {
        var s = GameSession.NewGame(2026, 5, null); (GameSimulator.LiveGame? Live, List<GameResult> Played) day; do { day = s.BeginLiveDay(); if (day.Live != null && day.Played.Count >= 4) break; s.FinishLiveDay(day.Live, day.Played); } while (true);
        var live = day.Live!; var (home, away) = (live.Result.Home.Team, live.Result.Away.Team); var scores = s.ScoresTonight(home, away, day.Played)!; Assert.Equal(Math.Min(GameSession.CourtTickerMax, scores.Count), s.CourtTicker(home, away, day.Played, 0, false).Items.Count); Assert.Empty(scores.After(0).Games);
        for (int q = 1; q <= 5; q++) { var items = s.CourtTicker(home, away, day.Played, q, false).Items; var (head, now) = scores.After(q); Assert.Equal(q == 1 ? "SCORES AFTER Q1" : q == 2 ? "HALFTIME SCORES" : q == 3 ? "SCORES AFTER Q3" : "FINAL SCORES", head); for (int i = 0; i < items.Count; i++) Assert.EndsWith($": {now[i].Away.Abbreviation} {now[i].AwayPts}, {now[i].Home.Abbreviation} {now[i].HomePts}", items[i]); }

        var (m, _) = Floor(s, home, away); m.Sideline.Scores = scores; int pages = 0, told = 0; string was = ""; var clubs = new HashSet<Team>(); bool shot = false; double real = 0; string ordinary = ""; double since = 0;
        foreach (var c in Trips().Where(c => c.Input.Events.Count > 0).Take(75)) for (double t = 0; t < c.Length; t += 0.25)
        {
            m.Draw(c.Sample(t)); real += 0.25; if (told == 1 && !shot) { shot = true; Save(m.Frame, "scores", 2); } string says = string.Join("|", m.Sideline.BoardSays); if (says == ordinary) Assert.True(real - since < PixelSideline.BoardHold + 1.5, $"{says} for {real - since} s"); if (says == was) continue; was = says; pages++; if (!says.Contains("SCORES")) { if (m.Sideline.BoardSays.Distinct().Count() > 1 && says != ordinary) (ordinary, since) = (says, real); continue; } told++; Assert.True(c.Input.Events[0].Period > 1);
            foreach (var x in m.Sideline.ScoresUp) { clubs.Add(x.Home); clubs.Add(x.Away); Assert.DoesNotContain(x.Home, new[] { home, away }); } 
        }
        _out.WriteLine($"{day.Played.Count} other games; {pages} pages in {real:0} s, {told} of them scores, {clubs.Count} clubs named"); Assert.True(told >= 3 && clubs.Count >= 6); Assert.InRange(told / (double)pages, 0.05, 0.4);
        // The widest words there can be stay in their panel.
        foreach (var t in s.League.Teams) Assert.True(PixelFont.Width($"{PixelFont.Plain(t.Abbreviation)} 188", true) <= (PixelArena.CourtW / PixelSideline.Panels - 4 - 2 * (PixelSideline.BoardDeep + 5) - 8) / 2, t.Abbreviation);
        Assert.Null(s.ScoresTonight(home, away, Array.Empty<GameResult>())); var cw = s.World.College!; Assert.Null(s.ScoresTonight(cw.Programs[0], cw.Programs[1], day.Played));
    }

    // ---------------------------------------------------------------- the shows
    /// <summary>The title card opens a night the fives are introduced on, with the best man of each five, and the whole show keeps to its sixteen seconds; an ordinary night still starts right away.</summary>
    [AvaloniaFact]
    public void A_title_card_opens_a_big_night()
    {
        var s = Boston(); var f = Trips()[0].Sample(0); int N(Player p) => p.Id % 55; var plain = Floor(s, s.HumanTeam, Guest(s)).Night with { Raise = Array.Empty<TitleWon>(), Back = null, Seniors = Array.Empty<Player>() };
        Assert.Null(PixelProgram.Before(plain with { Lineups = false }, f.Who, N)); var show = PixelProgram.Before(plain with { Lineups = true }, f.Who, N)!; Assert.Equal(new[] { MomentKind.Versus, MomentKind.Lineups }, show.Parts.Select(p => p.Kind)); Assert.True(show.OneByOne && show.Length <= PixelProgram.Longest); Assert.Equal(MomentKind.Lineups, show.First);
        Assert.Equal(f.Who.Take(5).Max(p => p.CurrentAbility), show.Faces.Home.CurrentAbility); Assert.Equal(f.Who.Skip(5).Max(p => p.CurrentAbility), show.Faces.Away.CurrentAbility); Assert.Contains(show.Faces.Home.Name, show.Says(1));
        var after = PixelProgram.Before(plain with { Lineups = true, Raise = new[] { new TitleWon("NBA", "CHAMPIONS", "2025-26") } }, f.Who, N)!; Assert.Equal(new[] { MomentKind.Banner, MomentKind.Lineups }, after.Parts.Select(p => p.Kind)); Assert.True(after.Length <= PixelProgram.Longest);
        var (m, _) = Floor(s, s.HumanTeam, Guest(s), null, n => n with { Rivalry = true }); foreach (double t in new[] { 0.2, 0.55, 1.5, 2.75 }) { m.Draw(f, show, t); Save(m.Frame, $"versus-{t:0.00}", 2); }
        // Drawn again at the same moment it is the same picture, and when it has broken up nothing of it is left.
        for (double t = 0; t < 1.5; t += 1 / 30.0) m.Draw(f, show, t); m.Draw(f, show, 1.5); var one = m.Frame.Px.ToArray(); m.Draw(f, show, 1.5); Assert.True(one.AsSpan().SequenceEqual(m.Frame.Px)); uint seam = one[208 * PixelArena.W + PixelArena.W / 2 - 60]; m.Draw(f, show, 3.01); Assert.False(one.AsSpan().SequenceEqual(m.Frame.Px));
        foreach (var name in new[] { "Gilgeous-Alexander", "Antetokounmpo", "Caldwell-Pope", "Wembanyama", "Horton-Tucker", "Ō'Neale Jr." }) { var (lines, k) = PixelMatch.NameLines(name, 200); Assert.InRange(lines.Length, 1, 2); Assert.All(lines, l => Assert.True(PixelFont.Width(l, true, k) <= 200)); Assert.Equal(2, k); (lines, k) = PixelMatch.NameLines(name, 148); Assert.All(lines, l => Assert.True(PixelFont.Width(l, true, k) <= 148)); }
    }

    /// <summary>After any other game's horn the sides go by each other with a hand out, every man past every man, then the player of the game's card; a title has its trophy as before; after an upset the students have the floor.</summary>
    [AvaloniaFact]
    public void Two_lines_shake_hands_and_the_best_man_has_his_card()
    {
        var s = Boston(); int N(Player p) => p.Id % 55; var end = Trips()[^1]; var f = end.Sample(end.Length); var (m, n) = Floor(s, s.HumanTeam, Guest(s)); var star = new PixelStar(f.Who[2], true, n.HomeCode, new[] { ("41", "POINTS"), ("11", "REBOUNDS"), ("8", "ASSISTS"), ("11-19", "THREES") });
        var show = PixelProgram.Closing(n, true, f.Who, N, star)!; Assert.Equal(new[] { MomentKind.Handshake, MomentKind.Star }, show.Parts.Select(p => p.Kind)); Assert.True(show.Length <= 12 && !show.Pregame); Assert.Contains(star.Who.Name, show.Says(show.Length - 0.5));
        Assert.Equal(MomentKind.Trophy, PixelProgram.Closing(n with { HomePrize = "NBA CHAMPIONS" }, true, f.Who, N, star)!.Parts.Single().Kind); Assert.Equal(MomentKind.Star, PixelProgram.Closing(n with { Upset = true, Students = true }, true, f.Who, N, star)!.Parts.Single().Kind); Assert.Equal(2, PixelProgram.Closing(n with { Upset = true, Students = true }, false, f.Who, N, star)!.Parts.Count); Assert.Null(PixelProgram.Closing(null, true, f.Who, N, star));
        var hurt = f.Who[1]; foreach (bool one in new[] { false, true })
        {
            m = Floor(s, s.HumanTeam, Guest(s)).Match; m.People = one ? new CourtPeople { Hurt = new Dictionary<Player, Knock> { [hurt] = Knock.Leg } } : CourtPeople.None; for (double t = 0; t < end.Length; t += 0.1) m.Draw(end.Sample(t)); var passed = new HashSet<(PixelMan, PixelMan)>(); var gap = new Dictionary<(PixelMan, PixelMan), int>(); int frames = 0;
            for (double t = 0; t < show.Length; t += 1 / 30.0)
            {
                m.Draw(f, show, t); var cast = m.Stage!.Cast; if (one) Assert.True(cast.Where(a => a.Who == hurt).All(a => !a.Does.Any())); var (ours, theirs) = (cast.Where(a => a.Home && a.Does.Count > 0 && a.On(t)).ToList(), cast.Where(a => !a.Home && a.Does.Count > 0 && a.On(t)).ToList()); if (t < PixelMatch.FormFor || t > PixelProgram.HandshakeFor - 0.4) continue; frames++; Assert.Equal(one && f.Script!.Input.Dressed == null ? 5 : 6, ours.Count); Assert.Equal(6, theirs.Count);
                foreach (var a in ours) foreach (var b in theirs) { int side = Math.Sign(a.Place(t).X - b.Place(t).X); if (gap.TryGetValue((a.Art, b.Art), out int was) && was > 0 && side <= 0) passed.Add((a.Art, b.Art)); gap[(a.Art, b.Art)] = side; }
                foreach (var a in ours.Concat(theirs)) { var p = a.Place(t); Assert.InRange(p.X, 5, 89); Assert.True(Math.Abs(a.Speed(t).X) < 8, $"{a.Speed(t).X}"); }
                if (!one && frames is 20 or 60) Save(m.Frame, $"hands-{frames}", 2);
            }
            _out.WriteLine($"{passed.Count} pairs went by each other"); Assert.Equal(gap.Count, passed.Count); Save(m.Frame, one ? "star-hurt" : "star", 2);
        }
        Assert.True((PixelArena.W - PixelMatch.StarW) / 2 >= 500 - PixelCourt.FollowRoom.Width / 2 && PixelMatch.StarTop >= 208 - PixelCourt.FollowRoom.Height / 2 && PixelMatch.StarTop + PixelMatch.StarH <= 208 + PixelCourt.FollowRoom.Height / 2);
    }

    /// <summary>On the page: a game watched to its horn has them and then the boards, the same man named on both; one simulated, or seen in the discs, goes straight to the boards; and the result is the same however it is watched.</summary>
    [AvaloniaFact]
    public void The_page_ends_a_game_with_them()
    {
        var old = AppSettings.Current; var path = AppSettings.FilePath; AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        try
        {
            var finals = new List<string>(); foreach (string how in new[] { "watched", "simulated", "discs" })
            {
                AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = true, PixelMatch = how != "discs" }); var s = GameSession.NewGame(2026, 5, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played)) s.AdvanceDay(); var vm = new MainViewModel(); var (live, played) = s.BeginLiveDay(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; Assert.Equal(how != "discs", page.PixelScores != null);
                if (how == "simulated") page.SimToEnd(); else page.PlayThrough(0.25); Assert.True(page.Complete); finals.Add($"{live!.Result.Home.Points}-{live.Result.Away.Points} {live.Result.Plays.Count}");
                Assert.Equal(how == "watched", page.MomentUp); if (page.MomentUp) { Assert.False(page.FinalUp || page.ShowBreak); Assert.Equal("To the result", page.MomentSkipText); var star = page.Moment!.Star!; string call = page.Commentary; Assert.True(page.CommentaryBig); for (int i = 0; i < 400 && page.MomentUp; i++) page.Play(0.05); Assert.Equal(star.Who, page.GameNight!.Potg); Assert.Equal(page.GameNight.PotgStats.Take(3).Select(x => x.Value), star.Stats.Take(3).Select(x => x.Number)); Assert.Equal((call, true), (page.Commentary, page.CommentaryBig)); }
                Assert.True(page.FinalUp && page.ShowBreak && !page.MomentUp);
            }
            _out.WriteLine(string.Join(", ", finals)); Assert.Single(finals.Distinct());
        }
        finally { try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(old); AppSettings.FilePath = path; }
    }

    /// <summary>The child at the end of the stands holds a card that is all in the picture at the usual window (the whole court is 760 art pixels wide there) and clear of the photographers.</summary>
    [AvaloniaFact]
    public void The_end_childs_card_is_all_in_the_picture()
    {
        var s = Boston(); int seen = 0; for (int i = 0; i < 6; i++) { var (m, _) = Floor(s, s.HumanTeam, Guest(s), null, n => n with { Turn = i * 14 + 77 * i * 2 }); foreach (var k in m.Guests.Cards.Where(k => k.Who.From == Seat.Side)) foreach (var art in new[] { k.Low, k.High }) { seen++; int x = PixelGuests.CardLeft(k, art); _out.WriteLine($"{x} to {x + art.W}"); if (seen == 1) Save(m.Draw(Trips()[0].Sample(0)), "child", 3, 760, 200, 130, 160); Assert.InRange(x, 842, 880 - art.W); } } Assert.True(seen > 0);
    }

    /// <summary>For looking at: whole buildings and both cards for clubs of every kind.</summary>
    [AvaloniaFact]
    public void Look()
    {
        if (Dir == null) return; var s = Boston(); var cw = s.World.College!; Team P(string a) => s.League.Teams.First(t => t.Abbreviation == a); Team C(string a) => cw.Programs.First(t => t.City == a); int i = 0;
        foreach (var (h, a) in new[] { (P("LAL"), P("GSW")), (P("SAS"), P("BKN")), (P("OKC"), P("DAL")), (P("NYK"), P("MIA")), (C("Duke"), C("Virginia")), (C("Kentucky"), C("Kansas")) })
        {
            var (m, n) = Floor(s, h, a, null, x => x with { Rivalry = true, Lineups = true, Raise = Array.Empty<TitleWon>(), Back = null, Seniors = Array.Empty<Player>() }); var c = Trips()[0]; var f0 = c.Sample(0); var who = h.Available(s.Today).OrderByDescending(p => p.CurrentAbility).Take(5).Concat(a.Available(s.Today).OrderByDescending(p => p.CurrentAbility).Take(5)).ToArray(); int N(Player p) => p.Id % 55; var f = f0 with { Who = who };
            var before = PixelProgram.Before(n, who, N)!; m.Draw(f, before, 1.5); Save(m.Frame, $"card-{h.Abbreviation}-{a.Abbreviation}", 2, 285, 68, 430, 280);
            var star = new PixelStar(who[i % 10], i % 10 < 5, i % 10 < 5 ? n.HomeCode : n.AwayCode, new[] { ("31", "POINTS"), ("9", "REBOUNDS"), ("7", "ASSISTS"), ("4-9", "THREES") }); i += 3; var end = PixelProgram.Closing(n with { HomePrize = "", AwayPrize = "" }, true, who, N, star)!; m.Draw(f, end, end.Length - 1); Save(m.Frame, $"star-{h.Abbreviation}-{a.Abbreviation}", 2, 285, 68, 430, 280);
        }
    }

    /// <summary>For looking at, only when asked: a real big night on the page. HW_MOMENTS: a club and a month and day to play to (BOS:12-20); its next home game with a title card, its cards, a board of scores and its end.</summary>
    [AvaloniaFact]
    public void A_real_big_night()
    {
        if (Environment.GetEnvironmentVariable("HW_MOMENTS") is not { Length: > 0 } ask || Dir == null) return; string club = ask.Split(':')[0]; DateOnly to = ask.Contains(':') ? DateOnly.ParseExact("2026-" + ask.Split(':')[1], "yyyy-MM-dd") : default;
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? w = null; PixelCourt.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = true, PixelMatch = true });
        try
        {
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams.First(t => t.Abbreviation == club).Id, null); LiveGameViewModel page; var got = new HashSet<string>();
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            void Shot(string name, LiveGameViewModel p) { if (!got.Add(name)) return; foreach (bool whole in new[] { false, true }) { p.PixelWhole = whole; Settle(); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); f.Render(w!); Directory.CreateDirectory(Dir!); f.Save(Path.Combine(Dir!, $"v19-page-{name}{(whole ? "-whole" : "")}.png")); } p.PixelWhole = false; }
            while (true)
            {
                while (s.Today < to || !s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home)) s.AdvanceDay(); var (live, played) = s.BeginLiveDay(); vm.AttachSession(s); page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; page.Play(0.05);
                if (page.Moment?.Parts.Any(p => p.Kind == MomentKind.Versus) == true) break; page.ContinueCommand.Execute(null);
            }
            Settle(); var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); using var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); _out.WriteLine($"{s.Today}: {page.Moment!.Faces.Away.Name} v {page.Moment.Faces.Home.Name}, {page.PixelNight!.Theme.Title}, {page.Moment.Length} s");
            for (int i = 0; i < 400 && page.MomentUp; i++) { page.Play(0.05); b.Render(court); if (page.MomentAt > 1.4) Shot("versus", page); if (page.MomentAt > 2.75) Shot("opens", page); } page.SpeedIndex = 3; int stares = 0, bumps = 0; bool was = false;
            for (int i = 0; i < 60_000 && !page.Complete; i++) { page.Play(0.05); if (page.Complete) break; b.Render(court); if (court.Match is not { } m) continue; if (m.Sideline.ScoresUp.Count > 0 && m.Sideline.BoardSays[0].Contains("SCORES")) { for (int k = 0; k < 8; k++) { page.Play(0.05); b.Render(court); } if (m.Sideline.BoardSays[0].Contains("SCORES")) Shot("scores", page); } bool now = m.Acts.Contains(Act.Stare); if (now && !was) stares++; was = now; if (m.Acts.Contains(Act.Bump)) { bumps++; if (m.Poses.Any(p => p.Act == Act.Bump && p.Air > 8)) Shot("bump", page); } }
            Assert.True(page.MomentUp); ((Avalonia.Threading.DispatcherTimer)typeof(LiveGameViewModel).GetField("_timer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(page)!).Stop();   // (its own clock would run on while a picture is saved)
            for (int i = 0; i < 400 && page.MomentUp; i++) { page.Play(0.05); if (!page.MomentUp) break; b.Render(court); if (page.MomentAt > 3.6) Shot("hands", page); if (page.MomentAt > PixelProgram.HandshakeFor + 0.6) Shot("star", page); } Shot("final", page);
            var ms = court.FrameMs.Skip(5).OrderBy(x => x).ToList(); _out.WriteLine($"{string.Join(", ", got)}; {stares} stares, {bumps} frames of a jump; {ms.Count} frames, median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms"); Assert.Null(PixelCourt.LastRenderError);
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
