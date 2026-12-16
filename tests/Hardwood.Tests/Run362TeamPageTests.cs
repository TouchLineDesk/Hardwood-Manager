using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 362 (queue item 11, `danny-team-page-mockup-dec5`, `danny-pages-both-worlds-dec5`): the Team page as drawn — the club
/// banner, Overview, Roster, Legacy and Club identity — for your own club and for another, in college, the NBA and abroad.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run362TeamPageTests
{
    private readonly ITestOutputHelper _out;
    public Run362TeamPageTests(ITestOutputHelper o) => _out = o;

    [AvaloniaTheory]
    [InlineData("College basketball", "Duke")]
    [InlineData(null, "Boston")]
    [InlineData("ACB", "")]
    public void The_team_page_tells_the_truth_and_fits(string? league, string city)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run362-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        string who = city.Length > 0 ? city : league!;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "362";
            if (league != null) start.PlayLeague = start.PlayLeagues.First(l => l.Contains(league));
            start.SelectedTeam = city.Length > 0 ? start.Teams.First(t => t.Team.City == city) : start.Teams[0];
            start.NewGame();
            var s = vm.Session!;
            var mine = s.HumanTeam;
            var other = (LeagueBook.HomeOf(s, mine)?.Teams ?? (IReadOnlyList<Team>)s.League.Teams).First(t => t != mine && t.Roster.Count > 0);

            All("first-day");
            while (s.Today < new DateOnly(s.League.Season + 1, 1, 20)) s.AdvanceDay();
            All("january");
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
            All("summer");

            void All(string when)
            {
                vm.AfterTick();
                foreach (var t in new[] { mine, other })
                {
                    vm.Navigate("Home");
                    vm.ShowTeam(t);
                    var page = (TeamViewModel)vm.CurrentPage!;
                    Check(page, t, when);
                    for (int tab = 0; tab < 4; tab++) { page.SelectedTab = tab; Shot($"{when}-{(t == mine ? "mine" : "other")}-tab{tab}"); }
                    // Run 70's cards and the full table are still one pick away.
                    page.SelectedTab = 1;
                    foreach (var v in page.RosterViews) { page.RosterView = v; Shot($"{when}-{(t == mine ? "mine" : "other")}-roster-{v.Replace(' ', '-')}"); }
                    page.RosterView = "Full table";
                    page.RosterView = page.RosterViews[0];
                    page.SelectedTab = 0;
                }
            }

            void Check(TeamViewModel page, Team t, string when)
            {
                var home = LeagueBook.HomeOf(s, t);
                var table = home?.Table() ?? new List<BookTableRow>();
                var row = table.FirstOrDefault(r => r.Team == t);

                // The banner's record is the table's, never a total of its own (run 361's lesson).
                Assert.Equal(row == null ? "0-0" : $"{row.W}-{row.L}", page.BigRecord);
                Assert.True(page.Form.Count <= 10);
                Assert.All(page.TraitChips, c => Assert.False(string.IsNullOrWhiteSpace(c)));

                // The six tiles, and the home and away records that add up to the season's.
                Assert.InRange(page.Tiles.Count, 4, 6);
                Assert.Contains(page.Tiles, x => x.Label == "RECORD" && x.Value == page.BigRecord);
                var seats = Assert.Single(page.Tiles.Where(x => x.Label == "SEATS"));
                // Run 455 (fan culture): your own club's tile is the average crowd of its league home nights, out of the seats.
                var nights = t == s.HumanTeam ? s.FanNights() : new List<FanNight>();
                if (nights.Count > 0)
                {
                    Assert.Equal($"{(int)Math.Round(nights.Average(n => n.Crowd) / 10.0) * 10:N0}", seats.Value);
                    Assert.Contains($"of {t.ArenaCapacity:N0}", seats.Note);
                }
                else
                {
                    Assert.Equal($"{t.ArenaCapacity:N0}", seats.Value);
                    Assert.Contains("support", seats.Note);
                }
                var homeTile = Assert.Single(page.Tiles.Where(x => x.Label == "HOME"));
                if (row is { G: > 0 } && homeTile.Value != "-")
                {
                    // Home, away and neutral add up to the record above them, whatever the competition mix.
                    var (hw, hl) = Split(homeTile.Value);
                    var bits = homeTile.Note.Split(" · ");
                    var (aw, al) = bits[0].StartsWith("away ") ? Split(bits[0][5..]) : (0, 0);
                    var (nw, nl) = bits.Length > 1 && bits[1].StartsWith("neutral ") ? Split(bits[1][8..]) : (0, 0);
                    Assert.Equal(row.W, hw + aw + nw);
                    Assert.Equal(row.L, hl + al + nl);
                    _out.WriteLine($"{who} {when} {t.Abbreviation}: {row.W}-{row.L} = home {homeTile.Value} + {homeTile.Note}");
                }

                // Every rank is a real rank in this league, and every bar's fill follows it.
                foreach (var b in page.RankBars)
                {
                    int rank = int.Parse(new string(b.Rank.TakeWhile(char.IsDigit).ToArray()));
                    Assert.InRange(rank, 1, Math.Max(1, table.Count));
                    Assert.InRange(b.Fill, 0, 100);
                    Assert.NotEqual("0.0", b.Value);   // the college table carries no points: they are added up from the games
                }
                if (page.RankBars.Count > 0 && row is { G: > 0 })
                {
                    // Not every club can be first, and the page says how many clubs it is ranking.
                    Assert.Matches(@"LEAGUE RANK OF \d+", page.RanksHead);
                    int of = int.Parse(new string(page.RanksHead.Where(char.IsDigit).ToArray()));
                    Assert.InRange(of, 2, table.Count);
                }
                // THE CORE is the top of the roster by minutes, and the roster table holds every man.
                Assert.Equal(Math.Min(6, t.Roster.Count), page.Core.Count);
                Assert.Equal(t.Roster.Count, page.RosterRows.Count);
                Assert.All(page.RosterRows, r => Assert.Contains(r.Player, t.Roster));
                Assert.All(page.Core, c => Assert.Contains(c.Player, t.Roster));
                Assert.Equal(page.RosterRows.Take(page.Core.Count).Select(r => r.Player), page.Core.Select(c => c.Player));

                // The rafters hold a banner only for a title or a final the records keep.
                int titles = s.League.History.Count(h => h.ChampionTeamId == t.Id)
                    + s.World.Competitions.Sum(c => c.History.Count(h => h.ChampionId == t.Id))
                    + (s.IsCollegeProgram(t) && s.World.College is { } cw ? cw.PastOf(t).Titles : 0);
                // Run 371 (H391, H502): the titles from before the career hang too, the older ones as one "+N" banner.
                int before = page.Book.FirstOrDefault(b => b.Key == "Championships before it") is { } old ? int.Parse(old.Value) : 0;
                Assert.Equal(titles + before, page.Banners2.Where(b => b.Won).Sum(b => b.Year[0] == '+' ? int.Parse(b.Year[1..]) : 1));
                Assert.All(page.Banners2, b => Assert.False(string.IsNullOrWhiteSpace(b.Label)));
                Assert.Contains(page.Book, b => b.Key is "Record" or "Record (this season)");
                Assert.Contains(page.Book, b => b.Key.StartsWith("Retired"));
                Assert.NotEqual("", page.BookNote);

                // Season by season: the record of each past season is the one the records hold.
                if (!s.IsCollegeProgram(t))
                    foreach (var h in s.League.History)
                        foreach (var (tid, w, l) in h.Records.Where(x => x.teamId == t.Id))
                            Assert.Contains(page.SeasonLines, x => x.Record == $"{w}-{l}");
                Assert.All(page.SeasonLines, x => Assert.InRange(x.Fill, 0, 100));
                Assert.True(page.SeasonLines.Count(x => x.Now) <= 1);

                // Club identity: the kits, the colours and the floor.
                Assert.Equal(4, page.Kits.Count);
                Assert.Single(page.Kits.Where(k => k.On));
                Assert.StartsWith("Wearing: ", page.CourtNote);
                Assert.Equal(2, page.ColourSwatches.Count);
                page.Kits[^1].Pick.Execute(null);
                Assert.Contains(page.Kits[^1].Label, page.CourtNote);
                page.Kits[0].Pick.Execute(null);
            }

            static (int, int) Split(string record)
            {
                var bits = record.Split('-');
                return (int.Parse(bits[0]), int.Parse(bits[1]));
            }

            void Shot(string name)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{who} {name} {w} | {p}");
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                    {
                        Directory.CreateDirectory(shots);
                        using var frame = window.CaptureRenderedFrame();
                        frame?.Save(Path.Combine(shots, $"run362-{who}-{name}-{w}.png"));
                    }
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900;
            }
        }
        finally
        {
            UiScale.Set(1.0);
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
        foreach (var p in problems) _out.WriteLine("PROBLEM " + p);
        Assert.Empty(problems);
    }
}
