using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>O1 (run 328, Danny's `danny-team-overview-tactics-dec4`, `claude/team-overview-tactics-design.md`): the Team page
/// opens on an Overview: record and streak with league ranks (PPG, Opp PPG, APG, RPG, payroll, budget room), the crest and
/// colours, the club's facts, four jerseys drawn in code, the club's court, the owner (or AD) as four bars, the numbers, the
/// awards, title seasons and retired numbers. View only; read from what the world records, nothing invented.</summary>
public class Run328TeamOverviewTests
{
    private readonly ITestOutputHelper _out;
    public Run328TeamOverviewTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void An_nba_clubs_overview_ranks_it_in_its_league_and_counts_its_history()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var boston = league.Teams.First(t => t.Abbreviation == "BOS");
        var s = GameSession.NewGame(2026, boston.Id, null);
        var me = s.HumanTeam;
        while (s.Today < new DateOnly(2026, 11, 20)) s.AdvanceDay();

        var o = TeamOverview.Build(s, me);
        Assert.Equal(new[] { "PPG", "Opp PPG", "APG", "RPG", "Payroll", "Budget room" }, o.Ranks.Select(r => r.Label));
        int clubs = s.League.Teams.Count;
        Assert.All(o.Ranks, r => Assert.InRange(r.Rank, 1, clubs));
        Assert.All(o.Ranks.Take(4), r => Assert.Equal(clubs, r.Of));
        Assert.Matches(@"^[WL]\d+$", o.Streak);
        var row = s.Standings.All().First(r => r.Team == me);
        Assert.Equal($"{row.Wins}-{row.Losses}", o.Record);
        // PPG is points for over games played, and its rank counts the clubs that scored more.
        var ppg = (double)row.PointsFor / (row.Wins + row.Losses);
        Assert.Equal(ppg.ToString("0.0"), o.Ranks[0].Value);
        int better = s.Standings.All().Count(r => r.Wins + r.Losses > 0 && (double)r.PointsFor / (r.Wins + r.Losses) > ppg + 1e-9);
        Assert.Equal(better + 1, o.Ranks[0].Rank);
        Assert.Contains(o.Info, x => x.Label == "Capacity" && x.Value == me.ArenaCapacity.ToString("N0"));   // no arena name invented (#O-c)
        Assert.Contains(o.Info, x => x.Label == "Division");
        Assert.Equal("Owner", o.BossTitle);
        Assert.Equal(4, o.Traits.Count);
        Assert.All(o.Traits, x => Assert.InRange(x.Value, 1, 20));
        Assert.Equal(me.Owner.Patience, o.Traits.Single(x => x.Label == "Patience").Value);
        Assert.Contains(o.Numbers, x => x == ("Championships", "0"));
        Assert.Empty(o.TitleSeasons);
        Assert.Equal(6, o.Awards.Count);
        Assert.All(o.Awards, a => Assert.Equal(0, a.Count));

        // A past season with this club as champion, its MVP and Finals MVP, and a retired number.
        var star = me.Roster.OrderByDescending(p => p.CurrentAbility).First();
        var other = s.League.Teams.First(t => t != me);
        s.League.History.Add(new SeasonSummary
        {
            Season = 2025, ChampionTeamId = me.Id, RunnerUpTeamId = other.Id, FinalsMvpPlayerId = star.Id,
            Records = new() { (me.Id, 61, 21), (other.Id, 50, 32) },
            Awards = new SeasonAwards { Season = 2025, MvpVoting = new() { new VoteLine(star.Id, star.Name, me.Abbreviation, 900, 0.9, "") } },
        });
        me.RetiredNumbers.Add(star.Id);
        o = TeamOverview.Build(s, me);
        Assert.Equal($"2025-26 · {Hardwood.Core.Names.Brand.Top}", Assert.Single(o.TitleSeasons));
        Assert.Contains(o.Numbers, x => x == ("Championships", "1"));
        Assert.Contains(o.Numbers, x => x == ("Finals", "1"));
        Assert.Contains(o.Numbers, x => x == ("Record", $"{61 + row.Wins}-{21 + row.Losses}"));
        Assert.Contains(o.Numbers, x => x == ("Seasons", "2"));
        Assert.Equal(star.Name, Assert.Single(o.Awards.Single(a => a.Name == "MVP").Winners).Winner);
        Assert.Equal(star.Name, Assert.Single(o.Awards.Single(a => a.Name == "Finals MVP").Winners).Winner);
        Assert.Equal(star.Name, Assert.Single(o.Retired).Name);
        // The runner-up's page counts the final, not a title.
        var ro = TeamOverview.Build(s, other);
        Assert.Contains(ro.Numbers, x => x == ("Finals", "1"));
        Assert.Contains(ro.Numbers, x => x == ("Championships", "0"));

        // A club abroad: no record of past tables, so the record is this season's; a title in its league's history counts.
        var abroad = s.World.Competitions.First(c => c.Profile.Kind == Hardwood.Core.World.CompetitionKind.Domestic && c.Plays
            && !Hardwood.Core.World.UsaPyramid.IsPyramid(c.Key));
        var club = abroad.Clubs[0];
        abroad.History.Add(new Hardwood.Core.World.ChampionRecord(2025, club.Id, abroad.Clubs[1].Id, club.FullName, abroad.Clubs[1].FullName));
        var ao = TeamOverview.Build(s, club);
        Assert.Contains(ao.Numbers, x => x.Label == "Record (this season)");
        Assert.DoesNotContain(ao.Numbers, x => x.Label == "Seasons");
        Assert.Equal($"2025-26 · {abroad.Profile.Name}", Assert.Single(ao.TitleSeasons));
        Assert.Empty(ao.Awards);   // no award records in leagues abroad: no dropdown, rather than empty categories
        _out.WriteLine($"{me.FullName} {o.Record} {o.Streak}: " + string.Join(" · ", o.Ranks.Select(r => $"{r.Label} {r.Value} {r.RankText}")));
    }

    [Fact]
    public void A_programs_overview_names_its_ad_conference_and_tournaments()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var vt = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
        var s = GameSession.NewGame(31, vt.Id, null);
        while (s.Today < new DateOnly(2026, 12, 10)) s.AdvanceDay();
        var o = TeamOverview.Build(s, s.HumanTeam);
        Assert.True(o.College);
        Assert.Equal("Athletic director", o.BossTitle);
        Assert.Contains(o.Info, x => x.Label == "Conference" && x.Value.Contains("Atlantic Coast"));
        Assert.Equal(new[] { "PPG", "Opp PPG", "APG", "RPG" }, o.Ranks.Select(r => r.Label));   // no payroll in college
        // The college table carries no points: PPG and Opp PPG come from the games played (a 0.0 "1st" before the fix).
        Assert.All(o.Ranks.Take(2), r => Assert.InRange(double.Parse(r.Value, System.Globalization.CultureInfo.InvariantCulture), 50, 110));
        Assert.All(o.Ranks, r => Assert.InRange(r.Rank, 1, r.Of));
        var past = s.World.College!.PastOf(s.HumanTeam);
        Assert.Contains(o.Numbers, x => x == ("NCAA tournaments", past.Appearances.ToString()));
        Assert.Contains(o.Numbers, x => x == ("Final Fours", past.FinalFours.ToString()));
        Assert.Equal(7, o.Awards.Count);
        // A page read changes nothing: the world's books and the club's money are as before.
        var cw = s.World.College!;
        var before = (cw.Awards.Count, cw.History.Count, s.League.History.Count, s.HumanTeam.Money.Balance, s.HumanTeam.Money.FanBase, s.Today, s.HumanTeam.Owner.Patience);
        TeamOverview.Build(s, s.HumanTeam);
        foreach (var t in cw.Programs.Take(20)) TeamOverview.Build(s, t);
        Assert.Equal(before, (cw.Awards.Count, cw.History.Count, s.League.History.Count, s.HumanTeam.Money.Balance, s.HumanTeam.Money.FanBase, s.Today, s.HumanTeam.Owner.Patience));
        // Title years are tournament years: Duke's 2015 title is the 2014-15 season (review: it read 2015-16).
        var duke = cw.Programs.First(t => t.City == "Duke");
        Assert.Contains("2014-15 · National champions", TeamOverview.Build(s, duke).TitleSeasons);
        Assert.DoesNotContain("2015-16 · National champions", TeamOverview.Build(s, duke).TitleSeasons);
    }

    [Theory]
    [InlineData("#F4F1EA", "#007A33", "#007A33")]   // light body, dark trim: the trim
    [InlineData("#007A33", "#BA9653", "#FFFFFF")]   // green body, gold trim too close: white
    [InlineData("#FDB927", "#552583", "#552583")]
    public void A_jerseys_lettering_reads_on_its_body(string body, string trim, string ink)
        => Assert.Equal(Avalonia.Media.Color.Parse(ink), JerseyMark.InkOn(Avalonia.Media.Color.Parse(body), Avalonia.Media.Color.Parse(trim)));
}

