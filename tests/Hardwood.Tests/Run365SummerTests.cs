using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 365 (queue item 14, `danny-summer-mockup-dec5`, `danny-summer-mockup-approved-dec5`): the summer page as drawn.</summary>
[Collection(SharedUiState.Name)]
public class Run365SummerTests
{
    private readonly ITestOutputHelper _out;
    public Run365SummerTests(ITestOutputHelper o) => _out = o;

    private static GameSession Nba(ulong seed, string path, Func<GameSession, bool>? want = null)
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
        var s = GameSession.NewGame(seed, probe.Teams.First(t => t.Abbreviation == "SAS").Id, path);
        ToSummer(s);
        return s;
    }

    private static void ToSummer(GameSession s)
    {
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 3000) s.AdvanceDay();
        Assert.Equal(OffseasonPhase.ReSigning, s.Offseason!.Phase);
    }

    private void With(Func<string, GameSession> make, Action<GameSession, MainViewModel, MainWindow, Action, Action<string>, string> body)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run365-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SHOTS") is { Length: > 0 } d ? d : null;
        MainWindow? window = null;
        try
        {
            var s = make(path);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var problems = new List<string>();
            // Every open tab at both sizes: nothing cut, and a picture when asked for.
            void Tour(string when)
            {
                var off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
                int keep = off.Tab;
                foreach (var (width, height, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.3) })
                {
                    w.Width = width; w.Height = height; w.ApplyScale(scale); Settle();
                    foreach (var tab in off.Tabs.ToList())
                    {
                        off.Tab = tab.Index; Settle();
                        foreach (var p in LayoutCheck.Scan(w)) problems.Add($"{when} {tab.Label} {width} | {p}");
                        if (dir == null) continue;
                        w.CaptureRenderedFrame()?.Dispose(); Settle();
                        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"365-{when}-{tab.Label.Replace(' ', '-').ToLowerInvariant()}-{width}.png"));
                    }
                }
                w.Width = 1480; w.Height = 900; w.ApplyScale(1.0); off.Tab = keep; Settle();
            }
            body(s, vm, window, Settle, Tour, path);
            Assert.True(problems.Count == 0, string.Join("\n", problems.Distinct().Take(60)));
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { File.Delete(path); } catch { }
        }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void An_NBA_summer_as_drawn() => With(p => Nba(2026, p), (s, vm, w, settle, tour, path) =>
    {
        vm.AfterTick(); vm.Navigate("Offseason"); settle();
        var off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
        var o = s.Offseason!;
        _out.WriteLine(off.Line + "\n" + string.Join(" | ", off.Path.Select(x => $"{x.When}: {x.Label}, {x.Note}")));
        Assert.Equal(new[] { "Draft", "Contracts up", "Free agents", "Overseas buyouts", "Your roster", "Watch draft night" }, off.Tabs.Select(t => t.Label));
        Assert.Equal(new[] { "Budget day", "Draft lottery", "The summer stop", "Draft night", "Free agency", "New season" }, off.Path.Select(x => x.Label));
        Assert.Equal(s.MyExpiring.Count.ToString(), off.Tabs.Single(t => t.Index == OffseasonViewModel.ContractsTab).Badge);
        foreach (var r in off.Expiring) _out.WriteLine($"{r.Name} {r.CA}: {r.Ask} {r.Chip} | {r.Staff}");
        Assert.All(off.Expiring, r => Assert.False(string.IsNullOrEmpty(r.Staff)));
        // Before free agency: a preview you can shortlist from; no offers and no buyouts.
        Assert.NotEmpty(off.FreeAgentCards);
        Assert.All(off.FreeAgentCards, r => { Assert.False(r.CanOffer); Assert.NotNull(r.Fit); });
        Assert.NotEmpty(off.BuyoutCards);
        Assert.All(off.BuyoutCards, r => Assert.False(r.CanPress));
        var star = off.FreeAgentCards[^1];
        off.ShortlistRowCommand.Execute(star);
        Assert.Contains(star.Player.Id, s.TransferTargets);

        // H311: no other tab's deal beside the preview.
        off.Tab = OffseasonViewModel.FreeAgentsTab;
        Assert.False(off.ShowTalkPanel);

        // The deal panel: the meter reads against his ask, the owner's rule decides the wages line.
        off.Tab = OffseasonViewModel.ContractsTab;
        Assert.True(off.Talk.IsRenewal);
        var row = off.Expiring.First(r => s.ReSignAtAskBlocked(r.Player) == null);
        off.OpenDealCommand.Execute(row); settle();
        Assert.StartsWith("Yes", off.Talk.AcceptText);
        Assert.DoesNotContain("says no", off.Talk.WagesText);
        off.Talk.Wage *= 0.7m;
        Assert.StartsWith("Too low", off.Talk.AcceptText);
        off.Talk.Wage = 900;
        Assert.Contains("the owner says no", off.Talk.WagesText);
        off.Talk.Show(row.Player); settle();

        // Your board: scouts' order, then yours; the range contains real drafts.
        var board = off.DraftPool.ToList();
        Assert.Equal(o.Prospects.Count, board.Count);
        Assert.Equal(board.Select(r => r.Player.PotentialAbility).OrderDescending(), board.Select(r => r.Player.PotentialAbility));
        foreach (var r in board.Take(12)) _out.WriteLine($"{r.Rank} {r.Name} {r.School} {r.CA}/{r.PA} {r.Tag} | {r.Fit} | {r.Story}");
        tour("resign");
        bool pick = o.PickOwners.Contains(s.HumanTeam);
        Assert.True(pick, "San Antonio has a pick on this seed");
        var second = off.DraftPool[1].Player;
        off.BoardUpCommand.Execute(off.DraftPool[1]);
        Assert.Same(second, off.DraftPool[0].Player);
        Assert.True(off.DraftPool[0].Top);
        Assert.Same(second, s.TopOfMyBoard());
        Assert.False(s.MoveOnBoard(second, -1));
        // It survives a reload.
        s.SaveNow();
        Assert.Equal(s.MyDraftBoard().Select(p => p.Id), GameSession.Load(path).MyDraftBoard().Select(p => p.Id));

        // Let go asks first.
        var gone = off.Expiring[^1];
        off.AskLetGoCommand.Execute(gone);
        Assert.True(gone.Asking);
        Assert.Contains(gone.Player, s.MyExpiring);
        off.LetGoCommand.Execute(gone);
        Assert.DoesNotContain(gone.Player, s.MyExpiring);
        foreach (var p in s.MyExpiring.ToList()) if (!s.ReSignAtAsk(p).Accepted) s.ReleaseExpiring(p);
        off.Refresh();
        Assert.Equal("DONE", off.Path[2].When);

        // On the clock: the Draft tab, the gold row, and no free agency yet.
        BugFinderTests.AnswerQuestions(vm);   // run 389: a question in the inbox holds Continue first (Danny's Dec 5 rule)
        vm.ContinueCommand.Execute(null); settle();
        off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
        Assert.Equal(OffseasonPhase.Draft, o.Phase);
        Assert.True(off.OnTheClock);
        Assert.Equal(OffseasonViewModel.DraftTab, off.Tab);
        Assert.Equal("Continue · scouts pick", vm.ContinueText);
        Assert.Equal(GameSession.FreeAgencyShut, s.CannotTalk(s.League.FreeAgents[0]));
        Assert.Equal(o.Report.Draft.Count, off.DraftPool.Count(r => r.Gone));
        Assert.All(off.DraftPool.Where(r => r.Gone), r => Assert.StartsWith("Taken #", r.Tag));
        _out.WriteLine(off.ClockKicker + " | " + off.ClockText);
        if (off.DraftPool.FirstOrDefault(r => r.Gone) is { } took)
        {
            off.PickProspect(took);
            Assert.False(off.CanDraftPick);
            Assert.Contains("took him at", off.DraftWhy);
            off.DraftCommand.Execute(null);   // nothing happens for a taken player
            Assert.True(off.OnTheClock);
        }
        tour("clock");
        // Continue: your scouts take the top of your board, every pick of yours.
        var top = s.TopOfMyBoard()!;
        Assert.Same(top, off.DraftPool.Single(r => r.Top).Player);
        vm.ContinueCommand.Execute(null); settle();
        off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
        Assert.Same(top, o.Report.Draft.First(d => d.Team == s.HumanTeam).Player);
        Assert.Contains(top, s.HumanTeam.Roster);
        Assert.Equal(OffseasonPhase.FreeAgency, o.Phase);
        Assert.Equal(OffseasonViewModel.DraftTab, off.Tab);
        Assert.Equal("PICK IN", off.ClockKicker);
        // Run 410: a roster still short of the minimum leads the line (the hold outranks the draft news, by design); which
        // seeds leave it short moves with the world's summer dice (H517 moved the world abroad).
        if (s.MyRosterShort > 0 && s.SeasonStartHold() != null) Assert.StartsWith("Sign ", off.Line);
        else Assert.Contains(top.Name, off.Line);
        Assert.All(off.BuyoutCards, r => Assert.Equal(r.Possible, r.CanPress));
        off.Tab = OffseasonViewModel.FreeAgentsTab; settle();
        if (off.FreeAgentCards.FirstOrDefault(r => r.CanOffer) is { } fa) { off.OpenOfferCommand.Execute(fa); settle(); Assert.Same(fa.Player, off.Talk.Player); }
        tour("fa");
        off.OpenFinderCommand.Execute(null); settle();
        Assert.Equal(TransactionsViewModel.FreeAgentsOnly, Assert.IsType<TransactionsViewModel>(vm.CurrentPage).Filter);
    });

    [Fact]
    public void The_scouts_range_holds_what_the_clubs_really_do()
    {
        int hits = 0, all = 0;
        foreach (var seed in new ulong[] { 2026, 31 })
        {
            var s = Nba(seed, Path.Combine(Path.GetTempPath(), $"hw-run365r-{Guid.NewGuid():N}.hwsave"));
            var o = s.Offseason!;
            var ranges = DraftProjection.Of(o);
            foreach (var p in s.MyExpiring.ToList()) s.ReleaseExpiring(p);
            s.AdvanceOffseason();
            while (o.Phase == OffseasonPhase.Draft) s.AdvanceOffseason();
            foreach (var d in o.Report.Draft.Where(d => d.Team != s.HumanTeam))
            {
                all++;
                if (ranges.TryGetValue(d.Player.Id, out var r) && d.Pick >= r.Low && d.Pick <= r.High) hits++;
            }
        }
        _out.WriteLine($"{hits} of {all} picks inside the range");
        Assert.True(hits >= all * 0.6, $"{hits} of {all}");
    }

    [Avalonia.Headless.XUnit.AvaloniaTheory]
    [InlineData("tier2")]
    [InlineData("madrid")]
    public void A_summer_outside_the_NBA(string career) => With(path =>
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var club = career == "madrid" ? world[Competitions.Spain].Clubs.First(t => t.FullName.Contains("Real Madrid")) : world.Competitions.First(c => c.Key == UsaPyramid.Tier2).Clubs[0];
        var s = GameSession.NewGame(31, club.Id, path);
        ToSummer(s);
        return s;
    }, (s, vm, w, settle, tour, _) =>
    {
        vm.AfterTick(); vm.Navigate("Offseason"); settle();
        var off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
        _out.WriteLine(off.Line + "\n" + string.Join(" | ", off.Path.Select(x => $"{x.When}: {x.Label}, {x.Note}")));
        bool pick = s.Offseason!.PickOwners.Contains(s.HumanTeam);
        // H431: no draft in a summer without a pick, and no buyouts outside the NBA.
        Assert.Equal(pick, off.Tabs.Any(t => t.Label == "Draft"));
        Assert.DoesNotContain(off.Tabs, t => t.Label == "Overseas buyouts");
        if (!pick && vm.QuestionsWaiting == 0) Assert.Equal("Continue the summer", vm.ContinueText);
        Assert.Contains(off.FreeAgentCards, r => r.CanOffer || s.RosterFull);
        tour(career);
    });
}
