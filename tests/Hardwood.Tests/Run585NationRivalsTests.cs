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

/// <summary>N2 part 1 (run 585): two nations' record, their last meeting, the USA's five named rivals, a knockout's stakes through the
/// game and the tale of the tape. HW_SCREENSHOT_DIR keeps the pictures.</summary>
[Collection(SharedUiState.Name)]
public class Run585NationRivalsTests
{
    private readonly ITestOutputHelper _out;
    public Run585NationRivalsTests(ITestOutputHelper o) => _out = o;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static CoachedGame Won(NationalFixture f, string code, bool won = true) =>
        new(f.Key, f.Group, f.Home, f.Away, (f.Home == code) == won ? 90 : 81, (f.Home == code) == won ? 81 : 90, f.Day, false) { Lines = new() };

    [Fact]
    public void The_five_rivals_have_their_last_real_meeting()
    {
        Assert.Equal(new[] { "SRB", "FRA", "CAN", "ESP", "AUS" }, NationRivals.Named);
        foreach (var r in NationRivals.Named)
        {
            Assert.True(NationRivals.Are("USA", r) && NationRivals.Are(r, "USA"));
            Assert.NotNull(NationalTeams.ByCode(r));
            Assert.NotNull(NationRivals.Line(r, "USA"));
            var m = NationRivals.LastReal("USA", r)!;
            Assert.True(m.Real && m.Day < new DateOnly(2026, 7, 1));
            Assert.Equal(new[] { r, "USA" }.Order(), new[] { m.Home, m.Away }.Order());
            Assert.Equal(r == "CAN" ? "CAN" : "USA", m.Winner);   // the only one of the five the USA lost
            Assert.Contains(m.Year.ToString(), m.Place);
        }
        Assert.False(NationRivals.Are("SRB", "FRA"));
        Assert.Null(NationRivals.LastReal("SRB", "FRA"));
    }

    /// <summary>Logic run L3: who meets the USA in the knockouts is up to the seed, and it moved with the clubs' new deals (the fourth
    /// seed was Serbia, who met them in the final; now it is Spain, who met France). So the nations the USA knocked out of a real
    /// tournament each win every game until one of them meets the USA and pays it back.</summary>
    [Fact]
    public void A_career_counts_its_meetings_and_the_night_tells_them() =>
        Assert.True(new[] { "SRB", "FRA", "AUS", "ESP" }.Any(CountsItsMeetings), "none of the four met the USA in the knockouts");

    private bool CountsItsMeetings(string nation)
    {
        var (s, _) = Run327TournamentLiveTests.HeldAtTheOpener(null, nation);
        var job = s.NationalJobState;
        // Before a meeting in the career: the real one, in the tooltip's words.
        var none = s.NationRecord("USA", "SRB");
        if (none.Games == 0) Assert.Equal("Last World Cup or Olympic meeting: the semi-final of the 2024 Olympics. USA won 95-91.", s.LastMetLine(none));
        // The windows' games are counted, each once, from both sides.
        var w = s.World.International.Windows.SelectMany(x => x.Games).First();
        var h = s.NationRecord(w.Home, w.Away);
        Assert.Equal(s.World.International.Windows.SelectMany(x => x.Games).Count(g => g.Home == w.Home && g.Away == w.Away || g.Home == w.Away && g.Away == w.Home), h.Games);
        Assert.Equal((h.Won, h.Lost), (s.NationRecord(w.Away, w.Home).Lost, s.NationRecord(w.Away, w.Home).Won));
        Assert.Contains("qualifying for the 2027 World Cup", s.LastMetLine(h));
        _out.WriteLine($"{s.RecordLine(h)} | {s.LastMetLine(h)}");

        // To the final, winning each game: every knockout has its stakes, and a group night both records.
        string code = job.Code!;
        var rounds = new HashSet<string>(); bool paid = false;
        while (s.BeginTournamentGame() is not null)
        {
            var f = s.LiveNational!;
            string opp = f.Home == code ? f.Away : f.Home;
            var tip = s.NationTip(); var ko = s.NationKnockout(); string chip = s.NationChip();
            _out.WriteLine($"{f.Day} {f.Group} v {opp} [{chip}] {string.Join(" / ", tip)}");
            var met = s.NationMeetings(code, opp, f.Day);
            Assert.All(met, m => Assert.True(m.Day < f.Day));
            Assert.Equal(met.Count > 0 || NationRivals.LastReal(code, opp) != null, tip.Count > 0);
            bool group = f.Group.StartsWith("Group ") || f.Group == WorldCup.SecondRound;
            Assert.Equal(group, ko == null);
            if (ko != null)
            {
                _out.WriteLine("  " + GameSession.OneGameSecondHalfLine(ko, "A", "B", 40, 38)); _out.WriteLine("  " + GameSession.OneGameLateLine(ko, "A", "B", 70, 66));
                Assert.NotEqual("", chip);
            }
            var tape = s.NationTape(s.BeginTournamentGame()!.Result.Home.Team, s.BeginTournamentGame()!.Result.Away.Team);
            Assert.Contains(tape, t => t.Label == "World ranking");
            Assert.InRange(tape.Count, 2, 5);
            // The horn: beaten last time in a knockout is paid back; else the record as it stands, from a second meeting on.
            var before = s.NationRecord(code, opp, f.Day);
            string? after = s.NationAfter(f.Home == code);   // we win
            if (before.Games > 0 && before.Last!.Winner == code) Assert.Equal(s.RecordLine(before with { Won = before.Won + 1 }), after);
            if (before is { Games: 0, Rival: true, Last: { Knockout: true } real } && real.Winner != code) { paid = true; Assert.Equal($"{job.Name} have their own back for {real.Place}", after); }
            if (NationRivals.Are(code, opp)) Assert.StartsWith("The second half of USA against", s.NationSecondHalf(s.NationRecord(f.Home, f.Away).Name, s.NationRecord(f.Home, f.Away).OpponentName, 50, 44));
            _out.WriteLine($"  after: {after}");
            rounds.Add(f.Group);
            job.Games.Add(Won(f, code));
            Assert.True(job.Games.Count < 20);
        }
        Assert.Contains(WorldCup.FinalRound, rounds);
        // Ours of the summer under way are counted before the record exists.
        var last = job.Games[^1];
        string lastOpp = last.Home == code ? last.Away : last.Home;
        Assert.Contains("the final of the 2027 World Cup", s.LastMetLine(s.NationRecord(code, lastOpp)));
        Assert.Contains(s.NationOpponents(code), o => o.Opponent == lastOpp);
        return paid;
    }

