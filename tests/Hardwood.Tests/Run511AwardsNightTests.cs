using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 511, broadcast-graphics package item (2), second half (notebook note <c>danny-broadcast-graphics-dec22</c>): the
/// people-free awards studio. The season's MVP is revealed on an HSN board in three beats: the title card, the three
/// finalists (in name order, so the order gives nothing away), then the winner with his acceptance line on the desk plate.
/// It reads the vote already cast and <see cref="AwardsNight.Speech"/>; a refresh doesn't replay a beat; a season revealed
/// once opens on its winner; the season in progress has no show.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run511AwardsNightTests
{
    private static readonly string[] RealNames = { "ESPN", "ABC", "TNT", "NBA TV", "Adam Silver", "NBC", "Peacock", "Amazon" };

    private static (SeasonSummary summary, List<Player> top) Seed(GameSession s)
    {
        var others = s.League.Teams.Where(t => t != s.HumanTeam && t.Roster.Count >= 5).Take(6).ToList();
        var pool = others.SelectMany(t => t.Roster.Take(2)).ToList();
        VoteLine V(Player p, double share, int i) => new(p.Id, p.Name, s.FindTeam(p.TeamId!.Value)!.Abbreviation, 1000 * share, share, $"{30 - i}.4 pts, 8.{i} reb, 6.{i} ast, {60 - i} wins");
        var top = pool.Take(5).ToList();
        var shares = new[] { 0.48, 0.27, 0.15, 0.07, 0.03 };
        var awards = new SeasonAwards { Season = 2025, MvpVoting = top.Select((p, i) => V(p, shares[i], i)).ToList() };
        // The MVP's club are the champions: no "the one that comes with a ring" line.
        var summary = new SeasonSummary { Season = 2025, ChampionTeamId = top[0].TeamId!.Value, RunnerUpTeamId = others[^1].Id, Awards = awards };
        s.League.History.Add(summary);
        return (summary, top);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_MVP_is_revealed_on_a_people_free_board_in_three_beats()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run511-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        bool oldMotion = AwardsNightBoard.Motion;
        AwardsNightBoard.Motion = false;
        MainWindow? window = null;
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            void Snap(string name) { if (dir != null) { Settle(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name)); } }

            // No awards yet: no show.
            vm.Navigate("Awards"); Settle();
            var aw = (AwardsViewModel)vm.CurrentPage!;
            Assert.False(aw.HasNight);

            var (summary, top) = Seed(s);
            // H698 (run 516): in October the 2025-26 vote is last summer's (it opens on the winner); this beat-by-beat check
            // plays it in the summer it was given.
            Assert.False(aw.StillAwardsSummer("2025-26"));
            AwardsViewModel.TodayForTests = new DateOnly(2026, 6, 20);
            Assert.True(aw.StillAwardsSummer("2025-26"));
            aw.Refresh(); Settle();
            Assert.True(aw.HasNight);
            var board = window.GetVisualDescendants().OfType<AwardsNightBoard>().First(b => b.DataContext == aw);
            Assert.True(board.IsEffectivelyVisible);

            // Beat 1: the newest season opens on the title card.
            Assert.True(aw.NightOnTitle);
            Assert.Equal("MOST VALUABLE PLAYER", aw.NightAward);
            Assert.Equal("HSN AWARDS NIGHT · 2025-26", aw.NightKicker);
            Assert.Contains("3 finalists, one trophy", aw.NightLine);
            Assert.False(aw.CanNightBack);
            Assert.Equal("Meet the finalists", aw.NightNextText);
            Assert.True(aw.CanNightNext);
            // The trophy cards, the vote and its tables wait under the board, so they don't give the winner away.
            Assert.True(aw.NightHolds);
            Assert.False(aw.ShowTableButton);
            var page = window.GetVisualDescendants().OfType<AwardsView>().First(v => v.DataContext == aw);
            Assert.False(page.FindControl<ItemsControl>("WinnerCards")!.IsEffectivelyVisible);
            Assert.False(page.FindControl<Button>("TableButton")!.IsEffectivelyVisible);
            int beat = aw.NightBeat;
            Snap("run511-awards-title.png");

            // A refresh of the same season keeps the beat (no replayed snap-in).
            aw.Refresh(); Settle();
            Assert.True(aw.NightOnTitle);
            Assert.Equal(beat, aw.NightBeat);

            // Beat 2: the finalists, the top three of the vote, in name order with no shares.
            aw.NightNextCommand.Execute(null); Settle();
            Assert.True(aw.NightOnFinalists);
            Assert.Equal(beat + 1, aw.NightBeat);
            var names = top.Take(3).Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
            Assert.Equal(names, aw.Finalists.Select(f => f.Name).ToList());
            Assert.All(aw.Finalists, f => Assert.Equal("FINALIST", f.Kicker));
            Assert.All(aw.Finalists, f => Assert.False(f.ShowShare));
            Assert.DoesNotContain(top[3].Name, string.Join(" ", aw.Finalists.Select(f => f.Name)));
            Assert.Contains(names[0], aw.NightLine);
            Assert.Equal("Reveal the winner", aw.NightNextText);
            Snap("run511-awards-finalists.png");

            // Beat 3: the winner, the vote's first, with his speech from AwardsNight (the champion has no ring line).
            aw.NightNextCommand.Execute(null); Settle();
            Assert.True(aw.NightOnWinner);
            Assert.False(aw.CanNightNext);
            Assert.Equal(top[0].Name, aw.NightWinner!.Name);
            Assert.Equal("48%", aw.NightWinner.Share);
            Assert.Equal($"MOST VALUABLE PLAYER · {top[0].Name.ToUpperInvariant()}", aw.NightPlate);
            var champ = s.FindTeam(summary.ChampionTeamId)!;
            Assert.Equal(AwardsNight.Speech(top[0].Name, "MVP", 2025, champ.City, noRingLine: true), aw.NightLine);
            Assert.DoesNotContain("comes with a ring", aw.NightLine);
            Assert.Equal(new[] { top[1].Name, top[2].Name }, aw.RunnersUp.Select(r => r.Name).ToArray());
            Assert.Equal("27% OF THE VOTE", aw.RunnersUp[0].Kicker);
            // Named: the cards and the tables come back.
            Assert.False(aw.NightHolds);
            Assert.True(aw.ShowTableButton);
            Settle();
            Assert.True(page.FindControl<ItemsControl>("WinnerCards")!.IsEffectivelyVisible);
            // The speech is the awards message's even after he leaves the club: it follows the club he won it with.
            var oldTeam = top[0].TeamId;
            top[0].TeamId = null;
            aw.Refresh(); Settle();
            Assert.Equal(AwardsNight.Speech(top[0].Name, "MVP", 2025, champ.City, noRingLine: true), aw.NightLine);
            top[0].TeamId = oldTeam;
            aw.Refresh(); Settle();
            Assert.Equal(AwardsNightBoard.ConfettiPieces, board.FindControl<Canvas>("Confetti")!.Children.Count(c => c.IsVisible));
            Snap("run511-awards-winner.png");

            // Back steps to the finalists; the confetti goes.
            aw.NightBackCommand.Execute(null); Settle();
            Assert.True(aw.NightOnFinalists);
            Assert.Equal(0, board.FindControl<Canvas>("Confetti")!.Children.Count(c => c.IsVisible));

            // Back on the page later, it's where you left it; a new page for a season revealed once opens on its winner.
            vm.Navigate("Home"); vm.Navigate("Awards"); Settle();
            Assert.True(((AwardsViewModel)vm.CurrentPage!).NightOnFinalists);
            var again = new AwardsViewModel(vm);
            again.Refresh();
            Assert.True(again.NightOnWinner);

            // Nothing on screen is cut, and no real network or league official's name appears.
            var shown = board.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).ToList();
            foreach (var t in shown)
            {
                Assert.False(t.TextLayout.TextLines.Any(l => l.HasCollapsed), $"cut: {t.Text}");
                foreach (var n in RealNames) Assert.DoesNotContain(n, t.Text ?? "");
            }

            // The season in progress (All-Star weekend) has no show.
            s.Midseason = new SeasonAwards { Season = 2026, MvpVoting = summary.Awards!.MvpVoting };
            again.Refresh();
            if (again.Seasons.FirstOrDefault(x => x.EndsWith("(in progress)")) is { } live) { again.Season = live; Assert.False(again.HasNight); }
        }
        finally
        {
            AwardsNightBoard.Motion = oldMotion;
            AwardsViewModel.TodayForTests = null;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
