using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 299, C2 of the match-day overhaul (Danny's note <c>danny-playtest-dec2-match-day</c>; design
/// <c>claude/match-day-overhaul-design.md</c> §C): 49 more schools get their own floor record, so every top-four seed of the
/// 2026 men's tournament and the best-known tournament regulars play on their own court. Data only: the painters are run
/// 297's.</summary>
[Collection(SharedUiState.Name)]
public class Run299CourtRecordC2Tests
{
    private readonly ITestOutputHelper _out;
    public Run299CourtRecordC2Tests(ITestOutputHelper output) => _out = output;

    /// <summary>The 2026 men's tournament's 1–4 seeds (Selection Sunday, Mar 15 2026).</summary>
    public static readonly string[] TopSeeds2026 =
    {
        "Duke", "Arizona", "Michigan", "Florida", "UConn", "Iowa State", "Houston", "Purdue",
        "Michigan State", "Virginia", "Illinois", "Gonzaga", "Kansas", "Alabama", "Nebraska", "Arkansas",
    };

    private static Team Program(string school)
    {
        var p = RealColleges.Programs.First(x => x.School == school);
        string abbr = RealColleges.Abbreviations().TryGetValue(school, out var a) ? a : school[..Math.Min(4, school.Length)].ToUpperInvariant();
        return new Team { Id = 7100 + school.Length, City = p.School, Name = p.Nickname, Abbreviation = abbr, Division = "D",
            PrimaryColor = p.Primary, SecondaryColor = p.Secondary, Money = new ClubFinance { FanBase = 50 } };
    }

    [Fact]
    public void Every_top_four_seed_and_the_best_known_regulars_have_their_own_floor()
    {
        Assert.True(CourtRecords.Records.Count >= 60, $"{CourtRecords.Records.Count} records");
        Assert.Equal(CourtRecords.Records.Count, CourtRecords.Records.Select(r => r.School).Distinct().Count());
        foreach (var s in TopSeeds2026) Assert.True(CourtRecords.HasRecord(s), s);
        // The 40 programs with the most tournament appearances in the last ten years (the regulars).
        var regulars = RealColleges.Programs.OrderByDescending(p => p.Recent).ThenByDescending(p => p.Appearances).Take(40).ToList();
        var missing = regulars.Where(p => !CourtRecords.HasRecord(p.School)).Select(p => p.School).ToList();
        _out.WriteLine($"records {CourtRecords.Records.Count}; top-40 regulars without one: {string.Join(", ", missing)}");
        Assert.True(missing.Count <= 4, string.Join(", ", missing));
        foreach (var c in CourtRecords.Records)
        {
            // A painted lane needs a line that stands off it, and the names must be the school's (upper case, no blanks).
            // Review (run 299): a lane line the eye can't find (Ohio State's grey on scarlet) fails: WCAG contrast of at least 2.
            if (c.LaneFill.Length > 0) Assert.True(Contrast(c.LaneFill, c.LaneLine) >= 2.0, $"{c.School}: lane line {c.LaneLine} on {c.LaneFill}");
            foreach (var name in new[] { c.LeftBaseline, c.RightBaseline, c.Arena, c.CourtName }) Assert.Equal(name, name.ToUpperInvariant());
            // White words on a light painted border wash out (Tennessee's orange): a painted border must be dark enough for them.
            if (c.Border.Length > 0) Assert.True(Contrast(c.Border, c.Lettering) >= 3.0, $"{c.School}: lettering {c.Lettering} on border {c.Border}");
            Assert.True(c.CentreText.Length is >= 1 and <= 5, $"{c.School}: centre '{c.CentreText}'");
            if (c.Centre == CentreMark.Letter) Assert.Equal(1, c.CentreText.Length);
        }
        // Records don't crowd out the generated looks: each conference still mixes its floors.
        foreach (var conf in RealColleges.Programs.GroupBy(p => p.Conference).Where(g => g.Count() >= 8))
            Assert.True(conf.GroupBy(p => CourtRecords.For(Program(p.School)).Wood).Max(g => g.Count()) <= conf.Count() * 0.6, conf.Key);
    }

    [AvaloniaFact]
    public void Every_record_paints_its_lanes_at_1280_and_130_percent()
    {
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
        int drawn = 0;
        foreach (var rec in CourtRecords.Records)
        {
            var team = Program(rec.School);
            var dress = ArenaDress.For(team, new CollegeGame { Date = new DateOnly(2026, 12, 5), HomeId = team.Id, AwayId = 1, Stage = "Conference" });
            Assert.Equal(rec, dress.Court);
            const double w = 1280, h = 800, scale = 1.3;
            var court = new MatchCourt { Dress = dress, Markings = CourtMarkings.College, Width = w / scale, Height = h / scale,
                HomeKit = Color.Parse(team.PrimaryColor), AwayKit = Colors.White };
            var window = new Window { Content = court, Width = w / scale, Height = h / scale };
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            using (var first = window.CaptureRenderedFrame()) { }
            court.InvalidateVisual();
            using var frame = window.CaptureRenderedFrame();
            Assert.Null(MatchCourt.LastRenderError);
            var (s, o) = MatchCourt.Fit(court.Bounds.Size, court.Reserve);
            var lanePx = Pixel(frame!, new Point(o.X + 12 * s, o.Y + 23 * s));
            if (rec.LaneFill.Length > 0)
                Assert.True(Near(lanePx, Color.Parse(rec.LaneFill), 70), $"{rec.School}: lane {lanePx} vs {rec.LaneFill}");
            if (dir != null && TopSeeds2026.Contains(rec.School))
            {
                Directory.CreateDirectory(dir);
                frame!.Save(Path.Combine(dir, $"run299-{rec.School.Replace(' ', '-').ToLowerInvariant()}-1280-130.png"));
            }
            window.Close();
            drawn++;
        }
        _out.WriteLine($"drawn {drawn}");
    }

    private static double Contrast(string a, string b)
    {
        static double L(string h)
        {
            double Ch(int i) { double x = Convert.ToInt32(h.Substring(i, 2), 16) / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * Ch(1) + 0.7152 * Ch(3) + 0.0722 * Ch(5);
        }
        double la = L(a), lb = L(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static bool Near(Color a, Color b, int tol) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) < tol * 3 / 2 + 30;

    private static Color Pixel(Avalonia.Media.Imaging.Bitmap bmp, Point at)
    {
        var buf = new byte[4];
        int x = Math.Clamp((int)at.X, 0, bmp.PixelSize.Width - 1), y = Math.Clamp((int)at.Y, 0, bmp.PixelSize.Height - 1);
        var mem = System.Runtime.InteropServices.Marshal.AllocHGlobal(4);
        try { bmp.CopyPixels(new PixelRect(x, y, 1, 1), mem, 4, 4); System.Runtime.InteropServices.Marshal.Copy(mem, buf, 0, 4); }
        finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(mem); }
        return Color.FromRgb(buf[0], buf[1], buf[2]);
    }
}
