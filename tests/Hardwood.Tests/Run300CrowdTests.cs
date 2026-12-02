using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 300, the match-day overhaul's slice D1 (`claude/match-day-overhaul-design.md` §D; Danny's
/// `danny-playtest-dec2-match-day`: "the fans in the stands are just green and white dots"): people in the stands. One fan
/// per seat (shoulders and a head turned to the floor), tiers that get smaller and darker towards the back, cross-aisles,
/// stairways and portals; the student section and the band behind one basket at a college home game; hands up on a make
/// and a bouncing student section, without rebuilding the cached layer. Presentation only.</summary>
[Collection(SharedUiState.Name)]
public class Run300CrowdTests
{
    private readonly ITestOutputHelper _out;
    public Run300CrowdTests(ITestOutputHelper output) => _out = output;

    private static Team Club(int id, string city, string name, string abbr, string primary, string secondary) =>
        new() { Id = id, City = city, Name = name, Abbreviation = abbr, Division = "D", PrimaryColor = primary, SecondaryColor = secondary, Money = new ClubFinance { FanBase = 50 } };

    private static readonly Team Duke = Club(9001, "Duke", "Blue Devils", "DUKE", "#00539B", "#FFFFFF");
    private static readonly Team Unc = Club(9002, "North Carolina", "Tar Heels", "UNC", "#7BAFD4", "#13294B");
    private static readonly Team Boston = Club(9101, "Boston", "Harbormen", "BOS", "#007A33", "#BA9653");
    private static readonly Team Denver = Club(9102, "Denver", "Peaks", "DEN", "#0E2240", "#FEC524");

    private static ArenaDress CampusHome => ArenaDress.For(Duke, new CollegeGame { Date = new DateOnly(2026, 12, 5), HomeId = 9001, AwayId = 9002, Stage = "Conference" });
    private static ArenaDress Madness => ArenaDress.For(Duke, new CollegeGame { Date = new DateOnly(2027, 3, 21), Stage = CollegeWorld.Madness, Event = CollegeWorld.Madness, Round = 2 }, Unc, null);
    private static ArenaDress Pro => ArenaDress.ForPro(Boston, Denver, "NABL");

    private static (List<CrowdLayout.Seat> Seats, Rect Floor) Layout(Size size, ArenaDress d)
    {
        var (s, o) = MatchCourt.Fit(size, new Thickness(44, 124, 44, 66));
        var floor = MatchCourt.Extent(s, o);
        return (CrowdLayout.Build(size, floor, s, d.Crowd, d.AwayCrowdColour != null, d.Court != null && !d.Neutral), floor);
    }

    [Fact]
    public void The_stands_hold_people_in_tiers_with_aisles_portals_students_and_a_band()
    {
        foreach (var size in new[] { new Size(1480, 920), new Size(1280, 800) })
        {
            var (seats, floor) = Layout(size, CampusHome);
            var fans = seats.Where(x => x.Kind is not (CrowdLayout.Kind.Empty or CrowdLayout.Kind.Portal)).ToList();
            int students = seats.Count(x => x.Kind == CrowdLayout.Kind.Student), band = seats.Count(x => x.Kind == CrowdLayout.Kind.Band);
            int portals = seats.Count(x => x.Kind == CrowdLayout.Kind.Portal);
            _out.WriteLine($"{size}: {seats.Count} seats, {fans.Count} fans, {students} students, {band} band, {portals} portal cells, " +
                $"depths {string.Join("/", Enumerable.Range(0, 3).Select(d => seats.Count(x => x.Depth == d)))}");
            Assert.True(fans.Count > 1500, "a full arena of people");
            Assert.InRange(students, 80, 2000);
            Assert.InRange(band, 10, 400);
            Assert.Contains(seats, x => x.Instrument == 1);
            Assert.Contains(seats, x => x.Instrument == 2);
            Assert.True(portals > 6, "portals into the concourse");
            // No one sits on the floor; everyone faces it; the back tiers are drawn smaller.
            Assert.DoesNotContain(seats, x => floor.Contains(x.At));
            Assert.All(fans, x => Assert.InRange(x.Facing.Length, 0.99, 1.01));
            Assert.All(Enumerable.Range(0, 3), d => Assert.Contains(fans, x => x.Depth == d));
            Assert.True(fans.Where(x => x.Depth == 2).Average(x => x.Size) < fans.Where(x => x.Depth == 0).Average(x => x.Size));
            // The students are behind the right basket, the band among them.
            Assert.All(seats.Where(x => x.Kind is CrowdLayout.Kind.Student or CrowdLayout.Kind.Band), x => Assert.True(x.At.X > floor.Right));
            // A fan's look doesn't depend on the house: the same seats, the same people.
            Assert.Equal(seats, Layout(size, CampusHome).Seats);
        }
    }

