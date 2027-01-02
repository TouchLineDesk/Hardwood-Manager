using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>Your job, part 2: coaches leaving, sackings, applications, offers and the daily job market. (Moved out of GameSession.cs; no logic changes.)</summary>
public sealed partial class GameSession
{
    /// <summary>H652 (run 468): about 20 games: a club doesn't fire a coach it hired this recently (Richmond fired three in a month).</summary>
    public const int NewCoachGraceDays = 42;

    /// <summary>U1 (run 477): how long a club's hire date is remembered (a season), so his own record can be read.</summary>
    public const int CoachSinceKeepDays = 365;

    /// <summary>
    /// U1 (run 477, H652's rest): an NBA club's record under its current coach. A coach hired this season is judged on the
    /// games since his hire (Indiana fired Bobby Langston at 21-52 though he went 17-27); otherwise the season's record.
    /// </summary>
    public (int Wins, int Losses) RecordUnderCoach(Team t)
    {
        var rec = Standings[t];
        if (!Job.CoachSince.TryGetValue(t.Id, out var since) || Schedule.Count == 0 || since <= Schedule.Min(g => g.Date))
            return (rec.Wins, rec.Losses);
        int w = 0, l = 0;
        foreach (var g in Schedule)
        {
            // The hire is made after the day's games (PlayWorld runs before the job market), so that day's game was his predecessor's.
            if (g.Date <= since || (g.Home != t && g.Away != t) || !Results.TryGetValue(g.Index, out var r)) continue;
            bool home = g.Home == t;
            int us = home ? r.Home.Points : r.Away.Points, them = home ? r.Away.Points : r.Home.Points;
            if (us > them) w++; else l++;
        }
        return (w, l);
    }

    /// <summary>U1 review (run 477): a club's new head coach starts today (his grace and his own record count from here).</summary>
    private void NoteNewCoach(Team t) => Job.CoachSince[t.Id] = Today;

    /// <summary>Whether a club changed coach within <see cref="NewCoachGraceDays"/>.</summary>
    private bool NewCoachAt(Team t) =>
        (Job.CoachSince.TryGetValue(t.Id, out var since) && Today.DayNumber - since.DayNumber < NewCoachGraceDays)
        || Job.Vacancies.Any(v => v.TeamId == t.Id && Today.DayNumber - v.Opened.DayNumber < NewCoachGraceDays + 21);

    /// <summary>A computer-run club changes coach; while you're out of work the job is open to you.</summary>
    public void CoachLeaves(Team t, string how = "parted ways with", Rng? names = null)
    {
        // U1 (run 477, H652): kept for a season, so a new coach is judged on his own games (the grace alone was 42 days).
        foreach (var id in Job.CoachSince.Where(kv => Today.DayNumber - kv.Value.DayNumber >= CoachSinceKeepDays).Select(kv => kv.Key).ToList())
            Job.CoachSince.Remove(id);
        Job.CoachSince[t.Id] = Today;
        string old = t.CoachName;
        if (Employed && IsStepUp(t))
        {
            // The career path (#651): a step up opens to you while you're in work. The successor is drawn now, as the
            // computer's hire always was (from the league's own stream at a league's season end, U2 part 2).
            string successor = FreshCoachName(new Rng((names ?? _rng).NextULong()), t);
            if (OpenWhileEmployed(t, successor)) return;
            t.CoachName = successor;
            if (League.Teams.Contains(t) || HumanLeague?.Clubs.Contains(t) == true)
                PostWorld($"{t.FullName} change coach", $"{t.FullName} have {how} {old} and hired {t.CoachName}.", college: IsCollegeProgram(t));
            return;
        }
        if (!Employed && t != HumanTeam && !Job.Vacancies.Any(v => v.TeamId == t.Id && v.Status is "open" or "applied" or "offered"))
        {
            Job.Vacancies.Add(new Jobs.Vacancy { TeamId = t.Id, Opened = Today });
            t.CoachName = "Interim coach";
            JobOpenings.Add($"• {t.FullName} ({ContextOf(t).Name}) have {how} {old}.");
        }
        else
        {
            t.CoachName = FreshCoachName(new Rng((names ?? _rng).NextULong()), t);   // U2 part 2 (run 479): a league's own stream
            // Other clubs' coaching changes go to the world digest (run 42, review #12 Top fix 1; a college coach's already did).
            if (League.Teams.Contains(t) || HumanLeague?.Clubs.Contains(t) == true)
                PostWorld($"{t.FullName} change coach", $"{t.FullName} have {how} {old} and hired {t.CoachName}.", college: IsCollegeProgram(t));
        }
    }

