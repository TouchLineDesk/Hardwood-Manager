using Avalonia;
using Avalonia.Controls;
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
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Visual run V1 (`claude/danny-pixel-match-view-dec25.md`, PV1): the match drawn as pixel people beside the discs. Everybody stands where the simulation has him, and each pose meets the simulation's moment.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun1Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun1Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);

    private static PixelMatch Match(Choreography c, ArenaDress? dress = null) => new(
        new PixelArena(PixelCourt.House(dress ?? new ArenaDress("#007A33", "#BA9653", "#F4F1EA", "BOSTON", "CELTICS", "", null, "BOS", false), CourtMarkings.Nba, 0xFF007A33, 0xFFF2F4F8)),
        PixelKit.Of(0xFF007A33, 0xFFBA9653), PixelKit.Of(0xFFF2F4F8, 0xFF00538C), p => PlayerLook.Of(p, Day), p => p.Id % 55);

    // ---------------------------------------------------------------- what a man looks like
    [Fact]
    public void A_man_keeps_his_look_and_grays_with_age_and_a_tone_read_from_his_picture_wins()
    {
        var l = RealWorldData.NewWorld(2026, 2026).League;
        var men = l.Teams.SelectMany(t => t.Roster).ToList();
        foreach (var p in men) Assert.Equal(PlayerLook.Of(p, Day), PlayerLook.Of(p, Day));
        // The same man ten years on: the same skin and hair colour, never less gray.
        foreach (var p in men)
        {
            var (now, then) = (PlayerLook.Of(p, Day), PlayerLook.Of(p, Day.AddYears(10)));
            Assert.Equal((now.Tone, now.Hair, now.Extras), (then.Tone, then.Hair, then.Extras));
            Assert.True(then.Gray >= now.Gray);
        }
        double Bearded(int age) => men.Count(p => PlayerLook.Of(p.Id, p.Ethnicity, age, 198, 95).Beard != BeardCut.None) / (double)men.Count;
        Assert.True(Bearded(19) < 0.15 && Bearded(29) > 0.4, $"{Bearded(19):0.00} at 19, {Bearded(29):0.00} at 29");
        for (int tone = 0; tone < PlayerLook.Skins.Length; tone++)
        {
            Assert.Equal(tone, PlayerLook.Of(men[0], Day, tone).Tone);
            int c = Convert.ToInt32(PlayerLook.Skins[tone][1..], 16);
            Assert.Equal(tone, PlayerLook.ToneNear((byte)(c >> 16), (byte)(c >> 8), (byte)c));
        }
        // No two of a roster's men are the same picture.
        int twins = 0;
        foreach (var t in l.Teams)
        {
            var heads = t.Roster.Select(p => string.Join(",", PixelHead.Draw(PlayerLook.Of(p, Day), HeadView.Front).Px)).ToList();
            twins += heads.Count - heads.Distinct().Count();
        }
        _out.WriteLine($"{men.Count} men, {twins} with a teammate's head");
        Assert.True(twins <= men.Count * 0.04, $"{twins} twins");
    }

    [Fact]
    public void A_photo_gives_its_skin_tone_and_a_picture_without_a_face_gives_none()
    {
        foreach (int tone in new[] { 0, 3, 6 })
        {
            using var b = new SkiaSharp.SKBitmap(260, 190); using (var c = new SkiaSharp.SKCanvas(b))
            {
                c.Clear(SkiaSharp.SKColors.Transparent);
                using var p = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColor.Parse("#17131A") }; c.DrawOval(130, 60, 42, 46, p);      // hair
                p.Color = SkiaSharp.SKColor.Parse(PlayerLook.Skins[tone]); c.DrawOval(130, 72, 36, 46, p);
                p.Color = SkiaSharp.SKColor.Parse("#1D428A"); c.DrawRect(50, 125, 160, 65, p);                                              // a blue shirt
            }
            Assert.NotNull(PixelTones.FromPhoto(b));
            var s = PixelTones.FromPhoto(b)!.Value;
            Assert.Equal(tone, PlayerLook.ToneNear(s.Red, s.Green, s.Blue));
        }
        using var blue = new SkiaSharp.SKBitmap(100, 100); blue.Erase(SkiaSharp.SKColors.RoyalBlue);
        Assert.Null(PixelTones.FromPhoto(blue));
    }

    [Fact]
    public void The_jersey_on_a_card_covers_his_shoulders()
    {
        // From the neck out to the strap's edge, the first pixel under the outline is shirt, whatever his build.
        foreach (int kg in new[] { 72, 90, 110, 135 })
        {
            var look = PlayerLook.Of(40118, Ethnicity.African, 25, 200, kg); var kit = PixelKit.Of(0xFFE03A3E, 0xFFC1D32F);
            var p = PixelPortrait.Draw(look, kit, "3");
            var skin = new[] { 0, 1 }.SelectMany(_ => new[] { PixelHead.SkinOf(look), PixelCanvas.Lit(PixelHead.SkinOf(look), 0.2), PixelCanvas.Shade(PixelHead.SkinOf(look), 0.8), PixelCanvas.Shade(PixelHead.SkinOf(look), 0.6) }).ToHashSet();
            foreach (int side in new[] { -1, 1 }) for (int d = 13; d <= 23; d++)
            {
                int x = (int)Math.Round(37.5 + side * d), y = 60; while (y < 92 && (p.Get(x, y) == 0 || p.Get(x, y) == PixelHead.Ink)) y++;
                Assert.False(skin.Contains(p.Get(x, y)), $"skin at {x},{y} ({kg} kg)");
            }
        }
    }

    /// <summary>The sample sheet for the pixel player cards (PVC): twelve invented men over the tiers, ages, builds and tones, and today's card. Saved with HW_SCREENSHOT_DIR.</summary>
    [Fact]
    public void The_sample_sheet_of_pixel_cards_is_twelve_different_men()
    {
        var teams = RealWorldData.NewWorld(2026, 2026).League.Teams;
        var men = new (string First, string Last, string Pos, Ethnicity Group, int Age, int Cm, int Kg, int Ca, int Pa, string Club, int No, int Id)[]
        {
            ("Marcus", "Tolliver", "PG", Ethnicity.African, 22, 185, 82, 78, 168, "ATL", 3, 40118), ("Stipe", "Perkovac", "SF", Ethnicity.YugoGreek, 27, 203, 104, 152, 158, "DAL", 41, 40231), ("Dante", "Whitlock", "C", Ethnicity.African, 33, 213, 122, 131, 131, "BOS", 50, 40307), ("Erik", "Sundqvall", "PF", Ethnicity.Scandinavian, 24, 208, 103, 112, 146, "MIN", 14, 40452),
            ("Jaylen", "Broussard", "SG", Ethnicity.African, 19, 196, 86, 95, 188, "NOP", 1, 40519), ("Thiago", "Valadares", "PG", Ethnicity.SouthAmerican, 29, 190, 88, 141, 143, "MIA", 11, 40677), ("Kenji", "Morimura", "SG", Ethnicity.Asian, 25, 193, 87, 104, 120, "GSW", 8, 40713), ("Isaiah", "Okonjo", "C", Ethnicity.African, 26, 216, 118, 176, 181, "PHI", 44, 40866),
            ("Will", "Hartsough", "PF", Ethnicity.Caucasian, 36, 206, 112, 121, 121, "DEN", 33, 40902), ("Rashad", "Pemberton", "SF", Ethnicity.African, 30, 201, 102, 189, 189, "LAL", 24, 41027), ("Yusuf", "Karadeniz", "C", Ethnicity.MENA, 21, 211, 109, 87, 155, "OKC", 21, 41133), ("Devin", "Castellane", "PG", Ethnicity.African, 38, 183, 81, 127, 127, "CHI", 5, 41288),
        };
        const int w = 228 * 2; int h = w * 3 / 2, gap = 24, head = 60;
        using var sheet = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(6 * w + 7 * gap, 2 * (h + gap) + gap + head * 2 + h));
        var cv = sheet.Canvas; cv.Clear(SkiaSharp.SKColor.Parse("#12161D"));
        using var ink = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.White, TextSize = 34, IsAntialias = true };
        using var gray = new SkiaSharp.SKBitmap(256, 256); using (var g = new SkiaSharp.SKCanvas(gray)) { g.Clear(SkiaSharp.SKColors.Transparent); ink.Color = SkiaSharp.SKColor.Parse("#8A8F9C"); g.DrawOval(128, 118, 72, 98, ink); g.DrawRect(100, 180, 56, 76, ink); ink.Color = SkiaSharp.SKColors.White; }
        PortraitCard Card(int i) { var m = men[i]; var t = teams.First(x => x.Abbreviation == m.Club); return new(m.Id, m.Ca, m.Pa, CrestSpec.Of(t), i % 3 == 0 ? new DraftRecord(2026 - (m.Age - 20), 1 + i % 2, 4 + i) : null, "", new JerseySpec(t.PrimaryColor, t.SecondaryColor, m.No), null, m.First, m.Last, m.Pos); }
        cv.DrawText("PIXEL CARDS: SAMPLES (INVENTED PLAYERS)", gap, 44, ink);
        var looks = new List<PlayerLook>(); var pictures = new HashSet<string>();
        for (int i = 0; i < men.Length; i++)
        {
            var m = men[i]; var c = Card(i); var look = PlayerLook.Of(m.Id, m.Group, m.Age, m.Cm, m.Kg); looks.Add(look);
            var kit = PixelKit.Of(PixelCanvas.Hex(c.Jersey!.PrimaryColor), PixelCanvas.Hex(c.Jersey.SecondaryColor));
            pictures.Add(string.Join(",", PixelPortrait.Draw(look, kit, "").Px));
            using var img = Hardwood.Desktop.Portraits.CardRenderer.Render(c, gray, w, true, PixelCardArt.For(look, kit, m.No.ToString()));
            cv.DrawImage(img, gap + i % 6 * (w + gap), head + i / 6 * (h + gap));
        }
        int y = head + 2 * (h + gap) + 44; cv.DrawText("TODAY'S CARDS, SAME MEN (GRAY HEADS: THE FACE PACK IS ONLY ON YOUR PC)", gap, y, ink);
        for (int i = 0; i < 6; i++) { using var img = Hardwood.Desktop.Portraits.CardRenderer.Render(Card(i), gray, w); cv.DrawImage(img, gap + i * (w + gap), y + 24); }
        Assert.Equal(12, pictures.Count);
        Assert.True(looks.Select(l => l.Tone).Distinct().Count() >= 4 && looks.Select(l => l.Cut).Distinct().Count() >= 6);
        Assert.True(men.Select(m => PortraitTiers.Body(m.Ca).Name).Distinct().Count() >= 6);
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); using var data = sheet.Snapshot().Encode(SkiaSharp.SKEncodedImageFormat.Png, 95); using var f = File.Create(Path.Combine(dir, "v1-cards.png")); data.SaveTo(f);
    }

    // ---------------------------------------------------------------- the picture against the simulation
    [Fact]
    public void Everybody_stands_where_the_simulation_has_him_and_the_ball_never_jumps()
    {
        PixelMatch? m = null; int trip = 0, frames = 0, dunks = 0, shots = 0, jumps = 0; double worst = 0; var seen = new HashSet<Act>(); (double X, double Y)? last = null;
        MovementProbe.Play(3, c =>
        {
            // (Every tenth trip at 30 frames a second, for the ball; the rest twice a second and at every shot.)
            m ??= Match(c); bool close = trip++ % 10 == 0;
            for (double t = 0; t <= c.Length; t += close ? 1 / 30.0 : 0.5)
            {
                var f = c.Sample(t); m.Draw(f); frames++;
                for (int i = 0; i < 10; i++)
                {
                    Assert.Equal(PixelArena.Sx(f.Players[i].X), m.Feet[i].X, 6);
                    Assert.Equal(PixelArena.Sy(f.Players[i].Y), m.Feet[i].Y, 6);
                    seen.Add(m.Acts[i]);
                }
                if (close && last is { } was) { double d = Math.Sqrt(Math.Pow(m.BallAt.X - was.X, 2) + Math.Pow(m.BallAt.Y - was.Y, 2)); worst = Math.Max(worst, d); if (d > 30) jumps++; }
                last = m.BallAt;
            }
            foreach (var s in c.Ball.Where(b => b.Mode == BallMode.Shot && b.Holder >= 0 && b.T0 <= c.Length))
            {
                m.Draw(c.Sample(s.T0)); shots++;
                Assert.True(m.Acts[s.Holder] is Act.Shoot or Act.Dunk or Act.Layup, $"{m.Acts[s.Holder]} as the ball leaves his hands");
                if (m.Acts[s.Holder] == Act.Dunk) dunks++;
            }
            last = null;
        }, stoppages: true);
        _out.WriteLine($"{frames} frames, {shots} shots, {dunks} dunks; the ball moved at most {worst:0} art pixels between frames (a thirtieth of a second), over 30 in {jumps}; poses {string.Join(", ", seen)}");
        Assert.True(shots > 100);
        Assert.True(jumps <= frames / 1000, $"{jumps} jumps");
        foreach (var a in new[] { Act.Dribble, Act.Hold, Act.Shoot, Act.Layup, Act.Pass, Act.Guard, Act.Contest, Act.Block, Act.Rebound, Act.Screen, Act.Cheer }) Assert.Contains(a, seen);
    }

    [Fact]
    public void Drawing_a_trip_changes_nothing_in_it_and_the_same_trip_gives_the_same_picture()
    {
        int n = 0;
        MovementProbe.Play(4, c =>
        {
            if (n++ is not (5 or 20)) return;
            string Said() => string.Join("|", Enumerable.Range(0, 40).Select(i => c.Sample(c.Length * i / 40)).Select(f => $"{string.Join(";", f.Players)}{f.Ball}{f.BallZ}{f.Holder}{f.HomeScore}"));
            string before = Said();
            uint[] Run() { var m = Match(c); for (double t = 0; t < c.Length; t += 0.1) m.Draw(c.Sample(t)); return m.Frame.Px.ToArray(); }
            Assert.Equal(Run(), Run());
            Assert.Equal(before, Said());
        });
    }

    [Fact]
    public void Every_kind_of_floor_is_painted_and_its_lettering_reads()
    {
        var s = RealWorldData.NewWorld(2026, 2026); int floors = 0;
        void Check(ArenaDress d, CourtMarkings lines)
        {
            var h = PixelCourt.House(d, lines, 0xFF7A0019, 0xFFF2F4F8); floors++;
            Assert.True(Math.Abs(PixelCanvas.Luma(h.Lettering) - PixelCanvas.Luma(h.Paint)) >= 0.4, $"{d.LeftBaseline}: lettering {h.Lettering:X} on {h.Paint:X}");
            var a = new PixelArena(h);
            Assert.True(a.Fans.Count > 100);
        }
        foreach (var t in s.League.Teams) Check(ArenaDress.ForPro(t, s.League.Teams[0], "NBA"), CourtMarkings.Nba);
        Check(ArenaDress.ForPro(s.League.Teams[1], s.League.Teams[2], "NBA", cup: "NBA Cup"), CourtMarkings.Fiba);
        _out.WriteLine($"{floors} floors");
    }

    [Fact]
    public void Names_and_long_words_can_be_lettered()
    {
        Assert.Equal("JOKIC", PixelFont.Plain("Jokić")); Assert.Equal("DONCIC", PixelFont.Plain("Dončić")); Assert.Equal("O'NEALE", PixelFont.Plain("O’Neale"));
        foreach (char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-.'&:!/·") { Assert.True(PixelFont.Width(c.ToString()) >= 1); var p = new PixelCanvas(12, 12); PixelFont.Draw(p, c.ToString(), 1, 1, 0xFFFFFFFF, true); Assert.True(p.Px.Any(x => x != 0), $"{c}"); }
    }

    // ---------------------------------------------------------------- on the page
    private void WithGame(Action<MainWindow, LiveGameViewModel, Action, Action<string>> body, AppSettings? settings = null, bool college = false, int width = 1480, int height = 900, double scale = 1)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        settings ??= new AppSettings(); settings.AutoPortraits = false; settings.StudioShow = false; settings.UiScale = scale; AppSettings.Use(settings);
        MainWindow? window = null; PixelCourt.ForgetError();
        try
        {
            var s = GameSession.NewGame(2026, 5, null);
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = width, Height = height };
            w.Show(); vm.AttachSession(s);
            var us = s.HumanTeam; var them = s.League.Teams.First(t => t.Abbreviation == (us.Abbreviation == "DAL" ? "BOS" : "DAL"));
            var game = new GameSimulator().StartLive(us, them, s.League.Rules, 314, s.Today);
            var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
            vm.InLiveGame = true; vm.CurrentPage = page;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name)
            {
                Settle(); w.CaptureRenderedFrame()?.Dispose();
                using var f = w.CaptureRenderedFrame();
                if (Dir is not { } dir) return;
                Directory.CreateDirectory(dir); f?.Save(Path.Combine(dir, $"v1-{name}.png"));
            }
            Settle();
            body(w, page, Settle, Shot);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
    private static T Named<T>(MainWindow w, string name) where T : Control => w.GetVisualDescendants().OfType<T>().First(c => c.Name == name);

    [AvaloniaFact]
    public void The_discs_are_the_default_and_the_picture_changes_over_in_the_middle_of_a_play()
    {
        Assert.False(System.Text.Json.JsonSerializer.Deserialize<AppSettings>("{}")!.PixelMatch);   // settings from before this run
        WithGame((w, page, settle, shot) =>
        {
            var (discs, pixels) = (Named<MatchCourt>(w, "Match"), Named<PixelCourt>(w, "PixelMatch"));
            Assert.True(discs.IsVisible && !pixels.IsVisible);
            for (int i = 0; i < 60; i++) page.Play(0.1);
            settle();
            var (t, clock, score) = (page.ScriptTime, page.BarClock, (page.BarHomeScore, page.BarAwayScore));
            page.PixelView = true; shot("switched");
            Assert.True(!discs.IsVisible && pixels.IsVisible && pixels.FramesDrawn > 0, PixelCourt.LastRenderError ?? "nothing drawn");
            Assert.Null(PixelCourt.LastRenderError);
            Assert.Equal((t, clock, score), (page.ScriptTime, page.BarClock, (page.BarHomeScore, page.BarAwayScore)));
            Assert.True(AppSettings.Load().PixelMatch);   // remembered
            // A click on a man finds him, wherever the camera is.
            foreach (bool whole in new[] { false, true })
            {
                page.PixelWhole = whole; shot(whole ? "whole" : "follow");
                var m = pixels.Match!; int found = 0;
                for (int i = 0; i < 10; i++)
                {
                    var at = new Point((m.Feet[i].X - pixels.Shown.X) * pixels.Scale, (m.Feet[i].Y - 15 - pixels.Shown.Y) * pixels.Scale);
                    if (new Rect(pixels.Bounds.Size).Contains(at)) { found++; Assert.Same(page.MatchFrame!.Who[i], pixels.PlayerAt(at)); }
                }
                Assert.True(found >= (whole ? 10 : 5), $"{found} men on screen");
                Assert.Null(pixels.PlayerAt(new Point(1, 1)));
            }
            Assert.True(AppSettings.Load().PixelWhole);
            page.PixelView = false; settle();
            Assert.True(discs.IsVisible && !pixels.IsVisible);
        });
    }

    /// <summary>Bound both ways, the two buttons switched each other for ever and froze the page: pressed by hand here, from either start, on the Settings page and in the Filters list.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_two_choices_of_picture_work_from_either_start(bool pixels)
    {
        WithGame((w, page, settle, shot) =>
        {
            void Pair(Func<RadioButton> discs, Func<RadioButton> pixel, Func<bool> on)
            {
                foreach (bool to in new[] { !pixels, pixels, !pixels, pixels })
                {
                    var b = to ? pixel() : discs();
                    typeof(Button).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(b, null); settle();   // as a press does it
                    Assert.Equal((to, to, !to), (on(), pixel().IsChecked, discs().IsChecked));
                    Assert.Equal(to, AppSettings.Current.PixelMatch);
                }
            }
            var filters = Named<Button>(w, "FiltersButton"); filters.Flyout!.ShowAt(filters); settle();
            var list = (Control)((Flyout)filters.Flyout).Content!;
            RadioButton In(string name) => list.GetVisualDescendants().OfType<RadioButton>().First(b => b.Name == name);
            Assert.Equal((pixels, !pixels), (In("PixelChoice").IsChecked, In("DiscChoice").IsChecked));
            Pair(() => In("DiscChoice"), () => In("PixelChoice"), () => page.PixelView);
            filters.Flyout.Hide(); settle();
            var vm = (MainViewModel)w.DataContext!; vm.InLiveGame = false; vm.Navigate("Settings"); settle();
            var settings = Assert.IsType<SettingsViewModel>(vm.CurrentPage);
            Assert.Equal(pixels, settings.MatchPixels);
            Pair(() => Named<RadioButton>(w, "DiscSetting"), () => Named<RadioButton>(w, "PixelSetting"), () => settings.MatchPixels);
        }, new AppSettings { PixelMatch = pixels });
    }

    [AvaloniaFact]
    public void The_camera_is_on_the_ball_after_a_step_and_after_changing_over_while_paused() => WithGame((w, page, settle, shot) =>
    {
        var pixels = Named<PixelCourt>(w, "PixelMatch");
        void OnBall(string when)
        {
            settle(); w.CaptureRenderedFrame()?.Dispose(); settle();
            var b = pixels.Match!.BallAt; var see = pixels.Shown;
            Assert.True(b.X > see.X + 20 && b.X < see.Right - 20, $"{when}: the ball at {b.X:0}, {see.X:0} to {see.Right:0} shown");
        }
        for (int i = 0; i < 10; i++) { page.StepOneCommand.Execute(null); OnBall($"step {i}"); }
        page.PixelWhole = true; settle(); w.CaptureRenderedFrame()?.Dispose(); page.PixelWhole = false; OnBall("whole court and back");
        page.PixelView = false; settle(); for (int i = 0; i < 40; i++) page.Play(0.25); settle(); page.PixelView = true; OnBall("discs and back");
        Assert.Null(PixelCourt.LastRenderError);
    }, new AppSettings { PixelMatch = true });

    [AvaloniaFact]
    public void The_same_game_ends_the_same_with_the_pixels_on_or_off()
    {
        var results = new List<string>();
        foreach (bool on in new[] { false, true })
            WithGame((w, page, settle, shot) =>
            {
                for (int i = 0; i < 300; i++) { page.Play(0.25); if (i % 12 == 0) { settle(); w.CaptureRenderedFrame()?.Dispose(); } }
                string stretch = $"{page.BarClock} {page.BarPeriod} {page.BarHomeScore}-{page.BarAwayScore} {page.Commentary}";
                page.SimToEndCommand.Execute(null); settle(); w.CaptureRenderedFrame()?.Dispose();
                results.Add($"{stretch} | final {page.BarHomeScore}-{page.BarAwayScore} {string.Join(";", page.HomeBox.Concat(page.AwayBox))}");
            }, new AppSettings { PixelMatch = on });
        Assert.Equal(results[0], results[1]);
        Assert.Null(PixelCourt.LastRenderError);
        _out.WriteLine(results[0]);
    }

    [AvaloniaTheory]
    [InlineData(1480, 900, 1.0)]
    [InlineData(1280, 800, 1.0)]
    [InlineData(1280, 800, 1.3)]
    [InlineData(1920, 1080, 1.0)]
    public void It_fills_the_court_s_room_at_every_size(int width, int height, double scale) => WithGame((w, page, settle, shot) =>
    {
        var pixels = Named<PixelCourt>(w, "PixelMatch");
        for (int i = 0; i < 90; i++) { page.Play(0.1); if (i % 3 == 0) { settle(); w.CaptureRenderedFrame()?.Dispose(); } }
        foreach (bool whole in new[] { false, true })
        {
            page.PixelWhole = whole; shot($"{width}-{scale * 100:0}-{(whole ? "whole" : "follow")}");
            Assert.Null(PixelCourt.LastRenderError);
            double x0 = PixelArena.X0 - PixelArena.ApronX, x1 = PixelArena.X0 + PixelArena.CourtW + PixelArena.ApronX;
            if (whole) Assert.True(pixels.Shown.X <= x0 && pixels.Shown.Right >= x1, $"{pixels.Shown} cuts the floor");
            Assert.True(pixels.Shown.Y <= PixelArena.Y0 - PixelArena.ApronY && pixels.Shown.Bottom >= PixelArena.Y0 + PixelArena.CourtH + PixelArena.ApronY - 1, $"{pixels.Shown} cuts a sideline");
            _out.WriteLine($"{width} x {height} at {scale:P0}, {(whole ? "whole" : "follow")}: court {pixels.Bounds.Width:0} x {pixels.Bounds.Height:0}, scale {pixels.Scale:0.00}");
        }
        var ms = pixels.FrameMs.Skip(3).OrderBy(x => x).ToList();
        _out.WriteLine($"{ms.Count} frames: median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms");
    }, new AppSettings { PixelMatch = true }, width: width, height: height, scale: scale);
}
