using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Avalonia.Headless;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>W4 (run 243, `claude/world-stories-plan.md`): former players get new jobs. The save's own retirees (generated, a
/// real career in this save) join a book each summer; up to three of the summer's new staff candidates take a former
/// player's name (ratings, age, pay and contract unchanged), and some new head coaches are former players. Yours first; one
/// message at the start of the season; kept through a save. No random draw.</summary>
public class Run243SecondCareersTests
{
    private readonly ITestOutputHelper _out;
    public Run243SecondCareersTests(ITestOutputHelper output) => _out = output;

    private static readonly string[] Firsts = { "Thaddeus", "Corwin", "Lysander", "Ambrose", "Barnaby", "Evander", "Fitzgerald", "Osric", "Percival", "Quillon" };
    private static readonly string[] Lasts = { "Quillbrook", "Marrowfield", "Tenneby", "Ashgrove", "Wexlowe", "Hollingtree", "Brackwater", "Pellridge", "Stonecrop", "Varnham", "Oakhollow", "Thistlewood" };

    /// <summary>Retired generated players, one per age from <paramref name="youngest"/> upward (on <paramref name="on"/>).</summary>
    private static List<Player> AddRetirees(League league, int count, DateOnly on, int youngest = 33, int games = 600, int seasons = 8)
    {
        var list = new List<Player>();
        for (int i = 0; i < count; i++)
        {
            var p = new Player
            {
                Id = league.NextPlayerId++, FirstName = Firsts[i % Firsts.Length], LastName = Lasts[i % Lasts.Length] + (i >= Lasts.Length ? $"-{i}" : ""),
                BirthDate = on.AddYears(-(youngest + i % 28)).AddDays(-10), HeightCm = 200, WingspanCm = 210, WeightKg = 100,
                PrimaryPosition = (Position)(i % 5), CurrentAbility = 90, PotentialAbility = 100, RookieSeason = 2026,
            };
            league.Retired.Add(p);
            league.Careers[p.Id] = new CareerTotals { PlayerId = p.Id, Seasons = seasons, Games = games, Points = games * (8 + i % 12), AllStars = i % 5 == 0 ? 2 : 0, GamesByTeam = { [7] = games } };
            list.Add(p);
        }
        return list;
    }

    private static League NewLeague() => new() { Name = "Test", Season = 2030 };

    [Fact]
    public void New_staff_candidates_take_a_former_players_name_and_nothing_else_moves()
    {
        var league = NewLeague();
        var on = new DateOnly(2031, 6, 20);
        var gen = new StaffGenerator(new Rng(7));
        var fresh = Enumerable.Range(0, 40).Select(i => gen.Generate(league, (StaffRole)(i % 5), on, 10)).ToList();
        league.FreeStaff.AddRange(fresh);
        var before = fresh.ToDictionary(s => s.Id, s => (s.Role, s.Coaching, s.Development, s.Fitness, s.Medical, s.Scouting, s.Reputation, s.Salary, s.ContractYears, s.BirthDate, s.Name));
        var retirees = AddRetirees(league, 30, on);
        var book = new SecondCareerBook();
        // The tenth retiree played his last season for you: he goes first, whatever his career.
        var added = SecondCareers.Enrol(league, book, 2031, p => p == retirees[9] ? "he played his last season for you" : "", id => id == 7 ? "Boston Shamrocks" : null);
        Assert.Equal(30, added.Count);
        Assert.All(added, a => Assert.Contains("mostly with the Boston Shamrocks", a.Career));

        var placed = SecondCareers.ToStaff(league, book, fresh, on, id => retirees.FirstOrDefault(p => p.Id == id));
        Assert.InRange(placed.Count, 1, SecondCareers.MaxStaffPerSummer);
        foreach (var (who, st) in placed)
        {
            var p = retirees.Single(r => r.Id == who.PlayerId);
            Assert.Equal(p.Name, st.Name);
            Assert.NotEqual(StaffRole.Physio, st.Role);
            Assert.Equal(p.Age(on), st.Age(on));
            Assert.Equal("staff", who.Job);
            Assert.Equal(st.Id, who.StaffId);
            var b = before[st.Id];
            Assert.Equal((b.Role, b.Coaching, b.Development, b.Fitness, b.Medical, b.Scouting, b.Reputation, b.Salary, b.ContractYears, b.BirthDate),
                         (st.Role, st.Coaching, st.Development, st.Fitness, st.Medical, st.Scouting, st.Reputation, st.Salary, st.ContractYears, st.BirthDate));
            _out.WriteLine($"{SecondCareers.Who(who)} → {Staff.RoleName(st.Role)} · {SecondCareers.CardLine(who)}");
        }
        // Everyone else keeps his name, and yours went first if any candidate matched his age.
        Assert.All(fresh.Where(s => placed.All(x => x.Staff != s)), s => Assert.Equal(before[s.Id].Name, s.Name));
        if (fresh.Any(s => SecondCareers.Fits(s.Role) && s.Age(on) == retirees[9].Age(on)))
            Assert.Equal(retirees[9].Id, placed[0].Who.PlayerId);
        Assert.StartsWith("Former player · ", SecondCareers.CardLine(placed[0].Who));
        Assert.All(placed.Where(x => x.Who.IsYours), x => Assert.Equal("Former player · played for you", SecondCareers.CardLine(x.Who)));

        // A second call the same summer finds nobody new to place in the same candidates.
        var again = SecondCareers.ToStaff(league, book, fresh, on, id => retirees.FirstOrDefault(p => p.Id == id));
        Assert.All(again, x => Assert.DoesNotContain(placed, y => y.Staff == x.Staff));
    }

