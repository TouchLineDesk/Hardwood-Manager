using Avalonia.Headless;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 526, broadcast package item (6), the awards ladders (notebook note <c>danny-broadcast-graphics-dec22</c>): the top five
/// for each award in the race's own order, a true line each, and the move since last Monday's edition; then the vote.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run526AwardsLadderTests
{
    private readonly ITestOutputHelper _out;
    public Run526AwardsLadderTests(ITestOutputHelper o) => _out = o;

    private static int IdOf(string abbreviation, ulong seed) => RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == abbreviation).Id;

    private static IEnumerable<string> Lines(AwardsLadders x) => x.Ladders.SelectMany(l => l.Rows.Select(r =>
        $"{l.Key} {r.Rank} {r.Name} {r.Team?.Abbreviation} {r.Record} | {r.Line} | {r.Case} | {r.Share:0.000} move {r.Move?.ToString() ?? "-"} new {r.New} mine {r.Mine}"));

    [Fact]
    public void The_moves_are_the_change_since_last_mondays_edition()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run526a-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(526, IdOf("DET", 526), path);
            Assert.Null(AwardsLadders.Build(s));
            Assert.Null(s.AwardsRaceBefore());
            int guard = 0;
            while (s.AwardsRaceNow() == null && guard++ < 120) s.AdvanceDay();
            var opening = AwardsLadders.Build(s)!;
            Assert.All(opening.Ladders.SelectMany(l => l.Rows), r => { Assert.Null(r.Move); Assert.False(r.New); });   // the first edition has no last week

            while (s.Today < new DateOnly(2026, 12, 14)) { s.AdvanceDay(); if (s.Today.DayOfWeek == DayOfWeek.Monday) NobodyBeatsALead(s, AwardsLadders.Build(s)!); }
            void ToMonday() { do s.AdvanceDay(); while (s.Today.DayOfWeek != DayOfWeek.Monday); }
            while (s.Today < new DateOnly(2027, 1, 11)) s.AdvanceDay();
            Assert.Equal(DayOfWeek.Monday, s.Today.DayOfWeek);
            var last = s.AwardsRaceNow()!;
            ToMonday();
            var before = s.AwardsRaceBefore()!;
            Assert.Equal(last.AsOf, before.AsOf);
            Assert.Equal(last.Awards.MvpVoting, before.Awards.MvpVoting);   // the same dice: exactly what the page showed
            var now = AwardsLadders.Build(s)!;
            Assert.Equal((s.Today.DayNumber - GameSession.MondayOf(s.Schedule.Min(g => g.Date)).DayNumber) / 7, now.Week);
            foreach (var r in now.Ladders[0].Rows)
            {
                int was = last.Awards.MvpVoting.FindIndex(v => v.PlayerId == r.PlayerId);
                Assert.Equal(was < 0, r.New);
                Assert.Equal(was < 0 ? null : was + 1 - r.Rank, r.Move);
            }
            Assert.Equal(new[] { AwardsLadders.Mvp, AwardsLadders.Rookie, AwardsLadders.Defense, AwardsLadders.Coach }, now.Ladders.Select(l => l.Key));
            foreach (var l in now.Ladders)
            {
                Assert.Equal(Enumerable.Range(1, l.Rows.Count), l.Rows.Select(r => r.Rank));
                Assert.All(l.Rows, r => { Assert.NotEqual("", r.Line); Assert.NotEqual("", r.Case); Assert.NotNull(r.Team); });
            }
            Assert.Equal(5, now.Ladders[0].Rows.Count);
            foreach (var x in Lines(now)) _out.WriteLine(x);

            // "Leads the league in scoring" is said of the man who does, by the Leaders page's rule, and of nobody else.
            var race = s.AwardsRaceNow()!;
            var games = race.Table!.All().ToDictionary(r => r.Team.Id, r => r.Games);
            int top = race.Stats.Values.Where(x => LeaderCards.Plays(x.Games, games[x.TeamId])).OrderByDescending(x => x.Ppg).First().PlayerId;
            Assert.All(now.Ladders[0].Rows, r => Assert.True(r.PlayerId == top || !r.Case.StartsWith("Leads the league in scoring")));
            NobodyBeatsALead(s, now);
            Assert.Equal(LeaderCards.GamesShare, AwardsLadders.GamesShare);
            // The coaches' case is the rule that decides the award: the roster's place against the record's.
            foreach (var (r, c) in now.Ladders[3].Rows.Zip(race.Coaches))
            {
                Assert.Equal(c.Team, r.Team);
                Assert.StartsWith($"{AwardsLadders_Best(c.Expected)} roster, {AwardsLadders_Best(c.Actual).ToLowerInvariant()} record", r.Case);
            }

            s.SaveNow();
            Assert.Equal(Lines(now), Lines(AwardsLadders.Build(GameSession.Load(path))!));
            // Review: a man traded and yet to play for his new club is the new club's; one released has no club's record for a case.
            var traded = GameSession.Load(path);
            var second = now.Ladders[0].Rows[1];
            var from = traded.FindTeam(second.Team!.Id)!; var to = traded.League.Teams.First(t => t != from && t.City == "Washington");
            var man = from.Roster.First(p => p.Id == second.PlayerId);
            from.Roster.Remove(man); to.Roster.Add(man);
            var rung = AwardsLadders.Build(traded)!.Ladders[0].Rows.Single(r => r.PlayerId == man.Id);
            Assert.Equal(to, rung.Team);
            Assert.Equal($"{traded.Standings[to].Wins}-{traded.Standings[to].Losses}", rung.Record);

            // The season done, before the vote: against the last Monday's edition.
            while (s.Schedule.Any(g => !s.Results.ContainsKey(g.Index)) && guard++ < 500) s.AdvanceDay();
            var done = AwardsLadders.Build(s)!;
            Assert.False(done.Final);
            Assert.Null(done.AsOf);
            Assert.Equal(GameSession.MondayOf(s.Schedule.Max(g => g.Date)), s.AwardsRaceBefore()!.AsOf);
        }
        finally { File.Delete(path); }
    }

    /// <summary>The headline face draws the names of the world's players itself ("JOKIĆ" no longer changes face at the Ć).</summary>
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_headline_face_has_the_letters_of_the_players_names()
    {
        Assert.NotEqual(Avalonia.Media.FontFamily.Default, Hardwood.Desktop.Graphics.BroadcastType.Headline);
        Assert.True(Avalonia.Media.FontManager.Current.TryGetGlyphTypeface(new Avalonia.Media.Typeface(Hardwood.Desktop.Graphics.BroadcastType.Headline), out var face));
        var names = RealWorldData.NewWorld(526).Item1.Teams.SelectMany(t => t.Roster).Select(p => p.Name.ToUpperInvariant()).ToList();
        Assert.Contains("NIKOLA JOKIĆ", names);
        Assert.Empty(names.SelectMany(n => n).Concat("ĞİŁŐȚĐŻĒĢŅŪ").Where(c => c != ' ' && !face!.TryGetGlyph(c, out _)).Distinct());
    }

    /// <summary>Review (High): nobody on the same board has a bigger number than the man said to lead in it, on any Monday.</summary>
    private static void NobodyBeatsALead(GameSession s, AwardsLadders x)
    {
        var stats = s.AwardsRaceNow()!.Stats;
        var of = new Dictionary<string, Func<PlayerSeasonStats, double>>
        {
            ["scoring"] = p => p.Ppg, ["rebounds"] = p => p.Rpg, ["assists"] = p => p.Apg, ["blocks"] = p => (double)p.Blocks / p.Games, ["steals"] = p => (double)p.Steals / p.Games,
        };
        foreach (var l in x.Ladders.Take(3))
            foreach (var r in l.Rows.Where(r => r.Case.StartsWith("Leads ")))
                foreach (var (stat, value) in of)
                    if (r.Case.Contains(stat))
                        Assert.All(l.Rows, y => Assert.True(value(stats[y.PlayerId!.Value]) <= value(stats[r.PlayerId!.Value]), $"{s.Today}: {r.Name} \"{r.Case}\" but {y.Name}"));
    }

    private static string AwardsLadders_Best(int n) => n == 1 ? "Best" : $"{AwardsEngine.Ordinal(n)}-best";

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_ladder_leads_the_awards_race_page_and_fits()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run526-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = AwardsLadderBoard.Motion;
        AwardsLadderBoard.Motion = false;
        var problems = new List<string>();
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var sink = new BugFinder.BindingSink();
        try
        {
            var s = GameSession.NewGame(2026, IdOf("OKC", 2026), path);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            Avalonia.Logging.Logger.Sink = sink;
            vm.AttachSession(s);
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            if (dir != null) Directory.CreateDirectory(dir);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            void Look(string name)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    Settle();
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {w} {scale} | {p}");
                    if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run526-{name}-{w}-{scale * 100:0}.png")); }
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
            }
            AwardsRaceViewModel Open()
            {
                vm.AfterTick(); vm.Navigate("Home"); vm.Navigate(MainViewModel.AwardsRacePage);
                Settle();
                return Assert.IsType<AwardsRaceViewModel>(vm.CurrentPage);
            }
            void Each(string when)
            {
                var page = Open();
                for (int i = 0; i < 4; i++)
                {
                    page.LadderTabs[i].Go.Execute(null);
                    Assert.Equal(AwardsRaceViewModel.LadderNames[i].Title, page.LadderTitle);
                    _out.WriteLine($"{when} {page.LadderKicker} {page.LadderTitle}: " + string.Join(" / ", page.LadderRows.Select(r => $"{r.Rank} {r.Name} ({r.Club}) {r.Line} [{r.Case}] {r.Move}")));
                    Look($"{when}-{i}");
                    if (dir == null) continue;
                    var solo = new Avalonia.Controls.Window { Width = 1280, Height = 720, Content = new AwardsLadderBoard { DataContext = page } };
                    solo.Show();
                    for (int k = 0; k < 6; k++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); solo.UpdateLayout(); }
                    using (var f = solo.CaptureRenderedFrame()) f?.Save(Path.Combine(dir, $"run526-board-{when}-{i}.png"));
                    solo.Close();
                }
                page.LadderTabs[0].Go.Execute(null);
            }

            Assert.False(Open().HasLadder);
            Look("closed");
            int guard = 0;
            while (s.Today < new DateOnly(2027, 2, 3)) s.AdvanceDay();
            Each("february");
            var ladder = Open();
            // The board and the full list under it are the same race.
            NobodyBeatsALead(s, AwardsLadders.Build(s)!);   // seed 2026: Mara's 10.6 rebounds in 26 games against Boozer's 8.0
            Assert.Equal(ladder.Races[0].Rows.Take(5).Select(r => r.Name.ToUpperInvariant()), ladder.LadderRows.Select(r => r.Name));
            // The entrance: owed until the page is on screen, once per edition, and again when a ladder is picked.
            vm.Navigate("Home");
            while (s.Today.DayOfWeek != DayOfWeek.Monday) s.AdvanceDay();
            vm.AfterTick(); ladder.Refresh();
            Assert.True(ladder.EntranceDue);
            AwardsLadderBoard.Motion = true;
            ladder = Open();
            Assert.False(ladder.EntranceDue);
            int stamp = ladder.Stamp;
            ladder.Refresh();
            Assert.Equal(stamp, ladder.Stamp);
            ladder.LadderTabs[2].Go.Execute(null);
            Assert.Equal(stamp + 1, ladder.Stamp);
            Settle();
            Assert.False(ladder.EntranceDue);
            AwardsLadderBoard.Motion = false;
            ladder.LadderTabs[0].Go.Execute(null);
            // A row opens the man.
            ladder.LadderRows[0].Open.Execute(null);
            Assert.True(vm.HasPlayerCard);
            vm.PlayerCard = null;

            while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
            Each("vote");
            var final = AwardsLadders.Build(s)!;
            Assert.True(final.Final);
            NobodyBeatsALead(s, final);
            var a = s.League.History.Last().Awards!;
            Assert.Equal(new[] { a.Mvp, a.Roy, a.Dpoy }, final.Ladders.Take(3).Select(l => l.Rows.FirstOrDefault()?.PlayerId));
            Assert.Equal(a.CoachOfYearTeamId, Assert.Single(final.Ladders[3].Rows).Team!.Id);
            Assert.Equal("WINNER", Open().LadderRows[0].Move);
        }
        finally
        {
            UiScale.Set(1.0);
            AwardsLadderBoard.Motion = oldMotion;
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            File.Delete(path);
        }
        foreach (var p in problems) _out.WriteLine(p);
        Assert.Empty(problems);
        Assert.Empty(sink.Errors);
    }
}
