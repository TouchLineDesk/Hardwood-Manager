using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 368 (queue item 16, `danny-training-plan-mockup-dec5`, `danny-staff-search-mockup-dec5`): the Training plan and Staff search as
/// drawn, and a college player's focus steering which attributes grow.</summary>
[Collection(SharedUiState.Name)]
public class Run368TrainingSearchTests
{
    private readonly ITestOutputHelper _out;
    public Run368TrainingSearchTests(ITestOutputHelper output) => _out = output;

    private static GameSession Career(string kind)
    {
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(kind == "abroad" ? 31ul : 2026ul);
        return kind switch
        {
            "college" => Run282RecruitOutlookTests.Miami(),
            "abroad" => GameSession.NewGame(31, world.Competitions.First(c => c.Profile.Name.Contains("ACB")).Clubs[0].Id, null),
            _ => GameSession.NewGame(2026, league.Teams.First(t => t.Abbreviation == "BOS").Id, null),
        };
    }

    [Avalonia.Headless.XUnit.AvaloniaTheory]
    [InlineData("nba", 45)]
    [InlineData("college", 45)]
    [InlineData("abroad", 30)]
    public void Both_tabs_in_every_world(string kind, int days)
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
            var t = s.HumanTeam; bool trains = kind != "abroad";
            var physio = t.Staff.First(x => x.Role == StaffRole.Physio);
            s.FireStaff(physio);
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
                    Directory.CreateDirectory(dir);
                    w.Height = h * 1.6; Settle(); w.CaptureRenderedFrame(); Settle();
                    using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run368-{kind}-{name}-{wd}{(scale > 1 ? "-130" : "")}.png"));
                }
                w.ApplyScale(1); w.Width = 1480; w.Height = 900; Settle();
            }

            // ---- Staff search: it opens on the empty post; every column is the game's answer.
            vm.Navigate("Staff & Training"); Settle();
            var st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            st.Tab = StaffViewModel.SearchTab; Settle();
            Assert.Equal(StaffRole.Physio, st.SearchRole);
            Assert.Contains("post is empty", st.TabLine);
            Assert.Equal(5, st.RoleCards.Count);
            Assert.Equal("Vacant", st.RoleCards.Single(c => c.On).Holder);
            _out.WriteLine($"{kind}: {st.TabLine} | {string.Join(" | ", st.RoleCards.Select(c => $"{c.Title} {c.Holder} {c.Number} {c.Note}"))}");
            foreach (var r in st.Market) _out.WriteLine($"  {r.Name} {r.SearchSub} {r.Key} {r.Versus} {r.Style} {r.ComeText} {r.Wage}");
            Assert.All(st.Market, r => { Assert.Equal(s.Interview(r.Staff).Willing, r.Comes); Assert.Equal("new post", r.Versus); });
            Sizes("search-vacant");

            // A man who won't come: the box says why and the button is greyed with the reason.
            if (st.Market.FirstOrDefault(r => !r.Comes) is { } no)
            {
                st.PickMarket(no); Settle();
                Assert.Contains("after a bigger club", st.HirePanel!.Answer);
                Assert.False(Named<Button>("HireButton").IsEffectivelyEnabled);
                Assert.StartsWith("Greyed out", ToolTip.GetTip(Named<Button>("HireButton")) as string);
                Sizes("search-no");
            }

            // Interview, then hire, on one button; the filters and the star.
            st.SetFilter(StaffViewModel.ComeFilter); Settle();
            Assert.NotEmpty(st.Market);
            Assert.All(st.Market, r => Assert.True(r.Comes));
            var him = st.Market.First(r => r.Staff != physio); st.PickMarket(him); Settle();
            Assert.Equal("Interview", st.HirePanel!.Button);
            st.SetFilter(StaffViewModel.StarFilter); Assert.Empty(st.Market);
            st.SetFilter(StaffViewModel.ComeFilter); Assert.Same(him.Staff, st.SelectedMarket!.Staff);   // a filter that hid him gives him back
            him = st.SelectedMarket;
            Assert.False(st.HirePanel.HasAnswer);
            st.StarCommand.Execute(him); Assert.True(s.IsShortlisted(him.Staff));
            Assert.Contains(st.SearchPills, p => p.Label == "★ Shortlist 1");
            var button = Named<Button>("HireButton");
            button.Command!.Execute(null); Settle();
            Assert.Equal("Hire on his terms", st.HirePanel!.Button);
            Assert.Equal(s.Interview(him.Staff).Text, st.HirePanel.Answer);
            Assert.Equal(kind == "nba", st.HirePanel.Answer.Contains(" years"));   // staff deals only end in the NBA (run 367)
            st.SetFilter(StaffViewModel.StarFilter); Settle();
            Assert.Same(him.Staff, Assert.Single(st.Market).Staff);
            Assert.Equal("Hire on his terms", st.HirePanel!.Button);   // an interview stays answered
            Named<Button>("HireButton").Command!.Execute(null); Settle();
            Assert.Contains(him.Staff, t.Staff);
            Assert.Equal("✓ Hired", st.HirePanel!.Button);
            Assert.Contains(s.Inbox, m => m.Title == $"Hired {him.Name}" && m.Body.Contains($"${him.Staff.Salary / 1e6:F2}M"));   // the agreed wage, not his usual one
            Assert.Contains("(new)", st.RoleCards.Single(c => c.Role == StaffRole.Physio).Holder);
            Sizes("search-hired");
            // A click on another candidate after a hire opens him.
            st.SetFilter(StaffViewModel.AllFilter); st.PickMarket(st.Market[0]);
            Assert.Equal(st.Market[0].Name, st.HirePanel!.Name);
            // The next post: him against your man.
            st.SetRole(StaffRole.AssistantCoach); Settle();
            Assert.DoesNotContain(st.RoleCards, c => c.Note == "✓ Hired");
            var mine = t.Staff.First(x => x.Role == StaffRole.AssistantCoach);
            Assert.All(st.Market, r => Assert.Equal(mine.KeyAttribute, r.Yours));
            Assert.Contains(st.HirePanel!.Costs, c => c.Text.Contains("released to make room"));
            foreach (var c in st.HirePanel.Adds.Concat(st.HirePanel.Costs)) _out.WriteLine($"  {c.Text}");
            Sizes("search-compare");

            // ---- Training plan: pick a session, click a slot.
            st.Tab = StaffViewModel.TrainingTab; Settle();
            var plan = t.Training;
            _out.WriteLine($"{kind}: {st.TabLine} | {st.GrowTag} | {string.Join(" | ", st.Gauges.Select(g => $"{g.Label} {g.Value}"))}");
            Assert.Equal(trains ? 3 : 2, st.Gauges.Count);
            st.PickSessionCommand.Execute(st.SessionChoices.Single(c => c.Session == PracticeSession.Defence)); Settle();
            Assert.Equal("Defence", st.SessionCard!.Name);
            Assert.Equal(trains, st.SessionCard.Adds[0].Text == "+ Defence skills");
            Assert.Contains(st.SessionCard.Costs, c => c.Text == "− Load 2.5: injury risk");
            var cell = st.WeekCells.First(c => c.Paintable && plan.Sessions()[c.Slot] != PracticeSession.Defence);
            st.PaintCommand.Execute(cell); Settle();
            Assert.StartsWith("Placed: " + PracticeWeek.DayNames[cell.Day], st.SessionCard!.Hint);
            Assert.Equal(trains ? "+DEF · −2.5" : "−2.5", st.WeekCells.Single(c => c.Slot == cell.Slot).Sub);
            Sizes("week");
            st.ReadyWeeks.Single(r => r.Label == "Defence focus").Go.Execute(null); Settle();
            Assert.Equal(50, plan.Intensity);
            Assert.False(st.HasWeekMorale);
            if (trains) Assert.Equal("Defence", st.Gauges[1].Value);
            Assert.True(st.ReadyWeeks.Single(r => r.Label == "Defence focus").On);
            Sizes("week-defence");

            // ---- Individual focus: a pill sets it, the panel says what it does.
            st.TrainingSub = StaffViewModel.FocusView; Settle();
            Assert.Equal(t.Roster.Count, st.Players.Count);
            var row = st.Players.First(r => r.Trend.StartsWith('↗'));
            Assert.Equal(trains ? "Follow the week → Defence" : "Follow the week", row.Focus[0].Label);
            row.Focus.Single(f => f.Label == "Shooting").Go.Execute(null); Settle();
            Assert.Equal(AttrGroup.Shooting, plan.Focus[row.Player.Id]);
            Assert.Same(row.Player, st.FocusPick!.Player);
