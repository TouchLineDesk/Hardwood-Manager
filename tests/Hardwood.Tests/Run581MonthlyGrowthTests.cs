using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>K110 B (run 581): players improve month by month during the season; the year's total is the one a single summer gave.</summary>
[Collection(SharedUiState.Name)]
public class Run581MonthlyGrowthTests
{
    private readonly ITestOutputHelper _out;
    public Run581MonthlyGrowthTests(ITestOutputHelper output) => _out = output;

    private static readonly DateOnly Autumn = new(2026, 10, 1), Summer = new(2027, 7, 1);
    private static IEnumerable<DateOnly> Months => MonthlyGrowth.Days(Autumn, new DateOnly(2027, 6, 30));

    private static List<Player> Men(int count, int ageInJuly, int ca, int pa)
    {
        var gen = new PlayerGenerator(new Rng(581));
        return Enumerable.Range(0, count).Select(_ =>
        {
            var p = gen.Generate(Position.SF, ca, ageInJuly - 1, Autumn);
            var q = new Player { Id = p.Id, FirstName = p.FirstName, LastName = p.LastName, BirthDate = Summer.AddYears(-ageInJuly).AddDays(-60), PrimaryPosition = p.PrimaryPosition, HeightCm = p.HeightCm, WingspanCm = p.WingspanCm, WeightKg = p.WeightKg, CurrentAbility = ca, PotentialAbility = pa };
            foreach (var a in AttrInfo.All) q.Attributes[a] = p.Attributes[a];
            return q;
        }).ToList();
    }

    [Fact]
    public void The_growth_days_are_the_first_of_each_month_from_November_to_June()
    {
        Assert.Equal(new[] { 11, 12, 1, 2, 3, 4, 5, 6 }, Months.Select(d => d.Month));
        Assert.All(Months, d => Assert.Equal(Summer, MonthlyGrowth.SummerOf(d)));
        Assert.False(MonthlyGrowth.FallsOn(new(2027, 7, 1)));
        Assert.False(MonthlyGrowth.FallsOn(new(2026, 11, 2)));
    }

    [Theory]
    [InlineData(20, 100, 150, 24)]
    [InlineData(22, 130, 185, 30)]
    [InlineData(24, 120, 140, 15)]
    [InlineData(27, 120, 126, 20)]
    [InlineData(29, 130, 134, 25)]
    [InlineData(32, 140, 140, 25)]
    public void A_year_in_months_adds_up_to_a_year_in_one_summer(int age, int ca, int pa, double mpg)
    {
        const int N = 6000;
        var cfg = new DevelopmentConfig();
        var once = Men(N, age, ca, pa); var monthly = Men(N, age, ca, pa);
        var dev = new DevelopmentEngine(new Rng(7), cfg);
        foreach (var p in once) dev.Develop(p, Summer, mpg);
        var dev2 = new DevelopmentEngine(new Rng(7), cfg);
        int down = 0, moved = 0; double inSeason = 0;
        foreach (var p in monthly)
        {
            foreach (var d in Months)
            {
                int was = p.CurrentAbility;
                MonthlyGrowth.Pro(p, d, mpg, 10, null, 1, 99, cfg);
                Assert.True(p.CurrentAbility >= was, "nobody loses ability in season");
                if (d.Month == 1 && p.CurrentAbility > ca) moved++;
            }
            int june = p.CurrentAbility; inSeason += june - ca;
            var r = dev2.Develop(p, Summer, mpg);
            Assert.Equal(ca, r.OldCa); Assert.Null(p.Growth);
            if (june > ca && p.CurrentAbility < june) down++;
        }
        double a = once.Average(p => p.CurrentAbility - ca), b = monthly.Average(p => p.CurrentAbility - ca);
        double sa = Sd(once), sb = Sd(monthly), at = Attrs(once), bt = Attrs(monthly);
        double ma = Group(once, AttrGroup.Mental), mb = Group(monthly, AttrGroup.Mental);
        _out.WriteLine($"age {age} {ca}/{pa}: once {a:0.00} (sd {sa:0.00}), monthly {b:0.00} (sd {sb:0.00}), by June {inSeason / N:0.00}; moved by January {moved / (double)N:P0}; fell back in July {down}; attributes {at:0.000} v {bt:0.000}, mental {ma:0.00} v {mb:0.00}");
        Assert.InRange(b - a, -0.3, 0.3);
        Assert.InRange(sb - sa, -0.3, 0.3);
        Assert.InRange(bt - at, -0.1, 0.1);
        Assert.InRange(mb - ma, -0.15, 0.15);
        Assert.True(down <= N / 200, $"{down} of {N} gained in season and lost it in July");
        double Sd(List<Player> l) { double m = l.Average(p => p.CurrentAbility); return Math.Sqrt(l.Average(p => (p.CurrentAbility - m) * (p.CurrentAbility - m))); }
        double Attrs(List<Player> l) => l.Average(p => AttrInfo.All.Average(x => (double)p.Attributes[x]));
        double Group(List<Player> l, AttrGroup g) => l.Average(p => p.Attributes.Average(g));
    }

