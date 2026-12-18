using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Hardwood.Core.College;
using Hardwood.Core.Jobs;
using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 361 (`danny-profile-mockup-dec5`, `danny-history-awards-mockup-dec5`): your profile, History and Awards as drawn.</summary>
[Collection(SharedUiState.Name)]
public class Run361ProfileHistoryAwardsTests
{
    private readonly ITestOutputHelper _out;
    public Run361ProfileHistoryAwardsTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void An_older_coach_loads_and_the_new_records_survive_a_save()
    {
        var old = SaveFile.FromJson<Coach>("{\"FirstName\":\"Sam\",\"Reputation\":44,\"SeasonTalks\":2}")!;
        Assert.Empty(old.SeasonLog); Assert.Empty(old.Gains); Assert.False(old.SeasonLogFromStart); Assert.Equal(0, old.SeasonStartYear);
        old.SeasonLog.Add(new CoachLogSeason(2026, 5, "Boston Celtics", false, "NBA", 50, 32, 2, "East", SeasonGoal.Finals, "reached the Finals", 51.5));
        old.Gains.Add(new CoachGain(CoachAttr.Tactics, 2027));
        var back = SaveFile.FromJson<Coach>(SaveFile.ToJson(old))!;
        Assert.Equal(old.SeasonLog, back.SeasonLog); Assert.Equal(old.Gains, back.Gains);
        var book = JsonSerializer.Deserialize<ProgramLegacy>("{\"TeamId\":7}")!;
        Assert.Empty(book.Highs);
    }

    [Fact]
    public void The_growth_shown_is_the_growth_the_season_end_gives()
    {
        var s = GameSession.NewGame(361, 5, null);
        s.Coach.SeasonAnswers = 12; s.Coach.SeasonTalks = 9; s.Delegated.Training = false;
        foreach (var a in Enum.GetValues<CoachAttr>()) s.Coach.Attributes[a] = 10;
        s.Coach.Attributes[CoachAttr.Motivation] = Coach.MaxAttr; // full: the next one down takes its place
        var lines = s.GrowthSoFar();
        Assert.False(lines.Single(g => g.Attr == CoachAttr.Motivation).Picked);
        Assert.False(lines.Single(g => g.Attr == CoachAttr.Tactics).Met); // no games yet
        var picked = lines.Where(g => g.Picked).Select(g => g.Attr).OrderBy(a => a).ToList();
        s.CoachGrowth();
        Assert.Equal(picked, Enum.GetValues<CoachAttr>().Where(a => a != CoachAttr.Motivation && s.Coach[a] == 11));
        Assert.Equal(picked, s.Coach.Gains.Select(g => g.Attr).OrderBy(a => a));
        Assert.Equal(Coach.MaxAttr, s.Coach[CoachAttr.Motivation]);
    }

    /// <summary>Review: a club's season is written down as yours only when your own games can be told from your predecessor's, and an
    /// older save says which seasons its record covers.</summary>
    [AvaloniaFact]
    public void An_older_career_never_passes_a_part_off_as_the_whole()
    {
        var s = GameSession.NewGame(361, 5, null);
        s.Coach.SeasonLogFromStart = false;
        s.Job.HiredSeason = s.League.Season - 3;
        var vm = new MainViewModel(); vm.AttachSession(s);
        var p = (ProfileViewModel)vm.Page("Profile"); p.Refresh();
        Assert.Equal("4", p.Facts[0].Value);
        Assert.Equal("RECORD, LISTED SEASONS", p.Facts[1].Key);
        Assert.Contains("in 1 listed season", p.JobRows[0].Sub);
        Assert.NotEqual("", p.CareerNote);
        // A playoff run past the first round is still the first playoffs; second place in a table league isn't a final.
        s.Coach.SeasonLogFromStart = true;
        CoachLogSeason Log(int year, SeasonGoal g, bool playoffs) => new(year, 5, "Club", false, "L", 40, 42, 3, "T", g, "reached the conference finals", 30, playoffs);
        s.Coach.SeasonLog.Add(Log(2023, SeasonGoal.Finals, false)); s.Coach.SeasonLog.Add(Log(2024, SeasonGoal.ConferenceFinals, true));
        p.Refresh();
        Assert.Contains(p.MilestoneRows, m => m.When == "2024-25" && m.Text.StartsWith("First playoffs"));
        Assert.DoesNotContain(p.MilestoneRows, m => m.Text.StartsWith("First final"));
        // A college tab doesn't follow you to the pros.
        var h = (HistoryViewModel)vm.Page("History"); h.Tab = 4; h.Refresh();
        Assert.Equal(0, h.Tab);
    }

