using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>Starting the new season, champions and parachute payments. (Moved out of GameSession.cs; no logic changes.)</summary>
public sealed partial class GameSession
{
    private void StartNewSeason()
    {
        SyncHeadToHead(); // last season's meetings are counted before its schedule goes (#529)
        FoldRivalries(); // W5 (run 246): once per season; a no-op when the offseason already counted it
        NewWindow();
        MarkSeasonStart();
        AgreedFees.Clear(); StarBidsLapsed(_ => true); BidsWindowShut(); // the summer window shuts
        Phase = SessionPhase.Preseason;
        World.EndSummer(League.Season, _sim, League.FreeAgents); // normally already run at the end of free agency
        if (World.FadedGreats.Count > 0) TellUnsignedGreats();
        // D81: the plan set for this season is in force (an older save loaded mid-summer may not have rolled it in), and changes
        // from opening night wait for next season.
        foreach (var t in League.Teams.Concat(World.Clubs)) { var b = t.Money.Business; b.Now = Business.Clamp(b.Next); b.BooksClosed = false; }
        RefreshProPitch(); // CP3: where the graduates signed this summer
        foreach (var (title, body) in World.News) PostWorld(title, body); MaybePostDigest(now: true);
        World.News.Clear(); World.CollegeTitles.Clear();
        bool postGoal = false;
        if (Employed)
        {
            if (Abroad && !InCollege) SummerReport();
            // H80 (run 105): a coach hired this summer already has this season's goal (posted when he took the job); it stands
            // unless the club has since moved league.
            bool setThisSummer = Job.Current is { } cur && cur.Season == League.Season && cur.TeamId == HumanTeam.Id && cur.League == MyLeagueKey;
            if (!setThisSummer)
            {
                if (Job.Current is { ScheduleShift: not 0 } drawn) { drawn.TargetWins -= drawn.ScheduleShift; drawn.ScheduleShift = 0; } // run 192 review
                Job.Current = Jobs.Board.NextExpectations(ContextOf(HumanTeam), HumanTeam, League.Season, Job.Current,
                    MyLeagueKey, MyLevel, Job.Current?.League is { Length: > 0 } was ? LevelOf(was) : 0, PromotionPlayoffFor(HumanTeam), TopLeagueDrops(),
                    tier2Playoff: UsaPyramid.PlaysPromotion(World, League));
                // Run 192: the AD reads the non-conference plan drawn this summer (one win more for buy games, one fewer for power series).
                if (InCollege && World.College is { } plan && plan.ScheduleTargetShift(HumanTeam.Id, League.Season) is var shift and not 0)
                {
                    int before = Job.Current.TargetWins;
                    Job.Current.TargetWins = Math.Max(1, before + shift);
                    Job.Current.ScheduleShift = Job.Current.TargetWins - before;
                }
                postGoal = true;
            }
            else Jobs.Board.MarkWages(Job.Current!, ContextOf(HumanTeam), HumanTeam);   // H583 (run 564): the squad that opens the season
            Job.WarningLevel = 0;
        }
        // N3a (run 326): after a summer tournament walked day by day, the jump starts from the summer's own day.
        FixSummerCallUpAtJump(); // N2 review (run 334): a summer twelve the walk never fixed is fixed before it's played
        var summerDay = SummerFirstDay(); // run 458: the summer's own first day (its clock may have moved to its last step)
        SummerBegan = null;
        NationalJobState.SummerHeldOn = null;
        Today = CareerYearStart();
        RoadOverSummer(summerDay, Today); // run 197: the June camp and the July evaluation period
        if (Today > summerDay) InvitationalDays(summerDay.AddDays(1), Today.AddDays(-1)); // run 392 (I1): replies and fields over the summer
        PlayInternationalOverSummer(summerDay, Today); // run 209 (I2): the World Cup, on its own stream
        HonourNightsOverSummer(); // run 453: the Hall's induction night the jump passed
        if (NationalJobState.CallUp is { Summer: true }) { NationalJobState.CallUp = null; RefreshInternationalMoods(); } // N2: the summer's call-up is over
        // H185 (run 182): next season's goal is dated the day the season starts. The date stands still all summer, so it was
        // dated the day of the Season review ("Expectations for 2027-28" and the review both on May 8) and sorted above it.
        if (postGoal) PostExpectations();
        PlayWorld(Today.AddDays(-1));
        HumanTeam.DepthChart = null;
        if (HumanTeam.Tactic.Own?.Games is { } kept) kept.Depth = null;   // SA1 (run 579): a kept rotation ends with the season too
        Midseason = null;
        BuildSeason();
        SecondGenerationSignings(); // W3 (run 231): sons who joined a team over the summer
        SecondCareerNews(); // W4 (run 243): former players who took a job over the year
        RivalryStarsMoved(); // W5 (run 246): a star of yours now with a club you meet
        var last = League.History.Last();
        if (InCollege && Employed) Post($"Welcome to {League.Season}-{(League.Season + 1) % 100:00}", CollegeSeasonWelcomeBody(), "Board"); // K26 (run 179)
        else
        Post($"Welcome to {League.Season}-{(League.Season + 1) % 100:00}", SeasonWelcomeBody(last), "Board");
        // Money news for your club (critic review, Nov 10): parachute payments and the debt embargo.
        var m = HumanTeam.Money;
        if (Employed && m.Embargo)
        {
            Job.Confidence = Math.Max(0, Job.Confidence - 8);
            Post("Transfer embargo", $"The club's debt (${-m.Balance / 1e6:F1}M) is more than half a season's revenue. The owner has frozen transfer fees until the books recover: free agents only, within the wage budget. The board is watching.", "Board");
        }
        if (Employed && m.Parachute > 0)
            Post("Parachute payment", ParachuteNote(m) + (FirstParachuteYear(m) ? " The relegation wage cut has brought every contract down to the new league's scale (never below half)." : "")
                + " Use the time to bring the payroll down to what this league pays.", "Board");
    }

