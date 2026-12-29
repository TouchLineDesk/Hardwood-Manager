using System.Globalization;
using System.Text.Json.Serialization;
using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>Where a program's new arena has got to (the number is saved).</summary>
public enum ArenaStage { Saving = 0, Building = 1, Open = 2 }

/// <summary>Run 575: a program's brand-new arena, kept with its books (<see cref="ProgramBooks.NewArena"/>, optional: none until its coach starts saving for one).</summary>
public sealed class CollegeArena
{
    public ArenaStage Stage { get; set; }
    /// <summary>The day the saving began, the day ground was broken and the day it opened.</summary>
    public DateOnly Since { get; set; }
    public DateOnly? Ground { get; set; }
    public DateOnly? Opened { get; set; }
    /// <summary>Summers' payments made, of <see cref="NewArena.Payments"/>, and summers the opening has slipped.</summary>
    public int Paid { get; set; }
    public int Slipped { get; set; }
    /// <summary>The last summer's reckoning, and whether it stopped the work for the year.</summary>
    public DateOnly? Reckoned { get; set; }
    public bool Stopped { get; set; }
    /// <summary>The seats it was drawn with when ground was broken, and those of the gym it replaced.</summary>
    public int Seats { get; set; }
    public int OldSeats { get; set; }
    /// <summary>What its coach had called the old gym ("": nothing, so it goes by its real name). The name stays with that building.</summary>
    public string OldName { get; set; } = "";
    /// <summary>The first season played in it (0: not open yet), and whether the story of its opening night has been told.</summary>
    public int FirstSeason { get; set; }
    public bool Told { get; set; }
}

/// <summary>One thing a program needs before its boosters back a new arena, and how it stands.</summary>
public sealed record ArenaNeed(string What, string Now, bool Met);

/// <summary>What <see cref="NewArena.Advise"/> says of the choice today: "Good", "OK" or "Poor" (as on the match screen) and why.</summary>
public sealed record ArenaAdvice(string Word, string Why);

/// <summary>
/// Run 575 (Danny, `danny-college-arena-dec24`): a college program may build a brand-new arena with its boosters' money, late in a career.
/// It saves first (the whole fund is pledged, and he can stop and have it back), then breaks ground, and pays a third each summer for three summers.
/// A summer the boosters are angry or the fund is short, the opening slips a year; it is never lost. No random draw anywhere.
/// </summary>
public static class NewArena
{
    /// <summary>The price, paid in <see cref="Payments"/> equal parts, and what the fund must hold before ground is broken: two of the three.</summary>
    public const long Price = 22_500_000, Payment = Price / Payments, GroundFund = 2 * Payment;
    public const int Payments = 3;
    /// <summary>What a program needs: the best level of its own arena, winning seasons and a March Madness bid among the last <see cref="LookBack"/>.</summary>
    public const int NeedLevel = 5, NeedWinning = 3, NeedBids = 1, LookBack = 5;
    /// <summary>Under this the boosters are angry (<see cref="ProgramBuilding.Mood"/>): no ground is broken and no summer's work is done.</summary>
    public const double Sour = 30;
    /// <summary>Recruiting appeal for good, about an arena level's worth, and as much again in the season it opens.</summary>
    public const double Appeal = ProgramBuilding.ArenaAppeal, OpeningAppeal = ProgramBuilding.ArenaAppeal;
    /// <summary>A new building is quieter at first: points off the home court in its first season and its second.</summary>
    public const double FirstSeasonHush = 0.5, SecondSeasonHush = 0.2;
    public const double SeatsGrow = 1.25; public const int SeatsMost = 24_000;

    public static CollegeArena? Of(Team t) => t.Money.Program.NewArena;
    public static bool IsOpen(Team t) => Of(t) is { Stage: ArenaStage.Open };

