using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.Guide;
using Hardwood.Core.People;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 601: while your assistant runs the games, a college locker room has one card, about one man, with the talk he'd take best.</summary>
[Collection(SharedUiState.Name)]
public class Run601RoomTalkTests
{
    private static GameSession Detroit(bool assistant = true)
    {
        int id = RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim).World.College!.Programs.First(p => p.FullName.StartsWith("Detroit Mercy")).Id;
        var s = GameSession.NewGame(2026, id, null, assistantRuns: assistant);
        while (s.Today < new DateOnly(2026, 11, 26)) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
        foreach (var p in s.HumanTeam.Roster) { p.Morale = 70; p.ComplaintStage = 0; p.ComplaintDate = null; p.LastTalk = null; p.LastLeaderTalk = null; }
        s.HumanTeam.Chemistry = 60;
        return s;
    }
    private static List<GuideTask> Mood(GameSession s) => Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).Where(t => t.Key.StartsWith("room-") || t.Key.StartsWith("morale-")).ToList();

    [Fact]
    public void One_man_at_a_time_and_a_talk_settles_the_card()
    {
        var s = Detroit(); var men = s.HumanTeam.Roster.OrderBy(p => p.Id).ToList();
        Assert.Empty(Mood(s)); Assert.Null(RoomTalk.Now(s));
        // Two at the door: the one who took it to his team-mates first, with the day he decides.
        var (first, second) = (men[3], men[1]);
        foreach (var p in new[] { first, second }) { p.Morale = 30; p.ComplaintStage = 1; p.ComplaintDate = s.Today.AddDays(-3); p.UnhappyWeeks = 5; p.Hidden.Professionalism = 10; }
        first.ComplaintStage = 2;
        var card = Assert.Single(Mood(s));
        Assert.Equal($"{first.Name} has taken it to his team-mates", card.Title); Assert.Same(first, card.About); Assert.Equal("SOON", card.Tag);
        Assert.Contains($"before {s.Today.AddDays(18):MMM d}", card.Detail); Assert.EndsWith("One more man waits for a word after him.", card.Detail);
        Assert.Equal("2 players want a word", Assistant.Worry(s));
        // Their mood moving doesn't swap them (the first would read as done on Home).
        first.Morale = 34; second.Morale = 20; Assert.Same(first, Assert.Single(Mood(s)).About);
        // Putting his card away makes room for the next man's.
        Assert.Same(second, Assert.Single(Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress { Dismissed = { card.Key } }), t => t.About != null).About);
        // He decides nothing while his mood has come back; a true professional isn't said to give up.
        first.UnhappyWeeks = 0; Assert.Same(second, Assert.Single(Mood(s)).About); first.UnhappyWeeks = 5;
        first.Hidden.Professionalism = 15; Assert.DoesNotContain("give up", Assert.Single(Mood(s)).Detail); first.Hidden.Professionalism = 10;
        // The suggestion is the best of the talks without a promise, and looking at it says nothing to him.
        double mood = first.Morale; var say = s.SuggestedTalk(first);
        Assert.NotEqual(TalkTopic.PromiseMinutes, say.Topic); Assert.Equal(mood, first.Morale); Assert.Null(first.LastTalk); Assert.Empty(s.Promises);
        Assert.True(s.Talk(first, say.Topic).Positive); Assert.True(first.Morale > mood);
        card = Assert.Single(Mood(s)); Assert.Equal($"{second.Name} wants a word", card.Title);
        Assert.Equal("a player wants a word", Assistant.Worry(s));
        s.Talk(second, s.SuggestedTalk(second).Topic);
        Assert.Empty(Mood(s)); Assert.Null(Assistant.Worry(s));
        // One talk doesn't save a man in despair: a week later his card is back.
        first.Morale = 8; first.LastTalk = s.Today.AddDays(-7); first.ComplaintDate = s.Today.AddDays(-9); Assert.Same(first, Assert.Single(Mood(s)).About);
    }

    [Fact]
    public void A_low_room_is_said_once_a_month_and_only_to_a_coach_whose_assistant_runs_the_games()
    {
        var s = Detroit(); var men = s.HumanTeam.Roster.OrderBy(p => p.Id).ToList();
        foreach (var p in men.Take(6)) p.Morale = 42;
        var card = Assert.Single(Mood(s));
        Assert.Equal("6 players are unhappy", card.Title); Assert.Equal("INFO", card.Tag); Assert.Contains("You don't have to talk to them all", card.Detail); Assert.Contains(card.About!, men.Take(6));
        Assert.Equal("6 players are unhappy", Assistant.Worry(s));
        s.Talk(card.About!, s.SuggestedTalk(card.About!).Topic);
        Assert.Empty(Mood(s)); Assert.Null(Assistant.Worry(s));   // the month's talk is held
        foreach (var p in men) if (p.LastTalk != null) p.LastTalk = s.Today.AddDays(-28);
        Assert.Single(Mood(s));   // four weeks on, still low
        // A cold room with one unhappy man: the room is the news. With nobody unhappy still says so; a coach who runs his own bench keeps his cards.
        foreach (var p in men) { p.Morale = 70; p.LastTalk = null; }
        s.HumanTeam.Chemistry = 30; men[2].Morale = 45;
        card = Assert.Single(Mood(s)); Assert.Equal("The mood in the locker room is poor: chemistry 30", card.Title); Assert.StartsWith("1 player is unhappy. ", card.Detail); Assert.DoesNotContain("them all", card.Detail);
        men[2].Morale = 70; Assert.StartsWith("The locker room is falling apart", Assert.Single(Mood(s)).Title);
        s.HumanTeam.Chemistry = 60; foreach (var p in men.Take(6)) p.Morale = 30;
        s.HumanTeam.Tactic.AssistantRuns = false;
        Assert.Null(RoomTalk.Now(s)); Assert.Null(RoomTalk.TopicFor(s, men[0])); Assert.Contains("the locker room needs work", Assistant.Worry(s));
    }

    [AvaloniaTheory] [InlineData(1480, 900, 1.0)] [InlineData(1280, 720, 1.3)]
    public void The_button_opens_him_on_the_Squad_page_with_the_talk_marked(int wide, int high, double text)
    {
        var s = Detroit(); var him = s.HumanTeam.Roster.OrderBy(p => p.Id).ElementAt(4);
        him.Morale = 30; him.ComplaintStage = 1; him.ComplaintDate = s.Today.AddDays(-2); him.UnhappyWeeks = 2;
        var (path, old) = (AppSettings.FilePath, AppSettings.Current);
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw601-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, SoundOn = false });
        MainWindow? w = null;
        try
        {
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = wide, Height = high }; w.Show(); if (text > 1) { w.ApplyScale(text); w.Width = wide; w.Height = high; } vm.AttachSession(s); vm.Navigate("Home");
            void Settle() { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            Settle();
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage); var row = Assert.Single(home.Needs, n => n.Title == $"{him.Name} wants a word");
            Assert.Equal("Talk to him", row.Button); Assert.Contains(", so I'd ", row.Sub);   // the line says what to do, not only why
            Assert.DoesNotContain(vm.Guide.Tasks, t => t.Task.About != null);   // not twice on one screen
            row.Command!.Execute(null); Settle();
            var squad = Assert.IsType<SquadViewModel>(vm.CurrentPage); Assert.Same(him, squad.Selected!.Player);
            Assert.Equal("Talk to him", Assert.Single(vm.Guide.Tasks, t => t.Task.About == him).GoText);
            var say = Assert.Single(squad.Topics, t => t.Suggested);
            Assert.Contains(w.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == squad.TalkAdvice && t.Text!.StartsWith("I'd "));
            var press = Assert.Single(w.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && b.Content as string == say.Label && b.Classes.Contains("primary"));
            double foot = press.TranslatePoint(new Point(0, press.Bounds.Height), w)!.Value.Y;   // in sight, also where the talks are under the cards
            Assert.InRange(foot, 60, w.Bounds.Height);
            Assert.Equal(RoomTalk.MinutesTip, squad.Topics.First(t => t.Label == Talks.Label(TalkTopic.PromiseMinutes)).Tip);
            say.Command.Execute(null); Settle();
            Assert.NotEqual("", squad.Reply); Assert.DoesNotContain(vm.Guide.Tasks, t => t.Task.About != null);
            vm.Navigate("Home"); Settle();
            Assert.Contains(((HomeViewModel)vm.CurrentPage!).Needs, n => n.Done && n.Title == $"{him.Name} wants a word");
        }
        finally { w?.Close(); AppSettings.FilePath = path; AppSettings.Use(old); }
    }
}
