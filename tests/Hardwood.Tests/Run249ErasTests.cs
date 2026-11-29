using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 249, W6 of `claude/world-stories-plan.md`: eras and dynasties. Eras from the real NBA's and NCAA's champions plus this
/// career's seasons, all-decade teams from the season honours, the best teams of this career, and draft classes looked back on.
/// Everything is built from history on demand: nothing saved, no random numbers.
/// </summary>
public class Run249ErasTests
{
    private readonly ITestOutputHelper _out;
    public Run249ErasTests(ITestOutputHelper output) => _out = output;

    private static GameSession Pro() => GameSession.NewGame(2026, 1, null);

    private static SeasonSummary Season(GameSession s, int season, int champ, int runner, SeasonAwards? awards = null, int? finalsMvp = null) => new()
    {
        Season = season, ChampionTeamId = champ, RunnerUpTeamId = runner,
        Records = s.League.Teams.Select((t, i) => (t.Id, t.Id == champ ? 64 : t.Id == runner ? 58 : 40 - i % 20, t.Id == champ ? 18 : t.Id == runner ? 24 : 42 + i % 20)).ToList(),
        Awards = awards, FinalsMvpPlayerId = finalsMvp,
    };

    [Fact]
    public void The_real_NBA_has_its_eras_before_a_game_is_played()
    {
        var s = Pro();
        var eras = Eras.Pro(s);
        foreach (var e in eras) _out.WriteLine($"{e.Kind}: {e.Name} | {string.Join(" | ", e.Lines)}");
        var bulls = Assert.Single(eras, e => e.Key == "CHI");
        Assert.Equal("The Chicago Bulls years, 1991–98", bulls.Name);
        Assert.Equal(6, bulls.Titles);
        Assert.Equal("Dynasty", bulls.Kind);
        Assert.Contains(bulls.Lines, l => l.Contains("Michael Jordan ×6"));
        var celtics = Assert.Single(eras, e => e.Key == "BOS" && e.First == 1957);
        Assert.Equal((1969, 11), (celtics.Last, celtics.Titles));
        Assert.DoesNotContain(celtics.Lines, l => l.Contains("Jerry West")); // the 1969 Finals MVP was a Laker
        Assert.Contains(eras, e => e.Key == "BOS" && e.Span == "1981–86");
        Assert.Contains(eras, e => e.Key == "SAS" && e.Span == "1999–2007");
        Assert.Contains(eras, e => e.Key == "GSW" && e.First == 2015 && e.Last == 2022);
        Assert.Contains(eras, e => e.Key == "LAL" && e.First == 1980 && e.Last == 1988);
        Assert.All(eras, e => Assert.False(e.FromSave));
        Assert.All(eras, e => Assert.False(e.Ongoing));
        Assert.All(eras, e => Assert.True(e.Titles >= 3));
        // Each era's club is in this world (its crest), and newest first.
        Assert.All(eras, e => Assert.NotNull(e.TeamId));
        Assert.Equal(eras.OrderByDescending(e => e.Last).Select(e => e.Last), eras.Select(e => e.Last));
    }

    [Fact]
    public void This_careers_titles_carry_a_real_run_into_a_named_era_told_once_in_the_almanac()
    {
        var s = Pro();
        var nyk = s.League.Teams.First(t => t.Abbreviation == "NYK");
        var bos = s.League.Teams.First(t => t.Abbreviation == "BOS");
        var mvp = nyk.Roster.OrderByDescending(p => p.CurrentAbility).First();
        s.League.History.Add(Season(s, 2026, nyk.Id, bos.Id, finalsMvp: mvp.Id));
        Assert.DoesNotContain(Eras.Pro(s), e => e.Key == "NYK"); // the real 2026 title and one more: two
        s.League.History.Add(Season(s, 2027, nyk.Id, bos.Id, finalsMvp: mvp.Id));
        var era = Assert.Single(Eras.Pro(s), e => e.Key == "NYK");
        Assert.Equal("The New York Knicks years, 2026–28", era.Name);
        Assert.True(era.FromSave);
        Assert.True(era.Ongoing);
        Assert.Contains(era.Lines, l => l.Contains("Still going: they are the reigning champions."));
        // The real 2026 Finals MVP (Jalen Brunson) and this career's two (here New York's best player, Brunson again).
        Assert.Contains(era.Lines, l => l == $"Finals MVPs: {mvp.Name} ×3." || (l.Contains($"{mvp.Name} ×2") && l.Contains("Jalen Brunson")));

        // Named by the 2027-28 season, not by the one before; the almanac tells it once, in that edition.
        Assert.Single(Eras.NamedBy(s, 2027, college: false));
        Assert.Empty(Eras.NamedBy(s, 2026, college: false));
        var edition = Almanac.Pro(s, s.League.History.Last());
        var section = edition.Section(Eras.AlmanacSection);
        Assert.NotNull(section);
        Assert.StartsWith("History names an era: The New York Knicks years, 2026–28.", section!.Lines[0]);
        Assert.Null(Almanac.Pro(s, s.League.History.First()).Section(Eras.AlmanacSection));
        Assert.Contains(Eras.AlmanacSection, Almanac.MessageBody(edition));

        // A break of more than four seasons starts a new run, and a title for someone else doesn't end one.
        foreach (int y in new[] { 2028, 2029, 2030, 2031 }) s.League.History.Add(Season(s, y, bos.Id, nyk.Id));
        var after = Assert.Single(Eras.Pro(s), e => e.Key == "NYK");
        Assert.False(after.Ongoing);
        Assert.DoesNotContain(after.Lines, l => l.StartsWith("Still going"));
        Assert.DoesNotContain(after.Lines, l => l.StartsWith("Also beaten")); // the Finals lost after the run are not its
        Assert.Contains(Eras.Pro(s), e => e.Key == "BOS" && e.First == 2029 && e.Titles == 4 && e.Ongoing);
    }