    /// <summary>A quarter more seats than now, up to <see cref="SeatsMost"/>; never fewer than now.</summary>
    public static int SeatsFor(int now) => Math.Max(now, Math.Min(SeatsMost, (int)Math.Round(now * SeatsGrow / 100) * 100));

    /// <summary>The part of the fund the arena has a claim on: all of it while the program saves, the payments still to come while it is built.</summary>
    public static long Pledged(ProgramBooks b) => b.NewArena switch
    {
        { Stage: ArenaStage.Saving } => b.Fund,
        { Stage: ArenaStage.Building } a => Math.Min(b.Fund, (Payments - a.Paid) * Payment),
        _ => 0,
    };
    /// <summary>What the fund has for anything else.</summary>
    public static long Spare(ProgramBooks b) => b.Fund - Pledged(b);

    /// <summary>Why the arena's pledge stands in the way of spending <paramref name="cost"/> on something else; null when it doesn't.</summary>
    public static string? Holds(ProgramBooks b, long cost) => b.Fund < cost || Spare(b) >= cost ? null
        : b.NewArena!.Stage == ArenaStage.Saving ? "The booster fund is pledged to the new arena. Stop saving for it to spend the money elsewhere."
        : $"The new arena still needs {ProgramBuilding.Money((Payments - b.NewArena.Paid) * Payment)} of the booster fund.";

    /// <summary>The recruiting appeal it adds in a season: nothing until it is open.</summary>
    public static double AppealOf(Team t, int season) => Of(t) is not { Stage: ArenaStage.Open } a ? 0 : Appeal + (season == a.FirstSeason ? OpeningAppeal : 0);

    /// <summary>The points its home court is short of in a season (<see cref="CollegeWorld.HomeCourtPoints"/>).</summary>
    public static double Hush(Team t, int season) => Of(t) is not { Stage: ArenaStage.Open } a ? 0 : (season - a.FirstSeason) switch { 0 => FirstSeasonHush, 1 => SecondSeasonHush, _ => 0 };

    /// <summary>What it takes, and how the program stands. The seasons are the save's own records. H972 (run 578): this one counts from the day its bid or its winning
    /// record is certain, and while the save is younger than <see cref="LookBack"/> seasons the page says since when they are counted.</summary>
    public static List<ArenaNeed> Needs(CollegeWorld c, Team t)
    {
        int level = CampusRead.LevelsOf(c, t).Arena, now = c.Season.Year;
        var past = c.Awards.Where(a => a.Year != now).Select(a => (a.Year, R: a.Records.GetValueOrDefault(t.Id))).Where(x => x.R is { Length: >= 3 }).ToList();
        var (w, l) = c.Record(t.Id); bool done = c.Season.ChampionId != null, bid = c.Season.Selected && c.Season.Seeds.ContainsKey(t.Id);
        // (A bye has no game on the schedule yet, so its tournament counts until it is out of it or it is decided.)
        bool inCup = !c.Season.Selected && !c.GamesOf(t.Id).Any(g => g.Stage == "Conference tournament" && g.Played && g.WinnerId != t.Id);
        // What it can still lose: every game on its schedule, then one in its conference tournament and one in March (or the NIT), if they are still to come.
        int left = done ? 0 : c.GamesOf(t.Id).Count(g => !g.Played) + (inCup ? 1 : 0) + (c.Season.Selected ? 0 : 1);
        // The last five seasons with this one, once it counts, or the five before it.
        int Count(bool counts, Func<int[], bool> met) => Math.Max(past.Count(x => x.Year >= now - LookBack && met(x.R!)), (counts ? 1 : 0) + past.Count(x => x.Year > now - LookBack && met(x.R!)));
        int winning = done ? (w > l ? 1 : 0) + past.Count(x => x.Year > now - LookBack && x.R![0] > x.R[1]) : Count(w > l + left, r => r[0] > r[1]);
        int bids = done ? (bid ? 1 : 0) + past.Count(x => x.Year > now - LookBack && x.R![2] >= 0) : Count(bid, r => r[2] >= 0);
        int first = past.Select(x => x.Year).Append(now).Min();
        string since = first > now - LookBack ? $" since {CollegeAwards.SeasonText(first)}" : "";
        return new()
        {
            new($"Arena level {NeedLevel}", $"level {level}", level >= NeedLevel),
            new($"{NeedWinning} winning seasons in the last {LookBack}", $"{winning}{since}", winning >= NeedWinning),
            new($"A March Madness bid in the last {LookBack}", $"{bids}{since}", bids >= NeedBids),
        };
    }

