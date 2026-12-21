using System.Text.Json.Serialization;
using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>One National Cup game (L11, run 496): a single game at the smaller club's arena.</summary>
public sealed class NationalCupTie
{
    /// <summary>The round's index in <see cref="NationalCup.Rounds"/>.</summary>
    public int Round { get; set; }
    public DateOnly Date { get; set; }
    public int HomeId { get; set; }
    public int AwayId { get; set; }
    /// <summary>Each club's tier when drawn (1 = the NBA, 2 = the G League … 5).</summary>
    public int HomeTier { get; set; }
    public int AwayTier { get; set; }
    public int? HomePoints { get; set; }
    public int? AwayPoints { get; set; }
    public int Overtimes { get; set; }
    /// <summary>The winners' top scorer ("Name (31 points)"), when the game went through the full engine (yours).</summary>
    public string? TopScorer { get; set; }
    /// <summary>Run 499: your tie's box score, this session only (a reloaded career keeps the score and the top scorer).</summary>
    [JsonIgnore] public Hardwood.Core.Engine.GameResult? Result { get; set; }

    [JsonIgnore] public bool Played => HomePoints != null;
    [JsonIgnore] public int? WinnerId => Played ? (HomePoints > AwayPoints ? HomeId : AwayId) : null;
    [JsonIgnore] public int? LoserId => Played ? (HomePoints > AwayPoints ? AwayId : HomeId) : null;
    [JsonIgnore] public int? WinnerTier => Played ? (HomePoints > AwayPoints ? HomeTier : AwayTier) : null;
    [JsonIgnore] public int? LoserTier => Played ? (HomePoints > AwayPoints ? AwayTier : HomeTier) : null;
    /// <summary>A club from a lower tier beat one from a higher tier.</summary>
    [JsonIgnore] public bool GiantKilling => Played && WinnerTier > LoserTier;
    public bool Has(int id) => HomeId == id || AwayId == id;
    public int Other(int id) => HomeId == id ? AwayId : HomeId;
}

/// <summary>This season's National Cup.</summary>
public sealed class NationalCupSeason
{
    public int Season { get; set; }
    public List<NationalCupTie> Ties { get; set; } = new();
    /// <summary>Rounds drawn so far (0 = none).</summary>
    public int RoundsDrawn { get; set; }
    public int? WinnerId { get; set; }

    public List<NationalCupTie> RoundTies(int round) => Ties.Where(t => t.Round == round).ToList();
    /// <summary>The newest round drawn, or -1.</summary>
    [JsonIgnore] public int Newest => RoundsDrawn - 1;
    /// <summary>The newest round is drawn and every game in it played.</summary>
    [JsonIgnore] public bool RoundDone => RoundsDrawn > 0 && RoundTies(Newest).All(t => t.Played);
    /// <summary>The clubs through from the newest round once it is played.</summary>
    public List<int> Survivors() => RoundDone ? RoundTies(Newest).Select(t => t.WinnerId!.Value).ToList() : new();
}

/// <summary>A past National Cup final.</summary>
public sealed record NationalCupWinner(int Season, int WinnerId, int RunnerUpId, string Score, int WinnerTier);

/// <summary>The National Cup across seasons. Saved as optional JSON in meta (`national_cup`); older saves have none.</summary>
public sealed class NationalCupBook
{
    public NationalCupSeason? Current { get; set; }
    public List<NationalCupWinner> Winners { get; set; } = new();
}