/// <summary>O1 on screen: the Overview is the first tab, with four jerseys and the court drawn.</summary>
[Collection(SharedUiState.Name)]
public class Run328TeamOverviewUiTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_team_page_opens_on_the_overview()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run328-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            start.SelectedTeam = start.Teams[0];
            start.NewGame();
            var s = vm.Session!;
            while (s.Today < new DateOnly(2026, 11, 20)) s.AdvanceDay();
            vm.AfterTick();
            void Settle() { for (int i = 0; i < 3; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
            void Snap(string name) { if (dir != null) { Settle(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name)); } }

            var other = s.League.Teams.First(t => t != s.HumanTeam && t.Roster.Count > 0);
            vm.ShowTeam(other); Settle();
            var page = Assert.IsType<TeamViewModel>(vm.CurrentPage);
            Assert.Equal(0, page.SelectedTab);
            var view = window.GetVisualDescendants().OfType<TeamView>().First(v => v.DataContext == page && v.IsEffectivelyVisible);
            // Run 362: the drawn tab strip replaced the TabControl, and the jerseys and the floor moved to Club identity.
            var tabs = view.GetVisualDescendants().OfType<ItemsControl>().Single(t => t.Name == "TeamTabStrip");
            Assert.Equal("Overview", ((IReadOnlyList<ViewTab>)tabs.ItemsSource!)[0].Label);
            page.SelectedTab = 3; Settle();
            var jerseys = view.GetVisualDescendants().OfType<JerseyMark>().Where(j => j.IsEffectivelyVisible).ToList();
            Assert.Equal(4, jerseys.Count);
            Assert.Equal(Avalonia.Media.Color.Parse(other.PrimaryColor), jerseys[1].Body);   // the away jersey in the club's colour
            var court = view.GetVisualDescendants().OfType<MatchCourt>().Single(c => c.Name == "OverviewCourt");
            Assert.True(court.IsEffectivelyVisible && court.Bounds.Width > 200 && court.Bounds.Height > 100);
            Assert.Same(other, court.Dress!.CrestTeam);
            Assert.Equal(7, page.OverviewChips.Count);   // the record and six ranks
            Assert.Contains(page.OverviewChips, c => c.Label == "PPG" && c.Sub.Contains(" of "));
            Assert.NotNull(page.SelectedAward);
            Snap("run328-team-overview-1480.png");
            window.Width = 1280; window.Height = 800; window.ApplyScale(1.3); Settle();
            Snap("run328-team-overview-1280-130.png");
            window.ApplyScale(1.0); window.Width = 1480; window.Height = 900; Settle();

            // The roster is one tab along; run 70's cards are one pick away.
            page.SelectedTab = 1; page.RosterView = "Cards"; Settle();
            Assert.True(view.GetVisualDescendants().OfType<ScrollViewer>().Single(x => x.Name == "TeamRosterCards").IsEffectivelyVisible);
            Assert.Null(MatchCourt.LastRenderError);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
