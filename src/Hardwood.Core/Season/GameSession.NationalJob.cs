using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.International;

namespace Hardwood.Core.Season;

public sealed partial class GameSession
{
    /// <summary>I6a (run 214): your national-team job and the open offers (never null; older saves get an empty one).</summary>
    public NationalCoaching NationalJobState => World.International.Coaching ??= new NationalCoaching();

    /// <summary>The nation you coach, or null.</summary>
    public NationalTeam? MyNation => NationalJobState.Code is { } code ? NationalTeams.Ranked(this).FirstOrDefault(t => t.Nation.Code == code) : null;

    /// <summary>I6a: once a day. Offers past their day lapse; from Oct 15 each year, a coach with no national team hears from up to
    /// two federations (by reputation, smaller nations first). Its own stream: nothing shared is drawn.</summary>
    private void NationalJobDay()
    {
        var job = NationalJobState;
        NationalApplicationsDay(); // N6b (run 433): the federations you applied to answer
        if (job.OpenYear != NationalYearOf(Today)) // N6b review: the year's open jobs, fixed for the year
        {
            job.OpenYear = NationalYearOf(Today);
            string? sackedBy = job.Past.LastOrDefault(p => p.Sacked && NationalYearOf(p.To) == job.OpenYear)?.Code;
            job.OpenJobs = NationalJob.Vacancies(NationalTeams.Ranked(this), Seed, job.OpenYear, sackedBy).Select(t => t.Nation.Code).ToList();
        }
        if (job.Offers.RemoveAll(o => o.Expires <= Today) > 0 && job.Offers.Count == 0 && job.Code == null)
            Post("National team offers lapsed", "The federations that called have moved on. It costs you nothing, and others may call next October.", "World");
        if (Today < NationalJob.OfferDate(Today.Year) || job.LastOfferYear >= Today.Year) return;
        job.LastOfferYear = Today.Year;
        if (job.Code != null) return;
        var offers = NationalJob.OffersFor(NationalTeams.Ranked(this), Coach.Reputation, Seed, Today);
        // N6b (run 433): an offer that came from your application stays open beside October's calls.
        offers = offers.Where(o => job.Offers.All(x => x.Code != o.Code)).ToList();
        if (offers.Count == 0) return;
        job.Offers.AddRange(offers);
        string list = string.Join("\n", offers.Select(o => $"• {o.Name}, No. {o.Rank} in the FIBA world ranking"));
        Post(offers.Count == 1 ? $"{offers[0].Name} want you as head coach" : "National teams want you as head coach",
            $"{(offers.Count == 1 ? "A country's basketball federation asks whether you'll coach its national team" : $"{offers.Count} countries' basketball federations ask whether you'll coach their national team")} as a second job, beside "
            + (Employed ? $"your job at {HumanTeam.TheFullName}" : "whatever club job comes next") + $":\n\n{list}\n\n"
            // Run 603: in a new career this came on the second day, and nothing said what it is or that it can be left alone.
            + "What it means: a few times a year you pick twelve players for that country's games, and in some summers for a tournament." + (Employed ? " Your club's season goes on as usual." : "") + "\n\n"
            + $"You don't have to answer. Saying no costs nothing, and federations call every October{(Employed && Job.HiredSeason == League.Season ? ", so in your first season here it's fine to let this one go" : "")}. "
            + $"They choose by reputation: yours is {Coach.Reputation:0} of 100, so the smaller nations come first.\n\n"
            + $"If you want {(offers.Count == 1 ? "it" : "one of them")}, accept on the International page by {offers[0].Expires:MMM d}.", "World");
    }

    /// <summary>I6a: take a federation's offer. You start with the federation's own twelve as your picks.</summary>
    public bool AcceptNationalOffer(string code)
    {
        var job = NationalJobState;
        var offer = job.Offers.FirstOrDefault(o => o.Code == code);
        if (offer == null || offer.Expires < Today || job.Code != null) return false;
        var team = NationalTeams.Ranked(this).FirstOrDefault(t => t.Nation.Code == code);
        if (team == null) return false;
        job.Code = code;
        job.Name = team.Name;
        job.Since = Today;
        job.Picks = team.Squad.Select(x => x.Player.Id).ToList();
        job.Setup = null; // N1 (run 323): a new nation starts from the federation's defaults
        job.ClearSpell();
        job.Offers.Clear();
        // N6b: your other applications are withdrawn (kept: they still count against this year's three).
        if (job.Applications != null)
            for (int i = 0; i < job.Applications.Count; i++)
                if (job.Applications[i].Answer == null) job.Applications[i] = job.Applications[i] with { Answer = false, Withdrawn = true };
        Post($"You're the head coach of {team.Name}",
            $"{team.Name} (No. {team.Rank} in the world) are yours, alongside your club job. The federation's twelve are your picks for now: "
            + "change them on the International page before the next window or tournament. A pick who is hurt on the day, or no longer eligible, "
            + "is replaced by the next best player for that event.", "World");
        return true;
    }

