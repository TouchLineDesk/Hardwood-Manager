using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Jobs;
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
/// Run 527, broadcast package item (6), the hot seat and board confidence (notebook note <c>danny-broadcast-graphics-dec22</c>):
/// the gauge is the board's own confidence, and a rival's heat is the rule that fires him.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run527HotSeatTests
{
    private readonly ITestOutputHelper _out;
    public Run527HotSeatTests(ITestOutputHelper o) => _out = o;

    private static int IdOf(string abbreviation, ulong seed) => RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == abbreviation).Id;

    private static BoardOutlook? OutlookOf(GameSession s) => Board.Outlook(s.Job, s.ContextOf(s.HumanTeam), s.HumanTeam, s.MyBoardRecord.Wins, s.MyBoardRecord.Losses, s.MyStats, s.Today, s.MyLastInDivision);

    private static string Line(HotSeat.Seat x) => $"{x.Team.Abbreviation} {x.Coach} {x.Wins}-{x.Losses} target {x.Target} ahead {x.Heading:0.0} chance {x.Chance:0.000} heat {x.Heat} | {x.Why}";

    [Fact]
    public void The_wins_ahead_settle_on_the_record()
    {
        Assert.Equal(41, HotSeat.WinsAhead(41, 41, 82, 50));
        Assert.Equal(50, HotSeat.WinsAhead(0, 0, 82, 50), 6);
        Assert.InRange(HotSeat.WinsAhead(2, 8, 82, 45), 28, 34);   // not the 16 a bare pace says
        Assert.True(HotSeat.WinsAhead(10, 40, 82, 45) < HotSeat.WinsAhead(2, 8, 82, 45));
        Assert.Equal(1, HotSeat.HeatOf(0.04));   // on target: the rule's base chance
        Assert.Equal(5, HotSeat.HeatOf(0.7));
        // The rule in numbers, as it stood before it was moved: 4% on target, 0.5% for a winner, 2.5% a win short (an average owner), 70% at most.
        var league = RealWorldData.NewWorld(527).Item1; var ctx = LeagueContext.Nabl(league); var t = league.Teams[0];
        t.Owner.Patience = 12;   // 1.3 - 12/40 = 1
        Assert.Equal(0.04, Board.SeasonSackChance(ctx, t, 41, 41), 6);
        Assert.Equal(0.005, Board.SeasonSackChance(ctx, t, 41, 55), 6);
        Assert.Equal(0.29, Board.SeasonSackChance(ctx, t, 41, 31), 6);
        Assert.Equal(0.7, Board.SeasonSackChance(ctx, t, 60, 15), 6);
    }

    [Fact]
    public void A_rivals_heat_is_the_rule_that_fires_him()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run527a-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(527, IdOf("DET", 527), path);
            var first = s.HotSeat(OutlookOf(s))!;
            Assert.Equal(HotSeat.Stage.Early, first.State);
            Assert.Empty(first.Seats);
            Assert.Null(first.Next);
            while (s.Today < new DateOnly(2027, 1, 12)) s.AdvanceDay();
            var now = s.HotSeat(OutlookOf(s))!;
            foreach (var x in now.Seats) _out.WriteLine(Line(x));
            Assert.Equal(HotSeat.Stage.Live, now.State);
            Assert.Equal(HotSeat.Hottest + 1, now.Seats.Count);
            Assert.DoesNotContain(now.Seats, x => x.Team == s.HumanTeam);
            var all = s.Seats();
            Assert.Equal(s.League.Teams.Count - 1, all.Count);
            Assert.Equal(all.Max(x => x.Chance), now.Seats[0].Chance);
            Assert.True(now.Seats[^1].Heat <= all.Min(x => x.Heat));
            // The runs: counted again from the results.
            foreach (var x in all)
            {
                int run = 0;
                foreach (var g in s.Schedule.Where(g => (g.Home == x.Team || g.Away == x.Team) && s.Results.ContainsKey(g.Index)).OrderByDescending(g => g.Date))
                {
                    bool won = s.Results[g.Index].Winner.Team == x.Team;
                    if (run != 0 && won != run > 0) break;
                    run += won ? 1 : -1;
                }
                Assert.Equal(run, x.Streak);
            }
            // The next game: exactly what the board would weigh with one more win, or one more loss.
            Assert.NotNull(now.Next);
            Assert.True(now.Next!.IfWin >= now.Next.IfLose);
            Assert.Equal(Board.Outlook(s.Job, s.ContextOf(s.HumanTeam), s.HumanTeam, s.MyBoardRecord.Wins + 1, s.MyBoardRecord.Losses, s.MyStats, s.Today)!.Level, now.Next.IfWin);
            // Reading it changes nothing.
            double conf = s.Job.Confidence; int weeks = s.Job.History.Count;
            s.HotSeat(OutlookOf(s));
            Assert.Equal((conf, weeks), (s.Job.Confidence, s.Job.History.Count));
            s.SaveNow();
            var again = GameSession.Load(path);
            Assert.Equal(now.Seats.Select(Line), again.HotSeat(OutlookOf(again))!.Seats.Select(Line));

            // The games played, the chance is the rule's on the final wins.
            int guard = 0;
            while (s.Schedule.Any(g => !s.Results.ContainsKey(g.Index)) && guard++ < 300) s.AdvanceDay();
            var ctx = LeagueContext.Nabl(s.League);
            var final = s.Seats();
            Assert.All(final, x =>
            {
                Assert.True(x.Final);
                Assert.Equal(Board.SeasonSackChance(ctx, x.Team, Board.SetExpectations(ctx, x.Team, s.League.Season).TargetWins, s.Standings[x.Team].Wins), x.Chance);
            });
            _out.WriteLine("heats at the end: " + string.Join(", ", final.GroupBy(x => x.Heat).OrderBy(g => g.Key).Select(g => $"{HotSeat.HeatNames[g.Key]} {g.Count()}")) + $"; expected changes {final.Sum(x => x.Chance):0.0}");
            // Run 565: about three of thirty-one go, so now and then none does (this seed). Impatient owners make sure there is someone to look at below.
            foreach (var t in s.League.Teams.Where(t => t != s.HumanTeam)) t.Owner.Patience = 1;
            // Review: no "since last week" once the weekly checks have stopped.
            while (s.Today.DayNumber - s.Job.History[^1].Date.DayNumber <= 7) s.AdvanceDay();
            Assert.NotEqual(SessionPhase.Offseason, s.Phase);
            if (!s.ReviewedThisSeason) Assert.Null(s.HotSeat(null)!.Before);
            var coaches = s.League.Teams.ToDictionary(t => t.Id, t => t.CoachName);
            while (s.Phase != SessionPhase.Offseason && guard++ < 500) s.AdvanceDay();
            var after = s.HotSeat(null)!;
            Assert.Equal(HotSeat.Stage.Settled, after.State);
            Assert.Empty(after.Seats);
            foreach (var f in after.NewFaces.Where(f => f.Coach.Length > 0)) { _out.WriteLine($"new: {f.Team.Abbreviation} {f.Coach} {f.Line}"); Assert.NotEqual(coaches[f.Team.Id], f.Coach); }
            var changed = s.League.Teams.Where(t => t != s.HumanTeam && t.CoachName != coaches[t.Id]).ToList();
            Assert.Equal(changed.Count, after.NewFaces.Count + after.MoreFaces);
            // Review: a job still open is listed as one, not left out.
            Assert.NotEmpty(after.NewFaces);
            var open = after.NewFaces[0].Team; string was = open.CoachName; open.CoachName = "Interim coach";
            Assert.Contains(s.HotSeat(null)!.NewFaces, f => f.Team == open && f.Coach == "");
            open.CoachName = was;
            _out.WriteLine("changed: " + string.Join(", ", s.League.Teams.Where(t => t.CoachName != coaches[t.Id]).Select(t => t.Abbreviation)));
            s.Fire();
            Assert.Null(s.HotSeat(null));
        }
        finally { File.Delete(path); }
    }

    [Avalonia.Headless.XUnit.AvaloniaTheory]
    [InlineData("BOS")]
    [InlineData("abroad")]
    [InlineData("college")]
    public void The_hot_seat_is_on_the_board_page_and_fits(string who)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run527-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = HotSeatBoard.Motion;
        HotSeatBoard.Motion = false;
        var problems = new List<string>();
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var sink = new BugFinder.BindingSink();
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            Avalonia.Logging.Logger.Sink = sink;
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            if (who == "abroad") start.PlayLeague = start.PlayLeagues.First(x => x.Contains("ACB") || x.Contains("Spain"));
            if (who == "college") start.PlayLeague = start.PlayLeagues.First(x => x.StartsWith("College"));
            start.SelectedTeam = who == "BOS" ? start.Teams.First(t => t.Team.Abbreviation == "BOS") : start.Teams[who == "college" ? 5 : 0];
            start.NewGame();
            var s = vm.Session!;
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            if (dir != null) Directory.CreateDirectory(dir);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            HotSeatBoard View() => window!.GetVisualDescendants().OfType<HotSeatBoard>().Last();
            BoardViewModel Open()
            {
                vm.AfterTick(); vm.Navigate("Home"); vm.Navigate("Board");
                Settle();
                return Assert.IsType<BoardViewModel>(vm.CurrentPage);
            }
            BoardViewModel Look(string when)
            {
                var b = Open();
                Assert.True(b.HasHotSeat);
                Assert.Equal($"{s.Job.Confidence:0}", b.HsNumber);
                Assert.Equal(BoardViewModel.NeedleAt(s.Job.Confidence), View().NeedleAngle);
                _out.WriteLine($"{who} {when} {s.Today}: {b.HsYours} {b.HsNumber} {b.HsMood} {b.HsMove} | {b.HsLine} | {b.HsTickText} | {string.Join(" / ", b.HsNext.Select(x => x.Label))}");
                _out.WriteLine($"   {b.HsAround} {b.HsAroundNote} " + string.Join("\n      ", b.HsRows.Select(r => $"{r.Name} ({r.Club}) [{r.Heat}] {r.Why} || {r.Tip}")));
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    Settle();
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{who} {when} {w} {scale} | {p}");
                    if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run527-{who}-{when}-{w}-{scale * 100:0}.png")); }
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
                if (dir != null)
                    foreach (var (w, h) in new[] { (1280, 720), (800, 1280) })
                    {
                        var solo = new Avalonia.Controls.Window { Width = w, Height = h, Content = new HotSeatBoard { DataContext = b } };
                        solo.Show();
                        for (int k = 0; k < 6; k++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); solo.UpdateLayout(); }
                        foreach (var p in LayoutCheck.Scan(solo)) problems.Add($"{who} {when} board {w} | {p}");
                        using (var f = solo.CaptureRenderedFrame()) f?.Save(Path.Combine(dir, $"run527-board-{who}-{when}-{w}.png"));
                        solo.Close();
                    }
                return b;
            }

            var b = Look("first-day");
            Assert.All(b.HsRows, r => Assert.False(r.HasHeat));
            Assert.Empty(b.HsNext);
            while (s.Today < new DateOnly(2027, 1, 20)) s.AdvanceDay();
            b = Look("january");
            Assert.Equal(HotSeat.Hottest + 1, b.HsRows.Count);
            Assert.All(b.HsRows, r => Assert.Equal(5, r.Bars.Count));

            // The previews move the needle and come back.
            if (b.HsNext.Count > 1)
            {
                var next = s.HotSeat(OutlookOf(s))!.Next!;
                b.HsNext[1].Go.Execute(null); Settle();
                Assert.Equal($"{next.IfLose:0}", b.HsNumber);
                Assert.Equal(BoardViewModel.NeedleAt(next.IfLose), View().NeedleAngle);
                if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run527-{who}-peek.png")); }
                b.HsNext[1].Go.Execute(null); Settle();
                Assert.Equal($"{s.Job.Confidence:0}", b.HsNumber);
            }
            // The entrance: owed until the page is on screen, once for each week's news.
            vm.Navigate("Home");
            var last = s.Job.History[^1].Date;
            while (s.Job.History[^1].Date == last) s.AdvanceDay();
            vm.AfterTick(); b.Refresh();
            Assert.True(b.HsEntranceDue);
            HotSeatBoard.Motion = true;
            b = Open();
            Assert.False(b.HsEntranceDue);
            int stamp = b.HsStamp;
            b.Refresh();
            Assert.Equal(stamp, b.HsStamp);
            HotSeatBoard.Motion = false;
            // A row opens the club.
            b.HsRows[0].Open.Execute(null);
            Assert.IsType<TeamViewModel>(vm.CurrentPage);

            if (who == "abroad") return;
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && s.Employed && guard++ < 400) s.AdvanceDay();
            if (s.Employed) { b = Look("summer"); Assert.All(b.HsRows, r => Assert.False(r.HasHeat)); Assert.Empty(b.HsNext); }
            if (who != "BOS") return;
            // Review: a coach hired in the summer isn't told a review of the old season is coming.
            s.Fire();
            Assert.False(Open().HasHotSeat);
            var club = s.League.Teams.First(t => t != s.HumanTeam);
            s.Job.Vacancies.RemoveAll(v => v.TeamId == club.Id);
            s.Job.Vacancies.Add(new Vacancy { TeamId = club.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today.AddDays(7) });
            Assert.Null(s.AcceptOffer(club.Id));
            b = Look("hired");
            Assert.Equal("The board starts judging you after five games.", b.HsLine);
        }
        finally
        {
            UiScale.Set(1.0);
            HotSeatBoard.Motion = oldMotion;
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            File.Delete(path);
            foreach (var p in problems) _out.WriteLine(p);
        }
        Assert.Empty(problems);
        Assert.Empty(sink.Errors);
    }
}
