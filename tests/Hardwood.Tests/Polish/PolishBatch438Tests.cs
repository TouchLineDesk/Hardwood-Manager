using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>The polish batch of Dec 14 (hunt 76): a player already in your league isn't "aiming higher" than it, and a Euro
/// Elite League club is a bigger stage (H587); a "winning team" pitch says it reads the program's recent results, not this
/// season's record (H585); a coach days into the job is told why nobody came to the visit weekend (H365); the Inbox list and
/// reader stack at big text (H573); the box score's table keeps its scroll bar shown (H552).</summary>
[Collection(SharedUiState.Name)]
public class PolishBatch438Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch438Tests(ITestOutputHelper o) => _out = o;

    private static GameSession Club(ulong seed, Func<Team, bool> pick)
    {
        var (_, world) = RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(seed, world.Competitions.SelectMany(c => c.Clubs).Concat(world.College?.Programs ?? new()).First(pick).Id,
            Path.Combine(Path.GetTempPath(), $"hw438-{Guid.NewGuid():N}.hwsave"));
    }

    /// <summary>H587: Žalgiris bidding for Rytas's best player read "aiming higher than the Lithuanian Basketball League".</summary>
    [Fact]
    public void A_player_in_your_own_league_isnt_aiming_higher_than_it()
    {
        var s = Club(31, t => t.FullName.Contains("Zalgiris") || t.FullName.Contains("Žalgiris"));
        var lg = s.HumanLeague!;
        double level = s.World.Levels[lg.Key];
        var rival = lg.Clubs.First(t => t != s.HumanTeam).Roster.OrderByDescending(p => p.CurrentAbility).First();
        rival.CurrentAbility = (int)level + 40;   // far above the league, as Rutkauskas read
        Assert.Equal(level, s.LeagueLevelOfPlayer(rival));
        Assert.Null(s.AimsHigher(rival));

        // A player from a stronger league that far above the LKL still aims higher, even counting the Euro Elite League's stage.
        var stronger = s.World.Competitions.Where(c => c.Profile.Kind == Hardwood.Core.World.CompetitionKind.Domestic && c != lg
                                                       && s.World.Levels.TryGetValue(c.Key, out var l) && l > level + 1)
            .SelectMany(c => c.Clubs).SelectMany(t => t.Roster).First(p => p.Age(s.Today) < 31);
        stronger.CurrentAbility = (int)level + 40;
        Assert.True(s.LeagueLevelOfPlayer(stronger) > level);
        _out.WriteLine(s.AimsHigher(stronger));
        Assert.Contains("aiming higher", s.AimsHigher(stronger));
        // Within the Elite lift (22 + 8 above the league), he'd come to a Euro Elite League club.
        bool elite = s.World.Competitions.Any(c => c.Profile.Key == Hardwood.Core.World.Competitions.Elite && c.Season.Participants.Contains(s.HumanTeam.Id));
        Assert.True(elite);
        stronger.CurrentAbility = (int)Math.Floor(level) + 27;
        Assert.Null(s.AimsHigher(stronger));
    }

    /// <summary>H585: "The pitch backfired: he cares about it, but you're losing" at 5-3 and 10-9.</summary>
    [Fact]
    public void A_winning_pitch_names_what_it_judges()
    {
        var s = Club(77, t => t.FullName.StartsWith("Appalachian State"));
        var c = s.TrailWorld!; var me = s.HumanTeam;
        int cls = c.RecruitingClass(s.Today);
        var board = c.BoardFor(cls);
        var (p, r) = c.ClassOf(cls).Select(x => (x, c.Recruits[x.Id])).First();
        c.Season.Elo[me.Id] = 1400;
        var low = c.TruthReason(RecruitPriority.Winning, me, p, r, board);
        c.Season.Elo[me.Id] = 1600;
        var high = c.TruthReason(RecruitPriority.Winning, me, p, r, board);
        c.Season.Elo[me.Id] = 1500;
        var mid = c.TruthReason(RecruitPriority.Winning, me, p, r, board);
        _out.WriteLine($"{low} | {high} | {mid}");
        Assert.Equal("the program hasn't been a winner lately", low);
        Assert.Contains("lately", high);
        Assert.Contains("recent results", mid);
        Assert.DoesNotContain("you're losing", low);
    }

    /// <summary>H365: Appalachian State's coach, two days into the job: "Nobody came: no senior with your offer had an
    /// official visit left. Offer scholarships before the visit weekend".</summary>
    [Fact]
    public void A_new_coachs_first_visit_weekend_says_why_nobody_came()
    {
        var s = Club(77, t => t.FullName.StartsWith("Appalachian State"));
        var c = s.TrailWorld!; var me = s.HumanTeam;
        int cls = c.RecruitingClass(s.Today);
        var day = CollegeWorld.RoadDay(RoadEvent.VisitWeekend, cls);
        foreach (var r in c.Recruits.Values.Where(r => r.CourtedBy == me.Id)) r.Offered = false;
        var fresh = c.RunRoad(me, RoadEvent.VisitWeekend, cls, day, day.AddDays(-2))!.Value;
        _out.WriteLine(fresh.Body);
        Assert.Contains("new here", fresh.Body);
        Assert.DoesNotContain("before the visit weekend", fresh.Body);

        // A coach who has been there a while gets the old advice.
        var c2 = Club(77, t => t.FullName.StartsWith("Appalachian State")).TrailWorld!;
        var me2 = c2.Programs.First(t => t.Id == me.Id);
        foreach (var r in c2.Recruits.Values.Where(r => r.CourtedBy == me2.Id)) r.Offered = false;
        var old = c2.RunRoad(me2, RoadEvent.VisitWeekend, cls, day, day.AddDays(-200))!.Value;
        Assert.Contains("before the visit weekend", old.Body);
    }

    /// <summary>H573: at 1280/130% with the assistant open the Inbox list was about 230 px and cut "Conferenc/e"; the list and
    /// the reader now stack. H552: the box score's table keeps its scroll bar shown.</summary>
    [AvaloniaFact]
    public void The_inbox_stacks_at_big_text_and_the_box_score_shows_its_scroll_bar()
    {
        var s = Club(2026, t => t.FullName.Contains("Boston"));
        for (int i = 0; i < 10; i++) s.AdvanceDay();
        var vm = new MainViewModel(); vm.AttachSession(s);
        var w = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
        w.Show();
        void Settle() { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); } }
        try
        {
            foreach (var (scale, stacked) in new[] { (1.3, true), (1.0, false) })
            {
                w.ApplyScale(scale); vm.Guide.On = true;
                vm.AfterTick(); vm.Navigate("Home"); vm.Navigate("Inbox"); Settle();
                var view = w.GetVisualDescendants().OfType<InboxView>().First();
                var list = view.FindControl<Border>("ListPanel")!; var reader = view.FindControl<Border>("ReaderPanel")!;
                _out.WriteLine($"{scale}: list {list.Bounds}, reader {reader.Bounds}");
                Assert.Equal(stacked, reader.Bounds.Top > list.Bounds.Bottom - 1);
                // Side by side at 100% the list stays as before (about 296 px with the assistant open); stacked it takes the page's width.
                Assert.True(list.Bounds.Width >= (stacked ? 400 : 290), $"list {list.Bounds.Width} px at {scale}");
                Assert.True(list.Bounds.Height > 100 && reader.Bounds.Height > 100, $"list {list.Bounds.Height}, reader {reader.Bounds.Height}");
                var cut = LayoutCheck.Scan(w).Where(p => p.ToString().Contains("[InboxView]")).ToList();
                foreach (var p in cut) _out.WriteLine(p.ToString());
                Assert.Empty(cut);
            }
            var game = s.MyGames().Last(g => g.Played && g.Result != null);
            vm.ShowBoxScore(game.Result!); Settle();
            var box = w.GetVisualDescendants().OfType<BoxScoreView>().First();
            Assert.False(box.FindControl<ScrollViewer>("TableScroll")!.AllowAutoHide);
        }
        finally { w.Close(); UiScale.Set(1.0); }
    }
}