    [Fact]
    public void A_short_career_never_works_again_and_a_real_players_line_names_no_club()
    {
        var league = NewLeague();
        var on = new DateOnly(2031, 6, 20);
        var shortCareer = AddRetirees(league, 1, on, games: 90, seasons: 2)[0];
        var real = new Player { Id = league.NextPlayerId++, FirstName = "Stephen", LastName = "Curry", BirthDate = new DateOnly(1988, 3, 14), HeightCm = 188, WingspanCm = 192, WeightKg = 84 };
        league.Retired.Add(real);
        league.Careers[real.Id] = new CareerTotals { PlayerId = real.Id, Seasons = 19, Games = 1100, Points = 26000, Mvps = 2, Titles = 1, GamesByTeam = { [7] = 140 } };
        Assert.False(SecondCareers.CanWork(league, shortCareer));
        Assert.True(SecondCareers.CanWork(league, real));
        var sc = Assert.Single(SecondCareers.Enrol(league, new SecondCareerBook(), 2031, _ => "", _ => "Boston Shamrocks"));
        Assert.Equal("19 seasons, 2 MVPs, 23.6 ppg", sc.Career); // no club and no titles: the save doesn't know his whole past
    }

    [Fact]
    public void A_bench_goes_to_a_waiting_former_player_about_a_quarter_of_the_time_and_never_twice()
    {
        var league = NewLeague();
        var on = new DateOnly(2034, 1, 10);
        var retirees = AddRetirees(league, 12, on, youngest: 38);
        var book = new SecondCareerBook();
        SecondCareers.Enrol(league, book, 2031, _ => "", _ => null);
        // Retired this summer: too soon for a bench.
        var fresh = new SecondCareerBook();
        SecondCareers.Enrol(league, fresh, 2034, _ => "", _ => null);
        Assert.All(Enumerable.Range(0, 200), i => Assert.Null(SecondCareers.ForBench(league, fresh, $"Coach {i}", 31, on, id => retirees.First(p => p.Id == id), _ => false)));

        int hired = 0;
        var names = new HashSet<string>();
        for (int i = 0; i < 40; i++)
        {
            var sc = SecondCareers.ForBench(league, book, $"Drawn Name{i}", 31, on, id => retirees.First(p => p.Id == id), _ => false);
            // The same draw gives the same answer (a hash, not a random number).
            if (sc != null) { hired++; Assert.True(names.Add(sc.Name)); Assert.Equal("head coach", sc.Job); }
        }
        _out.WriteLine($"{hired} of 40 benches went to former players");
        Assert.InRange(hired, 3, 18);
        Assert.All(book.People.Where(x => x.Job == "head coach"), x => Assert.InRange(retirees.First(p => p.Id == x.PlayerId).Age(on), SecondCareers.MinCoachAge, SecondCareers.MaxCoachAge));
    }

