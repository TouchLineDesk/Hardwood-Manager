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
        Assert.Contains("likely to listen", s.LeaderTalkHint(p));
        Assert.Contains("doesn't use your weekly talk", s.LeaderTalkHint(p));
        double before = p.Morale;
        var r = s.AskLeaderToTalk(p);
        Assert.True(r.Positive);
        Assert.Equal(before + GameSession.LeaderLift, p.Morale);
        Assert.Equal(GameSession.LeaderBoostPrefix + q.Name, p.BoostReason);
        Assert.Equal($"{q.Name} spoke to {p.Name}", s.Inbox[0].Title);   // reported back
        Assert.Null(p.LastTalk);                                          // your own talk is still free
        Assert.Contains("has already spoken", s.LeaderTalkBlocked(p));
        Assert.Contains("has already spoken", s.AskLeaderToTalk(p).Reply);
        Assert.Equal(before + GameSession.LeaderLift, p.Morale);          // no second lift
    }

    [Fact]
    public void A_proud_player_wont_take_it_from_a_team_mate_and_nobody_qualifies_says_why()
    {
        var s = Miami();
        var (p, q) = Room(s, prof: 2, ego: 20, lead: 12);
        Assert.True(s.LeaderScore(q, p) < GameSession.LeaderLands);
        Assert.Contains("may not take it", s.LeaderTalkHint(p));
        double before = p.Morale;
        var r = s.AskLeaderToTalk(p);
        Assert.False(r.Positive);
        Assert.Equal(before, p.Morale);
        Assert.Contains("talk to him yourself", r.Reply);
        Assert.Contains("give it a week", s.LeaderTalkBlocked(p));       // no retrying the same day for a new message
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
            vm.Navigate("Inbox"); Settle();
            var inbox = (InboxViewModel)vm.CurrentPage!;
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