    /// <summary>You're sacked: the club goes back to the computer and you look for work.</summary>
    public void Fire()
    {
        if (!Employed) return;
        Coach.History.Add(JobRecordFor(HumanTeam, "Sacked"));
        Coach.Reputation = Math.Max(0, Coach.Reputation - 5);
        // H124 (run 254, #933): clubs take their time over a coach just sacked by a pro club, unless his name is high.
        Job.ClubsWaitUntil = !IsCollegeProgram(HumanTeam) && Coach.Reputation < SackedProReputation ? SackedWaitEnds() : null;
        foreach (var v in LiveVacancies) v.WhileEmployed = false; // jobs you'd opened in work stay open to you
        ReleaseClub(FreshCoachName(new Rng(_rng.NextULong()), HumanTeam));
        Post("Out of work", $"You are no longer coach of {HumanTeam.TheFullName}; {HumanTeam.CoachName} takes over. Clubs that change coach will post their openings on the Board page, where you can apply. Your reputation: {Coach.Reputation:0}/100."
            + (SackingNote() is { Length: > 0 } wait ? " " + wait : ""), "Board");
    }

    /// <summary>Apply for an open job. Returns null on success, else why not.</summary>
    public string? Apply(int teamId)
    {
        var v = Job.Vacancies.FirstOrDefault(x => x.TeamId == teamId && x.Status == "open");
        if (v == null) return "That job isn't open.";
        if (Employed && !v.WhileEmployed) return "You already have a job.";
        if (FindTeam(teamId) is { } jt && Employed && !EligibleFor(jt)) return "College coaches can be hired by NBA and G League clubs, not this league.";
        v.Status = "applied";
        // In work, the career path's own random numbers (#651); out of work, as before.
        v.DecideOn = Today.AddDays(3 + (Employed ? CareerRng(7).Next(0, 5) : _rng.Next(0, 5)));
        // H124 (run 254): straight after a sacking, no club decides before the wait is over.
        if (ClubsWaiting && Job.ClubsWaitUntil is { } until && v.DecideOn < until) v.DecideOn = until;
        bool summer = Phase == SessionPhase.Offseason;
        PostApplication(FindTeam(teamId)!.FullName, ClubsWaiting ? ApplicationWaitLine(v)
            : summer ? "They'll answer at the next step of the summer." : $"They'll decide by {v.DecideOn:MMM d}.");
        SaveNow();
        return null;
    }

    /// <summary>H1022 (run B4): the day's applications are one message, not one each (a coach out of work sent eight on one day). Review: the
    /// steps of a summer can share a date, so a message whose jobs have since answered is left as it was.</summary>
    private void PostApplication(string club, string answer)
    {
        const string one = "Application sent: ", many = "Applications sent: ", stays = "You stay with ";
        string stay = Employed ? $"{stays}{HumanTeam.TheFullName} unless you accept an offer." : "";
        bool Waiting(string name) => Job.Vacancies.Any(v => v.Status == "applied" && FindTeam(v.TeamId)?.FullName == name);
        int at = Inbox.FindIndex(m => m.Date == Today && (m.Title.StartsWith(one, StringComparison.Ordinal) || m.Title.StartsWith(many, StringComparison.Ordinal)));
        var lines = new List<string>();
        if (at >= 0)
        {
            var sent = Inbox[at];
            string before = sent.Body.IndexOf(stays, StringComparison.Ordinal) is >= 0 and var cut ? sent.Body[..cut].TrimEnd() : sent.Body;
            lines = sent.Title.StartsWith(one, StringComparison.Ordinal) ? new() { $"• {sent.Title[one.Length..]}: {before}" } : before.Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
            if (!lines.All(l => l.IndexOf(": ", StringComparison.Ordinal) is > 2 and var colon && Waiting(l[2..colon]))) at = -1;
        }
        if (at < 0) { Post(one + club, stay.Length > 0 ? $"{answer} {stay}" : answer, "Board"); return; }
        lines.Add($"• {club}: {answer}");
        Inbox.RemoveAt(at);
        Post($"{many}{lines.Count} jobs", string.Join("\n", lines) + (stay.Length > 0 ? "\n\n" + stay : ""), "Board");
    }