    /// <summary>Why the program can't start saving for one (null: it can).</summary>
    public static string? SaveBlocked(CollegeWorld c, Team t)
    {
        if (Of(t) is { } a) return a.Stage switch { ArenaStage.Saving => "The program is already saving for it.", ArenaStage.Building => "It is already being built.", _ => "The new arena is open." };
        return Needs(c, t).Where(n => !n.Met).ToList() is { Count: > 0 } miss ? "The boosters want to see more first: " + string.Join("; ", miss.Select(n => $"{Lower(n.What)} (now {n.Now})")) + "." : null;
    }

    public static string StartSaving(CollegeWorld c, Team t, DateOnly today)
    {
        if (SaveBlocked(c, t) is { } why) return why;
        var b = t.Money.Program; b.NewArena = new CollegeArena { Since = today };
        return $"The boosters are saving for a new arena. The {ProgramBuilding.Money(b.Fund)} in the fund is pledged to it, and so is every summer gift until you stop or break ground.";
    }

    /// <summary>The way out while nothing has been built: the fund is whole again.</summary>
    public static string StopSaving(Team t)
    {
        var b = t.Money.Program;
        if (b.NewArena is not { Stage: ArenaStage.Saving }) return "Ground is broken: there is no way back now.";
        b.NewArena = null;
        return $"The program stopped saving for a new arena. The {ProgramBuilding.Money(b.Fund)} in the booster fund is free again.";
    }

    /// <summary>Why ground can't be broken today (null: it can).</summary>
    public static string? GroundBlocked(Team t)
    {
        var b = t.Money.Program;
        if (b.NewArena is not { Stage: ArenaStage.Saving }) return b.NewArena == null ? "Start saving for it first." : "Ground is already broken.";
        if (b.Fund < GroundFund) return $"Ground breaks at {ProgramBuilding.Money(GroundFund)}; the fund has {ProgramBuilding.Money(b.Fund)}.";
        return b.Boosters < Sour ? "The boosters are angry. They won't break ground until their mood is better." : null;
    }

    public static string BreakGround(Team t, DateOnly today)
    {
        if (GroundBlocked(t) is { } why) return why;
        var a = t.Money.Program.NewArena!; a.Stage = ArenaStage.Building; a.Ground = today; a.Seats = SeatsFor(t.ArenaCapacity);
        return $"Ground is broken on a new arena with {N(a.Seats)} seats. The fund pays {ProgramBuilding.Money(Payment)} a summer, three times, and it opens when the third is paid.";
    }

