using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// The career path (Danny, chat, Nov 15, #651; run 61): resign; jobs and offers while you're in work (bigger clubs and
/// programs approach a coach who beats expectations, by reputation); applying for a step up without leaving; and college
/// and pro jobs both ways (a college coach can go to the NBA or the G League, a pro coach to a college program).
///
/// Everything here draws from its own random stream (<see cref="CareerRng"/>), never the session's, so a career that
/// never moves plays exactly as before (Danny's roadmap principle: seeded results stay reproducible, #595).
/// </summary>
public sealed partial class GameSession
{
    /// <summary>How much more prestigious a job must be than yours for it to count as a step up.</summary>
    public const double StepUpMargin = 3;
    /// <summary>The most offers one summer brings.</summary>
    public const int MaxApproaches = 2;
    /// <summary>A college opening reaches you only if the program would seriously consider you (else 30+ a summer).</summary>
    public const double CollegeInterestFloor = 0.1;

    /// <summary>H307 (run 381): an opening the summer message lists must give you at least this chance of being hired.</summary>
    public const double JobNoticeFloor = 0.1;
    /// <summary>The most step-up openings shown to a coach in work at once (a summer's carousel opened 80 for a weak NBA coach).</summary>
    public const int MaxOpenings = 8;
    /// <summary>Of those, the most from college programs.</summary>
    public const int MaxCollegeOpenings = 4;

    /// <summary>The career path's own random numbers: a stream per day (and salt), independent of the session's.</summary>
    private Rng CareerRng(int salt = 0) =>
        new(Seed ^ 0xC0AC4E5A11D3B7F1UL ^ ((ulong)(uint)Today.DayNumber * 0xBF58476D1CE4E5B9UL) ^ ((ulong)(uint)salt * 0x9E3779B97F4A7C15UL));

    /// <summary>A club's standing as a job (the board's hiring bar), in its own league's terms.</summary>
    public double JobPrestige(Team t) => Board.Prestige(ContextOf(t), t);

    /// <summary>H167 (run 144, #933): what a recently sacked college coach's chance at a pro club is scaled by while his
    /// reputation is low. Pro clubs look for coaches who have won; a college coach sacked this season is a long shot until
    /// he has rebuilt his name (Providence, sacked at 12-19 with reputation 24, coached Riga the same week).</summary>
    public const double SackedCollegeCoachProFactor = 0.2;

    /// <summary>H167: below this reputation a recently sacked college coach is a long shot for a pro head job.</summary>
    public const double SackedCollegeCoachProReputation = 50;

    /// <summary>
    /// The chance a club hires you (<see cref="Board.HireChance(Coach, LeagueContext, Team)"/>), with H167's rule (#933): out of
    /// work after a sacking at a college program this season, a pro club takes you only rarely unless your reputation is high.
    /// College programs (lower conferences first) are the way back.
    /// </summary>
    public double HireChanceFor(Team t)
    {
        double chance = Board.HireChance(Coach, ContextOf(t), t);
        if (IsCollegeProgram(t)) return chance;
        double factor = 1;
        if (RecentlySackedFromCollege && Coach.Reputation < SackedCollegeCoachProReputation) factor = SackedCollegeCoachProFactor;
        // H194 (run 182): a college coach's reputation and a pro club's standing aren't one scale. George Mason's coach went
        // 9-21 with the AD at "Critical" and was offered the Portland job. A pro bench wants a college record: a reputation
        // that only titles and deep March runs build. Without one it's a long shot, and after a losing season almost none.
        // The review of PR #251: the stricter of the two rules, so a sacked losing coach isn't better placed than a kept one.
        if (CollegeCoach && Coach.Reputation < CollegeToProReputation)
            factor = Math.Min(factor, CollegeLosingSeason ? CollegeToProLosingFactor : CollegeToProFactor);
        // H230 (run 232, #933): a club hires from the reputation it can see. A pro club's standing is read in its own league's
        // terms, so the NBA's worst club looked like a fair match for a coach just sacked at 8-19 in Lithuania (hired by
        // Indiana five months later). Out of work after a pro sacking last season or this one, a club above the level he was
        // sacked at is a long shot unless his name is high: one level up rarely, two or more almost never.
        if (SackedFromLevel is int from && Coach.Reputation < SackedProReputation)
        {
            int jump = from - LevelForJobs(t);
            if (jump >= 2) factor = Math.Min(factor, SackedProTwoUpFactor);
            else if (jump == 1) factor = Math.Min(factor, SackedProOneUpFactor);
            // H124 (run 254, #933): at his own level, a top club wants a coach with a name. Sacked from last place in
            // tier 5 (reputation 23), Anchorage's coach was hired the same day by fourth-placed Birmingham ("good chance").
            else if (jump == 0 && IsTopClub(t)) factor = Math.Min(factor, SackedProTopClubFactor);
        }
        // H281 (run 269): in work, a club hires from the season it has just seen. After 20-42 at a fifth-tier club the
        // Brooklyn Nets came to Wichita's coach, because a pro club's standing is read in its own league's terms. After a
        // losing season a club one level up is less likely, and an NBA club or one two or more levels up won't take you.
        factor = Math.Min(factor, InWorkStepFactor(t));
        // U1 (run 477, H651, H645, H594): a club hires from the standing of its own league as well as its place in it.
        factor = Math.Min(factor, StandingBarFactor(t));
        return chance * factor;
    }

    /// <summary>U1 (run 477): the reputation an NBA bench looks for. Below it an NBA job is a long shot for anyone, however
    /// weak the club (a club's standing is read in its own league's terms, so the NBA's worst club looked like a fair match
    /// for a coach sacked in tier 5 at reputation 24, and an out-of-work newcomer had two NBA jobs at "good chance").</summary>
    public const double NbaBenchReputation = 45;

