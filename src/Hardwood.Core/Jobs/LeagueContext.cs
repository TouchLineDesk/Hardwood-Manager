using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Jobs;

/// <summary>
/// What the board needs to know about the league a club plays in (stage 3: any club in the world):
/// its clubs, how many games a season has, how many make the playoffs, whether there's a luxury tax,
/// and how prestigious the league's jobs are compared with the NABL.
/// </summary>
public sealed record LeagueContext(string Name, IReadOnlyList<Team> Teams, int SeasonGames, int PlayoffTeams, bool IsNabl,
                                   Finance? Finance, double PrestigeOffset, int PyramidLevel = 0, bool IsCollege = false,
                                   IReadOnlyDictionary<int, double>? ProgramPrestige = null)
{
    /// <summary>The semi-pro and amateur levels of the USA pyramid (4 regional, 5 local): owners there are patient and modest.</summary>
    public bool Grassroots => PyramidLevel >= 4;

    /// <summary>Danny's division format (D36): the top two in each division make the playoffs and the third-placed teams play
    /// their own tournament, so the board's "play-in" goal reads as a top-three finish in the division.</summary>
    public bool DivisionFormat => !IsCollege
        && ((IsNabl && Season.Postseason.UsesDivisions(Teams.ToList())) || (PyramidLevel is >= 2 and <= 5 && Teams.Count == UsaPyramid.ProSize));

    public static LeagueContext Nabl(League league) =>
        new(league.Name, league.Teams, 82, 16, true, league.Finance, 0);

    /// <summary>H572 (run 432): the games a club plays in <paramref name="extra"/> rounds of one more pass (every club plays in
    /// each round when the clubs are even; one sits out a round when they're odd).</summary>
    public static int ExtraGames(int clubs, int extra) =>
        clubs < 2 || extra <= 0 ? 0 : clubs % 2 == 0 ? Math.Min(extra, clubs - 1) : (int)Math.Round(Math.Min(extra, clubs) * (clubs - 1) / (double)clubs);

    /// <summary>A domestic league outside the NABL: games from its round robin, playoffs from its bracket.</summary>
    public static LeagueContext Of(WorldCompetition comp)
    {
        var p = comp.Profile;
        int n = comp.Clubs.Count;
        int games = (n - 1) * p.RoundRobins + ExtraGames(n, p.ExtraRounds);
        // S2 (run 470): a 32-club USA tier plays 50.
        if (p.DivisionSchedule && UsaPyramid.DivisionRounds(comp.Key, comp.Clubs, comp.Season?.Year ?? 0) != null) games = UsaPyramid.DivisionScheduleGames;
        // Review (run 404): a season saved before its league's length changed (the LKL's 27 → 36, H539) is judged on the games
        // it actually holds: count them from its own fixtures (each club plays 2 × regular fixtures / clubs).
        if (comp.Season is { Grouped: false } season && n > 1
            && season.Fixtures.Count(f => f.Stage == CompetitionSeason.RegularSeason) is var reg and > 0)
            games = (int)Math.Round(2.0 * reg / n);
        int playoff = p.Playoffs.Length > 0 ? p.Playoffs[0].Teams : 1;
        return new(p.Name, comp.Clubs, games, playoff, false, null, p.JobPrestige, UsaPyramid.Level(comp.Key));
    }

    /// <summary>
    /// College (slice C2, #168): the athletic director ranks a program against every program in the country, judges the
    /// season by March Madness, and expects about a regular season's worth of games (non-conference, conference, a tournament).
    /// </summary>
    public static LeagueContext College(College.CollegeWorld cw, Team program)
    {
        int confSize = cw.ConferenceOf.TryGetValue(program.Id, out var key) ? cw.InConference(key).Count() : 14;
        // CS2 (run 126): the programs' prestige, so the athletic director's goal follows the program's standing as well as this
        // year's squad (Clemson's goal flipped between "build" and "make March Madness" each year).
        // H166 (run 144): the athletic director's season is the program's real schedule (Providence's Big East season is
        // 31 games, not the 23 that 10 + 13 + 3 - 3 counted), so the pace, the target and the verdict agree with the record.
        return new("College basketball", cw.Programs, cw.RegularSeasonGames(program.Id, confSize), 68, false, null, -10, 0, true, cw.Prestige);
    }

    /// <summary>Where a team sits on a 0 (best) to 1 (worst) scale given its projected rank.</summary>
    public double Fraction(int rank) => Teams.Count <= 1 ? 0 : (rank - 1) / (double)(Teams.Count - 1);
}