    [Fact]
    public void A_former_player_on_a_bench_keeps_the_invented_name_he_replaced_spoken_for()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026);
        var s = GameSession.NewGame(31, probe.Teams.First().Id, savePath: null);
        var bench = s.League.Teams.First(t => t != s.HumanTeam);
        string before = bench.CoachName;
        bench.CoachName = "Quillon Varnham";
        s.League.SecondCareers.People.Add(new SecondCareer { PlayerId = 1, Name = "Quillon Varnham", Job = "head coach", DrawnName = before, Retired = 2024 });
        var names = (HashSet<string>)typeof(GameSession).GetMethod("AllBenchNames", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(s, null)!;
        // The name draws see the bench as the stream did: the invented name, not the former player's.
        Assert.Contains(before, names);
        Assert.DoesNotContain("Quillon Varnham", names);
        // Off the bench, he stands for nothing.
        bench.CoachName = before + " II";
        names = (HashSet<string>)typeof(GameSession).GetMethod("AllBenchNames", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(s, null)!;
        Assert.DoesNotContain(before, names);
    }

    [Fact]
    public void A_careers_summer_places_former_players_tells_the_news_once_and_a_reload_keeps_them()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run243-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026);
            int club = probe.Teams.OrderBy(t => QuickSim.Strength(t)).ElementAt(14).Id;
            var s = GameSession.NewGame(31, club, savePath: null);
            s.Job.Current!.TargetWins = 0;
            var summer = new DateOnly(s.League.Season + 1, 6, 1);
            var retirees = AddRetirees(s.League, 40, summer);
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
            Assert.Equal(SessionPhase.Offseason, s.Phase);

            var book = s.SecondCareerBook;
            Assert.True(book.People.Count >= 40);
            var staff = book.People.Where(x => x.Job == "staff").ToList();
            Assert.InRange(staff.Count, 1, SecondCareers.MaxStaffPerSummer);
            foreach (var sc in staff)
            {
                var st = s.League.FreeStaff.Concat(s.League.Teams.SelectMany(t => t.Staff)).Single(x => x.Id == sc.StaffId);
                Assert.Equal(sc.Name, st.Name);
                Assert.Same(sc, s.FormerPlayerOf(st));
            }

            s.Save = new Hardwood.Core.Persistence.SaveFile(path);
            s.SaveNow();
            var back = GameSession.Load(path);
            Assert.Equal(book.People.Select(x => $"{x.PlayerId}:{x.Job}:{x.StaffId}:{x.Career}"), back.SecondCareerBook.People.Select(x => $"{x.PlayerId}:{x.Job}:{x.StaffId}:{x.Career}"));
            Assert.Contains(s.League.Season + 1, back.SecondCareerBook.Summers);

            guard = 0;
            while (back.Phase == SessionPhase.Offseason && guard++ < 20) back.AdvanceOffseason();
            Assert.Equal(SessionPhase.Preseason, back.Phase);
            var hiredAway = back.SecondCareerBook.People.Where(x => x.Job == "staff" && x.ToldTeamId != null).ToList();
            var msg = back.Inbox.Where(m => m.Title == "Former players in new jobs").ToList();
            if (hiredAway.Count > 0)
            {
                var m = Assert.Single(msg);
                _out.WriteLine(m.Body);
                Assert.All(hiredAway, x => Assert.Contains(x.Name, m.Body));
                Assert.All(hiredAway, x => Assert.StartsWith("After playing:", back.SecondCareerLine(back.League.Retired.First(p => p.Id == x.PlayerId))));
            }
            else Assert.Empty(msg);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}

/// <summary>W4 (run 243): a former player's staff card says so, on the market and on your staff.</summary>
[Collection(SharedUiState.Name)]
public class Run243SecondCareerCardTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_former_players_staff_card_shows_his_playing_past()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var path = Path.Combine(Path.GetTempPath(), $"hw-run243-{Guid.NewGuid():N}.hwsave");
        var oldSettings = Hardwood.Desktop.AppSettings.Current; var oldPath = Hardwood.Desktop.AppSettings.FilePath;
        Hardwood.Desktop.AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        Hardwood.Desktop.AppSettings.Use(new Hardwood.Desktop.AppSettings { AutoPortraits = false });
        try
        {
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var best = s.League.FreeStaff.OrderByDescending(x => x.KeyAttribute).First();
            best.FirstName = "Quillon"; best.LastName = "Varnham";
            s.League.SecondCareers.People.Add(new SecondCareer { PlayerId = 1, Name = best.Name, Retired = 2026, Job = "staff", StaffId = best.Id,
                Career = "11 seasons, 2× All-Star, 17.0 ppg, mostly with the Boston Celtics", Yours = "he played his last season for you" });
            var vm = new Hardwood.Desktop.ViewModels.MainViewModel();
            var window = new Hardwood.Desktop.Views.MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            vm.Navigate("Staff & Training"); Settle();
            var st = Assert.IsType<Hardwood.Desktop.ViewModels.StaffViewModel>(vm.CurrentPage);
            st.Tab = Hardwood.Desktop.ViewModels.StaffViewModel.SearchTab; Settle();   // run 286: the market is its own tab
            var row = Assert.Single(st.Market, r => r.Staff == best);
            Assert.Equal("Former player · played for you", row.Past);
            Assert.Contains("mostly with the Boston Celtics", row.PastTip);
            Assert.All(st.Market.Where(r => r != row), r => Assert.False(r.HasPast));
            // Run 310 (Staff F2): the search is one table; a former player wears an "Ex-player" tag with his past as its tooltip.
            Assert.Equal("Ex-player", row.PastTag);
            Assert.Contains("mostly with the Boston Celtics", row.PastTagTip);
            var text = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Avalonia.Controls.TextBlock>()
                .Single(t => t.Text == row.PastTag && t.DataContext == row);
            Assert.True(text.IsEffectivelyVisible);
            if (Environment.GetEnvironmentVariable("HW_SHOTS") is { Length: > 0 } dir)
            {
                window.Height = 1500; Settle(); window.CaptureRenderedFrame(); Settle(); // a headless frame can lag one behind
                window.CaptureRenderedFrame()?.Save(Path.Combine(dir, "run243-staff.png"));
            }
            window.Close();
        }
        finally
        {
            Hardwood.Desktop.AppSettings.Use(oldSettings); Hardwood.Desktop.AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