    /// <summary>
    /// The arena's part of the summer, after the boosters' gift: a payment and a year's work, or a year lost when they are angry or the fund is short; the third payment opens it. The lines go in the boosters' letter.
    /// <paramref name="coached"/> false: a program the coach has left finishes what was begun with its own money, and one that was only saving stops.
    /// </summary>
    internal static List<string> Summer(Team t, int season, bool coached)
    {
        var lines = new List<string>(); var b = t.Money.Program;
        if (b.NewArena is not { } a || a.Stage == ArenaStage.Open) return lines;
        if (a.Stage == ArenaStage.Saving)
        {
            if (!coached) b.NewArena = null;
            else lines.Add(b.Fund >= GroundFund ? "The fund holds enough to break ground on the new arena." : $"The new arena needs {ProgramBuilding.Money(GroundFund - b.Fund)} more before ground is broken.");
            return lines;
        }
        bool angry = coached && b.Boosters < Sour, brokeNow = coached && b.Fund < Payment;
        a.Reckoned = CollegeWorld.SummerAfter(season); a.Stopped = angry || brokeNow;
        if (a.Stopped)
        {
            a.Slipped++;
            lines.Add((angry ? "The boosters are angry, so work on the new arena stopped for the year." : $"The fund couldn't meet the new arena's {ProgramBuilding.Money(Payment)}, so work stopped for the year.") + $" It opens in {OpensIn(season, a)} at the earliest.");
            return lines;
        }
        if (coached) b.Fund -= Payment;
        a.Paid++;
        if (a.Paid < Payments) { lines.Add($"The new arena took {ProgramBuilding.Money(Payment)}, payment {a.Paid} of {Payments}; it opens in {OpensIn(season, a)} at the earliest."); return lines; }
        a.Stage = ArenaStage.Open; a.Opened = CollegeWorld.SummerAfter(season); a.FirstSeason = season + 1; a.OldSeats = t.ArenaCapacity;
        if (b.Look is { Arena.Length: > 0 } look) { a.OldName = look.Arena; look = look with { Arena = "" }; b.Look = look == CampusLook.Plain ? null : look; }
        t.ArenaCapacity = Math.Max(t.ArenaCapacity, a.Seats); a.Seats = t.ArenaCapacity;
        lines.Add($"The new arena is finished: {CollegeWorld.ArenaInWords(t) ?? $"{t.City} Arena"}, {N(a.Seats)} seats. The first home game of the season opens it.");
        return lines;
    }

    /// <summary>The year it opens if every summer from here is paid for, read once <paramref name="season"/>'s summer is over.</summary>
    private static int OpensIn(int season, CollegeArena a) => season + 1 + Payments - a.Paid;
    /// <summary>
    /// How it goes from today if every summer brings today's gift: the year it opens (<paramref name="nextSummer"/> is the year of the next summer still to come), the summers of saving before ground breaks, and the summers the opening slips because the fund
    /// can't meet a payment. Anger isn't guessed at.
    /// </summary>
    public static (int Opens, int Saving, int Slips) Forecast(CollegeWorld c, Team t, int nextSummer)
    {
        double prestige = c.Prestige.GetValueOrDefault(t.Id, 50); long gift = ProgramBuilding.Gift(prestige, ProgramBuilding.BoostersOf(t, prestige)), fund = ProgramBuilding.FundOf(t, prestige);
        int saving = 0, slips = 0, paid = 0, year = nextSummer;
        if (Of(t) is { Stage: ArenaStage.Building } a) paid = a.Paid; else for (; fund < GroundFund; year++) { fund += gift; saving++; }
        // (A gift is never under $0.2M, so both loops end.)
        for (; ; year++) { fund += gift; if (fund < Payment) { slips++; continue; } fund -= Payment; if (++paid >= Payments) return (year, saving, slips); }
    }
    public static int OpensBy(CollegeWorld c, Team t, int nextSummer) => Forecast(c, t, nextSummer).Opens;

    /// <summary>The home court it would have once it has settled, against today's.</summary>
    public static (double Now, double First, double Settled) HomeCourt(CollegeWorld c, Team t)
    {
        double now = c.HomeCourtPoints(t.Id), settled = c.HomeCourtPoints(t.Id, SeatsFor(t.ArenaCapacity)); return (now, Math.Round(settled - FirstSeasonHush, 1), settled);
    }

