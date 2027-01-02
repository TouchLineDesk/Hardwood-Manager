using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>Your job, part 1 (decisions #70-74): board expectations, the season-end review, promotion and relegation, the summer budget. (Moved out of GameSession.cs; no logic changes.)</summary>
public sealed partial class GameSession
{
    // ------------------------------------------------------------------------------------------
    // Your job (decisions #70-74)

    /// <summary>H784 (run 540): this season's goal was set for a coach who came with games already played.</summary>
    public bool MidSeasonGoal => Employed && Job.Current is { } e && Job.HiredSeason == e.Season && Job.HiredWins is not null && Job.HiredLosses is not null;

    private void PostExpectations()
    {
        var e = Job.Current!;
        var o = HumanTeam.Owner;
        Post($"Expectations for {e.Season}-{(e.Season + 1) % 100:00}",
            Boss($"{(InCollege ? "Athletic director " : "")}{o.Name} ({o.Style.ToLower()}) has set your goal: {Jobs.Board.GoalText(e, ContextOf(HumanTeam))} ({(MidSeasonGoal ? Jobs.Board.OwnGamesClause(e, ContextOf(HumanTeam), Job.HiredWins!.Value, Job.HiredLosses!.Value) : e.Survive ? Jobs.Board.TargetClause(e, "the board") : $"that takes about {e.TargetWins} {(InCollege ? "regular-season " : "")}wins, by the board's reckoning")})."   // H248 (run 385)
            + (e.March switch { Jobs.MarchStep.Return => " You've taken the program there before; now it should be a habit.", Jobs.MarchStep.WinAGame => " A bid alone isn't the goal any more.", _ => "" })   // K91 (run 569)
            + (InCollege && World.College?.ScheduleTargetNote(HumanTeam.Id, e.Season) is { } note ? " " + note : "")
            + (e.Demands.Count > 0 ? "\n\nThe owner also asks you to:\n" + string.Join("\n", e.Demands.Select(d => "• " + Jobs.Board.Describe(d, e, HumanTeam))) : "")), "Board");
    }

    /// <summary>K7 (run 115): a top-league club's last place is decided by the promotion playoff (run 102), not straight relegation.</summary>
    /// <summary>The top league sends clubs down only when the world has a tier 2 (as <see cref="GoingDown"/>).</summary>
    private bool TopLeagueDrops() => World.Competitions.Any(c => c.Key == UsaPyramid.Tier2);

    private bool PromotionPlayoffFor(Team team) => League.Teams.Contains(team) && UsaPyramid.PlaysPromotion(World, League);

    /// <summary>A college program's boss is its athletic director (C2): the board's wording, translated.</summary>
    private string Boss(string text) => !InCollege ? text
        : text.Replace("The owner", "The athletic director").Replace("the owner", "the athletic director").Replace("Board confidence", "AD confidence");

    private void WeeklyBoard()
    {
        if (!Employed || ReviewedThisSeason) return;   // U2 (run 478): a reviewed season isn't judged week by week
        if (Job.HiredSeason > League.Season) return;   // H784 (run 540): nor is one that ended before you came
        var rec = MyBoardRecord;
        var (title, body, sacked) = Jobs.Board.Weekly(Job, ContextOf(HumanTeam), HumanTeam, rec.Wins, rec.Losses, MyStats, Today, League.Season, MyLastInDivision, MyConferenceRace);
        if (title != null) Post(Boss(title), Boss(body!), "Board");
        if (sacked) Fire();
    }

    /// <summary>H372 (run 340): the continental competition ("EuroLeague") this club won this season, or null. Read at the
    /// season review, after every competition's final has been played.</summary>
    internal string? ContinentalTitleWon(int teamId) =>
        World.Competitions.FirstOrDefault(c => c.Profile.Kind == Hardwood.Core.World.CompetitionKind.Continental
            && c.Season.ChampionId == teamId && c.Season.Stage == Hardwood.Core.World.CompetitionSeason.Complete)?.Profile.Name;

    /// <summary>H876 (run 558): a club that won its league or a continental cup this season.</summary>
    internal bool WonATitle(Team t) =>
        (League.Teams.Contains(t) ? Postseason?.Champion == t : World.LeagueOf(t)?.Season is { IsComplete: true } s && s.ChampionId == t.Id) || ContinentalTitleWon(t.Id) != null;

    /// <summary>H639 (run 462): the division your tier 2–4 club is last in today under a "stay up" goal, or null.</summary>
    public string? MyLastInDivision =>
        Employed && !InCollege && Job.Current?.Survive == true && HumanLeague is { } c ? UsaPyramid.LastInDivision(c, HumanTeam) : null;

    /// <summary>H385 (run 374): last in your NBA division, and the promotion playoff kept you up.</summary>
    internal bool SavedByPlayoff => InNabl && UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) is { Complete: true } ps && ps.WinnerId == HumanTeam.Id;

    /// <summary>
    /// After the top league's playoffs (the shared summer): computer-run clubs change coaches. Your own review came the day your
    /// season ended (U2, run 478, <see cref="OwnSeasonEndDay"/>); one not yet given (an older save, or a season that ended with
    /// the summer) is given here, as before.
    /// </summary>
    private void SeasonEndCoaching()
    {
        if (Abroad) PlayWorld(DateOnly.MaxValue); // every overseas season ends with the NABL's
        bool overachieved = ReviewMySeason();
        foreach (var t in Jobs.Board.AiSeasonChanges(League, Standings, _rng, ControlledTeamId, WonATitle)) CoachLeaves(t, "parted ways with");
        WorldCoachingChanges();
        // The career path (#651): college programs change coaches too, then bigger clubs may come for you.
        // U2 (run 478): the college carousel turns the day after the national final; only one not yet turned turns here.
        bool springDone = CarouselRanThisSpring;
        if (!springDone) CollegeCoachingChanges();
        _sackedAtReview = false;
        // Clubs that may call come now, with every league's changes made (a college coach's April carousel openings included:
        // the review of PR #559 found offers made in April lapsed in a week, and the summer's pro openings went unheard).
        CareerApproaches(overachieved);
    }

    /// <summary>U2 (run 478, H661): your board has reviewed this season (the review comes the day your own season ends).</summary>
    public bool ReviewedThisSeason => Employed && Job.Current is { Achieved: not null } e && e.Season == League.Season;

    /// <summary>
    /// U2 (run 478, H661): the season's end, by your own calendar. The day your club plays its last game of the season (in
    /// every competition) the board reviews it, with any sacking; a tier-5 club out on Apr 6 heard on Jun 21 before. The college
    /// coaching carousel turns the day after the national final (it waited for the NBA Finals, Jun 9). The NBA draft, free
    /// agency and the rest of the summer keep their shared dates. Nothing is saved for it: a reviewed season is the goal's
    /// <c>Achieved</c>, a turned spring the carousel's year.
    /// </summary>
    private void OwnSeasonEndDay()
    {
        if (Phase is not (SessionPhase.RegularSeason or SessionPhase.Postseason)) return;
        bool review = Employed && MySeasonDone && !ReviewedThisSeason && Job.Current is { } cur && cur.Season == League.Season && !InSummerTournament
            && !PromotionPlayoffAhead;
        bool spring = World.College is { } cw && cw.Season.ChampionId != null && !CarouselRanThisSpring;
        if (!review && !spring) return;
        if (review) ReviewMySeason();   // whether clubs call is asked at the summer, when every league has changed coaches
        if (spring)
        {
            CarouselSpring = Today.Year;
            CollegeCoachingChanges();
        }
        _sackedAtReview = false;
    }

    /// <summary>Review of PR #559: a top-league club last in its division waits for its promotion playoff, which starts only
    /// once tier 2's regular season is over too.</summary>
    private bool PromotionPlayoffAhead => InNabl && PromotionPlayoffFor(HumanTeam) && UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) == null
        && World.Competitions.FirstOrDefault(c => c.Key == UsaPyramid.Tier2) is { } t2 && t2.Season.Stage == CompetitionSeason.RegularSeason
        && Postseason.UsesDivisions(League) && LastInMyDivision();

    private bool LastInMyDivision()
    {
        var order = Standings.All().Select((r, i) => (r.Team, i)).ToDictionary(x => x.Team, x => x.i);
        var div = League.Teams.Where(t => t.Conference == HumanTeam.Conference && t.Division == HumanTeam.Division).ToList();
        return div.Count >= 2 && div.OrderByDescending(t => order[t]).First() == HumanTeam;
    }

    /// <summary>U2 (run 478): this spring's college carousel has turned (after the national final, before the summer).</summary>
    private bool CarouselRanThisSpring => Phase is SessionPhase.RegularSeason or SessionPhase.Postseason && World.College?.Season.ChampionId != null
        && (CarouselSpring == Today.Year || (Carousel.Count > 0 && Carousel[0].Year == Today.Year));
    /// <summary>The spring whose carousel last turned before the summer (saved, optional: a spring with no change mustn't turn
    /// twice after a reload, since the benches count the season as it turns; review of PR #559). 0 in older saves.</summary>
    internal int CarouselSpring { get; set; }

    /// <summary>
    /// The board's review of your season (decisions #70-74), once. Returns whether you beat its expectations, for the clubs
    /// that may call. Already reviewed (U2): only that answer.
    /// </summary>
    private bool ReviewMySeason()
    {
        if (!Employed) return false;
        // H80 (run 105): hired after your club's season ended, you aren't judged on it; the board reviews your own season.
        bool hiredForNext = Job.Current is { } cur && cur.Season > League.Season;
        var rec = MyBoardRecord; var all = MyRecord;
        if (ReviewedThisSeason)
            return Job.Current is { Achieved: { } was } done && Overachieved(done, was, rec.Wins, rec.Losses, ContextOf(HumanTeam), GoingDown(), GoingUp());
        bool overachieved = false;
        var achieved = InCollege ? Jobs.Board.Achieved(World.College!, HumanTeam.Id)
            : HumanLeague is { } c ? Jobs.Board.Achieved(HumanTeam.Id, c.Season, c.Profile) : Jobs.Board.Achieved(HumanTeam, Postseason);
        // A division winner in tiers 2-3 goes up (#319): the board counts that as a top-three finish at least.
        bool wonDivision = HumanLeague is { } hc && UsaPyramid.WonDivision(hc, HumanTeam);
        if (wonDivision && achieved < Jobs.SeasonGoal.SecondRound) achieved = Jobs.SeasonGoal.SecondRound;
        bool sacked = false;
        // Slice 10 (run 201): your season goes in your coaching book before the review (a sacked coach's counts too).
        if (!hiredForNext) RecordMyCollegeSeason();
        var log = hiredForNext ? null : LogSeason(achieved, wonDivision); // run 361: read before a sacking changes your club
        if (!hiredForNext)
        {
            (string title, string body, sacked) = Jobs.Board.SeasonReview(Job, Coach, ContextOf(HumanTeam), HumanTeam, achieved, rec.Wins, rec.Losses, MyStats, Today, League.Season,
                relegated: GoingDown(), wonDivision: wonDivision, madnessRound: InCollege ? World.College!.MadnessReached(HumanTeam.Id) : -1,
                goingUp: GoingUp(), seed: InCollege ? World.College!.SeedOf(HumanTeam.Id) : 0, overall: (all.Wins, all.Losses),
                continentalTitle: InCollege ? null : ContinentalTitleWon(HumanTeam.Id), continentalRun: InCollege ? null : ContinentalSeason(HumanTeam.Id),
                savedByPlayoff: SavedByPlayoff, conferencePlace: InCollege ? MyConferencePlace() : 0, marchWins: InCollege ? World.College!.MadnessWins(HumanTeam.Id) : null,
                conferenceTitles: InCollege ? World.College!.ConferenceHonourOf(HumanTeam.Id, League.Season).Line : "");
            // K27 (run 180): the program's arc, said where the season is judged (the summer applies it).
            if (InCollege && !sacked && World.College!.Prestige.ContainsKey(HumanTeam.Id)) body += "\n" + World.College.PrestigeReviewLine(HumanTeam.Id);
            if (!InCollege) body += CupReviewLine() + HurtInDefeatLine();   // K95 (run 546); K114 (bug run B1)
            Post(Boss(title), Boss(body), "Board");
        }
        if (RelegationTiebreak() is { } tie)
            Post("Relegated on a tiebreak", tie + " The last club in each division goes down at the end of the summer; clubs level on record are split by point difference.", "Board");
        if (InNabl && UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) is { Complete: true } ps && ps.LoserId == HumanTeam.Id && FindTeam(ps.WinnerId!.Value) is { } beat)
            Post("Relegated", $"{beat.FullName} beat you {ps.Score} in the promotion playoff. You go down to {Names.Words.TheLeague(World[UsaPyramid.Tier2].Profile.Name)} at the end of the summer.", "Board");
        if (sacked) { Fire(); _sackedAtReview = true; }
        else if (!hiredForNext) overachieved = Job.Current is { } e && Overachieved(e, achieved, rec.Wins, rec.Losses, ContextOf(HumanTeam), GoingDown(), GoingUp());
        if (log != null) Coach.SeasonLog.Add(log with { Reputation = Coach.Reputation });
        return overachieved;
    }

    /// <summary>H549 (run 417): your program's place in its conference's regular-season table (1 = first), or 0 if it has none.</summary>
    internal int MyConferencePlace()
    {
        var cw = World.College;
        if (cw == null || !cw.ConferenceOf.TryGetValue(HumanTeam.Id, out var key)) return 0;
        int i = cw.ConferenceTable(key).FindIndex(r => r.TeamId == HumanTeam.Id);
        return i < 0 ? 0 : i + 1;
    }

    /// <summary>K91 (run 569): your place in the conference table and the one the program's prestige puts it at, for the AD's weekly mood;
    /// null in the pros, without a conference, and before the conference season.</summary>
    public Jobs.ConferenceRace? MyConferenceRace
    {
        get
        {
            if (!Employed || !InCollege || World.College is not { } cw || !cw.ConferenceOf.TryGetValue(HumanTeam.Id, out var key) || MyConference is not { } conf) return null;
            var table = cw.ConferenceTable(key);
            int i = table.FindIndex(r => r.TeamId == HumanTeam.Id);
            if (i < 0 || table[i].Wins + table[i].Losses == 0) return null;
            // Level on wins and losses is level: the best place of those tied with you.
            int margin = table[i].Wins - table[i].Losses, place = 1 + table.Count(r => r.Wins - r.Losses > margin);
            double Prestige(int id) => cw.Prestige.GetValueOrDefault(id, 50);
            int expected = 1 + table.Count(r => Prestige(r.TeamId) > Prestige(HumanTeam.Id));
            return new(conf.Short, place, table.Count, table[i].Wins, table[i].Losses, expected);
        }
    }

    /// <summary>The promotion playoffs have started (run 102): your own pairing goes to the inbox, the rest to the digest.</summary>
    private void PostPromotionPlayoffs(List<(Team Top, Team Challenger)> pairs)
    {
        if (pairs.Count == 0) return;
        string tier2 = World[UsaPyramid.Tier2].Profile.Name;
        string list = string.Join("\n", pairs.Select(x => $"{x.Challenger.FullName} ({tier2}) vs {x.Top.FullName}"));
        string body = $"The last club in each {Hardwood.Core.Names.Brand.Top} division plays the winner of the same division in {Names.Words.TheLeague(tier2)}, best of three, "
            + "the challenger at home in Games 1 and 3. The winner plays in the " + Hardwood.Core.Names.Brand.Top + $" next season.\n\n{list}";
        var ours = pairs.FirstOrDefault(x => x.Challenger == HumanTeam);
        if (ours.Top != null)
            Post("Promotion playoff", $"You won the {HumanTeam.Division} and play {ours.Top.FullName} for a place in the {Hardwood.Core.Names.Brand.Top}: best of three, Games 1 and 3 at home. Win it and you go up at the end of the summer.{StarsOutEve(NextClubGame?.Date)}\n\n{body}", "League");
        else if (pairs.Any(x => x.Top == HumanTeam)) Post("Promotion playoffs begin", body + StarsOutEve(NextClubGame?.Date), "League");
        else PostWorld("Promotion playoffs begin", body);
    }

    /// <summary>
    /// H70 (run 114): your club goes up this summer. In tier 2 a division winner must also win its promotion playoff (run 102);
    /// in tiers 3-5 winning the division is enough (#319, D39 A). Never in the top league, college or abroad.
    /// </summary>
    public bool GoingUp()
    {
        if (InCollege || InNabl || HumanLeague is not { } c || !UsaPyramid.IsNational(c.Key) || !UsaPyramid.WonDivision(c, HumanTeam)) return false;
        if (c.Key == UsaPyramid.Tier2 && UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) is { } ps) return !ps.Complete || ps.WinnerId == HumanTeam.Id; // unfinished: the automatic swap, as TopLeagueDown
        return true;
    }

    /// <summary>
    /// H414 (run 446): in a summer your club goes up (<see cref="GoingUp"/>), the league it plays in next season: its key (null for
    /// the top league) and wage scale. Null in season, out of work, or when the club stays where it is. Kept for the day and the
    /// summer's step, as lists ask it once a player.
    /// </summary>
    public (string? Key, double Scale)? MyPromotion()
    {
        if (!Employed || Phase != SessionPhase.Offseason) return null;   // review: checked before the day's cache
        var key = (Today, Offseason?.Phase, HumanTeam.Id);
        if (_upKey == key) return _up;
        _upKey = key;
        _up = null;
        if (Phase != SessionPhase.Offseason || !Employed || ShowsLastSeason || !GoingUp() || HumanLeague is not { } c) return null;
        string? above = c.Key switch
        {
            UsaPyramid.Tier2 => null, UsaPyramid.Tier3 => UsaPyramid.Tier2, UsaPyramid.Tier4 => UsaPyramid.Tier3, UsaPyramid.Tier5 => UsaPyramid.Tier4, _ => c.Key,
        };
        if (above == c.Key) return null;
        // Review: GoingUp counts an unfinished promotion playoff as up; prices move only once the club has won it.
        if (c.Key == UsaPyramid.Tier2 && UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) is { Complete: false }) return null;
        _up = (above, above == null ? 1.0 : Competitions.Get(above).SalaryScale);
        return _up;
    }
    private (DateOnly, OffseasonPhase?, int)? _upKey;
    private (string? Key, double Scale)? _up;

    /// <summary>
    /// H414 (run 446): the wage scale a deal signed now is priced on. In a summer your club goes up, the league above's: the
    /// promoted Aces renewed Egor Dëmin at $0.60M × 4, Huerter and Kispert at G League wages, into an NBA season.
    /// </summary>
    public double MyTalksScale => MyPromotion() is { } up ? up.Scale : MySalaryScale;

    /// <summary>H804 (run 597): a summer your club goes up into the top league. Its deals are top-league deals already, and the players weigh it as a top-league club.</summary>
    public bool GoingUpToTop => MyPromotion() is { Key: null };

    /// <summary>
    /// H804 (run 597): the league your club plays in next season, up or down, by key (null for the top league) and wage scale; the one
    /// it is in when it stays or in season. A player asked in the summer signs for that league: the promoted Spokane were told "waiting
    /// for the NBA's offers" all July, and the relegated Kings could talk to every star. Kept for the day and the summer's step.
    /// </summary>
    public (string? Key, double Scale) MyNextLeague()
    {
        var now = (HumanLeague?.Key, MySalaryScale);
        if (Phase != SessionPhase.Offseason || !Employed || InCollege) return now;
        if (MyPromotion() is { } up) return up;
        var key = (Today, Offseason?.Phase, HumanTeam.Id);
        if (_downKey != key)
        {
            _downKey = key;
            string? below = !GoingDown() ? null : InNabl ? UsaPyramid.Tier2 : HumanLeague?.Key switch
            {
                UsaPyramid.Tier2 => UsaPyramid.Tier3, UsaPyramid.Tier3 => UsaPyramid.Tier4, UsaPyramid.Tier4 => UsaPyramid.Tier5, _ => null,
            };
            _down = below == null ? null : (below, Competitions.Get(below).SalaryScale);
        }
        return _down ?? now;
    }
    private (DateOnly, OffseasonPhase?, int)? _downKey;
    private (string? Key, double Scale)? _down;

    /// <summary>H804: a computer club that goes up into the top league at the end of this summer.</summary>
    public bool SummerGoingUp(Team t) => Phase == SessionPhase.Offseason && t.Id != ControlledTeamId && Offseason?.IsGoingUp(t) == true;

    /// <summary>H804 (review of #729): the wage budget a club's page sets its wages against: next season's for a computer club going up, whose new deals are the top league's.</summary>
    public long WageBudgetOf(Team t) => SummerGoingUp(t) && Offseason!.NewcomerBudget is { } next ? Math.Max(t.Money.WageBudget, next(t)) : t.Money.WageBudget;

    /// <summary>
    /// H414 (run 446): next season's wage budget in a summer your club goes up, as <see cref="Budgets.Rescale"/> will set it at
    /// the summer's end (the league above's revenue at the owner's share, never below this budget or the deals carried up for a
    /// solvent owner). Null when you aren't going up.
    /// </summary>
    public long? MyPromotedBudget() => MyPromotedBudget(MyCommittedWages);
    /// <summary>Run 614: the same with other wages committed (what it would be with a man sold).</summary>
    private long? MyPromotedBudget(long committed, bool? solvent = null)
    {
        // L5 (run 485): an owner in debt (common now in the tight lower divisions) still gets the new league's revenue share,
        // which Rescale sets the same way; only the floors (the old budget, the deals carried up) need a solvent owner, and
        // ProjectedWageBudget leaves those out for him. Before, a promoted club in debt saw only its tight budget all summer.
        if (MyPromotion() is not { } up) return null;
        var clubs = up.Key == null ? League.Teams : World.Competitions.FirstOrDefault(c => c.Key == up.Key)?.Clubs;
        double arena = clubs is { Count: > 0 } ? clubs.Average(t => (double)t.ArenaCapacity) : HumanTeam.ArenaCapacity;
        return Budgets.ProjectedWageBudget(HumanTeam, up.Scale, arena, MySalaryScale, committed, up.Key != null && UsaPyramid.TightMoney(up.Key), solvent);
    }

    /// <summary>
    /// Your club finished last in its division and goes down at the summer (review #14 bug #16): the top league's last in each
    /// division and the last in each division of tiers 2-4 (UsaPyramid.Promote's rule; nobody goes down from the bottom tier).
    /// </summary>
    public bool GoingDown()
    {
        if (InCollege) return false;
        // Run 363 (a crash): in a summer held by your nation's tournament the clubs have already moved, and last season's table doesn't
        // know the promoted club in your division. Your club is in the league it will play in: nothing is still to come.
        if (ShowsLastSeason) return false;
        if (InNabl)
        {
            if (!Postseason.UsesDivisions(League) || World.Competitions.All(c => c.Key != UsaPyramid.Tier2)) return false;
            // The promotion playoff decides it (run 102): down only if you lost it.
            if (UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) is { } ps) return ps.Complete && ps.LoserId == HumanTeam.Id;
            var div = League.Teams.Where(t => t.Conference == HumanTeam.Conference && t.Division == HumanTeam.Division).ToList();
            if (div.Count < 2) return false;
            // H33 (run 82): the same order as the Standings page and the summer's relegation (win %, then point difference).
            var order = Standings.All().Select((r, i) => (r.Team, i)).ToDictionary(x => x.Team, x => x.i);
            return div.OrderByDescending(t => order[t]).First() == HumanTeam;
        }
        if (HumanLeague is not { } c || !UsaPyramid.IsNational(c.Key) || c.Key == UsaPyramid.Tier5 || !c.Season.Fixtures.Any(f => f.Played)) return false;
        var table = c.Season.Table().Select(r => r.TeamId).ToList();
        var mine = UsaPyramid.Divisions(c.Key, c.Clubs).FirstOrDefault(d => d.Teams.Contains(HumanTeam)).Teams;
        if (mine == null || mine.Count < 2) return false;
        return table.LastOrDefault(id => mine.Any(x => x.Id == id)) == HumanTeam.Id;
    }

    /// <summary>
    /// K1 (run 111): the clubs going down from the top league lose the players who use their relegation release clauses, at the
    /// start of free agency. Your club's players' choices are an inbox item with names and reasons.
    /// H1033 (run 593): in a college career too. It used to stop here for a college coach, so these men were let go only at the
    /// summer's end, with every top-league club done signing, and opened the season in the G League or abroad.
    /// </summary>
    private void UseReleaseClauses()
    {
        var (news, mine) = Hardwood.Core.World.UsaPyramid.UseReleaseClauses(World, League, Offseason!.Date, ControlledTeamId);
        foreach (var (title, body) in news) World.News.Add((title, body));
        if (mine.Count == 0) return;
        var left = mine.Where(x => x.Left).ToList(); var stayed = mine.Where(x => !x.Left).ToList();
        string Line((Player Player, bool Left, string Why) x) => $"{x.Player.Name} ({x.Player.PrimaryPosition}, {x.Player.CurrentAbility}): {x.Why}.";
        Post(left.Count > 0 ? $"Relegation release: {string.Join(", ", left.Select(x => x.Player.Name))} {(left.Count == 1 ? "leaves" : "leave")}" : "Relegation release: everyone stays",
            "Going down, the players with a relegation release clause in their contracts chose whether to use it."
            + (left.Count > 0 ? $"\n\nLeaving on a free (their wages are off the books):\n{string.Join("\n", left.Select(Line))}" : "")
            + (stayed.Count > 0 ? $"\n\nStaying (the clause is used up for this relegation):\n{string.Join("\n", stayed.Select(Line))}" : ""), "Roster");
    }

    /// <summary>
    /// H69 (bug hunt; run 106): where your club plays next season when it is going down, and what its contracts come to once the
    /// relegation clauses cut them at the end of the summer (to the new league's scale, never below half; Budgets.Rescale).
    /// A solvent owner funds at least those contracts, so the cut payroll is the floor of next season's budget. Null when you
    /// aren't going down.
    /// </summary>
    public (string League, long PayrollAfter, bool OwnerFunds, long BudgetAfter, double Keep)? RelegationOutlook() => RelegationOutlook(null);
    private (string League, long PayrollAfter, bool OwnerFunds, long BudgetAfter, double Keep)? RelegationOutlook(Player? without, bool? solvent = null)
    {
        if (!GoingDown()) return null;
        string from = InNabl ? "" : HumanLeague?.Key ?? "";
        string? below = InNabl ? UsaPyramid.Tier2 : from switch
        {
            UsaPyramid.Tier2 => UsaPyramid.Tier3, UsaPyramid.Tier3 => UsaPyramid.Tier4, UsaPyramid.Tier4 => UsaPyramid.Tier5, _ => null,
        };
        if (below == null) return null;
        double oldScale = InNabl ? 1 : Competitions.Get(from).SalaryScale, newScale = Competitions.Get(below).SalaryScale;
        double keep = Budgets.RelegationKeep(newScale, oldScale);
        long after = HumanTeam.Roster.Where(p => p != without && !MyExpiring.Contains(p))
            .Sum(p => p.Contract is { } c ? Budgets.AfterRelegation(c.Salary, keep) : 0);
        var clubs = World.Competitions.FirstOrDefault(c => c.Key == below)?.Clubs;
        double arena = clubs is { Count: > 0 } ? clubs.Average(t => (double)t.ArenaCapacity) : HumanTeam.ArenaCapacity;
        long budgetAfter = Budgets.ProjectedWageBudget(HumanTeam, newScale, arena, oldScale, after, UsaPyramid.TightMoney(below), solvent);
        return (Competitions.Get(below).Name, after, HumanTeam.Money.Balance >= 0, budgetAfter, keep);
    }

    /// <summary>Run 360: your club plays in another league next season (up or down).</summary>
    public bool ChangingLeague => Employed && !InCollege && (GoingDown() || GoingUp());

    /// <summary>
    /// H129/K47 (run 229): the wage budget the summer's deals answer to. Normally this league's budget; in a relegation summer
    /// the room next season's budget leaves after the cut, at today's wages (a deal signed now is cut by the same clause), so
    /// "to spend", "Fits your budget" and the owner's yes all use the league you're going to. Never more than this league's.
    /// </summary>
    public long MySummerBudget
    {
        get
        {
            long budget = HumanTeam.Money.WageBudget;
            if (Phase != SessionPhase.Offseason) return budget;
            // H414 (run 446): going up, the deals are priced on the league above's scale, so they answer to its budget.
            if (MyPromotedBudget() is long up) return Math.Max(budget, up);
            // Review (run 229): pages read this many times a refresh; the room depends only on the day, the summer's step,
            // the roster's contracts and the money, so it's kept until one of them changes.
            long committed = MyCommittedWages;
            var key = (Today, Offseason?.Phase, HumanTeam.Id, HumanTeam.Roster.Count, committed, budget, HumanTeam.Money.Balance >= 0);
            if (_summerRoomKey != key)
            {
                _summerRoom = RelegationRoom(null);
                _summerRoomKey = key;
            }
            return _summerRoom is long room ? Math.Min(budget, committed + room) : budget;
        }
    }
    /// <summary>The room a relegation summer leaves, at today's wages (null when you aren't going down).</summary>
    private long? RelegationRoom(Player? without, bool? solvent = null) => RelegationOutlook(without, solvent) is { } down
        ? (long)Math.Round(Math.Max(0, down.BudgetAfter - down.PayrollAfter) / Math.Max(0.01, down.Keep) / 1000) * 1000 : null;

    /// <summary>Run 614: <see cref="MySummerBudget"/> as it would be with this man sold for <paramref name="fee"/> and <paramref name="committed"/> in wages left.</summary>
    private long SummerBudgetWithout(Player p, long committed, long fee)
    {
        long budget = HumanTeam.Money.WageBudget;
        // What the owner's push put on the budget for him comes off it with him (PushManGone).
        if (Phase != SessionPhase.Offseason) return HeldPush is { Spent: true, Raised: > 0 } c && c.PlayerId == p.Id ? Math.Max(0, budget - c.Raised) : budget;
        bool solvent = HumanTeam.Money.Balance + fee >= 0;
        if (MyPromotedBudget(committed, solvent) is long up) return Math.Max(budget, up);
        return RelegationRoom(p, solvent) is long room ? Math.Min(budget, committed + room) : budget;
    }
    private (DateOnly, OffseasonPhase?, int, int, long, long, bool)? _summerRoomKey;
    private long? _summerRoom;

    /// <summary>
    /// H33 (bug hunt, Nov 16; run 82): when your club goes down level on record with others in its division, the tiebreak
    /// that decided it, in words ("Level at 35-27 with … : point difference decided it (… −40, … +12)."). Null when it
    /// wasn't a tie, or you aren't going down.
    /// </summary>
    public string? RelegationTiebreak()
    {
        if (!GoingDown()) return null;
        if (InNabl && UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) != null) return null;   // the playoff decided it, not the tie
        List<(string Name, int W, int L, int Diff)> rows;
        if (InNabl)
            rows = Standings.All().Where(r => r.Team.Conference == HumanTeam.Conference && r.Team.Division == HumanTeam.Division)
                .Select(r => (r.Team.FullName, r.Wins, r.Losses, r.PointsFor - r.PointsAgainst)).ToList();
        else if (HumanLeague is { } c && UsaPyramid.Divisions(c.Key, c.Clubs).FirstOrDefault(d => d.Teams.Contains(HumanTeam)).Teams is { } mine)
        {
            var names = mine.ToDictionary(t => t.Id, t => t.FullName);
            rows = c.Season.Table().Where(r => names.ContainsKey(r.TeamId)).Select(r => (names[r.TeamId], r.Wins, r.Losses, r.Diff)).ToList();
        }
        else return null;
        if (rows.Count < 2) return null;
        var last = rows[^1];
        var level = rows.Where(r => r.W == last.W && r.L == last.L).ToList();
        if (level.Count < 2) return null;
        static string Signed(int d) => d > 0 ? $"+{d}" : d < 0 ? $"\u2212{-d}" : "0";
        string others = string.Join(" and ", level.Where(r => r.Name != last.Name).Select(r => r.Name));
        bool sameDiff = level.Count(r => r.Diff == last.Diff) > 1;
        return $"Level at {last.W}-{last.L} with {others}: "
             + (sameDiff ? "point difference was level too, so the league's draw order decided it" : "point difference decided it")
             + $" ({string.Join(", ", level.Select(r => $"{r.Name} {Signed(r.Diff)}"))}).";
    }
}