    [Fact]
    public void A_college_year_in_months_adds_up_to_one_summer_and_a_senior_waits()
    {
        double Year(bool months, out double byJanuary)
        {
            var gen = new PlayerGenerator(new Rng(5), 1);
            var c = CollegeWorld.Generate(gen, new Rng(6), Autumn, real: true);
            var men = c.Programs.SelectMany(t => t.Roster).Where(p => p.Age(Summer) is >= 19 and <= 21).ToList();
            var seniors = c.Programs.SelectMany(t => t.Roster).Where(p => p.Age(Summer) >= CollegeWorld.GraduateAge).ToList();
            var was = men.Concat(seniors).ToDictionary(p => p.Id, p => p.CurrentAbility);
            byJanuary = 0;
            if (months)
                foreach (var d in Months)
                {
                    c.GrowMonth(d, 31);
                    if (d.Month == 1) byJanuary = c.Programs.Average(t => t.Roster.Count(p => was.TryGetValue(p.Id, out int w) && p.CurrentAbility > w));
                }
            Assert.All(seniors, p => Assert.Equal(was[p.Id], p.CurrentAbility));
            c.Summer(Summer, new List<Player>(), gen, new DevelopmentEngine(new Rng(8)), new Rng(9));
            Assert.All(men, p => Assert.Null(p.Growth));
            return men.Average(p => p.CurrentAbility - was[p.Id]);
        }
        double once = Year(false, out _), monthly = Year(true, out double jan);
        _out.WriteLine($"college: once {once:0.00}, monthly {monthly:0.00}; men a program up by January {jan:0.0}");
        Assert.InRange(monthly - once, -0.3, 0.3);
        Assert.True(jan >= 3, $"{jan:0.0}");
    }

    [Fact]
    public void Minutes_and_training_in_a_month_count_for_that_month()
    {
        var cfg = new DevelopmentConfig();
        double Gain(Func<DateOnly, double> mpg, Func<DateOnly, double> quality)
        {
            var men = Men(3000, 21, 100, 160);
            foreach (var p in men) foreach (var d in Months) MonthlyGrowth.Pro(p, d, mpg(d), quality(d), null, 1, 5, cfg);
            return men.Average(p => p.CurrentAbility - 100);
        }
        double bench = Gain(_ => 5, _ => 10), starter = Gain(_ => 32, _ => 10), good = Gain(_ => 5, _ => 18), goodToMarch = Gain(_ => 5, d => d.Month is >= 11 or <= 2 ? 18 : 10);
        _out.WriteLine($"bench {bench:0.00}, starter {starter:0.00}, good staff {good:0.00}, good staff to February {goodToMarch:0.00}");
        Assert.True(starter > bench + 2);
        Assert.InRange(goodToMarch, bench + 0.2, good - 0.2);
    }

    /// <summary>A mental or physical focus adds a yearly extra: each month he works on it counts for its ninth, whatever he works on in July.</summary>
    [Theory]
    [InlineData(22, AttrGroup.Mental)]
    [InlineData(22, AttrGroup.Physical)]
    [InlineData(33, AttrGroup.Physical)]
    public void A_yearly_focus_counts_by_the_months_he_spent_on_it(int age, AttrGroup g)
    {
        var cfg = new DevelopmentConfig();
        double Gain(Func<DateOnly, bool> on, bool july)
        {
            var men = Men(12000, age, 120, 140); double was = men.Average(p => p.Attributes.Average(g));
            var dev = new DevelopmentEngine(new Rng(3), cfg);
            foreach (var p in men)
            {
                foreach (var d in Months) MonthlyGrowth.Pro(p, d, 20, 10, on(d) ? g : null, 1, 5, cfg);
                dev.Develop(p, Summer, 20, 10, july ? g : null);
            }
            return men.Average(p => p.Attributes.Average(g)) - was;
        }
        double none = Gain(_ => false, false), all = Gain(_ => true, true), months = Gain(_ => true, false), last = Gain(_ => false, true);
        _out.WriteLine($"{age} {g}: none {none:0.000}, all year {all:0.000}, the months only {months:0.000}, July only {last:0.000}");
        double extra = all - none;
        Assert.InRange(extra, 0.15, 0.35);
        Assert.InRange((months - none) / extra, 0.78, 1.0);
        Assert.InRange((last - none) / extra, 0.0, 0.22);
    }

