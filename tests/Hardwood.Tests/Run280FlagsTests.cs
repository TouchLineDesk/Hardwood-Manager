using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 280 (Danny's Dec 1 note `-flags`): "national teams (International page, World Cup, Olympics, rankings, player
/// nationalities) should show their country's flag." Flags come from flag-icons (MIT), rendered to PNG and embedded; a nation
/// without a flag (Chinese Taipei) shows its code on a chip.
/// </summary>
public class Run280FlagsTests
{
    [Fact]
    public void Every_nation_resolves_to_its_flag_by_code_or_nationality()
    {
        Assert.Equal("es", Flags.Iso("ESP"));
        Assert.Equal("es", Flags.Iso("Spain"));
        Assert.Equal("kr", Flags.Iso("South Korea"));      // an alias
        Assert.Equal("gb", Flags.Iso("England"));
        Assert.Equal("us", Flags.Iso("USA"));
        Assert.Equal("de", Flags.Iso("GER"));
        Assert.Null(Flags.Iso("TPE"));                      // #1352: no national flag; the code chip instead
        Assert.Null(Flags.Iso("Atlantis"));
        Assert.Null(Flags.Iso(null));
        Assert.Equal("Chinese Taipei", Flags.Resolve("TPE")!.Name);
        foreach (var n in NationalTeams.All.Where(n => n.Code != "TPE"))
            Assert.True(Flags.Iso(n.Code) != null, $"{n.Name} ({n.Code}) has no flag");
        Assert.Equal(NationalTeams.All.Count - 1, Flags.AllIso.Distinct().Count());
    }

    [Fact]
    public void Every_player_in_a_new_world_has_a_flag()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var nats = s.League.Teams.SelectMany(t => t.Roster).Concat(s.World.Clubs.SelectMany(t => t.Roster))
            .Concat(s.World.College?.Programs.SelectMany(t => t.Roster) ?? []).Concat(s.League.FreeAgents)
            .Select(p => p.Nationality).Distinct().ToList();
        Assert.True(nats.Count > 20);
        Assert.Empty(nats.Where(n => Flags.Iso(n) == null && Flags.Resolve(n)?.Code != "TPE"));
    }
}

[Collection(SharedUiState.Name)]
public class Run280FlagsPageTests
{
    private readonly ITestOutputHelper _out;
    public Run280FlagsPageTests(ITestOutputHelper o) => _out = o;

    [AvaloniaFact]
    public void Every_flag_the_game_asks_for_is_in_the_app()
    {
        foreach (var iso in Flags.AllIso) Assert.NotNull(FlagMark.Image(iso));
        Assert.True(FlagMark.HasImage("Serbia"));
        Assert.False(FlagMark.HasImage("TPE"));
    }

