using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Avalonia;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 276, Danny's Dec 1 note (`danny-playtest-dec1-would-like-a-word`): "'marcus cross would like a word' ok? so... what now?
/// where do i go how do we talk? in football manager there is an option right there". A message about an unhappy player now
/// carries the talk (the Squad page's topics) and a team leader's word, with the result shown and posted back.
/// </summary>
[Collection(SharedUiState.Name)]   // the page test swaps AppSettings, app-wide state
public class Run276WouldLikeAWordTests
{
    private static GameSession Miami()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        int id = world.College!.Programs.First(p => p.FullName.StartsWith("Miami (FL)")).Id;
        return GameSession.NewGame(2026, id, null);
    }

    /// <summary>Everyone's leadership low, then one leader (16) who is happy; the subject unhappy.</summary>
    private static (Player subject, Player leader) Room(GameSession s, int prof = 14, int ego = 8, int lead = 16)
    {
        var roster = s.HumanTeam.Roster;
        foreach (var x in roster) { x.Attributes[Attr.Leadership] = 5; x.Morale = 65; }
        var p = roster[0]; var q = roster[1];
        p.Morale = 35; p.Hidden.Professionalism = prof; p.Hidden.Ego = ego; p.Hidden.Temperament = 10;
        q.Attributes[Attr.Leadership] = lead;
        return (p, q);
    }

    [Fact]
    public void A_complaint_names_its_player_and_a_leader_can_settle_him()
    {
        var s = Miami();
        var (p, q) = Room(s);
        s.Post($"{p.Name} wants a word", "He is unhappy and wants to talk.", "Squad");
        Assert.Same(p, s.MessageSubject(s.Inbox[0]));
        s.Post($"{p.Name} still wants a word", "x", "Squad");
        Assert.Same(p, s.MessageSubject(s.Inbox[0]));
        s.Post($"{p.Name} wants a word", "x", "News");              // only the squad's own messages
        Assert.Null(s.MessageSubject(s.Inbox[0]));
        s.Post("Somebody Else wants a word", "x", "Squad");         // not on your roster
        Assert.Null(s.MessageSubject(s.Inbox[0]));

        Assert.Same(q, s.TeamLeader(p));
        Assert.Null(s.LeaderTalkBlocked(p));
        Assert.Contains("thinks he can get through", s.LeaderTalkHint(p));
        Assert.Contains("doesn't use your weekly talk", s.LeaderTalkHint(p));
        double before = p.Morale;
        var r = s.AskLeaderToTalk(p);
        Assert.True(r.Positive);
        Assert.Equal(before + GameSession.LeaderLift, p.Morale);
        Assert.Equal(GameSession.LeaderBoostPrefix + q.Name, p.BoostReason);
        Assert.Equal($"{q.Name} spoke to {p.Name}", s.Inbox[0].Title);   // reported back
        Assert.Null(p.LastTalk);                                          // your own talk is still free
        Assert.Contains("can't be tried again", s.LeaderTalkBlocked(p));
        Assert.Contains("can't be tried again", s.AskLeaderToTalk(p).Reply);
        Assert.Equal(before + GameSession.LeaderLift, p.Morale);          // no second lift
        // Review (High): neither deleting the result nor a coach's talk that lands reopens it.
        Assert.True(s.DeleteMessage(s.Inbox.First(m => m.Title == $"{q.Name} spoke to {p.Name}").Id));
        p.Hidden.Professionalism = 20; s.Talk(p, TalkTopic.Criticise);
        Assert.Contains("can't be tried again", s.LeaderTalkBlocked(p));
        Assert.Equal(s.Today, p.LastLeaderTalk);
    }

    [Fact]
    public void A_proud_player_wont_take_it_from_a_team_mate_and_nobody_qualifies_says_why()
    {
        var s = Miami();
        var (p, q) = Room(s, prof: 2, ego: 20, lead: 12);
        Assert.True(s.LeaderScore(q, p) < GameSession.LeaderLands);
        Assert.Contains("isn't sure", s.LeaderTalkHint(p));
        double before = p.Morale;
        var r = s.AskLeaderToTalk(p);
        Assert.False(r.Positive);
        Assert.Equal(before, p.Morale);
        Assert.Contains("talk to him yourself", r.Reply);
        Assert.Contains("can't be tried again", s.LeaderTalkBlocked(p)); // no retrying for a new message
        int messages = s.Inbox.Count;
        s.AskLeaderToTalk(p);
        Assert.Equal(messages, s.Inbox.Count);

        // Nobody with the standing: the leader is unhappy himself, or nobody has 12+.
        var s2 = Miami();
        var (p2, q2) = Room(s2);
        q2.Morale = 40;
        Assert.Null(s2.TeamLeader(p2));
        Assert.Contains("Nobody in the room", s2.LeaderTalkBlocked(p2));
        q2.Morale = 70;
        p2.Morale = 70;                                                   // content again: nothing to settle
        Assert.Contains("content now", s2.LeaderTalkBlocked(p2));
    }

    [Fact]
    public void The_leaders_cooldown_survives_a_save_and_another_lift_keeps_its_name()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run276-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
            int id = world.College!.Programs.First(t => t.FullName.StartsWith("Miami (FL)")).Id;
            var path = Path.Combine(dir, "career.hwsave");
            var s = GameSession.NewGame(2026, id, path);
            var (p, _) = Room(s);
            // Review (Medium): a running lift that means something else keeps its name.
            PeopleEngine.Boost(p, 8, s.Today.AddDays(60), "Has accepted his situation", s.Today);
            Assert.True(s.AskLeaderToTalk(p).Positive);
            Assert.Equal("Has accepted his situation", p.BoostReason);
            s.SaveNow();
            var loaded = GameSession.Load(path);
            var lp = loaded.HumanTeam.Roster.First(x => x.Id == p.Id);
            Assert.Equal(s.Today, lp.LastLeaderTalk);
            Assert.Contains("can't be tried again", loaded.LeaderTalkBlocked(lp));
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void Two_players_with_one_name_are_not_guessed()
    {
        var s = Miami();
        var a = s.HumanTeam.Roster[0];
        s.HumanTeam.Roster.Add(new Player { Id = 9_999_999, FirstName = a.FirstName, LastName = a.LastName, TeamId = s.HumanTeam.Id });
        s.Post($"{a.Name} wants a word", "x", "Squad");
        Assert.Null(s.MessageSubject(s.Inbox[0]));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_message_carries_the_talk_and_the_leaders_word()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var s = Miami();
            var (p, q) = Room(s);
            s.Post($"{p.Name} wants a word", $"{p.Name} is unhappy and wants to talk. Not enough minutes.", "Squad");
            int id = s.Inbox[0].Id;

            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var oldSink = Avalonia.Logging.Logger.Sink;
            var sink = new BugFinder.BindingSink();
            Avalonia.Logging.Logger.Sink = sink;
            vm.Navigate("Inbox"); Settle();
            var inbox = (InboxViewModel)vm.CurrentPage!;
            // The bug finder (run 276): a message without the talk bound the leader's button anyway (135 binding errors).
            try
            {
                foreach (var other in inbox.Items.Where(i => !i.HasTalk).Take(3).ToList()) { inbox.Selected = other; Settle(); }
            }
            finally { Avalonia.Logging.Logger.Sink = oldSink; }
            Assert.DoesNotContain(sink.Errors, e => e.Contains("Leader") || e.Contains("Talk"));
            inbox.Selected = inbox.Items.First(i => i.Message.Id == id); Settle();
            var item = inbox.Selected!;
            Assert.True(item.HasTalk);
            Assert.Equal($"Talk to {p.Name}", item.TalkHeading);
            Assert.Contains("/100", item.TalkMood);
            Assert.Equal(Talks.Available(p, true).Select(Talks.Label), item.TalkButtons.Select(b => b.Label));
            Assert.Equal($"Ask {q.LastName} to talk to him", item.LeaderButton!.Label);

            // The buttons are drawn: in the message panel, inside the window.
            var buttons = w.GetVisualDescendantsOf<Button>().Where(b => b.IsEffectivelyVisible).ToList();
            var ask = buttons.First(b => b.Content as string == item.TalkButtons[0].Label);
            Assert.True(ask.Bounds.Width > 0 && ask.TranslatePoint(new Avalonia.Point(0, 0), w)!.Value.X < 1280);

            // Talk to him from the message: the reply shows under the buttons, and the week's talk is used.
            item.TalkButtons.First(b => b.Label == Talks.Label(TalkTopic.AskWhatsWrong)).Command.Execute(null); Settle();
            item = inbox.Selected!;
            Assert.Equal(id, item.Message.Id);
            Assert.True(item.HasTalkReply);
            Assert.Contains(p.FirstName, item.TalkReply);
            Assert.All(item.TalkButtons, b => Assert.False(b.Command.CanExecute(null)));
            Assert.Contains("give it a week", item.TalkNote);

            // The leader's word still works (it doesn't use your talk), and its result comes back.
            Assert.True(item.LeaderButton!.Command.CanExecute(null));
            item.LeaderButton.Command.Execute(null); Settle();
            item = inbox.Selected!;
            Assert.Equal(id, item.Message.Id);
            Assert.Contains($"{q.Name} takes {p.FirstName} aside", item.TalkReply);
            Assert.Contains(inbox.Items, i => i.Title == $"{q.Name} spoke to {p.Name}");
            Assert.False(item.LeaderButton!.Command.CanExecute(null));
            Assert.Contains("can't be tried again", item.LeaderButton.Hint);

            if (Environment.GetEnvironmentVariable("HW_SHOTS") is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
                using var frame = w.CaptureRenderedFrame();
                frame?.Save(Path.Combine(dir, "run276-inbox-talk.png"));
            }

            // "Open the Squad page" lands on him.
            item.OpenSquadCommand!.Execute(null); Settle();
            var sq = Assert.IsType<SquadViewModel>(vm.CurrentPage);
            Assert.Same(p, sq.Selected?.Player);
        }
        finally
        {
            window?.Close();
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
        }
    }
}
