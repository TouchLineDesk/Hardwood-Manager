using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Review #14's bug finder (Danny, #551). Bot careers of every kind open every page and tab, press every button,
/// play a live game through the studio show, take every offseason step, lose the job and find another, and check
/// the game's invariants every day and a save and reload along the way. It writes a ranked report rather than
/// failing on the first problem.
/// <para>Off by default (it takes a while): set HW_BUGFINDER to a folder for the report and screenshots;
/// HW_BUGFINDER_CAREERS picks careers (comma-separated: nba-contender, nba-rebuild, gleague, bottom, college, college-blue, college-low, college-mid, fired, out-of-work, nation, abroad, abroad-aba);
/// HW_BUGFINDER_KEEP_NATION=1 never presses the International page's "Step down", so a national job reaches the summer;
/// HW_BUGFINDER_SEASONS sets how many seasons each plays (default 1); HW_BUGFINDER_SEED plays them all on one seed;
/// HW_BUGFINDER_TOUR saves a screenshot of every page and tab at some sweeps ("1": the first day and day 70;
/// "live game" adds the live court and its box score tab, mid-game and at the final, and the match screen's views and tabs; "nation" shoots Squad, Tactics and Rotation
/// with a national job's flag on, which every sweep now also visits; "mid-March" shoots the sweep on the first day from Mar 15,
/// after Selection Sunday, each season; "deadline day" shoots a pro career's trade deadline; "after the Final Four" shoots a
/// college career's first day from Apr 9; "during the Finals" shoots an NBA career with the Finals one to three games in;
/// "All-Star week" shoots a pro career with the ten starters' reveal still fresh; "signing day" shoots a college career
/// on the first day National Signing Day's board is up; the nation career adds "summer tournament" and "mid-tournament"); HW_BUGFINDER_SCALE (1.3) plays at
/// 130% text on a 1280x800 window; HW_BUGFINDER_PIXEL=1 plays the live game in the pixel view (without it, it is only tried mid-game).</para>
/// </summary>
[Collection(SharedUiState.Name)]
public class BugFinderTests
{
    private readonly ITestOutputHelper _out;
    public BugFinderTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void Bug_finder_report()
    {
        var dir = Environment.GetEnvironmentVariable("HW_BUGFINDER");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        var careers = (Environment.GetEnvironmentVariable("HW_BUGFINDER_CAREERS") ?? "nba-contender,nba-rebuild,gleague,bottom,college,fired")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        int seasons = int.TryParse(Environment.GetEnvironmentVariable("HW_BUGFINDER_SEASONS"), out var n) ? n : 1;

        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        // Bug hunt 43: HW_BUGFINDER_SCALE (for example 1.3) plays at a larger text size on a 1280x800 window, the way the
        // panel's Ana (130% text) and Run261's fixture see the game, so the tour's shots show what is cut at that size.
        double scale = double.TryParse(Environment.GetEnvironmentVariable("HW_BUGFINDER_SCALE"), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var sc) && sc > 1 ? sc : 1.0;
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false, UiScale = scale,
            PixelMatch = Environment.GetEnvironmentVariable("HW_BUGFINDER_PIXEL") == "1" }); // bug hunt 119: play the live game in the pixel view
        var sink = new BugFinder.BindingSink();
        var oldSink = Avalonia.Logging.Logger.Sink;
        Avalonia.Logging.Logger.Sink = sink;
        var vm = new MainViewModel();
        var window = new MainWindow { DataContext = vm, Width = scale > 1 ? 1280 : 1480, Height = scale > 1 ? 800 : 900 };
        window.Show();
        var bf = new BugFinder(vm, window, Path.Combine(dir, "shots"));
        var log = new List<string>();
        void L(string x) { log.Add($"{DateTime.Now:HH:mm:ss} {x}"); _out.WriteLine(x); File.AppendAllText(Path.Combine(dir, "progress.txt"), x + "\n"); }
        bf.Log = L;
        // HW_BUGFINDER_TOUR: "1" for the first day and day 70, or a comma-separated list of sweep labels' starts ("first day,offseason").
        var tour = Environment.GetEnvironmentVariable("HW_BUGFINDER_TOUR");
        if (!string.IsNullOrWhiteSpace(tour))
            bf.TourAt = tour.Trim() == "1" ? new[] { "first day", "day 70" } : tour.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        try
        {
            foreach (var career in careers)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                bf.Career = career;
                int before = bf.Findings.Count;
                try { Play(career, seasons, vm, window, bf, L); }
                catch (Exception ex) { bf.Add("crash", "(career)", $"{ex.GetType().Name}: {ex.Message} [{ex.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("Hardwood."))?.Trim()}]", true); }
                L($"{career}: done in {sw.Elapsed.TotalMinutes:F1} min, {bf.Findings.Count - before} new findings; pages {bf.Pages}, tabs {bf.Tabs}, buttons {bf.Buttons}, days {bf.Days}, reloads {bf.Reloads}{(bf.TourShots > 0 ? $", tour shots {bf.TourShots}" : "")}");
                WriteReport(dir, bf, sink, log);
            }
        }
        finally
        {
            Avalonia.Logging.Logger.Sink = oldSink;
            window.Close();
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            WriteReport(dir, bf, sink, log);
        }
    }

    private static void Play(string career, int seasons, MainViewModel vm, MainWindow window, BugFinder bf, Action<string> L)
    {
        ulong seed = career switch { "nba-rebuild" => 77, "gleague" => 31, "bottom" => 9, "college" => 2026, "college-blue" => 31, "college-low" => 77, "college-mid" => 9, "fired" => 55, "out-of-work" => 31, "nation" => 31, "abroad" => 31, "abroad-aba" => 77, _ => 2026 };
        // Bug hunt 21: HW_BUGFINDER_SEED plays every career on another seed, so a hunt can vary the program
        // (CriticBot's `college 3 77` is Providence, sacked in year 3) without a new career name.
        if (ulong.TryParse(Environment.GetEnvironmentVariable("HW_BUGFINDER_SEED"), out var seedOverride)) seed = seedOverride;
        var (probe, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
        int teamId = career switch
        {
            "nba-contender" => probe.Teams.OrderByDescending(t => QuickSim.Strength(t)).First().Id,
            "nba-rebuild" => probe.Teams.OrderBy(t => QuickSim.Strength(t)).First().Id,
            "fired" => probe.Teams.OrderBy(t => QuickSim.Strength(t)).ElementAt(10).Id,
            // Hunt 107: a career begun out of work (run 460), which no finder career had started from; the league's middle club is
            // only the team he looked at, and he never coaches it.
            "out-of-work" => probe.Teams.OrderBy(t => QuickSim.Strength(t)).ElementAt(14).Id,
            // Hunt 108: a club coach who also coaches the USA, for a summer held by his nation's tournament (its opener played live).
            "nation" => probe.Teams.OrderBy(t => QuickSim.Strength(t)).ElementAt(14).Id,
            "gleague" => world[UsaPyramid.Tier2].Clubs.OrderBy(t => QuickSim.Strength(t)).ElementAt(15).Id,
            "bottom" => world[UsaPyramid.Tier5].Clubs.OrderBy(t => QuickSim.Strength(t)).First().Id,
            "college" => world.College!.Programs.OrderByDescending(t => QuickSim.Strength(t)).ElementAt(49).Id,
            // Bug hunt 19 (college focus): a blue blood on seed 31 and a low-major (the 281st strongest) on seed 77.
            "college-blue" => world.College!.Programs.OrderByDescending(t => QuickSim.Strength(t)).First().Id,
            "college-low" => world.College!.Programs.OrderByDescending(t => QuickSim.Strength(t)).ElementAt(280).Id,
            // Bug hunt 21: a mid-major (the 151st strongest) on seed 9.
            "college-mid" => world.College!.Programs.OrderByDescending(t => QuickSim.Strength(t)).ElementAt(150).Id,
            // Bug hunt 43: careers abroad, which the finder had never reached (the checklist's "an ABA or EuroLeague career"):
            // Spain's strongest club (the Liga ACB and the EuroLeague) and a mid-table ABA League club.
            "abroad" => world[Competitions.Spain].Clubs.OrderByDescending(t => QuickSim.Strength(t)).First().Id,
            "abroad-aba" => world[WorldLeagues.Aba].Clubs.OrderByDescending(t => QuickSim.Strength(t)).ElementAt(world[WorldLeagues.Aba].Clubs.Count / 2).Id,
            _ => throw new ArgumentException(career),
        };
        var path = Path.Combine(Path.GetTempPath(), $"hw-bug-{career}-{Guid.NewGuid():N}.hwsave");
        var session = GameSession.NewGame(seed, teamId, path, outOfWork: career == "out-of-work", assistantRuns: seed % 2 == 1);   // run 582: odd seeds start as a new career ships, even ones with the coach's own bench
        vm.AttachSession(session);
        bf.Settle();
        L($"{career}: {(session.Employed ? $"{session.HumanTeam.FullName} ({session.HumanLeagueName})" : $"no club, looked at {session.HumanTeam.FullName}")}, seed {seed}, {session.Today:MMM d yyyy}");
        bf.SweepAll("first day");
        bf.Invariants();
        if (career == "out-of-work")
        {
            bf.SaveAndReload("first day out of work");
            FindWork(vm, bf, L);
        }
        if (career == "nation") TakeNation(vm, bf, L);

        int startYear = vm.Session!.League.Season;
        bool livePlayed = false, firedDone = career != "fired", wasEmployed = vm.Session!.Employed;
        var sweepAt = new HashSet<int> { 70 };
        var marchSwept = new HashSet<int>();
        var deadlineSwept = new HashSet<int>();
        var championsSwept = new HashSet<int>();
        var finalsSwept = new HashSet<int>();
        var allStarSwept = new HashSet<int>();
        var signingSwept = new HashSet<int>();
        int days = 0, inSeasonDays = 0, guard = 0;
        var club = vm.Session!.HumanTeam;
        while (vm.Session!.League.Season < startYear + seasons && guard++ < 1400)
        {
            var s = vm.Session!;
            // A change of club (a job taken) is worth a line in the log.
            if (s.HumanTeam.Id != club.Id) { L($"{career}: the club is now {s.HumanTeam.FullName} ({s.HumanLeagueName}, was {club.FullName}) on {s.Today:MMM d yyyy}"); }
            club = s.HumanTeam;
            // Bug-hunt Nov 17: a board's sacking (the bottom career after its first season) was never logged, and the bot
            // then sat out of work for the rest of the run, so promotion was never reached. Log it and look for work.
            if (wasEmployed && !s.Employed)
            {
                var job = s.Coach.History.LastOrDefault();
                L($"{career}: sacked by the board on {s.Today:MMM d yyyy}{(job != null ? $" ({job.TeamName}, {job.Wins}-{job.Losses})" : "")}");
                vm.AfterTick();
                bf.SweepAll("out of work");
                FindWork(vm, bf, L);
                wasEmployed = vm.Session!.Employed;
                continue;
            }
            wasEmployed = s.Employed;
            if (s.Phase == SessionPhase.Offseason) { Offseason(vm, window, bf, L); continue; }
            // One live game a career, the way the player sees it: the studio show, the live game, the box score.
            // (A national coach's live game is his nation's tournament opener, in the summer.)
            if (!livePlayed && career != "nation" && s.Phase == SessionPhase.RegularSeason && s.HumanPlaysToday && s.Employed)
            {
                livePlayed = true;
                LiveGame(vm, window, bf, L);
                bf.Invariants();
                continue;
            }
            var phase = s.Phase;
            s.AdvanceDay();
            days++;
            if (vm.Session!.Phase is SessionPhase.RegularSeason or SessionPhase.Postseason || s.InCollege) inSeasonDays++;
            if (days % 3 == 0 || vm.Session.Phase != phase) vm.AfterTick();
            bf.Invariants();
            if (vm.Session.Phase != phase) { L($"{career}: {phase} → {vm.Session.Phase} on {vm.Session.Today:MMM d yyyy} ({vm.Session.HumanTeam.FullName}, {vm.Session.HumanLeagueName})"); vm.AfterTick(); bf.SweepAll($"start of {vm.Session.Phase}"); bf.SaveAndReload($"start of {vm.Session.Phase}"); }
            if (sweepAt.Contains(inSeasonDays) && vm.Session.Phase != SessionPhase.Offseason)
            {
                sweepAt.Remove(inSeasonDays);
                vm.AfterTick();
                bf.SweepAll($"day {inSeasonDays} of the season");
                bf.SaveAndReload($"day {inSeasonDays}");
            }
            // Hunt 98: March was never on screen (Selection Sunday's board, the bracket, the playoff race). One sweep a
            // season on the first day from Mar 15 (after Selection Sunday, before the first round), with a reload.
            else if (vm.Session.Today.Month == 3 && vm.Session.Today.Day >= 15 && marchSwept.Add(vm.Session.Today.Year) && vm.Session.Employed)
            {
                vm.AfterTick();
                bf.SweepAll("mid-March");
                bf.SaveAndReload("mid-March");
            }
            // Hunt 101: runs 521–523 built deadline day's board and the Final Four / champions board, which no sweep
            // reached. A pro career sweeps on the trade deadline itself (the January window's board, mid-day); a college
            // career sweeps on the first day from Apr 9, after the title game, with a reload each. On the open market (the
            // transfer windows) the deadline is the January window's last day, Jan 31, when run 521's board is live.
            else if (!vm.Session.InCollege && vm.Session.Employed && vm.Session.Phase == SessionPhase.RegularSeason
                     && vm.Session.Today == (vm.Session.League.Finance.OpenMarket ? new DateOnly(vm.Session.League.Season + 1, 1, 31) : vm.Session.TradeDeadline)
                     && deadlineSwept.Add(vm.Session.Today.Year))
            {
                vm.AfterTick();
                bf.SweepAll("deadline day");
                bf.SaveAndReload("deadline day");
            }
            else if (vm.Session.InCollege && vm.Session.Employed && vm.Session.Today.Month == 4 && vm.Session.Today.Day >= 9
                     && championsSwept.Add(vm.Session.Today.Year))
            {
                vm.AfterTick();
                bf.SweepAll("after the Final Four");
                bf.SaveAndReload("after the Final Four");
            }
            // Hunt 102: run 525's Finals board was only swept once the summer had come (the champions' stage). An NBA career
            // sweeps once a season with the series under way (one to three games in), the series tracker's stage, with a reload.
            else if (vm.Session.InNabl && vm.Session.Employed && vm.Session.Phase == SessionPhase.Postseason
                     && FinalsShow.Build(vm.Session) is { Played: >= 1 and <= 3, Champion: null }
                     && finalsSwept.Add(vm.Session.Today.Year))
            {
                vm.AfterTick();
                bf.SweepAll("during the Finals");
                bf.SaveAndReload("during the Finals");
            }
            // Hunt 105: run 533's All-Star reveal keeps its cards closed for a week after the game, and no sweep fell in that week
            // (day 70 is before it, mid-March after). A pro career sweeps once a season on the first day the teams are out.
            else if (!vm.Session.InCollege && vm.Session.Employed && AllStarShow.Build(vm.Session) != null && AllStarShow.Fresh(vm.Session)
                     && allStarSwept.Add(vm.Session.Today.Year))
            {
                vm.AfterTick();
                bf.SweepAll("All-Star week");
                bf.SaveAndReload("All-Star week");
            }
            // Hunt 106: run 535's National Signing Day board opens on Apr 15 with its cards closed; the sweep after the Final Four is
            // six days too early for it. A college career sweeps once a season on the first day the board is up.
            else if (vm.Session.InCollege && vm.Session.Employed && Hardwood.Core.College.SigningDayShow.Ready(vm.Session.World.College)
                     && signingSwept.Add(vm.Session.Today.Year))
            {
                vm.AfterTick();
                bf.SweepAll("signing day");
                bf.SaveAndReload("signing day");
            }
            else if (days % 45 == 0) bf.SaveAndReload($"day {days}");
            // The fired career: sacked a third of the way in, then finds work through the Board page.
            if (!firedDone && inSeasonDays == 50)
            {
                firedDone = true;
                Fired(vm, bf, L);
                wasEmployed = vm.Session!.Employed;
            }
        }
        vm.AfterTick();
        bf.SweepAll("the end of the run");
        bf.SaveAndReload("the end of the run");
    }

    private static void Pump(MainViewModel vm, int ms = 30000)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        do { Dispatcher.UIThread.RunJobs(); Thread.Sleep(5); } while (vm.IsBusy && sw.ElapsedMilliseconds < ms);
        Dispatcher.UIThread.RunJobs();
    }

    private static Avalonia.Controls.Button? Find(MainWindow w, string startsWith) =>
        w.GetVisualDescendants().OfType<Avalonia.Controls.Button>().FirstOrDefault(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled && BugFinder.Label(b).TrimStart('‹', ' ').StartsWith(startsWith, StringComparison.OrdinalIgnoreCase));

    /// <summary>Selects the live page's tab with this header; returns its TabControl (null if there's no such tab).</summary>
    private static Avalonia.Controls.TabControl? OpenTab(MainWindow w, string header)
    {
        foreach (var tc in w.GetVisualDescendants().OfType<Avalonia.Controls.TabControl>().Where(t => t.IsEffectivelyVisible))
        {
            var items = tc.Items.OfType<Avalonia.Controls.TabItem>().ToList();
            int i = items.FindIndex(t => t.Header as string == header);
            if (i < 0) continue;
            tc.SelectedIndex = i;
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            return tc;
        }
        return null;
    }

    private static void Click(Avalonia.Controls.Button b) =>
        typeof(Avalonia.Controls.Button).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(b, null);

    /// <summary>Run 343: a question holds Continue until it's answered (Danny's Inbox rule), so answer as a player would.</summary>
    public static void AnswerQuestions(MainViewModel vm)
    {
        if (vm.Session is not { } s) return;
        foreach (var d in InboxRules.Questions(s)) s.Answer(d.Id, d.SafeOption);
        // Run 344: a hurt player left in the rotation holds the game too; a player presses Suggest rotation.
        if (SquadRules.InjuredInRotation(s) != null) s.HumanTeam.DepthChart = RotationViewModel.Suggest(s.HumanTeam, RotationViewModel.SuggestDate(s, s.HumanTeam));
        // Run 366: a call-up that's due holds the game too; a player presses Assistant's twelve and Confirm.
        if (s.CallUpStopDue) { s.ReopenCallUp(); s.AssistantCallUp(); s.ConfirmCallUp(); }
        vm.RefreshHeader();
    }

    private static void LiveGame(MainViewModel vm, MainWindow window, BugFinder bf, Action<string> L)
    {
        vm.LiveGames = true;
        AnswerQuestions(vm);
        vm.ContinueCommand.Execute(null);
        Pump(vm);
        bf.Settle();
        // Run 353: a match day opens on the Pre-game page; Watch live starts the game.
        if (vm.CurrentPage is PreGameViewModel)
        {
            var watch = window.GetVisualDescendants().OfType<Avalonia.Controls.Button>().FirstOrDefault(b => b.Name == "WatchButton" && b.IsEffectivelyVisible);
            if (watch == null) { bf.Add("dead end", "Pre-game", "no Watch live button", true); vm.GoBack(); return; }
            Click(watch); Pump(vm); bf.Settle();
        }
        if (vm.CurrentPage is StudioShowViewModel)
        {
            var labels = window.GetVisualDescendants().OfType<Avalonia.Controls.Button>().Where(b => b.IsEffectivelyVisible).Select(BugFinder.Label).ToList();
            L($"studio show buttons: {string.Join(", ", labels.Distinct())}");
            var go = Find(window, "Tip off") ?? Find(window, "Sim the game");
            if (go == null) { bf.Add("dead end", "Studio show", "no button to get from the studio show to the game", true); return; }
            Click(go); bf.Settle();
        }
        if (vm.CurrentPage is not LiveGameViewModel live)
        {
            bf.Add("dead end", "Live game", $"Tip off on the studio show opened {vm.CurrentPage?.GetType().Name}, not the live game", true);
            vm.InLiveGame = false; vm.Navigate("Home");
            return;
        }
        // The live page's controls, each pressed once mid-game.
        live.Refresh();
        // Run 514: game night's pregame boards (run 513) cover the court and the panel; tour them, then press "Lineup & tactics"
        // as a player would, so the mid-game checks meet the tabs.
        if (live.PregameUp)
        {
            bf.Settle();
            bf.Scan("Game night", "live game pregame board");
            bf.Tour("Game night board", "live game pregame board");
            if (Named(window, "SkipBoardsButton") is { } skip) { Click(skip); bf.Settle(); }
            else { bf.Add("dead end", "Live game", "the pregame board has no \"Lineup & tactics\" button", true); live.SkipBoardsCommand.Execute(null); }
            if (live.BoardUp) bf.Add("no feedback", "Live game", "\"Lineup & tactics\" left the pregame board up", true);
        }
        // Run 355: one right panel. Each control sits on a tab (opened first).
        foreach (var (tab, label) in new[] { ("Stats", "Game flow"), ("Stats", "Close"), ("Stats", "Shot charts"), ("Stats", "Close"), ("Plays", "Plays"), ("Tactics", "Defence"), ("Tactics", "Stop at breaks"), ("Yours", "Apply lineup") })
        {
            if (Find(window, tab) is { } t) { Click(t); bf.Settle(); } else bf.Add("dead end", "Live game", $"no \"{tab}\" tab mid-game", true);
            string? first = label switch { "Apply lineup" => "PickersToggle", _ => null };
            var opener = first == null ? null : window.GetVisualDescendants().OfType<Avalonia.Controls.Button>().FirstOrDefault(x => x.Name == first && x.IsEffectivelyVisible);
            if (opener != null) { Click(opener); bf.Settle(); }
            // Hunt 112: a narrow page calls the tick box "Breaks" (run 547), so it is found by its name.
            var b = label == "Stop at breaks" ? Named(window, "BreaksBox") : Find(window, label);
            if (b == null) { bf.Add("dead end", "Live game", $"no \"{label}\" button mid-game"); continue; }
            try { Click(b); bf.Settle(); } catch (Exception ex) { bf.Add("crash", "Live game", $"\"{label}\": {(ex.InnerException ?? ex).Message}", true); }
            if (opener != null) { Click(opener); bf.Settle(); }
        }
        QuickControls(live, window, bf, L);
        // The 2D tracker and the live box score (v0.98.0): step into the game, then look at the court and the box tab.
        LiveTracker(live, window, bf, 60, "mid-game");
        MatchFrame(live, window, bf);
        var sim = Find(window, "Sim to end");
        // Hunt 112: the presses above can play a short college game out, and a finished game has no Sim to end.
        if (live.Complete) { }
        else if (sim == null) { bf.Add("dead end", "Live game", "no Sim to end button", true); live.SimToEnd(); }
        else Click(sim);
        bf.Settle();
        if (!live.Complete) bf.Add("dead end", "Live game", "Sim to end didn't finish the game", true);
        LiveTracker(live, window, bf, 0, "final");
        var cont = Find(window, "Continue");
        if (cont == null) { bf.Add("dead end", "Live game", "a finished live game has no Continue", true); live.Continue(); }
        else Click(cont);
        Pump(vm);
        bf.Settle();
        if (vm.CurrentPage is not BoxScoreViewModel) bf.Add("dead end", "Live game", $"Continue after the game opened {vm.CurrentPage?.GetType().Name}, not the box score", true);
        else
        {
            // Run 352: the box score as drawn leaves by its gold "Continue" (Danny's mock-up).
            var back = Find(window, "Back") ?? window.GetVisualDescendants().OfType<Avalonia.Controls.Button>().FirstOrDefault(b => b.Name == "ContinueButton" && b.IsEffectivelyVisible);
            if (back == null) bf.Add("dead end", "Box score", "the box score after a live game has no Back button", true);
        }
        if (vm.InLiveGame) { bf.Add("dead end", "Live game", "still in the live game after Continue (the sidebar stays locked)", true); vm.InLiveGame = false; }
        vm.Navigate("Home");
        L($"live game played: {vm.Session!.MyRecord.Wins}-{vm.Session.MyRecord.Losses}");
    }

    /// <summary>Hunt 109: run 542's match screen: every panel folded and opened by its own button, the views, the tabs, the filters
    /// and every shout on and off, mid-game. Checks that each press does what it says, that a cancelled shout puts the tactics back,
    /// and that nothing is ahead of the scoreboard. Tour shots (with "live game"): "live game Coach view" and so on.</summary>
    private static void MatchFrame(LiveGameViewModel live, MainWindow window, BugFinder bf)
    {
        const string page = "Match screen";
        bool Press(string name)
        {
            if (Named(window, name) is not { } b) { bf.Add("dead end", page, $"no {name} on screen", true); return false; }
            Click(b); bf.Settle(); return true;
        }
        void Check(bool ok, string what) { if (!ok) bf.Add("no feedback", page, what, true); }
        var before = live.Layout;
        try
        {
            if (live.Complete || live.BoardUp || live.ShowBreak) { bf.Log?.Invoke($"match frame not pressed: the game is {(live.Complete ? "over" : "at a break")}"); return; }
            foreach (var (view, name, on) in new (string, string, Func<bool>)[] { ("Full court", "CourtViewButton", () => live.IsFullCourt), ("Coach", "CoachViewButton", () => live.IsCoach) })
            {
                if (Press(name)) Check(on(), $"\"{view}\" didn't set the view");
                bf.Scan(page, $"live game {view} view"); bf.Tour($"Match {view}", $"live game {view} view");
            }
            // On a page too narrow for both side panels only one shows: open the one that waits as its tab first.
            if (live.RailFolded && Press("OpenRail")) Check(live.RailShown, "Shouts didn't open the shouts");
            if (Press("FoldRail")) Check(live.RailFolded, "Fold left the shouts open");
            if (live.PanelFolded && Press("OpenPanel")) Check(live.PanelShown, "Players didn't open the players' panel");
            if (Press("FoldPanel")) Check(live.PanelFolded, "the fold button left the players' panel open");
            if (Press("FoldControls")) Check(live.ControlsFolded, "Hide left the controls open");
            if (Press("OpenControls")) Check(live.ControlsShown, "Controls didn't bring the controls back");
            if (Press("SaveViewButton")) Check(live.IsMine, "\"Save view\" didn't make this layout My view");
            if (Press("BroadcastViewButton")) { Check(live.IsBroadcast, "\"Broadcast\" didn't set the view"); bf.Scan(page, "live game Broadcast view"); bf.Tour("Match Broadcast", "live game Broadcast view"); }
            // Broadcast folds the controls, and the views' buttons stay on the bar above the court.
            if (Press("MyViewButton")) Check(live.IsMine, "\"My view\" didn't bring the saved layout back");
            if (Press("CoachViewButton") && live.PanelFolded) Press("OpenPanel");
            foreach (var (tab, on) in new (string, Func<bool>)[] { ("MatchupsTab", () => live.IsMatchups), ("TheirsTab", () => live.IsTheirs), ("SubsTab", () => live.IsSubs) })
            {
                if (Press(tab)) Check(on(), $"{tab} didn't open");
                bf.Scan(page, $"live game {tab}"); bf.Tour($"Match {tab}", $"live game {tab}");
            }
            if (live.OurFive.Count != 5 || live.TheirFive.Count != 5) bf.Add("wrong number", page, $"{live.OurFive.Count} of ours and {live.TheirFive.Count} of theirs on the floor", true);
            // Every filter off and on again: the court must draw without an error.
            foreach (var f in live.Filters.ToList()) { bool was = f.On; f.On = !was; bf.Settle(); Check((f.Mark == Hardwood.Desktop.Controls.CourtMarks.None ? live.BenchShown : live.Marks.HasFlag(f.Mark)) == !was, $"the {f.Label} filter didn't change the court"); f.On = was; }
            // Bug hunt 119: the pixel people (visual run V1) and the discs, each chosen in turn, with both of the pixel cameras.
            bool pixelWas = live.PixelView, wholeWas = live.PixelWhole;
            bool PixelUp() => window.GetVisualDescendants().OfType<Hardwood.Desktop.Controls.PixelCourt>().Any(c => c.IsEffectivelyVisible);
            live.ChoosePictureCommand.Execute("pixel"); bf.Settle();
            Check(live.PixelView && PixelUp(), "choosing Pixel didn't show the pixel court");
            for (int i = 0; i < 2; i++)
            {
                string cam = live.PixelWhole ? "whole court" : "follow the ball";
                bf.Scan(page, $"live game pixel {cam}"); bf.Tour($"Match pixel {cam}", $"live game pixel {cam}");
                bool whole = live.PixelWhole;
                if (Press("PixelCamera")) Check(live.PixelWhole != whole, "the pixel camera's button didn't change the camera");
            }
            live.ChoosePictureCommand.Execute("discs"); bf.Settle();
            Check(live.DiscView && !PixelUp(), "choosing Discs didn't take the pixel court away");
            live.PixelWhole = wholeWas; live.PixelView = pixelWas; bf.Settle();
            if (Hardwood.Desktop.Controls.PixelCourt.LastRenderError is { } pixelErr) bf.Add("crash", page, $"the pixel court: {pixelErr}", true);
            // Every shout on and off again: it says so, and the tactics are as they were.
            if (live.RailFolded) Press("OpenRail");
            foreach (var row in live.ShoutRows.ToList())
            {
                var was = Hardwood.Core.Presentation.TacticSnapshot.Of(live.Us.Tactic);
                live.ShoutWaitOverForTest();   // run 545: 45 seconds apart in play
                if (!row.Can) { Check(row.Blocked.Length > 0, $"the shout \"{row.Label}\" is greyed without a reason"); continue; }
                live.ToggleShoutCommand.Execute(row.Key); bf.Settle();
                Check(row.IsOn, $"the shout \"{row.Label}\" didn't go on");
                Check(row.Plus.Length > 0 && row.Minus.Length > 0, $"the shout \"{row.Label}\" doesn't say what it gives and costs");
                live.ToggleShoutCommand.Execute(row.Key); bf.Settle();
                if (Hardwood.Core.Presentation.TacticSnapshot.Of(live.Us.Tactic) != was) bf.Add("wrong number", page, $"\"{row.Label}\" on and off left the tactics changed", true);
            }
            if (Hardwood.Desktop.Controls.MatchCourt.LastRenderError is { } err) bf.Add("crash", page, $"the court: {err}", true);
        }
        catch (Exception ex) { bf.Add("crash", page, (ex.InnerException ?? ex).Message, true); }
        finally { live.Layout = before; bf.Settle(); }
    }

    /// <summary>A visible button by its name.</summary>
    private static Avalonia.Controls.Button? Named(MainWindow window, string name) =>
        window.GetVisualDescendants().OfType<Avalonia.Controls.Button>().FirstOrDefault(b => b.Name == name && b.IsEffectivelyVisible);

    /// <summary>The live court and the box score tab beside it (v0.98.0's tracker slice): Step a number of plays, scan the
    /// court, open the Box score tab and check each team's line agrees with the scoreboard (the team row, the players'
    /// points added up, five on the floor mid-game). Tour shots are labelled "live game mid-game" / "live game final".</summary>
    /// <summary>Run 543: coach a spell of the game through the quick controls' own buttons: every one of them, a few trips apart.</summary>
    private static void QuickControls(LiveGameViewModel live, MainWindow window, BugFinder bf, Action<string> L)
    {
        try
        {
            int pressed = 0;
            // Run 545: the bench row: a man picked, then the assistant's own choice of who comes off, then called off again.
            for (int i = 0; i < 6 && live.CanStep; i++) live.StepOne();
            bf.Settle();
            if (live.BenchShown && !live.HalfUp && !live.ShowBreak && !live.Complete)
            {
                var chip = window.GetVisualDescendants().OfType<Avalonia.Controls.ItemsControl>().FirstOrDefault(x => x.Name == "BenchChipRow" && x.IsEffectivelyVisible)
                    ?.GetVisualDescendants().OfType<Avalonia.Controls.Button>().FirstOrDefault(b => b.IsEffectivelyEnabled);
                if (chip == null) bf.Add("dead end", "Live game", "nobody on the bench row can be picked", true);
                else
                {
                    Click(chip); bf.Settle(); pressed++;
                    if (live.BenchMan == null) bf.Add("no feedback", "Live game", "a man on the bench row did nothing", true);
                    bf.Scan("Live game bench row", "a man picked");
                    if (Named(window, "TipButton") is { } go) { Click(go); bf.Settle(); pressed++; }
                    if (!live.SubWaiting) bf.Add("no feedback", "Live game", "the bench row's sub isn't waiting", true);
                    else if (Named(window, "TipButton") is { } off) { Click(off); bf.Settle(); pressed++; if (live.SubWaiting) bf.Add("no feedback", "Live game", "Cancel sub did nothing", true); }
                }
            }
            foreach (var name in new[] { "DockSub", "DockOffence", "DockDefence", "DockMatchups", "DockCallPlay", "DockPlan", "DockTimeout", "DockSub", "DockDefence", "DockMatchups", "DockCallPlay" })
            {
                for (int i = 0; i < 6 && live.CanStep && !live.WhiteboardUp; i++) live.StepOne();
                if (live.HalfUp || live.ShowBreak || live.Complete) break;
                bf.Settle();
                // Run 549: his timeout has come: the whiteboard, a play and its man on it, then back with it.
                if (live.WhiteboardUp)
                {
                    bf.Scan("Live game whiteboard", "a timeout"); bf.Tour("Timeout whiteboard", "live game quick control");
                    foreach (var which in new[] { "WhitePlayList", "WhiteMenList" })
                    {
                        var on = window.GetVisualDescendants().OfType<Avalonia.Controls.ItemsControl>().FirstOrDefault(x => x.Name == which && x.IsEffectivelyVisible)
                            ?.GetVisualDescendants().OfType<Avalonia.Controls.Button>().FirstOrDefault(b => b.IsEffectivelyEnabled);
                        if (on == null) { bf.Add("dead end", "Live game whiteboard", $"nothing to press on {which}", true); break; }
                        var was = live.WhitePick;
                        Click(on); bf.Settle(); pressed++;
                        if (live.WhitePick == was) bf.Add("no feedback", "Live game whiteboard", $"a press on {which} changed nothing", true);
                    }
                    if (Named(window, "WhiteGoButton") is { } run) { Click(run); bf.Settle(); pressed++; }
                    if (live.WhiteboardUp || !live.Running) bf.Add("dead end", "Live game whiteboard", "Run it did not go back to the game", true);
                    if (live.Running) live.PlayPause();
                    bf.Settle();
                }
                // Run 547: a play still waiting (his side has been on the break) is called off first.
                if (name == "DockCallPlay" && live.PlayWaiting && Named(window, "DockCancelPlay") is { } stop) { Click(stop); bf.Settle(); pressed++; if (live.PlayWaiting) bf.Add("no feedback", "Live game", "Cancel play did nothing", true); }
                if (Named(window, name) is not { } open) { bf.Add("dead end", "Live game", $"no {name} under the court", true); continue; }
                Click(open); bf.Settle(); pressed++;
                if (name == "DockTimeout") { if (!live.TimeoutWaiting) bf.Add("no feedback", "Live game", "Timeout did nothing", true); continue; }
                if (!live.QuickOpen) { bf.Add("no feedback", "Live game", $"{name} opened nothing", true); continue; }
                bf.Scan("Live game quick control", name);
                if (name is "DockCallPlay" or "DockOffence") bf.Tour($"Quick {name}", "live game quick control");   // hunt 112
                // Two steps at most: the first choice that can be taken each time.
                for (int step = 0; step < 2 && live.QuickOpen; step++)
                {
                    var list = window.GetVisualDescendants().OfType<Avalonia.Controls.ItemsControl>().FirstOrDefault(x => x.Name == "QuickList" && x.IsEffectivelyVisible);
                    var choice = list?.GetVisualDescendants().OfType<Avalonia.Controls.Button>().FirstOrDefault(b => b.IsEffectivelyEnabled);
                    if (choice == null) { if (!live.HasQuickNote) bf.Add("dead end", "Live game", $"{name}: no choice and no word why", true); break; }
                    Click(choice); bf.Settle(); pressed++;
                }
                if (live.QuickOpen) live.CloseQuick();
                if (live.Status.Length == 0) bf.Add("no feedback", "Live game", $"{name}: a choice was made and nothing said so", true);
            }
            L($"live game: {pressed} presses on the quick controls; {string.Join("; ", live.SinceRows.Select(r => $"{r.Name}: {r.Line}"))}");
        }
        catch (Exception ex) { bf.Add("crash", "Live game quick controls", $"{ex.GetType().Name}: {ex.Message}", true); }
    }

    private static void LiveTracker(LiveGameViewModel live, MainWindow window, BugFinder bf, int steps, string when)
    {
        try
        {
            live.ShowCourt = true;
            for (int i = 0; i < steps && live.CanStep; i++) live.StepOne();
            bf.Settle();
            bf.Scan("Live game", $"live game {when}");
            bf.Tour("Live game court", $"live game {when}");
            // Run 514: the halftime and final boards cover the court; put them away by their own buttons, as a player would.
            if (live.HalfUp)
            {
                if (Named(window, "HalfShowButton") is { } hs) { Click(hs); bf.Settle(); }
                else { bf.Add("dead end", "Live game", "the halftime board has no way to the halftime show", true); live.ToHalftimeShowCommand.Execute(null); }
            }
            if (live.FinalUp)
            {
                if (Named(window, "ToPostgameButton") is { } pg) { Click(pg); bf.Settle(); }
                else { bf.Add("dead end", "Live game", "the final board has no way to the postgame show", true); live.ToPostgameCommand.Execute(null); }
            }
            // Run 158: at the final the HSN desk (or the break card) is up over the court; put it away first, as a player would.
            if (live.ShowBreak && Find(window, "Hide") is { } hide) { Click(hide); bf.Settle(); }
            if (Find(window, "Stats") is { } stats) { Click(stats); bf.Settle(); }
            var boxTab = Find(window, "Full box score");
            if (boxTab == null) { bf.Add("dead end", "Live game", $"no Box score tab beside the court ({when})", true); return; }
            Click(boxTab); bf.Settle();
            if (!live.ShowBox) { bf.Add("no feedback", "Live game", $"the Box score tab didn't open the box score ({when})", true); return; }
            foreach (var (side, rows, score) in new[] { ("away", live.AwayBox, live.AwayScore), ("home", live.HomeBox, live.HomeScore) })
            {
                if (rows.Count == 0 || !rows[^1].Total) { bf.Add("wrong number", "Live game", $"the {side} box score has no team row ({when})", true); continue; }
                if (rows[^1].Pts != score.ToString())
                    bf.Add("wrong number", "Live game", $"the {side} box score's team row says {rows[^1].Pts} points, the scoreboard {score} ({when})", true);
                int sum = rows.Where(r => !r.Total).Sum(r => int.TryParse(r.Pts, out var p) ? p : 0);
                if (sum != score) bf.Add("wrong number", "Live game", $"the {side} players' points add up to {sum}, the scoreboard says {score} ({when})", true);
                int on = rows.Count(r => r.OnCourt);
                if (!live.Complete && on != 5) bf.Add("wrong number", "Live game", $"the {side} box score marks {on} players on the floor ({when})", true);
            }
            bf.Scan("Live game box score", $"live game {when}");
            bf.Tour("Live game box score", $"live game {when}");
            if (Find(window, "Close") is { } close) { Click(close); bf.Settle(); }
        }
        catch (Exception ex) { bf.Add("crash", "Live game", $"tracker / box score ({when}): {(ex.InnerException ?? ex).Message}", true); }
    }

    /// <summary>Hunt 108: the USA's job, offered as a federation's ordinary offer and accepted, so his nation is at every tournament.
    /// (The federations only call coaches with a name, so a bot's own career never reached a coached tournament.)</summary>
    private static void TakeNation(MainViewModel vm, BugFinder bf, Action<string> L)
    {
        var s = vm.Session!;
        var usa = Hardwood.Core.International.NationalTeams.Ranked(s).First(t => t.Nation.Code == "USA");
        s.NationalJobState.Offers.Add(new Hardwood.Core.International.NationalOffer("USA", usa.Name, usa.Rank, s.Today, s.Today.AddDays(14)));
        if (!s.AcceptNationalOffer("USA")) bf.Add("state", "International", "accepting the USA's offer did nothing", true);
        L($"nation: coach of {s.MyNation?.Name} (No. {s.MyNation?.Rank}) on {s.Today:MMM d yyyy}");
        vm.AfterTick();
        bf.SweepAll("first day with a nation");
        bf.SaveAndReload("first day with a nation");
    }

    private static void Offseason(MainViewModel vm, MainWindow window, BugFinder bf, Action<string> L)
    {
        var s = vm.Session!;
        int guard = 0, cup = 0;
        while (vm.Session!.Phase == SessionPhase.Offseason && guard++ < 12)
        {
            s = vm.Session!;
            // Hunt 108: his nation's tournament holds the summer, one press a game day. Sweep it when it opens and three games in
            // (with a reload each), coach the opener live, and don't count its presses against the summer's own steps.
            if (s.InSummerTournament && cup < 14)
            {
                guard--;
                if (cup is 0 or 3)
                {
                    string when = cup == 0 ? "summer tournament opens" : "mid-tournament";
                    L($"{when}: {s.SummerTournamentTitle}, next game {s.SummerNextGameDay:MMM d yyyy}");
                    vm.AfterTick();
                    bf.SweepAll(when);
                    bf.SaveAndReload(when);
                }
                if (cup++ == 0)
                {
                    LiveGame(vm, window, bf, L);
                    vm.LiveGames = false;
                    bf.SaveAndReload("after the live opener");
                    continue;
                }
                var (today, posted) = (vm.Session!.Today, vm.Session.Inbox.Count);
                AnswerQuestions(vm);
                vm.ContinueCommand.Execute(null);
                Pump(vm);
                bf.Settle();
                if (vm.Session!.InSummerTournament && vm.Session.Today == today && vm.Session.Inbox.Count == posted)
                    bf.Add("dead end", "International", "Continue during the summer tournament does nothing", true);
                continue;
            }
            var phase = s.Offseason?.Phase;
            L($"offseason: {phase} on {s.Today:MMM d yyyy} (roster {s.HumanTeam.Roster.Count})");
            vm.AfterTick();
            bf.SweepPage("Offseason", $"offseason, {phase}");
            bf.SweepPage("Home", $"offseason, {phase}", press: false);
            bf.SweepPage("Transactions", $"offseason, {phase}", press: false);
            bf.Invariants();
            bf.SaveAndReload($"offseason, {phase}");
            s = vm.Session!;
            // The top bar's Continue, as the player presses it; it must move on or say why not.
            int inbox = s.Inbox.Count;
            var off = vm.Page("Offseason") as OffseasonViewModel;
            string status = off?.Status ?? "";
            AnswerQuestions(vm);
            vm.ContinueCommand.Execute(null);
            Pump(vm);
            bf.Settle();
            var after = vm.Session!;
            if (after.Phase == SessionPhase.Offseason && after.Offseason?.Phase == phase)
            {
                bool told = after.Inbox.Count > inbox || (off?.Status ?? "") != status;
                if (!told) bf.Add("dead end", "Offseason", $"Continue in {phase} does nothing and says nothing (roster {after.HumanTeam.Roster.Count})", true);
                // Unblock as a player would: fill the roster from free agency, then force it.
                // Bug hunt 39: fill as a player would, with the best free agents who'd take about the minimum (asks up to twice
                // it), not the weakest in the pool: the old order put a CA 29 graduate on the Spurs (2028's Contracts up),
                // which made the later seasons' rosters unlike any a player would build.
                if (after.Employed && after.HumanTeam.Roster.Count < after.League.Finance.RosterMin)
                {
                    long min = after.League.Finance.MinSalary;
                    int need = after.League.Finance.RosterMin - after.HumanTeam.Roster.Count;
                    var cheap = after.League.FreeAgents.Where(p => after.CannotTalk(p) == null && after.DemandOf(p).Wage <= min * 2)
                        .OrderByDescending(p => p.CurrentAbility).Take(need).ToList();
                    foreach (var fa in cheap.Concat(after.League.FreeAgents.Except(cheap).OrderBy(p => p.CurrentAbility)).Take(need).ToList())
                        after.Offseason?.SignFreeAgent(after.HumanTeam, fa, 1, min);
                }
                after.AdvanceOffseason();
                vm.AfterTick();
            }
        }
        if (vm.Session!.Phase == SessionPhase.Offseason) bf.Add("dead end", "Offseason", "the offseason didn't end after 12 presses of Continue", true);
        else { vm.AfterTick(); bf.SweepAll("the new season's first day"); }
    }

    private static void Fired(MainViewModel vm, BugFinder bf, Action<string> L)
    {
        var s = vm.Session!;
        s.Fire();
        vm.AfterTick();
        L($"fired on {s.Today:MMM d yyyy}");
        bf.SweepAll("out of work");
        FindWork(vm, bf, L);
    }

    /// <summary>Look for work the way the player does: the Board page lists openings with an Apply button.</summary>
    private static void FindWork(MainViewModel vm, BugFinder bf, Action<string> L)
    {
        var s = vm.Session!;
        int days = 0, steps = 0;
        var sackedOn = s.Today;
        // Bug-hunt Nov 17 (fourth): the bot applied to the first three openings in list order and none at all in the summer,
        // so a coach sacked in May sat out until October and the finder blamed the game. Apply the way a player would: in the
        // summer too, best hire chance first. Then check the game answers by the date its "decide by" message promised.
        while (!vm.Session!.Employed && steps++ < 160)
        {
            s = vm.Session!;
            foreach (var v in s.Job.Vacancies.Where(x => x.Status == "offered").ToList())
            {
                var err = s.AcceptOffer(v.TeamId);
                if (err != null) bf.Add("state", "Board", $"accepting an offer: {err}");
                break;
            }
            if (s.Employed) break;
            var ranked = s.Job.Vacancies.Where(x => x.Status == "open")
                .Select(x => (v: x, t: s.FindTeam(x.TeamId)))
                .Where(x => x.t != null)
                .OrderByDescending(x => s.HireChanceFor(x.t!)) // run 144 (H167): the chance the Board page shows
                .Take(3).ToList();
            foreach (var (v, _) in ranked) s.Apply(v.TeamId);
            if (s.Phase == SessionPhase.Offseason)
            {
                var phase = s.Offseason?.Phase;
                s.AdvanceOffseason();
                // Bug hunt 38: H124's summer wait (run 254) marks its applications Sep 1, a date the frozen summer never shows; the
                // screen promises "once the summer is over", and clubs answer in the preseason's first days. The dead-end check
                // below still catches an answer that never comes.
                var late = s.Job.Vacancies.Where(x => x.Status == "applied" && x.DecideOn is { } d && d.DayNumber < s.Today.DayNumber - 7
                    && !(s.Job.ClubsWaitUntil is { Month: 9, Day: 1 } summer && d == summer)).ToList();
                if (late.Count > 0 && s.Phase != SessionPhase.Offseason)
                    bf.Add("state", "Board", $"out of work, {late.Count} summer application(s) promised an answer by {late.Min(x => x.DecideOn):MMM d} were still unanswered on {s.Today:MMM d yyyy} (applied in the {phase} phase)", true);
                if (s.Employed) break;
                continue;
            }
            days++;
            s.AdvanceDay();
            bf.Invariants();
        }
        vm.AfterTick();
        int waited = vm.Session.Today.DayNumber - sackedOn.DayNumber;
        if (!vm.Session.Employed) bf.Add("dead end", "Board", $"out of work for {waited} days (since {sackedOn:MMM d yyyy}) after applying to the three best openings each step (reputation {vm.Session.Coach.Reputation:0})", true);
        else { L($"re-hired by {vm.Session.HumanTeam.FullName} on {vm.Session.Today:MMM d yyyy} after {waited} days ({days} game days)"); bf.SweepAll("first day of the new job"); bf.SaveAndReload("re-hired"); }
    }

    private static readonly string[] Rank = { "crash", "save", "state", "mismatch", "dead end", "wrong text", "no feedback", "empty" };

    private static void WriteReport(string dir, BugFinder bf, BugFinder.BindingSink sink, List<string> log)
    {
        var lines = new List<string> { "# Bug finder report", "", $"Pages {bf.Pages}, tabs {bf.Tabs}, buttons pressed {bf.Buttons}, game days checked {bf.Days}, save-and-reloads {bf.Reloads}.", "" };
        foreach (var kind in Rank.Concat(bf.Findings.Select(f => f.Kind)).Distinct())
        {
            var group = bf.Findings.Where(f => f.Kind == kind).ToList();
            if (group.Count == 0) continue;
            lines.Add($"## {kind} ({group.Count})");
            foreach (var f in group) lines.Add($"- [{f.Career} · {f.Date}] **{f.Page}**: {f.What}{(f.Shot != null ? $" (shot {f.Shot})" : "")}");
            lines.Add("");
        }
        List<string> errs; lock (sink.Errors) errs = sink.Errors.ToList();
        var grouped = errs.GroupBy(e => System.Text.RegularExpressions.Regex.Replace(e, @"\d+", "#")).OrderByDescending(g => g.Count()).ToList();
        lines.Add($"## binding errors ({grouped.Count} distinct, {errs.Count} in all)");
        foreach (var g in grouped.Take(60)) lines.Add($"- ×{g.Count()} {g.First()}");
        lines.Add("");
        lines.Add("## progress");
        lines.AddRange(log.Select(l => "- " + l));
        File.WriteAllLines(Path.Combine(dir, "bug-report.md"), lines);
    }
}

