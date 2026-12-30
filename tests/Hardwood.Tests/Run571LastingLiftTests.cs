using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Audit;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 571, K91 part 2 (Danny: "a lasting prestige lift for repeated NCAA bids"): a second and a third March bid in four
/// years lift the level a program's prestige drifts back to; one lucky season doesn't; the 365 don't inflate.</summary>
[Collection(SharedUiState.Name)]
public class Run571LastingLiftTests
{
    private readonly ITestOutputHelper _out;
    public Run571LastingLiftTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static double Usual(CollegeWorld cw, int id) => cw.Baseline(cw.Program(id)!, CollegeWorld.Conferences.First(c => c.Key == cw.ConferenceOf[id]));

    private static GameSession Drake(string? path = null)
    {
        var probe = GameSession.NewGame(31, 1, null);
        return GameSession.NewGame(31, probe.World.College!.Programs.First(t => t.FullName.StartsWith("Drake", StringComparison.Ordinal)).Id, path);
    }

    [Fact]
    public void The_lift_grows_with_the_bids_and_is_gone_at_the_top()
    {
        double full = CollegeWorld.LiftPerBid;
        Assert.Equal(0, CollegeWorld.LiftOf(48, 0));             // one lucky season
        Assert.Equal(full / 2, CollegeWorld.LiftOf(48, 1), 9);
        Assert.Equal(full, CollegeWorld.LiftOf(48, 2), 9);
        Assert.Equal(full, CollegeWorld.LiftOf(48, 3), 9);       // four in four is worth no more than three
        Assert.Equal(full / 2, CollegeWorld.LiftOf((CollegeWorld.LiftFullTo + CollegeWorld.LiftGoneAt) / 2, 3), 9);
        Assert.Equal(0, CollegeWorld.LiftOf(CollegeWorld.LiftGoneAt, 3));
        Assert.Equal(0, CollegeWorld.LiftOf(95, 3));
    }

    /// <summary>The level a program returns to keeps a lift even where the ladder's next rung is out of reach, uses it up when it
    /// climbs, and loses a little in a year without a bid.</summary>
    [Fact]
    public void A_lift_lasts_across_a_gap_in_the_ladder()
    {
        var cw = new CollegeWorld();
        double[] ladder = { 80, 60, 48, 47, 30 };
        string conf = CollegeWorld.Conferences[0].Key;
        for (int i = 0; i < ladder.Length; i++)
        {
            cw.Programs.Add(new Team { Id = i + 1, City = $"T{i}", Name = "X", Abbreviation = "T", Division = "" });
            cw.ConferenceOf[i + 1] = conf; cw.Prestige[i + 1] = cw.Tradition[i + 1] = ladder[i];
        }
        void Summer(double lift, bool bid = true)
        {
            cw.Season.Seeds.Clear(); if (bid) cw.Season.Seeds[3] = 12;
            cw.Prestige[3] = Usual(cw, 3);
            cw.MoveTraditions(new Dictionary<int, double> { [3] = lift });
        }
        Summer(4); Assert.Equal(52, Usual(cw, 3), 6); Assert.Equal(48, cw.Tradition[3]);
        Summer(4); Assert.Equal(56, Usual(cw, 3), 6);
        Summer(0, bid: false); Assert.Equal(48 + 8 * CollegeWorld.RaisedKept, Usual(cw, 3), 6);
        Summer(4); Summer(4);                                    // past 60: the rung is his now, and 60's old holder slides
        Assert.Equal(60, cw.Tradition[3]); Assert.Equal(48, cw.Tradition[2]);
        Assert.InRange(Usual(cw, 3), 60, 48 + 8 * CollegeWorld.RaisedKept + 8 + 1e-6);
        Assert.False(cw.Raised.ContainsKey(2)); Assert.False(cw.Raised.ContainsKey(4)); // only a lift is ever kept
        Assert.Equal(ladder, cw.Tradition.Values.OrderByDescending(x => x));
    }

