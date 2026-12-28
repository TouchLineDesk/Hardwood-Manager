using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.PixelArt;
using Hardwood.Desktop.ViewModels;
using SkiaSharp;
using Xunit;
using static Hardwood.Desktop.PixelArt.PixelCanvas;
namespace Hardwood.Tests;
/// <summary>Drawings for Danny (Dec 28): honours that stay the same size however much is won. Not for merging.</summary>
public class BannerPlan2
{
    private const uint Dark = 0xFF0E0C18, Gold = 0xFFF2C230, Pale = 0xFFF2EFE6; private static uint P, T;
    private static readonly int[] Nums = { 0, 3, 7, 11, 14, 21, 22, 23, 30, 32, 33, 34, 40, 45, 50 };
    private static void Mid(PixelCanvas c, string s, int x, int y, uint ink, bool big = false, int k = 1) => PixelFont.Draw(c, s, x - PixelFont.Width(s, big, k) / 2, y, ink, big, k);
    private static void Cloth(PixelCanvas c, int mid, int w, int h, uint cloth, uint trim)
    {
        int x = mid - w / 2, y = 20; foreach (int at in new[] { x + 5, x + w - 6 }) c.Rect(at, 0, 1, y, 0xFF54597F);
        c.Rect(x - 1, y - 1, w + 2, h + 2, PixelHead.Ink); c.Rect(x, y, w, h, cloth); c.Frame(x + 1, y + 1, w - 2, h - 2, trim);
    }
    private static void Count(PixelCanvas c, int mid, string what, int n, int latest) { Cloth(c, mid, 54, 45, Pale, P); Mid(c, what, mid, 24, P); Mid(c, "CHAMPIONS", mid, 31, P); Mid(c, n > 1 ? $"X{n}" : $"{latest}", mid, 39, P, true, n > 1 ? 2 : 1); if (n > 1) Mid(c, $"LAST {latest}", mid, 57, PixelHead.Ink); }
    private static void Numbers(PixelCanvas c, int mid, int[] n) { Cloth(c, mid, 54, 45, P, T); Mid(c, "RETIRED", mid, 24, Pale); for (int i = 0; i < n.Length; i++) Mid(c, n[i].ToString(), mid - 17 + i % 3 * 17, 33 + i / 3 * 13, Pale, true); }
    private static void One(PixelCanvas c, bool late) { int a = 16; Count(c, PixelArena.FarAisles[1] + a, "NBA", late ? 25 : 1, late ? 2051 : 2029); if (!late) return; Count(c, PixelArena.FarAisles[2] + a, "NBA CUP", 6, 2050); Numbers(c, PixelArena.FarAisles[3] + a, Nums[..6]); }
    private static void Two(PixelCanvas c, bool late)
    {
        int l = PixelHall.ScreenX - 45, t = 24, x = PixelHall.ScreenX; c.Rect(l, t, 90, 38, 0xFF0B0A14);
        if (late) { Mid(c, "RETIRED NUMBERS", x, t + 3, Gold); for (int i = 0; i < 15; i++) Mid(c, Nums[i].ToString(), l + 11 + i % 5 * 17, t + 12 + i / 5 * 8, Pale); }
        else { Mid(c, "NBA CHAMPIONS", x, t + 5, Gold); Mid(c, "2029", x, t + 15, Pale, true, 2); }
    }
    private static void Titles(PixelCanvas c) { int l = PixelHall.ScreenX - 45, t = 24, x = PixelHall.ScreenX; c.Rect(l, t, 90, 38, 0xFF0B0A14); Mid(c, "NBA CHAMPIONS", x, t + 3, Gold); Mid(c, "25", x, t + 11, Pale, true, 2); Mid(c, "LAST 2051", x, t + 29, Gold); }
    private static void Three(PixelCanvas c, bool late, bool numbers = false)
    {
        const int l = 786, w = 96, y = 76; c.Rect(l, y - 2, w, 16, PixelHead.Ink); c.Rect(l + 1, y - 1, w - 2, 14, P); c.Frame(l + 1, y - 1, w - 2, 14, T);
        if (numbers) Mid(c, "RETIRED 3 7 11 14 21", l + w / 2, y + 4, Pale); else Mid(c, late ? "25X CHAMPIONS" : "CHAMPIONS 2029", l + w / 2, y + 3, Pale, true);
    }
    private static PixelCanvas Label(string s, string t, int w) { var c = new PixelCanvas(w, 26); c.Rect(0, 0, w, 26, Dark); PixelFont.Draw(c, s, 8, 4, Gold, true, 1); PixelFont.Draw(c, t, 8, 15, Pale, true, 1); return c; }