/// <summary>Fixes for what review #14's bug finder found in run 53 (each with its own test).</summary>
public class BugFinderFixTests
{
    private static GameSession NewCareer(out string path)
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        path = Path.Combine(Path.GetTempPath(), $"hw-bugfix-{Guid.NewGuid():N}.hwsave");
        return GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
    }

    [Fact]
    public void Delegated_tactics_survive_a_save_and_reload()
    {
        var s = NewCareer(out var path);
        try
        {
            for (int i = 0; i < 10; i++) s.AdvanceDay();
            // Staff & Training's old "delegate tactics" set Auto; a load used to run the new-career setup and switch it off. SA1 (run
            // 579): it loads as "my assistant runs the games".
            s.HumanTeam.Tactic.Auto = true;
            s.HumanTeam.Tactic.System = Hardwood.Core.Model.OffensiveSystem.Motion;
            s.SaveNow();
            var loaded = GameSession.Load(path);
            Assert.True(loaded.AssistantRunsGames);
            Assert.Equal(Hardwood.Core.Model.OffensiveSystem.Motion, loaded.HumanTeam.Tactic.System);
            // A hand-run tactic loads as it was saved too.
            s.HumanTeam.Tactic.Auto = false;
            s.HumanTeam.Tactic.System = Hardwood.Core.Model.OffensiveSystem.Isolation;
            s.SaveNow();
            loaded = GameSession.Load(path);
            Assert.False(loaded.HumanTeam.Tactic.Auto);
            Assert.Equal(Hardwood.Core.Model.OffensiveSystem.Isolation, loaded.HumanTeam.Tactic.System);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void Talk_cooldown_reads_in_plain_words()
    {
        var p = new Hardwood.Core.Model.Player { FirstName = "A", LastName = "B", LastTalk = new DateOnly(2026, 11, 1) };
        Assert.Equal("You spoke to him today; give it a week.", Hardwood.Core.People.Talks.Unavailable(p, new DateOnly(2026, 11, 1)));
        Assert.Equal("You spoke to him yesterday; give it a week.", Hardwood.Core.People.Talks.Unavailable(p, new DateOnly(2026, 11, 2)));
        Assert.Equal("You spoke to him 3 days ago; give it a week.", Hardwood.Core.People.Talks.Unavailable(p, new DateOnly(2026, 11, 4)));
        Assert.Null(Hardwood.Core.People.Talks.Unavailable(p, new DateOnly(2026, 11, 8)));
    }

    [Fact]
    public void No_young_player_minutes_tip_before_the_games_start()
    {
        var s = NewCareer(out var path);
        try
        {
            // In preseason nobody has minutes yet: "could become a star but plays 0 minutes" was wrong for every starter.
            var notes = Hardwood.Core.Guide.Assistant.Strategy(s, Hardwood.Core.Guide.GuideStage.Strategy);
            Assert.DoesNotContain(notes, n => n.Contains("but plays 0 minutes"));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void Sweep_leaves_roster_cuts_alone()
    {
        // Bug-hunt Nov 16: the sweep pressed Waive on Wembanyama on the nba-contender career's first day.
        Assert.True(BugFinder.IsCut("Waive"));
        Assert.True(BugFinder.IsCut("Release"));
        Assert.True(BugFinder.IsCut("Release selected"));
        Assert.False(BugFinder.IsCut("Make offer"));
        Assert.False(BugFinder.IsCut("Draft selected"));
    }
}