    public bool DeclineNationalOffer(string code) => NationalJobState.Offers.RemoveAll(o => o.Code == code) > 0;

    /// <summary>I6a: step down from the national team.</summary>
    public bool ResignNationalJob()
    {
        var job = NationalJobState;
        if (job.Code == null) return false;
        job.Past.Add(new NationalSpell(job.Code, job.Name, job.Since ?? Today, Today));
        Post($"You've stepped down as head coach of {job.Name}", "The federation thanked you and will name a successor. Other nations may call next October; the International page lists the jobs open now.", "World");
        job.Code = null; job.Name = ""; job.Since = null; job.Picks.Clear(); job.Games.Clear(); job.Setup = null; job.ClearSpell(); EndCallUp(); _nationalSide = null;
        return true;
    }

    /// <summary>I6a: add a player to (or drop him from) your twelve. Only players in your nation's pool; at most twelve.</summary>
    public bool ToggleNationalPick(int playerId)
    {
        var job = NationalJobState;
        if (job.Code == null) return false;
        if (job.CallUp != null) return ToggleCallUpPick(playerId) == null; // N2 (run 334): while a call-up is open, its twelve
        if (job.Picks.Remove(playerId)) return true;
        var team = MyNation;
        if (team == null || team.Pool.All(x => x.Player.Id != playerId)) return false;
        // Review (run 214): a pick who has left the pool (retired, gone from the world) no longer holds a place.
        var pool = team.Pool.Select(x => x.Player.Id).ToHashSet();
        job.Picks.RemoveAll(id => !pool.Contains(id));
        if (job.Picks.Count >= NationalTeams.SquadSize) return false;
        job.Picks.Add(playerId);
        return true;
    }

    /// <summary>I6a: go back to the federation's best twelve.</summary>
    public void ResetNationalPicks()
    {
        var job = NationalJobState;
        if (job.Code == null) return;
        if (job.CallUp != null) { ResetCallUp(); return; }
        job.Picks.Clear();
        if (MyNation is { } team) job.Picks = team.Squad.Select(x => x.Player.Id).ToList();
    }
}

public sealed partial class GameSession
{
    /// <summary>I6b (run 215): a window game is home and away (the quick results' home court), so not a neutral site.</summary>
    public static readonly Rules WindowRules = Rules.FibaNational with { NeutralSite = false };

    private NationalFixture? _liveNational;
    /// <summary>N4 (run 335): today you coach the nation live and your assistant took the club's game.</summary>
    private bool _clubByAssistant;
    /// <summary>I6b: the national game being played live today, or null.</summary>
    public NationalFixture? LiveNational => _liveNational;

    private (DateOnly Day, string Code, NationalFixture? Fixture)? _natCache;

    /// <summary>I6b: the FIBA window running today (from its first day to the day before it is played), or null.</summary>
    private FibaEvent? WindowToday() =>
        FibaCalendar.InYear(Today.Year).FirstOrDefault(e => e.Kind == FibaEventKind.Window && e.Start <= Today && Today < e.End);

    /// <summary>I6b (run 215): your nation's qualifier today, still to be played, or null (no job, no window, no game today).
    /// Reads only: the group draw it may need isn't kept until the game is played.</summary>
    public NationalFixture? MyNationalGameToday
    {
        get
        {
            var job = NationalJobState;
            if (job.Code is not { } code || WindowToday() is not { } w) return null;
            var h = World.International;
            if (h.Windows.Any(x => x.Key == Qualifying.KeyOf(w))) return null;
            NationalFixture? f;
            if (_natCache is { } c && c.Day == Today && c.Code == code) f = c.Fixture;
            else
            {
                var teams = NationalTeams.For(this, w.Start);
                var ranked = FibaRanking.Apply(teams, FibaRanking.Current(h, teams));
                if (ranked.All(t => t.Nation.Code != code || t.Rank <= 0)) f = null;
                else f = Qualifying.FixturesOf(Qualifying.CycleFor(h, w, ranked, keep: false), w)
                    .FirstOrDefault(x => x.Day == Today && (x.Home == code || x.Away == code));
                _natCache = (Today, code, f);
            }
            if (f != null && job.Games.Any(g => g.Key == f.Key && g.Home == f.Home && g.Away == f.Away)) return null;
            return f;
        }
    }