var badges = st.FocusPick.Groups.Take(3).Select(g => g.Badge).ToList();
            if (trains) Assert.Equal(new[] { "faster", "slower", "slower" }, badges); else Assert.All(badges, b => Assert.Contains(b, new[] { "normal", "steady" }));
            Sizes("focus");
            st.Players.Single(r => r.Player == row.Player).Focus[0].Go.Execute(null); Settle();
            Assert.False(plan.Focus.ContainsKey(row.Player.Id));
            // Handed over: the switch is on the tab, the pills are greyed.
            Named<ToggleSwitch>("PlannerSwitch").IsChecked = true; Settle();
            Assert.True(s.Delegated.Training);
            Assert.All(w.GetVisualDescendants().OfType<Button>().Where(b => b.DataContext is DrawnPill && b.IsEffectivelyVisible), b => Assert.False(b.IsEffectivelyEnabled));
            Sizes("focus-locked");
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }
        finally { window?.Close(); AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    [Fact]
    public void The_defence_week_is_the_balanced_load_with_a_lean_and_no_hard_day()
    {
        var plan = new TrainingPlan(); plan.SetWeek(PracticeWeek.DefenceWeek);
        Assert.Equal(50, plan.Intensity);
        Assert.Equal(AttrGroup.Defense, plan.FocusFor(1));
        Assert.Equal(0, PracticeWeek.HardDays(plan.Sessions()));
    }

    /// <summary>The page was drawn for a college program, where a focus used to change nothing. It moves which attributes grow, not how much
    /// the player grows, and only for the program you coach. Each player's summer has its own dice here, so luck is the same in every run.</summary>
    [Fact]
    public void A_college_focus_moves_the_skills_not_the_ability()
    {
        var s = Run282RecruitOutlookTests.Miami();
        var cw = s.World.College!; var t = s.HumanTeam; int? me = cw.ManagedProgramId;
        var on = Hardwood.Core.College.CollegeWorld.NextSummer(s.Today);
        var grow = t.Roster.Where(p => p.Age(on) < Hardwood.Core.College.CollegeWorld.GraduateAge).ToList();
        double Group(Player p, AttrGroup g) => AttrInfo.All.Where(a => AttrInfo.GroupOf(a) == g).Sum(a => p.Attributes[a]);
        (string Ca, double[] Gained) Run(AttrGroup? focus, bool managed = true)
        {
            cw.ManagedProgramId = managed ? me : null;
            t.Training.Focus.Clear();
            if (focus is { } f) foreach (var p in grow) t.Training.Focus[p.Id] = f;
            var gained = new double[5]; var ca = new List<int>();
            for (ulong seed = 1; seed <= 40; seed++)
                foreach (var p in grow)
                {
                    int ability = p.CurrentAbility, destined = cw.Destined[p.Id];
                    var kept = AttrInfo.All.ToDictionary(a => a, a => p.Attributes[a]);
                    var before = StaffViewModel.Areas.Select(g => Group(p, g)).ToArray();
                    var rng = new Rng(seed * 1000 + (ulong)p.Id);
                    cw.Grow(t, p, p.Age(on), on, 24, 0.5, new DevelopmentEngine(rng), rng);
                    ca.Add(p.CurrentAbility);
                    for (int g = 0; g < 5; g++) gained[g] += (Group(p, StaffViewModel.Areas[g]) - before[g]) / 40 / grow.Count;
                    foreach (var (a, v) in kept) p.Attributes[a] = v;
                    p.CurrentAbility = ability; cw.Destined[p.Id] = destined;
                }
            _out.WriteLine($"{(managed ? "" : "not yours, ")}{focus?.ToString() ?? "no focus"}: " + string.Join(", ", StaffViewModel.Areas.Select((g, i) => $"{g} {gained[i]:+0.00;-0.00}")) + $"; ability {ca.Average():0.0}");
            return (string.Join(",", ca), gained);
        }
        var even = Run(null);
        for (int g = 0; g < 5; g++)
        {
            var with = Run(StaffViewModel.Areas[g]);
            Assert.Equal(even.Ca, with.Ca);
            Assert.True(with.Gained[g] > even.Gained[g] * 1.1, $"{StaffViewModel.Areas[g]}: {with.Gained[g]} against {even.Gained[g]}");
        }
        Assert.Equal(even.Gained, Run(AttrGroup.Defense, managed: false).Gained);   // a program you don't coach isn't moved
    }

    [Fact]
    public void A_college_focus_and_week_survive_a_reload()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run368-{Guid.NewGuid():N}.hwsave");
        try
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
            var s = GameSession.NewGame(2026, world.College!.Programs.First(x => x.FullName.StartsWith("Miami (FL)")).Id, path);
            var p = s.HumanTeam.Roster[0];
            s.HumanTeam.Training.SetWeek(PracticeWeek.DefenceWeek);
            s.HumanTeam.Training.Focus[p.Id] = AttrGroup.Mental;
            s.SaveNow();
            var again = GameSession.Load(path).HumanTeam.Training;
            Assert.Equal(PracticeWeek.DefenceWeek, again.Week);
            Assert.Equal(AttrGroup.Mental, again.Focus[p.Id]);
        }
        finally { try { File.Delete(path); } catch { } }
    }
}
