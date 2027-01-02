using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Bug run B17: what a new coach in the NBA, a lower tier or abroad meets in his first weeks.</summary>
[Collection(SharedUiState.Name)]
public class BugRun17Tests
{
    private static GameSession Career(string club)
    {
        var (nba, world) = RealWorldData.NewWorld(2026);
        var t = nba.Teams.Concat(world.Competitions.SelectMany(c => c.Clubs)).Concat(world.College!.Programs).First(x => x.FullName == club);
        return GameSession.NewGame(2026, t.Id, null);
    }

    private static MainViewModel Shell(GameSession s) { var vm = new MainViewModel(); vm.AttachSession(s); return vm; }

    /// <summary>H1106: Leagues, Schedule &amp; results was an empty table until the first game, under "Regular season".</summary>
    [AvaloniaTheory]
    [InlineData("Denver Nuggets")]
    [InlineData("Real Madrid")]
    [InlineData("Duke Blue Devils")]
    public void A_league_that_has_not_started_shows_what_is_coming(string club)
    {
        var s = Career(club); var page = new WorldViewModel(Shell(s)); page.Refresh();
        Assert.Contains("· Opens ", page.Heading); Assert.DoesNotContain("Regular season", page.Heading);
        Assert.Equal("Coming up", page.GameFilter); Assert.NotEmpty(page.Games); Assert.Equal("", page.GamesNote);
        page.GameFilter = "Results";
        Assert.Empty(page.Games); Assert.StartsWith("No games played yet", page.GamesNote);
        page.Refresh(); Assert.Equal("Results", page.GameFilter);   // his own choice stays

        while (s.MyRecord.Games == 0) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        page = new WorldViewModel(Shell(s)); page.Refresh();
        Assert.DoesNotContain("Opens", page.Heading); Assert.Equal("Results", page.GameFilter); Assert.NotEmpty(page.Games);
    }

    /// <summary>H1107: "ESP" and "EEL" for the Liga ACB and the EuroLeague where the table's league chips are short.</summary>
    [AvaloniaFact]
    public void The_leagues_go_by_names_people_know()
    {
        var s = Career("Real Madrid"); var page = new StandingsViewModel(Shell(s)); page.Refresh(); page.Compact = true;
        Assert.Equal(new[] { "ACB", "EuroLeague" }, page.Tiers.Take(2).Select(t => t.Label));
        var all = s.World.Competitions.Select(c => WorldLeagues.ShortAlone(c.Profile)).ToList();
        Assert.Empty(all.Intersect(new[] { "ESP", "EEL", "TUR", "AUS", "CPL", "ECC", "ACC" }));
        Assert.Equal(all.Count, all.Append("NBL").Distinct().Count() - (all.Contains("NBL") ? 0 : 1));
    }

    /// <summary>H1110: every real arena had a made-up age ("18 years old" for one opened in 1999). One built in the career has a real one.</summary>
    [Fact]
    public void A_real_arena_has_no_made_up_age()
    {
        Assert.Equal("good for about 12 more years", BoardViewModel.ArenaAge(new ClubFacilities { ArenaYears = Franchise.ArenaLife - 12 }));
        Assert.Equal("good for about 1 more year", BoardViewModel.ArenaAge(new ClubFacilities { ArenaYears = Franchise.ArenaLife - 1 }));
        Assert.Equal("due for a new one", BoardViewModel.ArenaAge(new ClubFacilities { ArenaYears = Franchise.ArenaLife }));
        Assert.Equal("brand new", BoardViewModel.ArenaAge(new ClubFacilities { ArenasBuilt = 1, ArenaYears = 1 }));
        Assert.Equal("3 years old", BoardViewModel.ArenaAge(new ClubFacilities { ArenasBuilt = 1, ArenaYears = 4 }));
    }

    /// <summary>H1112 and H1114: a club abroad has no All-Stars of its own, and the board counts league games only.</summary>
    [AvaloniaFact]
    public void A_club_abroad_reads_its_own_words()
    {
        var s = Career("Real Madrid"); var vm = Shell(s);
        var awards = new AwardsViewModel(vm); awards.Refresh();
        Assert.StartsWith("NBA awards", awards.Summary); Assert.DoesNotContain("This career's", awards.EmptyNote);
        var board = new BoardViewModel(vm); board.Refresh();
        Assert.Contains("after five league games", board.BoardLine);
        var nba = Career("Denver Nuggets"); vm = Shell(nba);
        awards = new AwardsViewModel(vm); awards.Refresh(); Assert.StartsWith("Awards are voted", awards.Summary); Assert.EndsWith("after the regular season.", awards.EmptyNote);
        board = new BoardViewModel(vm); board.Refresh(); Assert.Contains("after five games.", board.BoardLine);
    }

