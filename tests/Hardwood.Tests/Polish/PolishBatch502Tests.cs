using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Polish;

/// <summary>
/// Run 502 (bug-fix and polish, critic #39): big nights told as what they are.
/// K85: a national game's substitution lines put each man on his own bench (national players carry their clubs' ids).
/// K86: a National Cup tie's desk, postgame and after-game read talk about the cup, not the league table.
/// K82: a playoff series game's voice names the series at the tip, at the half, five minutes out and at the horn.
/// </summary>
public class PolishBatch502Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch502Tests(ITestOutputHelper output) => _out = output;

    // ------------------------------------------------------------------ K85

    private static (Team home, Team away) Teams()
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[0]; var a = l.Teams[1];
        h.Tactic = new Tactic(); a.Tactic = new Tactic();
        return (h, a);
    }

    private static List<Player> Five(Team t) => t.Roster.OrderByDescending(p => p.Overall).Take(5).OrderBy(p => (int)p.PrimaryPosition).ToList();

    /// <summary>A home sub at a dead ball where every player carries a different club id (as a national side's do).</summary>
    private static (PossessionInput input, Player leaving, Player coming) NationalSub(Team h, Team a)
    {
        var hf = Five(h); var af = Five(a);
        var ev = new List<PlayEvent> { new(1, 500, PlayKind.Shot, true, hf[2], hf[0], ShotZone.CornerThree, true, 3, 0) };
        var start = hf.Concat(af).Select((p, i) => (p, i)).ToDictionary(x => x.p, x => new Spot(47 + (x.i < 5 ? -4 : 4), 10 + (x.i % 5) * 7));
        var coming = h.Roster.Except(hf).First();
        var leaving = hf[1];
        // Each man's club: none matches the home five's first man's (a national twelve from twelve clubs).
        int club = 9000;
        foreach (var p in h.Roster.Concat(a.Roster)) p.TeamId = club++;
        var five = hf.ToList(); five[1] = coming;
        var input = new PossessionInput(7, 2026, ev, 516, 500, five, af, start, 0, 0, true, "USA", "Brazil", DefensiveScheme.Man, DefensiveScheme.Man, PossessionStart.DeadBall, 4, false);
        return (input, leaving, coming);
    }

    [Fact]
    public void K85_a_national_sub_line_puts_the_leaving_man_on_his_own_bench()
    {
        var (h, a) = Teams();
        var (input, leaving, coming) = NationalSub(h, a);
        var c = PossessionChoreographer.Build(input with { HomeDressed = h.Roster.ToHashSet() });
        var line = Assert.Single(c.Lines, l => l.Text.StartsWith("Substitution"));
        _out.WriteLine(line.Text);
        Assert.Contains($"USA: {coming.LastName} in for {leaving.LastName}", line.Text);
        Assert.DoesNotContain("Brazil", line.Text);
        var exit = Assert.Single(c.Leaving);
        Assert.True(exit.Home);

        // Without the roster (an old caller) the club id still decides, as before.
        var old = PossessionChoreographer.Build(input);
        Assert.False(Assert.Single(old.Leaving).Home);
    }

    [Fact]
    public void K85_two_men_check_in()
    {
        var (h, a) = Teams();
        var hf = Five(h); var af = Five(a);
        var ev = new List<PlayEvent> { new(1, 500, PlayKind.Shot, true, hf[2], hf[0], ShotZone.CornerThree, true, 3, 0) };
        // Two newcomers and nobody on the start spots to leave (the tip's lineup has no one coming off).
        var start = hf.Take(3).Concat(af).Select((p, i) => (p, i)).ToDictionary(x => x.p, x => new Spot(47, 10 + i(x.i)));
        static double i(int k) => k * 3;
        var c = PossessionChoreographer.Build(new PossessionInput(7, 2026, ev, 516, 500, hf, af, start, 0, 0, true, "USA", "Brazil",
            DefensiveScheme.Man, DefensiveScheme.Man, PossessionStart.DeadBall, 4, false) { HomeDressed = h.Roster.ToHashSet() });
        var line = Assert.Single(c.Lines, l => l.Text.StartsWith("Substitution"));
        _out.WriteLine(line.Text);
        Assert.Contains(" check in", line.Text);
        Assert.DoesNotContain("checks in", line.Text);
    }

    // ------------------------------------------------------------------ K86

    private static GameSession ToTieMorning(string path)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        int myId = world[UsaPyramid.Tier4].Clubs[5].Id;
        var s = GameSession.NewGame(31, myId, path);
        int guard = 0;
        while (s.MyNationalCupTieToday == null && guard++ < 120) s.AdvanceDay();
        Assert.NotNull(s.MyNationalCupTieToday);
        return s;
    }

    [Fact]
    public void K86_a_national_cup_night_is_told_as_a_cup_night()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run502-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var s = ToTieMorning(Path.Combine(dir, "cup.hwsave"));
            var tie = s.MyNationalCupTieToday!;
            var home = s.FindTeam(tie.HomeId)!; var away = s.FindTeam(tie.AwayId)!;

            // The pre-game desk: the cup's name, its stakes, and no league table.
            var show = s.BuildStudioShow(home, away);
            _out.WriteLine($"{show.ShowName} | {show.SetLine} | {show.Stakes}");
            Assert.Contains(NationalCup.Name, show.ShowName);
            Assert.Contains(NationalCup.Rounds[tie.Round], show.SetLine);
            Assert.NotEqual("", show.Stakes);
            Assert.Empty(show.Impact);
            Assert.Contains(show.ImpactLines, l => l.Text.Contains("Nothing changes in the league table"));
            Assert.DoesNotContain(show.ImpactLines, l => l.Text.Contains("counts twice") || l.Text.Contains("whatever happens tonight"));
            var open = show.Segments.First(x => x.Kicker == "THE OPEN");
            Assert.Contains(open.Lines, l => l.Text.Contains($"Welcome to the {NationalCup.Name}"));

            // Played live: the tip line says it once, the postgame says through or out.
            var (game, played) = s.BeginLiveDay();
            Assert.NotNull(game);
            string tip = s.NationalCupTip(s.HumanTeam)!;
            _out.WriteLine(tip);
            Assert.True(System.Text.RegularExpressions.Regex.Matches(tip, "loser is out").Count <= 1);
            game!.Finish();
            var r = game.Result;
            var post = s.StudioPostgame(r, played);
            var means = post.Beats.FirstOrDefault(b => b.Kicker == "WHAT IT MEANS");
            if (means != null)
            {
                _out.WriteLine($"{means.Title}: {means.Line?.Text}");
                Assert.Equal($"The {NationalCup.Name} now", means.Title);
            }
            bool won = r.Winner.Team == s.HumanTeam;
            var (rows, line) = s.PostgameTable(r);
            Assert.NotNull(line);
            Assert.Contains(won ? "through to the" : "out of the National Cup", line!);
            s.FinishLiveDay(game, played);

            // The after-game read knows an exit.
            var (_, why) = Assistant.LastGame(s);
            _out.WriteLine(string.Join(" | ", why));
            if (!won) Assert.Contains(why, w => w.StartsWith($"Out of the {NationalCup.Name}"));
            Assert.DoesNotContain(why, w => w.Contains("nothing to panic about") && !won);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void K86_the_tip_line_says_one_game_once()
    {
        // The same-tier stakes no longer repeat "one game, the loser is out".
        var src = File.ReadAllText(Path.Combine(RepoRoot(), "src", "Hardwood.Core", "Season", "GameSession.NationalCup.cs"));
        Assert.DoesNotContain("\"Same tier: one game, and the loser is out.\"", src);
    }

    [Fact]
    public void K86_a_knockout_loss_leads_the_read()
    {
        var (h, a) = Teams();
        var r = new GameSimulator().Simulate(h, a, Rules.Nba, 502);
        var us = r.Winner == r.Home ? r.Away : r.Home; var them = r.Winner;
        var why = Assistant.Factors(us, them, false, live: false, ended: "Out of the National Cup by 3, one basket short. One game, no second chance.");
        Assert.StartsWith("Out of the National Cup", why[0]);
        Assert.DoesNotContain(why, w => w.Contains("nothing to panic about"));
    }

    // ------------------------------------------------------------------ K82

    [Fact]
    public void K82_a_deciding_game_says_so_at_the_tip_five_minutes_out_and_at_the_horn()
    {
        var game7 = new GameSession.SeriesAtTip("West First Round", 3, 3, 4, false);
        string tip = GameSession.SeriesTipLine(game7, "Thunder", "Rockets");
        _out.WriteLine(tip);
        Assert.StartsWith("West First Round, Game 7: the series tied 3-3.", tip);
        Assert.Contains("win or go home", tip);

        var game5 = new GameSession.SeriesAtTip("West First Round", 2, 2, 4, false);
        Assert.Contains("goes 3-2 up, 1 win from the series", GameSession.SeriesTipLine(game5, "Thunder", "Rockets"));
        Assert.Equal("Second half of Game 5, the series tied 2-2, and Thunder lead 55-50.", GameSession.SeriesSecondHalfLine(game5, "Thunder", "Rockets", 55, 50));
        var late = GameSession.SeriesLateLine(game5, "Thunder", "Rockets", 90, 84);
        _out.WriteLine(late);
        Assert.Contains("five minutes from a 3-2 series lead", late);
        Assert.Null(GameSession.SeriesLateLine(game5, "Thunder", "Rockets", 110, 80));   // a blowout says nothing

        var (lead, crown) = GameSession.SeriesResultLine(game5, "Thunder", "Rockets", true);
        Assert.Equal("Thunder lead the series 3-2, one win from the series", lead);
        Assert.Null(crown);
        var (clinch, _) = GameSession.SeriesResultLine(new("West First Round", 3, 2, 4, false), "Thunder", "Rockets", true);
        Assert.Equal("Thunder win the series 4-2; Rockets' season is over", clinch);

        // The Finals: a title won wears the crown.
        var (title, titleCrown) = GameSession.SeriesResultLine(new("Finals", 3, 3, 4, true), "Thunder", "Knicks", false);
        Assert.StartsWith("Knicks win the Finals 4-3", title);
        Assert.Equal("are champions", titleCrown);

        // The call at the horn carries it.
        var final = GameCalls.Final(Array.Empty<PlayEvent>(), "Thunder", "Rockets", 101, 99, 4, new GameCalls.Occasion(Cup: lead));
        Assert.Contains(final, l => l == lead);
    }

    // ------------------------------------------------------------------ H675

    [Fact]
    public void H675_a_loan_names_the_gap_from_your_side()
    {
        Assert.Equal("four tiers above you", Hardwood.Core.Season.Loans.TiersFromYou(4, above: true));
        Assert.Equal("one tier below you", Hardwood.Core.Season.Loans.TiersFromYou(1, above: false));
        Assert.Equal("best", Hardwood.Core.Season.Loans.Best(1));
        Assert.Equal("2nd-best", Hardwood.Core.Season.Loans.Best(2));
        var src = File.ReadAllText(Path.Combine(RepoRoot(), "src", "Hardwood.Core", "Season", "GameSession.Loans.cs"));
        Assert.DoesNotContain("Loans.TiersWords(down)", src);
    }

    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "Hardwood.sln"))) d = d.Parent;
        return d!.FullName;
    }
}