    [Fact]
    public void A_season_moves_players_by_midseason_and_a_save_keeps_the_year()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hw-581-{Guid.NewGuid():N}.hwsave"), older = path + "-old.hwsave";
        try
        {
            var s = GameSession.NewGame(31, 1, path);
            var start = s.League.Teams.SelectMany(t => t.Roster).ToDictionary(p => p.Id, p => p.CurrentAbility);
            while (s.Today < new DateOnly(2027, 1, 2)) s.AdvanceDay();
            var moved = s.League.Teams.Select(t => t.Roster.Count(p => start.TryGetValue(p.Id, out int ca) && p.CurrentAbility > ca)).ToList();
            _out.WriteLine($"up by Jan 2: {moved.Average():0.0} a club (least {moved.Min()}); {string.Join(", ", s.League.AllActivePlayers.OrderByDescending(p => p.CurrentAbility).Take(8).Select(p => $"{p.Name} {start.GetValueOrDefault(p.Id)}→{p.CurrentAbility}"))}");
            Assert.True(moved.Average() >= 3, $"{moved.Average():0.0}");
            Assert.All(s.League.AllActivePlayers.Where(p => start.ContainsKey(p.Id)), p => Assert.True(p.CurrentAbility >= start[p.Id]));
            Assert.All(s.League.AllActivePlayers, p => Assert.Equal(p.CurrentAbility - start.GetValueOrDefault(p.Id, p.CurrentAbility), start.ContainsKey(p.Id) ? GameSession.GrownThisSeason(p) : 0));
            Assert.Contains(s.World.Players, p => p.Growth is { Grown: > 0 });
            Assert.Contains(s.World.College!.Players, p => p.Growth is { Grown: > 0 });

            s.SaveNow();
            File.Copy(path, older);
            var back = GameSession.Load(path);
            var was = s.League.AllActivePlayers.Concat(s.World.Players).Concat(s.World.College.Players).DistinctBy(p => p.Id).ToDictionary(p => p.Id, p => (p.CurrentAbility, p.Growth));
            var now = back.League.AllActivePlayers.Concat(back.World.Players).Concat(back.World.College!.Players).DistinctBy(p => p.Id).ToDictionary(p => p.Id, p => (p.CurrentAbility, p.Growth));
            Assert.Equal(was.Count, now.Count);
            Assert.All(was, kv => Assert.Equal(kv.Value, now[kv.Key]));

            // Playing on equals loading, over two more growth days.
            string Everyone(GameSession x) => string.Join("\n", x.League.AllActivePlayers.Concat(x.World.Players).Concat(x.World.College!.Players).DistinctBy(p => p.Id).OrderBy(p => p.Id)
                .Select(p => $"{p.Id} {p.CurrentAbility} {p.Growth} {string.Join(",", AttrInfo.All.Select(a => p.Attributes[a]))}"));
            while (s.Today < new DateOnly(2027, 3, 2)) s.AdvanceDay();
            while (back.Today < new DateOnly(2027, 3, 2)) back.AdvanceDay();
            Assert.True(Everyone(s) == Everyone(back), "a loaded career grows its players differently");

            // A save from before run 581 has no such key: the year starts from where he is, and goes on.
            using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={older};Pooling=False"))
            {
                conn.Open(); using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM people_meta WHERE key = 'growth'"; Assert.Equal(1, cmd.ExecuteNonQuery());
            }
            var old = GameSession.Load(older);
            Assert.All(old.League.AllActivePlayers, p => Assert.Null(p.Growth));
            var then = old.League.AllActivePlayers.ToDictionary(p => p.Id, p => p.CurrentAbility);
            while (old.Today < new DateOnly(2027, 2, 2)) old.AdvanceDay();
            Assert.Contains(old.League.AllActivePlayers, p => p.Growth != null);
            Assert.All(old.League.AllActivePlayers.Where(p => then.ContainsKey(p.Id)), p => Assert.InRange(p.CurrentAbility - then[p.Id], 0, 4));
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) try { File.Delete(f); } catch (IOException) { } }
    }

    [Fact]
    public void The_summer_settles_every_record_and_looks_to_the_next_year()
    {
        var s = GameSession.NewGame(31, 1, null);
        for (int i = 0; i < 330 && s.Phase != SessionPhase.Offseason; i++) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        Assert.All(s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.World.Players).Concat(s.World.College!.Players), p => Assert.Null(p.Growth));
        Assert.Equal(new DateOnly(2028, 7, 1), s.GrowthSummer);
        var note = s.Inbox.Where(m => m.Body.Contains("Player development since the autumn")).Select(m => m.Body).FirstOrDefault();
        _out.WriteLine(note ?? "nobody moved six points");
    }

    /// <summary>In college, and in a summer your nation's tournament holds (the season's year has moved on by then).</summary>
    [Fact]
    public void A_college_summer_and_a_held_one_look_to_the_next_year_too()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var s = GameSession.NewGame(31, world.College!.Programs.First(t => t.City == "Dayton").Id, null);
        Assert.Equal(new DateOnly(2027, 7, 1), s.GrowthSummer);
        for (int i = 0; i < 330 && s.Phase != SessionPhase.Offseason; i++) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        Assert.Equal(new DateOnly(2028, 7, 1), s.GrowthSummer);
        Assert.All(s.HumanTeam.Roster, p => Assert.Equal(s.World.College!.ExpectedGrowth(s.HumanTeam, p, new DateOnly(2028, 7, 1)), s.Projection(p)));

        var (held, _) = Run327TournamentLiveTests.HeldAtTheOpener(null);
        Assert.Equal((SessionPhase.Offseason, 2027, new DateOnly(2028, 7, 1)), (held.Phase, held.League.Season, held.GrowthSummer));
    }

    /// <summary>The pages say what he has gained this season and what is still to come.</summary>
    [AvaloniaFact]
    public void The_pages_tell_the_season_so_far()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null; var problems = new List<string>();
        try
        {
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show();
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Look(string name)
            {
                foreach (var (wd, h, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.0), (1280, 800, 1.3) })
                {
                    w.ApplyScale(scale); w.Width = wd; w.Height = h; Settle();
                    problems.AddRange(LayoutCheck.Scan(w).Select(x => $"{name} {wd} {scale}: {x}"));
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } dir) continue;
                    Directory.CreateDirectory(dir);
                    using (w.CaptureRenderedFrame()) { }
                    using var frame = w.CaptureRenderedFrame(); frame?.Save(Path.Combine(dir, $"run581-{name}-{wd}-{scale * 100:0}.png"));
                }
                w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();
            }
            bool Shown(string text) => w.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text?.Replace(Hardwood.Desktop.Controls.WholeNumbers.Joiner.ToString(), "").Contains(text) == true);   // a joined number (H1016)

            foreach (bool college in new[] { false, true })
            {
                var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
                int id = college ? world.College!.Programs.First(t => t.City == "Dayton").Id : league.Teams.First(t => t.Abbreviation == "SAS").Id;
                var s = GameSession.NewGame(31, id, null); string kind = college ? "college" : "nba";
                while (s.Today < new DateOnly(2027, 1, 2)) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
                vm.AttachSession(s); Settle();
                var man = s.HumanTeam.Roster.OrderByDescending(GameSession.GrownThisSeason).ThenBy(p => p.Id).First();
                int grown = GameSession.GrownThisSeason(man);
                double ahead = s.Projection(man).Change;
                _out.WriteLine($"{kind}: {man.Name} +{grown}, {ahead:0.0} to come, now {man.CurrentAbility}/{man.PotentialAbility}");
                Assert.True(grown >= 2 && ahead > grown, "a third of the year is behind him");

                vm.ShowPlayer(man); Settle();
                Assert.True(Shown(college ? $"+{grown} so far, +{ahead:0} to come" : $"+{grown} this season"));
                Look($"{kind}-player");

                vm.Navigate("Staff & Training"); Settle();
                var st = (StaffViewModel)vm.CurrentPage!; st.Tab = StaffViewModel.TrainingTab; st.TrainingSub = StaffViewModel.FocusView; Settle();
                var row = st.Players.Single(r => r.Player == man);
                Assert.Equal(($"+{grown} so far", $"↗ +{ahead:0}"), (row.SoFar, row.Trend));
                w.GetVisualDescendants().OfType<ItemsControl>().Single(c => c.Name == "FocusRows").BringIntoView(); Settle();
                Look($"{kind}-focus");

                vm.Navigate("Roster"); Settle();
                var squad = (RosterViewModel)vm.CurrentPage!; squad.Selected = squad.Rows.Single(r => r.Player == man); Settle();
                Assert.True(Shown($"+{grown} this season"));
                Look($"{kind}-squad");
            }
            Assert.True(problems.Count == 0, string.Join("\n", problems.Distinct().Take(20)));
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
}
