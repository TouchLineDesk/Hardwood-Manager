using System.Globalization;
using System.Reflection;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests.International;

/// <summary>N6 (run 428, `danny-queue-428-437-dec14`): the Federation page, the nation's Board. It reads the saved results (no new
/// save field): the record, a confidence moved by every window and tournament, the next target, and the sack the tournament rule
/// (<see cref="NationalGames.Review"/>) decides, on screen afterwards.</summary>
public class FederationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    internal static GameSession NewCareer()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
        return GameSession.NewGame(31, me.Id, null);
    }

    internal static string Hire(GameSession s)
    {
        var job = s.NationalJobState;
        job.Offers = NationalJob.OffersFor(NationalTeams.Ranked(s), 60, s.Seed, s.Today);
        string code = job.Offers[0].Code;
        Assert.True(s.AcceptNationalOffer(code));
        return code;
    }

    /// <summary>A window played today: your nation won <paramref name="won"/> and lost <paramref name="lost"/>.</summary>
    internal static void AddWindow(GameSession s, string code, int won, int lost)
    {
        var other = NationalTeams.Ranked(s).First(t => t.Nation.Code != code && t.Rank > 0).Nation.Code;
        var rec = new WindowRecord { Key = s.Today.ToString("yyyy-MM", Inv), Target = $"{s.Today.Year + 1} World Cup", Dates = "test" };
        string day = s.Today.ToString("MMM d", Inv);
        for (int i = 0; i < won; i++) rec.Games.Add(new CupGame("Test A", code, other, 80, 70, day));
        for (int i = 0; i < lost; i++) rec.Games.Add(new CupGame("Test A", code, other, 70, 80, day));
        s.World.International.Windows.Add(rec);
    }

    /// <summary>A four-team tournament ending today: your nation seeded first and out in the group (the sack).</summary>
    internal static WorldCupRecord GroupExitAsTopSeed(GameSession s, string code)
    {
        var others = NationalTeams.Ranked(s).Where(t => t.Nation.Code != code && t.Rank > 0).Take(3).Select(t => t.Nation.Code).ToList();
        string day = s.Today.ToString("MMM d", Inv);
        var rec = new WorldCupRecord { Year = s.Today.Year, Host = "Test", Dates = "test" };
        rec.Teams.Add(new CupTeam(code, "Us", "Europe", 90, 1, new()));
        for (int i = 0; i < 3; i++) rec.Teams.Add(new CupTeam(others[i], others[i], "Europe", 80, i + 2, new()));
        rec.Groups.Add(new List<string> { code, others[0], others[1], others[2] });
        foreach (var o in others) rec.Games.Add(new CupGame("Group A", code, o, 70, 80, day));
        rec.Games.Add(new CupGame(WorldCup.FinalRound, others[0], others[1], 90, 85, day));
        rec.Gold = others[0]; rec.Silver = others[1];
        return rec;
    }

    [Fact]
    public void No_national_job_ever_means_no_federation_page()
    {
        var s = NewCareer();
        Assert.Null(s.Federation());
    }

    [Fact]
    public void A_new_coach_starts_at_60_and_windows_move_the_mood_not_the_job()
    {
        var s = NewCareer();
        string code = Hire(s);
        var f = s.Federation()!;
        Assert.Equal(code, f.Code);
        Assert.Equal(GameSession.FederationStart, f.Confidence);
        Assert.Equal("0-0", f.Record);
        Assert.Null(f.Until);
        Assert.False(string.IsNullOrWhiteSpace(f.Ask));
        Assert.Contains("Only a tournament can end the job", f.SackRule);

        AddWindow(s, code, 2, 0);
        f = s.Federation()!;
        Assert.Equal("2-0", f.Record);
        Assert.Equal(64, f.Confidence);
        Assert.Single(f.Events);
        Assert.False(f.Events[0].Tournament);

        AddWindow(s, code, 0, 6); // a bad window costs at most 8
        f = s.Federation()!;
        Assert.Equal("2-6", f.Record);
        Assert.Equal(56, f.Confidence);
        Assert.Equal(s.NationalJobState.Code, code); // still in the job
    }

    [Fact]
    public void A_window_before_you_were_hired_is_not_yours()
    {
        var s = NewCareer();
        var other = NationalTeams.Ranked(s).First(t => t.Rank > 0).Nation.Code;
        // Played the month before the hire.
        var rec = new WindowRecord { Key = s.Today.AddMonths(-1).ToString("yyyy-MM", Inv), Target = "test", Dates = "test" };
        string code = NationalJob.OffersFor(NationalTeams.Ranked(s), 60, s.Seed, s.Today)[0].Code;
        rec.Games.Add(new CupGame("Test A", code, other, 80, 70, s.Today.AddMonths(-1).ToString("MMM d", Inv)));
        s.World.International.Windows.Add(rec);
        Hire(s);
        Assert.Equal("0-0", s.Federation()!.Record);
    }

    [Fact]
    public void The_sack_the_tournament_rule_decides_is_on_the_page_afterwards()
    {
        var s = NewCareer();
        string code = Hire(s);
        string name = s.NationalJobState.Name;
        AddWindow(s, code, 3, 1);
        var rec = GroupExitAsTopSeed(s, code);
        var (_, sacked, _) = NationalGames.Review(rec, code, major: true);
        Assert.True(sacked);
        s.World.International.WorldCups.Add(rec);
        typeof(GameSession).GetMethod("ReviewTournaments", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(s, new object[] { new List<WorldCupRecord> { rec } });
        Assert.Null(s.NationalJobState.Code);

        var f = s.Federation()!;
        Assert.True(f.Sacked);
        Assert.Equal(s.Today, f.Until);
        Assert.Equal(name, f.Name);
        Assert.Equal("3-4", f.Record);
        Assert.True(f.Confidence <= 20);
        Assert.Equal("Critical", f.Band);
        var t = f.Events.Single(e => e.Tournament);
        Assert.Equal("has seen enough", t.Verdict);
        Assert.Contains("out in the group", t.Result);
        Assert.Contains("seeded 1st of 4", t.Result);
        Assert.Contains("ended your spell", f.Ask);
    }

    [Fact]
    public void An_olympic_qualifier_counts_its_games_but_is_never_judged()
    {
        var s = NewCareer();
        string code = Hire(s);
        var rec = GroupExitAsTopSeed(s, code);
        rec.Kind = "Olympic qualifying"; rec.Name = "Olympic qualifying tournament (test)";
        s.World.International.OlympicQualifiers.Add(rec);
        var f = s.Federation()!;
        Assert.Equal(GameSession.FederationStart, f.Confidence); // ReviewTournaments never sees a qualifier
        Assert.Equal("0-3", f.Record);
        var t = f.Events.Single();
        Assert.Equal("", t.Verdict);
        Assert.Equal(0, t.Mood);
        Assert.Contains("not judged", t.Result);
        Assert.Equal(code, s.NationalJobState.Code);
    }

    [Fact]
    public void A_resigned_spell_is_the_last_spell_and_not_a_sack()
    {
        var s = NewCareer();
        string code = Hire(s);
        AddWindow(s, code, 1, 1);
        Assert.True(s.ResignNationalJob());
        var f = s.Federation()!;
        Assert.False(f.Sacked);
        Assert.Equal(s.Today, f.Until);
        Assert.Equal("1-1", f.Record);
        Assert.Contains("stepped down", f.Ask);
        Assert.Equal(f.Confidence, GameSession.FederationStart);
    }

    [Fact]
    public void Every_verdict_the_review_gives_has_a_mood()
    {
        foreach (var v in new[] { "delighted", "pleased", "satisfied", "disappointed", "has seen enough" })
            Assert.NotEqual(0, GameSession.FederationMood(v));
        Assert.True(GameSession.FederationMood("delighted") > GameSession.FederationMood("pleased"));
        Assert.True(GameSession.FederationMood("disappointed") < 0);
        Assert.Equal("Secure", GameSession.FederationBand(70));
        Assert.Equal("Stable", GameSession.FederationBand(50));
        Assert.Equal("Wobbly", GameSession.FederationBand(30));
        Assert.Equal("Critical", GameSession.FederationBand(29));
    }
}

