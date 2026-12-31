using System.IO.Compression;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Bug run B2: H472, H869, H917, H962, H967, H969, H970, H981, H985, H991, H993 to H995, H1014.</summary>
[Collection(SharedUiState.Name)]
public class BugRun2Tests
{
    private readonly ITestOutputHelper _out;
    public BugRun2Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly (double W, double H, double Scale)[] Sizes = { (1480, 900, 1), (1280, 800, 1), (1280, 800, 1.3) };

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"b2-{name}.png"));
    }
    private static void WithWindow(GameSession s, Action<MainWindow, MainViewModel> body, double width, double height, double scale)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = width, Height = height };
            window.Show(); vm.AttachSession(s); window.ApplyScale(scale); window.Width = width; window.Height = height; Settle(window);
            body(window, vm);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
    private static GameSession Nba(ulong seed, string club) =>
        GameSession.NewGame(seed, RealWorldData.NewWorld(seed).Item1.Teams.First(t => t.Abbreviation == club).Id, savePath: null);
    private static void Answer(GameSession s) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); }

    // ---- words

    [Fact]
    public void Names_and_places_read_right()
    {
        Team T(string city, string name) => new() { City = city, Name = name, Abbreviation = "X", Division = "" };
        Assert.Equal("The Citadel Bulldogs", T("The Citadel", "Bulldogs").TheFullName);
        Assert.Equal("the Boston Celtics", T("Boston", "Celtics").TheFullName);
        Assert.Equal("away", T("Raptors", "905").InTheirCity); Assert.Equal("away", T("Valley", "Suns").InTheirCity); Assert.Equal("in Boston", T("Boston", "Celtics").InTheirCity);
        Assert.Equal("$20K", Budgets.Wage(20_000)); Assert.Equal("$1.47M", Budgets.Wage(1_470_000)); Assert.Equal("$0.10M", Budgets.Wage(100_000));
    }

    [Fact]
    public void No_man_gives_the_same_mvp_speech_twice()
    {
        for (int i = 0; i < 40; i++)
            foreach (var award in new[] { "MVP", "Player of the Year" })
            {
                // Another club, and a ring from the fourth season on: the words still move on.
                var said = Enumerable.Range(2026, 12).Select(y => AwardsNight.Speech($"Player {i}", award, y, y % 3 == 0 ? null : y % 2 == 0 ? "Denver" : "Boston", noRingLine: y > 2029)).ToList();
                Assert.Equal(12, said.Distinct().Count());
            }
        Assert.True(Enumerable.Range(0, 200).Select(i => AwardsNight.Speech($"Player {i}", "MVP", 2027, "Boston")).Distinct().Count() >= 10);
    }

    [Fact]
    public void A_result_takes_the_rosters_story_out_of_the_digest()
    {
        var s = Nba(5, "BOS"); s.WorldDigest.Clear();
        s.PostWorld("The Hardwood All-American Classic rosters are named", "The best.");
        s.PostWorld("The College All-American Game rosters are named", "The best seniors.");
        s.PostWorld("East win the College All-American Game, 101-99", "MVP: A Man.");
        Assert.Equal(new[] { "The Hardwood All-American Classic rosters are named", "East win the College All-American Game, 101-99" }, s.WorldDigest.Select(d => d.Title));
    }

    [Fact]
    public void A_great_of_yours_gets_a_farewell_however_short_his_stay()
    {
        var s = Nba(5, "BOS");
        var lebron = s.League.AllActivePlayers.Concat(s.League.FreeAgents).First(p => p.Name == "LeBron James");
        var c = s.League.Careers[lebron.Id]; c.GamesByTeam[s.HumanTeam.Id] = 60;
        var text = s.LegendFarewells(new[] { lebron }); _out.WriteLine(text);
        Assert.Contains("the last of them with you. Career: ", text); Assert.Contains(" titles", text);
        // Unsigned, he is told as such, and out of work nobody retires "with you".
        s.Inbox.Clear(); s.TellFarewells(new[] { lebron }, _ => null, " Nobody offered.");
        var told = Assert.Single(s.Inbox); Assert.Equal("LeBron James retires", told.Title); Assert.EndsWith(" Nobody offered.", told.Body); Assert.DoesNotContain("with you", told.Body);
        s.Job.Employed = false;
        Assert.Contains("the last of them with the Boston Celtics", s.FarewellLine(lebron, c, s.HumanTeam));
        s.Job.Employed = true;
        // Without the real honours an older career leaves them out.
        c.RealHonours = false; Assert.DoesNotContain("titles", s.FarewellLine(lebron, c, null)); c.RealHonours = true;
        var other = s.HumanTeam.Roster.First(p => s.League.Careers.TryGetValue(p.Id, out var k) ? !GameSession.AmongTheGreats(p, k) : true);
        Assert.Equal("", s.LegendFarewells(new[] { other }));
    }

    [AvaloniaFact]
    public void The_scorers_average_stays_in_one_piece()
    {
        const string text = "They'll likely run Motion on offence and man-to-man on defence. Watch: Owen Harper, 16.2 a game.";
        var bad = new HashSet<string>();
        for (int w = 90; w < 620; w++)
        {
            var t = new TextBlock { Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap }; t.Measure(new Avalonia.Size(w, 500));
            foreach (var l in t.TextLayout.TextLines.SkipLast(1)) { var line = text.Substring(l.FirstTextSourceIndex, l.Length); if (!line.EndsWith(' ') && !line.EndsWith('-')) bad.Add($"{w}: {line}|"); }
        }
        foreach (var b in bad.Take(30)) _out.WriteLine(b);
        Assert.Empty(bad);
    }

    // ---- one season and its summer

    [AvaloniaFact]
    public void A_season_and_a_summer()
    {
        var s = Nba(126, "MIL"); bool looked = false;
        while (s.Phase != SessionPhase.Offseason)
        {
            Answer(s); s.AdvanceDay();
            if (looked || s.Today < new DateOnly(2026, 12, 20) || s.HumanResults.Count() < 20) continue;
            looked = true;
            foreach (var (w, h, k) in Sizes) WithWindow(s, (win, vm) =>
            {
                string at = $"{w}-{k * 100:0}";
                foreach (var page in new[] { "Home", "Transactions", "Schedule & Results" }) { vm.Navigate(page); Settle(win); Shot(win, $"{page}-{at}"); }
                vm.Navigate("Transactions"); Settle(win);
                // H917: four tiles in one row, and at large text the list starts on the first screen.
                var tx = win.GetVisualDescendants().OfType<TransactionsView>().Last(v => ReferenceEquals(v.DataContext, vm.CurrentPage));
                Assert.Equal(k > 1, tx.ConditionsFolded);
                var tiles = tx.GetVisualDescendants().OfType<ItemsControl>().First(i => i.Name == "TxTiles").GetRealizedContainers().Select(x => Avalonia.VisualExtensions.TranslatePoint(x, default, win)!.Value.Y).ToList();
                Assert.Equal(4, tiles.Count); Assert.Single(tiles.Distinct());
                var rows = tx.GetVisualDescendants().OfType<ItemsControl>().First(i => i.Name == "FinderRows").GetRealizedContainers().First();
                Assert.True(Avalonia.VisualExtensions.TranslatePoint(rows, new Avalonia.Point(0, rows.Bounds.Height), win)!.Value.Y < h, "the first player is on the first screen");
                // H1050 (bug run B10): the table is as wide as its place, so "Fits you?" isn't cut; at large text it is a line under the row.
                var wide = tx.GetVisualDescendants().OfType<Control>().First(v => v.Name == "FinderWide"); var table = tx.GetVisualDescendants().OfType<Control>().First(v => v.Name == "FinderTable");
                Assert.True(table.Bounds.Width <= wide.Bounds.Width + 1, $"{at}: {table.Bounds.Width} in {wide.Bounds.Width}");
                Assert.Equal(k > 1, rows.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text?.StartsWith("Fits you: ") == true));
                vm.Navigate("Home"); Settle(win);
                Whole(win, "Watch: "); 
                vm.ShowBoxScore(s.HumanResults.Last().result); Settle(win); Shot(win, $"Box-{at}");
                var tile = Assert.IsType<BoxScoreViewModel>(vm.CurrentPage).AfterTiles.First(t => t.Label == "STANDINGS");
                _out.WriteLine($"{tile.Value} | {tile.Sub}"); Assert.Matches(@"^\d+(st|nd|rd|th)$", tile.Value); Assert.StartsWith($"{s.HumanTeam.Division} division · ", tile.Sub);
                Assert.Equal(tile.Value, GameCallsOrdinal(HomeViewModel.PlaceNow(s).Rank));
            }, w, h, k);
        }
        Assert.True(looked);
        foreach (var m in s.Inbox.Where(m => m.Title.Contains("retire", StringComparison.OrdinalIgnoreCase))) _out.WriteLine($"{m.Date} {m.Title}\n{m.Body}\n");
        foreach (var d in s.WorldDigest) _out.WriteLine($"  digest: {d.Title}: {d.Line}");
        var played = s.Stats.Where(x => x.Value.Games > 0).Select(x => x.Key).ToHashSet();
        int guard = 0;
        while (s.Phase == SessionPhase.Offseason && guard++ < 40) { Answer(s); s.Delegated.Signings = true; s.AdvanceOffseason(); }
        foreach (var p in s.League.Retired.Where(p => s.League.Careers.TryGetValue(p.Id, out var c) && GameSession.AmongTheGreats(p, c)))
        {
            // A message of his own, or his line in the digest; never only a place in the list of veterans.
            var lines = s.Inbox.SelectMany(m => m.Body.Split('\n')).Concat(s.WorldDigest.Select(d => $"{d.Title}: {d.Line}")).Where(l => l.Contains(p.Name) && (l.Contains("retire") || l.Contains("leaving the game") || l.Contains("leaves the game"))).ToList();
            _out.WriteLine($"{p.Name}: {string.Join(" | ", lines)}");
            if (lines.Count == 0 && !played.Contains(p.Id)) continue;   // he stopped abroad, or never played this season
            // Run 594: two greats together are "A and B retire: A (38), B (37)." in the digest (TellFarewells); the veterans' list says "more veterans retire".
            Assert.Contains(lines, l => l.Contains(" retires after ") || l.Contains($"{p.Name} and ") && l.Contains(" retire: ") || l.Contains($" and {p.Name} retire: ") || l.Contains(" leaves the game after ") || l.Contains(" other greats retire: ") || l.Contains("Also leaving the game"));
            Assert.DoesNotContain(lines, l => l.Contains("would rather retire") || l.Contains("more veterans retire"));
        }
        foreach (var m in s.Inbox.Where(m => m.Body.Contains("went down"))) _out.WriteLine($"{m.Date} {m.Title}: {m.Body}");
        Assert.DoesNotContain(s.Inbox, m => m.Body.Contains("Staying up"));
    }

    private static string GameCallsOrdinal(int n) => Hardwood.Core.Presentation.GameCalls.Ordinal(n);

    /// <summary>Every line of the text ends at the end of a word.</summary>
    private void Whole(Window win, string has)
    {
        foreach (var t in win.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Text?.Contains(has) == true))
        {
            var lines = t.TextLayout.TextLines.Select(l => t.Text!.Substring(l.FirstTextSourceIndex, Math.Min(l.Length, t.Text.Length - l.FirstTextSourceIndex))).ToList();
            _out.WriteLine($"{t.Bounds.Width:0}: {string.Join(" / ", lines)}");
            Assert.All(lines.SkipLast(1), l => Assert.Matches(@"[\s-]$", l));
        }
    }
}
