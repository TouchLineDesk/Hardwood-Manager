using Hardwood.Core.College;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>CS7 part 1 (run 170, K19): the college program's boosters and the facilities they pay for.</summary>
public sealed partial class GameSession
{
    /// <summary>A college head coach builds his program (a pro club has Facilities and the match-day business).</summary>
    public bool HasProgramBuilding => Employed && InCollege && World.College != null;

    /// <summary>Your program's books, seeded from its prestige the first time they're used.</summary>
    public ProgramBooks MyProgramBooks => ProgramBuilding.Ensure(HumanTeam, World.College!.Prestige.GetValueOrDefault(HumanTeam.Id, 50));

    /// <summary>A project opens at once when no game of the season is being played: before the first game, or after the
    /// national final. Mid-season it's built through the year and opens next summer.</summary>
    public bool ProgramBuildsNow => World.College is { } c && (!c.Season.Games.Any(g => g.Played) || c.Season.ChampionId != null);

    /// <summary>Pay for the next level of a facility from the booster fund. Returns a line for the page.</summary>
    public string BuildProgramFacility(FacilityKind k)
    {
        if (!HasProgramBuilding) return "Only a college program builds with booster money.";
        _ = MyProgramBooks;
        string line = ProgramBuilding.Build(HumanTeam, k, ProgramBuildsNow);
        SaveNow();
        return line;
    }

    // --- run 575: a brand-new arena (College/NewCollegeArena.cs) ---------------------------------

    /// <summary>The year of the next summer that pays for building: this season's, or the one after once its books are closed.</summary>
    public int NextProgramSummer => World.College is { } c ? c.Season.Year + (World.SummerStarted == c.Season.Year + 1 ? 2 : 1) : Today.Year;

    /// <summary>Pledge the booster fund to a new arena, or stop and have it back. Returns a line for the page.</summary>
    public string SaveForNewArena(bool save) => ArenaStep(t => save ? NewArena.StartSaving(World.College!, t, Today) : NewArena.StopSaving(t));

    /// <summary>Break ground on it: there is no way back after this.</summary>
    public string BreakGroundOnArena() => ArenaStep(t => NewArena.BreakGround(t, Today));

    private string ArenaStep(Func<Team, string> step)
    {
        if (!HasProgramBuilding) return "Only a college program builds with booster money.";
        _ = MyProgramBooks;
        string line = step(HumanTeam);
        SaveNow();
        return line;
    }

    /// <summary>The story of the first night in the new building, the evening it is played. Told once.</summary>
    private void ArenaOpeningNight(CollegeWorld c)
    {
        var t = HumanTeam;
        if (NewArena.Of(t) is not { Stage: ArenaStage.Open, Told: false } a || c.OpeningNight(t) is not { Played: true } g || g.Date > Today) return;
        a.Told = true;
        if (g.Date < Today) return;   // hired since: that night was somebody else's
        bool won = g.WinnerId == t.Id; var opp = c.Program(g.AwayId);
        string arena = CollegeWorld.ArenaInWords(t) ?? $"{t.City} Arena", score = $"{Math.Max(g.HomePts ?? 0, g.AwayPts ?? 0)}-{Math.Min(g.HomePts ?? 0, g.AwayPts ?? 0)}";
        var seniors = c.FinalYear(t);
        Post($"Opening night at {arena}: {(won ? "a win" : "a loss")} to start",
            $"All {t.ArenaCapacity.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} seats were full for the first game in the new building, and {(won ? $"we beat {opp?.TheFullName ?? "the visitors"} {score}" : $"{opp?.TheFullName ?? "the visitors"} spoiled it, {score}")}. "
            + (seniors.Count > 0 ? $"{(seniors.Count == 1 ? "The one player who" : "The seniors, who")} played {(seniors.Count == 1 ? "his" : "their")} first games in the old gym{(seniors.Count == 1 ? "" : ",")} walked out first." : "")
            + $"\n\nThis season every recruit rates the program +{NewArena.Appeal + NewArena.OpeningAppeal:0} for it; after that, +{NewArena.Appeal:0} for good. The home court is {NewArena.FirstSeasonHush:0.0} points quieter this season while the crowd settles in.", "Board");
    }

    /// <summary>The summer's booster message (posted with graduation and enrollment).</summary>
    private void BoostersSummerNote()
    {
        if (!HasProgramBuilding) return;
        var b = MyProgramBooks;
        if (b.LastLines.Count == 0) return;
        bool opened = NewArena.Of(HumanTeam) is { Stage: ArenaStage.Open } a && a.FirstSeason == World.College!.Season.Year + 1;
        Post($"Boosters: {ProgramBuilding.Mood(b.Boosters)}, {ProgramBuilding.Money(b.LastGift)} for the program" + (opened ? ", and the new arena is finished" : ""),
            string.Join(" ", b.LastLines)
            + (NewArena.Of(HumanTeam) is { Stage: not ArenaStage.Open } ? "\n\nThe fund is pledged to the new arena: the Program page has the plan." : "\n\nSpend the booster fund on the Program page: a better arena and practice gym make the program more appealing to recruits, and the gym helps your players grow."), "Board");
    }
}
