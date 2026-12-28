using Hardwood.Core.Jobs;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 460 (world setup options, `danny-choices-dec16`; the greyed "Start without a team" of new-career step 4,
/// `danny-world-setup-fm-dec5`): a career can start out of work. The world is built around the team the manager looked at (its
/// league is "the world he looked at"); he never coaches it. A few clubs have a job open on day one, chosen by the hire chance
/// the job market already uses, so the first application has a real answer. No random number is drawn for the choice.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>H785 (run 540): out of work and never had a club: a career begun without a team, until the first job.</summary>
    public bool NeverCoached => !Employed && Coach.History.Count == 0;

    /// <summary>The most jobs open on the first morning.</summary>
    public const int FirstOpenings = 5;
    /// <summary>Of them, at most this many from the league he looked at, if it has jobs he could get (chance ≥ <see cref="FirstOwnLeagueChance"/>).</summary>
    public const int FirstOwnLeague = 2;
    public const double FirstOwnLeagueChance = 0.3;
    /// <summary>The rest are the most prestigious jobs with a fair chance (≥ this) of a yes.</summary>
    public const double FirstOpeningChance = 0.35;
    /// <summary>At least this many open, the likeliest first, when few clubs would have him.</summary>
    public const int FirstOpeningsMin = 3;

    /// <summary>The clubs whose job is open on the first morning: from the anchor's world (college programs for a college
    /// anchor, every pro club for a pro one), never the anchor itself.</summary>
    public IReadOnlyList<Team> FirstOpeningsFor(Team anchor)
    {
        bool college = IsCollegeProgram(anchor);
        var pool = (college ? World.College!.Programs.AsEnumerable() : League.Teams.Concat(World.Clubs).Where(t => !IsCollegeProgram(t)))
            .Where(t => t != anchor && !RealBench(t)).Distinct()
            .Select(t => (Team: t, Chance: HireChanceFor(t), Prestige: Board.Prestige(ContextOf(t), t))).ToList();
        var own = college ? pool.Where(x => World.College!.ConferenceOf.GetValueOrDefault(x.Team.Id) == World.College.ConferenceOf.GetValueOrDefault(anchor.Id))
            : pool.Where(x => SameLeague(x.Team, anchor));
        var picked = own.Where(x => x.Chance >= FirstOwnLeagueChance).OrderByDescending(x => x.Prestige).ThenBy(x => x.Team.Id).Take(FirstOwnLeague).ToList();
        picked.AddRange(pool.Where(x => x.Chance >= FirstOpeningChance && !picked.Contains(x)).OrderByDescending(x => x.Prestige).ThenBy(x => x.Team.Id).Take(FirstOpenings - picked.Count));
        if (picked.Count < FirstOpeningsMin)
            picked.AddRange(pool.Where(x => !picked.Contains(x)).OrderByDescending(x => x.Chance).ThenBy(x => x.Team.Id).Take(FirstOpeningsMin - picked.Count));
        return picked.Select(x => x.Team).ToList();
    }

    /// <summary>H640 (run 462): a top-league club still led by its real head coach (the data's). Its job never opens on day
    /// one: Indiana and New Orleans lost Rick Carlisle and Jamahl Mosley before opening night on an out-of-work start, with
    /// no story of why. The expansion clubs and every made-up bench can open.</summary>
    private bool RealBench(Team t) =>
        League.Teams.Contains(t) && Hardwood.Core.RealWorld.RealPlayers.CoachesByTeam.TryGetValue(t.Abbreviation, out var real) && real == t.CoachName;

    private bool SameLeague(Team a, Team b) =>
        League.Teams.Contains(a) ? League.Teams.Contains(b) : World.Competitions.Any(c => c.Profile.Kind == Hardwood.Core.World.CompetitionKind.Domestic && c.Clubs.Contains(a) && c.Clubs.Contains(b));

    /// <summary>Hand the anchor back to the computer and open the first jobs. Called once, by <see cref="NewGame"/>.</summary>
    private void StartOutOfWork(string realCoach)
    {
        var anchor = HumanTeam;
        // The anchor keeps its own (real) head coach; a made-up name from its own stream only if it had none.
        ReleaseClub(realCoach is { Length: > 0 } && realCoach != Coach.Name ? realCoach : FreshCoachName(new Rng(Seed ^ 0x0B5E_17ED_00FFUL), anchor));
        var openings = FirstOpeningsFor(anchor);
        foreach (var t in openings) CoachLeaves(t, "parted ways with");
        JobOpenings.Clear();   // told below, in one message
        string season = $"{League.Season}-{(League.Season + 1) % 100:00}";
        var lines = openings.Select(t => $"• {t.FullName} ({ContextOf(t).Name}): {HireOdds(HireChanceFor(t))}");
        Post("You start out of work",
            $"You begin the {season} season without a team. {(openings.Count == 1 ? "One club has" : $"{openings.Count} clubs have")} a job open today:\n"
            + string.Join("\n", lines)
            + "\n\nApply on the Board page: clubs answer within a week, and an offer stands for a week. A job nobody fills closes after three weeks; "
            + "more open as clubs change coach during the season. Your reputation: " + $"{Coach.Reputation:0}/100.", "Board");
    }

    /// <summary>The Board page's words for a hire chance.</summary>
    public static string HireOdds(double chance) => chance >= 0.6 ? "good chance" : chance >= 0.3 ? "worth a try" : "long shot";
}