    /// <summary>I6b: your club's game today (any competition), which the national game gives way to.</summary>
    public bool ClubPlaysToday => ClubGameToday;

    /// <summary>I6b: start (or play) today's national game. Live only when your club is idle today; otherwise your assistant
    /// takes the national game in the full engine and you're told the score. Returns the live game, or null.</summary>
    private GameSimulator.LiveGame? BeginNationalGame(bool live)
    {
        _liveNational = null; _clubByAssistant = false;
        if (MyNationalGameToday is not { } f || WindowToday() is not { } w) return null;
        var h = World.International;
        var teams = NationalTeams.For(this, w.Start);
        Qualifying.CycleFor(h, w, FibaRanking.Apply(teams, FibaRanking.Current(h, teams)), keep: true); // the draw holds from today
        SettleCallUp();
        var today = NationalTeams.For(this, Today, window: true); // K42: NBA clubs keep their players
        var home = today.FirstOrDefault(t => t.Nation.Code == f.Home);
        var away = today.FirstOrDefault(t => t.Nation.Code == f.Away);
        if (home == null || away == null) return null; // a side short of twelve today: the window's quick result stands
        var ht = NationalGames.TeamOf(home, -910_001);
        var at = NationalGames.TeamOf(away, -910_002);
        ulong seed = NationalGames.GameSeed(Seed, f);
        // N4 (run 335): on a club game day too, if you chose to coach the nation (your assistant takes the club's game).
        if (live && (!ClubGameToday || CoachesNation(f)))
        {
            _liveNational = f;
            _clubByAssistant = ClubGameToday;
            if (PlanNote(f.Home == NationalJobState.Code ? ht : at, f.Day) is { Length: > 0 } note) // H383: say so before tip-off
                Post($"{NationalJobState.Name}: today's twelve", note.TrimEnd(), "World");
            return _sim.StartLive(ht, at, WindowRules, seed, tiredOn: Today);   // S3 part 3 (run 506): club legs carry in and out
        }
        var r = _sim.Simulate(ht, at, WindowRules, seed, keepLog: true, tiredOn: Today);   // S3 part 3 (run 506)
        LastNationalResult = (r, Presentation.CompetitionBrand.National("FIBA Qualifiers"));   // run 587
        RecordNational(f, r, live: false, PlanNote(f.Home == NationalJobState.Code ? ht : at, f.Day));
        return null;
    }

    /// <summary>H383 (run 332): what of your saved plan today's twelve couldn't use ("" when it all held): a rotation whose
    /// starters aren't all here is left to the engine, and a captain who isn't here doesn't lead.
    /// H906 (run 564): the captain is named, and told once in a window or tournament (it came eight times in one World Cup).</summary>
    private string PlanNote(Team side, DateOnly day)
    {
        if (NationalJobState.Setup is not { } setup) return "";
        var ids = side.Roster.Select(p => p.Id).ToHashSet();
        var missing = new List<string>();
        if (setup.Depth is { } d)
            foreach (var id in d.Starters.Distinct().Where(id => !ids.Contains(id)))
                if (AnyPlayer(id) is { } p) missing.Add(p.Name);
        string note = "";
        if (setup.Depth != null && side.DepthChart == null)
            note = missing.Count > 0
                ? $"Your rotation wasn't used: {string.Join(", ", missing)} {(missing.Count == 1 ? "wasn't" : "weren't")} in today's twelve, so the five were picked for you. "
                : "Your rotation wasn't used (too few of its players were in today's twelve), so the five were picked for you. ";
        var lost = setup.Captains.Where(c => !ids.Contains(c)).Select(AnyPlayer).OfType<Player>().Select(p => p.Name).ToList();
        foreach (var name in lost)
        {
            string line = $"{name} is a captain but isn't in the twelve: name another on the Squad page.";
            if (!Inbox.Any(m => m.Date > day.AddDays(-30) && m.Body.Contains(line, StringComparison.Ordinal))) note += line + " ";
        }
        return note;
    }

