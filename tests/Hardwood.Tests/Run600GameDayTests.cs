using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 600: with Watch games ticked, Next game and Sim week never play your game unseen.</summary>
[Collection(SharedUiState.Name)]
public class Run600GameDayTests
{
    private static int Id(string name) => RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim).World.College!.Programs.First(p => p.FullName.StartsWith(name)).Id;
    private static void Answer(GameSession s) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); }

    private static async Task With(Func<MainViewModel, MainWindow, Action, Task> body, int team)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, SoundOn = false });
        MainWindow? win = null;
        try
        {
            var vm = new MainViewModel(); win = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; win.Show();
            void Settle() { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); win.UpdateLayout(); } }
            vm.AttachSession(GameSession.NewGame(2026, team, null, assistantRuns: true)); Settle();
            await body(vm, win, Settle);
        }
        finally { win?.Close(); AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings); }
    }

    /// <summary>Presses until the day of the game. Every stop on the way has a reason you can see: a question.</summary>
    private static async Task ToGame(MainViewModel vm, Func<Task> press, Action settle, int most, bool everyStopHasAReason)
    {
        var s = vm.Session!; int games = s.MyRecord.Games;
        for (int i = 0; i < most && !s.HumanPlaysToday; i++)
        {
            Answer(s); vm.AfterTick(); var was = s.Today; await press(); settle();
            Assert.True(s.Today > was);
            if (everyStopHasAReason) Assert.True(s.HumanPlaysToday || InboxRules.Waiting(s) > 0, $"stopped on {s.Today} for no reason");
        }
        Assert.True(s.HumanPlaysToday); Assert.Equal(games, s.MyRecord.Games);   // the morning of the game, nothing of it played
        Answer(s); vm.AfterTick(); settle();
    }

    [AvaloniaFact]
    public async Task With_Watch_games_on_both_stop_on_the_morning_of_your_game() => await With(async (vm, win, settle) =>
    {
        var s = vm.Session!; Assert.True(vm.LiveGames);
        Assert.Equal("Go to the day of your next game", vm.NextGameTip); Assert.StartsWith("Sim a week, or", vm.SimWeekTip);
        // From the first day, past the day the NBA's season opens, which used to end the run.
        Assert.Equal(SessionPhase.Preseason, s.Phase);
        await ToGame(vm, vm.SimToNextGame, settle, 8, true);
        Assert.Equal(SessionPhase.RegularSeason, s.Phase);
        Assert.Equal(MainViewModel.OpenGameText, vm.ContinueText); Assert.StartsWith("Today: ", vm.NextGameText);
        Assert.Equal("You play today: open the game", vm.NextGameTip); Assert.Equal(vm.NextGameTip, vm.SimWeekTip);
        Assert.Equal(vm.ContinueText, win.FindControl<TextBlock>("ContinueLong")!.Text);
        // The words follow the box.
        vm.LiveGames = false; Assert.Equal("Continue (1 day)", vm.ContinueText); Assert.Equal("Sim through your next game", vm.NextGameTip); vm.LiveGames = true; Assert.Equal(MainViewModel.OpenGameText, vm.ContinueText);

        // On the day itself either button opens the game rather than playing it.
        foreach (var press in new Func<Task>[] { vm.SimToNextGame, vm.SimWeek })
        {
            await press(); settle(); Assert.IsType<PreGameViewModel>(vm.CurrentPage); Assert.Equal(0, s.MyRecord.Games);
            vm.GoBack(); settle(); Assert.IsNotType<PreGameViewModel>(vm.CurrentPage);
        }
        await vm.Continue(); await ((PreGameViewModel)vm.CurrentPage!).SimulateCommand.ExecuteAsync(null); settle();
        Assert.Equal(1, s.MyRecord.Games); Assert.Equal("Continue (1 day)", vm.ContinueText); Assert.StartsWith("Next: ", vm.NextGameText);

        await ToGame(vm, vm.SimWeek, settle, 8, false);
        Assert.Equal(1, s.MyRecord.Games);
        // The plan is the assistant's: no card about it before a game. A coach who runs his own bench still gets one, and it names no button.
        List<Hardwood.Core.Guide.GuideTask> Scout() => Hardwood.Core.Guide.Assistant.Tasks(s, Hardwood.Core.Guide.GuideStage.Beginner, new()).Where(t => t.Key.StartsWith("scout-", StringComparison.Ordinal)).ToList();
        Assert.True(s.AssistantRunsGames); Assert.Empty(Scout());
        s.TakeBackGames(); Assert.DoesNotContain("Continue", Assert.Single(Scout()).Detail);
    }, Id("Oakland"));

    [AvaloniaFact]
    public async Task With_Watch_games_off_they_play_the_games_as_before() => await With(async (vm, win, settle) =>
    {
        var s = vm.Session!; vm.LiveGames = false; Assert.Equal("Sim a week", vm.SimWeekTip);
        for (int i = 0; i < 8 && s.MyRecord.Games == 0; i++) { Answer(s); vm.AfterTick(); await vm.SimToNextGame(); settle(); Assert.True(s.MyRecord.Games == 1 || InboxRules.Waiting(s) > 0); }
        Assert.Equal(1, s.MyRecord.Games);
        for (int i = 0; i < 4; i++) { Answer(s); vm.AfterTick(); await vm.SimWeek(); settle(); }
        Assert.True(s.MyRecord.Games >= 3);
    }, Id("Oakland"));

    [AvaloniaFact]
    public async Task An_NBA_club_stops_for_opening_night_and_when_the_playoffs_begin() => await With(async (vm, win, settle) =>
    {
        var s = vm.Session!;
        await ToGame(vm, vm.SimToNextGame, settle, 12, true);
        // Back-to-back: a live game closed on the morning of the next one. The header was filled while the game was still on.
        vm.LiveGames = false;
        for (int i = 0; i < 60 && !(s.HumanPlaysToday && s.MyGames().Any(g => !g.Played && g.Date == s.Today.AddDays(1))); i++) { Answer(s); vm.AfterTick(); await vm.Continue(); }
        Answer(s); vm.LiveGames = true; vm.AfterTick(); await vm.StartMatch(false);
        var live = Assert.IsType<LiveGameViewModel>(vm.CurrentPage); live.SimToEnd(); live.Continue(); settle();
        Assert.False(vm.InLiveGame); Assert.True(s.HumanPlaysToday); Answer(s);
        if (vm.QuestionsWaiting == 0) { Assert.Equal(MainViewModel.OpenGameText, vm.ContinueText); Assert.Equal("You play today: open the game", vm.NextGameTip); }
        vm.LiveGames = false;
        for (int i = 0; i < 260 && s.Phase != SessionPhase.Postseason; i++) { Answer(s); vm.AfterTick(); var was = s.Today; await vm.SimToNextGame(); Assert.True(s.Today > was, $"stuck on {was}: {vm.ContinueText}"); }
        Assert.Equal(SessionPhase.Postseason, s.Phase);
        Assert.All(s.Postseason!.Series, x => Assert.Equal(0, x.HigherWins + x.LowerWins));   // on its first morning, before a game of it
    }, 5);
}
