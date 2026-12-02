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

/// <summary>Run 297, C1 of the match-day overhaul (Danny's note <c>danny-playtest-dec2-match-day</c>; design
/// <c>claude/match-day-overhaul-design.md</c> §C): each school's floor from its own record (wood, lane paint, border, centre
/// mark, wordmarks, arena and court names), a generated floor for a school without one, and the painters that draw them.
/// Presentation only.</summary>
[Collection(SharedUiState.Name)]
public class Run297CourtRecordTests
{
    private readonly ITestOutputHelper _out;
    public Run297CourtRecordTests(ITestOutputHelper output) => _out = output;

    private static Team Program(string school)
    {
        var p = RealColleges.Programs.First(x => x.School == school);
        return new Team { Id = 7000 + school.Length, City = p.School, Name = p.Nickname, Abbreviation = Abbr(p.School), Division = "D",
            PrimaryColor = p.Primary, SecondaryColor = p.Secondary, Money = new ClubFinance { FanBase = 50 } };
    }
    private static string Abbr(string school) => RealColleges.Abbreviations().TryGetValue(school, out var a) ? a : school[..Math.Min(4, school.Length)].ToUpperInvariant();

    [Fact]
    public void Every_record_is_a_real_program_with_valid_colours_and_EMU_reads_like_its_floor()
    {
        var schools = RealColleges.Programs.Select(p => p.School).ToHashSet();
        Assert.True(CourtRecords.Records.Count >= 12, $"{CourtRecords.Records.Count} records");
        foreach (var c in CourtRecords.Records)
        {
            Assert.Contains(c.School, schools);
            foreach (var hex in new[] { c.LaneFill, c.LaneLine, c.Border, c.CentreFill, c.CentreColour, c.Lettering, c.Stain }.Where(h => h.Length > 0))
                Assert.Matches("^#[0-9A-Fa-f]{6}$", hex);
            Assert.False(string.IsNullOrWhiteSpace(c.LeftBaseline));
            Assert.False(string.IsNullOrWhiteSpace(c.Arena));
            Assert.False(c.Generated);
        }
        var emu = CourtRecords.For(Program("Eastern Michigan"));
        Assert.Equal(("EASTERN", "EASTERN"), (emu.LeftBaseline, emu.RightBaseline));
        Assert.Equal("GEORGE GERVIN GAMEABOVE CENTER", emu.Arena);
        Assert.Equal("BEN BRAUN COURT", emu.CourtName);
        Assert.Equal(WoodTone.Light, emu.Wood);
        Assert.Equal("#046A38", emu.LaneFill);
        Assert.Equal("#046A38", emu.Border);
        Assert.Equal(CentreMark.Letter, emu.Centre);
        Assert.Equal(WoodTone.Dark, CourtRecords.For(Program("Oregon")).Wood);
        _out.WriteLine($"records: {CourtRecords.Records.Count} ({string.Join(", ", CourtRecords.Records.Select(r => r.School))})");
    }

    [Fact]
    public void A_school_without_a_record_gets_a_stable_floor_from_its_own_colours_and_neighbours_differ()
    {
        var all = RealColleges.Programs.Where(p => !CourtRecords.HasRecord(p.School)).Select(p => CourtRecords.For(Program(p.School))).ToList();
        Assert.All(all, c => Assert.True(c.Generated));
        // The same school gets the same floor every time (no random draw).
        Assert.Equal(CourtRecords.For(Program("Kent State")), CourtRecords.For(Program("Kent State")));
        // Three looks, each a real share of Division I.
        var byLook = all.GroupBy(c => c.Wood).ToDictionary(g => g.Key, g => g.Count());
        _out.WriteLine($"generated: {all.Count}; " + string.Join(", ", byLook.Select(kv => $"{kv.Key} {kv.Value}")));
        Assert.Equal(3, byLook.Count);
        Assert.All(byLook.Values, n => Assert.True(n > all.Count / 6));
        // Every generated floor paints in the school's own colours and names it on a baseline.
        foreach (var p in RealColleges.Programs.Where(p => !CourtRecords.HasRecord(p.School)))
        {
            var c = CourtRecords.For(Program(p.School));
            Assert.Contains(p.Primary, new[] { c.LaneFill, c.LaneLine, c.Border, c.CentreFill });
            Assert.Equal(p.School.ToUpperInvariant(), c.LeftBaseline);
        }
        // Within a conference, no more than half the programs share one look.
        foreach (var conf in RealColleges.Programs.GroupBy(p => p.Conference).Where(g => g.Count() >= 8))
            Assert.True(conf.GroupBy(p => CourtRecords.For(Program(p.School)).Wood).Max(g => g.Count()) <= conf.Count() * 0.6, conf.Key);
    }