    [Fact]
    public void The_best_teams_of_this_career_count_a_title()
    {
        var s = Pro();
        var nyk = s.League.Teams.First(t => t.Abbreviation == "NYK");
        var bos = s.League.Teams.First(t => t.Abbreviation == "BOS");
        s.League.History.Add(Season(s, 2026, nyk.Id, bos.Id));
        var best = Eras.BestPro(s, 3);
        Assert.Equal(nyk.Id, best[0].TeamId);
        Assert.Equal("2026-27 New York Knicks: 64-18, champions", best[0].Line);
        Assert.Equal("beaten in the Finals", best[1].Finish);
    }

    [Fact]
    public void A_finished_decade_gets_two_all_decade_teams_by_position()
    {
        var s = Pro();
        var stars = s.League.AllActivePlayers.OrderByDescending(p => p.CurrentAbility).Take(30).ToList();
        var champ = s.League.Teams[0]; var runner = s.League.Teams[1];
        for (int y = 2026; y <= 2028; y++)
        {
            var a = new SeasonAwards
            {
                Season = y,
                MvpVoting = new() { new VoteLine(stars[0].Id, stars[0].Name, "DEN", 1000, 100, "") },
                AllLeague = new() { stars.Take(5).Select(p => p.Id).ToList(), stars.Skip(5).Take(5).Select(p => p.Id).ToList(), stars.Skip(10).Take(5).Select(p => p.Id).ToList() },
                AllStarsEast = stars.Take(12).Select(p => p.Id).ToList(), AllStarsWest = stars.Skip(12).Take(12).Select(p => p.Id).ToList(),
            };
            s.League.History.Add(Season(s, y, champ.Id, runner.Id, a, stars[1].Id));
        }
        Assert.Empty(Eras.ProDecades(s)); // the 2020s end with 2029-30
        s.League.History.Add(Season(s, 2029, champ.Id, runner.Id));
        var dec = Assert.Single(Eras.ProDecades(s));
        Assert.Equal("The 2020s", dec.Title);
        Assert.True(dec.Partial);
        Assert.Equal("From 2026-27, when this career began, to 2029-30.", dec.Note);
        Assert.Equal(5, dec.First.Count);
        Assert.Equal(5, dec.Second.Count);
        Assert.Contains(dec.First, p => p.PlayerId == stars[0].Id && p.Line.StartsWith("3 MVPs · 3 All-League teams (all first)") && p.Club == "DEN");
        // The club is the one on that decade's ballots, or none: never where he plays today (review).
        Assert.All(dec.First.Concat(dec.Second).Where(p => p.PlayerId != stars[0].Id), p => Assert.Equal("", p.Club));
        Assert.Empty(dec.First.Select(p => p.PlayerId).Intersect(dec.Second.Select(p => p.PlayerId)));
        foreach (var p in dec.First.Concat(dec.Second)) _out.WriteLine($"{p.Slot} {p.Name} ({p.Club}) {p.Line}");
        // Two guards, two forwards and a centre where the honours have them.
        var slots = dec.First.Select(p => p.Slot).ToList();
        Assert.Equal(new[] { "G", "G", "F", "F", "C" }, slots);
    }

    [Fact]
    public void A_decade_seen_for_one_season_gets_no_team()
    {
        var s = Pro();
        var stars = s.League.AllActivePlayers.OrderByDescending(p => p.CurrentAbility).Take(15).ToList();
        var a = new SeasonAwards { Season = 2029, AllLeague = new() { stars.Take(5).Select(p => p.Id).ToList(), stars.Skip(5).Take(5).Select(p => p.Id).ToList(), stars.Skip(10).Take(5).Select(p => p.Id).ToList() } };
        s.League.History.Add(Season(s, 2029, s.League.Teams[0].Id, s.League.Teams[1].Id, a));
        Assert.Empty(Eras.ProDecades(s));
    }

