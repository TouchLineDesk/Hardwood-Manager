using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Jobs;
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

/// <summary>Visual run V7 (`claude/danny-pixel-match-view-dec25.md`, PV5): the people. Dunks by the man, tired and hurt men, the glow, the armband, the bench and the subs, and your own look on the sideline.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun7Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun7Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);

    private static PixelMatch Match() => new(
        new PixelArena(PixelCourt.House(new ArenaDress("#007A33", "#BA9653", "#F4F1EA", "BOSTON", "CELTICS", "", null, "BOS", false), CourtMarkings.Nba, 0xFF007A33, 0xFFF2F4F8)),
        PixelKit.Of(0xFF007A33, 0xFFBA9653), PixelKit.Of(0xFFF2F4F8, 0xFF00538C), p => PlayerLook.Of(p, Day), p => p.Id % 55);

    /// <summary>Several parts of pictures side by side, each pixel <paramref name="k"/> across.</summary>
    private static void Sheet(string name, IReadOnlyList<PixelCanvas> all, int across, int k)
    {
        if (Dir is not { } dir || all.Count == 0) return; Directory.CreateDirectory(dir); int w = all[0].W + 2, h = all[0].H + 2, down = (all.Count + across - 1) / across;
        var c = new PixelCanvas(w * across, h * down); c.Rect(0, 0, c.W, c.H, 0xFF101018); for (int i = 0; i < all.Count; i++) c.Blit(all[i], i % across * w + 1, i / across * h + 1);
        using var b = new SKBitmap(new SKImageInfo(c.W * k, c.H * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); var px = new int[c.W * k * c.H * k];
        for (int y = 0; y < c.H * k; y++) for (int x = 0; x < c.W * k; x++) px[y * c.W * k + x] = (int)c.Px[y / k * c.W + x / k];
        System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); using var f = File.Create(Path.Combine(dir, $"v7-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }
    private static PixelCanvas Cut(PixelCanvas p, double x, double y, int w, int h) { var c = new PixelCanvas(w, h); c.Blit(p, -(int)x + w / 2, -(int)y + h / 2); return c; }

    // ---------------------------------------------------------------- the men on the floor
    [Fact]
    public void Dunks_differ_by_the_man_and_the_ball_stays_in_his_hand()
    {
        var m = Match(); var seen = new Dictionary<DunkStyle, int>(); double worst = 0, jump = 0; var strips = new List<PixelCanvas>(); var got = new HashSet<DunkStyle>();
        for (int seed = 1; seed <= 6; seed++) MovementProbe.Play(seed, coach: live => { if (seed > 4) foreach (var p in live.HomeOnCourt.Concat(live.AwayOnCourt)) p.Attributes[Attr.Dunk] = 20; }, check: c =>
        {
            foreach (var s in c.Ball.Where(b => b.Mode == BallMode.Shot && b.Holder >= 0 && !b.FreeThrow))
            {
                if (PixelBeats.ShotOf(c, s) is not { } e || !Choreography.IsDunk(e)) continue;
                var style = PixelDunk.Of(e.Actor!, e); Assert.Equal(style, PixelDunk.Of(e.Actor!, e)); seen[style] = seen.GetValueOrDefault(style) + 1; if (style is DunkStyle.Windmill or DunkStyle.Reverse) Assert.True(e.Contest <= PixelDunk.Crowded && e.Actor!.Attributes[Attr.Dunk] >= PixelDunk.ReverseFrom);
                bool film = got.Add(style); (double X, double Y)? last = null; int n = 0;
                for (double t = s.T0 - 0.7; t < Math.Min(c.Length, s.T1 + 1.2); t += 1 / 30.0, n++)
                {
                    m.Draw(c.Sample(Math.Max(0, t))); var p = m.Poses[s.Holder]; double x = m.Feet[s.Holder].X, y = m.Feet[s.Holder].Y;
                    if (t > s.T0 - 0.2 && t < s.T1 - 0.03 && p.Act == Act.Dunk)
                    {
                        var hand = m.HandsOf(c.Players[s.Holder]).Right; double lean = 8, d = Math.Max(0, Math.Abs(x + hand.X - m.BallAt.X) - lean) + Math.Max(0, Math.Abs(y - p.Air + hand.Y - m.BallAt.Y) - 9); worst = Math.Max(worst, d);
                    }
                    if (last is { } l && t > s.T0 - 0.5 && t < s.T1) jump = Math.Max(jump, Math.Sqrt(Math.Pow(m.BallAt.X - l.X, 2) + Math.Pow(m.BallAt.Y - l.Y, 2))); last = m.BallAt;
                    if (film && n % 3 == 0 && strips.Count % 16 < 16 && n / 3 < 16) strips.Add(Cut(m.Frame, x, y - 26, 84, 92));
                }
                if (film) while (strips.Count % 16 != 0) strips.Add(new PixelCanvas(84, 92));
            }
        });
        Sheet("dunks", strips, 16, 2);
        _out.WriteLine($"{string.Join(", ", seen.OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Value}"))}; the ball at most {worst:0.0} px out of the hand, {jump:0.0} px in a thirtieth");
        Assert.True(seen.Count == 6 && worst < 7 && jump < 19);
    }

    [Fact]
    public void A_big_man_goes_up_with_two_hands_and_nobody_shows_off_in_a_crowd()
    {
        double Share(bool tall, int dunk, double contest, params DunkStyle[] of) => Enumerable.Range(0, 1000).Count(i => of.Contains(PixelDunk.Pick(tall, dunk, 14, contest, i / 1000.0))) / 1000.0;
        Assert.True(Share(true, 14, 8, DunkStyle.TwoHand, DunkStyle.Hang) > 0.7); Assert.True(Share(false, 14, 8, DunkStyle.OneHand) > 0.5);
        Assert.Equal(0, Share(false, 20, 15, DunkStyle.Windmill, DunkStyle.Reverse)); Assert.Equal(0, Share(false, 15, 5, DunkStyle.Windmill, DunkStyle.Reverse)); Assert.True(Share(false, 19, 5, DunkStyle.Windmill, DunkStyle.Reverse) > 0.25);
    }

    [Fact]
    public void Tired_men_rest_at_stoppages_and_fresh_ones_stand()
    {
        var m = Match(); var by = new Dictionary<Act, int>(); int wrong = 0, seen = 0; var pics = new List<PixelCanvas>();
        MovementProbe.Play(3, c =>
        {
            for (double t = 0; t < c.Length; t += 0.25)
            {
                var f = c.Sample(t); m.Draw(f);
                for (int i = 0; i < 10; i++)
                {
                    if (m.Acts[i] is not (Act.Hips or Act.Rest)) continue;
                    double e = c.Input.EnergyOf!(f.Who[i]); seen++; by[m.Acts[i]] = by.GetValueOrDefault(m.Acts[i]) + 1; if (e >= PixelMatch.TiredBelow || m.Acts[i] == Act.Rest && e >= PixelMatch.WornBelow) wrong++;
                    if (pics.Count < 12 && seen % 23 == 1) pics.Add(Cut(m.Frame, m.Feet[i].X, m.Feet[i].Y - 16, 60, 56));
                }
            }
        }, stoppages: true);
        Sheet("tired", pics, 6, 4); _out.WriteLine($"{string.Join(", ", by.Select(x => $"{x.Key} {x.Value}"))}, {wrong} by a fresh man"); Assert.True(seen > 50 && wrong == 0);
    }

    [Fact]
    public void The_glow_is_for_four_in_a_row_and_goes_with_a_miss()
    {
        var m = Match(); var row = new Dictionary<Player, int>(); int lit = 0, trips = 0; var pics = new List<PixelCanvas>();
        MovementProbe.Play(4, c =>
        {
            trips++; m.People = new CourtPeople { Row = new Dictionary<Player, int>(row) };
            foreach (var (_, e) in c.Moments) if (e.Kind == PlayKind.Shot && e.Actor is { } p) row[p] = e.Made ? row.GetValueOrDefault(p) + 1 : 0;
            m.Draw(c.Sample(c.Length)); for (int i = 0; i < 10; i++) { Assert.Equal(row.GetValueOrDefault(c.Players[i]), m.Rows[i]); if (m.Rows[i] >= CourtPeople.HotFrom) { lit++; if (pics.Count < 6) pics.Add(Cut(m.Frame, m.Feet[i].X, m.Feet[i].Y - 16, 60, 56)); } }
        });
        Sheet("hot", pics, 6, 4); _out.WriteLine($"{lit / (double)trips:0.00} men lit at a time"); Assert.True(lit > 0 && lit < trips);
    }

    [Fact]
    public void Subs_go_to_the_far_table_and_take_their_tops_off_once()
    {
        var m = Match(); int stripped = 0, subs = 0; var energy = new List<double>(); var been = new HashSet<Player>(); var pics = new List<PixelCanvas>();
        var l = RealWorldData.NewWorld(2026, 2026).League; var (h, a) = (l.Teams[0], l.Teams[1]); var live = new GameSimulator(MovementProbe.NoRest).StartLive(h, a, Rules.Nba, 7UL, Day); Dictionary<Player, Spot>? spots = null; var next = PossessionStart.PeriodStart; int index = 0; var r = live.Result;
        while (!live.Complete)
        {
            int before = r.Plays.Count, stops = r.Timeouts.Count + r.MediaTimeouts.Count; double was = r.Elapsed; live.Step(); var events = r.Plays.Skip(before).ToList(); double end = events.Count > 0 && events[^1].Kind == PlayKind.PeriodEnd ? events[^1].Clock : live.Clock;
            var input = new PossessionInput(index++, r.Seed, events, end + r.Elapsed - was, end, live.HomeOnCourt.ToList(), live.AwayOnCourt.ToList(), spots, 0, 0, true, "Home", "Away", h.Tactic.Scheme, a.Tactic.Scheme, next, r.Periods, false)
                { EnergyOf = live.EnergyOf, ShowStoppages = true, Timeout = r.Timeouts.Count + r.MediaTimeouts.Count > stops, FarBenches = true, Dressed = h.Roster.Concat(a.Roster).ToList(), HomeDressed = h.Roster.ToHashSet() };
            var c = PossessionChoreographer.Build(input); m.Draw(c.Sample(0));
            foreach (var x in c.Actions.Where(x => x.Tag == "sub"))
            {
                var p = c.Players[x.Slot]; subs++; Assert.True(c.PositionOf(x.Slot, 0).Y < 5); bool first = been.Add(p); if (first) stripped++; m.Draw(c.Sample(0)); Assert.Equal(first ? 1 : 0, m.Poses[x.Slot].Jacket);
                if (first && pics.Count < 32) for (int k = 0; k < 8; k++) { m.Draw(c.Sample(0.1 + k * 0.13)); pics.Add(Cut(m.Frame, m.Feet[x.Slot].X + (x.Slot < 5 ? 20 : -20), m.Feet[x.Slot].Y - 16, 110, 70)); }
            }
            foreach (var p in c.Players) { been.Add(p); energy.Add(live.EnergyOf(p)); }
            if (c.HuddleAt is > 0 and var at) { m.Draw(c.Sample(at + 1)); for (int i = 0; i < 10; i++) { Assert.True(c.PositionOf(i, at + 1).Y < 12); Assert.Equal(i < 5, m.Feet[i].X > PixelArena.X0 + PixelArena.CourtW / 2); } if (pics.Count is >= 32 and < 33) Sheet("huddle", new[] { Cut(m.Frame, PixelArena.W / 2, 150, 640, 200) }, 1, 2); }
            var last = c.Sample(c.Length); spots = c.Players.Select((p, i) => (p, i)).ToDictionary(x => x.p, x => last.Players[x.i]); next = c.Next;
        }
        energy.Sort(); _out.WriteLine("energy on the floor: " + string.Join(" ", new[] { 0.01, 0.05, 0.1, 0.25, 0.5 }.Select(q => $"{q:P0} {energy[(int)(q * energy.Count)]:0.00}")));
        Sheet("subs", pics, 8, 2); _out.WriteLine($"{subs} subs, {stripped} of them on for the first time"); Assert.True(stripped >= 8 && subs > stripped);
    }

    /// <summary>Runs one real game to its last trip and shows a frame of it with somebody hurt.</summary>
    [Fact]
    public void After_the_last_horn_a_hurt_man_is_helped_off_and_not_before()
    {
        var m = Match(); Choreography? last = null; MovementProbe.Play(3, c => { if (c.HornAt != null) last = c; }); var end = last!; double horn = new PixelBeats(end).Decided!.Value;   // (V8: this one has a shot in the air at the horn)
        var pics = new List<PixelCanvas>();
        m.People = new CourtPeople { End = end.Input.Events[^1], Hurt = new Dictionary<Player, Knock> { [end.Players[1]] = Knock.Leg, [end.Players[7]] = Knock.Arm } };
        for (double t = 0; t < horn; t += 0.1) { m.Draw(end.Sample(t)); Assert.True(m.Helping == 0 && !m.Poses[1].Limps); }
        // Another period's horn isn't the last (the rest of the game was simulated from there).
        var now = m.People; m.People = now with { End = end.Input.Events[^1] with { Period = 9 } }; m.Draw(end.Sample(horn + 0.5)); Assert.Equal(0, m.Helping); m.People = now;
        int over = 0; for (double t = horn, n = 0; t < horn + 6; t += 1 / 30.0, n++) { m.Draw(end.Sample(Math.Min(t, end.Length)) with { Time = t }); if (t > horn) { Assert.Equal(2, m.Helping); Assert.True(m.Poses[1].Limps || m.Acts[1] is not (Act.Idle or Act.Hips or Act.Rest)); if (m.Poses[1].Over != 0) over++; } if ((int)n % 15 == 0) pics.Add(Cut(m.Frame, m.Feet[1].X, m.Feet[1].Y - 16, 90, 60)); }
        Sheet("hurt", pics, 6, 3); Assert.True(over > 30, $"{over}");
        Assert.Equal((Knock.Leg, Knock.Arm, Knock.Other, Knock.Leg), (CourtPeople.Of("High ankle sprain"), CourtPeople.Of("Broken hand"), CourtPeople.Of("Concussion"), CourtPeople.Of("Stress fracture (foot)")));
    }

    [Fact]
    public void The_bench_leaps_for_its_own_dunk_and_sinks_when_far_behind()
    {
        var l = RealWorldData.NewWorld(2026, 2026).League; var (h, a) = (l.Teams[0], l.Teams[1]); PixelBench B() => new(Match().Arena, PixelKit.Of(0xFF007A33, 0xFFBA9653), PixelKit.Of(0xFFF2F4F8, 0xFF00538C), p => PlayerLook.Of(p, Day), p => p.Id % 55);
        Choreography? any = null; MovementProbe.Play(3, c => any ??= c); var five = h.Roster.Take(5).ToList(); var other = a.Roster.Take(5).ToList();
        var script = PossessionChoreographer.Build(any!.Input with { Home = five, Away = other, Start = null, Events = Array.Empty<PlayEvent>(), RoleOf = null, EnergyOf = p => p.Id % 2 == 0 ? 0.6 : 1, Dressed = h.Roster.Concat(a.Roster).ToList(), HomeDressed = h.Roster.ToHashSet() });
        var f = script.Sample(0.1); var been = h.Roster.Take(9).ToHashSet(); var b = B(); var c = new PixelCanvas(PixelArena.W, PixelArena.H); var none = new double[2]; var off = h.Roster.Skip(5).Take(2).ToDictionary(p => p, _ => script.Input.Index - 3);
        c.Rect(0, 0, c.W, c.H, 0xFF6A5A48); b.Draw(c, f, CourtPeople.None, been, off, none, false, 10); Assert.Equal(0, b.Leaping); Assert.Equal(0, b.Slumped); Assert.True(b.WarmTops > 5 && b.Towels == 2); var pics = new List<PixelCanvas> { Cut(c, PixelArena.W / 2, 110, 620, 70) };
        b.Leap(true, 10); c.Rect(0, 0, c.W, c.H, 0xFF6A5A48); b.Draw(c, f, CourtPeople.None, been, off, none, false, 10.6); Assert.InRange(b.Leaping, 4, 8); pics.Add(Cut(c, PixelArena.W / 2, 110, 620, 70));
        c.Rect(0, 0, c.W, c.H, 0xFF6A5A48); b.Draw(c, f with { HomeScore = 40, AwayScore = 64 }, CourtPeople.None, been, off, none, false, 14); Assert.Equal(0, b.Leaping); Assert.True(b.Slumped >= 4); pics.Add(Cut(c, PixelArena.W / 2, 110, 620, 70));
        c.Rect(0, 0, c.W, c.H, 0xFF6A5A48); b.Draw(c, f, new CourtPeople { Hurt = h.Roster.Skip(5).Take(3).ToDictionary(p => p, _ => Knock.Leg) }, been, off, none, true, 15); Assert.Equal(b.Seated.Count(p => h.Roster.Skip(5).Take(3).Contains(p)), b.Iced); Assert.True(b.Iced > 0); pics.Add(Cut(c, PixelArena.W / 2, 110, 620, 70));
        Sheet("bench", pics, 1, 2);
    }

    [Fact]
    public void The_armband_shows_from_every_side()
    {
        var all = new List<PixelCanvas>(); int k = 0;
        foreach (var (kit, trim) in new[] { (0xFF00539Bu, 0xFFFFFFFFu), (0xFFF2F4F8u, 0xFF00538Cu), (0xFFFDB927u, 0xFF552583u) }) foreach (var (act, x, y) in new[] { (Act.Idle, 0.0, 1.0), (Act.Idle, 1.0, 0.0), (Act.Idle, -1.0, 0.0), (Act.Idle, 0.0, -1.0), (Act.Guard, 0.0, 1.0), (Act.Hips, 0.0, 1.0) })
        {
            var look = PlayerLook.Of(100 + k, k % 2 == 0 ? Ethnicity.African : Ethnicity.Caucasian, 21, 200, 95) with { Gear = 0 }; k++;
            PixelCanvas Man(bool captain) { var c = new PixelCanvas(48, 52); c.Rect(0, 0, 48, 52, 0xFFDDB077); new PixelMan(look, PixelKit.Of(kit, trim), 12) { Captain = captain }.Draw(c, 24, 46, new Pose(act, 1, 0, 0, 0, x, y, Gait: new PixelGait()), 0); return c; }
            var (with, plain) = (Man(true), Man(false)); all.Add(with); Assert.True(with.Px.Where((c, i) => c != plain.Px[i]).Count() >= 6, $"{act} {x} {y}");
        }
        Sheet("armband", all, 6, 4);
    }

    // ---------------------------------------------------------------- your own look
    [Fact]
    public void An_older_save_s_coach_has_the_look_the_game_gives_him_and_a_chosen_one_is_kept()
    {
        var c = new Coach { FirstName = "Danny", LastName = "Test" }; var opts = new JsonSerializerOptions { IncludeFields = true };
        var old = JsonNode.Parse(JsonSerializer.Serialize(c, opts))!.AsObject(); Assert.True(old.Remove(nameof(Coach.Look))); var back = old.Deserialize<Coach>(opts)!;
        Assert.Null(back.Look); Assert.Equal(CoachLook.DefaultFor(c, Day), CoachLook.Of(back, Day));
        var mine = new CoachLook { Skin = 5, Cut = HairCut.Locs, Hair = 2, Beard = BeardCut.Full, Gray = 1, Build = 2, Glasses = true, Wear = CoachWear.Polo, Colour = 3 }; c.Look = mine;
        Assert.Equal(mine, JsonSerializer.Deserialize<Coach>(JsonSerializer.Serialize(c, opts), opts)!.Look);
        Assert.Equal(new CoachLook { Skin = 7, Hair = 6, Colour = CoachLook.Colours.Length - 1, Gray = 2, Build = 0 }, new CoachLook { Skin = 99, Hair = 40, Colour = 77, Gray = 9, Build = -4, Cut = (HairCut)88, Wear = (CoachWear)9 }.Safe());
        Assert.Equal(Enum.GetValues<HairCut>().Length, CoachLook.CutNames.Length); Assert.Equal(Enum.GetValues<BeardCut>().Length, CoachLook.BeardNames.Length); Assert.Equal(Enum.GetValues<CoachWear>().Length, CoachLook.Wears.Length);
    }

    /// <summary>A whole save written with no look in it (as every save before this version is) loads, and one with a look brings it back.</summary>
    [Fact]
    public void A_save_without_the_look_loads()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hw-look-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams[0].Id, path); s.SaveNow();
            using (var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=False"))
            {
                db.Open(); string table = "", json = ""; using (var q = db.CreateCommand()) { q.CommandText = "SELECT name FROM sqlite_master WHERE type='table'"; var names = new List<string>(); using (var r = q.ExecuteReader()) while (r.Read()) names.Add(r.GetString(0)); foreach (var n in names) { using var q2 = db.CreateCommand(); q2.CommandText = $"SELECT value FROM \"{n}\" WHERE key='coach'"; try { if (q2.ExecuteScalar() is string v) (table, json) = (n, v); } catch (Microsoft.Data.Sqlite.SqliteException) { } } }
                Assert.Contains("\"Look\":null", json); using var u = db.CreateCommand(); u.CommandText = $"UPDATE \"{table}\" SET value=$v WHERE key='coach'"; u.Parameters.AddWithValue("$v", json.Replace(",\"Look\":null", "")); Assert.Equal(1, u.ExecuteNonQuery());
            }
            var t = GameSession.Load(path); Assert.Null(t.Coach.Look); t.Coach.Look = new CoachLook { Cut = HairCut.Bald, Glasses = true }; t.SaveNow(); Assert.Equal(t.Coach.Look, GameSession.Load(path).Coach.Look);
        }
        finally { try { File.Delete(path); } catch { } }
    }

    [Fact]
    public void Every_look_draws_and_its_tie_shows()
    {
        var pics = new List<PixelCanvas>(); var rng = 7;
        foreach (var (club, trim) in new[] { ("#007A33", "#F4F1EA"), ("#F2F4F8", "#C4CED4"), ("#24202E", "#24202E"), ("#FDB927", "#552583") })
            foreach (var wear in Enum.GetValues<CoachWear>()) for (int col = 0; col < CoachLook.Colours.Length; col++)
            {
                rng = (rng * 31 + 7) % 9973; var look = new CoachLook { Skin = rng % 8, Cut = (HairCut)(rng / 8 % 19), Hair = rng % 7, Beard = (BeardCut)(rng / 7 % 5), Gray = rng % 3, Build = rng / 3 % 3, Glasses = rng % 2 == 0, Wear = wear, Colour = col };
                var (_, kit) = PixelSideline.Chosen(look, PixelCanvas.Hex(club), PixelCanvas.Hex(trim)); Assert.True(PixelKit.Contrast(kit.Trim, wear == CoachWear.Suit ? PixelHead.White : kit.Shirt) >= 1.8, $"{club} {wear} {col}");
                pics.Add(CoachPreview.Paint(look, club, trim));
            }
        Sheet("coaches", pics, 18, 2); Assert.True(pics.Select(p => string.Join(",", p.Px)).Distinct().Count() > pics.Count * 0.95);
    }

    [AvaloniaTheory]
    [InlineData(1480, 1.0)]
    [InlineData(1280, 1.3)]
    public void Your_look_is_chosen_on_the_profile_page_and_stands_on_your_sideline(int width, double scale)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? window = null; PixelCourt.ForgetError();
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true, UiScale = scale });
        try
        {
            var l = RealWorldData.NewWorld(2026, 2026); var s = GameSession.NewGame(2026, l.League.Teams.First(t => t.Abbreviation == "BOS").Id, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home)) s.AdvanceDay();
            var vm = new MainViewModel(); var w = window = new MainWindow { DataContext = vm, Width = width, Height = 900 }; w.Show(); vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name) { Settle(); if (Dir is not { } dir) return; Directory.CreateDirectory(dir); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(width, 900)); f.Render(w); f.Save(Path.Combine(dir, $"v7-{name}-{width}.png")); }
            var page = new ProfileViewModel(vm); page.Refresh(); vm.CurrentPage = page; Settle(); Shot("profile-before");
            Assert.Null(s.Coach.Look); Assert.False(page.LookChosen); var first = page.Look; string file = JsonSerializer.Serialize(s.Coach.Attributes);
            page.LookRows.First(r => r.Label == "Glasses").Next.Execute(null); page.LookRows.First(r => r.Label == "Clothes").Next.Execute(null); page.LookRows.First(r => r.Label == "Skin").Back.Execute(null);
            for (int i = 0; i < CoachLook.Colours.Length && s.Coach.Look!.Colour != 0; i++) page.LookRows.First(r => r.Label == "Colour").Next.Execute(null);
            Assert.Equal((!first!.Glasses, CoachWear.Pullover, (first.Skin + 7) % 8, 0), (s.Coach.Look!.Glasses, s.Coach.Look.Wear, s.Coach.Look.Skin, s.Coach.Look.Colour)); Assert.True(page.LookChosen); Assert.Equal(s.Coach.Look, page.Look); Assert.Equal(file, JsonSerializer.Serialize(s.Coach.Attributes));
            Settle(); var texts = w.GetVisualDescendants().OfType<Avalonia.Controls.TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToHashSet(); Assert.Contains("Pullover", texts); Assert.Contains("Club colour", texts); foreach (var c in w.GetVisualDescendants().OfType<Avalonia.Controls.Border>().Where(b => b.Name == "LookPanel")) Avalonia.Controls.ControlExtensions.BringIntoView(c); Shot("profile-after");
            var chosen = s.Coach.Look; page.ForgetLookCommand.Execute(null); Assert.Null(s.Coach.Look); Assert.Equal(first, page.Look); s.Coach.Look = chosen;
            // On the sideline of his own game, and only on his side of it.
            var (live, played) = s.BeginLiveDay(); var game = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = game; Settle();
            Assert.Equal(chosen, game.PixelNight!.HomeCoachLook); Assert.Null(game.PixelNight.AwayCoachLook);
            bool towel = false, strip = false; var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); int shots = 0;
            for (int i = 0; i < 9000 && !(towel && strip && (shots >= 6 || Dir == null)); i++)
            {
                // (Every tenth frame, and each one as a sub comes on.)
                game.Play(0.15); if (i % 10 != 0 && !(game.MatchFrame is { Time: < 0.8, Script: { } sc } && sc.Actions.Any(a => a.Tag == "sub"))) continue; Settle(); w.CaptureRenderedFrame()?.Dispose(); if (court.Match is not { } m || game.MatchFrame is not { } f) continue; towel |= m.Benches.Towels > 0; strip |= m.Stripping > 0;
                bool dunk = m.Acts.Contains(Act.Dunk), hot = m.Rows.Max() >= CourtPeople.HotFrom && f.Holder >= 0 && m.Rows[f.Holder] >= CourtPeople.HotFrom, tops = m.Stripping > 0 && f.Time is > 0.3 and < 0.7, tired = m.Acts.Contains(Act.Hips) || m.Acts.Contains(Act.Rest);
                foreach (var (on, name) in new[] { (dunk, "dunk"), (hot, "hot"), (tops, "sub"), (tired, "tired"), (m.Benches.Leaping > 0, "leap") }) if (on && taken.Add($"{width}{name}")) { shots++; game.PixelWhole = false; Shot($"game-{name}"); if (name is "leap" or "dunk") { game.PixelWhole = true; Shot($"game-{name}-whole"); game.PixelWhole = false; } }
            }
            _out.WriteLine($"towel {towel}, top {strip}, {shots} pictures"); Assert.True(towel && strip); Assert.Null(PixelCourt.LastRenderError);
        }
        finally { window?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    private void OnPage(GameSession s, GameSimulator.LiveGame live, List<GameResult> played, Action<LiveGameViewModel, Func<PixelMatch>> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? window = null; PixelCourt.ForgetError();
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            var vm = new MainViewModel(); var w = window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 }; w.Show(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page;
            body(page, () => { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } w.CaptureRenderedFrame()?.Dispose(); return w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch").Match!; }); Assert.Null(PixelCourt.LastRenderError);
        }
        finally { window?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    /// <summary>The review: a trip that has just finished was in the box and on the screen, and its makes were counted twice; a sub made at a timeout walked on without his top.</summary>
    [AvaloniaFact]
    public void Each_make_counts_once_and_a_sub_at_your_timeout_wears_his_top()
    {
        var l = RealWorldData.NewWorld(2026, 2026); var s = GameSession.NewGame(2026, l.League.Teams.First(t => t.Abbreviation == "BOS").Id, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home)) s.AdvanceDay(); var (live, played) = s.BeginLiveDay();
        OnPage(s, live!, played, (page, draw) =>
        {
            void Check(string when)
            {
                var m = draw(); var f = page.MatchFrame!;
                for (int i = 0; i < 10; i++)
                {
                    int row = 0; bool on = true; var trip = f.Script!.Moments.Select(x => x.E).ToHashSet(ReferenceEqualityComparer.Instance);
                    foreach (var e in live!.Result.Plays) if (e.Kind == PlayKind.Shot && e.Actor == f.Who[i]) { if (trip.Contains(e)) on = f.Script.Moments.First(x => ReferenceEquals(x.E, e)).T <= f.Time; if (on) row = e.Made ? row + 1 : 0; }
                    Assert.True(row == m.Rows[i], $"{when}: {f.Who[i].LastName} {m.Rows[i]}, not {row}");
                }
            }
            for (int i = 0; i < 40; i++) { page.StepOne(); Check($"step {i}"); }
            for (int i = 0; i < 60; i++) { page.Play(0.4); Check($"play {i}"); }
            // A man who hasn't been on, sent in at your timeout. (A dead ball before it may take the five first: then the next man is tried.)
            // (Run 588: and a man who is dressed: one his coach rests tonight sits there too, and can't come in.)
            var dressed = Hardwood.Core.Engine.Lineups.Dressed(s.HumanTeam, s.Today, Hardwood.Core.Engine.EngineConfig.Default);
            bool top = false, strip = false;
            for (int k = 0; k < 6 && !strip; k++)
            {
                var m0 = draw(); if (s.HumanTeam.Roster.FirstOrDefault(p => m0.Benches.Seated.Contains(p) && dressed.Contains(p) && live!.Result.Home.Lines.All(x => x.Player != p || x.Seconds == 0)) is not { } fresh) break;
                var five = live!.HomeOnCourt.ToList(); five[4] = fresh; live.RequestLineup(s.HumanTeam, five); live.RequestTimeout(s.HumanTeam);
                for (int i = 0; i < 60 && !page.InTimeout; i++) page.StepOne();
                int at = Array.IndexOf(page.MatchFrame!.Who, fresh); if (!page.InTimeout || at < 0 || live.Result.Home.Lines.Any(x => x.Player == fresh && x.Seconds > 0)) { if (page.InTimeout) page.StepOne(); continue; }
                Assert.Equal(1, draw().Poses[at].Jacket); top = true;
                for (int i = 0; i < 20 && !strip; i++) { page.Play(0.05); var m = draw(); at = Array.IndexOf(page.MatchFrame!.Who, fresh); strip = m.Stripping > 0 && at >= 0 && m.Poses[at].Jacket > 0; }
                Assert.True(strip);
            }
            _out.WriteLine($"in the timeout's picture: {top}; pulled off as he came on: {strip}"); Assert.True(top && strip);
        });
    }

    [AvaloniaFact]
    public void A_national_side_s_coach_has_your_look_too()
    {
        var (s, nation) = Run327TournamentLiveTests.HeldAtTheOpener(null); s.Coach.Look = new CoachLook { Skin = 6, Cut = HairCut.Bald, Wear = CoachWear.Polo, Colour = 2 }; var live = s.BeginTournamentGame()!;
        OnPage(s, live, new(), (page, draw) =>
        {
            draw(); var night = page.PixelNight!; bool home = live.Result.Home.Team.Abbreviation == nation.Code;
            Assert.Equal(s.Coach.Look, home ? night.HomeCoachLook : night.AwayCoachLook); Assert.Null(home ? night.AwayCoachLook : night.HomeCoachLook);
        });
    }
    private readonly HashSet<string> taken = new();
}
