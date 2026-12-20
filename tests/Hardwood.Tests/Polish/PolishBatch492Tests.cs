using System.IO.Compression;
using Avalonia.Headless.XUnit;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>The polish batch of run 492 (hunts 89–91): one weaker season after a great one isn't a crisis (H567); only a
/// "delighted" season lifts confidence into the top of the band (H650); a college "pleased" names its reason first (H618);
/// held offers with no place left read as held, on the tile and the card (H667); "Keep my system?" says what Yes does (H648).</summary>
[Collection(SharedUiState.Name)]
public class PolishBatch492Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch492Tests(ITestOutputHelper o) => _out = o;
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();
    private static readonly DateOnly June = new(2028, 5, 8);

    private static (LeagueContext, League) Nba()
    {
        var league = new WorldGenerator(new Rng(77)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        foreach (var t in league.Teams) { t.Owner.Patience = 10; t.Owner.Ambition = 10; }
        return (LeagueContext.Nabl(league), league);
    }

    private static JobState Job(Team t, SeasonGoal goal, int target, double now, double start) => new()
    {
        Confidence = now, HiredSeason = 2024, SeasonStartSeason = 2027, SeasonStartConfidence = start,
        Current = new Expectations { Season = 2027, Goal = goal, TargetWins = target, TeamId = t.Id },
    };

    /// <summary>H567: the Spurs, champions at 60-22 (79), then a 52-30 conference final against a title goal: 25, "It won't happen twice".</summary>
    [Fact]
    public void A_weaker_season_after_a_great_one_isnt_a_crisis()
    {
        var (ctx, league) = Nba();
        var team = league.Teams[3];
        // The season's drift has already taken the board down to 22 by the review.
        var job = Job(team, SeasonGoal.Title, 62, 22, 79);
        job.ProtectedSeason = 2027; job.ProtectedReason = "credit";
        var (_, body, sacked) = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.ConferenceFinals, 52, 30, None, June, 2027);
        _out.WriteLine($"{job.Confidence:0}: {body}");
        Assert.False(sacked);
        Assert.True(job.Confidence >= 50, $"conference final: {job.Confidence}");
        Assert.DoesNotContain("It won't happen twice", body);
        Assert.Contains("bought you time: 52-30 is short of what was asked, but not a crisis", body);

        // Review: a season already above the floor at the review is still held there after the rise cap (began 28).
        var low = Job(team, SeasonGoal.Title, 62, 52, 28);
        low.ProtectedSeason = 2027; low.ProtectedReason = "credit";
        Board.SeasonReview(low, new Coach(), ctx, team, SeasonGoal.ConferenceFinals, 52, 30, None, June, 2027);
        Assert.True(low.Confidence >= 50, $"began 28: {low.Confidence}");

        // Phoenix: 55 wins, then 41-41 and out in the first round: "Under pressure" at worst, not 22.
        var flat = Job(team, SeasonGoal.SecondRound, 55, 18, 75);
        flat.ProtectedSeason = 2027; flat.ProtectedReason = "credit";
        var r2 = Board.SeasonReview(flat, new Coach(), ctx, team, SeasonGoal.Playoffs, 41, 41, None, June, 2027);
        _out.WriteLine($"{flat.Confidence:0}: {r2.body}");
        Assert.False(r2.sacked);
        Assert.InRange(flat.Confidence, 35, 49.99);

        // A losing season after the credit gets no such floor.
        var down = Job(team, SeasonGoal.SecondRound, 55, 18, 75);
        down.ProtectedSeason = 2027; down.ProtectedReason = "credit";
        Board.SeasonReview(down, new Coach(), ctx, team, SeasonGoal.Develop, 30, 52, None, June, 2027);
        Assert.True(down.Confidence < 35, $"losing: {down.Confidence}");
    }

    /// <summary>H650: Juventus Utena, 19-17 against 18, "satisfied", 69 → 92; Koshigaya "pleased", 67 → 99.</summary>
    [Fact]
    public void Only_a_delighted_season_reaches_the_top_of_the_band()
    {
        var (ctx, league) = Nba();
        var team = league.Teams[5];
        var job = Job(team, SeasonGoal.Playoffs, 44, 96, 69);
        var body = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Playoffs, 46, 36, None, June, 2027).body;
        _out.WriteLine($"{job.Confidence:0}: {body}");
        Assert.Contains("is satisfied", body);
        Assert.True(job.Confidence <= Board.SatisfiedCeiling, $"satisfied: {job.Confidence}");

        // Pleased: the goal met and 8 past the target.
        var pleased = Job(team, SeasonGoal.Playoffs, 44, 96, 67);
        var b2 = Board.SeasonReview(pleased, new Coach(), ctx, team, SeasonGoal.Playoffs, 52, 30, None, June, 2027).body;
        _out.WriteLine($"{pleased.Confidence:0}: {b2}");
        Assert.Contains("is pleased", b2);
        Assert.True(pleased.Confidence <= Board.SatisfiedCeiling, $"pleased: {pleased.Confidence}");

        // A season that began higher keeps where it began (a goal met never comes with a fall).
        var high = Job(team, SeasonGoal.Playoffs, 44, 96, 92);
        Board.SeasonReview(high, new Coach(), ctx, team, SeasonGoal.Playoffs, 46, 36, None, June, 2027);
        Assert.InRange(high.Confidence, 92 - 0.01, 92 + 0.01);

        // Delighted still reaches the top.
        var delighted = Job(team, SeasonGoal.Playoffs, 44, 96, 69);
        var b3 = Board.SeasonReview(delighted, new Coach(), ctx, team, SeasonGoal.ConferenceFinals, 56, 26, None, June, 2027).body;
        _out.WriteLine($"{delighted.Confidence:0}: {b3}");
        Assert.Contains("is delighted", b3);
        Assert.True(delighted.Confidence > Board.SatisfiedCeiling, $"delighted: {delighted.Confidence}");
    }

    /// <summary>H618: Wofford read "pleased: missed March Madness, and the regular season was 4 wins past the target".</summary>
    [Fact]
    public void A_college_pleased_names_its_reason_first()
    {
        var path = Fixture();
        var s = GameSession.Load(path);
        try
        {
            var me = s.HumanTeam;
            var ctx = s.ContextOf(me);
            var job = new JobState
            {
                Confidence = 60, HiredSeason = 2020, SeasonStartSeason = 2027, SeasonStartConfidence = 60,
                Current = new Expectations { Season = 2027, Goal = SeasonGoal.Develop, TargetWins = 14, TeamId = me.Id },
            };
            var body = Board.SeasonReview(job, new Coach(), ctx, me, SeasonGoal.Develop, 18, 12, None, June, 2027).body;
            _out.WriteLine(body);
            var verdict = body.Split('\n').Last();
            Assert.StartsWith($"{me.Owner.Name} is pleased: the regular season was", verdict);
            Assert.Contains("though the team missed March Madness", verdict);
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); }
    }

    /// <summary>H667: North Carolina, a full class: "Offers out 1 of 0 · 1 leaning elsewhere" beside a card reading "1st · leaning to you".</summary>
    [AvaloniaFact]
    public void Held_offers_read_as_held_once_the_class_is_full()
    {
        var path = Fixture();
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            var s = GameSession.Load(path);
            vm.AttachSession(s);
            Settle(window);
            var c = s.TrailWorld!; var me = s.HumanTeam;
            int year = c.RecruitingClass(s.Today);
            var free = c.ClassOf(year).Where(p => c.RecruitOf(p)!.CommittedTo == null).OrderBy(p => c.RecruitOf(p)!.Rank).ToList();
            var held = free[0];
            int open = c.OpenScholarships(me, year);
            foreach (var p in free.Skip(1).Take(open)) c.RecruitOf(p)!.CommittedTo = me.Id;
            Assert.Equal(0, c.OpenScholarships(me, year));
            var hr = c.RecruitOf(held)!; hr.CourtedBy = me.Id; hr.Offered = true;
            int outNow = c.OffersOut(me, year);

            var nav = vm.Nav.First(n => n.Name == "Recruiting");
            nav.Command!.Execute(null); Settle(window);
            var rp = Assert.IsType<RecruitingViewModel>(vm.CurrentPage);
            var tile = rp.Tiles.First(t => t.Key == "OFFERS OUT");
            _out.WriteLine($"{tile.Value} · {tile.Sub}");
            Assert.Equal(RecruitingViewModel.OffersHeld(outNow), tile.Value);
            Assert.DoesNotContain(" of ", tile.Value);
            Assert.DoesNotContain("leaning", tile.Sub);

            rp.Pick(held); Settle(window);
            _out.WriteLine(rp.CurPlace);
            Assert.EndsWith("no place left", rp.CurPlace);
            Assert.DoesNotContain("leaning to you", rp.CurPlace);
            var problems = LayoutCheck.Scan(window);
            Assert.True(problems.Count == 0, string.Join("\n", problems));
            window.Width = 1280; window.ApplyScale(1.3); Settle(window);
            problems = LayoutCheck.Scan(window);
            Assert.True(problems.Count == 0, "1280/130%:\n" + string.Join("\n", problems));
        });
    }

    /// <summary>H648: Step 5's "Keep my system?" read only "Off." with No picked.</summary>
    [Fact]
    public void Keep_my_system_says_what_yes_does()
    {
        Assert.StartsWith("Off.", TacticsViewModel.KeepSystemOff);
        Assert.Contains("Yes keeps your system", TacticsViewModel.KeepSystemOff);
    }

    private static string Fixture()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run492-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", CollegeSaveCompatibilityTests.LaunchFixtureName)), CompressionMode.Decompress))
        using (var dst = File.Create(path)) src.CopyTo(dst);
        return path;
    }

    private static void Run(Action<MainWindow> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            body(window);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 4; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