    /// <summary>N1 (run 577): your nation learns the plan it ran at tip-off, as a club does. Each game is played on a copy of
    /// your saved plan, so what it learned is put back here. A nation you never set up has nothing to keep.</summary>
    private void LearnNationalPlan(TeamBox ours)
    {
        if (NationalSetupNow is { } setup) Familiarity.Keep(setup.Tactic, ours.Team.Tactic);
    }

    /// <summary>I6b: keep a national game's score for the window, and tell the coach.</summary>
    private void RecordNational(NationalFixture f, GameResult r, bool live, string planNote = "")
    {
        var job = NationalJobState;
        if (job.Code is not { } code) return;
        var g = new CoachedGame(f.Key, f.Group, f.Home, f.Away, r.Home.Points, r.Away.Points, f.Day, live);
        LearnNationalPlan(f.Home == code ? r.Home : r.Away);
        job.Games.Add(g);
        CountCaps(f.Home == code ? r.Home : r.Away);
        if (live) return; // you watched it: the box score follows
        bool won = g.Won(code);
        var box = f.Home == code ? r.Home : r.Away;
        var top = box.Lines.Where(l => l.Seconds > 0).OrderByDescending(l => l.Points).FirstOrDefault();
        string opp = (f.Home == code ? r.Away : r.Home).Team.City;
        Post($"{job.Name} {(won ? "beat" : "lost to")} {opp} {Math.Max(g.HomePts, g.AwayPts)}-{Math.Min(g.HomePts, g.AwayPts)}",
            (ClubGameToday && !CoachesNation(f) ? $"Your assistant took the {f.Group} qualifier ({(f.Home == code ? "at home" : "away")}) while you were with the club today. "
                : $"Your assistant ran the bench for the {f.Group} qualifier ({(f.Home == code ? "at home" : "away")}). ")
            + (top != null ? $"{top.Player.Name} led {job.Name} with {top.Points} points. " : "")
            + planNote
            + (ClubGameToday && !CoachesNation(f) ? "To coach a clash yourself, pick the nation for that game on the International page (Watch games on)."
                : "To coach your nation yourself, choose Watch live on the game's Pre-game page (Watch games on)."), "World");
    }

    /// <summary>I6b: after a window is played, your results move your reputation (wins above what the ranking expected).</summary>
    private void ReviewWindow(WindowRecord rec, IReadOnlyDictionary<string, double> pointsBefore)
    {
        var job = NationalJobState;
        if (job.Code is not { } code) return;
        var mine = rec.Games.Where(g => g.Home == code || g.Away == code)
            .Select(g => new CoachedGame(rec.Key, g.Round, g.Home, g.Away, g.HomePts, g.AwayPts, Today, false)).ToList();
        job.Games.RemoveAll(g => g.Key == rec.Key);
        job.CoachClub?.RemoveAll(id => id.StartsWith(rec.Key + "|", StringComparison.Ordinal));
        job.CoachNation.RemoveAll(id => id.StartsWith(rec.Key + "|", StringComparison.Ordinal)); // N4: the window's choices are spent
        if (mine.Count == 0) return;
        double rep = NationalGames.WindowReputation(mine, code, pointsBefore);
        Coach.Reputation = Math.Clamp(Coach.Reputation + rep, 0, 100);
        job.ReputationEarned = Math.Round(job.ReputationEarned + rep, 1);
        int w = mine.Count(g => g.Won(code));
        var (placeTitle, placeLine) = QualifiedLines(rec.Target);
        Post(placeTitle.Length > 0 ? placeTitle : $"{job.Name}: {w}-{mine.Count - w} in the {rec.Target} qualifiers' window",
            placeLine + $"Your {job.Name} went {w}-{mine.Count - w} in the window ({rec.Dates}). "
            + (rep > 0 ? $"Beating the ranking's expectations lifts your reputation by {rep:0.0}." : rep < 0 ? $"Falling short of the ranking's expectations costs you {-rep:0.0} reputation." : "About what the ranking expected: your reputation holds.")
            + $" Reputation now {Coach.Reputation:0}/100.", "World");
    }

