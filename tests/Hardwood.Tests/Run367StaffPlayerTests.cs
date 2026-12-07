using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 367 (queue item 15, `danny-staff-player-mockup-approved-dec5`): Staff &amp; Training's Overview and the Player page as drawn.</summary>
[Collection(SharedUiState.Name)]
public class Run367StaffPlayerTests
{
    private readonly ITestOutputHelper _out;
    public Run367StaffPlayerTests(ITestOutputHelper output) => _out = output;

    private static GameSession Club(string abbr, string? path = null)
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        return GameSession.NewGame(2026, league.Teams.First(t => t.Abbreviation == abbr).Id, path);
    }

    private static GameSession Career(string kind)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        return kind switch
        {
            "college" => Run282RecruitOutlookTests.Miami(),
            "abroad" => GameSession.NewGame(31, world.Competitions.First(c => c.Profile.Name.Contains("ACB")).Clubs[0].Id, null),
            _ => Club("BOS"),
        };
    }

    [Avalonia.Headless.XUnit.AvaloniaTheory]
    [InlineData("nba", 45)]
    [InlineData("college", 45)]
    [InlineData("abroad", 30)]
    public void Both_pages_in_every_world(string kind, int days)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        var problems = new List<string>();
        try
        {
            var s = Career(kind);
            for (int i = 0; i < days; i++) s.AdvanceDay();
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Sizes(string name)
            {
                foreach (var (wd, h, scale) in new[] { (1480.0, 900.0, 1.0), (1280.0, 800.0, 1.0), (1280.0, 800.0, 1.3) })
                {
                    w.ApplyScale(scale); w.Width = wd; w.Height = h; Settle();
                    problems.AddRange(LayoutCheck.Scan(w).Select(x => $"{kind} {name} {wd}/{scale}: {x}"));
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } dir) continue;
                    Directory.CreateDirectory(dir);
                    w.CaptureRenderedFrame(); Settle();
                    using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run367-{kind}-{name}-{wd}{(scale > 1 ? "-130" : "")}.png"));
                }
                w.ApplyScale(1); w.Width = 1480; w.Height = 900; Settle();
            }

            vm.Navigate("Staff & Training"); Settle();
            var st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            _out.WriteLine($"{kind}: {st.HeadLine} | {string.Join(" | ", st.Tiles.Select(t => $"{t.Key} {t.Value} {t.Sub}"))}");
            foreach (var l in st.Lines) _out.WriteLine($"  {l.Name} · {l.Role} · {l.Attr} {l.Number} · {l.Rank} · {l.Effect} · {l.Contract} · {l.Button}");
            _out.WriteLine($"  {string.Join(" | ", st.WeekTiles.Select(d => $"{d.Head} {d.Label} {d.Sub} {d.Load:0}"))} · {st.WeekLoad}");
            Assert.Equal(6, st.Lines.Count);
            Assert.Equal(7, st.WeekTiles.Count);
            // Ranks only where the league's clubs have a staff; contracts only end where the game ends them.
            Assert.All(st.Lines.Skip(1).Where(l => !l.Vacant), l => { Assert.Equal(kind == "nba", l.Rank.Length > 0); Assert.Equal(kind != "nba", l.Contract == "No end date"); });
            // "Find better" means somebody better would come.
            foreach (var l in st.Lines.Where(l => l.Button == "Find better"))
                Assert.Contains(s.League.FreeStaff, x => Staff.RoleName(x.Role, s.CollegeWords) == l.Role && x.KeyAttribute > l.Value && s.Interview(x).Willing);
            Sizes("staff");
            if (st.Ours.Count > 0) { st.PickOurs(st.Ours[0]); Settle(); Sizes("staff-pick"); st.ClosePickCommand.Execute(null); Settle(); Assert.False(st.HasPick); }

            var star = s.HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).First();
            foreach (var (p, who) in new[] { (star, "mine"), (s.League.Teams.First(t => t != s.HumanTeam).Roster.OrderByDescending(x => x.Name.Length).First(), "other") })
            {
                vm.ShowPlayer(p); Settle();
                var page = Assert.IsType<PlayerViewModel>(vm.CurrentPage);
                _out.WriteLine($"{kind} {p.Name}: {string.Join(" | ", page.Tiles.Select(t => $"{t.Key} {t.Value} ({t.Note})"))} || {string.Join(" | ", page.SeasonTiles.Select(t => $"{t.Key} {t.Value} ({t.Note})"))}");
                Assert.Equal(6, page.Tiles.Count);
                Assert.Equal(new[] { 8, 5, 7, 8, 8 }, page.Groups.Select(g => g.Attrs.Count));
                Assert.Equal(p.CurrentAbility, page.AbilityColumns[^1].Value);
                var talk = w.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "TalkButton");
                Assert.Equal(who == "mine", talk.IsEffectivelyEnabled);
                if (who == "other") Assert.Equal("He isn't your player", ToolTip.GetTip(talk));
                for (int tab = 0; tab < 4; tab++) { page.Tabs[tab].Go.Execute(null); Assert.Equal(tab, page.Tab); Sizes($"player-{who}-{tab}"); }
            }
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }
        finally { window?.Close(); AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Extending_empty_posts_retired_and_out_of_work()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var s = Club("BOS");
            var vm = new MainViewModel(); vm.AttachSession(s);
            vm.Navigate("Staff & Training");
            var st = (StaffViewModel)vm.CurrentPage!;
            var man = st.Ours.First(r => s.StaffRenewal(r.Staff).Willing || r.Staff.ContractYears == 1);
            st.PickOurs(man); Assert.True(st.CanExtend);
            Assert.Equal("Ends this summer", st.Lines.Single(l => l.Name == man.Name).Contract);
            st.Extend();
            // The greyed button's reason is today's answer, not the offer he just signed.
            Assert.False(st.CanExtend);
            Assert.Contains("years left", st.RenewalTip);
            Assert.StartsWith("to ", st.Lines.Single(l => l.Name == man.Name).Contract);

            var old = s.HumanTeam.Roster[^1];
            s.HumanTeam.Roster.Remove(old); old.TeamId = null; old.Contract = null; s.League.Retired.Add(old);
            var page = new PlayerViewModel(vm, old);
            string word = old.Age(s.Today) >= 28 ? "Retired" : "Out of pro basketball";
            Assert.EndsWith(word, page.Headline);
            Assert.Equal("Final", Assert.Single(page.AbilityColumns).Season);
            Assert.False(page.CanTalk);
            s.Fire();
            Assert.False(new PlayerViewModel(vm, s.HumanTeam.Roster[0]).CanTalk);

            var abroad = Career("abroad");
            abroad.FireStaff(abroad.HumanTeam.Staff.First(x => x.Role == StaffRole.DevelopmentCoach));
            vm = new MainViewModel(); vm.AttachSession(abroad); vm.Navigate("Staff & Training");
            Assert.Contains("either way", Assert.Single(((StaffViewModel)vm.CurrentPage!).Lines, l => l.Vacant).Effect);
        }
        finally { AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_click_on_a_practice_day_cycles_it_and_comes_back()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var s = Club("BOS");
            var plan = s.HumanTeam.Training;
            var vm = new MainViewModel(); vm.AttachSession(s);
            vm.Navigate("Staff & Training");
            var st = (StaffViewModel)vm.CurrentPage!;
            int day = st.WeekTiles.First(t => t.Practice && t.Label.Contains('+')).Day;
            var before = plan.Sessions(); int intensity = plan.Intensity;
            var seen = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                st.CycleDayCommand.Execute(day);
                seen.Add(st.WeekTiles[day].Label);
                Assert.NotNull(plan.Week);
                Assert.Equal(PracticeWeek.IntensityOf(plan.Sessions()), plan.Intensity);
                Assert.False(PracticeWeek.IsHardDay(plan.Sessions(), day));
            }
            Assert.Equal(new[] { "Shooting", "Defence", "Tactics", "Rest" }, seen);
            // The fifth click is the day you had: the ready week and its exact intensity.
            st.CycleDayCommand.Execute(day);
            Assert.Null(plan.Week);
            Assert.Equal(intensity, plan.Intensity);
            Assert.Equal(before, plan.Sessions());
            // Your own week reset in between: going round ends on the ready day, not the old one.
            st.PickSessionCommand.Execute(st.SessionChoices.Single(c => c.Session == PracticeSession.Conditioning));
            st.PaintCommand.Execute(st.WeekCells.First(c => c.Paintable && c.Day == day && plan.Sessions()[c.Slot] != PracticeSession.Conditioning));
            var own = plan.Sessions(); var ownWeek = plan.Week;
            for (int i = 0; i < 5; i++) st.CycleDayCommand.Execute(day);
            Assert.Equal(ownWeek, plan.Week);   // a custom day comes back too
            Assert.Equal(own, plan.Sessions());
            st.CycleDayCommand.Execute(day);
            st.ResetWeekCommand.Execute(null);
            var ready = plan.Sessions();
            for (int i = 0; i < 5; i++) st.CycleDayCommand.Execute(day);
            Assert.Null(plan.Week);
            Assert.Equal(ready, plan.Sessions());
            // Handed over, the days don't move.
            st.DelegateTraining = true;
            var held = plan.Sessions();
            st.CycleDayCommand.Execute(day);
            Assert.Equal(held, plan.Sessions());
        }
        finally { AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    [Fact]
    public void Ability_by_season_is_kept_and_survives_a_reload()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run367-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = Club("BOS", path);
            var p = s.HumanTeam.Roster.OrderBy(x => x.Age(s.Today)).First();
            Assert.Equal(new[] { (2026, p.CurrentAbility) }, s.AbilityBySeason(p));
            var deal = s.HumanTeam.Staff.First(); deal.ContractYears = 2;
            Assert.Equal(2028, s.StaffDealEnds(deal));
            int last = p.CurrentAbility;
            while (s.Phase != SessionPhase.Offseason) { last = p.CurrentAbility; s.AdvanceDay(); }
            var kept = s.AbilityBySeason(p);
            Assert.Equal(new[] { (2026, last), (2027, p.CurrentAbility) }, kept);
            // The summer has counted his deal down; it still ends in the same year, and not this summer.
            Assert.Equal(1, deal.ContractYears);
            Assert.Equal(2028, s.StaffDealEnds(deal));
            Assert.False(s.StaffDealEnding(deal));
            // June: the computer clubs' posts stand empty until the summer ends; they don't count against the average.
            foreach (var role in Enum.GetValues<StaffRole>())
                if (StaffRanks.Post(s.HumanTeam, s.League.Teams, role) is { } r) Assert.InRange(r.Average, 8, 15);
            s.SaveNow();
            var again = GameSession.Load(path);
            Assert.Equal(2028, again.StaffDealEnds(again.HumanTeam.Staff.Single(x => x.Id == deal.Id)));
            Assert.Equal(kept, again.AbilityBySeason(again.AnyPlayer(p.Id)!));
        }
        finally { try { File.Delete(path); } catch { } }
    }
}
