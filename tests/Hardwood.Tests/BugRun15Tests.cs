using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Bug run B15: what a college coach meets in his first month (H1083 to H1088).</summary>
[Collection(SharedUiState.Name)]
public class BugRun15Tests
{
    private static GameSession Career(string school, ulong seed = 2026)
    {
        var (pros, world) = RealWorldData.NewWorld(seed);
        return GameSession.NewGame(seed, world.College!.Programs.First(t => t.FullName.Contains(school)).Id, null);
    }

    /// <summary>H1083: before the first game the page was its title over nothing.</summary>
    [AvaloniaFact]
    public void March_Madness_says_when_it_starts()
    {
        var s = Career("Detroit Mercy");
        var vm = new MainViewModel(); var win = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
        try
        {
            win.Show(); vm.AttachSession(s); vm.Navigate("College"); Settle();
            var tabs = win.GetVisualDescendants().OfType<TabControl>().First(t => t.IsEffectivelyVisible);
            tabs.SelectedIndex = tabs.Items.OfType<TabItem>().ToList().FindIndex(i => i.Header as string == "March Madness"); Settle();
            Assert.Contains("Bracketology starts once the season does", Note()!.Text);
            // Once games are played his own Bracketology takes the page, and the note goes.
            while (!s.World.College!.Season.Games.Any(g => g.Played)) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
            vm.AfterTick(); vm.Navigate("Home"); vm.Navigate("College"); Settle();
            tabs = win.GetVisualDescendants().OfType<TabControl>().First(t => t.IsEffectivelyVisible);
            tabs.SelectedIndex = tabs.Items.OfType<TabItem>().ToList().FindIndex(i => i.Header as string == "March Madness"); Settle();
            Assert.Null(Note());
        }
        finally { win.Close(); }

        TextBlock? Note() => win.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Name == "MarchNote" && t.IsEffectivelyVisible);
        void Settle() { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); win.UpdateLayout(); } }
    }

    /// <summary>H1085 and H1086: a card under "the first 3 would pick you today, once they have your offer" doesn't say no, and a school he likes better
    /// never has the smaller chance.</summary>
    [Fact]
    public void Recruiting_agrees_with_itself()
    {
        var s = Career("Detroit Mercy");
        var c = s.TrailWorld!; var me = s.HumanTeam; int cls = c.RecruitingClass(s.Today);
        var board = c.BoardFor(cls); var ranks = c.PrestigeRanks();
        var (rows, willing) = c.BestFits(me, cls, board, 60);
        Assert.InRange(willing, 1, 59);
        int passed = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            var (p, r) = rows[i];
            string word = c.CardWord(me, p, r, board, c.LeaningTo(p, r, board), ranks);
            if (i < willing) Assert.DoesNotContain("Says no", word);
            if (word.Contains("with one you'd pass")) { passed++; Assert.True(i < willing); }
            var o = c.Outlook(me, p, r, s.Today, board);
            for (int k = 1; k < o.Schools.Count; k++)
                Assert.True(o.Schools[k].Chance <= o.Schools[k - 1].Chance, $"{p.Name}: {k + 1}. {o.Schools[k].Chance} over {o.Schools[k - 1].Chance}");
            Assert.Equal(1, o.Schools.Sum(x => x.Chance) + o.OthersChance, 6);
        }
        Assert.True(passed > 0);
    }

    /// <summary>H1084: a substitute's 4 points in 12 minutes aren't the side's best night.</summary>
    [Fact]
    public void The_best_of_the_beaten_side_played()
    {
        var (pros, _) = RealWorldData.NewWorld(5);
        int games = 0;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var (a, b) = (pros.Teams[(int)seed % 30], pros.Teams[((int)seed + 7) % 30]);
            var r = new GameSimulator().Simulate(a, b, pros.Rules, seed);
            var board = GameNightViewModel.FinalBoard(GameSessionFor(), r, null, new Dictionary<Player, int>());
            if (board.Notes.FirstOrDefault(n => n.Kicker.StartsWith("BEST FOR ")) is not { } note) continue;
            games++;
            var side = note.Kicker.EndsWith(r.Home.Team.Abbreviation) ? r.Home : r.Away;
            Assert.True(side.Lines.First(l => l.Player.Name == note.Head).Seconds * 2 >= side.Lines.Max(l => l.Seconds), $"{seed}: {note.Head} {note.Sub}");
        }
        Assert.True(games > 30);
    }
    private static GameSession? _pro;
    private static GameSession GameSessionFor() => _pro ??= GameSession.NewGame(5, RealWorldData.NewWorld(5).Item1.Teams[0].Id, null);

    /// <summary>H1089: the dressing room's letter counts the unhappy as Home, Squad and the assistant do.</summary>
    [Fact]
    public void The_dressing_room_counts_every_unhappy_man()
    {
        var s = Career("Oakland"); var me = s.HumanTeam;
        foreach (var p in me.Roster) p.Morale = 70;
        string Note() => Core.People.PeopleEngine.DressingRoomNote(me, 0.2, _ => null, new Finance(140_000_000, 1_100_000, 15, 13, 10_000_000), s.Today)!.Value.text;
        var best = me.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        best[0].Morale = best[1].Morale = 30;
        Assert.Contains(" are unhappy. ", Note());
        foreach (var p in best.Skip(2).Take(5)) p.Morale = 45;
        Assert.Contains(" are among 7 unhappy players. ", Note());
    }

    /// <summary>H1088: a visit weekend that nobody came to, and H1087 in the letter itself.</summary>
    [Fact]
    public void October_s_letters_fit_the_program()
    {
        var s = Career("Detroit Mercy");
        while (s.Today < new DateOnly(2026, 10, 28)) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        var preseason = s.Inbox.First(m => m.Title.StartsWith("Preseason:"));
        Assert.DoesNotContain("bubble team", preseason.Body); Assert.Contains("top half of the Horizon", preseason.Body);
        var visit = s.Inbox.Single(m => m.Title == "Official visit weekend: nobody came");
        Assert.Contains("Nobody came", visit.Body);
    }

    /// <summary>H1087: the bubble is for a team just outside the Top 25 (found by rule, not by name); further down it is a long way off.</summary>
    [Theory]
    [InlineData(26, 80, "bubble team")]
    [InlineData(81, 365, "a long way off")]
    public void The_bubble_is_for_teams_near_it(int from, int to, string words)
    {
        var (_, world) = RealWorldData.NewWorld(2026); var c = world.College!;
        var team = c.Programs.First(t =>
        {
            var conf = c.Active.FirstOrDefault(x => c.ConferencePoll(x.Key).Contains(t)); if (conf == null) return false;
            var poll = c.ConferencePoll(conf.Key); int place = poll.IndexOf(t) + 1;
            return c.Rank(t.Id) == null && c.PollPosition(t.Id) >= from && c.PollPosition(t.Id) <= to && place > Math.Max(2, poll.Count / 4) && place <= poll.Count / 2;
        });
        var s = Career(team.FullName);
        Assert.Contains(words, s.PreseasonBody(s.World.College!, new DateOnly(2026, 11, 2)));
    }
}