    /// <summary>H959 (run 576): the cycle's last window decides who goes, and its letter leads with it: "Egypt are going to the World Cup".
    /// Empty before the last window. Reads only: the group page's own rule (<see cref="MyQualifyingGroup"/>).</summary>
    internal (string Title, string Line) QualifiedLines(string target)
    {
        var job = NationalJobState;
        if (job.Code == null || MyQualifyingGroup(NationalTeams.Ranked(this)) is not { Done: true, Mine: { } me } group || group.Target != target) return ("", "");
        string year = target[..4], where = $"{Ordinal(me.Pos)} in {group.Group}, {me.Won}-{me.Lost}";
        // The host goes whatever its results (review of PR #690): nothing was won.
        if (me.InPlace && group.Event == "World Cup" && int.TryParse(year, out int y) && WorldCup.EventIn(y)?.Where == job.Name)
            return ($"{job.Name} are going to the {group.Event}", $"We're in the {year} {group.Event} as its hosts. In qualifying: {where}.\n\n");
        return me.InPlace
            ? ($"{job.Name} are going to the {group.Event}", $"We've qualified for the {year} {group.Event}: {where}. That's what the federation asked for.\n\n")
            : ($"{job.Name} miss the {group.Event}", $"The last qualifying window is over and we aren't going to the {year} {group.Event}: {where}, outside the places.\n\n");
    }

    /// <summary>I6b: after a summer tournament your nation played, the federation's verdict: reputation, and perhaps the sack.</summary>
    private void ReviewTournaments(IReadOnlyList<WorldCupRecord> played)
    {
        var job = NationalJobState;
        foreach (var rec in played)
        {
            if (job.Code is not { } code || rec.Kind == "U23" || rec.Teams.All(t => t.Code != code)) continue;
            bool major = rec.Kind is "" or "WorldCup" or "Olympics";
            var (rep, sacked, verdict) = NationalGames.Review(rec, code, major);
            Coach.Reputation = Math.Clamp(Coach.Reputation + rep, 0, 100);
            job.ReputationEarned = Math.Round(job.ReputationEarned + rep, 1);
            int seed = NationalGames.SeedPlace(rec, code);
            string placing = Placing(rec, code);
            job.Verdicts.Add($"{rec.Short}: {placing}, seeded {Ordinal(seed)} of {rec.Teams.Count} · {verdict}");
            string repLine = rep > 0 ? $"Your reputation rises {rep:0.0}" : rep < 0 ? $"Your reputation falls {-rep:0.0}" : "Your reputation holds";
            if (!sacked)
            {
                Post($"{job.Name} at {rec.Short}: {placing}",
                    $"{job.Name} went in seeded {Ordinal(seed)} of {rec.Teams.Count} and finished {placing}. The federation is {verdict}. {repLine} (now {Coach.Reputation:0}/100).", "World");
                continue;
            }
            job.Past.Add(new NationalSpell(code, job.Name, job.Since ?? Today, Today, Sacked: true));
            Post($"{job.Name} have sacked you after {rec.Short}",
                $"{job.Name} went in seeded {Ordinal(seed)} of {rec.Teams.Count} and went {placing}. The federation has seen enough and has ended your time as head coach. "
                + $"{repLine} (now {Coach.Reputation:0}/100). Your club job isn't affected; other nations may call next October.", "World");
            job.Code = null; job.Name = ""; job.Since = null; job.Picks.Clear(); job.Games.Clear(); job.Setup = null; job.ClearSpell(); EndCallUp(); _nationalSide = null;
        }
    }
}

public sealed partial class GameSession
{
    private Team? _nationalSide;
    private string _nationalSideKey = "", _nationalSideQuick = "";
    /// <summary>Review (run 323): the side as built, while no setup is saved; a commit with nothing changed keeps none.</summary>
    private string? _nationalSideFresh;

    private static string SideKey(Team side) =>
        Persistence.SaveFile.ToJson(side.Tactic) + "|" + (side.DepthChart == null ? "" : Persistence.SaveFile.ToJson(side.DepthChart))
        + "|" + string.Join(",", side.CaptainIds.OrderBy(i => i));