/// <summary>
/// L11 (USA depth plan, Danny's answer 1, Dec 17): a nationwide knockout cup that every US club enters, as the FA Cup is played.
/// The bottom divisions start, the bigger leagues join round by round, and the NBA's clubs join for the last rounds:
/// <list type="bullet">
/// <item>First round (mid-November): tiers 4 and 5's 64 clubs.</item>
/// <item>Second round (mid-December): the 32 left and tier 3's 32.</item>
/// <item>Third round (mid-January): the 32 left and the G League's 32.</item>
/// <item>Round of 64 (late January): the 32 left and the NBA's 32; then the Round of 32, Round of 16, quarter-finals,
/// semi-finals and the final (late March): the Round of 32 in the All-Star break, then a round a week from early March.</item>
/// </list>
/// One game a tie at the smaller club's arena (the club drawn first hosts when both are in one tier). Each tie is played on the
/// first night from its round's date where neither club plays the day before or after (Danny's limit: no back-to-back outside
/// the NBA's regular season, at most three games in five days); in the lower divisions' Tuesday and Saturday weeks that is the
/// Thursday. The draw and computer clubs' games come from their own hashed stream, so no other random number moves.
/// Run 496 built the three lower rounds; run 497 the NBA's rounds, from the Round of 64 to the final (late March, before the
/// NBA's regular season ends), with the NBA's schedule built around the cup's nights (<see cref="NbaRestDays"/>) and any game
/// still beside a club's tie moved when the round is drawn.
/// </summary>
public static class NationalCup
{
    public static string Name => "National Cup";

    /// <summary>The rounds, in order.</summary>
    public static readonly string[] Rounds =
        { "First round", "Second round", "Third round", "Round of 64", "Round of 32", "Round of 16", "Quarter-final", "Semi-final", "Final" };

    /// <summary>The rounds built so far (run 496: the lower divisions' three; run 497: all nine).</summary>
    public const int RoundsBuilt = 9;

    /// <summary>The final's index in <see cref="Rounds"/>.</summary>
    public const int Final = 8;

    /// <summary>The round the NBA's clubs enter (the Round of 64).</summary>
    public const int NbaRound = 3;

    /// <summary>The fewest days between a round's draw and its first night.</summary>
    public const int Notice = 5;

    /// <summary>The most days an NBA club's tie may slip past its round's night (run 497).</summary>
    public const int Slip = 6;

    /// <summary>The most days an NBA club's tie may come before its round's night (run 497).</summary>
    public const int Early = 6;

    /// <summary>The round a tier enters in: tiers 4 and 5 the first, tier 3 the second, the G League the third, the NBA the Round of 64.</summary>
    public static int EntryRound(int tier) => tier switch { >= 4 => 0, 3 => 1, 2 => 2, _ => 3 };

    /// <summary>Clubs per tier the cup's shape needs.</summary>
    public const int ClubsPerTier = 32;

    /// <summary>The world has the cup's shape: four lower tiers of 32 clubs.</summary>
    public static bool Fits(GameWorld world) =>
        new[] { UsaPyramid.Tier2, UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 }
            .All(k => world.Competitions.FirstOrDefault(c => c.Key == k) is { } c && c.Clubs.Count == ClubsPerTier);

    /// <summary>A round's first possible night: the first Thursday on or after Nov 12, Dec 10 and Jan 14 (the next year), then
    /// Jan 28, Feb 15 (in the All-Star break) and the Thursdays from Mar 4 to Mar 25 for the NBA's rounds (run 497: Thursday is
    /// the NBA's light night; an NBA club's tie may move up to <see cref="Early"/> days before or <see cref="Slip"/> after it, but
    /// never inside the next round's notice; the final comes well before the NBA's regular season ends on Apr 12).</summary>
    public static DateOnly Nominal(int season, int round)
    {
        // Run 497: the Round of 32 is played in the All-Star break (Feb 13-17, no NBA games), on its middle day; a tie with a club
        // from below the NBA, whose league plays on the break's Tuesday and Saturday, goes to that club's Thursday nearby.
        if (round == NbaRound + 1) return new DateOnly(season + 1, 2, 15);
        var (y, m, d) = round switch
        {
            0 => (season, 11, 12), 1 => (season, 12, 10), 2 => (season + 1, 1, 14), 3 => (season + 1, 1, 28),
            4 => (season + 1, 2, 15), 5 => (season + 1, 3, 4), 6 => (season + 1, 3, 11), 7 => (season + 1, 3, 18), _ => (season + 1, 3, 25),
        };
        var date = new DateOnly(y, m, d);
        while (date.DayOfWeek != DayOfWeek.Thursday) date = date.AddDays(1);
        return date;
    }

