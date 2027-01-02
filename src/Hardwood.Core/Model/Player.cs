namespace Hardwood.Core.Model;

public enum Position { PG, SG, SF, PF, C }

/// <summary>Hidden personality and consistency traits, 1–20.</summary>
public sealed class HiddenTraits
{
    public int Professionalism { get; set; } = 10;
    public int Ambition { get; set; } = 10;
    public int Loyalty { get; set; } = 10;
    public int Temperament { get; set; } = 10;
    public int Pressure { get; set; } = 10;
    public int Adaptability { get; set; } = 10;
    public int Consistency { get; set; } = 10;
    public int BigGames { get; set; } = 10;
    public int InjuryProneness { get; set; } = 10;
    public int Ego { get; set; } = 10;
}

/// <summary>Shot-diet and behaviour tendencies, 0–100.</summary>
public sealed class Tendencies
{
    public int ThreePointRate { get; set; } = 35;
    public int DriveRate { get; set; } = 30;
    public int PostUpRate { get; set; } = 10;
    public int IsolationRate { get; set; } = 15;
    public int PassFirst { get; set; } = 50;
    public int CrashGlass { get; set; } = 40;
    public int GambleSteals { get; set; } = 30;
    /// <summary>D100 (run 565): how readily he shoots for a man of his ratings and role, in percent (100 = as they suggest). A real player's is set from
    /// his real shots (<c>RealPlayers.ShapeShots</c>), so a role player given a starter's minutes keeps his own rate. It is a habit, so it stays as
    /// he grows: better ratings still bring more shots (a fading star's rises a little: <c>DevelopmentEngine.KeepShots</c>). Made-up players, and everyone in a save from before it, have 100.</summary>
    public int ShotHabit { get; set; } = NormalShotHabit;
    public const int NormalShotHabit = 100;
}

public sealed class Player
{
    public int Id { get; init; }
    public required string FirstName { get; init; }
    /// <summary>Settable since W3 (run 231): a son found in a new class takes his father's surname.</summary>
    public required string LastName { get; set; }
    public string Name => $"{FirstName} {LastName}";

    public DateOnly BirthDate { get; init; }
    public string Nationality { get; init; } = "USA";
    /// <summary>Appearance group; picks the portrait face folder.</summary>
    public Ethnicity Ethnicity { get; set; } = Ethnicity.African;
    /// <summary>Portrait face, relative to the face pack root (e.g. "African/African123.png"); chosen once, never re-picked. Null until assigned.</summary>
    public string? FaceFile { get; set; }

    /// <summary>Draft the player entered the league through; null if undrafted or generated already in the league.</summary>
    public DraftRecord? Draft { get; set; }
    /// <summary>NABL team holding this player's draft rights while he plays abroad ("stashed"); null otherwise.</summary>
    public int? DraftRightsTeamId { get; set; }

    /// <summary>Height in centimetres.</summary>
    public int HeightCm { get; init; }
    /// <summary>Wingspan in centimetres.</summary>
    public int WingspanCm { get; init; }
    public int WeightKg { get; init; }

    public Position PrimaryPosition { get; set; }
    public Position? SecondaryPosition { get; set; }

    /// <summary>Current Ability 1–200.</summary>
    public int CurrentAbility { get; set; }
    /// <summary>Potential Ability 1–200.</summary>
    public int PotentialAbility { get; set; }

    public AttributeSet Attributes { get; init; } = new();
    public HiddenTraits Hidden { get; init; } = new();
    public Tendencies Tendencies { get; init; } = new();

    public int? TeamId { get; set; }
    public Contract? Contract { get; set; }

    /// <summary>First season (start year) the player was eligible as a rookie; null for players generated already in the league.</summary>
    public int? RookieSeason { get; set; }

    /// <summary>Happiness 0-100 (60 = content). Moves weekly toward what his situation warrants; see People.PeopleEngine.</summary>
    public double Morale { get; set; } = 60;
    /// <summary>Consecutive weekly checks spent very unhappy (feeds trade requests).</summary>
    public int UnhappyWeeks { get; set; }
    /// <summary>He has asked to be traded.</summary>
    public bool TradeRequested { get; set; }
    /// <summary>K37 A (run 442): how far this unhappy spell's complaint has gone: 0 none, 1 raised with you (once), 2 escalated
    /// (once: to the dressing room in college, a request to leave in the pros). Cleared when the spell ends.</summary>
    public int ComplaintStage { get; set; }
    /// <summary>K37 A (run 442): the day the complaint reached its current stage.</summary>
    public DateOnly? ComplaintDate { get; set; }
    /// <summary>Last time his coach spoke to him one-on-one (talks have a cooldown).</summary>
    public DateOnly? LastTalk { get; set; }
    /// <summary>Run 276: when a team leader last had a word with him (once in <see cref="Hardwood.Core.Season.GameSession.LeaderCooldownDays"/>).</summary>
    public DateOnly? LastLeaderTalk { get; set; }
    /// <summary>After a broken promise he won't believe another until this date.</summary>
    public DateOnly? DistrustUntil { get; set; }
    /// <summary>A lasting lift to his mood after something resolved (he accepted his role, a talk landed, a promise was kept), until <see cref="BoostUntil"/>.</summary>
    public double MoodBoost { get; set; }
    public DateOnly? BoostUntil { get; set; }
    /// <summary>Why the boost exists, shown among his mood factors.</summary>
    public string? BoostReason { get; set; }
    /// <summary>K78 (run 612): what being open to offers does to his mood (0 when he isn't). Filled from the session's listings, not saved on him.</summary>
    public double ForSaleMood { get; set; }
    /// <summary>I5 (run 213): the latest summer's international line (picked, a medal, left out), re-derived from the saved
    /// tournaments by the session; never saved itself.</summary>
    public global::Hardwood.Core.International.InternationalMood? International { get; set; }