    /// <summary>
    /// N1 (run 323): the national team you manage, as a team the Squad, Tactics and Rotation pages can show and edit, while you
    /// hold a national job (null otherwise). Its roster is your twelve (your picks, or the federation's); its tactic, depth chart
    /// and captains are your saved <see cref="NationalSetup"/>, so a change made on those pages is the one your nation plays with
    /// (<see cref="NationalSetupNow"/>). It is never in a league: nothing in the club world sees it.
    /// </summary>
    public Team? NationalSide
    {
        get
        {
            var job = NationalJobState;
            if (job.Code == null) { _nationalSide = null; _nationalSideKey = ""; return null; }
            // Building every nation is a world-wide pass: once a day, or when your picks change.
            string quick = $"{job.Code}|{Today.DayNumber}|{string.Join(",", job.Picks)}|{string.Join(",", job.CallUp?.Twelve ?? new())}";
            if (_nationalSide != null && _nationalSideQuick == quick) return _nationalSide;
            if (job.Code is not { } code || MyNation is not { } nation) { CommitNationalSide(); _nationalSide = null; _nationalSideKey = ""; return null; }
            _nationalSideQuick = quick;
            // H383 (run 332): while a qualifying window is next, the pages show the twelve the window can call on.
            if (MyNationNow is { } now) nation = now;
            string key = code + "|" + string.Join(",", nation.Squad.Select(x => x.Player.Id));
            if (_nationalSide != null && _nationalSideKey == key) return _nationalSide;
            CommitNationalSide();
            // Review (run 323): until you change something, nothing is saved and every game is the engine's own (as before
            // N1). The page shows your assistant's set-up, as a new club's does (Auto off), so the first change you make to
            // the system, a role or the rotation is the plan that's played.
            bool fresh = job.Setup == null;
            var setup = job.Setup ?? new NationalSetup();
            var side = new Team
            {
                Id = NationalSideId, City = nation.Name, Name = "", Abbreviation = code, Division = "FIBA",
                PrimaryColor = NationColours.Of(code).Primary, SecondaryColor = NationColours.Of(code).Secondary,
            };
            foreach (var x in nation.Squad) side.Roster.Add(x.Player);
            side.Tactic = setup.Tactic; // the saved object itself: the pages edit it in place
            // Run 350 review: no assistant's eye on the national side yet. Its games are played on other Team objects
            // (NationalTeam.Side, new ids per event), so misses shown here would not be the ones played; a national team
            // plans with the full read until the eye is keyed on the nation.
            side.DepthChart = setup.Depth;
            foreach (var c in setup.Captains) side.CaptainIds.Add(c);
            if (fresh) CoachAi.AssistantSetup(side);
            _nationalSideFresh = fresh ? SideKey(side) : null;
            _nationalSide = side; _nationalSideKey = key;
            return side;
        }
    }

    /// <summary>H383 (run 332): the next FIBA event on the calendar is a qualifying window (it comes before the next summer
    /// tournament, and no summer tournament is being played), so NBA clubs keep their players (K42). Read from the calendar,
    /// not your nation's entries: a nation out of the summer's tournament shows its full twelve from March to September.</summary>
    public bool NationalWindowAhead => !InSummerTournament
        && FibaCalendar.From(Today, 1).FirstOrDefault(e => e.Kind is not (FibaEventKind.U23 or FibaEventKind.Youth) && e.End > Today)?.Kind == FibaEventKind.Window;

    private (DateOnly Day, string Key, NationalTeam? Team, IReadOnlyList<NationalPick> Held)? _nationNowCache;

    /// <summary>H383 (run 332): your nation as its next games will see it: the window's twelve (<see cref="NationalTeams.For"/>
    /// with <c>window</c>) while <see cref="NationalWindowAhead"/>, otherwise <see cref="MyNation"/>. Worked out once a day.</summary>
    public NationalTeam? MyNationNow => NationNow().Team;

    /// <summary>H383: the players of your nation's full twelve their NBA clubs keep for the coming window (empty when no window
    /// is next).</summary>
    public IReadOnlyList<NationalPick> MyNationHeld => NationNow().Held;