    [Fact]
    public void The_last_defeat_is_paid_back_and_the_horn_says_so_last()
    {
        var calls = Hardwood.Core.Presentation.GameCalls.Final(Array.Empty<Hardwood.Core.Engine.PlayEvent>(), "USA", "Canada", 98, 90, 4,
            new Hardwood.Core.Presentation.GameCalls.Occasion(Cup: "USA will play for gold; Canada play for bronze", Meeting: "USA have their own back for the bronze medal game of the 2023 World Cup"));
        Assert.Equal(3, calls.Count);
        Assert.StartsWith("USA have their own back", calls[^1]);
    }

    /// <summary>What this run tells of a game you only watch gives no other score of the tournament away (they stay hidden until asked for, run 583), and
    /// two sides who met in it already aren't given an older last meeting.</summary>
    [Fact]
    public void Watching_gives_no_score_away()
    {
        var (s, _) = Run327TournamentLiveTests.HeldAtTheOpener(null);
        var job = s.NationalJobState;
        while (s.MyTournamentNext is { Next: { } f } && f.Group != WorldCup.FinalRound) job.Games.Add(Won(f, job.Code!));
        var show = s.SummerToWatch!;
        int tried = 0, rematches = 0;
        bool Met(GameSession.SummerGame g) => show.Games.Take(g.No).Any(x => x.Home == g.Home && x.Away == g.Away || x.Home == g.Away && x.Away == g.Home);
        var games = show.Games.Where(g => !g.Mine && !g.Round.StartsWith("Group ")).ToList();
        foreach (var g in games.TakeLast(4).Concat(games.Where(Met).Take(2)).Distinct())
        {
            var live = s.WatchSummerGame(g);
            Assert.NotNull(live);
            Assert.True(s.Watching);
            var tape = s.NationTape(live!.Result.Home.Team, live.Result.Away.Team);
            Assert.DoesNotContain(tape, t => t.Label is "This tournament" or "Points scored");
            Assert.Contains(tape, t => t.Label == "World ranking");
            Assert.False(GameSession.IsRecordChip(s.NationChip()));
            Assert.All(s.NationTip(), l => Assert.DoesNotContain("2027 World Cup:", l.Replace("qualifying for the 2027 World Cup:", "")));
            if (Met(g))
            {
                rematches++;
                Assert.Null(s.LiveNationRecord); Assert.Null(s.NationAfter(true)); Assert.Null(s.NationAfter(false));
                Assert.DoesNotContain(tape, t => t.Label == "Head to head");
                Assert.All(s.NationTip(), l => Assert.DoesNotContain("meeting", l));
            }
            s.EndSummerGame();
            tried++;
        }
        Assert.True(tried >= 3);
        _out.WriteLine($"{tried} watched, {rematches} rematches");
    }