    [Fact]
    public void A_draft_class_is_looked_back_on_five_years_on()
    {
        var s = Pro();
        var pool = s.League.AllActivePlayers.OrderBy(p => p.Id).Take(30).ToList();
        foreach (var p in pool) s.League.Careers.Remove(p.Id); // real players carry real careers; a drafted rookie has none
        for (int i = 0; i < pool.Count; i++) pool[i].Draft = new DraftRecord(2027, i < 30 ? 1 : 2, i + 1);
        // No. 1 a miss, No. 3 the best (two MVPs), No. 22 the steal (All-Star games).
        void Career(Player p, int seasons, int games, int points, int mvps = 0, int stars = 0, int allLeague = 0) =>
            s.League.Careers[p.Id] = new CareerTotals { PlayerId = p.Id, Seasons = seasons, Games = games, Points = points, Mvps = mvps, AllStars = stars, AllLeague = allLeague };
        Career(pool[0], 5, 150, 750);
        Career(pool[1], 5, 360, 4000);
        Career(pool[2], 5, 380, 9500, mvps: 2, stars: 4, allLeague: 4);
        Career(pool[21], 5, 370, 6000, stars: 2);
        for (int y = 2026; y <= 2031; y++) s.League.History.Add(Season(s, y, s.League.Teams[0].Id, s.League.Teams[1].Id));
        var d = Eras.DraftClass(s, 2027, 5)!;
        foreach (var l in d.Lines) _out.WriteLine(l);
        Assert.Equal("The 2027 draft, five years on", d.Title);
        Assert.StartsWith("30 picks: 2 MVPs, 1 All-League player and 2 All-Stars.", d.Lines[0]);
        Assert.Contains(d.Lines, l => l.StartsWith($"No. 1, {pool[0].Name}, the miss of the class"));
        Assert.Contains(d.Lines, l => l == $"The best of the class: {pool[2].Name} (No. 3), 2 MVPs, 4 All-League teams, 4 All-Star games.");
        Assert.Contains(d.Lines, l => l.StartsWith($"The steal: {pool[21].Name} at No. 22"));
        Assert.Contains(d.Lines, l => l.StartsWith($"Re-drafted today: 1. {pool[2].Name} (was No. 3) · 2. {pool[21].Name} (was No. 22)"));
        Assert.Single(Eras.DraftClasses(s));

        // The summer five years on, the almanac carries it (and only the newest edition does).
        var edition = Almanac.Pro(s, s.League.History.Last());
        Assert.Contains(edition.Section(Eras.AlmanacSection)!.Lines, l => l.StartsWith("The 2027 draft, five years on: 30 picks"));
        Assert.Null(Almanac.Pro(s, s.League.History[^2]).Section(Eras.AlmanacSection));
    }

    [Fact]
    public void Real_college_history_has_its_eras()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        var duke0 = world.College!.Programs.First(t => t.City == "Duke");
        var s = GameSession.NewGame(2026, duke0.Id, savePath: null);
        var eras = Eras.CollegeEras(s);
        foreach (var e in eras) _out.WriteLine($"{e.Kind}: {e.Name} | {string.Join(" | ", e.Lines)}");
        var duke = Assert.Single(eras, e => e.Key == "Duke" && e.First == 1986);
        Assert.Equal(1994, duke.Last);
        Assert.Equal(new[] { 1991, 1992 }, duke.TitleYears);
        Assert.StartsWith("The Duke Blue Devils years, 1986–94", duke.Name);
        Assert.Contains(eras, e => e.Key == "Kentucky" && e.First == 2011 && e.Last == 2015);
        Assert.All(eras, e => Assert.True(Eras.CollegeBar(e.FinalYears.Count, e.Titles)));
        Assert.All(eras, e => Assert.NotNull(e.TeamId));
    }

    [Fact]
    public void Nothing_here_writes_to_the_session()
    {
        var s = Pro();
        var inbox = s.Inbox.Count;
        string before = string.Join(",", s.League.AllActivePlayers.Take(50).Select(p => $"{p.Id}:{p.Morale}:{p.CurrentAbility}"));
        _ = Eras.Pro(s); _ = Eras.ProDecades(s); _ = Eras.BestPro(s); _ = Eras.DraftClasses(s); _ = Eras.CollegeEras(s);
        Assert.Equal(inbox, s.Inbox.Count);
        Assert.Equal(before, string.Join(",", s.League.AllActivePlayers.Take(50).Select(p => $"{p.Id}:{p.Morale}:{p.CurrentAbility}")));
    }
}