    private (NationalTeam? Team, IReadOnlyList<NationalPick> Held) NationNow()
    {
        var job = NationalJobState;
        if (job.Code is not { } code) return (null, Array.Empty<NationalPick>());
        string key = code + "|" + string.Join(",", job.Picks) + "|" + string.Join(",", job.CallUp?.Twelve ?? new()) + "|" + InSummerTournament + "|" + (Employed ? HumanTeam.Id + ":" + HumanTeam.Roster.Count : "");
        if (_nationNowCache is { } c && c.Day == Today && c.Key == key) return (c.Team, c.Held);
        var full = MyNation;
        NationalTeam? team = full;
        IReadOnlyList<NationalPick> held = Array.Empty<NationalPick>();
        if (full != null && NationalWindowAhead && NationalTeams.For(this, Today, window: true).FirstOrDefault(t => t.Nation.Code == code) is { } w)
        {
            team = w;
            var ids = w.Squad.Select(x => x.Player.Id).ToHashSet();
            held = full.Squad.Where(x => !ids.Contains(x.Player.Id) && NationalTeams.HeldForWindows(this, x.Club)).ToList();
        }
        _nationNowCache = (Today, key, team, held);
        return (team, held);
    }

    /// <summary>N1: the national side's id (below every club's and every one-game national side's).</summary>
    public const int NationalSideId = -920_000;

    /// <summary>N1: your saved national setup, with any change made on the national side's pages taken in first (a page may
    /// replace the tactic or depth chart object rather than edit it). Null when you have no national job or never opened it.</summary>
    public NationalSetup? NationalSetupNow
    {
        get { CommitNationalSide(); return NationalJobState.Code == null ? null : NationalJobState.Setup; }
    }

    /// <summary>N1: copy the national side's tactic, depth chart and captains into the saved setup.</summary>
    private void CommitNationalSide()
    {
        if (_nationalSide is not { } side) return;
        var job = NationalJobState;
        if (job.Code == null || side.Abbreviation != job.Code) { _nationalSide = null; _nationalSideKey = ""; return; }
        if (job.Setup == null && _nationalSideFresh == SideKey(side)) return; // only looked at: nothing to keep
        _nationalSideFresh = null;
        var setup = job.Setup ??= new NationalSetup();
        setup.Tactic = side.Tactic;
        setup.Depth = side.DepthChart;
        setup.Captains = side.CaptainIds.OrderBy(i => i).ToList();
    }
}

public sealed partial class GameSession
{
    private (DateOnly Day, string Code, int Played, bool Held, MyGame? Game)? _natNextCache;

    /// <summary>
    /// N1b (run 325): your nation's next qualifier still to be played (this window or the next one), as the Tactics page reads a
    /// club's next game: the opponent is that nation's twelve as they'd stand on the window's first day. Null with no national
    /// job, between cycles, or when your nation isn't ranked. Reads only (the window's group draw is kept only when it is
    /// played) and is worked out once a day. During a summer tournament it is that tournament's next game (H980, run 580).
    /// </summary>
    public MyGame? MyNationalNextGame
    {
        get
        {
            var job = NationalJobState;
            if (job.Code is not { } code) return null;
            if (_natNextCache is { } c && c.Day == Today && c.Code == code && c.Played == job.Games.Count && c.Held == InSummerTournament) return c.Game;
            // H980 (run 580): this summer's tournament first, while it is being played: the plan on the page is for that game.
            if (InSummerTournament && MyTournamentNext is { Next: { } t, NextHome: { } th, NextAway: { } ta } tour)
            {
                bool home = t.Home == code;
                var cup = new MyGame(t.Day, home ? ta : th, home, TitleShort(tour.Title), t.Group, null, null, null) { Neutral = true };
                _natNextCache = (Today, code, job.Games.Count, true, cup);
                return cup;
            }
            MyGame? game = null;
            var h = World.International;
            foreach (var w in FibaCalendar.From(Today, 2).Where(e => e.Kind == FibaEventKind.Window && e.End > Today).OrderBy(e => e.Start).Take(2))
            {
                if (h.Windows.Any(x => x.Key == Qualifying.KeyOf(w))) continue; // already played
                var teams = NationalTeams.For(this, w.Start < Today ? Today : w.Start);
                var ranked = FibaRanking.Apply(teams, FibaRanking.Current(h, teams));
                if (ranked.All(t => t.Nation.Code != code || t.Rank <= 0)) break;
                var f = Qualifying.FixturesOf(Qualifying.CycleFor(h, w, ranked, keep: false), w)
                    .Where(x => (x.Home == code || x.Away == code) && x.Day >= Today
                                && !job.Games.Any(g => g.Key == x.Key && g.Home == x.Home && g.Away == x.Away))
                    .OrderBy(x => x.Day).FirstOrDefault();
                if (f == null) continue;
                string oppCode = f.Home == code ? f.Away : f.Home;
                if (ranked.FirstOrDefault(t => t.Nation.Code == oppCode) is not { } opp) break;
                game = new MyGame(f.Day, NationalGames.TeamOf(opp, NationalOpponentId), f.Home == code,
                    $"{Qualifying.TargetOf(w)} qualifiers", f.Group, null, null, null);
                break;
            }
            // H1001 (run 586): from the draw in April the summer's first game is known: the pages prepared for November until the day it opened.
            if (DrawnFirstGame(code) is { } first && (game == null || first.Date < game.Date)) game = first;
            _natNextCache = (Today, code, job.Games.Count, InSummerTournament, game);
            return game;
        }
    }

