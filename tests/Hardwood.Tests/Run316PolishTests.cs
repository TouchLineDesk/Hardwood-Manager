using System.Text.RegularExpressions;
using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Hardwood.Desktop;
using Hardwood.Desktop.Views;
using Hardwood.Desktop.ViewModels;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 316 (polish): H287 (the owner's "make the playoffs" demand read "done" after missing the playoffs), H345 ("a 8-0 run",
/// "a 8-year deal"), H325 (the Inbox header named the club twice) and H347 (Home's college differential sat beside the
/// conference place but was the all-games number).
/// </summary>
[Collection(SharedUiState.Name)]
public class Run316PolishTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public void Make_the_playoffs_is_judged_on_the_result_once_the_season_is_decided()
    {
        var league = new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var team = league.Teams.OrderByDescending(t => Board.ProjectedRank(league, t)).First();
        team.Owner.Ambition = 18;
        var e = Board.SetExpectations(league, team, 2026);
        Assert.Contains(Demand.MakePlayoffs, e.Demands);
        var ctx = LeagueContext.Nabl(league);
        var stats = new Dictionary<int, PlayerSeasonStats>();
        var day = new DateOnly(2027, 5, 1);
        // In season: the pace (a winning record).
        Assert.True(Board.Meeting(Demand.MakePlayoffs, ctx, team, stats, day, 41, 82));
        // Decided: the result. A .500 record that missed the playoffs (Granada's 17-17) isn't the demand met.
        Assert.False(Board.Meeting(Demand.MakePlayoffs, ctx, team, stats, day, 41, 82, SeasonGoal.Develop));
        Assert.False(Board.Meeting(Demand.MakePlayoffs, ctx, team, stats, day, 41, 82, SeasonGoal.PlayIn));
        Assert.True(Board.Meeting(Demand.MakePlayoffs, ctx, team, stats, day, 38, 82, SeasonGoal.Playoffs));

        var job = new JobState { Current = e, Confidence = 60, HiredSeason = 2025 };
        var (_, body, _) = Board.SeasonReview(job, new Coach { Reputation = 40 }, league, team, SeasonGoal.Develop, 41, 41, stats, new DateOnly(2027, 6, 20));
        Assert.Contains("Make the playoffs, whatever it takes: not done.", body);
        var job2 = new JobState { Current = Board.SetExpectations(league, team, 2026), Confidence = 60, HiredSeason = 2025 };
        var (_, body2, _) = Board.SeasonReview(job2, new Coach { Reputation = 40 }, league, team, SeasonGoal.Playoffs, 40, 42, stats, new DateOnly(2027, 6, 20));
        Assert.Contains("Make the playoffs, whatever it takes: done.", body2);
    }

    [Theory]
    [InlineData("8-0", "an 8-0")]
    [InlineData("11-0", "an 11-0")]
    [InlineData("18-2", "an 18-2")]
    [InlineData("80", "an 80")]
    [InlineData("800", "an 800")]
    [InlineData("12-0", "a 12-0")]
    [InlineData("1", "a 1")]
    [InlineData("110", "a 110")]
    [InlineData("assistant coach", "an assistant coach")]
    [InlineData("scout", "a scout")]
    public void The_article_follows_how_the_number_is_spoken(string next, string expected) => Assert.Equal(expected, Articles.With(next));

    [Fact]
    public void Runs_and_deals_say_an_eight()
    {
        var run = new Hardwood.Core.Engine.ScoringRun(true, "BOS", 8, 0, 0, 60, 1, 1);
        Assert.Equal("an 8-0", Articles.With(run.Score));
        Assert.Equal("an 8", Articles.With(8));
        Assert.Equal("a 3", Articles.With(3));
    }

    /// <summary>H325 and H347 on screen: Miami (FL) into conference play.</summary>
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Home_and_the_inbox_say_each_thing_once_and_in_its_place()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var s = Run282RecruitOutlookTests.Miami();
            var team = s.HumanTeam;
            int guard = 0;
            while (s.MyStandings[team].Games < 2 && guard++ < 220) s.AdvanceDay();
            var cr = s.MyStandings[team];
            Assert.True(cr.Games >= 2, "conference play reached");
            var rec = s.MyRecord;

            var vm = new MainViewModel();
            vm.AttachSession(s);
            vm.Navigate("Home");
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            home.Refresh();
            string line = home.Subline;
            Assert.StartsWith($"{rec.Wins}-{rec.Losses} ({HomeViewModel.Diff(rec.PointDiff)} a game) · ", line);
            Assert.EndsWith($"({cr.Wins}-{cr.Losses}, {HomeViewModel.Diff(cr.PointDiff)})", line);
            Assert.Single(Regex.Matches(line, @"[+-]\d+\.\d a game"));

            vm.Navigate("Inbox");
            var inbox = Assert.IsType<InboxViewModel>(vm.CurrentPage);
            inbox.Refresh();
            Assert.Equal(team.FullName, inbox.HeaderTitle);
            Assert.DoesNotContain(team.FullName, inbox.Summary);
            Assert.StartsWith($"{rec.Wins}-{rec.Losses}", inbox.Summary);
        }
        finally { AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
    /// <summary>H331 (the Calendar half): at 1280/130% in college, with a session picked, the week's grid starts on the first screen.</summary>
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_week_grid_sits_under_the_palette_at_130_percent()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var s = Run282RecruitOutlookTests.Miami();
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            window.ApplyScale(1.3); window.Width = 1280; window.Height = 800;
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            vm.Navigate("Staff & Training"); Settle();
            var st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            st.Tab = StaffViewModel.TrainingTab; Settle();
            // The review: with delegated training there is no card, so the test would pass either way. Train it yourself.
            st.DelegateTraining = false; Settle();
            Assert.True(st.TrainingManual);
            st.PickSessionCommand.Execute(st.SessionChoices.First()); Settle();
            Assert.NotNull(st.SessionCard);
            var grid = window.GetVisualDescendants().OfType<ItemsControl>().Single(x => x.Name == "WeekGrid");
            var palette = window.GetVisualDescendants().OfType<ItemsControl>().Single(x => x.Name == "SessionPalette");
            var top = grid.TranslatePoint(new Point(0, 0), window)!.Value.Y;
            var under = palette.TranslatePoint(new Point(0, palette.Bounds.Height), window)!.Value.Y;
            output.WriteLine($"palette ends {under:0}, grid starts {top:0} of {window.Bounds.Height:0}");
            Assert.True(top < window.Bounds.Height - 60, $"the grid starts at {top:0} of {window.Bounds.Height:0}");
            // Nothing but the picked line and the days row between the palette and the grid (the card was there: about 170 px more).
            Assert.True(top - under < 130, $"{top - under:0} px between the palette and the grid");   // the picked line and the day headers
            Assert.True(LayoutCheck.Scan(window).Count == 0, string.Join("\n", LayoutCheck.Scan(window)));
        }
        finally { window?.Close(); AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