    [Fact]
    public void A_campus_game_dresses_the_schools_floor_and_events_and_pros_keep_theirs()
    {
        var emu = Program("Eastern Michigan"); var kent = Program("Kent State");
        var home = ArenaDress.For(emu, new CollegeGame { Date = new DateOnly(2026, 12, 5), HomeId = emu.Id, AwayId = kent.Id, Stage = "Conference" });
        Assert.Equal(CourtRecords.For(emu), home.Court);
        Assert.Equal("EASTERN", home.LeftBaseline);
        Assert.Equal(home, ArenaDress.For(emu, new CollegeGame { Date = new DateOnly(2026, 12, 5), HomeId = emu.Id, AwayId = kent.Id, Stage = "Conference" }));
        var madness = ArenaDress.For(emu, new CollegeGame { Date = new DateOnly(2027, 3, 21), Stage = CollegeWorld.Madness, Event = CollegeWorld.Madness, Round = 2 }, kent, null);
        Assert.Null(madness.Court);
        Assert.Null(ArenaDress.ForPro(emu, kent, "NABL").Court);
    }

    [AvaloniaFact]
    public void The_painters_draw_each_look_at_every_size()
    {
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
        var schools = new[] { "Eastern Michigan", "Oregon", "Duke", "North Carolina", "Kentucky", "Michigan State" }.ToList();
        // One generated school of each look.
        foreach (var look in new[] { WoodTone.Natural, WoodTone.Light, WoodTone.TwoTone })
            schools.Add(RealColleges.Programs.First(p => !CourtRecords.HasRecord(p.School) && CourtRecords.For(Program(p.School)).Wood == look).School);
        var woodLum = new Dictionary<string, double>();
        foreach (string school in schools)
            foreach (var (w, h, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.0), (1280, 800, 1.3) })
            {
                var team = Program(school);
                var dress = ArenaDress.For(team, new CollegeGame { Date = new DateOnly(2026, 12, 5), HomeId = team.Id, AwayId = 1, Stage = "Conference" });
                var court = new MatchCourt { Dress = dress, Markings = CourtMarkings.College, Width = w / scale, Height = h / scale,
                    HomeKit = Color.Parse(team.PrimaryColor), AwayKit = Colors.White };
                var window = new Window { Content = court, Width = w / scale, Height = h / scale };
                window.Show();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                using (var first = window.CaptureRenderedFrame()) { }
                court.InvalidateVisual();
                using var frame = window.CaptureRenderedFrame();
                Assert.Null(MatchCourt.LastRenderError);
                Assert.True(court.StaticFromCache);
                var (s, o) = MatchCourt.Fit(court.Bounds.Size, court.Reserve);
                // The wing between the arc and the sideline is wood.
                var px = Pixel(frame!, new Point(o.X + 36 * s, o.Y + 4 * s));
                if (w == 1480) woodLum[school] = Lum(px);
                // A painted lane is the lane's colour; a bare-wood lane is wood.
                var lanePx = Pixel(frame!, new Point(o.X + 12 * s, o.Y + 23 * s));
                if (dress.Court!.LaneFill.Length > 0)
                    Assert.True(Near(lanePx, Color.Parse(dress.Court.LaneFill), 70), $"{school}: lane {lanePx} vs {dress.Court.LaneFill}");
                else Assert.True(lanePx.R > lanePx.B + 30, $"{school}: bare-wood lane, got {lanePx}");
                if (dir != null) { Directory.CreateDirectory(dir); frame!.Save(Path.Combine(dir, $"run297-{school.Replace(' ', '-').ToLowerInvariant()}-{w}{(scale > 1 ? "-130" : "")}.png")); }
                window.Close();
            }
        _out.WriteLine(string.Join(", ", woodLum.Select(kv => $"{kv.Key} {kv.Value:0}")));
        // Oregon's dark floor is clearly darker than Duke's natural maple, and EMU's light floor lighter than Oregon's.
        Assert.True(woodLum["Oregon"] < woodLum["Duke"] - 40, $"Oregon {woodLum["Oregon"]:0} vs Duke {woodLum["Duke"]:0}");
        Assert.True(woodLum["Eastern Michigan"] > woodLum["Oregon"] + 40);
    }

    private static bool Near(Color a, Color b, int tol) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) < tol * 3 / 2 + 30;
    private static double Lum(Color c) => 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;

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