/// <summary>N6 (run 428): the Federation view on the International page, at 1480, 1280 and 1280 at 130%, in the job and after the sack.</summary>
[Collection(SharedUiState.Name)]
public class FederationUiTests
{
    [AvaloniaFact]
    public void The_federation_view_shows_the_board_and_the_sack_without_cut_text()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        string savePath = Path.Combine(Path.GetTempPath(), $"hw-run428-ui-{Guid.NewGuid():N}.hwsave");
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = savePath;
            start.SeedText = "31";
            start.PlayLeague = StartViewModel.CollegeChoice;
            start.SelectedTeam = start.Teams[1];
            start.NewGame();
            var s = vm.Session!;
            vm.Navigate("International");
            var intl = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.False(intl.HasFederation); // never coached a nation

            string code = FederationTests.Hire(s);
            FederationTests.AddWindow(s, code, 2, 1);
            vm.AfterTick();
            vm.Navigate("Home"); vm.Navigate("International");
            intl = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.True(intl.HasFederation);
            Assert.Equal("Federation", intl.FedButton);
            intl.OpenFederationCommand.Execute(null);
            Assert.True(intl.ShowFederation);
            Assert.False(intl.ShowMain);
            Assert.Equal(4, intl.FedTiles.Count);
            Assert.Equal("62", intl.FedTiles[0].Value);
            Assert.Equal("2-1", intl.FedTiles[1].Value);
            Assert.Single(intl.FedEvents);
            Scan(window, problems, "in the job");

            var rec = FederationTests.GroupExitAsTopSeed(s, code);
            s.World.International.WorldCups.Add(rec);
            typeof(GameSession).GetMethod("ReviewTournaments", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .Invoke(s, new object[] { new List<WorldCupRecord> { rec } });
            vm.AfterTick();
            vm.Navigate("Home"); vm.Navigate("International");
            intl = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.True(intl.HasFederation);
            Assert.Equal("Last national job", intl.FedButton);
            intl.OpenFederationCommand.Execute(null);
            Assert.StartsWith("Sacked on", intl.FedLine);
            Assert.Equal(2, intl.FedEvents.Count);
            Assert.Equal("has seen enough", intl.FedEvents[0].Verdict); // newest first
            Scan(window, problems, "sacked");

            intl.BackToMainCommand.Execute(null);
            Assert.True(intl.ShowMain);
        }
        finally
        {
            window?.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(savePath) + "*")) File.Delete(f);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
        }
        Assert.True(problems.Count == 0, $"{problems.Count} problems:\n" + string.Join("\n", problems.Take(60)));
    }

    private static void Scan(MainWindow window, List<string> problems, string label)
    {
        foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
        {
            window.Width = width; window.ApplyScale(scale);
            Settle(window);
            foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{width}px {scale:P0} federation {label} | {p}");
            if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
            {
                Directory.CreateDirectory(shots);
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(shots, $"run428-federation-{label.Replace(' ', '-')}-{width}-{scale * 100:0}.png"));
            }
        }
        window.ApplyScale(1.0); window.Width = 1480; Settle(window);
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 3; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