    /// <summary>Accept a job offer and take over the club.</summary>
    public string? AcceptOffer(int teamId)
    {
        var v = Job.Vacancies.FirstOrDefault(x => x.TeamId == teamId && x.Status == "offered");
        if (v == null) return "There's no offer from that club.";
        var team = FindTeam(teamId)!;
        bool moving = Employed;
        LapseOtherOffers(team, Job.Vacancies.Where(x => x.Status == "offered" && x != v).Select(x => FindTeam(x.TeamId)).OfType<Team>().ToList());
        foreach (var other in Job.Vacancies.Where(x => x.Status is "open" or "applied" or "offered" && x != v))
        {
            other.Status = "filled";
            if (other.NextCoach is { Length: > 0 } n && FindTeam(other.TeamId) is { } ot && ot != team) { ot.CoachName = n; NoteNewCoach(ot); }
        }
        v.Status = "filled";
        if (moving) MoveTo(team);
        TakeJob(team);
        SaveNow();
        return null;
    }

    /// <summary>The suffix a lapsed offer's title carries (H277, run 264).</summary>
    public const string LapsedSuffix = " · lapsed";
    /// <summary>How an offer's letter begins ("Job offer: Leuven Bears").</summary>
    public const string JobOfferTitle = "Job offer: ";

    /// <summary>
    /// H277 (run 264): taking a job ends the other offers, so their inbox messages say so instead of sitting under the
    /// Welcome as live offers ("Job offer: Leuven Bears" the day after you took Portland City). Only the offers that were
    /// still open now: an offer from an earlier job search keeps its words. The title keeps its "Job offer: " start.
    /// </summary>
    private void LapseOtherOffers(Team taken, IReadOnlyCollection<Team> lapsed)
    {
        var since = (Phase == SessionPhase.Offseason ? SummerFirstDay() : Today).AddDays(-30); // run 458: the summer's clock moves // offers are answered within a week, a summer approach before the season starts
        string note = $"Lapsed: you took the job at {taken.TheFullName} on {Today:MMM d, yyyy}.";
        for (int i = 0; i < Inbox.Count; i++)
        {
            var m = Inbox[i];
            if (m.Category != "Board" || m.Date < since || m.Title.EndsWith(LapsedSuffix)) continue;
            // Review (PR #334): only a club's newest offer message; an older one from the same search lapsed on its own.
            bool single = lapsed.Any(t => Names.Written.Same.Equals(m.Title, $"Job offer: {t.FullName}"))   // H275 (run B14): an older message has the plain name
               
                && !Inbox.Any(o => (o.Title == m.Title || o.Title == m.Title + LapsedSuffix) && o.Date >= since && (o.Date > m.Date || (o.Date == m.Date && o.Id > m.Id)));
            // A summer approach from several clubs is one message; it lapses when one of its clubs is still waiting.
            bool several = m.Title.EndsWith(" job offers") && lapsed.Any(t => Names.Written.Holds(m.Body, t.TheFullName));
            if (!single && !several) continue;
            string body = several && Names.Written.Holds(m.Body, taken.TheFullName)
                ? $"You took the job at {taken.TheFullName} on {Today:MMM d, yyyy}; the other offers lapsed.\n\n{m.Body}"
                : $"{note}\n\n{m.Body}";
            Inbox[i] = new InboxMessage { Id = m.Id, Date = m.Date, Title = m.Title + LapsedSuffix, Body = body, Category = m.Category, Read = true };
        }
    }

    /// <summary>H1117 (bug run B18): an offer nobody answered went to another man without a word.</summary>
    private void LapseOffer(Jobs.Vacancy v, Team t)
    {
        DeclineOffer(v.TeamId);
        Post($"Offer lapsed: {t.FullName}", $"You didn't answer in time. {t.TheFullNameCap} have hired {t.CoachName} instead.", "Board");
    }