    [AvaloniaTheory]
    [InlineData("College basketball", "Duke")]
    [InlineData("College basketball", "Wofford")]
    [InlineData(null, "Boston")]
    [InlineData("ACB", "")]
    public void The_pages_tell_the_truth_and_fit(string? league, string city)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run361-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        string who = city.Length > 0 ? city : league!;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "361";
            if (league != null) start.PlayLeague = start.PlayLeagues.First(l => l.Contains(league));
            start.SelectedTeam = city.Length > 0 ? start.Teams.First(t => t.Team.City == city) : start.Teams[0];
            start.NewGame();
            var s = vm.Session!;
            double began = s.Coach.Reputation;
            Assert.Equal(s.League.Season, s.Coach.SeasonStartYear);
            All("first-day");
            while (s.Today < new DateOnly(s.League.Season + 1, 1, 20)) s.AdvanceDay();
            All("january");
            var profile = (ProfileViewModel)vm.Page("Profile");
            var mine = s.MyRecord;
            Assert.Equal($"{mine.Wins}-{mine.Losses}", profile.CareerRows[0].Record);
            Assert.Contains(profile.RivalRows, r => r.Wins + r.Losses > 0);
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
            int year = s.League.Season;
            All("summer");
            profile = (ProfileViewModel)vm.Page("Profile");
            var log = Assert.Single(s.Coach.SeasonLog);
            Assert.Equal((year, mine.Team.Id), (log.Season, log.TeamId));
            Assert.Equal(s.Coach.Reputation, log.Reputation, 6);
            _out.WriteLine($"{who}: {log}; began {began:0.0}");
            var row = Assert.Single(profile.CareerRows);
            Assert.Equal($"{log.Wins}-{log.Losses}", row.Record);
            var history = (HistoryViewModel)vm.Page("History");
            Assert.True(history.ChampionLines[0].Career);
            Assert.Equal(history.ChampionLines[0].Champion.Length > 0, history.HasLatest);
            if (s.World.College is { } cw && s.InCollege)
            {
                // One honest total: the bars count the career's title once, on top of the real ones.
                Assert.Equal(cw.History.Count, history.TitleBars.Sum(b => b.Career));
                Assert.Equal((cw.Season.Year + 1).ToString(), history.ChampionLines[0].Year);
                Assert.Equal(cw.History.Count + Hardwood.Core.RealWorld.RealCollegeHistory.Tournaments.Count, history.ChampionLines.Count);
            }
            else if (s.InNabl) Assert.Equal(s.League.History.Count + Hardwood.Core.RealWorld.RealWorldData.Seasons.Count(x => x.Season < year), history.ChampionLines.Count);
            // H514 (run 388): a league abroad keeps champions only from the world's first season, and says so.
            if (!s.InNabl && !s.InCollege)
            {
                Assert.False(history.ChampionsTitle.StartsWith("EVERY"), history.ChampionsTitle);
                Assert.StartsWith("Champions since ", history.ChampionsNote);
            }

            void All(string when)
            {
                vm.AfterTick();
                vm.Navigate("Home"); vm.Navigate("Profile");
                var p = (ProfileViewModel)vm.CurrentPage!;
                for (int v = 0; v < 3; v++) { p.View = v; Shot($"{when}-profile{v}"); }
                p.View = 0;
                _out.WriteLine($"{who} {when}: rep {p.RepNumber} {p.RepWord} | {p.RepNext} | {string.Join(" | ", p.Facts.Select(f => $"{f.Key} {f.Value}"))} | {p.GrowthNote}");
                foreach (var r in p.CareerRows) _out.WriteLine($"   {r.Season} {r.TeamName} {r.Record} {r.Place} {r.Result} {r.Rep}");
                foreach (var r in p.JobRows) _out.WriteLine($"   job {r.Title} / {r.Sub}");
                vm.Navigate("History");
                var h = (HistoryViewModel)vm.CurrentPage!;
                foreach (int t in new[] { 0, 1, 6, 5, h.IsCollege ? 4 : 3 })
                {
                    h.Tab = t;
                    if (t != 1) { Shot($"{when}-history{t}"); continue; }
                    for (int k = 0; k < h.RecordScopes.Count; k++) { h.RecordScopes[k].Go.Execute(null); Shot($"{when}-records{k}"); foreach (var r in h.RecordTiles) _out.WriteLine($"   {r.Cat} {r.Value} {r.Who} {r.Context} | yours {r.Best}"); }
                }
                _out.WriteLine($"   {h.LatestKicker} / {h.LatestLine} / {h.LatestStarName} / {h.LatestExtra} | {h.PathTitle}: {h.PathNote}");
                foreach (var c in h.ChampionLines.Take(3)) _out.WriteLine($"   {c.Year} {c.Champion} {c.RunnerUp} {c.Third} [{c.You}]");
                h.Tab = 0;
                vm.Navigate("Awards");
                var a = (AwardsViewModel)vm.CurrentPage!;
                Shot($"{when}-awards"); a.HallShown = true; Shot($"{when}-hall"); a.HallShown = false;
                _out.WriteLine($"   awards: {string.Join(" | ", a.Winners.Select(w => $"{w.Award}: {w.Name}"))}; {string.Join(" | ", a.ConfFacts.Select(f => f.Label + " " + f.Value))}; {string.Join(" | ", a.Routes.Select(r => r.Label + " " + r.Verdict))}");
            }

            void Shot(string name)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{who} {name} {w} | {p}");
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                    {
                        Directory.CreateDirectory(shots);
                        using var frame = window.CaptureRenderedFrame();
                        frame?.Save(Path.Combine(shots, $"run361-{who}-{name}-{w}.png"));
                    }
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900;
            }
        }
        finally
        {
            UiScale.Set(1.0);
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
        foreach (var p in problems) _out.WriteLine("PROBLEM " + p);
        Assert.Empty(problems);
    }
}