    /// <summary>The season Welcome outside college. H807 (run 544): out of work, the next game on the schedule is his old club's, and
    /// there is no rotation to review.</summary>
    public string SeasonWelcomeBody(SeasonSummary last) => !Employed
        ? $"{ChampionsLine(last)}Opening night is {OpeningNight:MMM d}. You start the season without a club: open jobs are on the Board page."
        : ChampionsLine(last) + (NextMyGame is { } g ? $"Your first game is on {g.Date:MMM d}." : $"Opening night is {OpeningNight:MMM d}.") + (AssistantRunsGames ? " Your assistant runs the games." : " Review your rotation before the first game.");

    /// <summary>H296 (run 381): the season Welcome's champions are your own league's: the NBA's in the NBA and its pyramid,
    /// your league's abroad (none named before it has finished a season). H669 (run 480): the pyramid's tiers 2-5 name their own
    /// league's champions too (K80), not the NBA's.</summary>
    private string ChampionsLine(SeasonSummary last)
    {
        if (MyLevel != 1 && HumanLeague is { } mine)
            return mine.History.LastOrDefault() is { } c ? $"Last season's {mine.Profile.Name} champions: {c.ChampionName}. " : "";
        return $"Last season's {Hardwood.Core.Names.Brand.Top} champions: {League.TeamById(last.ChampionTeamId).FullName}. ";
    }

    /// <summary>H427 (run 374): the club moved down a league in the summer just gone (parachute money, no season played at this level yet).</summary>
    internal static bool JustWentDown(Team t) => t.Money is { SeasonsAtLevel: 0, ParachuteYears: > 0 };

    /// <summary>The first season of a parachute (an older save's halving one, with no base, by its seasons left).</summary>
    private static bool FirstParachuteYear(ClubFinance m) =>
        m.ParachuteCarried == 0 && (m.ParachuteBase > 0 ? m.ParachuteYear <= 1 : m.ParachuteYears > 1);

    /// <summary>K1 (run 111): this season's parachute in words, with the schedule ahead.</summary>
    public static string ParachuteNote(ClubFinance m)
    {
        if (m.Parachute <= 0) return "";
        string ahead;
        if (m.ParachuteBase <= 0) ahead = m.ParachuteYears > 1 ? "it halves next season, then stops" : "the last one";
        else
        {
            var next = Enumerable.Range(m.ParachuteYear, Math.Max(0, m.ParachuteYears - 1))
                .Select(y => Budgets.Money((long)Math.Round(m.ParachuteBase * Budgets.ParachuteShares[Math.Min(y, Budgets.ParachuteShares.Length - 1)] / 100_000) * 100_000)).ToList();
            ahead = next.Count == 0 ? "the last one" : $"then {string.Join(", then ", next)}, then it stops";
        }
        return $"After relegation the league pays a parachute of {Budgets.Money(m.Parachute)} this season ({ahead}), a share of the media money of the league the club left."
            + (m.ParachuteCarried > 0 ? " It is still the parachute from the first relegation: a second drop doesn't add one." : "")
            + " It stops if the club goes straight back up.";
    }
}