    /// <summary>Danny's check: about eight good years take Drake (No. 90) to about the top 40, and it stays up after them. Two worlds,
    /// so one lucky March doesn't decide it. Measured with `hardwood climb` at strengths 80 and 84 on seeds 31, 2026 and 77: No. 29
    /// to 42 after the eight (No. 46 to 59 under the old rule).</summary>
    [Fact]
    public void Eight_good_years_make_Drake_a_known_program_and_one_does_not()
    {
        var years = Enumerable.Range(0, 8).ToHashSet();
        var arcs = new[] { 31UL, 2026UL }.Select(seed => MadnessAudit.Climb(seed, "Drake", 80, years, 11)).ToList();
        foreach (var y in arcs.SelectMany(a => a)) _out.WriteLine(y.ToString());
        Assert.InRange(arcs.Average(a => a[8].Rank), 15, 45);
        Assert.True(arcs.Average(a => a[8].UsualLevel - a[0].UsualLevel) >= 8, "the level it returns to climbs too: it moved about 2 before");
        Assert.True(arcs.Average(a => a[^1].Prestige - a[8].Prestige) >= -5, "three ordinary years later it is still up there");

        // One very good season with a March bid in it, and no other: the level it returns to isn't lifted.
        // Run 588: an ordinary team can win its league the year after too, so the worlds where it did (2026's, now) are left out.
        var worlds = new[] { 2026UL, 31UL, 77UL, 5UL }.Select(seed => MadnessAudit.Climb(seed, "Drake", 84, new HashSet<int> { 0 }, 3)).ToList();
        foreach (var y in worlds.SelectMany(w => w)) _out.WriteLine(y.ToString());
        var single = worlds.Where(w => w[1].LastBid && w.Count(y => y.LastBid) == 1).ToList();
        Assert.NotEmpty(single);
        Assert.All(single, once =>
        {
            Assert.True(once[^1].UsualLevel < once[0].UsualLevel + 1, $"{once[0].UsualLevel:0.0} → {once[^1].UsualLevel:0.0}");
            Assert.True(once[^1].Rank > 60, $"No. {once[^1].Rank}");
        });
    }

    [Fact]
    public void Every_program_follows_the_rule_and_nothing_inflates()
    {
        var (t, _, cw) = MadnessAudit.RunWorld(77, 6);
        Assert.InRange(cw.Programs.Average(p => cw.Prestige[p.Id]), t.MeanPrestige[0] - 2, t.MeanPrestige[0] + 1);
        Assert.InRange(cw.Raised.Count, 1, 75); // fewer than one March field
        Assert.All(cw.Raised.Values, v => Assert.InRange(v, 0.01, 40));
        // The memory holds the last three seasons' fields, every one of them, and nothing older.
        int last = cw.Season.Year - 1;
        Assert.All(cw.Bids.Values, b => Assert.All(b, y => Assert.InRange(y, last - CollegeWorld.BidMemory + 1, last)));
        int field = cw.Bids.Values.Sum(b => b.Count(y => y == last));
        Assert.Equal(cw.Bids.Values.Sum(b => b.Count(y => y == last - 1)), field);
        Assert.True(field >= 64, $"{field}");
    }

