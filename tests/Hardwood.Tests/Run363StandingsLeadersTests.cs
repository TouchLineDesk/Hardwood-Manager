using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Core.International;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 363 (queue item 12, `danny-pro-standings-mockup-dec5`, `danny-pro-leaders-mockup-dec5`): the pros' Standings, the
/// League leaders and the Awards race as drawn: every number against the game's own records, and every view fits.</summary>
[Collection(SharedUiState.Name)]
public class Run363StandingsLeadersTests
{
    private readonly ITestOutputHelper _out;
    public Run363StandingsLeadersTests(ITestOutputHelper o) => _out = o;

    [AvaloniaTheory]
    [InlineData("nba")]
    [InlineData("tier2")]
    [InlineData("tier5")]
    [InlineData("spain")]
    [InlineData("college")]
    public void The_pages_tell_the_truth_and_fit(string career)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run363-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var probe = GameSession.NewGame(363, 1, null);
            int id = career switch
            {
                "nba" => probe.League.Teams.First(t => t.City == "Boston").Id,
                "tier2" => probe.World[UsaPyramid.Tier2].Clubs[0].Id,
                "tier5" => probe.World[UsaPyramid.Tier5].Clubs[0].Id,
                "spain" => probe.World.Competitions.Where(c => c.Profile.Country == "Spain").SelectMany(c => c.Clubs).First(t => t.FullName.Contains("Real Madrid")).Id,
                _ => probe.World.College!.Programs.First(t => t.City == "Duke").Id,
            };
            var s = GameSession.NewGame(363, id, path);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            vm.LiveGames = false;

            All("first-day");
            while (s.Today < new DateOnly(s.League.Season + 1, 1, 20)) s.AdvanceDay();
            All("january");
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
            All("summer");

            void All(string when)
            {
                vm.AfterTick();
                if (career != "college")
                {
                    vm.Navigate("Standings");
                    var st = (StandingsViewModel)vm.CurrentPage!;
                    Assert.True(vm.Nav.First(n => n.Name == "Standings").IsActive);
                    foreach (var key in st.Tiers.Select((_, i) => i).ToList())
                    {
                        st.Tiers[key].Go.Execute(null);
                        foreach (var v in st.Views.Select(x => x.Label).ToList())
                        {
                            st.ShowView(v);
                            if (st.HasConferences) { st.Conferences[^1].Go.Execute(null); CheckTable(s, st, when); st.Conferences[0].Go.Execute(null); }
                            CheckTable(s, st, when);
                            Shot($"{when}-table{key}-{v}");
                        }
                        st.ShowView(StandingsViewModel.ByDivision);
                    }
                    st.ShowLeague(LeagueBook.HomeOf(s, s.HumanTeam)!.Key);
                    _out.WriteLine($"{career} {when}: {st.Headline}");
                }
                vm.Navigate("League Leaders");
                var lv = (LeadersViewModel)vm.CurrentPage!;
                lv.View = "Cards"; lv.Totals = false;
                CheckLeaders(s, lv);
                _out.WriteLine($"{career} {when}: {lv.Headline} | {string.Join(" | ", lv.Cards.Where(c => c.HasAny).Select(c => $"{c.Category} {c.TopName} {c.TopValue}"))}");
                Shot($"{when}-leaders");
                lv.Totals = true; CheckLeaders(s, lv); Shot($"{when}-totals"); lv.Totals = false;
                if (career == "college") { Assert.Equal(new[] { "Conference", "Top 25", "Leaders", "Bubble watch" }, lv.Tabs.Select(t => t.Label)); return; }   // run 518: the bubble board
                lv.Tabs[2].Go.Execute(null);
                var ar = Assert.IsType<AwardsRaceViewModel>(vm.CurrentPage);
                Assert.Equal(when != "first-day", ar.IsOpen);
                if (ar.IsOpen)
                {
                    Assert.All(ar.Races.Where(r => r.Tip == RaceCard.VoteTip), r => Assert.InRange(r.Rows.Count, r.Name.StartsWith("Rookie") ? 0 : 1, 10));
                    Assert.Equal(3, ar.Teams.Count); Assert.All(ar.Teams, t => Assert.Equal(5, t.Players.Count));
                    Assert.All(ar.Races.SelectMany(r => r.Rows), r => Assert.False(string.IsNullOrWhiteSpace(r.Reason)));
                    _out.WriteLine($"{career} {when}: {ar.Headline} {ar.When} | {string.Join(" | ", ar.Races.Select(r => $"{r.Name}: {string.Join(", ", r.Rows.Take(4).Select(x => $"{x.Name} {x.Value}"))}"))}");
                }
                Shot($"{when}-race");
            }