    public void DeclineOffer(int teamId)
    {
        var v = Job.Vacancies.FirstOrDefault(x => x.TeamId == teamId && x.Status == "offered");
        if (v != null && FindTeam(teamId) is { } t)
        {
            v.Status = "filled";
            // An offer made while you're in work names its successor from the start (#651); out of work, as before.
            t.CoachName = v.NextCoach is { Length: > 0 } n ? n : FreshCoachName(new Rng(_rng.NextULong()), t);
            NoteNewCoach(t);
        }
        SaveNow();
    }

    /// <summary>
    /// Your spell at a club for the job history. H80 (run 105): a summer hire who leaves before his first season coached no
    /// games there; the club's record of the season before isn't his.
    /// </summary>
    private Jobs.JobRecord JobRecordFor(Team club, string ended)
    {
        InductMe(club); // slice 10 (run 201): leaving a college program after a long, winning spell puts you in its Hall

        if (Job.HiredSeason > League.Season) return new Jobs.JobRecord(club.Id, club.FullName, Job.HiredSeason, Job.HiredSeason, 0, 0, ended);
        // H979 (run 580): resigning while your nation's tournament holds the summer: the clubs' year has moved on, and the record is still the
        // season before's. A man hired since then has coached no games here.
        int last = League.Season;
        if (BetweenSeasons)
        {
            if (Job.HiredSeason >= last) return new Jobs.JobRecord(club.Id, club.FullName, Job.HiredSeason, Job.HiredSeason, 0, 0, ended);
            last--;
        }
        var rec = MyRecord;
        // H225 (run 228): a job taken mid-season records your own games there, not the club's before you came.
        int hw = Job.HiredSeason == last ? Job.HiredWins ?? 0 : 0, hl = Job.HiredSeason == last ? Job.HiredLosses ?? 0 : 0;
        // A college season is cleared by then: the log keeps it, your own games only.
        if (last < League.Season && Coach.SeasonLog.LastOrDefault(x => x.TeamId == club.Id && x.Season == last) is { } log)
            return new Jobs.JobRecord(club.Id, club.FullName, Job.HiredSeason, last, log.Wins, log.Losses, ended, hw, hl);
        return new Jobs.JobRecord(club.Id, club.FullName, Job.HiredSeason, last, Math.Max(0, rec.Wins - hw), Math.Max(0, rec.Losses - hl), ended, hw, hl);
    }

