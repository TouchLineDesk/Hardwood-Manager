using Avalonia.Headless.XUnit;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Bug run B12, a confirming run: what the old fixes had left (H885 on the Program page, H954's last letters) and H1069.</summary>
[Collection(SharedUiState.Name)]
public class BugRun12Tests
{
    private static BoardViewModel Board(GameSession s) { var vm = new MainViewModel(); vm.AttachSession(s); var b = new BoardViewModel(vm); b.Refresh(); return b; }

    /// <summary>H885: Providence, 10-20 with a final warning, read "Critical · ▲9 since the last step" on the Program page.</summary>
    [AvaloniaFact]
    public void A_final_warning_is_not_a_rise_on_the_program_page()
    {
        var (_, world) = RealWorldData.NewWorld(77);
        var s = GameSession.NewGame(77, world.College!.Programs.First(t => t.City == "Providence").Id, savePath: null);
        s.Job.History.Add(new(s.Today, 11)); s.Job.History.Add(new(s.Today, 13)); s.Job.Confidence = 20; s.Job.Current!.Achieved = s.Job.Current.Goal;
        ProgramViewModel Program() { var vm = new MainViewModel(); vm.AttachSession(s); var p = new ProgramViewModel(vm); p.Refresh(); return p; }
        Assert.StartsWith("▲7 since the last step", Program().ApprovalSub);   // from the last week, not the week before it
        s.Job.WarnedSeason = s.League.Season;
        Assert.StartsWith("Final warning · ", Program().ApprovalSub);
        // In the season the last week is today's number: the step before it is the one to compare with.
        s.Job.WarnedSeason = 0; s.Job.Current.Achieved = null; s.Job.Confidence = 13;
        Assert.StartsWith("▲2 since the last step", Program().ApprovalSub);
        // A review that moved nothing isn't last week's step, and a new season doesn't open with last spring's.
        s.Job.Current.Achieved = s.Job.Current.Goal; Assert.DoesNotContain("since the last step", Program().ApprovalSub);
        s.Job.Current.Achieved = null; s.Job.Confidence = 20; s.Job.WarnedSeason = s.League.Season - 1; s.Job.History.Clear();
        s.Job.History.Add(new(s.Today.AddMonths(-8), 11)); s.Job.History.Add(new(s.Today.AddMonths(-7), 13));
        Assert.DoesNotContain("since the last step", Program().ApprovalSub);
    }

    /// <summary>H954: "a wage budget of $10.3M (in NBA G League they'd have been ...)".</summary>
    [Fact]
    public void A_move_names_the_league_with_its_the()
    {
        var (_, world) = RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, world[UsaPyramid.Tier3].Clubs[0].Id, savePath: null);
        Assert.Contains("(in the NBA G League they'd have been", s.MoveMoneyLine(false, 20_000_000, 9_000_000, "NBA G League"));
    }

    /// <summary>H1069: Zalgiris at 4-1 read "0–31 Under pressure: sack zone", "31–35 Under pressure" and "35–50 Under pressure" under one bar.</summary>
    [AvaloniaFact]
    public void The_bar_names_each_band_once()
    {
        var (_, world) = RealWorldData.NewWorld(402);
        var s = GameSession.NewGame(402, world.Clubs.First(t => t.City == "Kaunas").Id, savePath: null);
        s.Job.LastSeasonWinning = true;
        var winning = Board(s);
        Assert.Equal(4, winning.ZoneKeys.Count);
        Assert.EndsWith("Under pressure: sack zone", winning.ZoneKeys[0].Text); Assert.EndsWith("–50 Under pressure", winning.ZoneKeys[1].Text); Assert.Equal(winning.HsArcs[1].Tip, winning.HsArcs[2].Tip);
        Assert.Equal(100, winning.ZoneParts.Sum(p => p.Value));
        s.Job.LastSeasonWinning = false;
        var losing = Board(s);
        Assert.Equal(5, losing.ZoneKeys.Count); Assert.EndsWith("–35 Critical", losing.ZoneKeys[1].Text); Assert.Equal("35–50 Under pressure", losing.ZoneKeys[2].Text);
    }

    /// <summary>H1070: Cincinnati City, first at the tip and beaten: "The City lose top spot in the National Road".</summary>
    [Fact]
    public void A_club_style_name_takes_no_article()
    {
        var (_, world) = RealWorldData.NewWorld(5);
        var clubs = world[UsaPyramid.Tier5].Clubs;
        var city = clubs.First(t => t.Name is "City" or "United" or "Athletic"); var other = clubs.First(t => Team.TakesArticle(t.Name) && t.City != city.City);
        var s = GameSession.NewGame(5, city.Id, savePath: null);
        Assert.Equal(city.Name, s.The(city, other)); Assert.Equal($"the {other.Name}", s.The(other, city));
    }
}