    /// <summary>U1: how far a league's job standing (<see cref="Jobs.LeagueContext.PrestigeOffset"/>: the NBA 0, the G League
    /// −10, a strong league abroad −8, the ABA −16, tier 5 −28) moves the bar: −10 lowers it by 15.</summary>
    public const double StandingBarPerPrestige = 1.5;

    /// <summary>U1: a top club in its league (<see cref="IsTopClub"/>) wants this much more (Real Madrid over Zaragoza).</summary>
    public const double TopClubStandingBar = 8;

    /// <summary>U1: the job standing of the strongest leagues abroad (the ACB's −8), for the Board's note.</summary>
    public const double StrongAbroadPrestige = -8;

    /// <summary>U1: the reputation a pro club looks for, from its league's standing and its own place in it. College programs
    /// have their own ladder (0 here).</summary>
    public double StandingBar(Team t) =>
        IsCollegeProgram(t) ? 0
        : NbaBenchReputation + StandingBarPerPrestige * ContextOf(t).PrestigeOffset + (TopClubToday(t) ? TopClubStandingBar : 0);

    /// <summary>U1 review (run 477): <see cref="IsTopClub"/> for the bar, worked out once per league per day (the day-one
    /// openings weigh every pro club in the world, and IsTopClub ranks a whole league each time).</summary>
    private bool TopClubToday(Team t)
    {
        var ctx = ContextOf(t);
        if (_topClubs is not { } cache || cache.Day != Today) _topClubs = cache = (Today, new Dictionary<object, HashSet<int>>(ReferenceEqualityComparer.Instance));
        if (!cache.Top.TryGetValue(ctx.Teams, out var top))
        {
            var teams = ctx.Teams;
            top = new HashSet<int>();
            if (teams.Count >= 3)
            {
                var standing = teams.Select(o => (o.Id, P: JobPrestige(o))).ToList();
                foreach (var x in standing)
                    if (standing.Count(o => o.Id != x.Id && o.P > x.P) < teams.Count / 3) top.Add(x.Id);
            }
            cache.Top[ctx.Teams] = top;
        }
        return top.Contains(t.Id);
    }
    private (DateOnly Day, Dictionary<object, HashSet<int>> Top)? _topClubs;

    /// <summary>
    /// U1 (run 477): what a club's chance is scaled by when your reputation is below its <see cref="StandingBar"/>: 1 at or
    /// above it, about half 5 below, a quarter 10 below, under a tenth 15 below. So a reputation-25 coach is a long shot for
    /// the NBA (about 0.04) and a real candidate at tiers 3–5 and in the weaker leagues abroad (1).
    /// </summary>
    public double StandingBarFactor(Team t)
    {
        if (IsCollegeProgram(t)) return 1;
        // A reputation clear of even a top club's bar needs no ranking of the league (IsTopClub ranks every club in it).
        double plain = NbaBenchReputation + StandingBarPerPrestige * ContextOf(t).PrestigeOffset;
        if (Coach.Reputation >= plain + TopClubStandingBar) return 1;
        // The bar is for the climb: a coach already in work at a club whose league stands as high (an NBA coach weighing
        // another NBA bench) isn't held to it.
        if (Employed && !InCollege && ContextOf(HumanTeam).PrestigeOffset >= ContextOf(t).PrestigeOffset) return 1;
        double gap = Coach.Reputation - StandingBar(t);
        return gap >= 0 ? 1 : 2 / (1 + Math.Exp(-gap / 5));
    }

    /// <summary>U1: the Board's line when the NBA's bar holds you back (empty in college or at the bar).</summary>
    public string StandingBarNote() =>
        InCollege && Employed || Coach.Reputation >= NbaBenchReputation ? ""
        : $"NBA clubs hire coaches with a name: below reputation {NbaBenchReputation:0} an NBA bench is a long shot"
          + (Coach.Reputation < NbaBenchReputation + StandingBarPerPrestige * StrongAbroadPrestige + TopClubStandingBar ? ", and the top clubs in the strong leagues abroad are too. " : ". ")
          + $"Yours is {Coach.Reputation:0}. Clubs in the lower US divisions and the smaller leagues abroad are where it's built.";

    /// <summary>H281 (run 269): in work at a pro club after a losing season, the chance at a club one level up is scaled by this.</summary>
    public const double LosingSeasonOneUpFactor = 0.3;

    /// <summary>
    /// H281 (run 269): in work at a pro club whose last season was a losing one (<see cref="JobState.LastSeasonWinning"/>),
    /// how a club above yours weighs it: one level up, <see cref="LosingSeasonOneUpFactor"/>; an NBA club, or a club two or
    /// more levels up, not at all. 1 otherwise (a winning season, a new job not yet judged, out of work, college).
    /// </summary>
    private double InWorkStepFactor(Team t)
    {
        // H349 (run 314): in work at a college program after a losing season, a pro club won't take you unless your name is
        // big (Virginia Tech's coach, 12-18 with the AD at 39, was sold the Hawks and the Magic as bigger jobs).
        if (LosingCollegeSeasonInWork) return IsCollegeProgram(t) ? 1 : 0;
        if (!LosingSeasonInWork || IsCollegeProgram(t)) return 1;
        int jump = LevelForJobs(HumanTeam) - LevelForJobs(t);
        if (jump <= 0) return 1;
        return jump >= 2 || PyramidLevelOf(t) == 1 ? 0 : LosingSeasonOneUpFactor;
    }

    /// <summary>H281: in work at a pro club, and the last season judged there was a losing one.</summary>
    public bool LosingSeasonInWork => Employed && !InCollege && Job.LastSeasonWinning == false;

    /// <summary>H349 (run 314): in work at a college program after a losing season, below the reputation pro clubs look for.</summary>
    public bool LosingCollegeSeasonInWork =>
        Employed && InCollege && Job.LastSeasonWinning == false && Coach.Reputation < CollegeToProReputation;

