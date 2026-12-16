using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>
/// K61 C (run 440, Danny's `danny-choices-dec14-evening`; critic #34): college's big nights say they're big. A March game is
/// on a neutral floor with seeds in the welcome, on the score bug and in the voice; a rivalry is named in the welcome, with
/// the series; another event's neutral floor says whose event it is. Words only: nothing here draws a random number or changes
/// a result.
/// </summary>
public static class CollegeNights
{
    /// <summary>A March Madness game.</summary>
    public static bool IsMarch(CollegeGame? g) => g?.Event == CollegeWorld.Madness;

    /// <summary>A program's March seed in this game, or 0 (not March, or not seeded).</summary>
    public static int SeedIn(CollegeWorld cw, CollegeGame? g, int id) => IsMarch(g) ? cw.SeedOf(id) : 0;

    /// <summary>"No. 9 seed Virginia Tech" in March, else the name.</summary>
    public static string Seeded(CollegeWorld cw, CollegeGame? g, int id, string name) =>
        SeedIn(cw, g, id) is > 0 and var s ? $"No. {s} seed {name}" : name;

    /// <summary>The round as the voice says it: "the Round of 64", "the national championship game".</summary>
    public static string RoundWords(int round) => round >= 6 ? "the national championship game" : $"the {CollegeWorld.RoundName(round)}";

    /// <summary>The tip's welcome on a big night, or null for an ordinary home game (the caller's "Welcome to Blacksburg").</summary>
    /// <param name="homeName">The home side as the voice says it ("Duke").</param>
    /// <param name="homeNick">The home side's nickname ("Blue Devils").</param>
    public static string? Welcome(CollegeWorld cw, CollegeGame g, Team home, Team away, string homeName, string awayName, string homeNick, string awayNick)
    {
        if (IsMarch(g))
            return $"Welcome to March Madness and {RoundWords(g.Round)}: {Seeded(cw, g, away.Id, awayName)} against {Seeded(cw, g, home.Id, homeName)}, on a neutral floor.";
        var rv = cw.RivalryOf(home.Id, away.Id);
        if (g.IsNeutral())
            return $"Welcome to the {g.Event}{(rv != null ? $", and {rv.Label}" : "")}: {awayNick} against {homeNick}, on a neutral floor.";
        if (rv != null) return $"Welcome to {home.City} for {rv.Label}: {awayNick} at {homeNick}.";
        return null;
    }

    /// <summary>What's at stake, said before the tip: March's win-or-go-home and the seeds' upset line; a rivalry's series.</summary>
    public static List<string> Stakes(CollegeWorld cw, CollegeGame g, Team home, Team away, string homeName, string awayName)
    {
        var lines = new List<string>();
        if (IsMarch(g))
        {
            int hs = cw.SeedOf(home.Id), aws = cw.SeedOf(away.Id);
            lines.Add(g.Round >= 6 ? "Forty minutes for the national title."
                : g.Round == 5 ? "Win and it's the national championship game on Monday; lose and the season is over."
                : $"Win and it's on to {RoundWords(g.Round + 1)}; lose and the season is over.");
            if (hs > 0 && aws > 0 && Math.Abs(hs - aws) >= 4)
            {
                var (dog, dogSeed, fav) = hs > aws ? (homeName, hs, awayName) : (awayName, aws, homeName);
                lines.Add($"{fav} are the favourites; the {dogSeed}-seed {dog} are looking for the upset.");
            }
            // Run 457: a program with a Cinderella run behind it is remembered before the tip (its first game of this March only).
            if (FirstMarchGame(cw, g, away.Id) && MarchLegends.TipLine(cw, away.Id, awayName) is { } al) lines.Add(al);
            if (FirstMarchGame(cw, g, home.Id) && MarchLegends.TipLine(cw, home.Id, homeName) is { } hl) lines.Add(hl);
        }
        if (cw.RivalryOf(home.Id, away.Id) is { } rv) lines.Add(SeriesWords(cw, rv, home, away, homeName, awayName));
        return lines;
    }

    /// <summary>Run 457: this is the program's first March game this season (no earlier round on its record).</summary>
    public static bool FirstMarchGame(CollegeWorld cw, CollegeGame g, int id) =>
        !cw.Season.Games.Any(o => o.Event == CollegeWorld.Madness && o.Round < g.Round && (o.HomeId == id || o.AwayId == id));

    /// <summary>"The Backyard Brawl: Pittsburgh lead the series 3-2 since 2026-27." or the first meeting's line.</summary>
    public static string SeriesWords(CollegeWorld cw, Rivalry rv, Team home, Team away, string homeName, string awayName)
    {
        string head = char.ToUpperInvariant(rv.Label[0]) + rv.Label[1..];
        if (cw.SeriesOf(home.Id, away.Id) is not { Games: > 0 } s) return $"{head}, and bragging rights on the line.";
        int hw = home.Id < away.Id ? s.LoWins : s.HiWins, aw = s.Games - hw;
        string since = $"{s.Since}-{(s.Since + 1) % 100:00}";
        return hw == aw ? $"{head}: the series is level at {hw}-{aw} since {since}."
            : $"{head}: {(hw > aw ? homeName : awayName)} lead the series {Math.Max(hw, aw)}-{Math.Min(hw, aw)} since {since}.";
    }

    /// <summary>March's second half opens with the seeds and the score: "Second half of the Round of 64: No. 9 seed Virginia
    /// Tech lead No. 8 seed Duke 35-31."</summary>
    public static string? SecondHalf(CollegeWorld cw, CollegeGame g, Team home, Team away, string homeName, string awayName, int homePts, int awayPts)
    {
        if (!IsMarch(g)) return null;
        string h = Seeded(cw, g, home.Id, homeName), a = Seeded(cw, g, away.Id, awayName);
        string score = homePts == awayPts ? $"{h} and {a} level at {homePts}-{awayPts}"
            : homePts > awayPts ? $"{h} lead {a} {homePts}-{awayPts}" : $"{a} lead {h} {awayPts}-{homePts}";
        return $"Second half of {RoundWords(g.Round)}: {score}.";
    }

    /// <summary>The first season the conference rounds are drawn in their original order (later seasons turn the order, so
    /// the last home game, Senior Night, isn't against the same program every year).</summary>
    public const int ScheduleBaseYear = 2026;

    /// <summary>How many rounds the order turns each season. One round moved only half the programs' last home game (a
    /// program home in the old last round kept it as its last home game); five reach past the alternation.</summary>
    public const int TurnStep = 5;

    /// <summary>K61 C: a conference's rounds for a season, started <see cref="TurnStep"/> rounds later each season after the
    /// first (wrapping), so each season ends against different programs. The pairs, homes and dates are unchanged; only which
    /// round falls on which date. Season 2026 keeps the old order. No random number.</summary>
    public static List<T> TurnRounds<T>(List<T> rounds, int year)
    {
        int n = rounds.Count;
        if (n == 0) return rounds;
        // Review: a step sharing a factor with the round count repeats early (5 in a 20-round league every 4 seasons).
        int step = new[] { TurnStep, 7, 3, 1 }.First(k => Gcd(k, n) == 1);
        int r = (int)((((long)(year - ScheduleBaseYear) * step) % n + n) % n);
        return r == 0 ? rounds : rounds.Skip(r).Concat(rounds.Take(r)).ToList();
    }

    private static int Gcd(int a, int b) { while (b != 0) (a, b) = (b, a % b); return a; }
}