    /// <summary>
    /// Is it smart now? Only from what the rules do: a practice gym level is worth more for its price than the arena's appeal while one is left to build; restless boosters give less and can stop the work; seats nobody fills give a small home-court edge at most.
    /// </summary>
    public static ArenaAdvice Advise(CollegeWorld c, Team t)
    {
        var b = t.Money.Program; double fill = c.CampusFill(t, 0), prestige = c.Prestige.GetValueOrDefault(t.Id, 50), mood = ProgramBuilding.BoostersOf(t, prestige); int gym = CampusRead.LevelsOf(c, t).Gym, built = gym + (b.Pending == FacilityKind.Practice ? 1 : 0); var (_, wait, slips) = Forecast(c, t, 0); long cost = ProgramBuilding.Cost(FacilityKind.Practice, gym);
        if (mood < Sour) return new("Poor", "The boosters are angry: they give little, and they won't pay for a summer's work. Win them back first.");
        string best = gym < 5 ? "will be at its best next summer" : "is at its best", late = slips == 0 ? "" : $" At today's gifts the opening would slip {(slips == 1 ? "a year" : $"{slips} years")} as well.";
        if (built < 5) return new("Poor", $"The practice gym is at level {gym}. The next level costs {ProgramBuilding.Money(cost)} and makes your players grow faster; a new arena doesn't.");
        if (mood < 45) return new("OK", $"The practice gym {best}, but the boosters are restless and give {ProgramBuilding.Money(ProgramBuilding.Gift(prestige, mood))} a summer. A bad season or two and the work stops for a year." + late);
        if (wait > 5) return new("OK", $"The practice gym {best}, but at today's gifts it takes about {wait} summers just to break ground." + late);
        if (slips > 0) return new("OK", $"The practice gym {best}, but gifts of {ProgramBuilding.Money(ProgramBuilding.Gift(prestige, mood))} a summer don't keep up with the payments: the opening would slip {(slips == 1 ? "a year" : $"{slips} years")}.");
        if (fill < .65) return new("OK", $"The practice gym {best}, but an ordinary night is {fill * 100:0}% full: the extra seats would stay empty.");
        return new("Good", $"The gym {best}, the boosters are {ProgramBuilding.Mood(mood)} and an ordinary night is {fill * 100:0}% full. Nothing else you can build brings more recruits.");
    }

    /// <summary>How much of it stands on a day, 0 to 1: a start's worth when ground is broken, then a summer's work at a time and the calendar between; it waits where it is when a summer slips.</summary>
    public static double ProgressOn(CollegeArena a, DateOnly day)
    {
        if (a.Ground is not { } g || day < g) return 0;
        if (a.Opened is { } o) return day >= o ? 1 : Math.Clamp(.08 + .87 * (day.DayNumber - g.DayNumber) / Math.Max(1.0, o.DayNumber - g.DayNumber), .08, .95);
        // The year since the last reckoning (or the ground-breaking) is a third of the work at most; a year lost leaves it where it was.
        double part = a.Stopped ? 1 : Math.Clamp((day.DayNumber - (a.Reckoned ?? g).DayNumber) / 365.0, 0, 1);
        return Math.Clamp(.08 + .87 * (a.Paid + part) / Payments, .08, .95);
    }

    private static string N(int v) => v.ToString("N0", CultureInfo.InvariantCulture);
    private static string Lower(string s) => s.StartsWith("Arena", StringComparison.Ordinal) || s.StartsWith("A ", StringComparison.Ordinal) ? char.ToLowerInvariant(s[0]) + s[1..] : s;
}

public sealed partial class CollegeWorld
{
    /// <summary>The first game on its own floor of a program's first season in its new arena: a full house, whoever comes.</summary>
    public bool IsOpeningNight(CollegeGame g) => Program(g.HomeId) is { } t && OpeningNight(t) == g;

    /// <summary>That game, this season, or null.</summary>
    public CollegeGame? OpeningNight(Team t) => College.NewArena.Of(t) is { Stage: ArenaStage.Open } a && a.FirstSeason == Season.Year
        ? GamesOf(t.Id).Where(g => g.HomeId == t.Id && !g.IsNeutral()).MinBy(g => g.Date) : null;
}
