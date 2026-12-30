using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>Run 459: the staff who ended talks with your club this season (saved, so a reload can't reopen them).</summary>
public sealed class StaffTalksOff
{
    public int Season { get; set; }
    public int ClubId { get; set; }
    public List<int> Ids { get; set; } = new();
    /// <summary>Is he closed to this club this season?</summary>
    public bool Bars(int staffId, int clubId, int season) => Season == season && ClubId == clubId && Ids.Contains(staffId);
}

/// <summary>Staff contract talks (Danny's `danny-choices-dec16`, run 459): what you offer a coach or a member of staff.</summary>
public sealed record StaffOffer(long Wage, int Years, StaffRole Role);

/// <summary>His answer to an offer: signed, a counter, or the end of the talks. <paramref name="Ask"/> is what he wants now
/// (his counter), for the post and the years you offered.</summary>
public sealed record StaffReply(bool Accepted, bool WalkedAway, long Ask, int Years, string Text, bool CostsRound = true);

/// <summary>
/// Staff contract talks, offer and counter, as player talks (<see cref="ContractTalks"/>) work: he opens at his going rate for
/// the post (the interview's terms), comes down 4% a round for up to three rounds, takes an offer within 2% of his ask, and
/// ends the talks when an offer from the third round on is below 80% of it. Two things are his own: the post and the years.
/// <list type="bullet">
/// <item>The post: he'll take another post on your staff only if his rating for it is <see cref="RoleFloor"/>+; the
/// assistant's chair is a promotion for anyone, any other move a step across (+<see cref="SideStep"/>) and the assistant
/// moving to another post a step down (+<see cref="StepDown"/>). His pay for another post follows his rating there.</item>
/// <item>The years (only where staff deals run out, the NBA): within one of the years he wants; a year short asks
/// <see cref="ShortYear"/> more a year, a year longer takes <see cref="LongYear"/> less (security).</item>
/// </list>
/// Pure: no draws, so the same offer always gets the same answer.
/// </summary>
public static class StaffTalks
{
    /// <summary>Rounds of low offers he puts up with before he ends the talks (as a player's agent).</summary>
    public const int Patience = 3;
    /// <summary>The least rating he needs to take a post other than his own.</summary>
    public const int RoleFloor = 8;
    /// <summary>What he asks on top for a step across (another post at the same level).</summary>
    public const double SideStep = 0.05;
    /// <summary>What the assistant asks on top to leave the assistant's chair for another post.</summary>
    public const double StepDown = 0.10;
    /// <summary>A year shorter than he wants: this much more a year.</summary>
    public const double ShortYear = 0.06;
    /// <summary>A year longer than he wants: this much less a year.</summary>
    public const double LongYear = 0.03;
    /// <summary>He comes down this share of his ask each round, for up to three rounds.</summary>
    public const double GivePerRound = 0.04;

    /// <summary>His rating for a post (the post's key attribute).</summary>
    public static int Rating(Staff st, StaffRole role) => role switch
    {
        StaffRole.AssistantCoach => st.Coaching,
        StaffRole.DevelopmentCoach => st.Development,
        StaffRole.StrengthCoach => st.Fitness,
        StaffRole.Physio => st.Medical,
        _ => st.Scouting,
    };

    /// <summary>What he asks on top of his pay for the post, for moving into it.</summary>
    public static double Premium(Staff st, StaffRole role) =>
        role == st.Role || role == StaffRole.AssistantCoach ? 0 : st.Role == StaffRole.AssistantCoach ? StepDown : SideStep;

    /// <summary>Null if he'd take the post; else why not.</summary>
    public static string? RoleRefusal(Staff st, StaffRole role, bool college = false)
    {
        if (role == st.Role) return null;
        int r = Rating(st, role);
        return r >= RoleFloor ? null
            : $"{st.Name} won't take the {Staff.RoleWords(role, college)} post: his {KeyWord(role)} is {r}, and he'd want {RoleFloor} or more to do that job.";
    }

    /// <summary>The going rate by a post's rating (the staff market's own curve, <see cref="Generation.StaffGenerator.SalaryFor"/>).</summary>
    public static long PayFor(Staff st, StaffRole role) => 300_000 + (long)(Math.Pow(Rating(st, role) / 20.0, 2) * 4_200_000) / 10_000 * 10_000;

    /// <summary>What he asks a year for these years after <paramref name="round"/> rounds, from his opening ask for the post.</summary>
    public static long Ask(long opening, int wantYears, int years, bool yearsMatter, int round)
    {
        double w = opening;
        if (yearsMatter)
        {
            int d = years - wantYears;
            if (d < 0) w *= 1 + ShortYear * -d;
            else if (d > 0) w *= 1 - LongYear * d;
        }
        w *= 1 - GivePerRound * Math.Min(round, Patience);
        return Round(w);
    }

    /// <summary>Within one year of what he wants (always true where the years don't matter).</summary>
    public static bool YearsOk(int wantYears, int years, bool yearsMatter) => !yearsMatter || Math.Abs(years - wantYears) <= 1;

    /// <summary>
    /// His reply to an offer of <paramref name="wage"/> a year for <paramref name="years"/>. <paramref name="round"/> counts the
    /// rounds so far and is updated (reset when he signs or walks).
    /// </summary>
    public static StaffReply Respond(Staff st, long opening, int wantYears, long wage, int years, bool yearsMatter, ref int round)
    {
        long ask = Ask(opening, wantYears, years, yearsMatter, round);
        bool yearsOk = YearsOk(wantYears, years, yearsMatter);
        string Yrs(int y) => yearsMatter ? $" for {y} year{(y == 1 ? "" : "s")}" : "";
        if (wage >= ask * 0.98 && yearsOk)
        {
            round = 0;
            return new StaffReply(true, false, ask, years, $"{st.Name} accepts: {Budgets.Wage(wage)} a year{Yrs(years)}.");
        }
        round++;
        long next = Ask(opening, wantYears, yearsOk ? years : wantYears, yearsMatter, round);
        if (wage < next * 0.8 && round >= Patience)
        {
            round = 0;
            return new StaffReply(false, true, next, wantYears, $"{st.Name} has ended the talks: your offers were nowhere near his going rate.");
        }
        string why = !yearsOk ? $"He wants {wantYears} year{(wantYears == 1 ? "" : "s")}, give or take one." : wage < next * 0.8 ? "That's well short." : "Close, but not there yet.";
        return new StaffReply(false, false, next, yearsOk ? years : wantYears, $"{why} {st.Name} wants {Budgets.Wage(next)} a year{Yrs(yearsOk ? years : wantYears)}.");
    }

    /// <summary>The least he'll ever take against this opening ask, at the years he wants (three rounds down, then 98%).</summary>
    public static long LowestAccepted(long opening) => (long)Math.Ceiling(Round(opening * (1 - GivePerRound * Patience)) * 0.98 / 1_000) * 1_000;

    private static string KeyWord(StaffRole r) => r switch
    {
        StaffRole.AssistantCoach => "Coaching",
        StaffRole.DevelopmentCoach => "Development",
        StaffRole.StrengthCoach => "Fitness",
        StaffRole.Physio => "Medical",
        _ => "Scouting",
    };

    private static long Round(double v) => (long)Math.Round(v / 1_000) * 1_000;
}