    /// <summary>S3 (run 504): his tiredness right after his last game (<see cref="Engine.Tiredness"/>), and that game's date.
    /// Recovery is worked out from the date; saved in the people store (older saves: everyone fresh).</summary>
    public double Tired { get; set; }
    public DateOnly? TiredOn { get; set; }
    /// <summary>S3 (run 504): what he carried into that last game (so the same day asked again reads the same).</summary>
    public double TiredTip { get; set; }

    /// <summary>K110 B (run 581): this season's growth so far, or null (<see cref="Season.MonthlyGrowth"/>).</summary>
    public Season.GrowthYear? Growth { get; set; }

    public Injury? Injury { get; set; }
    public List<Injury> InjuryHistory { get; } = new();
    public bool IsAvailable(DateOnly on) => !IsHurt(on) && !IsIneligible(on);
    /// <summary>Out injured (the injury still keeps him off the floor).</summary>
    public bool IsHurt(DateOnly on) => Injury != null && Injury.IsOut(on);
    /// <summary>CS7 part 2c (run 175): academically ineligible until this day (kept in the program's books, <c>ProgramBooks.Ineligible</c>,
    /// and copied here when the career loads or the grades come out).</summary>
    public DateOnly? IneligibleUntil { get; set; }
    public bool IsIneligible(DateOnly on) => IneligibleUntil is { } u && on < u;

    /// <summary>Run 471 (USA depth plan, S2's window half): away with a national team for a FIBA window, from this day…</summary>
    public DateOnly? AwayFrom { get; set; }
    /// <summary>… to this day (his nation's last game of the window), inclusive. Copied from the saved
    /// <c>InternationalHistory.Duty</c> on load and when the window's twelves are named; never saved on the player.</summary>
    public DateOnly? AwayUntil { get; set; }
    /// <summary>The club he's away from (a national side never loses him: its id differs).</summary>
    public int? AwayClubId { get; set; }
    /// <summary>The nation he's with ("Serbia").</summary>
    public string? AwayWith { get; set; }
    /// <summary>Run 471: away from <paramref name="club"/> on national duty that day (outside the NBA, whose clubs keep their
    /// players, K42). The national side itself still has him; a club that signs him mid-window doesn't (review: he's still with
    /// his nation).</summary>
    public bool IsAwayFrom(Team club, DateOnly on) => club.Division != NationalSideDivision && IsAway(on);
    /// <summary>The division every national side carries (<c>NationalTeam.Side</c>).</summary>
    public const string NationalSideDivision = "FIBA";
    /// <summary>Away on national duty that day, from whichever club.</summary>
    public bool IsAway(DateOnly on) => AwayClubId != null && AwayFrom is { } f && AwayUntil is { } u && on >= f && on <= u;
    /// <summary>Run 471: he can play for <paramref name="team"/> that day: fit, eligible, and not away with his nation.</summary>
    public bool PlaysFor(Team team, DateOnly on) => IsAvailable(on) && !IsAwayFrom(team, on);

    /// <summary>Why he can't play, short ("Out 12d", "Ineligible 40d", "Away to Nov 30"), or "" when he can.</summary>
    public string OutShort(DateOnly on) =>
        IsHurt(on) ? $"Out {Injury!.DaysOut(on)}d" : IsIneligible(on) ? $"Ineligible {IneligibleUntil!.Value.DayNumber - on.DayNumber}d"
        : IsAway(on) ? $"Away to {AwayUntil:MMM d}" : "";

    public int Age(DateOnly on)
    {
        var age = on.Year - BirthDate.Year;
        if (on < BirthDate.AddYears(age)) age--;
        return age;
    }

    /// <summary>A rough overall rating (1–20): one sum of the ratings for every position. Who plays goes by <see cref="CurrentAbility"/>
    /// (H998, run 588: <c>Lineups.BestFirst</c>); this only parts two equals, and the drawn match reads it for who looks like the star.</summary>
    public double Overall => Attributes.Average(AttrGroup.Shooting) * 0.28
                           + Attributes.Average(AttrGroup.Playmaking) * 0.17
                           + Attributes.Average(AttrGroup.Defense) * 0.25
                           + Attributes.Average(AttrGroup.Mental) * 0.15
                           + Attributes.Average(AttrGroup.Physical) * 0.15;

    public override string ToString() => $"{Name} ({PrimaryPosition}, {HeightCm}cm, CA {CurrentAbility}/{PotentialAbility})";
}

/// <summary>Draft year (the summer it happened), round and overall pick.</summary>
public sealed record DraftRecord(int Year, int Round, int Pick);

public sealed class Contract
{
    public int Years { get; set; }
    /// <summary>Annual salary in dollars.</summary>
    public long Salary { get; set; }
    public int StartSeason { get; set; }
    public bool TeamOption { get; set; }
    public bool PlayerOption { get; set; }
    /// <summary>Overseas contracts: the buyout an NABL team (plus the player) must pay to sign him before it ends. 0 = none.</summary>
    public long Buyout { get; set; }
    /// <summary>K1 (run 111, Danny's Nov 17 decision): a relegation release clause. If his club goes down he may leave on a
    /// free at the start of the summer's free agency (<see cref="World.UsaPyramid.UseReleaseClauses"/>). Mostly the very best
    /// players ask for one (<see cref="Season.ContractMarket.AsksForReleaseClause"/>). Saved from format 13.</summary>
    public bool RelegationRelease { get; set; }
}