    /// <summary>H1001 (run 586): your nation's first group game in a World Cup or continental championship that is drawn and not yet begun,
    /// or null. The groups' first day pairs first with last and second with third (<see cref="Qualifying.Rounds"/>), as the tournaments play it.</summary>
    private MyGame? DrawnFirstGame(string code)
    {
        if (InSummerTournament) return null;
        foreach (var d in UpcomingDraws())
        {
            if (FibaCalendar.InYear(d.Year).FirstOrDefault(e => e.Name == d.Key) is not { } ev || ev.Start <= Today) continue;
            // Review: as the tournament will read the draw: a nation gone from the field since is replaced in its slot.
            var field = ev.Kind == FibaEventKind.WorldCup ? WorldCup.Setup(this, d.Year)?.Field : Continentals.FieldFor(this, ev).Field;
            if (field == null || TournamentDraw.Keep(d.Groups, field.Select(t => t.Nation.Code).ToList()) is not { } groups) continue;
            int g = groups.FindIndex(x => x.Contains(code));
            if (g < 0) continue;
            var (home, away) = Qualifying.Rounds(groups[g])[0].FirstOrDefault(x => x.Home == code || x.Away == code);
            if (home == null || away == null) continue;   // a group of odd size: he sits the first day out
            string other = home == code ? away : home;
            if (field.FirstOrDefault(t => t.Nation.Code == other) is not { } opp) continue;
            return new MyGame(ev.Start, NationalGames.TeamOf(opp, NationalOpponentId), home == code, d.Short, WorldCup.GroupName(g), null, null, null) { Neutral = true };
        }
        return null;
    }

    /// <summary>N1b: the id of the opponent side built for the Tactics page's read (never in a league or a game).</summary>
    public const int NationalOpponentId = -920_001;
}

public sealed partial class GameSession
{
    /// <summary>N1b (run 325): one of your national team's captains (up to <see cref="College.Captaincy.Count"/>).</summary>
    public bool IsNationalCaptain(Player p) => NationalSide is { } side && side.CaptainIds.Contains(p.Id);

    /// <summary>N1b: why a player can't be named (or un-named) your nation's captain now, or null when he can.</summary>
    public string? NationalCaptaincyBlocked(Player p, Team? on = null)
    {
        // Run 421: the U23 side keeps its own captains (the Squad page passes the side it shows).
        if ((on is { Id: U23SideId } ? U23Side : NationalSide) is not { } side) return "You don't coach a national team.";
        if (!side.Roster.Contains(p)) return "Only the twelve can captain the side.";
        if (!side.CaptainIds.Contains(p.Id) && side.CaptainIds.Count(id => side.Roster.Any(x => x.Id == id)) >= College.Captaincy.Count)
            return $"You have {College.Captaincy.Count} captains: take the captaincy from one of them first.";
        return null;
    }

    /// <summary>N1b: name a national captain, or take it back. The captains are kept with your saved national setup (and go on
    /// every side it dresses). Returns the line shown on the Squad page.</summary>
    public string ToggleNationalCaptain(Player p, Team? on = null)
    {
        if (NationalCaptaincyBlocked(p, on) is { } why) return why;
        var side = (on is { Id: U23SideId } ? U23Side : NationalSide)!;
        string last = p.Name.Split(' ').Last();
        bool had = side.CaptainIds.Remove(p.Id);
        if (!had) side.CaptainIds.Add(p.Id);
        SaveNow();
        string of = side.Id == U23SideId ? $"{side.City} U23" : side.City;
        return had ? $"{last} is no longer a captain of {of}." : $"{last} will captain {of}.";
    }
}
