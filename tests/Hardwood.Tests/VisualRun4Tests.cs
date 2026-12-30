using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.PixelArt;
using Hardwood.Desktop.Portraits;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using Shown = Hardwood.Desktop.Controls.Portraits;

namespace Hardwood.Tests;

/// <summary>Visual run V4 (`claude/danny-pixel-match-view-dec25.md`, PVC): the player cards with a pixel player instead of a face.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun4Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun4Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);

    private static void Save(SKSurface s, string name) { if (Dir is not { } dir) return; Directory.CreateDirectory(dir); using var img = s.Snapshot(); using var data = img.Encode(SKEncodedImageFormat.Png, 95); using var f = File.Create(Path.Combine(dir, name)); data.SaveTo(f); }

    [Fact]
    public void No_two_men_of_the_league_have_the_same_card_and_the_number_reads()
    {
        var teams = RealWorldData.NewWorld(2026, 2026).League.Teams.OrderBy(t => t.Id).ToList();
        // The man alone, with no number: two with one picture would be twins.
        var pictures = new Dictionary<string, int>(); int men = 0;
        foreach (var t in teams)
        {
            var kit = PixelCards.KitOf(new JerseySpec(t.PrimaryColor, t.SecondaryColor, 0));
            foreach (var p in t.Roster) { men++; var look = PlayerLook.Of(p, Day); var key = string.Join(",", PixelPortrait.Draw(look, kit, "", PixelMan.BandOf(look, kit)).Px); pictures[key] = pictures.GetValueOrDefault(key) + 1; }
            // His number, seven art pixels high at twice the size, is whole above the name plate and reads on the shirt.
            var plain = PixelPortrait.Draw(PlayerLook.Of(t.Roster[0], Day), kit, ""); var worn = PixelPortrait.Draw(PlayerLook.Of(t.Roster[0], Day), kit, "8");
            var changed = Enumerable.Range(0, worn.Px.Length).Where(k => worn.Px[k] != plain.Px[k]).ToList();
            Assert.True(changed.Max(k => k / worn.W) < worn.H - PixelCards.Sunk, $"{t.Abbreviation}: the plate cuts the number");
            double reads = changed.Select(k => PixelKit.Contrast(worn.Px[k], kit.Shirt)).Max();
            Assert.True(reads >= 4.0, $"{t.Abbreviation}: {reads:0.0}:1");
        }
        _out.WriteLine($"{men} men, {men - pictures.Count} doubles");
        Assert.Equal(men, pictures.Count);
    }

    [Fact]
    public void The_card_and_the_match_show_the_same_man_and_the_card_stays_until_he_looks_different()
    {
        var root = Path.Combine(Path.GetTempPath(), $"hw-v4-tone-{Guid.NewGuid():N}"); Directory.CreateDirectory(Path.Combine(root, "African"));
        AppSettings.Use(new AppSettings { FaceFolder = root, UseGraphicsPack = false, RealPlayerPhotos = false });
        try
        {
            using (var b = new SKBitmap(256, 256)) { b.Erase(SKColor.Parse(PlayerLook.Skins[6])); using var d = b.Encode(SKEncodedImageFormat.Png, 100); File.WriteAllBytes(Path.Combine(root, "African", "African1.png"), d.ToArray()); }
            var t = RealWorldData.NewWorld(2026, 2026).League.Teams[0]; var p = t.Roster[0]; p.FaceFile = "African/African1.png";
            var card = PortraitCard.One(p, null, t, true, null, Day);
            var look = PixelCards.Look(card, root);
            Assert.Equal(6, look.Tone);
            Assert.Equal(PlayerLook.Of(p, Day, PixelTones.For(p)), look with { Span = p.WingspanCm - p.HeightCm });        // (the match's own way to him; the card ends at his chest, so it isn't told how long his arms are: visual run V23)
            // The key: the same tomorrow; new with another club, tier, or a haircut lost to age.
            string key = PixelCards.Key(card, true);
            Assert.Equal(key, PixelCards.Key(PortraitCard.One(p, null, t, true, null, Day.AddDays(1)), true));
            Assert.NotEqual(key, PixelCards.Key(card with { Jersey = new("#FFFFFF", "#000000", 3) }, true));
            Assert.NotEqual(key, PixelCards.Key(card with { CurrentAbility = 40 }, true));
            Assert.NotEqual(key, PixelCards.Key(PortraitCard.One(p, null, t, true, null, Day.AddYears(14)), true));
            Assert.NotEqual(key, PixelCards.Key(card, false));
            // Whoever's birthday it is, few cards are drawn again for it.
            var all = RealWorldData.NewWorld(2026, 2026).League.Teams.SelectMany(x => x.Roster).ToList();
            int again = all.Count(m => PlayerLook.Of(m.Id, m.Ethnicity, 24, m.HeightCm, m.WeightKg).Key != PlayerLook.Of(m.Id, m.Ethnicity, 25, m.HeightCm, m.WeightKg).Key);
            Assert.True(again < all.Count * 0.12, $"{again} of {all.Count} at 25");
        }
        finally { AppSettings.Use(null); Directory.Delete(root, true); }
    }

    [Fact]
    public void An_art_pixel_is_four_by_four_on_the_card_and_on_the_collector_card()
    {
        var t = RealWorldData.NewWorld(2026, 2026).League.Teams[0]; var card = PortraitCard.One(t.Roster[0], null, t, true, null, Day);
        var (art, whole) = PixelCards.Render(card, PixelCards.Look(card, null));
        using (art) using (whole) using (var a = SKBitmap.FromImage(art)) using (var w = SKBitmap.FromImage(whole))
        {
            Assert.Equal((304, 456, 304, 372), (w.Width, w.Height, a.Width, a.Height));
            int foot = (int)Math.Ceiling(CardRenderer.PlateTop * 304 / 228f), top = foot - (PixelPortrait.H - PixelCards.Sunk) * 4;
            for (int y = 30; y < 58; y++) for (int x = 30; x < 46; x++)   // his face
            {
                var c = w.GetPixel(x * 4, top + y * 4);
                for (int i = 0; i < 16; i++) Assert.Equal(c, w.GetPixel(x * 4 + i % 4, top + y * 4 + i / 4));
            }
            // The collector card's picture is the same man higher up, on the same tier, with no badge over it and nothing cut from its corners.
            for (int y = 30; y < 58; y++) for (int x = 30; x < 46; x++) Assert.Equal(w.GetPixel(x * 4, top + y * 4), a.GetPixel(x * 4, y * 4));
            Assert.Equal((0, 255), (w.GetPixel(302, 2).Alpha, a.GetPixel(302, 2).Alpha));
            Assert.NotEqual(a.GetPixel(52, 40), w.GetPixel(52, 40));
        }
    }

    [Fact]
    public async Task A_career_draws_your_league_with_no_face_pack_and_others_when_they_are_looked_at()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-v4-{Guid.NewGuid():N}"); Directory.CreateDirectory(dir);
        AppSettings.Use(new AppSettings { FaceFolder = Path.Combine(dir, "none") }); PortraitService.Off = false;
        var svc = PortraitService.Instance;
        try
        {
            Assert.True(AppSettings.Current.PixelCards);   // the default (Danny, Dec 27)
            var s = GameSession.NewGame(2026, 1, Path.Combine(dir, "career.hwsave"));
            Shown.UseSave(s.Save!.Path); string folder = Shown.Folder!;
            string File1(int id) => Path.Combine(folder, Shown.PixelFile(id)); string Art(int id) => Path.Combine(folder, Shown.PixelArtFile(id));
            var sw = Stopwatch.StartNew(); svc.Request(s); double asked = sw.Elapsed.TotalMilliseconds; await svc.CurrentPixels;
            var league = s.League.Teams.SelectMany(t => t.Roster).ToList();
            _out.WriteLine($"{league.Count} cards in {sw.Elapsed.TotalSeconds:0.0} s, {asked:0} ms of it on the game's thread; {s.World.Players.Count()} players abroad");
            Assert.All(league, p => Assert.True(File.Exists(File1(p.Id)) && File.Exists(Art(p.Id))));
            Assert.All(league, p => Assert.Null(p.FaceFile));      // nothing is written on a player
            Assert.Equal("", svc.Status);

            // A man abroad: no card until he is on a page.
            var far = s.World.Clubs.First(c => c.Roster.Count > 0).Roster[0];
            Assert.False(File.Exists(File1(far.Id)));
            svc.Want(far.Id); await svc.CurrentPixels;
            Assert.True(File.Exists(File1(far.Id)));

            // A retired man gets one too, in the shirt he played most in, and keeps it.
            var old = s.League.Teams[3].Roster[^1]; s.League.Teams[3].Roster.Remove(old); File.Delete(File1(old.Id)); s.League.Retired.Add(old);
            svc.Request(s); await svc.CurrentPixels; Assert.False(File.Exists(File1(old.Id)));
            svc.Want(old.Id); await svc.CurrentPixels; Assert.True(File.Exists(File1(old.Id)));

            // Nothing changed: nothing drawn. One man up a tier: his card alone, and the man abroad's when he changes.
            var stamps = Directory.GetFiles(folder, "*.png").ToDictionary(f => f, File.GetLastWriteTimeUtc);
            await Task.Delay(30); svc.Request(s); await svc.CurrentPixels;
            Assert.All(stamps, f => Assert.Equal(f.Value, File.GetLastWriteTimeUtc(f.Key)));
            var riser = league.First(p => p != old && p.CurrentAbility < 100); riser.CurrentAbility = 170; far.CurrentAbility = 170;
            svc.Request(s); await svc.CurrentPixels;
            Assert.Equal(new[] { File1(riser.Id), Art(riser.Id), File1(far.Id), Art(far.Id) }.Order(), stamps.Where(f => File.GetLastWriteTimeUtc(f.Key) != f.Value).Select(f => f.Key).Order());

            // The state file is lost: whoever has a card is still kept up to date, a retired man included when the drawing changes.
            File.WriteAllText(Path.Combine(folder, PortraitService.PixelStateFile), "{}"); far.CurrentAbility = 40;
            var before = File.GetLastWriteTimeUtc(File1(far.Id)); var retiredBefore = File.GetLastWriteTimeUtc(File1(old.Id)); await Task.Delay(30);
            typeof(PortraitService).GetField("_bookFolder", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(svc, "");
            svc.Request(s); await svc.CurrentPixels;
            Assert.True(File.GetLastWriteTimeUtc(File1(far.Id)) > before && File.GetLastWriteTimeUtc(File1(old.Id)) > retiredBefore);

            // Real faces chosen: the pixel files stay for the way back.
            AppSettings.Current.PixelCards = false; svc.Request(s);
            Assert.Equal("Portraits: face pack not found", svc.Status); Assert.True(File.Exists(File1(riser.Id)));
        }
        finally { AppSettings.Use(null); PortraitService.Off = true; Shown.UseSave(null); try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public async Task With_a_face_pack_a_man_has_his_face_from_the_start_so_choosing_Real_faces_and_back_leaves_him_as_he_was()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-v4f-{Guid.NewGuid():N}"); var pack = Path.Combine(dir, "pack");
        using (var b = new SKBitmap(64, 64))
        {
            b.Erase(SKColor.Parse(PlayerLook.Skins[5])); using var d = b.Encode(SKEncodedImageFormat.Png, 100); var bytes = d.ToArray();
            foreach (var e in Enum.GetValues<Ethnicity>()) { var f = EthnicityInfo.FolderName(e); Directory.CreateDirectory(Path.Combine(pack, f)); for (int i = 1; i <= 40; i++) File.WriteAllBytes(Path.Combine(pack, f, $"{f}{i}.png"), bytes); }
        }
        AppSettings.Use(new AppSettings { FaceFolder = pack }); PortraitService.Off = false; var svc = PortraitService.Instance; svc.ResetLibrary();
        try
        {
            var s = GameSession.NewGame(2026, 1, Path.Combine(dir, "career.hwsave")); Shown.UseSave(s.Save!.Path);
            // A man asked for while the pack is being read is not forgotten; while the game is being played on another thread nothing reads it.
            var far = s.World.Clubs.First(c => c.Roster.Count > 0).Roster[0];
            PortraitService.Busy = () => true; svc.Request(s); await svc.CurrentPixels; Assert.Null(far.FaceFile); PortraitService.Busy = null; svc.ResetLibrary();
            svc.Request(s); svc.Want(far.Id); await svc.CurrentPixels;
            Assert.True(File.Exists(Path.Combine(Shown.Folder!, Shown.PixelFile(far.Id))));
            var man = s.HumanTeam.Roster.First(p => p.FaceFile != null); var face = man.FaceFile;
            Assert.True(File.Exists(Path.Combine(Shown.Folder!, Shown.PixelFile(man.Id))));
            Assert.Equal(5, PixelCards.Look(PortraitCard.One(man, null, null, false, null, s.Today), pack).Tone);
            svc.Request(s); await svc.CurrentPixels; Assert.Equal(face, man.FaceFile); Assert.Equal("", svc.Status);
        }
        finally { AppSettings.Use(null); PortraitService.Off = true; svc.ResetLibrary(); Shown.UseSave(null); try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [AvaloniaFact]
    public void The_choice_is_in_Settings_and_a_man_with_no_card_is_the_pixel_man()
    {
        var file = AppSettings.FilePath; AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-v4-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings());
        try
        {
            var vm = new GraphicsSettingsViewModel(() => Array.Empty<(string, IEnumerable<Team>)>());
            var view = new GraphicsSettingsView { DataContext = vm }; var w = new Window { Content = new ScrollViewer { Content = view }, Width = 1000, Height = 1000 }; w.Show(); w.UpdateLayout();
            RadioButton B(string n) => view.FindControl<RadioButton>(n)!;
            Assert.True(B("PixelCardSetting").IsChecked == true && B("FaceCardSetting").IsChecked == false);
            B("FaceCardSetting").Command!.Execute("faces"); w.UpdateLayout();
            Assert.False(AppSettings.Load().PixelCards); Assert.True(B("FaceCardSetting").IsChecked);
            vm.ChooseCardsCommand.Execute("pixel"); Assert.True(AppSettings.Load().PixelCards); w.Close();

            var t = RealWorldData.NewWorld(2026, 2026).League.Teams[0];
            var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8, Background = Avalonia.Media.Brushes.Black };
            foreach (var p in t.Roster.Take(6)) row.Children.Add(new Avatar { Player = p, Team = t, Width = 48, Height = 48 });
            row.Children.Add(new Avatar { Player = t.Roster[6], Width = 180, Height = 180 });
            var win = new Window { Content = row, Width = 620, Height = 200 }; win.Show(); win.UpdateLayout();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            // (Painted straight into a picture: on a busy runner the window's own frame can be missing, and CaptureRenderedFrame then gives null.)
            using var shot = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(620, 200)); shot.Render(row); if (Dir is { } d) { Directory.CreateDirectory(d); shot.Save(Path.Combine(d, "v4-avatars.png")); }
            // His eyes are the pixel man's whites.
            using var ms = new MemoryStream(); shot.Save(ms); ms.Position = 0; using var bmp = SKBitmap.Decode(ms);
            int whites = 0; for (int y = 0; y < bmp.Height; y++) for (int x = bmp.Width - 260; x < bmp.Width; x++) if (bmp.GetPixel(x, y) is { Red: 0xF6, Green: 0xF1, Blue: 0xEA }) whites++;
            Assert.True(whites > 40, $"{whites} pixels of eye"); win.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();   // (nothing of the closed windows is left for the next test to lay out)
        }
        finally { AppSettings.Use(null); try { File.Delete(AppSettings.FilePath); } catch (IOException) { } AppSettings.FilePath = file; }
    }

    /// <summary>Every tier, with players from abroad, a free agent with no club, a drafted man, a long name; and how well each club's number reads.</summary>
    [Fact]
    public void Every_clubs_number_reads_on_its_shirt()
    {
        var (league, world) = RealWorldData.NewWorld(2026, 2026); var clubs = league.Teams.Concat(world.Clubs).Concat(world.College?.Programs ?? new List<Team>()).ToList();
        var poor = new List<string>();
        foreach (var t in clubs)
        {
            var kit = PixelCards.KitOf(new JerseySpec(t.PrimaryColor, t.SecondaryColor, 8)); var p = PixelPortrait.Draw(PlayerLook.Of(7, Ethnicity.African, 25, 200, 95), kit, "8");
            var none = PixelPortrait.Draw(PlayerLook.Of(7, Ethnicity.African, 25, 200, 95), kit, "");
            double best = Enumerable.Range(0, p.Px.Length).Where(i => p.Px[i] != none.Px[i]).Max(i => PixelKit.Contrast(p.Px[i], kit.Shirt));
            if (best < 4.5) poor.Add($"{t.Abbreviation} {best:0.0}");
            Assert.True(best >= 4, $"{t.Name}: {best:0.0}");
        }
        _out.WriteLine($"{clubs.Count} clubs, {poor.Count} under 4.5:1: {string.Join(", ", poor.Take(12))}");
        if (Dir == null) return;
        var abroad = world.Clubs.Where(c => c.Roster.Count > 0).ToList(); var tiers = new[] { 70, 90, 105, 118, 130, 138, 146, 154, 160, 168, 176, 184, 192 };
        using var s = SKSurface.Create(new SKImageInfo(8 * 312, 2 * 464)); s.Canvas.Clear(SKColor.Parse("#12161D"));
        for (int i = 0; i < 16; i++)
        {
            var club = abroad[i * 9 % abroad.Count]; var p = club.Roster[i % club.Roster.Count]; bool free = i is 13 or 14;
            var c = PortraitCard.One(p, free ? null : CrestSpec.Of(club), free ? null : club, true, null, Day) with { CurrentAbility = tiers[Math.Min(i, 12)], PotentialAbility = Math.Min(200, tiers[Math.Min(i, 12)] + i * 3 % 20) };
            if (i % 3 == 1) c = c with { Draft = new DraftRecord(2022, 1, 7) };
            if (i == 15) c = c with { FirstName = "Shai", LastName = "Gilgeous-Alexander", Position = "PG" };
            var (art, card) = PixelCards.Render(c, PixelCards.Look(c, null)); using (art) using (card) s.Canvas.DrawImage(card, i % 8 * 312 + 4, i / 8 * 464 + 4);
        }
        Save(s, "v4-tiers.png");
    }

    /// <summary>Pictures of the pages that show players, from a career, with the cards drawn (HW_SCREENSHOT_DIR).</summary>
    [AvaloniaFact]
    public async Task Pages_with_the_cards_drawn()
    {
        if (Dir is not { } shots) return;
        var dir = Path.Combine(Path.GetTempPath(), $"hw-v4p-{Guid.NewGuid():N}"); Directory.CreateDirectory(dir); Directory.CreateDirectory(shots);
        AppSettings.Use(new AppSettings { FaceFolder = Path.Combine(dir, "none"), GuideOn = false }); PortraitService.Off = false;
        try
        {
            var vm = new MainViewModel(); var w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show();
            var start = (StartViewModel)vm.CurrentPage!; start.SavePath = Path.Combine(dir, "c.hwsave"); start.SeedText = "2026";
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "BOS"); start.NewGame();
            var s = vm.Session!; for (int i = 0; i < 40; i++) s.AdvanceDay(); vm.AfterTick();
            async Task Snap(string name)
            {
                for (int i = 0; i < 4; i++) { w.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.CaptureRenderedFrame()?.Dispose(); await PortraitService.Instance.CurrentPixels; await Task.Delay(60); }
                using var f = w.CaptureRenderedFrame()!; f.Save(Path.Combine(shots, $"v4-page-{name}.png"));
            }
            foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
            {
                w.Width = width; UiScale.Set(scale); string at = $"{width}-{scale * 100:0}";
                foreach (var page in new[] { "Home", "Roster", "League Leaders", "Transactions" }) { try { vm.Navigate(page); if (vm.CurrentPage is RosterViewModel r) r.CardView = true; } catch (Exception e) { _out.WriteLine(page + ": " + e.Message); continue; } await Snap($"{page.Replace(" ", "")}-{at}"); }
                vm.ShowPlayer(s.HumanTeam.Roster[0]); await Snap($"Player-{at}");
                vm.ShowPlayer(s.World.Clubs.ElementAt(4).Roster[0]); await Snap($"Abroad-{at}");
                if (scale == 1.0 && width == 1480) { vm.Navigate("Settings"); ((SettingsViewModel)vm.CurrentPage!).Section = SettingsViewModel.PacksSection; await Snap($"Settings-{at}"); }
            }
            w.Close(); Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }
        finally { UiScale.Set(1); AppSettings.Use(null); PortraitService.Off = true; Shown.UseSave(null); try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public void Sheets_of_the_league()
    {
        if (Dir == null) return;
        var teams = RealWorldData.NewWorld(2026, 2026).League.Teams.OrderBy(t => t.Id).Take(8).ToList();
        var cards = teams.SelectMany(t => PortraitCardsOf(t).Take(8)).ToList();
        var sw = Stopwatch.StartNew();
        using var s = SKSurface.Create(new SKImageInfo(16 * 160, 4 * 240)); s.Canvas.Clear(SKColor.Parse("#12161D"));
        using var small = SKSurface.Create(new SKImageInfo(16 * 56, 4 * 56)); small.Canvas.Clear(SKColor.Parse("#12161D"));
        using var hq = new SKPaint { FilterQuality = SKFilterQuality.High };
        for (int i = 0; i < cards.Count; i++)
        {
            var (art, card) = PixelCards.Render(cards[i], PixelCards.Look(cards[i], null)); using (art) using (card)
            {
                s.Canvas.DrawImage(card, SKRect.Create(i % 16 * 160 + 4, i / 16 * 240 + 4, 152, 228), hq);
                float u = PixelCards.Width / CardRenderer.UW; var h = CardRenderer.HeadSquare;
                small.Canvas.DrawImage(card, new SKRect(h.Left * u, h.Top * u, h.Right * u, h.Bottom * u), SKRect.Create(i % 16 * 56 + 4, i / 16 * 56 + 4, 48, 48), hq);
            }
        }
        Save(s, "v4-64.png"); Save(small, "v4-64-small.png");
        using var big = SKSurface.Create(new SKImageInfo(6 * 312, 2 * 464)); big.Canvas.Clear(SKColor.Parse("#12161D"));
        for (int i = 0; i < 12; i++) { var (art, card) = PixelCards.Render(cards[i * 5], PixelCards.Look(cards[i * 5], null)); using (art) using (card) big.Canvas.DrawImage(card, i % 6 * 312 + 4, i / 6 * 464 + 4); }
        Save(big, "v4-12.png");
    }

    [Fact]
    public void The_time_and_the_room_a_card_takes()
    {
        if (Dir == null) return;
        var teams = RealWorldData.NewWorld(2026, 2026).League.Teams.ToList();
        var cards = teams.SelectMany(PortraitCardsOf).Take(200).ToList();
        var dir = Path.Combine(Path.GetTempPath(), "hw-v4-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        try
        {
            for (int round = 0; round < 2; round++)
            {
                var sw = Stopwatch.StartNew();
                foreach (var c in cards) PixelCards.RenderPairToFiles(c, null, Path.Combine(dir, c.PlayerId + ".png"), Path.Combine(dir, c.PlayerId + ".art.png"));
                _out.WriteLine($"pixel: {sw.Elapsed.TotalMilliseconds / cards.Count:0.0} ms a pair, {new DirectoryInfo(dir).GetFiles().Sum(f => f.Length) / 1024.0 / cards.Count:0} KB a pair");
            }
            using var face = new SKBitmap(256, 256); using (var g = new SKCanvas(face)) { g.Clear(SKColors.Transparent); using var p = new SKPaint { Color = SKColors.SaddleBrown, IsAntialias = true }; g.DrawOval(128, 118, 72, 98, p); g.DrawRect(100, 180, 56, 76, p); }
            var file = Path.Combine(dir, "face.png"); using (var d = face.Encode(SKEncodedImageFormat.Png, 100)) File.WriteAllBytes(file, d.ToArray());
            var old = Path.Combine(dir, "old"); Directory.CreateDirectory(old);
            var sw2 = Stopwatch.StartNew();
            foreach (var c in cards) CardRenderer.RenderPairToFiles(c with { Seed = null }, file, Path.Combine(old, c.PlayerId + ".png"), Path.Combine(old, c.PlayerId + ".art.png"));
            _out.WriteLine($"faces: {sw2.Elapsed.TotalMilliseconds / cards.Count:0.0} ms a pair, {new DirectoryInfo(old).GetFiles().Sum(f => f.Length) / 1024.0 / cards.Count:0} KB a pair");
            var looks = cards.Select(c => (PixelCards.Look(c, null), PixelCards.KitOf(c.Jersey))).ToList(); sw2.Restart();
            foreach (var (l, k) in looks) PixelPortrait.Draw(l, k, "12"); _out.WriteLine($"portrait alone: {sw2.Elapsed.TotalMilliseconds / looks.Count:0.00} ms");
        }
        finally { Directory.Delete(dir, true); }
    }

    private static IEnumerable<PortraitCard> PortraitCardsOf(Team t) => t.Roster.Select(p => PortraitCard.One(p, CrestSpec.Of(t), t, true, null, Day));
}