    [Fact]
    public void Draw()
    {
        if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is not { Length: > 0 } dir) return; Directory.CreateDirectory(dir);
        var s = GameSession.NewGame(2026, 5, null); Team B(string k) => s.League.Teams.First(t => t.Abbreviation == k); var (home, away) = (B("BOS"), B("LAL")); P = Hex(home.PrimaryColor); T = Hex(home.SecondaryColor);
        var all = new List<Choreography>(); MovementProbe.Play(3, all.Add, stoppages: true, farBenches: true); var trip = all.First(c => c.Length > 8 && c.Input.Index > 3);
        PixelCanvas Court(int level) { var d = LiveGameViewModel.DressFor(s, home, away, null); var n = ArenaNight.For(s, home, away, null, d) with { Hall = new(HallSize.Arena, level) }; var h = PixelCourt.House(d, CourtMarkings.Nba, 0xFFF2F4F8, Hex(away.PrimaryColor), n); var m = new PixelMatch(new PixelArena(h), PixelKit.Of(h.HomeKit, h.Trim), PixelKit.Of(h.AwayKit, 0xFFF2F4F8), p => PlayerLook.Of(p, new DateOnly(2026, 11, 5)), p => p.Id % 55); for (double t = 0; t < 5; t += 0.05) m.Draw(trip.Sample(t) with { HomeScore = 48, AwayScore = 45, Clock = 312 }); return m.Frame; }
        PixelCanvas Of(PixelCanvas from, Action<PixelCanvas> on, int x, int y, int w, int h) { var full = new PixelCanvas(from.W, from.H); full.Blit(from, 0, 0); on(full); var o = new PixelCanvas(w, h); o.Blit(full, -x, -y); return o; }
        void Save(string name, params PixelCanvas[] parts)
        {
            const int k = 2; int w = 764, h = parts.Sum(p => p.H); var c = new PixelCanvas(w, h); int y = 0; foreach (var p in parts) { c.Blit(p, 0, y); y += p.H; }
            using var b = new SKBitmap(new SKImageInfo(w * k, h * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); var px = new int[w * k * h * k]; for (int j = 0; j < h * k; j++) for (int i = 0; i < w * k; i++) px[j * w * k + i] = (int)(c.Px[j / k * w + i / k] | 0xFF000000);
            System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); using var f = File.Create(Path.Combine(dir, name)); b.Encode(f, SKEncodedImageFormat.Png, 100);
        }
        var three = Court(3); var five = Court(5);
        PixelCanvas Whole(PixelCanvas c, Action<PixelCanvas> on) => Of(c, on, 118, 0, 764, 431); PixelCanvas Top(PixelCanvas c, Action<PixelCanvas> on) => Of(c, on, 118, 0, 764, 92);
        Save("Idea 1 - one banner per trophy.png", Label("IDEA 1: ONE BANNER PER TROPHY, WITH A COUNT", "YEAR 30: 25 TITLES, 6 CUPS, 15 RETIRED NUMBERS (6 AT A TIME, THEY TAKE TURNS)", 764), Whole(three, c => One(c, true)), Label("YEAR 3", "ONE TITLE, NOTHING RETIRED YET", 764), Top(three, c => One(c, false)));
        Save("Idea 2 - on the big screen.png", Label("IDEA 2: ON THE BIG SCREEN, AT TIMEOUTS", "YEAR 30: ALL 15 RETIRED NUMBERS. LEVEL 5 ARENAS ONLY", 764), Whole(five, c => Two(c, true)), Label("THEN THE TITLES", "THE SCREEN GOES BACK TO THE SCORE WHEN PLAY STARTS", 764), Top(five, Titles));
        Save("Idea 3 - on the rail.png", Label("IDEA 3: ONE LINE ON THE RAIL, RIGHT OF THE BOARD", "YEAR 30: 25 TITLES", 764), Whole(three, c => Three(c, true)), Label("THEN THE NUMBERS, A FEW AT A TIME", "NOTHING HANGS, NOBODY IS HIDDEN, AND IT SHOWS WITH BOTH CAMERAS", 764), Top(three, c => Three(c, true, true)), Label("YEAR 3", "ONE TITLE", 764), Top(three, c => Three(c, false)));
    }
}
