using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 369 (queue item 17, `danny-start-settings-mockup-dec5`): the start screen, the new career's steps and Settings as drawn.</summary>
[Collection(SharedUiState.Name)]
public class Run369StartSettingsTests
{
    private readonly ITestOutputHelper _out;
    public Run369StartSettingsTests(ITestOutputHelper output) => _out = output;

    internal sealed class Desk : IDisposable
    {
        public readonly string Dir = Path.Combine(Path.GetTempPath(), $"hw-369-{Guid.NewGuid():N}");
        private readonly AppSettings _old = AppSettings.Current; private readonly string _oldPath = AppSettings.FilePath;
        public MainWindow? Window; public readonly List<string> Problems = new();
        public Desk()
        {
            Directory.CreateDirectory(Dir);
            AppSettings.FilePath = Path.Combine(Dir, "settings.json");
            AppSettings.Use(new AppSettings { AutoPortraits = false });
            StartViewModel.FolderOverride = Dir;
        }
        public MainViewModel Open()
        {
            var vm = new MainViewModel();
            Window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            Window.Show(); Settle();
            return vm;
        }
        public void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); Window!.UpdateLayout(); } }
        public void Sizes(string name, params (double, double, double)[] extra)
        {
            foreach (var (w, h, scale) in new[] { (1480.0, 900.0, 1.0), (1280.0, 800.0, 1.0), (1280.0, 800.0, 1.3) }.Concat(extra))
            {
                Window!.Width = w; Window.Height = h; Settle(); Window.ApplyScale(scale); Settle();
                // Behind a dialog the dimmed page isn't text on text: the scan reads the dialog alone.
                var behind = (Window.DataContext as MainViewModel)?.CurrentPage is StartViewModel { NoDialog: false } ? Window.GetVisualDescendants().OfType<Grid>().First(c => c.Name == "NewCareerScreen") : null;
                behind?.SetCurrentValue(Avalonia.Visual.IsVisibleProperty, false); if (behind != null) Settle();
                Problems.AddRange(LayoutCheck.Scan(Window).Select(x => $"{name} {w}/{scale}: {x}"));
                behind?.SetCurrentValue(Avalonia.Visual.IsVisibleProperty, true); if (behind != null) Settle();
                if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } dir) continue;
                Directory.CreateDirectory(dir);
                Window.CaptureRenderedFrame(); Settle();
                using var f = Window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"start-{name}-{w}-{scale * 100:0}.png"));
            }
            Window!.ApplyScale(1); Window.Width = 1480; Window.Height = 900; Settle();
        }
        public T Named<T>(string name) where T : Control => Window!.GetVisualDescendants().OfType<T>().First(c => c.Name == name && c.IsEffectivelyVisible);
        public void Dispose()
        {
            Window?.Close(); Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            StartViewModel.FolderOverride = null;
            AppSettings.Use(_old); AppSettings.FilePath = _oldPath;
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(Dir, true); } catch (IOException) { }
        }
    }

    private static int Program(string city) => Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026).World.College!.Programs.First(p => p.City == city).Id;

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_start_screen_lists_every_career_and_offers_a_damaged_ones_backup()
    {
        using var d = new Desk();
        var duke = GameSession.NewGame(2026, Program("Duke"), Path.Combine(d.Dir, "duke.hwsave"));
        for (int i = 0; i < 60; i++) duke.AdvanceDay();
        duke.SaveNow();
        var bos = GameSession.NewGame(2026, Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026).League.Teams.First(t => t.Abbreviation == "BOS").Id, Path.Combine(d.Dir, "boston.hwsave"));
        for (int i = 0; i < 12; i++) { bos.AdvanceDay(); if (i % 4 == 3) bos.SaveNow(); }
        SqliteConnection.ClearAllPools();
        // An older save: no card in it.
        File.Copy(Path.Combine(d.Dir, "duke.hwsave"), Path.Combine(d.Dir, "older.hwsave"));
        using (var c = new SqliteConnection($"Data Source={Path.Combine(d.Dir, "older.hwsave")};Pooling=False")) { c.Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "DELETE FROM meta WHERE key = 'save_card'"; Assert.Equal(1, cmd.ExecuteNonQuery()); }
        File.WriteAllBytes(Path.Combine(d.Dir, "boston.hwsave"), new byte[] { 1, 2, 3, 4 });
        var now = DateTime.Now;
        File.SetLastWriteTime(Path.Combine(d.Dir, "duke.hwsave"), now.AddHours(-2));
        File.SetLastWriteTime(Path.Combine(d.Dir, "older.hwsave"), now.AddDays(-5));
        File.SetLastWriteTime(Path.Combine(d.Dir, "boston.hwsave"), now.AddMinutes(-1.5));

        var vm = d.Open(); var start = (StartViewModel)vm.CurrentPage!;
        foreach (var c in start.Careers) _out.WriteLine($"{c.Title} | {c.Line} | {c.Sub} | {c.Record} {c.Place} | {c.LongDate} | {c.NextText} | {c.WaitingText} | {c.SavedLine} | {c.Backups} | {c.Button}");
        Assert.Equal(3, start.Careers.Count);   // no .bak1, no .bak2
        var card = start.Newest!;
        Assert.Equal("Duke Blue Devils", card.Title);
        Assert.Equal($"{duke.MyRecord.Wins}-{duke.MyRecord.Losses}", card.Record);
        Assert.Contains("ACC · 1st season", card.Line);
        Assert.Equal(duke.Today, card.Card!.Today);
        Assert.Equal(InboxRules.Waiting(duke), card.Card.Waiting);
        Assert.Equal(duke.NextClubGame!.Date.ToString("ddd, MMM d"), card.NextText[^duke.NextClubGame.Date.ToString("ddd, MMM d").Length..]);
        var old = start.Careers.Single(c => c.File == "older.hwsave");
        Assert.False(old.Damaged); Assert.Equal("Duke Blue Devils", old.Title); Assert.Equal(duke.Today, old.Card!.Today);
        var bad = start.Careers.Single(c => c.Damaged);
        Assert.Equal("Boston Celtics", bad.Title); Assert.Equal("Load the backup", bad.Button);
        d.Sizes("home");
        Assert.True(d.Problems.Count == 0, string.Join("\n", d.Problems));

        bad.Load.Execute(null); d.Settle();
        Assert.Equal("Boston Celtics", vm.Session!.HumanTeam.FullName);
        Assert.Equal(bad.Offers[0].Day, vm.Session.Today);
        Assert.True(File.Exists(Path.Combine(d.Dir, "boston.damaged.hwsave")));
        vm.BackToStart(); d.Settle();
        Assert.Equal(3, ((StartViewModel)vm.CurrentPage!).Careers.Count);   // the damaged copy isn't a career
        Assert.Equal("Boston Celtics", ((StartViewModel)vm.CurrentPage!).Newest!.Title);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_new_career_in_four_steps()
    {
        using var d = new Desk();
        var vm = d.Open(); var start = (StartViewModel)vm.CurrentPage!;
        Assert.True(start.IsHome); Assert.True(start.NoCareers);
        d.Sizes("home-empty");
        start.OpenNewCommand.Execute(null); d.Settle();
        Assert.Equal(StartViewModel.CollegeChoice, start.PlayLeague);
        d.Sizes("step1-college");
        start.Worlds[2].Go.Execute(null); d.Settle();
        Assert.Contains("ACB", start.PlayLeague); Assert.True(start.LeaguePills.Count > 15);
        d.Sizes("step1-abroad");
        start.Step = 2; d.Sizes("step2-abroad");
        start.Step = 1; start.Worlds[1].Go.Execute(null); d.Settle(); d.Sizes("step1-usa");
        start.Step = 2; d.Sizes("step2-nba");
        start.Step = 1; start.Worlds[0].Go.Execute(null); start.NextStepCommand.Execute(null); d.Settle();
        Assert.Equal(365, start.ShownTeams.Count);
        start.Query = "corpus"; d.Settle();
        Assert.Single(start.ShownTeams); d.Sizes("step2-search");
        start.Query = ""; start.Group = "ACC"; start.MoreGroups = true; d.Settle(); d.Sizes("step2-college");
        start.MoreGroups = false;
        var clemson = start.ShownTeams.First(t => t.Team.City == "Clemson");
        clemson.Pick!.Execute(null); d.Settle();
        Assert.True(clemson.Picked); Assert.Single(start.Teams, t => t.Picked);

        start.NextStepCommand.Execute(null); d.Settle();
        Assert.Equal("All 74 points used", start.PointsText);   // run 598: shared out until you change one yourself
        start.CoachAttrs[0].DownCommand.Execute(null);
        Assert.Equal("1 of 74 points left", start.PointsText);
        start.Step = 4; d.Settle();
        Assert.False(d.Named<Button>("StartCareer").IsEffectivelyEnabled);
        Assert.Contains("spend your 1 coaching point first", ToolTip.GetTip(d.Named<Button>("StartCareer")) as string);
        start.Step = 3;
        start.BackgroundCards[3].Go.Execute(null); start.LicenceCards[3].Go.Execute(null);
        Assert.Equal(91, start.PointsBudget);
        foreach (var p in start.Presets) { p.Go.Execute(null); Assert.Equal(0, start.PointsLeft); Assert.All(start.CoachAttrs, a => Assert.InRange(a.Value, 5, 20)); Assert.All(start.CoachAttrs, a => Assert.False(a.UpCommand.CanExecute(null))); }
        d.Settle(); d.Sizes("step3");
        start.LicenceCards[0].Go.Execute(null); Assert.Equal(0, start.PointsLeft); start.LicenceCards[3].Go.Execute(null);
        start.CoachAttrs[0].DownCommand.Execute(null); start.CoachAttrs[0].UpCommand.Execute(null);   // yours from here
        start.LicenceCards[0].Go.Execute(null);
        Assert.Equal("12 points over: lower something", start.PointsText);
        Assert.False(start.CanStart);
        start.Presets[1].Go.Execute(null);

        start.CoachFirst = "Danny"; start.CoachLast = "Garrett"; start.Step = 4; d.Settle();
        Assert.Equal("clemson-garrett.hwsave", start.SaveName);
        // A new seed keeps the team you picked.
        start.SeedText = "77"; d.Settle();
        Assert.Equal("Clemson", start.SelectedTeam!.Team.City);
        Assert.True(start.CanStart, start.NotReady);
        File.WriteAllText(Path.Combine(d.Dir, "taken.hwsave"), "x");
        start.SaveName = "taken"; Assert.Contains("another career has that file name", start.NotReady);
        start.SaveName = "my career"; Assert.True(start.CanStart, start.NotReady); Assert.Equal("my career.hwsave", Path.GetFileName(start.SavePath));
        foreach (var bad in new[] { "", "  ", ".hwsave", "..\\x", "../x", "a:b", "nul", "x.bak1", "x.damaged" }) { start.SaveName = bad; Assert.False(start.CanStart, bad); }
        start.SaveName = "my career";
        start.SeedTyped = "abc"; Assert.Contains("must be a number", start.NotReady); Assert.Equal("77", start.SeedText); start.SeedTyped = "77"; Assert.True(start.CanStart, start.NotReady);
        d.Sizes("step4");
        Assert.True(d.Problems.Count == 0, string.Join("\n", d.Problems));
        string goal = start.TeamGoal;
        start.StartCareerCommand.Execute(null); d.Settle();
        Assert.True(vm.Session != null, start.Status);
        Assert.Equal("Danny Garrett", vm.Session!.Coach.Name);
        Assert.Equal("my career.hwsave", Path.GetFileName(vm.Session.Save!.Path));
        Assert.Contains($"Around {vm.Session.Job.Current!.TargetWins} ", goal);
    }

    /// <summary>The review's High: a restore that can't even keep the player's file leaves that file alone.</summary>
    [Theory]
    [InlineData("keep", false)]
    [InlineData("keep", true)]
    [InlineData("restore", false)]
    [InlineData("restore", true)]
    public void A_restore_that_fails_leaves_the_save_as_it_was(string step, bool olderIncident)
    {
        var dir = Directory.CreateTempSubdirectory("hw-369-").FullName;
        try
        {
            var path = Path.Combine(dir, "a.hwsave");
            File.WriteAllText(path, "mine"); File.WriteAllText(SaveBackups.PathOf(path, 1), "backup");
            if (olderIncident) { File.WriteAllText(SaveBackups.DamagedPathOf(path), "old"); File.WriteAllText(SaveBackups.DamagedPathOf(path) + "-journal", "old"); }
            SaveBackups.BeforeStep = s => { if (s == step) throw new IOException("in use"); };
            Assert.Throws<IOException>(() => SaveBackups.Restore(path, new SaveBackups.Offer(1, SaveBackups.PathOf(path, 1), default)));
            Assert.Equal("mine", File.ReadAllText(path));
            Assert.False(File.Exists(path + "-journal"));
        }
        finally { SaveBackups.BeforeStep = null; Directory.Delete(dir, true); }
    }

    /// <summary>The launch fixture (v0.194.0) has no card: its club and date are still right, and reading it changes nothing.</summary>
    [Fact]
    public void An_old_saves_card_names_its_club()
    {
        using var d = new TempSave();
        var before = File.ReadAllBytes(d.Path);
        var card = SaveCard.Read(d.Path)!;
        Assert.Equal(before, File.ReadAllBytes(d.Path));
        var s = GameSession.Load(d.Path);
        Assert.Equal(s.HumanTeam.FullName, card.Club()!.FullName);
        Assert.Equal(s.Today, card.Today);
        s.SaveNow();
        Assert.Equal(s.Coach.Name, SaveCard.Read(d.Path)!.Coach);
    }

    private sealed class TempSave : IDisposable
    {
        public readonly string Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"hw-369-{Guid.NewGuid():N}.hwsave");
        public TempSave()
        {
            using var gz = new System.IO.Compression.GZipStream(File.OpenRead(System.IO.Path.Combine(AppContext.BaseDirectory, "SaveFixtures", "college-v0194.hwsave.gz")), System.IO.Compression.CompressionMode.Decompress);
            using var f = File.Create(Path); gz.CopyTo(f);
        }
        public void Dispose() { SqliteConnection.ClearAllPools(); foreach (var p in new[] { Path, SaveBackups.PathOf(Path, 1), SaveBackups.PathOf(Path, 2) }) if (File.Exists(p)) File.Delete(p); }
    }

    /// <summary>The goal on the team step is the goal the career starts with.</summary>
    [Fact]
    public void The_previewed_goal_is_the_careers_goal()
    {
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        Hardwood.Core.Jobs.Board.EnsureOwnersAndCoaches(league, world, 31);   // run 500: the start screen's one pass
        var teams = new[] { league.Teams[0], league.Teams.MinBy(t => t.Roster.Average(p => p.CurrentAbility))!, world.Competitions.First(c => c.Key == Hardwood.Core.World.Competitions.Spain).Clubs[1],
            world.Competitions.First(c => c.Key == Hardwood.Core.World.UsaPyramid.Tier2).Clubs[3], world.College!.Programs.First(p => p.City == "Duke"), world.College.Programs.First(p => p.City == "Rider") };
        foreach (var t in teams)
        {
            var (e, text) = GameSession.FirstGoal(league, world, t);
            var s = GameSession.NewGame(31, t.Id, null);
            _out.WriteLine($"{t.FullName}: {text} ({e.TargetWins})");
            Assert.Equal(Hardwood.Core.Jobs.Board.GoalText(s.Job.Current!, s.ContextOf(s.HumanTeam)), text);
            Assert.Equal(s.Job.Current!.TargetWins, e.TargetWins);
        }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Settings_as_drawn_in_a_career_and_from_the_start_screen()
    {
        using var d = new Desk();
        var vm = d.Open(); var start = (StartViewModel)vm.CurrentPage!;
        start.OpenSettingsCommand.Execute(null); d.Settle();
        var first = start.Settings!;
        for (int i = 0; i < 5; i++) { first.Sections[i].Go.Execute(null); d.Settle(); d.Sizes($"settings-start-{i}"); }
        Assert.False(first.CanSave); Assert.Equal("No career open", first.SaveFileName);
        Assert.Equal(new[] { "NBA clubs", "College", "Other clubs" }.Take(first.Graphics.LogoBars.Count), first.Graphics.LogoBars.Select(b => b.Label));
        d.Named<Button>("SettingsBack").Command!.Execute(null); d.Settle();
        Assert.True(start.IsHome);

        var s = GameSession.NewGame(2026, Program("Duke"), Path.Combine(d.Dir, "duke.hwsave"));
        for (int i = 0; i < 15; i++) s.AdvanceDay();
        s.SaveNow();
        vm.AttachSession(s); vm.Navigate("Settings"); d.Settle();
        var set = (SettingsViewModel)vm.CurrentPage!;
        Assert.False(set.HasBack);
        // 150% and 175% are greyed, with the reason, until the window is wide enough.
        d.Window!.Width = 1280; d.Settle();
        Assert.Equal(new[] { 90, 100, 115, 130 }, set.Sizes.Where(x => x.Enabled).Select(x => x.Percent));
        d.Window.Width = 1920; d.Settle();
        Assert.All(set.Sizes, x => Assert.True(x.Enabled));
        d.Window.Width = 1480; d.Settle();
        for (int i = 0; i < 5; i++) { set.Section = i; d.Settle(); d.Sizes($"settings-{i}", i == 0 ? new[] { (1480.0, 900.0, 1.5), (1920.0, 1080.0, 1.75) } : Array.Empty<(double, double, double)>()); }
        set.Section = SettingsViewModel.SavingSection; d.Settle();
        Assert.NotEmpty(set.Backups); Assert.Equal("duke.hwsave", set.SaveFileName);
        set.Section = SettingsViewModel.AssistantSection; set.AssistantOn = false; d.Settle();
        Assert.Contains("greyed out", set.AssistantNote);
        set.AssistantOn = true; set.Levels[3].Go.Execute(null);
        Assert.Equal("Strategy only", vm.Guide.Level);
        Assert.True(d.Problems.Count == 0, string.Join("\n", d.Problems));
    }
}