    /// <summary>Run 497: the NBA's days with no league games for the cup. The Round of 64 (all 32 NBA clubs) keeps the night
    /// before, the night itself and the night after free; the Round of 32 is in the All-Star break; the later rounds (at most 16
    /// NBA clubs) keep their Thursday free, and those clubs' games either side move when the round is drawn. Freeing all three
    /// nights of every round ran the schedule six days past its end (the builder allows four games in seven days at most), and
    /// any more than these seven days still ran a game or two past it.</summary>
    public static HashSet<DateOnly> NbaRestDays(int season)
    {
        var set = new HashSet<DateOnly>();
        for (int r = NbaRound; r <= Final; r++)
        {
            var d = Nominal(season, r);
            set.Add(d);
            if (r == NbaRound) { set.Add(d.AddDays(-1)); set.Add(d.AddDays(1)); }
        }
        return set;
    }

    /// <summary>The last day a new season's cup may still be drawn (an older career's first season mid-way starts the next one).</summary>
    public static DateOnly LastStart(int season) => new(season, 11, 1);

    /// <summary>The draw: the pool shuffled on its own stream and paired in order; the club from the lower tier (the larger
    /// number) hosts, and the first drawn hosts when both are in one tier.</summary>
    public static List<NationalCupTie> Draw(int round, IReadOnlyList<(int Id, int Tier)> pool, ulong seed)
    {
        var list = pool.OrderBy(x => x.Id).ToList();
        new Rng(seed).Shuffle(list);
        var ties = new List<NationalCupTie>();
        for (int i = 0; i + 1 < list.Count; i += 2)
        {
            var (a, b) = (list[i], list[i + 1]);
            var (h, w) = b.Tier > a.Tier ? (b, a) : (a, b);
            ties.Add(new NationalCupTie { Round = round, HomeId = h.Id, AwayId = w.Id, HomeTier = h.Tier, AwayTier = w.Tier });
        }
        return ties;
    }

    /// <summary>The first night on or after <paramref name="from"/> (within <paramref name="reach"/> days) where neither club
    /// plays the day before, the day itself or the day after, and neither would play four games in five days; or null.</summary>
    public static DateOnly? Night(DateOnly from, IReadOnlySet<DateOnly> home, IReadOnlySet<DateOnly> away, int reach = 28)
    {
        for (int k = 0; k <= reach; k++)
        {
            var d = from.AddDays(k);
            if (Clear(home, d) && Clear(away, d)) return d;
        }
        return null;
    }

    /// <summary>Danny's limit for one club with a game added on <paramref name="d"/>.</summary>
    public static bool Clear(IReadOnlySet<DateOnly> nights, DateOnly d)
    {
        if (nights.Contains(d.AddDays(-1)) || nights.Contains(d) || nights.Contains(d.AddDays(1))) return false;
        for (int start = -4; start <= 0; start++)
        {
            int n = 1;
            for (int i = 0; i < 5; i++) { var x = d.AddDays(start + i); if (x != d && nights.Contains(x)) n++; }
            if (n > CalendarCheck.MostInFive) return false;
        }
        return true;
    }

    /// <summary>A round's name inside a sentence: "first round", "quarter-final", but "Round of 64" keeps its capital (run 497).</summary>
    public static string Word(int round) => Rounds[round].StartsWith("Round of") ? Rounds[round] : Rounds[round].ToLowerInvariant();

    /// <summary>"tier 4", or "the NBA" for tier 1.</summary>
    public static string TierWord(int tier) => tier <= 1 ? "the NBA" : $"tier {tier}";

    /// <summary>"a tier-5 club beat a tier-3 club": the gap in words ("one tier", "two tiers").</summary>
    public static string Gap(int lower, int higher)
    {
        int g = lower - higher;
        return g switch { 1 => "one tier", 2 => "two tiers", 3 => "three tiers", _ => $"{g} tiers" };
    }
}
