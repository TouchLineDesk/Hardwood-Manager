using System.IO.Compression;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 343 (queue item 2 of Danny's `danny-build-the-mockups-first-dec5`): Home and the Inbox as drawn. Home: the greeting
/// and a headline, five tiles, NEEDS YOU, the next game, Latest Headline News and an FM-style standings table with zones.
/// The Inbox: chips, coloured tags, questions with a red/amber edge. Danny's rule: a question holds the game until it's
/// answered (Continue reads "Answer N first" and opens the Inbox on it); everything else never blocks.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run343HomeInboxTests
{
    private readonly ITestOutputHelper _out;
    public Run343HomeInboxTests(ITestOutputHelper output) => _out = output;

    [Theory]
    [InlineData("Spirit up for four weeks", "good")]
    [InlineData("Spirit dips for three weeks", "bad")]
    [InlineData("Professionals respond, thin-skinned players sulk; the board approves", "mixed")]
    [InlineData("Squad morale up a little", "good")]
    public void An_answers_consequence_is_coloured_by_its_words(string hint, string tone) => Assert.Equal(tone, InboxRules.Tone(hint));

    [AvaloniaFact]
    public void A_college_Home_and_Inbox_are_drawn_from_the_career()
    {
        var path = Fixture();
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            var s = GameSession.Load(path);
            vm.AttachSession(s);
            Settle(window);
            vm.Navigate("Home"); Settle(window);
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            Assert.Equal(new[] { "RECORD", "LAST 5 GAMES", "BOARD APPROVAL RATING", "TEAM CHEMISTRY", "INJURIES" }, home.Tiles.Select(t => t.Key));
            Assert.NotEmpty(home.Needs);
            Assert.False(string.IsNullOrEmpty(home.HomeHeadline));
            // Standings: the conference by default, Top 25 the other way; your row is marked.
            Assert.Equal(2, home.StandModes.Count);
            Assert.Equal("Top 25", home.StandModes[1].Label);
            Assert.Contains(home.Stand, r => r.Team == s.HumanTeam);
            home.StandModes[1].Pick.Execute(null);
            Assert.Equal(25, home.Stand.Count);
            home.StandModes[0].Pick.Execute(null);
            _out.WriteLine($"{home.HomeHeadline} | {string.Join(" · ", home.Tiles.Select(t => $"{t.Key} {t.Value} {t.Sub}"))} | needs {string.Join(" / ", home.Needs.Select(n => $"{n.Tag} {n.Title} [{n.Button}]"))}");
            Shots(window, "college-home");

            vm.Navigate("Inbox"); Settle(window);
            var inbox = Assert.IsType<InboxViewModel>(vm.CurrentPage);
            Assert.Equal(InboxRules.Chips, inbox.Chips.Select(c => c.Name));
            Assert.All(inbox.Items, i => Assert.False(string.IsNullOrEmpty(i.Tag)));
            var week = inbox.Items.FirstOrDefault(i => i.IsWeek);
            if (week != null)
            {
                inbox.Selected = week; Settle(window);
                Assert.NotEmpty(week.Week!.Games);
                _out.WriteLine($"week: {week.Title} → {week.Week.WeekRecord}, {week.Week.SeasonLabel} {week.Week.SeasonRecord}, top {week.Week.TopScorer}");
            }
            Shots(window, "college-inbox");
            // An empty filter selects nothing, and the reading pane is hidden (not a question's controls with no data).
            s.Inbox.RemoveAll(m => !InboxRules.IsQuestion(s, m) && s.CanDelete(m));
            inbox.Filter = "Medical"; inbox.Refresh(); Settle(window);
            Assert.Null(inbox.Selected);
            Assert.False(window.GetVisualDescendants().OfType<StackPanel>().First(p => p.Name == "ReadingPane").IsEffectivelyVisible);
        });
    }

    [AvaloniaFact]
    public void A_question_holds_the_game_until_it_is_answered()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run343-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        Run(window =>
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var vm = (MainViewModel)window.DataContext!;
            vm.AttachSession(s);
            vm.LiveGames = false;   // Continue plays the day (no live court)
            for (int d = 0; d < 40; d++) s.AdvanceDay();
            foreach (var open in s.OpenDecisions) open.Chosen = open.SafeOption;   // a clean slate
            vm.AfterTick(); Settle(window);

            // NBA Home: the division of four, zones P, P, 3P and 4th marked.
            vm.Navigate("Home"); Settle(window);
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            Assert.Equal(4, home.Stand.Count);
            Assert.Equal(new[] { "P", "P", "3P" }, home.Stand.Take(3).Select(r => r.Inf));
            Assert.Contains(home.Stand[3].Inf, new[] { "R", "DOWN" });
            home.StandModes[1].Pick.Execute(null);
            Assert.Equal(16, home.Stand.Count);
            home.StandModes[0].Pick.Execute(null);
            Assert.True(home.ShowNext);
            Assert.StartsWith("Win chance ", home.WinChanceText);
            Assert.NotEmpty(home.Headlines);
            Assert.DoesNotContain("Answer", vm.ContinueText);
            Shots(window, "nba-home");

            // A press question: Continue holds and opens it.
            s.Post("Press: one question", "The press want to know about the losing run.", "Squad");
            var q = new PendingDecision
            {
                Id = s.Media.NextId++, Kind = "press", Topic = "test", TeamId = s.HumanTeam.Id, Created = s.Today, Expires = s.Today.AddDays(6),
                Title = "Press: one question", Text = "The press want to know about the losing run.", MessageId = s.Inbox[0].Id, SafeOption = 0,
                Options = new() { new() { Label = "\"One game at a time\"", Hint = "Spirit up for four weeks" }, new() { Label = "\"Unacceptable\"", Hint = "Professionals respond, thin-skinned players sulk; the board approves" } },
            };
            s.Media.Decisions.Add(q);
            vm.RefreshHeader(); vm.Navigate("Home"); Settle(window);
            Assert.Equal("Answer 1 first", vm.ContinueText);
            home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            var need = home.Needs.First(n => n.Blocks);
            Assert.Equal("Answer", need.Button);
            Assert.StartsWith("Answer 1 question", home.HomeHeadline);
            var day = s.Today;
            vm.ContinueCommand.Execute(null); Settle(window);
            Assert.Equal(day, s.Today);
            var inbox = Assert.IsType<InboxViewModel>(vm.CurrentPage);
            Assert.Equal(q.MessageId, inbox.Selected!.Message.Id);
            Assert.True(inbox.Selected.IsQuestion);
            Assert.False(inbox.Selected.CanDelete);
            Assert.Equal("Needs reply · 1", inbox.Chips.First(c => c.Name == "Needs reply").Label);
            Assert.StartsWith("1 message needs your answer", inbox.Headline);
            vm.SimWeekCommand.Execute(null); Settle(window);
            Assert.Equal(day, s.Today);
            Shots(window, "nba-inbox-question");

            // Answer it: the game moves on again.
            inbox.Selected.Choices[0].Command.Execute(null); Settle(window);
            Assert.False(q.Open);
            Assert.DoesNotContain("Answer", vm.ContinueText);
            var picked = inbox.Items.First(i => i.Message.Id == q.MessageId);
            Assert.StartsWith("✓ ", picked.Choices[0].Label);
            Assert.True(picked.CanDelete);
            // Review (run 343): a question whose message is gone (trimmed, an old club's) can't be answered on screen, so it never holds the game.
            var orphan = new PendingDecision { Id = s.Media.NextId++, Kind = "press", TeamId = s.HumanTeam.Id, Created = s.Today, Expires = s.Today.AddDays(6),
                Title = "Orphan", MessageId = 0, Options = new() { new() { Label = "A", Hint = "Spirit up" } } };
            s.Media.Decisions.Add(orphan);
            Assert.Equal(0, InboxRules.Waiting(s));
            orphan.Chosen = 0;
            Assert.False(vm.HoldForQuestions());   // Continue now plays the day (its day runs on a background task)
            Assert.Equal(0, InboxRules.Waiting(s));
            vm.Navigate("Home"); Settle(window);
            Assert.DoesNotContain(((HomeViewModel)vm.CurrentPage!).Needs, n => n.Blocks);
            Assert.Contains(((HomeViewModel)vm.CurrentPage!).Needs, n => n.Done && n.Title == "Press: one question");   // handled today: Done ✓
        });
    }

    private static string Fixture()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run343-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", CollegeSaveCompatibilityTests.LaunchFixtureName)), CompressionMode.Decompress))
        using (var dst = File.Create(path)) src.CopyTo(dst);
        return path;
    }

    private void Shots(MainWindow window, string tag)
    {
        foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
        {
            window.Width = width; window.ApplyScale(scale); Settle(window);
            var problems = LayoutCheck.Scan(window);
            if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(dir, $"run343-{tag}-{width}-{scale * 100:0}.png"));
            }
            Assert.True(problems.Count == 0, $"{tag} {width}/{scale}:\n" + string.Join("\n", problems));
        }
        window.Width = 1480; window.ApplyScale(1.0); Settle(window);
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