    [Fact]
    public void Reading_the_past_changes_nothing()
    {
        var (s, _) = Run327TournamentLiveTests.HeldAtTheOpener(null);
        string Now() => string.Join("|", s.World.International.Windows.SelectMany(w => w.Games)) + string.Join("|", s.World.International.Ranking.OrderBy(k => k.Key, StringComparer.Ordinal)) + s.Inbox.Count + s.Today;
        string was = Now();
        foreach (var (c, _) in s.NationsWithHistory()) s.NationOpponents(c);
        Assert.Equal(was, Now());
    }

    [AvaloniaFact]
    public void The_semi_final_is_told_on_the_page()
    {
        var (s, _) = Run327TournamentLiveTests.HeldAtTheOpener(null);
        var job = s.NationalJobState;
        while (s.MyTournamentNext is { Next: { } f } && f.Group != WorldCup.SemiRound) job.Games.Add(Won(f, job.Code!));
        var (old, oldPath) = (AppSettings.Current, AppSettings.FilePath);
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = true });
        MainWindow? w = null;
        try
        {
            var vm = new MainViewModel();
            w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s); vm.LiveGames = true;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            void Look(string name)
            {
                foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    w!.Width = width; w.ApplyScale(scale); Settle(); Settle();
                    if (Dir is { } dir)
                    {
                        Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Dispose();
                        using var shot = w.CaptureRenderedFrame(); shot?.Save(Path.Combine(dir, $"run585-{name}-{width}-{scale * 100:0}.png"));
                    }
                    var bad = LayoutCheck.Scan(w);
                    Assert.True(bad.Count == 0, $"{name} {width}/{scale}: " + string.Join("; ", bad.Take(5)));
                }
                w!.Width = 1480; w.ApplyScale(1); Settle();
            }
            vm.Navigate("International"); Settle();
            var intl = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Look("next");
            intl.OpenHistoryOf("USA"); Settle();
            Assert.Equal(NationRivals.Named.Count, intl.HistoryOpponents.Count(o => o.Rival));
            Assert.Contains(w.GetVisualDescendants().OfType<Avalonia.Controls.TextBlock>(), t => t.IsEffectivelyVisible && t.Text == "RIVAL");
            w.GetVisualDescendants().OfType<Avalonia.Controls.Border>().First(b => b.Name == "HistoryOpponentsCard").BringIntoView();
            Look("history");

            var live = s.BeginTournamentGame()!;
            var page = new LiveGameViewModel(vm, live, new()) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; Settle();
            Assert.True(page.PregameUp);
            Assert.False(page.FinalUp);
            Assert.Contains(page.GameNight!.Rows, r => r.Label == "WORLD RANKING");
            Assert.All(new[] { page.GameNight.Home, page.GameNight.Away }, x => Assert.Equal("SEMI-FINAL", x.Kicker));
            Assert.EndsWith("WINNER PLAYS FOR GOLD", page.SlotLine);
            Look("tape");
            page.NightNextCommand.Execute(null); Look("five");
            var tip = s.NationTip();
            // Run 588: a side none of whose five has a club season kept (free agents, clubs nobody plays out) has no such line.
            Assert.All(new[] { page.GameNight.Home.Key, page.GameNight.Away.Key }, k => Assert.True(k == "" || k.EndsWith("points a night"), k));
            Assert.Contains(new[] { page.GameNight.Home.Key, page.GameNight.Away.Key }, k => k != "");
            page.TipOffCommand.Execute(null); Settle();
            Assert.False(page.PregameUp);
            page.Play(0.5);
            Look("bug");
            for (int i = 0; i < 40_000 && !page.Complete; i++) page.Play(1.0);
            Assert.True(page.Complete);
            foreach (var t in tip) Assert.Contains(page.SaidForTest, l => l.Text == t);
            Assert.Contains(page.SaidForTest, l => l.Text.StartsWith("One half left in this 2027 World Cup semi-final"));
            Assert.True(page.FinalUp);   // run 587: a national game has its final board
            Assert.EndsWith("WINNER PLAYS FOR GOLD", page.SlotLine);
            foreach (var l in page.SaidForTest.TakeLast(4)) _out.WriteLine(l.Text);
            _out.WriteLine(string.Join("\n", tip));
        }
        finally
        {
            w?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(old); AppSettings.FilePath = oldPath;
        }
    }
}