    [AvaloniaFact]
    public void Flags_lead_the_international_page_the_player_page_the_roster_and_the_profile()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var problems = new List<string>();
        try
        {
            var vm = new MainViewModel();
            var s = GameSession.NewGame(2026, 5, null);
            var h = s.World.International;
            if (WorldCup.Play(s, 2027) is { } cup) h.WorldCups.Add(cup);
            if (Olympics.Play(s, 2028) is { } oly) { h.OlympicQualifiers.AddRange(oly.Qualifiers); h.Olympics.Add(oly.Olympics); }
            s.NationalJobState.Offers = NationalJob.OffersFor(NationalTeams.Ranked(s), 40, s.Seed, s.Today);
            vm.AttachSession(s);
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var sink = new BugFinder.BindingSink();
            Avalonia.Logging.Logger.Sink = sink;

            vm.Navigate("International"); Settle();
            var page = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.Equal(3, page.CupPodium.Count);
            Assert.StartsWith("Gold ", page.CupPodium[0].Text);
            Assert.All(page.CupPodium, l => Assert.True(FlagMark.HasImage(l.Code) || l.Code == "TPE"));
            Assert.NotEmpty(page.CupKnockouts);
            Assert.All(page.CupKnockouts, k => Assert.NotEqual("", k.HomeCode));
            Assert.NotEmpty(page.Medals);
            Assert.All(page.Medals, m => Assert.True(m.HasFlag));
            Assert.Contains(page.Tournaments, t => t.HasFlag);
            Assert.NotEmpty(page.Offers);
            Assert.All(page.Offers, o => Assert.NotEqual("", o.Code));
            Assert.Equal(page.Selected?.Code, page.SquadCode);

            var marks = w.GetVisualDescendants().OfType<FlagMark>().Where(f => f.IsEffectivelyVisible && f.Bounds.Width > 0).ToList();
            _out.WriteLine($"{marks.Count} flags on the International page");
            Assert.True(marks.Count >= 20, $"only {marks.Count} flags drawn");
            Assert.Contains(marks, f => f.Nation == page.Nations[0].Code);           // the ranking's first row
            Assert.Contains(marks, f => f.Nation == page.CupPodium[0].Code);         // the gold medallist
            Assert.Contains(marks, f => f.Nation == page.SquadCode);                 // the selected nation's panel

            foreach (var (width, height, scale, tag) in new[] { (1480, 900, 1.0, "1480"), (1280, 800, 1.0, "1280"), (1280, 800, 1.3, "1280-130") })
            {
                w.Width = width; w.Height = height; w.ApplyScale(scale); Settle();
                Check(w, $"International {tag}", problems); Snap(w, $"run280-international-{tag}");
            }
            w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();

            // The player page: his nationality and its flag in the header.
            var star = page.Squad[0].Player;
            vm.ShowPlayer(star); Settle();
            var pp = Assert.IsType<PlayerViewModel>(vm.CurrentPage);
            Assert.Equal(star.Nationality, pp.Nationality);
            Assert.Contains(w.GetVisualDescendants().OfType<FlagMark>(), f => f.IsEffectivelyVisible && f.Nation == star.Nationality);
            Check(w, "Player 1480", problems); Snap(w, "run280-player-1480");
            w.Width = 1280; w.Height = 800; w.ApplyScale(1.3); Settle();
            Check(w, "Player 1280-130", problems);
            w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();

            // A team page's roster table: the Nat column leads with the flag.
            vm.ShowTeam(s.HumanTeam); Settle();
            var tp = Assert.IsType<TeamViewModel>(vm.CurrentPage);
            tp.SelectedTab = 1; tp.RosterView = "Full table"; Settle();
            Assert.True(tp.ShowRosterTable);
            var grid = w.GetVisualDescendants().OfType<DataGrid>().First(g => g.Name == "TeamRosterGrid");
            var nats = s.HumanTeam.Roster.Select(p => p.Nationality).ToHashSet();
            Assert.Contains(grid.GetVisualDescendants().OfType<FlagMark>(), f => f.IsEffectivelyVisible && f.Nation != null && nats.Contains(f.Nation));
            Check(w, "Team table 1480", problems); Snap(w, "run280-team-1480");

            // The profile: your nationality's flag beside your bio.
            vm.Navigate("Profile"); Settle();
            Assert.Contains(w.GetVisualDescendants().OfType<FlagMark>(), f => f.IsEffectivelyVisible && f.Nation == s.Coach.Nationality);
            Check(w, "Profile 1480", problems);

            Assert.Empty(sink.Errors);
        }
        finally
        {
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
        foreach (var x in problems) _out.WriteLine(x);
        Assert.Empty(problems);
    }

    private static void Check(MainWindow w, string label, List<string> problems)
    {
        foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{label} | {x}");
    }

    private static void Snap(MainWindow w, string name)
    {
        var dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        using (w.CaptureRenderedFrame()) { }
        using var frame = w.CaptureRenderedFrame();
        frame?.Save(Path.Combine(dir, $"{name}.png"));
    }
}
