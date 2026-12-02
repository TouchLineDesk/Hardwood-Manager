using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.Graphics;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 298 (Danny in chat, Dec 2: "the school logo files should be applied to the logos in the arenas. scaled to
/// fit"): the home side's logo from the player's own logo pack (Settings → Graphics; the same files the crests use) drawn
/// at centre court and on the home side's board panels, scaled to fit with their shape kept. No file: the floor is as
/// before. Presentation only; the tests use generated stand-in images in a temp folder.</summary>
[Collection(SharedUiState.Name)]
public class Run298CourtLogoTests
{
    private readonly ITestOutputHelper _out;
    public Run298CourtLogoTests(ITestOutputHelper output) => _out = output;

    private static Team Program(string school)
    {
        var p = RealColleges.Programs.First(x => x.School == school);
        string abbr = RealColleges.Abbreviations().TryGetValue(school, out var a) ? a : "EMU";
        return new Team { Id = 7100, City = p.School, Name = p.Nickname, Abbreviation = abbr, Division = "D",
            PrimaryColor = p.Primary, SecondaryColor = p.Secondary, Money = new ClubFinance { FanBase = 50 } };
    }

    /// <summary>A solid red stand-in logo of the given size, saved as PNG.</summary>
    private static void Logo(string path, int w, int h)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var bmp = new RenderTargetBitmap(new PixelSize(w, h));
        using (var dc = bmp.CreateDrawingContext()) dc.FillRectangle(Brushes.Red, new Rect(0, 0, w, h));
        bmp.Save(path);
    }

    private static string TempFolder() => Path.Combine(Path.GetTempPath(), "hw-logos-" + Guid.NewGuid().ToString("N"));

    [AvaloniaFact]
    public void The_logo_is_drawn_at_centre_court_and_on_the_boards_scaled_to_fit()
    {
        var saved = AppSettings.Current;
        string dir = TempFolder();
        Directory.CreateDirectory(dir);
        string? shots = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
        var emu = Program("Eastern Michigan");
        var game = new CollegeGame { Date = new DateOnly(2026, 12, 5), HomeId = emu.Id, AwayId = 1, Stage = "Conference" };
        try
        {
            AppSettings.Use(new AppSettings { LogoFolder = dir });
            LogoPackService.Reload();
            // No file: the floor is as before (the big green E, no logo).
            var (plain, _, _, _) = Draw(ArenaDress.For(emu, game), 1480, 900, null);
            Assert.False(plain);

            // A wide logo (4:1) fills the box's width: 17 ft wide, 4.25 ft tall, centred.
            Logo(Path.Combine(dir, emu.FullName + ".png"), 400, 100);
            LogoPackService.Reload();
            var (has, frame, s, o) = Draw(ArenaDress.For(emu, game), 1480, 900, shots == null ? null : Path.Combine(shots, "run298-emu-wide-logo.png"));
            Assert.True(has);
            Assert.True(Red(frame.At(o, s, 47, 25)), "centre court is the logo");
            Assert.True(Red(frame.At(o, s, 39.2, 25)), "it reaches the box's left edge");
            Assert.False(Red(frame.At(o, s, 47, 29)), "it keeps its shape: not stretched to the box's height");
            Assert.False(Red(frame.At(o, s, 37.5, 25)), "it stays inside the box");
            // The home school's board panel carries it too.
            int redOnBoards = 0;
            for (double x = -5; x < 99; x += 0.5) if (Red(frame.At(o, s, x, -3.6))) redOnBoards++;
            _out.WriteLine($"red samples on the top boards: {redOnBoards}");
            Assert.True(redOnBoards > 3);
            frame.Bmp.Dispose();

            // A tall logo (1:3) fills the box's height: 12 ft tall, 4 ft wide. A newer file replaces the old at once.
            Logo(Path.Combine(dir, emu.FullName + ".png"), 100, 300);
            File.SetLastWriteTimeUtc(Path.Combine(dir, emu.FullName + ".png"), DateTime.UtcNow.AddMinutes(1));
            LogoPackService.Reload();
            var (tall, f2, s2, o2) = Draw(ArenaDress.For(emu, game), 1280, 800, shots == null ? null : Path.Combine(shots, "run298-emu-tall-logo.png"));
            Assert.True(tall);
            Assert.True(Red(f2.At(o2, s2, 47, 20)));
            Assert.False(Red(f2.At(o2, s2, 44, 25)));
            f2.Bmp.Dispose();

            // A pro club's floor: the logo replaces the drawn crest at centre court.
            var boston = new Team { Id = 7200, City = "Boston", Name = "Harbormen", Abbreviation = "BOS", Division = "D", PrimaryColor = "#007A33", SecondaryColor = "#BA9653", Money = new ClubFinance { FanBase = 60 } };
            Logo(Path.Combine(dir, boston.FullName + ".png"), 200, 200);
            LogoPackService.Reload();
            var (proLogo, f4, s4, o4) = Draw(ArenaDress.ForPro(boston, emu, "NABL"), 1480, 900, shots == null ? null : Path.Combine(shots, "run298-pro-logo.png"));
            Assert.True(proLogo);
            Assert.True(Red(f4.At(o4, s4, 47, 25)));
            Assert.True(Red(f4.At(o4, s4, 47, 30)), "a square logo fills the box's 12 ft height");
            f4.Bmp.Dispose();

            // Event floors keep their own marks.
            var madness = ArenaDress.For(emu, new CollegeGame { Date = new DateOnly(2027, 3, 21), Stage = CollegeWorld.Madness, Event = CollegeWorld.Madness, Round = 2 }, emu, null);
            var (onEvent, f3, _, _) = Draw(madness, 1480, 900, null);
            Assert.False(onEvent);
            f3.Bmp.Dispose();
        }
        finally { AppSettings.Use(saved); LogoPackService.Reload(); try { Directory.Delete(dir, true); } catch { } }
    }

    private sealed record Shot(Bitmap Bmp)
    {
        public Color At(Point o, double s, double x, double y)
        {
            var buf = new byte[4];
            int px = Math.Clamp((int)(o.X + x * s), 0, Bmp.PixelSize.Width - 1), py = Math.Clamp((int)(o.Y + y * s), 0, Bmp.PixelSize.Height - 1);
            var mem = System.Runtime.InteropServices.Marshal.AllocHGlobal(4);
            try { Bmp.CopyPixels(new PixelRect(px, py, 1, 1), mem, 4, 4); System.Runtime.InteropServices.Marshal.Copy(mem, buf, 0, 4); }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(mem); }
            return Color.FromRgb(buf[0], buf[1], buf[2]);
        }
    }

    private static bool Red(Color c) => c.R > 200 && c.G < 60 && c.B < 60;

    private static (bool HasLogo, Shot Frame, double Scale, Point Origin) Draw(ArenaDress dress, int w, int h, string? save)
    {
        var court = new MatchCourt { Dress = dress, Markings = CourtMarkings.College, Width = w, Height = h, HomeKit = Colors.DarkGreen, AwayKit = Colors.White };
        var window = new Window { Content = court, Width = w, Height = h };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        using (var first = window.CaptureRenderedFrame()) { }
        court.InvalidateVisual();
        var frame = window.CaptureRenderedFrame()!;
        Assert.Null(MatchCourt.LastRenderError);
        if (save != null) { Directory.CreateDirectory(Path.GetDirectoryName(save)!); frame.Save(save); }
        var (s, o) = MatchCourt.Fit(court.Bounds.Size, court.Reserve);
        bool has = court.HasLogo;
        window.Close();
        return (has, new Shot(frame), s, o);
    }
}
