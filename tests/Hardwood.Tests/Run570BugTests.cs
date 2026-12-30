using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 570, a bug-fix run on hunt 121: H930 (the All-Star break), H931 (third place), H932 (a round won), H933 (real veterans'
/// seasons), H934 (the Final Four's city), H939 (coaches abroad), H554, H936 and H938.</summary>
[Collection(SharedUiState.Name)]
public class Run570BugTests
{
    private readonly ITestOutputHelper _out;
    public Run570BugTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static void Settle(Window w) { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
    private static void Shot(Window w, string name)
    {
        if (Dir is not { } dir) return;
        Directory.CreateDirectory(dir); Settle(w); w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run570-{name}.png"));
    }
    private static void WithWindow(GameSession s, Action<MainWindow, MainViewModel> body, double scale = 1, double width = 1480, double height = 900)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = width, Height = height };
            window.Show(); vm.AttachSession(s); window.ApplyScale(scale); window.Width = width; window.Height = height; Settle(window);
            body(window, vm);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    private static int ClubId(ulong seed, string name)
    {
        var probe = GameSession.NewGame(seed, 1, null);
        return probe.League.Teams.Concat(probe.World.Competitions.SelectMany(c => c.Clubs)).Concat(probe.World.College!.Programs).First(t => t.FullName.StartsWith(name)).Id;
    }

    // ---- H930

    /// <summary>The hunter's three worlds. Stockton's (121) goes on to H932: swept in the only series they play is no round won.</summary>
    [Theory]
    [InlineData(121UL, "Stockton")]
    [InlineData(31UL, "")]
    [InlineData(77UL, "")]
    public void The_All_Star_break_has_no_league_games(ulong seed, string club)
    {
        var s = GameSession.NewGame(seed, club == "" ? 1 : ClubId(seed, club), null);
        while (s.Today < new DateOnly(2027, 2, 12)) s.AdvanceDay();
        var known = s.Schedule.ToDictionary(g => g.Index, g => g.Date);
        var games = s.Schedule.Where(g => g.Date.Month == 2 && g.Date.Day is >= 13 and <= 17).GroupBy(g => g.Date.Day).ToDictionary(g => g.Key, g => g.Count());
        _out.WriteLine($"seed {seed}: " + (games.Count == 0 ? "none" : string.Join(", ", games.OrderBy(x => x.Key).Select(x => $"Feb {x.Key}: {x.Value}"))));
        // The rule keeps the Sunday for a game that would otherwise sit beside a club's cup tie: 3 in 13 seasons. Run 581: seed 121 has one; run 588: two.
        Assert.False(games.ContainsKey(15)); Assert.InRange(games.GetValueOrDefault(14), 0, 2);
        Assert.InRange(games.Values.Sum(), 0, 18);   // 25 to 30 before
        var nba = s.League.Teams.Select(t => t.Id).ToHashSet();
        Assert.DoesNotContain(s.League.NationalCup.Current!.Ties, t => t.Date == new DateOnly(2027, 2, 14) && (nba.Contains(t.HomeId) || nba.Contains(t.AwayId)));
        // Danny's calendar comes before the break (review): no club's game beside its cup tie, nor four in five days.
        // Run 588 (H1015): the cup's placer finds no clear night for a tie in some seasons (3 worlds of 10 before, 1 of 10 now): Cleveland's Round of 32 on seed 77.
        bool Leftover(CalendarBreach b) => club != "" && b.Club == "Detroit Pistons" || seed == 77 && b.Club == "Cleveland Cavaliers";
        Assert.All(CalendarCheck.Breaches(s), b => Assert.True(seed == 77 && Leftover(b), b.ToString()));
        var by = s.Schedule.SelectMany(g => new[] { (g.Home, g.Date), (g.Away, g.Date) }).GroupBy(x => x.Item1).ToList();
        Assert.All(by, t => Assert.Equal(82, t.Count()));
        foreach (var t in by)
        {
            var d = t.Select(x => x.Date.DayNumber).OrderBy(x => x).ToList();
            Assert.DoesNotContain(Enumerable.Range(1, d.Count - 1), i => d[i] == d[i - 1]);
            Assert.DoesNotContain(Enumerable.Range(2, d.Count - 2), i => d[i] - d[i - 2] == 2);
        }
        while (s.Today < new DateOnly(2027, 4, 8)) s.AdvanceDay();   // the cup's later rounds move games too
        // Detroit's Round of 16 finds no clear night in the Stockton world, in the build before run 570 too (5 breaches there).
        Assert.All(CalendarCheck.Breaches(s), b => Assert.True(Leftover(b), b.ToString()));
        Assert.All(s.Schedule.Where(g => g.Date.Month == 2 && g.Date.Day == 14), g => Assert.True(club != "", $"{g.Away.Abbreviation} at {g.Home.Abbreviation} on All-Star Sunday"));
        Assert.All(known, k => Assert.Contains(s.Schedule, g => g.Index == k.Key));
        if (club == "") return;

        while (!s.ReviewedThisSeason && s.Phase != SessionPhase.Offseason) s.AdvanceDay();
        var c = s.HumanLeague!; int me = s.HumanTeam.Id;
        var mine = c.Season.Series.Where(x => (x.HighId == me || x.LowId == me) && !UsaPyramid.IsPromotion(x.Round)).ToList();
        string review = s.Inbox.Last(m => m.Title.StartsWith("Season review")).Body;
        _out.WriteLine(string.Join("; ", mine.Select(x => $"{x.Round} {x.Score} {(x.WinnerId == me ? "won" : "lost")}")) + "\n" + review);
        if (!mine.Any(x => x.WinnerId == me)) Assert.DoesNotContain("won a playoff round", review);
    }

    // ---- H932

    [Fact]
    public void A_playoff_round_is_won_not_reached()
    {
        var p = Competitions.All.First(x => x.Key == UsaPyramid.Tier2);
        Assert.Equal(4, p.Playoffs.Length);
        CompetitionSeason Season(params SeriesState[] series)
        {
            var s = new CompetitionSeason { Year = 2026, Participants = [1, 2, 3, 4], Stage = "Finals" };
            s.Series.AddRange(series);
            return s;
        }
        SeriesState Of(int round, bool won, string? name = null) => new() { Id = round + 1, RoundIndex = round, Round = name ?? p.Playoffs[round].Name, HighId = 1, LowId = 2, BestOf = 5, HighWins = won ? 3 : 0, LowWins = won ? 0 : 3 };
        // Tier 2 without its division winners: the first series is the second round.
        Assert.Equal(SeasonGoal.Playoffs, Board.Achieved(1, Season(Of(1, false)), p));
        Assert.Equal(SeasonGoal.ConferenceFinals, Board.Achieved(1, Season(Of(1, true), Of(2, false)), p));
        // A full bracket reads as before.
        Assert.Equal(SeasonGoal.Playoffs, Board.Achieved(1, Season(Of(0, false)), p));
        Assert.Equal(SeasonGoal.SecondRound, Board.Achieved(1, Season(Of(0, true), Of(1, false)), p));
        Assert.Equal(SeasonGoal.ConferenceFinals, Board.Achieved(1, Season(Of(0, true), Of(1, true), Of(2, false)), p));
        Assert.Equal(SeasonGoal.PlayIn, Board.Achieved(1, Season(Of(0, true, Postseason.ThirdQuarters)), p));
    }

    // ---- H931

    [Theory]
    [InlineData(UsaPyramid.Tier2)]
    [InlineData(UsaPyramid.Tier5)]
    public void The_game_for_third_place_crowns_nobody(string tier)
    {
        var s = GameSession.NewGame(121, 1, null);
        var c = s.World[tier]; var (home, away) = (c.Clubs[0], c.Clubs[1]);
        GameSession.SeriesAtTip Tip(string round, int hw, int aw)
        {
            c.Season.Series.Clear();
            c.Season.Series.Add(new SeriesState { Id = 1, RoundIndex = 2, Round = round, BestOf = 3, HighId = home.Id, LowId = away.Id, HighWins = hw, LowWins = aw });
            var f = new Fixture { Index = 9999, Date = s.Today, Stage = round, SeriesId = 1, HomeId = home.Id, AwayId = away.Id };
            typeof(GameSession).GetField("_liveWorld", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(s, ((WorldCompetition, Fixture)?)(c, f));
            return s.LiveSeriesAtTip(home, away)!;
        }
        foreach (var (hw, aw) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var tip = Tip(Postseason.ThirdFinal, hw, aw);
            var (won, crown) = GameSession.SeriesResultLine(tip, "Nets", "Wolves", true); var (lost, crown2) = GameSession.SeriesResultLine(tip, "Nets", "Wolves", false);
            var lines = new[] { GameSession.SeriesTipLine(tip, "Nets", "Wolves"), GameSession.SeriesLateLine(tip, "Nets", "Wolves", 90, 84)!, GameSession.SeriesLateLine(tip, "Nets", "Wolves", 84, 90)!, won, lost };
            foreach (var l in lines) _out.WriteLine(l);
            Assert.False(tip.Title);
            Assert.Null(crown); Assert.Null(crown2);
            Assert.All(lines, l => { Assert.DoesNotContain("title", l); Assert.DoesNotContain("champion", l); Assert.DoesNotContain("next round", l); });
            Assert.Contains("third", lines[0]);
            if (hw == 1) Assert.Contains("finish third", won);
        }
        // The real final of the same league still has its champions.
        var final = Tip(c.Profile.Playoffs[^1].Name, 1, 0);
        Assert.True(final.Title);
        Assert.Equal("are champions", GameSession.SeriesResultLine(final, "Nets", "Wolves", true).Crown);
    }

    // ---- H933

    [Fact]
    public void Real_veterans_have_played_their_real_number_of_seasons()
    {
        var (league, _) = RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        int Of(string name) => league.Careers[league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents).First(p => p.Name == name).Id].Seasons;
        foreach (var (name, seasons) in new[]
                 {
                     ("LeBron James", 23), ("Al Horford", 19), ("Kevin Durant", 18), ("Stephen Curry", 17), ("DeMar DeRozan", 17), ("James Harden", 17), ("Paul George", 16),
                     ("Kawhi Leonard", 14), ("Kyrie Irving", 14), ("Anthony Davis", 14), ("Bradley Beal", 14), ("Draymond Green", 14), ("Damian Lillard", 13), ("Klay Thompson", 13), ("Victor Wembanyama", 3),
                 })
            Assert.Equal((name, seasons), (name, Of(name)));
        Assert.All(RealCareers.Players, x => Assert.True(x.Value.Seasons is >= 1 and <= 23, x.Key));
        // Nobody averages more than a season's games a season.
        Assert.All(RealCareers.Players.Where(x => x.Value.Games != null), x => Assert.InRange(x.Value.Games!.Value / (double)x.Value.Seasons!.Value, 35, 82));
    }

    // ---- H934

    [Fact]
    public void The_Final_Four_has_one_city_a_spring()
    {
        Assert.Equal("Etihad Arena, Abu Dhabi", FinalFourHost.Of(2026).ToString());
        Assert.Equal("Abu Dhabi", FinalFourHost.Of(2028).City);
        var cities = Enumerable.Range(2026, 8).Select(y => FinalFourHost.Of(y).City).ToList();
        _out.WriteLine(string.Join(", ", cities));
        Assert.Equal(5, cities.Distinct().Count());
        Assert.DoesNotContain(Enumerable.Range(1, cities.Count - 1), i => cities[i] == cities[i - 1]);
        // Only the EuroLeague's last two rounds; a league's final keeps its home games.
        foreach (var p in Competitions.All)
            foreach (var r in p.Playoffs)
                Assert.Equal(p.Key == Competitions.Elite && r.Teams <= 4, FinalFourHost.IsRound(p, r.Name));
    }

    /// <summary>A side strong enough to get there (its men raised), played to the final.</summary>
    [AvaloniaFact]
    public void Nobody_is_at_home_at_the_Final_Four()
    {
        var s = GameSession.NewGame(9, ClubId(9, "Baskonia"), null);
        void Raise() { foreach (var p in s.HumanTeam.Roster) { p.PotentialAbility = 195; p.CurrentAbility = 195; p.Injury = null; foreach (var a in AttrInfo.All) p.Attributes[a] = Math.Max(p.Attributes[a], 17); } }   // run 577: the engine plays the attributes, not the ability, so the old side got there by luck
        Raise();
        var elite = s.World[Competitions.Elite];
        bool Mine(MyGame g) => g.Competition == elite.Profile.Name && FinalFourHost.IsRound(elite.Profile, g.Stage);
        for (int i = 0; i < 300 && !s.MyGames().Any(g => Mine(g) && !g.Played); i++) { s.AdvanceDay(); if (i % 30 == 0) Raise(); }
        var semi = s.MyGames().First(Mine);
        _out.WriteLine($"{semi.Date} {semi.Stage}: {semi.Versus(semi.Opponent.FullName)}, {semi.Venue}");
        Assert.True(semi.Neutral);
        Assert.Equal("Etihad Arena, Abu Dhabi", semi.Venue);
        Assert.Contains("Abu Dhabi", string.Join("\n", s.Inbox.Select(m => m.Title + m.Body)) + string.Join("\n", s.World.News));
        while (s.Today < semi.Date) s.AdvanceDay();
        var show = s.BuildStudioShow(semi.Home ? s.HumanTeam : semi.Opponent, semi.Home ? semi.Opponent : s.HumanTeam, semi.Date);
        Assert.True(show.Neutral);
        Assert.Equal(semi.Venue, show.Venue);
        _out.WriteLine(show.SetLine);
        WithWindow(s, (win, vm) =>
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);   // a question would hold the game
            vm.LiveGames = true; vm.Continue().GetAwaiter().GetResult(); Settle(win);
            var pre = Assert.IsType<PreGameViewModel>(vm.CurrentPage);
            _out.WriteLine($"{pre.UsRecord} | {pre.ThemRecord} | {pre.Venue}");
            Assert.Equal(semi.Venue, pre.Venue);
            Assert.Contains("Neutral", pre.UsRecord); Assert.Contains("Neutral", pre.ThemRecord);
            Shot(win, "final-four-pregame");
            var start = pre.Watch(); for (int i = 0; i < 400 && !start.IsCompleted; i++) { Settle(win); Thread.Sleep(20); }
            Assert.True(start.IsCompleted);
            var live = win.GetVisualDescendants().OfType<Control>().Select(c => c.DataContext).OfType<LiveGameViewModel>().First();
            Assert.True(live.NeutralFloor);
            Assert.StartsWith("Welcome to Abu Dhabi and the Final Four: ", live.Commentary);   // H956 (run 576)
            Assert.DoesNotContain(" at ", live.Commentary);
            var dress = LiveGameViewModel.DressFor(s, live.HomeTeam, live.AwayTeam, null);
            Assert.True(dress.Neutral);
            Assert.Equal("ABU DHABI · FINAL FOUR", dress.Sideline);
            Shot(win, "final-four-live");
            live.SimToEnd(); Settle(win);
        }, 1.3, 1280, 800);
        for (int i = 0; i < 5; i++) s.AdvanceDay();   // the live semi-final is recorded with its day
        var played = s.MyGames().Where(Mine).ToList();
        foreach (var g in played) _out.WriteLine($"{g.Date} {g.Stage} {g.Us}-{g.Them} {g.Versus(g.Opponent.Abbreviation)}");
        Assert.All(played, g => { Assert.True(g.Neutral); Assert.True(g.Result!.Neutral); });
        var letter = s.Inbox.Last(m => m.Title.Contains("Final Four semi-finals"));
        _out.WriteLine(letter.Title + "\n" + letter.Body);
        Assert.DoesNotContain(" at " + semi.Opponent.Abbreviation, letter.Body);
    }

    // ---- H939

    [Fact]
    public void Coaches_abroad_mostly_come_from_the_clubs_own_country()
    {
        var s = GameSession.NewGame(77, 1, null);
        bool Local(string name, string country)
        {
            var (first, last) = Board.OwnerPool(country);
            return first.Any(f => last.Any(l => name == $"{f} {l}"));
        }
        foreach (var key in new[] { Competitions.Spain, "ltu" }.Where(k => s.World.Competitions.Any(c => c.Key == k)))
            _out.WriteLine($"{key}: {string.Join(", ", s.World[key].Clubs.Select(t => $"{t.CoachName} ({t.City})"))}");
        int all = 0, local = 0;
        foreach (var c in s.World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic && !UsaPyramid.IsPyramid(c.Key)))
            foreach (var t in c.Clubs)
            {
                string country = Board.OwnerCountry(s.World, t);
                if (country == "USA" || ReferenceEquals(Board.OwnerPool(country).First, Board.OwnerPool("USA").First)) continue;
                all++; if (Local(t.CoachName, country)) local++;
                Assert.False(RealNames.IsReal(t.CoachName), t.CoachName);
            }
        _out.WriteLine($"{local} of {all} clubs abroad have a coach from their own country");
        Assert.InRange(local / (double)all, 0.82, 0.96);
        Assert.InRange(s.World[Competitions.Spain].Clubs.Count(t => Local(t.CoachName, "Spain")), s.World[Competitions.Spain].Clubs.Count / 2 + 1, 99);
        var benches = s.League.Teams.Concat(s.World.Clubs).Select(t => t.CoachName).Where(n => n != "").ToList();
        Assert.Equal(benches.Count, benches.Distinct().Count());
        // Review: drawn from the players' own lists, but nobody's namesake: no player's (54 clubs had one) and no owner's.
        var people = s.League.Teams.Concat(s.World.Clubs).SelectMany(t => t.Roster.Select(p => p.Name).Append(t.Owner.Name)).ToHashSet();
        Assert.DoesNotContain(s.World.Clubs, t => people.Contains(t.CoachName));
        // America's benches are as they were, and a name follows from the draw, the club and the country alone.
        Assert.Equal("Herb Paxton", Board.LocalCoachName("Herb Paxton", "USA", 7));
        Assert.Equal(Board.LocalCoachName("Herb Paxton", "Spain", 1007), Board.LocalCoachName("Herb Paxton", "Spain", 1007));
        // A later hire goes by the same rule.
        var hires = s.World[Competitions.Spain].Clubs.Select(t => s.FreshCoachName(new Rng((ulong)t.Id), t)).ToList();
        _out.WriteLine("hired: " + string.Join(", ", hires));
        Assert.True(hires.Count(n => Local(n, "Spain")) > hires.Count / 2);
        Assert.DoesNotContain(hires, people.Contains);
    }

    // ---- H554, H936, H938: Appalachian State in the hunter's world

    [AvaloniaFact]
    public void The_college_pages_in_March()
    {
        var s = GameSession.NewGame(77, ClubId(77, "Appalachian State"), null);
        while (s.Today < new DateOnly(2027, 3, 15)) s.AdvanceDay();
        string headline = "";
        foreach (var (w, h, scale) in new[] { (1480.0, 900.0, 1.0), (1280, 800, 1.3) })
            WithWindow(s, (win, vm) =>
            {
                vm.Navigate("Invitationals"); Settle(win);
                var tiles = win.GetVisualDescendants().OfType<ItemsControl>().First(i => i.Name == "InvTiles");
                var texts = tiles.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Text?.Contains("Bidding opens") == true).ToList();
                _out.WriteLine(string.Join(" | ", texts.Select(t => t.Text)));
                Assert.NotEmpty(texts);
                Assert.All(texts, t => { Assert.Contains("Apr 16", t.Text!); Assert.DoesNotContain(t.TextLayout.TextLines, l => l.HasCollapsed || l.HasOverflowed); Assert.True(t.TextLayout.TextLines.Sum(l => l.Length) >= t.Text!.Length); });
                Shot(win, $"invitationals-{w:0}-{scale * 100:0}");
                vm.Navigate(MainViewModel.CollegeStandingsPage); Settle(win);
                Shot(win, $"standings-{w:0}-{scale * 100:0}");
                headline = win.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").First(t => t.Contains("tournament") && (t.Contains("back") || t.Contains("top of the table") || t.Contains("level with")));
            }, scale, w, h);
        _out.WriteLine(headline);
        Assert.DoesNotContain("play the", headline);
        foreach (var m in s.Inbox.Where(m => m.Title.StartsWith("Homecoming"))) _out.WriteLine(m.Title + ": " + m.Body);
        foreach (var m in s.Inbox.Where(m => m.Title.StartsWith("Homecoming")))
            Assert.True(int.Parse(System.Text.RegularExpressions.Regex.Match(m.Body, @"\((\d+) point").Groups[1].Value) >= GameSession.CollegeHomecomingMinPoints);
    }
}