    /// <summary>
    /// H349 (run 314): what an opening is to a coach in work. College programs and pro clubs aren't one ladder: a club's
    /// standing is read in its own world's terms, so a G League club looked "a step up" from Virginia Tech and Clemson from
    /// Phoenix. A job on your own side is a step up (only those open to you); one on the other side is a move to the pros, or
    /// to college, and is called that.
    /// </summary>
    public JobMove MoveKind(Team t) =>
        !Employed ? JobMove.None : IsCollegeProgram(t) == InCollege ? JobMove.StepUp : InCollege ? JobMove.ToPros : JobMove.ToCollege;

    /// <summary>H349: the move's words ("a step up", "a move to the pros", "a move to college"; empty out of work).</summary>
    public static string MoveWords(JobMove m) => m switch
    {
        JobMove.StepUp => "a step up",
        JobMove.ToPros => "a move to the pros",
        JobMove.ToCollege => "a move to college",
        _ => "",
    };

    /// <summary>H281: the Board's line for a coach in work after a losing season (empty otherwise).
    /// In the NBA nothing is above you, so there is no line (the review of PR #339).</summary>
    public string LosingSeasonJobsNote() =>
        LosingCollegeSeasonInWork ? "After a losing season, pro clubs won't consider you: a winning season changes that." // H349
        : !LosingSeasonInWork || PyramidLevelOf(HumanTeam) == 1 ? ""
        : "After a losing season, NBA clubs and clubs two or more levels above yours won't consider you, and a club one level up is a longer shot: a winning season changes that.";

    /// <summary>H124 (run 254): a recently sacked low-reputation coach's chance at a top club at his own level.</summary>
    public const double SackedProTopClubFactor = 0.15;

    /// <summary>H124 (run 254): how long clubs wait before deciding on a coach just sacked by a pro club whose reputation is
    /// below <see cref="SackedProReputation"/>. The summer's date stands still, so a sacking at the season review waits out
    /// the whole summer: offers come from the preseason.</summary>
    public const int SackedWaitDays = 28;

    /// <summary>H124 (run 254): a top club in its league as a job, the top third by the board's hiring bar.</summary>
    public bool IsTopClub(Team t)
    {
        var teams = ContextOf(t).Teams;
        if (teams.Count < 3 || !teams.Contains(t)) return false;
        double mine = JobPrestige(t);
        int above = teams.Count(o => o != t && JobPrestige(o) > mine);
        return above < teams.Count / 3;
    }

    /// <summary>H124 (run 254): the day clubs start deciding. Four weeks on, unless those weeks would run into the summer (a
    /// sacking at the season review, in the summer, or in the season's last weeks): the summer's date stands still, so the
    /// wait is then the whole summer, marked by Sep 1 (the preseason's date jump passes it).</summary>
    private DateOnly SackedWaitEnds()
    {
        var plain = Today.AddDays(SackedWaitDays);
        var summer = new DateOnly(League.Season + 1, 9, 1);
        bool intoSummer = Phase is SessionPhase.Offseason || (Phase is SessionPhase.Postseason && HumanSeasonOver)
            || plain >= new DateOnly(League.Season + 1, 5, 1);
        return intoSummer ? summer : plain;
    }

    /// <summary>H124: the wait lasts the summer (see <see cref="SackedWaitEnds"/>).</summary>
    public bool WaitsOutSummer => ClubsWaiting && Job.ClubsWaitUntil is { Month: 9, Day: 1 };

    /// <summary>H124 (run 254, #933): out of work and inside the wait after a pro sacking: no club decides yet.</summary>
    public bool ClubsWaiting => !Employed && Job.ClubsWaitUntil is { } until && Today < until;

    /// <summary>H124 (run 254): the out-of-work sentence about the wait after a sacking, and the top clubs' bar. Empty when
    /// neither applies.</summary>
    public string SackingNote()
    {
        if (Employed || SackedFromLevel is null || Coach.Reputation >= SackedProReputation) return "";
        string top = $"The top clubs at your old level are long shots until your reputation reaches {SackedProReputation:0}.";
        if (!ClubsWaiting) return top;
        string when = WaitsOutSummer ? "before the summer is over" : $"before {Job.ClubsWaitUntil:MMM d}";
        return $"Clubs take their time over a coach just sacked: none will decide on an application {when}. {top}";
    }

    /// <summary>H124: an application's answer line during the wait.</summary>
    private string ApplicationWaitLine(Vacancy v) =>
        WaitsOutSummer ? "Clubs take their time over a coach just sacked: they'll answer once the summer is over."
            : $"Clubs take their time over a coach just sacked: they'll decide by {v.DecideOn:MMM d}.";

    /// <summary>H124: an application's status on the Board and Home during the wait (null outside it).</summary>
    public string? WaitingStatus(Vacancy v) => !ClubsWaiting || v.Status != "applied" ? null
        : WaitsOutSummer ? "Applied · clubs answer once the summer is over" : $"Applied · decision by {v.DecideOn:MMM d}";

    /// <summary>H230: below this reputation a recently sacked pro coach is a long shot above the level he was sacked at.</summary>
    public const double SackedProReputation = 60;
    /// <summary>H230: his chance one level up, and two or more levels up (a club abroad counts as level 3).</summary>
    public const double SackedProOneUpFactor = 0.3, SackedProTwoUpFactor = 0.05;

    /// <summary>H230: a pro club's level for the job market: its pyramid level, or 3 abroad (where the overseas top flights
    /// sit, as <see cref="NotALowerLeague"/> reads them).</summary>
    private int LevelForJobs(Team t) => PyramidLevelOf(t) is > 0 and var level ? level : 3;

