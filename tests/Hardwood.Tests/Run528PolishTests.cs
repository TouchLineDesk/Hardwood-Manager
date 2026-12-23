using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 528 (polish): crunch-time calls (K90), owners who share a player's name (H721), the Deal desk's wage room for a
/// contender (H715) and the final board on a neutral floor. The boards' entrances and March's tiles are checked in their own
/// runs' tests (517, 518, 519, 521, 522, 523, 139, 89).</summary>
[Collection(SharedUiState.Name)]
public class Run528PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run528PolishTests(ITestOutputHelper o) => _out = o;

    [Theory]
    [InlineData(31UL)]
    [InlineData(9UL)]
    [InlineData(2026UL)]
    [InlineData(77UL)]
    [InlineData(5UL)]
    public void No_owner_has_the_name_of_one_of_his_players(ulong seed)
    {
        var s = GameSession.NewGame(seed, 1, null);
        var clash = s.League.Teams.Concat(s.World.Clubs).Concat(s.World.College?.Programs ?? Enumerable.Empty<Team>())
            .Where(t => t.Roster.Any(p => p.Name == t.Owner.Name)).Select(t => $"{t.FullName}: {t.Owner.Name}").ToList();
        Assert.True(clash.Count == 0, string.Join("; ", clash));
    }

    private static (List<Player> Home, List<Player> Away) Fives()
    {
        var (l, _) = RealWorldData.NewWorld(2026, 2026);
        List<Player> Five(Team t) => t.Roster.OrderByDescending(p => p.Overall).Take(5).OrderBy(p => (int)p.PrimaryPosition).ToList();
        return (Five(l.Teams[0]), Five(l.Teams[1]));
    }

    /// <summary>One possession from <paramref name="clock"/> seconds left, the score as the possession began.</summary>
    private static List<CommentaryLine> Lines(List<Player> hf, List<Player> af, double clock, int home, int away, int periods, params PlayEvent[] ev)
    {
        var start = hf.Concat(af).Select((p, i) => (p, i)).ToDictionary(x => x.p, x => new Spot(47 + (x.i < 5 ? -4 : 4), 10 + (x.i % 5) * 7));
        return PossessionChoreographer.Build(new PossessionInput(7, 2026, ev, clock + 14, ev[^1].Clock, hf, af, start, home, away, true, "Duke", "Texas Tech",
            DefensiveScheme.Man, DefensiveScheme.Man, PossessionStart.DeadBall, periods, true)).Lines;
    }

    [Fact]
    public void Crunch_time_names_the_stakes_and_a_routine_board_is_not_a_big_call()
    {
        var (hf, af) = Fives();
        var p = hf[0];
        PlayEvent E(PlayKind k, double clock, int h, int a, int period = 2, ShotZone zone = ShotZone.AboveBreakThree, bool made = false, bool home = true) =>
            new(period, clock, k, home, home ? p : af[0], null, zone, made, h, a);
        CommentaryLine Said(string part, List<CommentaryLine> lines) => Assert.Single(lines, l => l.Text.Contains(part));

        // Duke 93-92 up, 1:27 left: the turnover (critic #40's first line).
        var lost = Said("turns it over", Lines(hf, af, 87, 93, 92, 2, E(PlayKind.Turnover, 87, 93, 92)));
        Assert.EndsWith("turns it over! Texas Tech ball, down 1 with 1:27 left", lost.Text); Assert.True(lost.Big);
        // Down 97-94 with 15 seconds left.
        lost = Said("turns it over", Lines(hf, af, 15, 94, 97, 2, E(PlayKind.Turnover, 15, 94, 97)));
        Assert.EndsWith("Texas Tech ball, up 3 with 15 seconds left", lost.Text); Assert.True(lost.Big);
        // The go-ahead shot, the three to tie, and one that does neither.
        Assert.True(Said("'s three for the lead", Lines(hf, af, 64, 92, 93, 2, E(PlayKind.Shot, 64, 92, 93))).Big);
        Assert.True(Said("'s three to tie it", Lines(hf, af, 20, 90, 93, 2, E(PlayKind.Shot, 20, 90, 93))).Big);
        Assert.Contains("still trail by 3", Said("misses!", Lines(hf, af, 40, 90, 93, 2, E(PlayKind.Shot, 40, 90, 93, zone: ShotZone.Rim))).Text);
        // The clock run out: no time is named.
        Assert.EndsWith("turns it over as time runs out!", Said("turns it over", Lines(hf, af, 0, 94, 92, 2, E(PlayKind.Turnover, 0, 94, 92))).Text);
        // Review: a college trip down two reads the same whether the front end drops or not (it may be a one-and-one).
        string Trip(params PlayEvent[] shots) => Said("goes to the line", Lines(hf, af, 30, 89, 91, 2, shots)).Text;
        Assert.Equal(Trip(E(PlayKind.FreeThrow, 30, 89, 91)), Trip(E(PlayKind.FreeThrow, 30, 90, 91, made: true), E(PlayKind.FreeThrow, 30, 91, 91, made: true)));
        // The line, level.
        var ft = Lines(hf, af, 30, 91, 91, 2, E(PlayKind.FreeThrow, 30, 91, 91), E(PlayKind.FreeThrow, 30, 92, 91, made: true));
        Assert.True(Said("with a chance to take the lead", ft).Big);
        Assert.Contains("All square at 91-91", Said("misses from the line", ft).Text);

        // The same plays in the first half, with a big lead, or with three minutes left read as before.
        foreach (var (period, clock, h, a) in new[] { (1, 87.0, 43, 42), (2, 87.0, 93, 80), (2, 180.0, 93, 92) })
        {
            var plain = Said("turns it over", Lines(hf, af, clock, h, a, 2, E(PlayKind.Turnover, clock, h, a, period)));
            Assert.EndsWith("turns it over. Texas Tech ball", plain.Text); Assert.False(plain.Big);
        }
        // Offensive boards: big only in the last five minutes.
        foreach (var (period, clock, big) in new[] { (1, 200.0, false), (2, 600.0, false), (2, 200.0, true) })
        {
            var lines = Lines(hf, af, clock, 40, 50, 2, E(PlayKind.Shot, clock, 40, 50, period), E(PlayKind.OffensiveRebound, clock - 1, 40, 50, period),
                E(PlayKind.Shot, clock - 8, 42, 50, period, ShotZone.Rim, true));
            Assert.Equal(big, Said("Offensive board", lines).Big);
        }
    }

    /// <summary>Whole games: the crunch calls are fewer than the routine boards that stopped being big calls, a late one is
    /// said once, and none is said outside its window.</summary>
    [Fact]
    public void Big_calls_a_game_do_not_rise()
    {
        var (l, _) = RealWorldData.NewWorld(2026, 2026);
        int crunch = 0, boards = 0, games = 0;
        for (int g = 0; g < 8; g++)
        {
            var h = l.Teams[g]; var a = l.Teams[g + 8];
            var live = new GameSimulator().StartLive(h, a, l.Rules, (ulong)(528 + g), new DateOnly(2026, 11, 5));
            var r = live.Result;
            Dictionary<Player, Spot>? spots = null;
            int index = 0, hs = 0, aw = 0;
            while (!live.Complete)
            {
                int before = r.Plays.Count; double elapsed = r.Elapsed;
                live.Step();
                var ev = r.Plays.Skip(before).ToList();
                double end = ev.Count > 0 && ev[^1].Kind == PlayKind.PeriodEnd ? ev[^1].Clock : live.Clock;
                var c = PossessionChoreographer.Build(new PossessionInput(index++, r.Seed, ev, end + Math.Max(0, r.Elapsed - elapsed), end, live.HomeOnCourt.ToList(), live.AwayOnCourt.ToList(),
                    spots, hs, aw, true, h.Name, a.Name, h.Tactic.Scheme, a.Tactic.Scheme, PossessionStart.DeadBall, r.Periods, false));
                var on = ev.Where(e => CrunchCalls.On(c.Input, e)).ToList();
                var said = c.Lines.Where(x => x.Big && (x.Text.Contains("turns it over!") || x.Text.Contains(" to tie it") || x.Text.Contains(" for the lead") || x.Text.Contains("misses!") || x.Text.Contains("to win it") || x.Text.Contains("goes to the line") || x.Text.Contains("from the line"))).ToList();
                foreach (var x in said) _out.WriteLine($"{h.Name} v {a.Name} {(ev.Count > 0 ? $"{ev[0].Period}/{ev[0].Clock:0}s {hs}-{aw}" : "")}: {x.Text}");
                if (on.Count == 0) Assert.Empty(said);
                crunch += said.Count;
                boards += ev.Count(e => e.Kind == PlayKind.OffensiveRebound && !CrunchCalls.LateBoard(c.Input, e));
                // A late turnover and its steal are one play: it is called once.
                foreach (var e in on.Where(e => e.Kind == PlayKind.Steal)) Assert.DoesNotContain(said, x => x.Text.Contains("turns it over!"));
                if (ev.Count > 0) { hs = ev[^1].HomeScore; aw = ev[^1].AwayScore; }
            }
            games++;
        }
        _out.WriteLine($"{games} games: {boards / (double)games:0.0} routine offensive boards a game are no longer big calls; {crunch / (double)games:0.0} crunch calls are new");
        Assert.True(crunch < boards);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_deal_desk_quotes_the_room_the_owner_allows()
    {
        // As Run512's refused bid: Oklahoma City on Jan 3, a contender with its push unspent.
        var (probe, _) = RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, probe.Teams.First(t => t.Abbreviation == "OKC").Id, savePath: null);
        int guard = 0;
        while (!(s.Today.Month == 1 && s.Today.Day >= 3) && guard++ < 200) s.AdvanceDay();
        if (!s.Contender) { var r = s.Standings[s.HumanTeam]; r.Wins += r.Losses; r.Losses = 0; r.PointsFor = r.PointsAgainst + 300; }
        Assert.True(s.Contender && s.ContenderFund > 0);
        var vm = new MainViewModel();
        vm.AttachSession(s);
        vm.Navigate("Transactions");
        var tx = Assert.IsType<TransactionsViewModel>(vm.CurrentPage);
        foreach (var c in tx.Conditions) c.On = false;
        tx.Refresh();
        // Men whose ask is past your own room but inside the owner's push: the tick beside a smaller room was the bug.
        var men = tx.Found.Where(r => r.Club != null && s.WageFit(r.Player) is { Fits: true, FillsRoster: false } w && w.Ask > w.Room).Take(3).ToList();
        Assert.NotEmpty(men);
        foreach (var row in men)
        {
            tx.PickTarget(row);
            tx.BidFee = 0;
            var line = Assert.Single(tx.Desk!.Checks, c => c.Head.StartsWith("Wages fit"));
            var w = s.WageFit(row.Player);
            _out.WriteLine($"{row.Player.Name}: {line.Head} | {line.Text}");
            Assert.True(w.Ask <= w.Room + s.ContenderStretchFor(row.Player));
            Assert.Contains($"of the {Budgets.Money(w.Room + s.ContenderStretchFor(row.Player))} the owner allows", line.Head);
            // Review: the push is one pot. A bid that takes all of it leaves only your own room for his wage.
            tx.BidFee = (s.HumanTeam.Money.TransferBudget + s.ContenderFund) / 1_000_000m;
            var after = Assert.Single(tx.Desk!.Checks, c => c.Head.StartsWith("Wages"));
            _out.WriteLine($"  after a full bid: {after.Head} | {after.Text}");
            Assert.StartsWith("Wages won't fit after this fee", after.Head);
        }
    }

    [Fact]
    public void The_final_board_says_neutral_on_a_neutral_floor()
    {
        var (l, _) = RealWorldData.NewWorld(2026, 2026);
        var s = GameSession.NewGame(2026, l.Teams[0].Id, null);
        var r = new GameSimulator().Simulate(s.HumanTeam, s.League.Teams.First(t => t != s.HumanTeam), s.League.Rules, 5, false, s.Today);
        var numbers = new Dictionary<Player, int>();
        var home = GameNightViewModel.FinalBoard(s, r, s.HumanTeam, numbers);
        Assert.StartsWith("HOME", home.Home.Kicker); Assert.StartsWith("AWAY", home.Away.Kicker);
        r.Neutral = true;
        var neutral = GameNightViewModel.FinalBoard(s, r, s.HumanTeam, numbers);
        Assert.StartsWith("NEUTRAL", neutral.Home.Kicker); Assert.StartsWith("NEUTRAL", neutral.Away.Kicker);
        Assert.Equal("NEUTRAL", GameNightViewModel.HalftimeBoard(r).Home.Kicker);
    }
}
