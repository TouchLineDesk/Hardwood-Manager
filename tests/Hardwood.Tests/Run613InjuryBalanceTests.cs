using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 613 (`danny-injury-balance-jan2`): the injury weights as graphics. What the pages draw is what the engine rolls.</summary>
[Collection(SharedUiState.Name)]
public class Run613InjuryBalanceTests
{
    private readonly ITestOutputHelper _out;
    public Run613InjuryBalanceTests(ITestOutputHelper output) => _out = output;

    private static GameSession Career(string kind)
    {
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(kind == "nba" ? 2026ul : 31ul);
        return GameSession.NewGame(kind == "nba" ? 2026ul : 31ul, kind switch
        {
            "college" => world.College!.Programs[40].Id,
            "abroad" => world.Competitions.First(c => c.Profile.Name.Contains("ACB")).Clubs[0].Id,
            _ => league.Teams.First(t => t.Abbreviation == "BOS").Id,
        }, null);
    }

    [Theory] [InlineData("nba")] [InlineData("college")] [InlineData("abroad")]
    public void The_parts_make_the_engines_numbers(string kind)
    {
        var s = Career(kind);
        for (int i = 0; i < 25; i++) { s.HumanTeam.Training.SetIntensity(90); s.AdvanceDay(); }
        bool college = s.InCollege; var cfg = new EngineConfig { InjuryBaseRate = 0.3, CollegeInjuryBaseRate = 0.3 };
        void Same(Team t)
        {
            // The formulas as they stood before the run, written out: the same number to the last bit.
            var sc = t.Staff.FirstOrDefault(x => x.Role == StaffRole.StrengthCoach); var ph = t.Staff.FirstOrDefault(x => x.Role == StaffRole.Physio); int empty = t.Coach != null ? 0 : 7;
            double fit = sc?.Fitness ?? empty, med = ph?.Medical ?? empty, edge = t.Money.Facilities.Medical.Edge; const double normal = 0.85 + 50 / 330.0;
            Assert.Equal((1.25 - fit / 20.0 * 0.5) * (normal * StaffEffects.LoadRisk(t.Training.RecentLoad, college)) * (sc?.Is("Conditioner") == true ? 0.95 : sc?.Is("Builder") == true ? 0.97 : 1)
                * (ph?.Is("Preventer") == true ? 0.96 : 1) * Math.Clamp(1 - 0.05 * edge, 0.8, 1.2), StaffEffects.InjuryRiskFactor(t, college: college));
            Assert.Equal((1.25 - med / 20.0 * 0.5) * (ph?.Is("Healer") == true ? 0.93 : 1) * (sc?.Is("Builder") == true ? 0.97 : 1) * Math.Clamp(1 - 0.06 * edge, 0.76, 1.24), StaffEffects.RecoveryFactor(t));
            var b = StaffEffects.Balance(t, college);
            Assert.Equal(StaffEffects.InjuryRiskFactor(t, college: college), b.Injuries, 12);
            Assert.Equal(StaffEffects.RecoveryFactor(t), b.TimeOut, 12);
            Assert.Equal(StaffEffects.PracticeGrowth(t), b.Growth, 12);
        }
        Same(s.HumanTeam);
        Assert.True(StaffEffects.Balance(s.HumanTeam, college).Practice.Injuries > 1.2);
        var post = s.HumanTeam.Staff.ToList();
        foreach (var gone in post) { s.HumanTeam.Staff.Remove(gone); Same(s.HumanTeam); }
        s.HumanTeam.Staff.AddRange(post);
        foreach (var t in s.League.Teams) Same(t);

        // Ten men: the page's total is the old formula written out, and it decides the engine's roll.
        var on = s.RiskDay; int hurt = 0;
        foreach (var p in s.HumanTeam.Roster.Take(10))
        {
            p.Injury = null;
            int age = p.Age(on);
            double by = cfg.InjuryBaseRate * (31 / 30.0) * (0.6 + p.Hidden.InjuryProneness / 20.0 * 0.8) * (age <= 25 ? 0.9 : age <= 30 ? 1 : 1 + (age - 30) * 0.08) * (1.25 - p.Attributes[Attr.Durability] / 20.0 * 0.5)
                * StaffEffects.InjuryRiskFactor(s.HumanTeam, college: college) * (1 + cfg.TiredInjuryWeight * s.TirednessOn(p, on)) * 0.75;
            var risk = InjuryRisk.Of(p, 31, on, cfg, s.HumanTeam, college, 0.75);
            Assert.Equal(by, risk.Chance(cfg.InjuryBaseRate));
            var home = InjuryRisk.Of(p, 31, on);   // a national tournament's
            Assert.Equal(cfg.TournamentInjuryBaseRate * (31 / 30.0) * home.Proneness * home.Age * home.Durability, home.Chance(cfg.TournamentInjuryBaseRate));
            Assert.Equal(risk.Total / 0.75 * InjuryEngine.ShortBenchRisk(s.HumanTeam, on), s.InjuryRiskOf(p, 31, on).Total, 9);
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var kept = Enum.GetValues<Attr>().Select(a => p.Attributes[a]).ToArray(); int history = p.InjuryHistory.Count;
                var line = new PlayerLine { Player = p, Seconds = 31 * 60 };
                bool rolled = new InjuryEngine(cfg, college).Roll(p, line, on, new Rng(seed), s.HumanTeam, 0.75) != null;
                Assert.Equal(new Rng(seed).Chance(by), rolled);
                if (rolled) hurt++;
                p.Injury = null; if (p.InjuryHistory.Count > history) p.InjuryHistory.RemoveAt(history);
                foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = kept[(int)a];
            }
        }
        Assert.InRange(hurt, 10, 190);
    }

    [Fact]
    public void Blocks_and_words_agree_and_a_change_reads_the_right_way()
    {
        foreach (var (x, level, word) in new[] { (0.0, 0, "None"), (0.3, 1, "Low"), (0.7, 2, "Low"), (1.0, 3, "Normal"), (1.2, 4, "Raised"), (1.5, 5, "High") })
            Assert.Equal((level, word), (InjuryRisk.Level(x), InjuryRisk.Word(x)));
        Assert.Equal("+16%", new Impact(1.16).Text); Assert.Equal("−6%", new Impact(0.942).Text); Assert.Equal("0%", new Impact(1.0015).Text); Assert.Equal("–", new Impact(1.0015).Short);
        Assert.False(new Impact(1.2).Helps); Assert.True(new Impact(1.2, MoreIsGood: true).Helps); Assert.True(new Impact(0.8).Helps);
        Assert.True(new Impact(0.8).Needle < 0 && new Impact(1.2).Needle > 0); Assert.Equal(0, new Impact(1).Needle); Assert.Equal(86, new Impact(4).Needle); Assert.Equal(1, new Impact(4).Reach);
    }

    [Avalonia.Headless.XUnit.AvaloniaTheory]
    [InlineData("nba", 60)] [InlineData("college", 45)] [InlineData("abroad", 30)]
    public void The_three_screens_in_every_world(string kind, int days)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null; var problems = new List<string>();
        try
        {
            var s = Career(kind); var t = s.HumanTeam;
            for (int i = 0; i < days; i++) s.AdvanceDay();
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            T Named<T>(string name) where T : Control => w.GetVisualDescendants().OfType<T>().Single(c => c.Name == name && c.IsEffectivelyVisible);
            void Sizes(string name)
            {
                foreach (var (wd, h, scale) in new[] { (1480.0, 900.0, 1.0), (1280.0, 800.0, 1.0), (1280.0, 800.0, 1.3) })
                {
                    w.ApplyScale(scale); w.Width = wd; w.Height = h; Settle();
                    problems.AddRange(LayoutCheck.Scan(w).Select(x => $"{kind} {name} {wd}/{scale}: {x}"));
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } dir) continue;
                    Directory.CreateDirectory(dir); w.CaptureRenderedFrame(); Settle();
                    using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run613-{kind}-{name}-{wd}{(scale > 1 ? "-130" : "")}.png"));
                }
                w.ApplyScale(1); w.Width = 1480; w.Height = 900; Settle();
            }

            // ---- Staff & Training
            vm.Navigate("Staff & Training");
            var st = Assert.IsType<StaffViewModel>(vm.CurrentPage); st.Tab = StaffViewModel.BalanceTab; Settle();
            var plan = t.Training; int had = plan.Intensity; string? week = plan.Week;
            double Inj() => st.BalanceDials[0].Value.Factor;
            Assert.Equal(StaffEffects.InjuryRiskFactor(t, college: s.InCollege), Inj(), 9);
            Assert.Equal(StaffEffects.RecoveryFactor(t), st.BalanceDials[1].Value.Factor, 9);
            Assert.Equal(s.InCollege ? 2 : 3, st.StaffBalance.Count);
            Assert.Contains(w.GetVisualDescendants().OfType<TextBlock>(), x => x.IsEffectivelyVisible && x.Text == st.BalanceDials[0].Value.Text);
            Assert.Equal(3, w.GetVisualDescendants().OfType<ImpactDial>().Count(d => d.IsEffectivelyVisible && d.Bounds.Width > 100));
            _out.WriteLine($"{kind} today: {string.Join(" · ", st.BalanceDials.Select(d => $"{d.Name} {d.Value.Text}"))} | {string.Join(" | ", st.StaffBalance.Prepend(st.PracticeBalance!).Select(r => $"{r.Name} ({r.State}) {r.Injuries.Short} {r.TimeOut.Short} {r.Growth.Short}"))}");
            Assert.False(st.CanSetBalance);
            Sizes("balance");

            // The slider is a preview: the plan doesn't move until it is set.
            double today = Inj();
            Named<Slider>("BalanceSlider").Value = 100; Settle();
            Assert.True(Inj() > today * 1.3); Assert.Equal("heavy", st.PracticeBalance!.State);
            Assert.Equal((had, week), (plan.Intensity, plan.Week));
            Assert.Contains("Preview", st.BalanceNote);
            Sizes("hardest");
            st.BalancePills[3].Go.Execute(null); Settle();
            Assert.True(Inj() < today); Assert.True(st.BalanceDials[2].Value.Factor < 1);
            Assert.Equal((had, week), (plan.Intensity, plan.Week));
            st.BalanceLoad = 80; Settle();
            Assert.True(Named<Button>("SetBalance").IsEffectivelyEnabled);
            double previewed = Inj();
            st.SetBalanceWeekCommand.Execute(null); Settle();
            Assert.Equal(80, plan.Intensity); Assert.Equal(previewed, Inj(), 9); Assert.Contains("keep it up", st.BalanceNote); Assert.False(st.CanSetBalance);
            st.BalancePills[0].Go.Execute(null); Settle();
            Assert.Equal(today, Inj(), 9);   // today's legs haven't changed yet
            Assert.False(st.CanSetBalance);   // today's legs aren't the week's load, and nothing was previewed: one click mustn't replace the week
            // A post emptied moves its own bar, and no other.
            double physioWas = st.StaffBalance[1].TimeOut.Factor, strength = st.StaffBalance[0].Injuries.Factor;
            s.FireStaff(t.Staff.First(x => x.Role == StaffRole.Physio)); st.Refresh(); Settle();
            Assert.Equal("empty post", st.StaffBalance[1].State); Assert.Equal(1.25, st.StaffBalance[1].TimeOut.Factor, 9);
            Assert.NotEqual(physioWas, st.StaffBalance[1].TimeOut.Factor); Assert.Equal(strength, st.StaffBalance[0].Injuries.Factor);
            st.DelegateTraining = true; st.BalanceLoad = 20; Settle();
            Assert.False(st.CanSetBalance); Assert.Contains("development coach", st.SetBalanceReason); Assert.NotEqual(20, plan.Intensity);
            st.DelegateTraining = false;

            // ---- Rotation: the blocks follow the minutes, and agree with his page.
            vm.Navigate("Rotation"); var rot = Assert.IsType<RotationViewModel>(vm.CurrentPage); rot.View = "Cards"; Settle();
            foreach (var r in rot.MinuteRows) Assert.Equal(!r.Healthy || r.Minutes <= 0 ? 0 : InjuryRisk.Level(s.InjuryRiskOf(r.Player, r.Minutes, RotationViewModel.SuggestDate(s, t)).Total), r.RiskLevel);
            _out.WriteLine($"{kind} rotation: {string.Join(", ", rot.MinuteRows.Select(r => $"{r.ShortName} {r.Minutes:0}:{r.RiskLevel}"))}");
            Sizes("rotation");
            var man = rot.MinuteRows.First(r => r.Healthy && r.Minutes > 20);
            var blocks = w.GetVisualDescendants().OfType<RiskBlocks>().First(b => b.IsEffectivelyVisible && b.DataContext == man);
            int level = man.RiskLevel; Assert.Equal(level, blocks.Level);
            while (man.CanLess && man.Minutes > 4) man.LessCommand.Execute(null);
            Settle(); Assert.True(man.RiskLevel < level); Assert.Equal(man.RiskLevel, blocks.Level);
            rot.View = "Full table"; Settle(); Sizes("rotation-table");
            double minutes = man.Minutes;

            // ---- His page: from the Fitness tile.
            vm.ShowPlayer(man.Player); var page = Assert.IsType<PlayerViewModel>(vm.CurrentPage); Settle();
            page.Tiles.Single(x => x.Key == "FITNESS").Go!.Execute(null); Settle();
            Assert.True(page.IsRisk); Assert.Equal(minutes, page.RiskMinutes); Assert.Equal(6, page.RiskRows.Count);
            Assert.Equal(man.RiskLevel, InjuryRisk.Level(page.Risk.Factor));
            Assert.Equal(page.Risk.Factor, page.RiskRows.Aggregate(1.0, (x, r) => x * r.Value.Factor), 9);
            Named<Slider>("RiskSlider").Value = 30; Settle();
            Assert.Equal(1, page.RiskRows[0].Value.Factor, 9); Assert.Equal(minutes, man.Minutes);
            Sizes("player");
            // Benched: his page says 0, as Rotation does.
            while (man.Minutes > 0) man.LessCommand.Execute(null);
            var benched = new PlayerViewModel(vm, man.Player); Assert.Equal(0, benched.RiskMinutes); Assert.Equal("NONE", benched.RiskWord);
            foreach (var p in t.Roster.Take(10))
            {
                var q = new PlayerViewModel(vm, p);
                Assert.Equal(s.InjuryRiskOf(p, q.RiskMinutes, s.RiskDay).Total, q.Risk.Factor, 9);
                _out.WriteLine($"  {p.Name} {p.Age(s.Today)}: {q.RiskMinutes:0} min {q.Risk.Text} {q.RiskWord} | {string.Join(" ", q.RiskRows.Select(r => $"{r.Name} ({r.State}) {r.Value.Short}"))}");
            }
            // Another club's man, a free agent, and nobody after retirement.
            var other = s.InCollege ? s.World.College!.Programs.First(x => x != t).Roster[0] : s.League.Teams.First(x => x != t).Roster[0];
            var away = new PlayerViewModel(vm, other);
            Assert.True(away.HasRisk); Assert.Equal(s.InCollege ? 5 : 6, away.RiskRows.Count);
            if (!s.InCollege) Assert.Equal("if he joined you", away.RiskRows[^1].State);
            if (s.League.FreeAgents.FirstOrDefault() is { } free) Assert.True(new PlayerViewModel(vm, free).HasRisk);
            s.League.Retired.Add(other); Assert.False(new PlayerViewModel(vm, other).HasRisk); Assert.Equal(4, new PlayerViewModel(vm, other).Tabs.Count);

            // Out of work: no club to balance.
            s.Fire(); vm.Navigate("Home"); var none = new StaffViewModel(vm); none.Refresh();
            Assert.False(none.HasBalance); Assert.Empty(none.BalanceDials);
            Assert.Equal(5, new PlayerViewModel(vm, t.Roster[0]).RiskRows.Count);
        }
        finally { window?.Close(); AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
        foreach (var x in problems) _out.WriteLine(x);
        Assert.Empty(problems);
    }

    /// <summary>Opening the three pages and moving their sliders changes nothing: the days after are the same as an untouched career's.</summary>
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Looking_changes_nothing()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            string Story(bool look)
            {
                var s = Career("nba"); for (int i = 0; i < 30; i++) s.AdvanceDay();
                if (look)
                {
                    var vm = new MainViewModel(); vm.AttachSession(s);
                    vm.Navigate("Staff & Training"); var st = (StaffViewModel)vm.CurrentPage!; st.Tab = StaffViewModel.BalanceTab;
                    foreach (int x in new[] { 100, 3, 77 }) st.BalanceLoad = x;
                    foreach (var pill in st.BalancePills.ToList()) pill.Go.Execute(null);
                    vm.Navigate("Rotation"); foreach (var r in ((RotationViewModel)vm.CurrentPage!).MinuteRows) _ = (r.RiskLevel, r.RiskTip);
                    foreach (var p in s.HumanTeam.Roster) { var page = new PlayerViewModel(vm, p); page.RiskMinutes = 41; page.RiskMinutes = 2; }
                }
                for (int i = 0; i < 12; i++) s.AdvanceDay();
                return string.Join("\n", s.League.Teams.SelectMany(t => t.Roster).Select(p => $"{p.Id} {p.Injury?.Name} {p.Injury?.ReturnDate} {p.Tired} {(s.Stats.TryGetValue(p.Id, out var x) ? x.Points : 0)}"))
                    + $"|{s.MyRecord.Wins}-{s.MyRecord.Losses}|{s.HumanTeam.Training.Intensity}|{s.HumanTeam.Training.Load?.Encode()}|{s.HumanTeam.DepthChart == null}";
            }
            Assert.Equal(Story(false), Story(true));
        }
        finally { AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    /// <summary>After the last game and in the summer nobody practises: the tab says so, and promises nothing from today.</summary>
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void In_the_summer_it_promises_nothing_before_the_autumn()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var s = Career("nba"); while (s.Phase != SessionPhase.Offseason) s.AdvanceDay();
            var vm = new MainViewModel(); vm.AttachSession(s); vm.Navigate("Staff & Training"); var st = (StaffViewModel)vm.CurrentPage!;
            Assert.Contains("last season", st.BalanceNote);
            st.BalanceLoad = 90; Assert.Contains("autumn", st.BalanceNote); Assert.Contains("autumn", st.SetBalanceTip);
            st.BalancePills[1].Go.Execute(null); Assert.Contains("autumn", st.BalanceNote); Assert.Contains("autumn", st.BalancePills[1].Tip);
            var page = new PlayerViewModel(vm, s.HumanTeam.Roster[0]);
            Assert.Null(s.NextClubGame); Assert.DoesNotContain("the game on", page.RiskRows.Single(r => r.Name == "Tired legs").Tip);
            // A short side is spared, and his page says so.
            foreach (var p in s.HumanTeam.Roster.Skip(6)) p.Injury = new Injury { Name = "Knee", Severity = InjurySeverity.Severe, Occurred = s.Today, ReturnDate = s.RiskDay.AddDays(60) };
            foreach (var p in s.HumanTeam.Roster.Take(6)) { p.Injury = null; p.AwayUntil = null; }
            page = new PlayerViewModel(vm, s.HumanTeam.Roster[0]) { RiskMinutes = 30 };
            Assert.True(page.Risk.Factor > 0); Assert.Equal(0.5, page.RiskRows.Single(r => r.Name == "Short bench").Value.Factor, 9);
            Assert.Equal(page.Risk.Factor, page.RiskRows.Aggregate(1.0, (x, r) => x * r.Value.Factor), 9);
            Assert.Contains("when back", new PlayerViewModel(vm, s.HumanTeam.Roster[^1]).Tiles.Single(t => t.Key == "FITNESS").Link);
        }
        finally { AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    /// <summary>A national side's games don't read the club's risk: no blocks in either view, and the club's come back with the switch.</summary>
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_national_side_shows_no_blocks()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? window = null;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var s = Career("college"); while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
            Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
            var vm = new MainViewModel(); var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); vm.AttachSession(s);
            (int Blocks, bool Head, bool Column) Seen(string view)
            {
                vm.Navigate("Rotation"); ((RotationViewModel)vm.CurrentPage!).View = view;
                for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); }
                var all = w.GetVisualDescendants().ToList();
                return (all.OfType<RiskBlocks>().Count(b => b.IsEffectivelyVisible), all.OfType<TextBlock>().Any(x => x.Name == "RiskHead" && x.IsEffectivelyVisible),
                    all.OfType<DataGrid>().Single(g => g.Name == "RotationTable").Columns.Single(c => Equals(c.Header, "Injury risk")).IsVisible);
            }
            var club = Seen("Cards"); Assert.True(club.Blocks > 8 && club.Head && club.Column); Assert.True(Seen("Full table").Blocks > 0);
            vm.ToggleNationCommand.Execute(null); Assert.True(vm.NationActive);
            Assert.Equal((0, false, false), Seen("Cards")); Assert.Equal((0, false, false), Seen("Full table"));
            vm.SetNationActive(false); Assert.Equal(club, Seen("Cards"));
        }
        finally { window?.Close(); AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