    private void TakeJob(Team team)
    {
        HumanTeam = team;
        Job.Employed = true;   // run 350: set before the eye is synced (it is set again below, as before)
        SyncAssistantEye();
        team.Coach = Coach;
        team.CoachName = Coach.Name;
        CarouselFilled(team.Id, Coach.Name); // CS9: a carousel opening you took
        Job.Employed = true;
        Job.ClubsWaitUntil = null; // H124 (run 254): the wait after a sacking ends with a new job
        SyncAcademics(); // CS7 part 2c review: only the program you coach keeps academics
        Job.Confidence = 70;
        Job.WarningLevel = 0;
        Job.WarnedSeason = 0; // H305 (run 319): a final warning belongs to the job it was given at
        // H80 (run 105): a coach hired after the club's last game is hired for the coming season, not the one just finished
        // ("Expectations for 2027-28" on May 4 2028). His first season, for the board's patience, is that one too.
        // H784 (run 540): a club abroad, in the pyramid or in college whose last game is played while the NBA's season goes on, too.
        // H987 (run 584): while your nation's tournament holds the summer the clubs' year has moved on already: the season about to start is it.
        int forSeason = !BetweenSeasons && (ClubSeasonOver(team) || (!InNabl && MySeasonDone)) ? League.Season + 1 : League.Season;
        if (BetweenSeasons)
        {
            // The new season compares your club's league with these: the old club's sent a letter about a move this one never made.
            _summerLeagueBefore = (MyLevel, HumanLeagueName); _summerMoneyBefore = null;
            NationalJobState.SummerLevelBefore = null; NationalJobState.SummerLeagueBefore = null;
            NationalJobState.SummerRevenueBefore = null; NationalJobState.SummerBudgetBefore = null;
        }
        Job.HiredOn = Today;
        Job.HiredSeason = forSeason;
        // H225 (run 228): the club's record the day you arrived, so your own share of a season you joined mid-way can be told
        // apart (the Almanac credited a coach hired at 7-44 with the whole 11-71). Null for a hire before the season's games.
        // Only during the regular season: a playoff-time hire's club has played all its season (review of run 228).
        // H631 (run 552): the top league's calendar isn't this club's. One abroad or in the pyramid can be weeks into its season before
        // the NBA's opening night, or still in it (its playoffs too) after the NBA's last one: then its own games decide (Aliaga, 1-2 on
        // Oct 19, read "Behind: 10 wins vs 16" from three games he didn't coach). A club that is done is hired for next season, above.
        bool gamesOn = Phase == SessionPhase.RegularSeason || !InNabl && Phase is SessionPhase.Preseason or SessionPhase.Postseason && LeagueShareLeft(team) < 1;
        var atHire = forSeason == League.Season && !InCollege && gamesOn ? MyRecord : null;
        Job.HiredWins = atHire is { } h0 && h0.Wins + h0.Losses > 0 ? h0.Wins : null;
        Job.HiredLosses = atHire is { } h1 && h1.Wins + h1.Losses > 0 ? h1.Losses : null;
        Job.History.Clear();
        Job.RebuildUsed = false;
        // Review of #187: the season's starting confidence and last season's record belong to the old club; the first weekly
        // check at the new one takes its own starting point.
        Job.SeasonStartConfidence = null;
        Job.SeasonStartSeason = 0;
        Job.LastSeasonWinning = null;
        Job.LastSeasonPct = null; Job.LastSeasonLeague = null;
        Job.LastReviewConfidence = null; Job.LastConferencePlace = null; Job.LastMadnessRound = null;   // H549 (run 417)
        Job.Current = Jobs.Board.NextExpectations(ContextOf(team), team, forSeason, null, MyLeagueKey, 0, 0, PromotionPlayoffFor(team), TopLeagueDrops(),
            // H427 (run 374): the club went down this summer, and you're hired before its season starts.
            tier2Playoff: UsaPyramid.PlaysPromotion(World, League), justDown: (Phase is SessionPhase.Preseason or SessionPhase.Offseason) && JustWentDown(team));
        if (Job.HiredWins is { } hw && Job.HiredLosses is { } hl) Jobs.Board.FitToTable(Job.Current, ContextOf(team), hw, hl, AtTheFoot(team));   // H784
        if (Abroad) EnsureStaff(team);
        if (InCollege) Delegated.Recruiting = true; // your assistant recruits until you take it over, as in a new college career
        SyncManagedIds();
        CoachAi.AssistantSetup(team, InCollege);
        SettlePace();
        team.DepthChart = null;
        if (Delegated.Games) HandOverGames();   // SA1 (run 579): your assistant ran the games at your last club, so he does here
        Promises.Clear();
        MoodHistory.Clear();
        AgreedFees.Clear(); MyBids.Clear(); IncomingBids.Clear(); LoanOffers.Clear(); DropListings();   // run 364 (review): the old club's bids stay with the old club
        // H56 (run 87): the contracts you inherit were signed before you came, so an owner who isn't in debt funds them.
        long funded = Budgets.OwnerFunds(team, MyCommittedWages);
        if (Phase == SessionPhase.Offseason) Job.Current.WagesSigned = null; else Jobs.Board.MarkWages(Job.Current, ContextOf(team), team);   // H583 (run 564)
        // H195 (run 182): the inbox lists the newest first, so the hand-back's news and the goal go in first and the Welcome
        // leads (the review of #189 had them after it, which put the news on top).
        HandBackOnHire();
        PostExpectations();
        if (InCollege) Post($"Welcome to {team.TheFullName}", CollegeHiredBody(), "Board"); // K26 (run 179)
        else
        Post($"Welcome to {team.TheFullName}", $"{team.Owner.Name} has hired you as head coach ({HumanLeagueName}). {(AssistantRunsGames ? RunsHereToo : "Check your rotation and tactics before the next game.")}"
            // H380 (run 324): a hire into a lower tier is told its format, as a new career's Welcome is (H366).
            + (MyLevel >= 2 && MyLeagueFormatShort() is { } format ? $" {format} See \"About this world\"." : "")
            + (funded > 0 ? $" The contracts you inherit come to ${MyCommittedWages / 1e6:F1}M, so the owner has raised the wage budget by ${funded / 1e6:F1}M to cover them." : ""), "Board");
    }