            void Shot(string name)
            {
                var w = window!;
                foreach (var (width, height, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.3) })
                {
                    w.Width = width; w.Height = height; UiScale.Set(scale);
                    for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); }
                    problems.AddRange(LayoutCheck.Scan(w).Select(p => $"{career} {name} {width}: {p}"));
                    if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir)
                    { Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Save(Path.Combine(dir, $"run363-{career}-{name}-{width}.png")); }
                }
            }
        }
        finally
        {
            UiScale.Set(1.0);
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            if (File.Exists(path)) File.Delete(path);
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems.Distinct().Take(60)));
    }

    private static void CheckTable(GameSession s, StandingsViewModel st, string when)
    {
        var book = LeagueBook.Get(s, st.LeagueKey)!;
        var table = book.Table().ToDictionary(r => r.Team);
        var rows = st.Groups.SelectMany(g => g.Rows).ToList();
        Assert.NotEmpty(rows);
        Assert.Equal(rows.Count, rows.Select(r => r.Team).Distinct().Count());
        foreach (var g in st.Groups) Assert.Equal(Enumerable.Range(1, g.Rows.Count), g.Rows.Select(r => r.Pos));
        foreach (var r in rows)
        {
            var b = table[r.Team];
            Assert.Equal((b.W, b.L), (r.W, r.L));
            int[] h = r.Home.Split('-').Select(int.Parse).ToArray(), a = r.Away.Split('-').Select(int.Parse).ToArray();
            Assert.Equal((r.W, r.L), (h[0] + a[0], h[1] + a[1]));
            Assert.Equal(Math.Min(5, r.W + r.L), r.Last5.Count);
            if (r.W + r.L > 0) Assert.StartsWith(r.Last5[^1].R, r.Streak);
            if (when == "first-day" && st.Groups.All(g => g.Rows.All(x => x.W + x.L == 0))) Assert.Equal("–", r.Zone.Text);   // H429
            Assert.False(string.IsNullOrWhiteSpace(r.Chip));
            Assert.Equal("", r.Tag);   // a first season: nobody came up in this career
        }
        if (st.LeagueKey == LeagueBook.NablKey) foreach (var r in rows) Assert.Equal($"{s.Standings[r.Team].HomeWins}-{s.Standings[r.Team].HomeLosses}", r.Home);
        // H463: after the promotion playoffs, nobody is still about to play one.
        if (when == "summer" && st.LeagueKey is LeagueBook.NablKey or UsaPyramid.Tier2 && s.Phase == SessionPhase.Offseason)
            Assert.DoesNotContain(rows, r => r.Zone.Text == "Promotion playoff");
    }

    private static void CheckLeaders(GameSession s, LeadersViewModel lv)
    {
        Assert.Equal(8, lv.Cards.Count);
        var stats = LeagueBook.Get(s, lv.LeagueKey)!.Stats().ToDictionary(x => x.PlayerId);
        foreach (var c in lv.Cards.Where(c => c.HasAny))
        {
            var top = stats[c.TopPlayer!.Id];
            if (c.Category == "Points") Assert.Equal(lv.Totals ? top.Pts.ToString() : LeaderCards.PerGame(top.Ppg), c.TopValue);
            if (c.Category == "Points" && lv.Totals) Assert.Equal(stats.Values.Where(x => x.G > 0).Max(x => x.Pts), top.Pts);
            if (c.Category == "3P%") Assert.True(top.Tpa >= top.G * 3 || lv.LeagueKey == LeagueBook.CollegeKey);
            Assert.All(c.Entries, e => Assert.InRange(e.Fill, 0, 100.001));
        }
    }

    [Fact]
    public void The_race_is_the_real_vote_and_survives_a_reload()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run363b-{Guid.NewGuid():N}.save");
        try
        {
            var s = GameSession.NewGame(364, 1, path);
            while (s.Today < new DateOnly(2027, 1, 20)) s.AdvanceDay();
            var a = s.AwardsRaceNow()!;
            Assert.Equal(DayOfWeek.Monday, a.AsOf!.Value.DayOfWeek);
            s.SaveNow();
            var b = GameSession.Load(path).AwardsRaceNow()!;
            Assert.Equal(a.Awards.MvpVoting, b.Awards.MvpVoting);
            Assert.Equal(a.Awards.DpoyVoting, b.Awards.DpoyVoting);
            Assert.Equal(a.Coaches.Select(c => c.Team.Id), b.Coaches.Select(c => c.Team.Id));

            // Over a full season the race is the vote itself: the same names and shares from the same dice.
            while (s.Schedule.Any(g => !s.Results.ContainsKey(g.Index))) s.AdvanceDay();
            Assert.All(s.League.Teams, t => Assert.Equal(AwardsEngine.FullSeason, s.Standings[t].Games));
            var race = new AwardsEngine(s.League, s.Standings, s.Stats, new Rng(5)).Race(s.League.Season);
            var vote = new AwardsEngine(s.League, s.Standings, s.Stats, new Rng(5)).EndOfSeason(s.League.Season, null);
            Assert.Equal(vote.MvpVoting, race.MvpVoting);
            Assert.Equal(vote.RoyVoting, race.RoyVoting);
            Assert.Equal(vote.DpoyVoting, race.DpoyVoting);
            Assert.Equal(vote.SixthManVoting, race.SixthManVoting);
            Assert.Equal(vote.CoachOfYearTeamId, race.CoachOfYearTeamId);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    /// <summary>Review: a summer held by your nation's tournament shows last season's table over next season's league. The vote
    /// stays the season's own, and the promotion playoffs read as finished. Then out of work: the pros' pages, with their tabs.</summary>
    [AvaloniaFact]
    public void A_held_summer_and_an_out_of_work_coach()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run363c-{Guid.NewGuid():N}.save");
        try
        {
            var s = GameSession.NewGame(31, 1, path);
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
            var vm = new MainViewModel();
            vm.AttachSession(s);
            var mvp = s.AwardsRaceNow()!;
            Assert.True(mvp.Final);
            // Whose player: the club of his last game, whatever his season line's first club.
            var last = s.LastClubs();
            int moved = s.Stats.Values.Count(x => last.TryGetValue(x.PlayerId, out int c) && c != x.TeamId);
            vm.Navigate("League Leaders");
            Assert.All(((LeadersViewModel)vm.CurrentPage!).Cards.SelectMany(c => c.Entries), e => Assert.Equal(last[e.Player!.Id], e.Team!.Id));
            while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 1200) s.AdvanceOffseason();
            var field = WorldCup.Play(s, 2027)!;
            var job = s.NationalJobState;
            job.Code = field.Teams[3].Code; job.Name = field.Teams[3].Name; job.Picks.Clear(); job.Setup = null; job.Games.Clear();
            (job.EventTwelves ??= new())["U192027"] = new(); // run 430: the U19 World Cup's call-up counts as named (this test holds the World Cup)
            s.AdvanceOffseason();
            Assert.True(s.InSummerTournament);
            Assert.True(s.ShowsLastSeason);
            Assert.Equal(mvp.Awards.MvpVoting, s.AwardsRaceNow()!.Awards.MvpVoting);
            // A reload in it keeps last season's lines (the league's own season has moved on, so they used to load empty).
            s.SaveNow();
            var back = GameSession.Load(path);
            Assert.Equal(s.Stats.OrderBy(x => x.Key).Select(x => (x.Key, x.Value.Games, x.Value.Points)), back.Stats.OrderBy(x => x.Key).Select(x => (x.Key, x.Value.Games, x.Value.Points)));
            // Every NBA coach can open every page in it (it crashed for a club with a promoted neighbour), and none is still going down.
            foreach (var nav in vm.Nav.Where(n => n.IsVisible).ToList()) vm.Navigate(nav.Name);
            Assert.False(s.GoingDown());
            vm.Navigate("Standings");
            var st = (StandingsViewModel)vm.CurrentPage!;
            st.ShowLeague(LeagueBook.NablKey); st.ShowView(StandingsViewModel.ByLeague);
            var fourth = st.Groups.SelectMany(g => g.Rows).Where(r => r.Place == 4).ToList();
            Assert.Equal(8, fourth.Count);
            Assert.All(fourth, r => Assert.Equal(s.League.Teams.Contains(r.Team) ? "Stayed up" : "Relegated", r.Zone.Text));
            _out.WriteLine($"moved in season: {moved}; {string.Join(", ", fourth.Select(r => $"{r.Team.Abbreviation} {r.Zone.Text}"))}");

            var probe = GameSession.NewGame(31, 1, null);
            var college = GameSession.NewGame(31, probe.World.College!.Programs[0].Id, null);
            college.Fire();
            vm.AttachSession(college);
            vm.Nav.First(n => n.Name == "Standings").Command!.Execute(null);
            var pro = Assert.IsType<StandingsViewModel>(vm.CurrentPage);
            Assert.True(pro.IsPro);
            Assert.Equal(new[] { "Table", "Leaders", "Awards race", "Playoff race", "Power rankings", "Season preview" }, pro.Tabs.Select(t => t.Label));   // runs 517, 531 and 534: the HSN boards (the preview: the season has not begun)
            Assert.DoesNotContain(pro.Groups.SelectMany(g => g.Rows), r => r.Mine);
            foreach (var tab in pro.Tabs) tab.Go.Execute(null);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