    /// <summary>H230: out of work, sacked by a pro club last season or this one: that club's level. Null otherwise (in work,
    /// a college program, or a club that no longer exists).</summary>
    public int? SackedFromLevel =>
        !Employed && Coach.History.LastOrDefault() is { Ended: "Sacked" } last && last.ToSeason >= League.Season - 1
        && World.College?.Programs.Any(p => p.Id == last.TeamId) != true && FindTeam(last.TeamId) is { } club
            ? LevelForJobs(club) : null;

    /// <summary>H194: the reputation at which a college coach is a real candidate for a pro head job.</summary>
    public const double CollegeToProReputation = 70;

    /// <summary>H194: what a college coach's chance at a pro club is scaled by below <see cref="CollegeToProReputation"/>,
    /// and after a losing season.</summary>
    public const double CollegeToProFactor = 0.25, CollegeToProLosingFactor = 0.04;

    /// <summary>H194: coaching a college program now, or out of work with a college program as the last job.</summary>
    private bool CollegeCoach => Employed ? InCollege
        : Coach.History.LastOrDefault() is { } last && World.College?.Programs.Any(p => p.Id == last.TeamId) == true;

    /// <summary>H194: the college season just judged (or the last job's record, out of work) was a losing one.</summary>
    private bool CollegeLosingSeason => Employed ? Job.LastSeasonWinning == false
        : Coach.History.LastOrDefault() is { } last && last.Wins < last.Losses;

    /// <summary>H167: out of work, and the last job was a college program that sacked you this season (or this summer).</summary>
    public bool RecentlySackedFromCollege =>
        !Employed && Coach.History.LastOrDefault() is { Ended: "Sacked" } last && last.ToSeason >= League.Season
        && World.College?.Programs.Any(p => p.Id == last.TeamId) == true;

    /// <summary>A college program (not a pro club).</summary>
    public bool IsCollegeProgram(Team t) => World.College?.Programs.Contains(t) == true;

    /// <summary>The USA pyramid level of a pro club (1 the NBA, 2 the G League…), 0 abroad or in college.</summary>
    public int PyramidLevelOf(Team t) => League.Teams.Contains(t) ? 1 : World.LeagueOf(t) is { } c ? UsaPyramid.Level(c.Key) : 0;

    /// <summary>
    /// Jobs you can be hired for from where you are (#651): a college coach can go to another program or to the NBA and the
    /// G League (the top two tiers); a pro coach to any pro club or a college program.
    /// </summary>
    public bool EligibleFor(Team t) => !InCollege || !Employed || IsCollegeProgram(t) || PyramidLevelOf(t) is 1 or 2;

    /// <summary>A job worth leaving yours for: eligible, and clearly more prestigious than your club.</summary>
    public bool IsStepUp(Team t) =>
        Employed && t != HumanTeam && EligibleFor(t) && NotALowerLeague(t) && !LicenceDown(t) && !DropsToMyLevel(t)
        && (JobPrestige(t) >= JobPrestige(HumanTeam) + StepUpMargin && !SmallerProgram(t) || BiggerProgram(t));

    /// <summary>H647 (run 501): between two college programs, a smaller one (by program prestige) is never a step up, whatever this
    /// year's rosters say. Portland's coach was sold Texas Southern (the SWAC) and Grand Canyon (his own WCC) as bigger jobs.</summary>
    private bool SmallerProgram(Team t) =>
        InCollege && World.College is { } cw && cw.Program(t.Id) != null && cw.Program(HumanTeam.Id) != null
        && cw.Prestige.GetValueOrDefault(t.Id, 50) < cw.Prestige.GetValueOrDefault(HumanTeam.Id, 50);

    /// <summary>Run 416 (Danny's dynasty note): how much bigger a college program must be (its prestige, 0-100) than yours to
    /// be a step up whatever this year's rosters say.</summary>
    public const double BiggerProgramMargin = 10;

    /// <summary>
    /// Run 416: a job's standing (<see cref="JobPrestige"/>) is read from this year's rosters, so a mid-major coming off a
    /// 25-5 season ranked level with UCLA and a blue blood's opening wasn't a step up for its coach. Between two college
    /// programs, a clearly bigger program (by prestige) is always a step up.
    /// </summary>
    private bool BiggerProgram(Team t) =>
        InCollege && World.College is { } cw && cw.Program(t.Id) != null && cw.Program(HumanTeam.Id) != null
        && cw.Prestige.GetValueOrDefault(t.Id, 50) >= cw.Prestige.GetValueOrDefault(HumanTeam.Id, 50) + BiggerProgramMargin;

    /// <summary>
    /// H538 (run 400): a club with a EuroLeague licence is judged by its own league's table (Žalgiris 5th strongest in the LKL),
    /// so a weaker league's club could rank as a "bigger job" (the New Zealand Breakers, the Shanghai Sharks). A job abroad
    /// without a licence is never a step up from one with it.
    /// </summary>
    private bool LicenceDown(Team t) =>
        !IsCollegeProgram(t) && !InCollege && PyramidLevelOf(HumanTeam) == 0 && PyramidLevelOf(t) == 0
        && HoldsLicence(HumanTeam) && !HoldsLicence(t);