    /// <summary>While you're out of work: clubs answer applications, unanswered jobs get filled, and new jobs open now and then.</summary>
    private void DailyJobMarket()
    {
        var refused = new List<Team>();
        foreach (var v in Job.Vacancies.ToList())
        {
            if (FindTeam(v.TeamId) is not { } t) { v.Status = "filled"; continue; }
            if (v.Status == "applied" && v.DecideOn <= Today && ClubsWaiting && Job.ClubsWaitUntil is { } until)
                v.DecideOn = until; // H124 (run 254): an older application waits too (no random number is drawn)
            else if (v.Status == "applied" && v.DecideOn <= Today)
            {
                // H623 (run 450): a coach sacked with a small name (the wait after a sacking was set, and stays set until he is
                // hired) hears yes from one club at a time; the others go another way (Anchorage's coach, sacked at reputation 22,
                // had five offers on one October morning). The chance is drawn as before.
                bool yes = _rng.Chance(HireChanceFor(t));
                if (yes && Job.ClubsWaitUntil != null && Coach.Reputation < SackedProReputation && Job.Vacancies.Any(x => x.Status == "offered")) yes = false;
                if (yes)
                {
                    v.Status = "offered"; v.DecideOn = Today.AddDays(7);
                    Post($"Job offer: {t.FullName}", $"{t.Owner.Name} wants you as head coach of {t.TheFullName}. Accept or decline on the Board page within a week.", "Board");
                }
                else
                {
                    v.Status = "rejected";
                    t.CoachName = FreshCoachName(new Rng(_rng.NextULong()), t);
                    NoteNewCoach(t);
                    refused.Add(t);
                }
            }
            else if (v.Status == "offered" && v.DecideOn <= Today)
                LapseOffer(v, t);
            else if (v.Status == "open" && Today.DayNumber - v.Opened.DayNumber >= 21)
            {
                v.Status = "filled";
                t.CoachName = FreshCoachName(new Rng(_rng.NextULong()), t);
                NoteNewCoach(t);
                // Openings you didn't go for are news, not mail (critic review: 146 of these in one spell out of work).
                PostWorld($"{t.Abbreviation} hire a coach", $"{t.FullName} have filled their opening with {t.CoachName}.", college: IsCollegeProgram(t));
            }
        }
        TellRefusals(refused);
        // Keep the market moving: struggling clubs sometimes change coach mid-season.
        if (Phase == SessionPhase.RegularSeason && Today.DayOfWeek == DayOfWeek.Monday && !Job.Vacancies.Any(v => v.Status is "open" or "applied" or "offered"))
        {
            // H652 (run 468): a coach hired in the last six weeks gets his chance (the worst club fired three in a month).
            // U1 (run 477, H652's rest): judged on the coach's own games, not the club's season before he came.
            var struggling = League.Teams.Where(t => !NewCoachAt(t))
                .Select(t => (Team: t, Rec: RecordUnderCoach(t)))
                .Where(x => x.Rec.Wins + x.Rec.Losses >= 10 && x.Rec.Wins < 0.42 * (x.Rec.Wins + x.Rec.Losses))
                .OrderBy(x => x.Rec.Wins / (double)(x.Rec.Wins + x.Rec.Losses)).Select(x => x.Team).FirstOrDefault();
            if (struggling != null && _rng.Chance(0.4)) CoachLeaves(struggling, "fired");
            // Overseas clubs too: a struggling club abroad sometimes looks for a new coach.
            else if (_rng.Chance(0.3))
            {
                var comp = World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic).ToList() is { Count: > 0 } doms ? doms[_rng.Next(doms.Count)] : null;
                if (comp != null)
                {
                    var table = TableOf(comp);
                    var weak = comp.Clubs.Where(t => table[t].Games >= 6 && table[t].WinPct < 0.35 && !NewCoachAt(t)).OrderBy(t => table[t].WinPct).FirstOrDefault();
                    if (weak != null) CoachLeaves(weak, "fired");
                }
            }
        }
        if (Phase == SessionPhase.Preseason && Today.DayOfWeek == DayOfWeek.Monday && !Job.Vacancies.Any(v => v.Status is "open" or "applied" or "offered") && _rng.Chance(0.3))
            CoachLeaves(League.Teams[_rng.Next(League.Teams.Count)], "parted ways with");
    }
}