/// <summary>W6 on screen: History's Eras tab shows the real eras, an era this career made, an all-decade team, the best teams
/// and a draft class revisited, with no line cut.</summary>
[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class Run249ErasUiTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_eras_tab_shows_eras_decades_and_drafts()
    {
        var oldSettings = Hardwood.Desktop.AppSettings.Current; var oldPath = Hardwood.Desktop.AppSettings.FilePath;
        Hardwood.Desktop.AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        Hardwood.Desktop.AppSettings.Use(new Hardwood.Desktop.AppSettings { AutoPortraits = false });
        Hardwood.Desktop.Views.MainWindow? window = null;
        try
        {
            var s = GameSession.NewGame(2026, 1, null);
            var nyk = s.League.Teams.First(t => t.Abbreviation == "NYK");
            var bos = s.League.Teams.First(t => t.Abbreviation == "BOS");
            var stars = s.League.AllActivePlayers.OrderByDescending(p => p.CurrentAbility).Take(24).ToList();
            var rookies = s.League.AllActivePlayers.OrderBy(p => p.CurrentAbility).Take(20).ToList();
            for (int i = 0; i < rookies.Count; i++) { rookies[i].Draft = new DraftRecord(2026, 1, i + 1); s.League.Careers.Remove(rookies[i].Id); }
            s.League.Careers[rookies[7].Id] = new CareerTotals { PlayerId = rookies[7].Id, Seasons = 4, Games = 300, Points = 6000, AllStars = 2, AllLeague = 1 };
            for (int y = 2026; y <= 2029; y++)
            {
                var a = new SeasonAwards
                {
                    Season = y,
                    MvpVoting = new() { new VoteLine(stars[0].Id, stars[0].Name, "NYK", 1000, 100, "") },
                    AllLeague = new() { stars.Take(5).Select(p => p.Id).ToList(), stars.Skip(5).Take(5).Select(p => p.Id).ToList(), stars.Skip(10).Take(5).Select(p => p.Id).ToList() },
                    AllStarsEast = stars.Take(12).Select(p => p.Id).ToList(), AllStarsWest = stars.Skip(12).Take(12).Select(p => p.Id).ToList(),
                };
                var champ = y <= 2027 ? nyk : bos; var runner = y <= 2027 ? bos : nyk;
                s.League.History.Add(new SeasonSummary
                {
                    Season = y, ChampionTeamId = champ.Id, RunnerUpTeamId = runner.Id, Awards = a, FinalsMvpPlayerId = stars[1].Id,
                    Records = s.League.Teams.Select((t, i) => (t.Id, t == champ ? 62 : 41 - i % 15, t == champ ? 20 : 41 + i % 15)).ToList(),
                });
            }
            var vm = new Hardwood.Desktop.ViewModels.MainViewModel();
            window = new Hardwood.Desktop.Views.MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            vm.Navigate("History"); Settle();
            var hist = (Hardwood.Desktop.ViewModels.HistoryViewModel)vm.CurrentPage!;
            hist.Tab = 6; Settle();
            Assert.Equal(6, hist.Tab);
            Assert.Contains(hist.EraCards, c => c.Name == "The New York Knicks years" && c.Span == "2026–28" && c.Header == "ERA · 3 TITLES · STILL GOING" && c.HasCrest);
            Assert.Contains(hist.EraCards, c => c.Name == "The Chicago Bulls years" && c.Span == "1991–98" && c.Header == "DYNASTY · 6 TITLES");
            var dec = Assert.Single(hist.DecadeCards);
            Assert.Equal(5, dec.First.Count);
            Assert.StartsWith("The 2030s team is picked when the 2039-40 season ends.", hist.DecadesNote[(hist.DecadesNote.IndexOf("The 2030s", StringComparison.Ordinal))..]);
            Assert.Equal(4, hist.BestTeams.Count(l => l.Contains("champions")));
            var draft = Assert.Single(hist.DraftClasses);
            Assert.Equal("The 2026 draft, 4 seasons on", draft.Title);
            // Every text block on the tab wraps rather than cuts.
            var page = w.GetVisualDescendants().OfType<Avalonia.Controls.ScrollViewer>().First(v => v.Name == "ErasPage");
            var cut = page.GetVisualDescendants().OfType<Avalonia.Controls.TextBlock>()
                .Where(t => t.IsEffectivelyVisible && t.TextWrapping == Avalonia.Media.TextWrapping.NoWrap && t.Bounds.Width > 0 && t.DesiredSize.Width > t.Bounds.Width + 1)
                .Select(t => t.Text).ToList();
            Assert.Empty(cut);
            var dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                using var frame = w.CaptureRenderedFrame();
                frame?.Save(Path.Combine(dir, "run249-eras.png"));
            }
        }
        finally
        {
            window?.Close();
            Hardwood.Desktop.AppSettings.FilePath = oldPath; Hardwood.Desktop.AppSettings.Use(oldSettings);
        }
    }
}