    /// <summary>H763 (run 536): a pro club in the USA pyramid whose relegation is settled (the season's last regular game played, or
    /// the promotion playoff lost). It is still listed in the league it leaves until the summer ends.</summary>
    public bool GoesDown(Team t)
    {
        if (ShowsLastSeason || IsCollegeProgram(t)) return false;
        return PyramidLevelOf(t) switch
        {
            1 => UsaPyramid.PromotionSeriesOf(World, t.Id) is { Complete: true } ps && ps.LoserId == t.Id,
            2 or 3 or 4 => World.LeagueOf(t) is { } c && c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason).ToList() is { Count: > 0 } all
                && all.All(f => f.Played) && UsaPyramid.LastInDivision(c, t) != null,
            _ => false,
        };
    }

    /// <summary>H763: ", going down to the G League" beside such a club's name, or empty.</summary>
    public string GoingDownNote(Team t) =>
        GoesDown(t) ? $", going down to the {World[UsaPyramid.LowerTiers[PyramidLevelOf(t) - 1]].Profile.Name.Replace("NBA G League", "G League")}" : "";

    /// <summary>H763: a relegated club that will play no higher than yours next season is no step up (the relegated Aces' coach was
    /// sold the relegated Kings as a bigger job).</summary>
    public bool DropsToMyLevel(Team t)
    {
        if (!Employed || InCollege || PyramidLevelOf(HumanTeam) is not (> 0 and var mine) || !GoesDown(t)) return false;
        return PyramidLevelOf(t) + 1 >= mine + (GoesDown(HumanTeam) ? 1 : GoingUp() ? -1 : 0);
    }

    /// <summary>H538: a licensed member of a continental cup (the EuroLeague's long-term licences).</summary>
    public bool HoldsLicence(Team t)
    {
        string key = t.City + "|" + t.Name;
        return World.Competitions.Any(c => c.Profile.Members.Contains(key));
    }

    /// <summary>
    /// A move up never means a lower league: in the USA pyramid a job in your tier or above; a club abroad only for a coach
    /// abroad or in tiers 3-5 (overseas top flights sit about there); college programs for anyone.
    /// </summary>
    private bool NotALowerLeague(Team t)
    {
        if (IsCollegeProgram(t) || InCollege) return true;
        int mine = MyLevel, theirs = PyramidLevelOf(t);
        if (theirs > 0) return mine == 0 || theirs <= mine;
        return mine == 0 || mine >= 3;
    }

    /// <summary>Openings you can act on right now: open, applied for, or offered.</summary>
    public IEnumerable<Vacancy> LiveVacancies => Job.Vacancies.Where(v => v.Status is "open" or "applied" or "offered");

    // ------------------------------------------------------------------------------------------
    // Resign

    /// <summary>Resign from your job. Null on success, else why not. You keep your history and look for work.</summary>
    public string? Resign()
    {
        if (!Employed) return "You don't have a job to resign from.";
        var club = HumanTeam;
        Coach.History.Add(JobRecordFor(club, "Resigned"));
        // Walking out costs a little standing (a sacking costs 5).
        Coach.Reputation = Math.Max(0, Coach.Reputation - 2);
        // The jobs you'd opened while in work stay open to you; offers stand until they lapse.
        foreach (var v in LiveVacancies) v.WhileEmployed = false;
        string successor = FreshCoachName(CareerRng(1), club);
        ReleaseClub(successor);
        Post("You resigned", $"You have resigned as head coach of {club.TheFullName}; {successor} takes over. "
            + "Clubs that change coach post their openings on the Board page, where you can apply. "
            + $"Your reputation: {Coach.Reputation:0}/100.", "Board");
        SaveNow();
        return null;
    }

    /// <summary>Hand your club back to the computer (a sacking, a resignation or a move).</summary>
    private void ReleaseClub(string successor)
    {
        var club = HumanTeam;
        club.Coach = null;
        club.Training.SetIntensity(club.Training.Intensity);   // run 288 review: your practice week leaves with you (its lean, its hard days)
        Delegated.Games = club.AssistantRunsGames;   // SA1 (run 579): before the club forgets it
        club.Tactic.Auto = true;
        club.Tactic.Levers = null; club.Tactic.Assignments = null; club.Tactic.Matchups = null;   // TX2 review; run 349 review: the matchups too (PR #405): the computer plays at Normal (#TX-a)
        club.Eye = null;   // run 350: the computer's bench plans as every computer bench does
        club.Tactic.AssistantPlans = club.Tactic.AssistantRuns = false; club.Tactic.KeepSystem = club.Tactic.KeepSystemAnswered = club.Tactic.OwnMatchups = club.Tactic.AssistantsMatchups = false; club.Tactic.Own = null;   // run 347 review: your kept set-up leaves with you
        club.DepthChart = null;
        club.CoachName = successor;
        NoteNewCoach(club);   // U1 review: the successor is judged from his own first game
        // D81 (run 169 review): the computer runs the club you leave at standard prices: next season at once, this season too
        // if it hasn't started (a season already under way keeps the tickets it sold).
        var biz = club.Money.Business;
        bool before = Phase == SessionPhase.Preseason || biz.BooksClosed;
        biz.Next = new();
        if (before) biz.Now = new();
        // Mid-summer, the club you leave still re-signs its own players (it was left out of the computer's pass for you).
        if (Phase == SessionPhase.Offseason && Offseason is { Phase: OffseasonPhase.ReSigning } o && League.Teams.Contains(club)) o.AiReSign(club);
        SyncHeadToHead();   // H1039: up to your last game here
        Job.Employed = false;
        Job.Current = null;
        DraftBoard.Clear();   // run 365: the board was for that club
        SyncAcademics(); // CS7 part 2c review: the program you leave drops its academic list
        Promises.Clear();
        // H109 (run 117): the old club's unposted results and knocks go with the job (the sacking message closes that chapter).
        WeekResults.Clear();
        WeekKnocks.Clear();
        WeekRecruiting.Clear();
        _resultsSince = null;
        SyncManagedIds();
    }

    /// <summary>The world and the summer know which club is yours (none while you're out of work).</summary>
    private void SyncManagedIds()
    {
        int? was = World.ManagedClubId;
        World.ManagedClubId = Employed && Abroad && !InCollege ? HumanTeam.Id : null;
        // H804 (run 597): a club on its way up into the top league changes hands. A computer club's wages grow when it goes up and yours
        // don't, so its deals are put on the other footing: each man is paid in October what he signed for.
        if (was != World.ManagedClubId && Offseason is { } summer)
            foreach (var t in summer.Newcomers.Where(t => summer.IsGoingUp(t) && (t.Id == was || t.Id == World.ManagedClubId)))
                foreach (var p in t.Roster)
                    if (p.Contract is { } c) c.Salary = (long)(t.Id == was ? c.Salary / UsaPyramid.PromotionRaise : c.Salary * UsaPyramid.PromotionRaise);
        World.BarredFromManaged = BarredFromYou;   // H338 (run 407)
        if (World.College is { } cw) cw.ManagedProgramId = Employed && InCollege ? HumanTeam.Id : null;
        if (Offseason != null) { Offseason.HumanTeamId = ControlledTeamId; Offseason.BarredFromHuman = BarredFromYou; }
        RefreshProPitch(); // CP3: a new program has its own pro record (none if you left college)
    }

    // ------------------------------------------------------------------------------------------
    // Openings and offers while in work

    /// <summary>
    /// A club changes coach while you're in work: a step up opens to you (it shows on the Board page, where you can
    /// apply). Returns false when it isn't one, so the club just hires.
    /// </summary>
    private bool OpenWhileEmployed(Team t, string successor)
    {
        if (!IsStepUp(t) || LiveVacancies.Any(v => v.TeamId == t.Id)) return false;
        if (InWorkStepFactor(t) == 0) return false; // H281: a club that wouldn't consider you after a losing season just hires
        var mine = LiveVacancies.Where(v => v.WhileEmployed).ToList();
        if (mine.Count >= MaxOpenings && !MakeRoomFor(t, mine)) return false;
        if (IsCollegeProgram(t) && (Board.HireChance(Coach, ContextOf(t), t) < CollegeInterestFloor
            || mine.Count(v => FindTeam(v.TeamId) is { } x && IsCollegeProgram(x)) >= MaxCollegeOpenings)) return false;
        Job.Vacancies.Add(new Vacancy { TeamId = t.Id, Opened = Today, WhileEmployed = true, NextCoach = successor });
        t.CoachName = "Interim coach";
        return true;
    }

    /// <summary>
    /// Review of PR #560 (run 479): leagues now change coaches as their own seasons end, so the smaller leagues' step-ups come
    /// in April and May, before the NBA's in the summer. At the cap a bigger pro job takes the place of the smallest open one
    /// you haven't applied for (that club hires its held successor), so the summer's big openings still reach you.
    /// </summary>
    private bool MakeRoomFor(Team t, List<Vacancy> mine)
    {
        if (IsCollegeProgram(t)) return false;
        double bar = StandingBar(t);
        var smallest = mine.Where(v => v.Status == "open" && FindTeam(v.TeamId) is { } x && !IsCollegeProgram(x))
            .Select(v => (v, team: FindTeam(v.TeamId)!)).OrderBy(x => StandingBar(x.team)).FirstOrDefault();
        if (smallest.v == null || StandingBar(smallest.team) >= bar) return false;
        smallest.v.Status = "filled";
        smallest.team.CoachName = Successor(smallest.v, CareerRng(11));
        NoteNewCoach(smallest.team);
        return true;
    }

    /// <summary>H594 (run 456): the most a pro club's job standing may sit above your reputation for it to approach you unasked.</summary>
    public const double ApproachReach = 10;

    /// <summary>Out of work: a college opening joins the list when the program would consider you.</summary>
    private bool OpenWhileOut(Team t, string successor, string old)
    {
        if (LiveVacancies.Any(v => v.TeamId == t.Id) || Board.HireChance(Coach, ContextOf(t), t) < CollegeInterestFloor) return false;
        Job.Vacancies.Add(new Vacancy { TeamId = t.Id, Opened = Today, NextCoach = successor });
        t.CoachName = "Interim coach";
        JobOpenings.Add($"• {t.FullName} ({ContextOf(t).Name}) have parted ways with {old}.");
        return true;
    }

    /// <summary>
    /// After the season review: clubs with a step-up opening may come to you. A coach who beat his goal or his win target
    /// is wanted; the chance is the club's hiring chance (your reputation against its standing), much lower after an
    /// ordinary season. At most two offers a summer; all of them in one message, and on the Board page.
    /// </summary>
    private void CareerApproaches(bool overachieved)
    {
        if (!Employed) return;
        // H281 (review of PR #339): an opening posted to you before a losing season was judged isn't one you can have now:
        // the club fills it (its held successor, else a name from the career path's own stream).
        var closer = CareerRng(7);
        foreach (var v in LiveVacancies.Where(v => v.WhileEmployed && v.Status == "open").ToList())
            if (FindTeam(v.TeamId) is { } shut && InWorkStepFactor(shut) == 0) { v.Status = "filled"; shut.CoachName = Successor(v, closer); NoteNewCoach(shut); }
        var rng = CareerRng(3);
        var openings = LiveVacancies.Where(v => v.WhileEmployed && v.Status == "open")
            .Select(v => (v, team: FindTeam(v.TeamId))).Where(x => x.team != null)
            // Review (run 501, H647): an older save's opening at a smaller program isn't sold as a bigger job.
            .Where(x => !SmallerProgram(x.team!) && !DropsToMyLevel(x.team!))   // H763 (run 536)
            // H349 (run 314): your own side's bigger jobs first, then the moves across (each side ranked in its own terms).
            .OrderBy(x => MoveKind(x.team!) == JobMove.StepUp ? 0 : 1)
            // Run 416 (review): a clearly bigger program (a blue blood with a thin roster this year) comes before the roster-ranked jobs.
            .ThenByDescending(x => BiggerProgram(x.team!) ? 1 : 0).ThenByDescending(x => JobPrestige(x.team!)).ToList();
        var offers = new List<Team>();
        foreach (var (v, t) in openings)
        {
            if (offers.Count >= MaxApproaches) break;
            // H594 (run 456): a club comes to you unasked only when your name is near its job's standing. A tier-5 coach at
            // reputation 30 was offered Basket Zaragoza (ACB), Panathinaikos and Real Madrid after one good season.
            if (!IsCollegeProgram(t!) && Coach.Reputation < JobPrestige(t!) - ApproachReach) continue;
            double chance = HireChanceFor(t!) * (overachieved ? 0.6 : 0.08); // H194: a college coach's pro chances too
            if (!rng.Chance(chance)) continue;
            v.Status = "offered"; v.Approach = true; v.DecideOn = Today.AddDays(7);
            offers.Add(t!);
        }
        var rest = openings.Where(x => x.v.Status == "open").Select(x => x.team!).ToList();
        // H307 (run 381): the inbox sells only the openings that would really look at you. After Anchorage's 14-48 and Rider's
        // 3-27 the coach was told "8 bigger jobs are open … apply there too", for clubs whose chance of hiring him was a few
        // percent. Long shots stay on the Board page (where the chance is shown); the message names only real chances.
        rest = rest.Where(t => HireChanceFor(t) >= JobNoticeFloor).ToList();
        if (offers.Count > 0)
            Post(offers.Count == 1 ? $"Job offer: {offers[0].FullName}" : $"{offers.Count} job offers",
                string.Join("\n", offers.Select(t => $"• {t.Owner.Name} wants you as head coach of {t.TheFullName} ({ContextOf(t).Name}{GoingDownNote(t)})"
                    + (MoveKind(t) == JobMove.StepUp ? "." : $": {MoveWords(MoveKind(t))}."))) + "\n\n" // H349 (review): an offer across says so
                + $"Your season has been noticed. Accept or decline on the {JobsPage} before the new season starts; if you accept, you leave "
                + $"{HumanTeam.TheFullName} straight away." + (rest.Count > 0 ? $" {Count(rest.Count, "other job")} {(rest.Count == 1 ? "is" : "are")} open: apply there too." : ""), "Board");
        else if (rest.Count > 0)
        {
            // H349 (run 314): a step up only within your own side; a job across is called a move to the pros (or to college).
            int ups = rest.Count(t => MoveKind(t) == JobMove.StepUp);
            string across = InCollege ? "a move to the pros" : "a move to college";
            Post(ups == rest.Count ? (rest.Count == 1 ? "A bigger job is open" : $"{rest.Count} bigger jobs are open")
                    : rest.Count == 1 ? "A job is open" : $"{rest.Count} jobs are open",
                // Review (run 314): the jobs across are listed first, so the marked ones are never lost in "and N more".
                string.Join("\n", rest.OrderBy(t => MoveKind(t) == JobMove.StepUp ? 1 : 0).Take(6).Select(t => $"• {t.FullName} ({ContextOf(t).Name}{GoingDownNote(t)})" + (MoveKind(t) == JobMove.StepUp ? "" : $": {across}")))
                + (rest.Count > 6 ? $"\n• and {rest.Count - 6} more" : "") + "\n\n"
                + (ups == rest.Count ? $"These clubs changed coach this summer and would be a step up from {HumanTeam.TheFullName}."
                   : ups == 0 ? $"These {(InCollege ? "clubs" : "programs")} changed coach this summer: {across} for you."
                   : $"These changed coach this summer: {rest.Count - ups} (marked) {(rest.Count - ups == 1 ? "is" : "are")} {across}, the rest a step up from {HumanTeam.TheFullName}.")
                + $" Apply on the {JobsPage} without leaving your job; they answer during the summer.", "Board");
        }
    }

    /// <summary>
    /// The career market while you're in work: applications are answered (a few days in the season, at the next step of
    /// the summer) and unanswered offers lapse. Openings that opened while you were in work close when the season starts.
    /// </summary>
    private void CareerMarketStep()
    {
        if (!Employed) return;
        bool summer = Phase == SessionPhase.Offseason;
        // The date stands still all summer, so each summer step gets its own salt (run 97, independent review of PR #158).
        var refused = new List<Team>();
        var rng = CareerRng(summer ? 4 + 16 * (1 + (int)(Offseason?.Phase ?? 0)) : 4);
        foreach (var v in LiveVacancies.ToList())
        {
            if (FindTeam(v.TeamId) is not { } t) { v.Status = "filled"; continue; }
            if (v.Status == "applied" && (summer || v.DecideOn <= Today))
            {
                if (rng.Chance(HireChanceFor(t))) // H194: an NBA club answers a losing college coach's application, usually no
                {
                    v.Status = "offered"; v.DecideOn = Today.AddDays(7);
                    Post($"Job offer: {t.FullName}", $"{t.Owner.Name} wants you as head coach of {t.TheFullName}. Accept or decline on the {JobsPage}"
                        + (summer ? " before the new season starts." : " within a week.") + $" If you accept, you leave {HumanTeam.TheFullName} straight away.", "Board");
                }
                else
                {
                    v.Status = "rejected";
                    t.CoachName = Successor(v, rng);
                NoteNewCoach(t);
                    NoteNewCoach(t);
                    refused.Add(t);
                }
            }
            else if (v.Status == "offered" && !summer && v.DecideOn <= Today) DeclineOffer(v.TeamId);
        }
        TellRefusals(refused, $" You stay with {HumanTeam.TheFullName}.");
    }

    /// <summary>
    /// H75 (bug hunt Nov 17, run 97): out of work in the summer. The daily market runs only on game days, and the summer
    /// has none, so applications sent in May waited until October. Now they're answered at each step of the summer, as
    /// they are in work, on the career path's own random numbers (the session's stream is untouched). Offers stand
    /// until the new season starts (<see cref="CarrySummerSearch"/>).
    /// </summary>
    private void SummerJobMarket()
    {
        // The date stands still all summer, so each step gets its own salt (independent review of PR #158).
        var rng = CareerRng(8 + 16 * (1 + (int)(Offseason?.Phase ?? 0)));
        if (ClubsWaiting) return; // H124 (run 254): a coach sacked at the season review waits out the summer
        var refused = new List<Team>();
        foreach (var v in Job.Vacancies.Where(v => v.Status == "applied").ToList())
        {
            if (FindTeam(v.TeamId) is not { } t) { v.Status = "filled"; continue; }
            if (rng.Chance(HireChanceFor(t)))
            {
                v.Status = "offered"; v.DecideOn = Today.AddDays(7);
                Post($"Job offer: {t.FullName}", $"{t.Owner.Name} wants you as head coach of {t.TheFullName}. Accept or decline on the Board page before the new season starts.", "Board");
            }
            else
            {
                v.Status = "rejected";
                t.CoachName = Successor(v, rng);
                NoteNewCoach(t);
                refused.Add(t);
            }
        }
        TellRefusals(refused);
    }

    /// <summary>H701 (bug run B1): the clubs that turned you down on one day are one message (45 of them came on one October morning).</summary>
    private void TellRefusals(IReadOnlyList<Team> refused, string stay = "")
    {
        if (refused.Count == 0) return;
        if (refused.Count == 1) Post($"{refused[0].FullName} went another way", $"{refused[0].FullName} have hired {refused[0].CoachName} instead.{stay}", "Board");
        else Post($"{refused.Count} clubs went another way", "These jobs you applied for have gone to someone else:\n" + string.Join("\n", refused.Select(t => $"• {t.FullName}: {t.CoachName}")) + (stay.Length > 0 ? "\n\n" + stay.Trim() : ""), "Board");
    }

    /// <summary>
    /// Out of work when the new season starts: the date jumps from the end of the summer to the preseason, so the
    /// summer's offers get a week from today to answer and the jobs still open stay open a week more (they'd otherwise
    /// all close on the first day, dated from May).
    /// </summary>
    private void CarrySummerSearch()
    {
        foreach (var v in LiveVacancies)
        {
            if (v.Status == "offered") v.DecideOn = Today.AddDays(7);
            else if (v.Status == "open" && Today.DayNumber - v.Opened.DayNumber > 14) v.Opened = Today.AddDays(-14);
        }
    }

    /// <summary>The new season starts: openings from the summer that you didn't take are filled.</summary>
    private void CloseSummerOpenings()
    {
        var rng = CareerRng(5);
        foreach (var v in LiveVacancies.Where(v => v.WhileEmployed).ToList())
        {
            v.Status = "filled";
            if (FindTeam(v.TeamId) is { } t && t != HumanTeam) { t.CoachName = Successor(v, rng); NoteNewCoach(t); }
        }
    }

    private string Successor(Vacancy v, Rng rng) => v.NextCoach is { Length: > 0 } n ? n : FreshCoachName(rng, FindTeam(v.TeamId) ?? HumanTeam);

    /// <summary>Whether the last season beat the board's expectations (the goal, or the win target by four or more over 82 games).</summary>
    private bool Overachieved(Expectations e, SeasonGoal achieved, int wins, int losses, LeagueContext ctx, bool relegated = false, bool goingUp = false)
    {
        if (SavedByPlayoff) return false;   // H385 (run 374): nobody calls the coach who finished last in his division
        if (e.Declined == true) return false;   // H549 (run 417): a college season that went backwards beat nobody's expectations
        // H70 (run 114): the board's own judgement of the season (Board.Judge), so an offer never follows a review that read
        // "expected more" for the same reasons, and going up counts.
        // CS2 (run 126): the seed counts in college, as in the review.
        var mine = Board.JudgedRecord(Job, e.Season, wins, losses);
        var j = InCollege ? Board.Judge(e, ctx, achieved, wins, losses, relegated, goingUp, World.College!.SeedOf(HumanTeam.Id), World.College!.MadnessReached(HumanTeam.Id), marchWins: World.College!.MadnessWins(HumanTeam.Id))
            : Board.Judge(e, ctx, achieved, wins, losses, relegated, goingUp, midSeasonHire: mine.Own, own: mine.Own ? (mine.Wins, mine.Losses) : null);   // H265
        // H281 (run 269): in the pros, meeting the target on a losing record isn't beating expectations. Wichita's 20-42 against
        // a 20-win target counted as "overachieved" and brought the Brooklyn Nets.
        return j.Steps >= 1 || j.WinsVsTarget >= 4 || (j.GoalMet && j.WinsVsTarget >= 0 && (InCollege || wins > losses || goingUp));
    }

    /// <summary>Leave your club for a new one (an accepted offer while in work).</summary>
    private void MoveTo(Team team)
    {
        var club = HumanTeam;
        Coach.History.Add(JobRecordFor(club, $"Left for {team.FullName}"));
        string successor = FreshCoachName(CareerRng(6), club);
        ReleaseClub(successor);
        // CS9: leaving a college program puts it on this spring's carousel.
        // Only in the summer: a move in the autumn belongs to next spring's carousel, not this one (review of PR #260).
        if (IsCollegeProgram(club) && (Phase == SessionPhase.Offseason || CarouselRanThisSpring) && Carousel.Count > 0 && Carousel[0].Year == Today.Year)   // U2 (run 478): the spring turns in April
            Carousel.Insert(0, new CarouselMove(Today.Year, club.Id, club.FullName, Coach.Name, successor, "you", "", ToProgramId: team.Id));
        PostWorld($"{club.FullName} change coach", $"{Coach.Name} has left {club.TheFullName} for {team.TheFullName}; {successor} takes over.", college: IsCollegeProgram(club));
    }
}

/// <summary>H349 (run 314): what an opening is to a coach in work (<see cref="GameSession.MoveKind"/>).</summary>
public enum JobMove { None, StepUp, ToPros, ToCollege }