    [Fact]
    public void The_house_fills_from_the_floor_back_and_only_a_campus_home_game_has_students()
    {
        var thin = CampusHome with { Crowd = 0.4 };
        var (seats, _) = Layout(new Size(1480, 920), thin);
        double EmptyShare(Func<CrowdLayout.Seat, bool> where)
        {
            var xs = seats.Where(x => x.Kind is not (CrowdLayout.Kind.Portal or CrowdLayout.Kind.Student or CrowdLayout.Kind.Band)).Where(where).ToList();
            return xs.Count(x => x.Kind == CrowdLayout.Kind.Empty) / (double)xs.Count;
        }
        double front = EmptyShare(x => x.Depth == 0), rear = EmptyShare(x => x.Depth == 2);
        _out.WriteLine($"a thin house: empty courtside {front:P0}, empty at the back {rear:P0}");
        Assert.True(front < rear - 0.25, "the seats nearest the floor sell first");
        Assert.True(front < 0.25);
        // A sell-out has no empty seat anywhere.
        Assert.DoesNotContain(Layout(new Size(1480, 920), CampusHome with { Crowd = 1.0 }).Seats, x => x.Kind == CrowdLayout.Kind.Empty);
        int Empties(ArenaDress d) => Layout(new Size(1480, 920), d).Seats.Count(x => x.Kind == CrowdLayout.Kind.Empty);
        Assert.True(Empties(thin) > Empties(CampusHome with { Crowd = 1.0 }));

        var (madness, mFloor) = Layout(new Size(1480, 920), Madness);
        Assert.DoesNotContain(madness, x => x.Kind is CrowdLayout.Kind.Student or CrowdLayout.Kind.Band);
        Assert.Contains(madness, x => x.Kind == CrowdLayout.Kind.Away && x.At.X < mFloor.Left);
        Assert.DoesNotContain(madness, x => x.Kind == CrowdLayout.Kind.Away && x.At.X > mFloor.Left);
        var (pro, _) = Layout(new Size(1480, 920), Pro);
        Assert.DoesNotContain(pro, x => x.Kind is CrowdLayout.Kind.Student or CrowdLayout.Kind.Band or CrowdLayout.Kind.Away);
    }

    [AvaloniaFact]
    public void The_students_bounce_and_jump_on_a_home_make_without_rebuilding_the_layer()
    {
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
        var players = Enumerable.Range(0, 10).Select(i => new Spot(20 + i * 5, 25)).ToArray();
        var who = Enumerable.Range(0, 10).Select(i => new Player { Id = 100 + i, FirstName = "A", LastName = $"P{i}" }).ToArray();
        ChoreoFrame F(Burst? b, double age, bool homeO) => new(players, new double[10], new bool[10], new Spot(88.75, 25), 0, -1, 300, 2, 0, "", false, b, age, homeO, who);
        foreach (var (name, dress, w, h) in new[] { ("campus-1480", CampusHome, 1480, 920), ("campus-1280", CampusHome, 1280, 800), ("madness-1480", Madness, 1480, 920), ("pro-1480", Pro, 1480, 920) })
        {
            var court = new MatchCourt { Dress = dress, Markings = CourtMarkings.College, Width = w, Height = h, HomeKit = Color.Parse("#00539B"), AwayKit = Colors.White };
            var window = new Window { Content = court, Width = w, Height = h };
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            court.Frame = F(null, 0, true);
            using (var first = window.CaptureRenderedFrame())
            {
                Assert.Null(MatchCourt.LastRenderError);
                if (dir != null) { Directory.CreateDirectory(dir); first!.Save(Path.Combine(dir, $"run300-crowd-{name}.png")); }
            }
            _out.WriteLine($"{name}: {court.CrowdFans} fans, {court.StudentFans} students");
            Assert.True(court.CrowdFans > 1500);
            bool campus = name.StartsWith("campus");
            Assert.Equal(campus, court.StudentFans > 0);
            if (campus)
            {
                double quietDy = court.StudentOffset.Y;
                court.Frame = F(new Burst(0, new Spot(88.75, 25), true), 1 / 6.0, true);
                court.InvalidateVisual();
                using (var loud = window.CaptureRenderedFrame()) { if (dir != null) loud!.Save(Path.Combine(dir, $"run300-crowd-{name}-make.png")); }
                _out.WriteLine($"{name}: student offset quiet {quietDy:0.00}, on a home make {court.StudentOffset.Y:0.00}");
                Assert.True(court.StudentOffset.Y < quietDy - 1, "the students jump on a home make");
                // An away make: no jump beyond the sway.
                court.Frame = F(new Burst(0, new Spot(5.25, 25), true), 1 / 6.0, false);
                court.InvalidateVisual();
                using (var _ = window.CaptureRenderedFrame()) { }
                Assert.True(court.StudentOffset.Y > quietDy - 1.5);
            }
            court.FrameMs.Clear();
            for (int i = 0; i < 60; i++) { court.Frame = F(null, 0, i % 2 == 0); court.InvalidateVisual(); using var _ = window.CaptureRenderedFrame(); }
            var ms = court.FrameMs.OrderBy(x => x).ToList();
            _out.WriteLine($"{name}: court render p50 {ms[ms.Count / 2]:0.00} ms, p95 {ms[(int)(ms.Count * 0.95)]:0.00} ms; static builds {court.StaticBuilds}");
            Assert.Equal(1, court.StaticBuilds);
            Assert.True(ms[ms.Count / 2] < 12, "the crowd costs the frame almost nothing");
            window.Close();
        }
    }
}
