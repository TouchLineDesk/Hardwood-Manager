using Avalonia.Headless;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.LeagueSeason;

/// <summary>
/// Run 473 (USA depth plan L1, part 2; critic K80): every US league keeps its seasons. When a league crowns its champion it keeps
/// the best record, the MVP and the leaders; at the end of the summer, who went up and who went down. History shows any US
/// league's champions (with their MVPs and the ups and downs) and its records book, opening on your own league; the Almanac of a
/// coach outside the NBA leads with his league's season.
/// </summary>
[Collection(SharedUiState.Name)]   // the page test swaps AppSettings, app-wide state
public class LeagueHistoryTests
{
    private readonly ITestOutputHelper _out;
    public LeagueHistoryTests(ITestOutputHelper output) => _out = output;

    private static GameSession Career(ulong seed, string key, string? path = null)
    {
        var world = GameSession.NewGame(seed, humanTeamId: 1, savePath: null).World;
        var club = world.Competitions.First(c => c.Key == key).Clubs.OrderBy(t => t.Id).First();
        return GameSession.NewGame(seed, club.Id, path);
    }

    /// <summary>Day by day (and the summer's steps, which move by themselves only when pressed) until <paramref name="done"/>.</summary>
    private static void Until(GameSession s, Func<bool> done, DateOnly by)
    {
        int guard = 0;
        while (!done() && s.Today < by && guard++ < 2000) { if (s.Phase == SessionPhase.Offseason && s.Today.Month >= 7) s.AdvanceOffseason(); else s.AdvanceDay(); }
    }