    [Fact]
    public void The_bids_and_the_lift_survive_a_reload_and_an_older_save_has_none()
    {
        var dir = Path.Combine(Path.GetTempPath(), "hw-run571-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var s = Drake(path); var c = s.World.College!; int me = s.HumanTeam.Id;
            c.Bids[me] = new List<int> { 2024, 2025 }; c.Raised[me] = 3.25;
            s.SaveNow();
            var back = GameSession.Load(path).World.College!;
            Assert.Equal(new[] { 2024, 2025 }, back.Bids[me]); Assert.Equal(3.25, back.Raised[me]);
            Assert.Single(back.Bids); Assert.Single(back.Raised);
            Assert.Equal(Usual(c, me), Usual(back, me), 9);

            // The same save as v0.566.0 wrote it: neither field.
            SqliteConnection.ClearAllPools();
            using (var conn = new SqliteConnection($"Data Source={path}"))
            {
                conn.Open();
                using var read = conn.CreateCommand();
                read.CommandText = "SELECT value FROM world_meta WHERE key = 'college'";
                var node = JsonNode.Parse((string)read.ExecuteScalar()!)!;
                int stripped = 0;
                foreach (var p in node["Programs"]!.AsArray()) { if (p!.AsObject().Remove("Bids")) stripped++; p.AsObject().Remove("Raised"); }
                Assert.True(stripped > 0);
                using var write = conn.CreateCommand();
                write.CommandText = "UPDATE world_meta SET value = $v WHERE key = 'college'"; write.Parameters.AddWithValue("$v", node.ToJsonString());
                write.ExecuteNonQuery();
            }
            SqliteConnection.ClearAllPools();
            var old = GameSession.Load(path).World.College!;
            Assert.Empty(old.Bids); Assert.Empty(old.Raised);
            Assert.Equal(old.Tradition[me], Usual(old, me));
            Assert.Contains("a second within 4 years", old.LastingLiftLine(me));

            // A career that has had a summer: your own book knows your bids, wherever you coached.
            int other = c.Programs.First(p => p.Id != me).Id, now = c.Season.Year;
            c.Bids.Clear(); c.Raised.Clear(); c.Form[me] = new List<double> { 1, 2 };
            c.MyCareer.Seasons.Clear();
            foreach (var (y, id, seed) in new[] { (now - 5, me, 9), (now - 3, other, 12), (now - 2, me, 0), (now - 1, me, 11), (now, me, 10) }) // the last: reviewed, but the summer hasn't counted it
                c.MyCareer.Seasons.Add(new CoachSeason { Year = y, ProgramId = id, Seed = seed });
            s.SaveNow();
            old = GameSession.Load(path).World.College!;
            Assert.Equal(new[] { now - 1 }, old.Bids[me]); Assert.Equal(new[] { now - 3 }, old.Bids[other]);
            Assert.Contains("seasons: 1. Another this season", old.LastingLiftLine(me));
        }
        finally { SqliteConnection.ClearAllPools(); try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void The_words_match_the_rule_before_during_and_after_a_bid()
    {
        var s = Drake(); var c = s.World.College!; int me = s.HumanTeam.Id, year = c.Season.Year;
        Assert.Contains("One March Madness bid fades", c.LastingLiftLine(me));
        c.Bids[me] = new List<int> { year - 1 };
        Assert.Equal($"March Madness bids in the last 3 seasons: 1. Another this season, after a winning season, lifts the usual level the program drifts back to ({CollegeWorld.Signed(CollegeWorld.LiftOf(c.UsualLevel(me), 1))}).", c.LastingLiftLine(me));
        Assert.Equal(0, c.LastingLift(me)); // not in the field yet

        int g = 0;
        while (g++ < 200 && !c.Season.Selected) s.AdvanceDay();
        Assert.True(c.Season.Selected);
        // In the field for the third time in four years. The regular season decides whether the bid counts, so nothing in March can
        // take back what the page says (review): play it as 20 wins, then as 15 in 30.
        c.Season.Seeds[me] = 12; c.Bids[me] = new List<int> { year - 2, year - 1 };
        var games = c.Season.Games.Where(x => x.Played && (x.HomeId == me || x.AwayId == me) && CollegeWorld.IsRegularSeason(x)).ToList();
        void Win(int n)
        {
            for (int i = 0; i < games.Count; i++) (games[i].HomePts, games[i].AwayPts) = (games[i].HomeId == me) == (i < n) ? (80, 70) : (70, 80);
        }
        Win(games.Count / 2 + 1);
        Assert.Equal(CollegeWorld.LiftOf(c.UsualLevel(me), 2), c.LastingLift(me), 9);
        Assert.True(c.LastingLift(me) > 3);
        Assert.StartsWith("This season's March Madness bid follows others", c.LastingLiftLine(me));
        Assert.Contains("A 3rd March Madness bid in 4 years also lifts the usual level it drifts back to", c.PrestigeReviewLine(me));
        var (before, _, form, after) = c.PrestigeMove(me);
        Assert.Equal(CollegeWorld.PrestigeAfter(before, form, c.UsualLevel(me) + c.LastingLift(me)), after, 9);
        Win(games.Count / 2);
        Assert.Equal(0, c.LastingLift(me)); // a bid stolen after a losing season
        Assert.DoesNotContain("also lifts", c.PrestigeReviewLine(me));
        // The summer has counted it: the line speaks of next season, with this one among the bids.
        c.Bids[me] = new List<int> { year - 1, year };
        Assert.Contains("seasons: 2. Another next season", c.LastingLiftLine(me));
        // A blue blood gets no lift, so no line.
        c.Tradition[me] = 90; Assert.Equal("", c.LastingLiftLine(me));
    }

    [AvaloniaFact]
    public void The_program_and_board_pages_say_it()
    {
        var s = Drake(); var c = s.World.College!; int me = s.HumanTeam.Id;
        c.Form[me] = new List<double> { 1.2, 3.1, 2.8 }; c.Bids[me] = new List<int> { c.Season.Year - 2, c.Season.Year - 1 };
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? w = null;
        void Settle() { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
        try
        {
            var vm = new MainViewModel();
            w = new MainWindow { DataContext = vm, Width = 1480, Height = 1400 };
            w.Show(); vm.AttachSession(s);
            foreach (var (width, scale) in new[] { (1480.0, 1.0), (1280, 1), (1280, 1.3) })
            {
                w.ApplyScale(scale); w.Width = width; w.Height = 1400; Settle();
                foreach (var page in new[] { "Program", "Board" })
                {
                    vm.Navigate(page); Settle();
                    Assert.Contains(w.GetVisualDescendants().OfType<TextBlock>(), b => b.IsEffectivelyVisible && b.Text?.Contains("March Madness bids in the last 3 seasons: 2.", StringComparison.Ordinal) == true);
                    if (Dir is not { } dir) continue;
                    Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Dispose();
                    using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run571-{page}-{width:0}-{scale * 100:0}.png"));
                }
            }
        }
        finally
        {
            w?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
}