    /// <summary>H1111 and H1113: a bare install isn't missing anything, and the next game's two buttons have their words in the middle.</summary>
    [AvaloniaFact]
    public void The_start_screen_and_home()
    {
        Assert.DoesNotContain(new StartViewModel(new MainViewModel()).Packs, p => p.Value.Contains("not installed"));
        var vm = Shell(Career("Denver Nuggets")); var win = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; win.Show();
        try
        {
            vm.Navigate("Home"); for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); win.UpdateLayout(); }
            foreach (var words in new[] { "Game plan", "Pre-game show" })
            {
                var b = win.GetVisualDescendants().OfType<Button>().Single(x => x.Content as string == words && x.IsEffectivelyVisible);
                var t = b.GetVisualDescendants().OfType<TextBlock>().Single(); var at = t.TranslatePoint(default, b)!.Value;
                Assert.InRange(at.Y + t.Bounds.Height / 2 - b.Bounds.Height / 2, -1.5, 1.5);
            }
        }
        finally { win.Close(); }
    }

    /// <summary>H1115: "Make the playoffs, whatever it takes" was ticked as "Being done" before the first game.</summary>
    [AvaloniaFact]
    public void A_wish_waits_for_the_first_game()
    {
        var s = Career("Houston FC"); Assert.Contains(Hardwood.Core.Jobs.Demand.MakePlayoffs, s.Job.Current!.Demands);
        DemandRow Row() { var b = new BoardViewModel(Shell(s)); b.Refresh(); return b.Demands.Single(d => d.Text.StartsWith("Make the playoffs")); }
        Assert.Equal(("·", "Not started"), (Row().Tick, Row().State));
        while (s.MyRecord.Games == 0) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        Assert.Equal(s.MyRecord.Wins > 0 ? "Being done" : "Not yet", Row().State);
    }

    /// <summary>H1116: after a win the assistant's reasons were partly the other side's.</summary>
    [Fact]
    public void The_reasons_for_a_result_all_point_its_way()
    {
        var (nba, _) = RealWorldData.NewWorld(2026); int wins = 0, losses = 0;
        for (int i = 0; i < 12; i++)
        {
            var r = new Hardwood.Core.Engine.GameSimulator().Simulate(nba.Teams[2 * i], nba.Teams[2 * i + 1], Hardwood.Core.Model.Rules.Nba, (ulong)(900 + i), false, null);
            var (w, l) = r.Home.Points > r.Away.Points ? (r.Home, r.Away) : (r.Away, r.Home);
            var won = Hardwood.Core.Guide.Assistant.Factors(w, l, true, live: false); var lost = Hardwood.Core.Guide.Assistant.Factors(l, w, false, live: false);
            Assert.NotEmpty(won); Assert.NotEmpty(lost);
            if (lost.Any(x => x.StartsWith("They ") || x.StartsWith("Their ") || x.StartsWith("Turnovers: we gave"))) { losses++; Assert.DoesNotContain(lost, x => x.StartsWith("We ") || x.StartsWith("The bench") || x.StartsWith("Shooting")); }
            if (won.Any(x => x.StartsWith("We ") || x.StartsWith("The bench") || x.StartsWith("Shooting") || x.Contains("carried us") || x.Contains("went our way"))) { wins++; Assert.DoesNotContain(won, x => x.StartsWith("They ") || x.StartsWith("Their ") || x.StartsWith("Turnovers: we gave")); }
        }
        Assert.True(wins > 6 && losses > 6, $"{wins}, {losses}");
    }

    /// <summary>H1109: "2 hurt: Illness, back Oct 28 · High ankle sprain, back Jan 1" didn't say who.</summary>
    [AvaloniaFact]
    public void Two_hurt_men_are_named()
    {
        var s = Career("Denver Nuggets");
        while (s.MyRecord.Games == 0) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        var g = s.MyGames().Last(x => x.Result != null).Result!; var mine = g.Home.Team == s.HumanTeam ? g.Home : g.Away;
        g.Injuries.Clear(); var men = mine.Lines.Take(3).Select(l => l.Player).ToList();
        string Tile() => new BoxScoreViewModel(Shell(s), g).AfterTiles.Single(t => t.Label == "INJURIES").Sub;
        Injury Hurt(int days) => new() { Name = "Ankle sprain", Occurred = new(2026, 10, 21), ReturnDate = new DateOnly(2026, 10, 21).AddDays(days) };
        g.Injuries.Add((men[0], Hurt(5))); Assert.Equal("Ankle sprain, back Oct 26", Tile());
        g.Injuries.Add((men[1], Hurt(7))); Assert.Equal($"{men[0].LastName}, Oct 26\n{men[1].LastName}, Oct 28", Tile());
        g.Injuries.Add((men[2], Hurt(9))); Assert.Equal($"{men[0].LastName}, Oct 26\n{men[1].LastName}, Oct 28", Tile());
    }

    /// <summary>H1106: an empty "Coming up" between two playoff rounds isn't the end of the season, and another league has its own start.</summary>
    [AvaloniaFact]
    public void The_list_follows_the_league_and_the_playoffs()
    {
        var s = Career("Real Madrid");
        while (s.MyRecord.Games == 0) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        var page = new WorldViewModel(Shell(s)); page.Refresh(); Assert.Equal("Results", page.GameFilter);
        page.Region = "USA"; page.Selected = page.Competitions.First(c => c.Key == LeagueBook.NablKey);   // the NBA opens in October
        Assert.Equal("Coming up", page.GameFilter); Assert.NotEmpty(page.Games); Assert.Contains("· Opens Oct ", page.Heading);
        s.Schedule.Clear();
        page.Refresh(); Assert.StartsWith("Nothing drawn at the moment", page.GamesNote);
    }
}