    [Fact]
    public void A_tier_keeps_its_season_its_ups_and_downs_and_the_almanac_leads_with_it_across_a_reload()
    {
        string dir = Path.Combine(Path.GetTempPath(), "hw-l1b-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "l1b.hwsave");
        try
        {
            var s = Career(31, UsaPyramid.Tier3, path);
            var c = s.World.Competitions.First(x => x.Key == UsaPyramid.Tier3);
            string league = c.Profile.Name;
            Until(s, () => c.History.Count > 0, new DateOnly(2027, 7, 1));
            var rec = Assert.Single(c.History);
            var book = Assert.IsType<LeagueSeasonBook>(rec.Book);
            _out.WriteLine($"{league} {rec.Season}: {rec.ChampionName} over {rec.RunnerUpName}; best {book.BestName} {book.BestWins}-{book.BestLosses}; MVP {book.Mvp?.Name} ({book.Mvp?.Club}) {book.MvpLine}");
            foreach (var l in book.Leaders) _out.WriteLine($"   {l.Stat}: {l.Name} ({l.Club}) {l.Value:F1} in {l.Games}");
            Assert.True(book.HasBest);
            Assert.Equal(c.Season.Table()[0].TeamId, book.BestId);
            Assert.NotNull(book.Mvp);
            Assert.Equal(LeagueHonours.Stats.Length, book.Leaders.Count);
            Assert.False(book.Moved);
            // The awards message (run 472) names the same MVP.
            s.AdvanceDay();
            var awards = s.Inbox.Single(m => m.Title.StartsWith($"{league} awards 2026-27: "));
            Assert.EndsWith($": {book.Mvp!.Name} is MVP", awards.Title);

            // The pros' summer: the almanac leads with the coach's league.
            Until(s, () => s.Inbox.Any(m => m.Title == "The 2026-27 Almanac is out"), new DateOnly(2027, 7, 15));
            var almanac = s.Inbox.Single(m => m.Title == "The 2026-27 Almanac is out");
            _out.WriteLine($"\n{almanac.Body}\n");
            Assert.StartsWith($"{rec.ChampionName} win the {league}.", almanac.Body);
            Assert.Contains($"MVP: {book.Mvp.Name}", almanac.Body);
            var edition = Almanac.Editions(s).First(e => e.Season == 2026 && !e.College);
            Assert.Equal(Almanac.League, edition.Sections[0].Title);
            Assert.Equal(rec.ChampionId, edition.ChampionId);

            // The end of the summer: the clubs move, and the book says who went where.
            Until(s, () => book.Moved, new DateOnly(2027, 11, 1));
            Assert.True(book.Moved, "the summer's moves were written");
            int divisions = UsaPyramid.Divisions(c.Key, c.Clubs).Count(d => d.Teams.Count > 1);
            _out.WriteLine($"up: {string.Join(", ", book.Up.Select(x => x.Name))}\ndown: {string.Join(", ", book.Down.Select(x => x.Name))}");
            Assert.Equal(divisions, book.Up.Count);
            Assert.Equal(divisions, book.Down.Count);
            var t2 = s.World.Competitions.First(x => x.Key == UsaPyramid.Tier2);
            var t4 = s.World.Competitions.First(x => x.Key == UsaPyramid.Tier4);
            Assert.All(book.Up, x => Assert.Contains(t2.Clubs, t => t.Id == x.Id));
            Assert.All(book.Down, x => Assert.Contains(t4.Clubs, t => t.Id == x.Id));
            // Tier 4's book names tier 3's newcomers as its own promoted clubs.
            Assert.Equal(book.Down.Count, t4.History.Single(h => h.Season == 2026).Book!.Up.Count);
            var lines = Almanac.Editions(s).First(e => e.Season == 2026 && !e.College).Sections[0].Lines;
            Assert.Contains(lines, l => l.StartsWith("Went up: "));

            // Kept across a save and a reload.
            s.SaveNow();
            var again = GameSession.Load(path);
            var b2 = again.World.Competitions.First(x => x.Key == UsaPyramid.Tier3).History.Single().Book!;
            Assert.Equal(book.Mvp.PlayerId, b2.Mvp!.PlayerId);
            Assert.Equal(book.Up.Select(x => x.Id), b2.Up.Select(x => x.Id));
            Assert.True(b2.Moved);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void A_season_from_an_older_save_without_a_book_still_reads()
    {
        // The JSON a pre-v0.459 save kept for a league's champions: no book.
        const string json = "[{\"Season\":2026,\"ChampionId\":1201,\"RunnerUpId\":1202,\"ChampionName\":\"A\",\"RunnerUpName\":\"B\",\"ThirdPlaceName\":null}]";
        var list = System.Text.Json.JsonSerializer.Deserialize<List<ChampionRecord>>(json, new System.Text.Json.JsonSerializerOptions { IncludeFields = true })!;
        Assert.Null(Assert.Single(list).Book);
        var round = System.Text.Json.JsonSerializer.Serialize(new List<ChampionRecord> { list[0] with { } }, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
        Assert.Contains("\"Book\":null", round);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void History_opens_on_a_pyramid_coachs_league_and_shows_every_US_league()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var s = Career(2026, UsaPyramid.Tier4);
            var c = s.HumanLeague!;
            Until(s, () => c.History.Count > 0, new DateOnly(2027, 7, 1));
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            vm.Navigate("History");
            var h = (HistoryViewModel)vm.CurrentPage!;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
            void Check(string name)
            {
                Settle();
                if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"l1b-{name}.png")); }
                var problems = LayoutCheck.Scan(window);
                Assert.True(problems.Count == 0, name + ":\n" + string.Join("\n", problems));
            }
            Check("champions");
            // NBA + four US tiers + the National Cup (run 499); his own league picked.
            Assert.Equal(6, h.LeaguePills.Count);
            Assert.Equal(NationalCup.Name, h.LeaguePills[^1].Label);
            Assert.Equal(Hardwood.Core.Names.Brand.TopShort, h.LeaguePills[0].Label);
            Assert.True(h.LeaguePills.Single(p => p.On).Label.StartsWith(c.Profile.Name));
            Assert.Equal($"{c.Profile.Name.ToUpperInvariant()} CHAMPIONS", h.ChampionsTitle);
            Assert.Equal("MVP", h.ThirdHeader);
            var book = c.History[0].Book!;
            Assert.Equal($"{book.Mvp!.Name} ({book.Mvp.Club})", h.ChampionLines[0].Third);
            Assert.Contains(h.LatestFacts, f => f.Key == "BEST RECORD");
            Assert.True(h.HasMoves);
            _out.WriteLine($"{h.LatestKicker} / {h.LatestLine} / {h.LatestStarName} / {h.LatestExtra}");
            foreach (var m in h.MoveLines) _out.WriteLine("   " + m);

            // The records book follows the league.
            h.Tab = 1;
            Assert.Equal(2, h.RecordScopes.Count);
            Assert.Contains(h.RecordTiles, t => t.Title == "Best record" && t.Value == $"{book.BestWins}-{book.BestLosses}");
            Assert.Contains(h.RecordTiles, t => t.Title == "Points per game");
            foreach (var t in h.RecordTiles) _out.WriteLine($"   {t.Cat} {t.Value} {t.Who} {t.Context} | yours {t.Best}");
            Check("records");
            h.RecordScopes[1].Go.Execute(null);
            Check("clubs");
            Assert.Contains(h.RecordTiles, t => t.Title == "League titles" && t.Value == "1");
            Assert.Contains(h.RecordTiles, t => t.Title == "MVP awards");
            Assert.Contains("Promotions", h.RecordsToSet);   // nobody has moved yet: set at the end of the summer

            // Another tier, then the NBA.
            h.LeaguePills.First(p => p.Label.StartsWith(s.World.Competitions.First(x => x.Key == UsaPyramid.Tier2).Profile.Name)).Go.Execute(null);
            Assert.StartsWith(s.World.Competitions.First(x => x.Key == UsaPyramid.Tier2).Profile.Name.ToUpperInvariant(), h.ChampionsTitle);
            h.LeaguePills[0].Go.Execute(null);
            Assert.Equal(3, h.RecordScopes.Count);
            h.Tab = 0;
            Assert.StartsWith("EVERY ", h.ChampionsTitle);
            Assert.False(h.HasMoves);

            // Run 499 (L11 part 3): the National Cup's card: the season's final, its winner on the banner.
            h.LeaguePills[^1].Go.Execute(null);
            var final = Assert.Single(s.League.NationalCup.Winners);
            Assert.Equal("NATIONAL CUP WINNERS", h.ChampionsTitle);
            Assert.Equal("FINAL", h.ThirdHeader);
            var line = Assert.Single(h.ChampionLines);
            Assert.StartsWith(final.Score, line.Third);
            Assert.Equal(s.FindTeam(final.WinnerId)!.FullName, line.Champion);
            Assert.Contains(h.LatestFacts, f => f.Key == "FINAL" && f.Value == final.Score);
            Assert.Contains("Finals since", h.ChampionsNote);
            _out.WriteLine($"{h.LatestKicker} / {h.LatestLine} / {line.Third} / {h.ChampionsNote}");
            Check("cup");
            h.Tab = 1;
            Assert.Empty(h.RecordTiles);
            Assert.Contains("keeps no records book", h.RecordsNote);
            h.Tab = 0;
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
}
