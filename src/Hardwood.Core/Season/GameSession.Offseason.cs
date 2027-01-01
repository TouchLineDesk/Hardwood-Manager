using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>The offseason: its start, awards, the summer's steps and its end. (Moved out of GameSession.cs; no logic changes.)</summary>
public sealed partial class GameSession
{
    // ------------------------------------------------------------------------------------------
    // Offseason
    // ------------------------------------------------------------------------------------------
    /// <summary>A club legend's games for it before the farewell (H659): six seasons' worth, the Hall's number-retiring rule.</summary>
    public const int FarewellGames = 6 * 60;

    /// <summary>H659 (run 501): a club legend's retirement says goodbye. Devin Booker retired from Phoenix after 19 seasons and
    /// 28,607 points in one line: "Retirements: Devin Booker, Miles Bridges have retired." Empty when none of them was one.</summary>
    internal string LegendFarewells(IEnumerable<Player> ours)
    {
        var lines = new List<string>();
        foreach (var p in ours)
        {
            if (!League.Careers.TryGetValue(p.Id, out var c)) continue;
            int here = c.GamesByTeam.GetValueOrDefault(HumanTeam.Id);
            if (here < FarewellGames)
            {
                if (AmongTheGreats(p, c)) lines.Add(FarewellLine(p, c, HumanTeam));   // H981: LeBron James had one season with you, and one line
                continue;
            }
            // H961 (run 576): the book doesn't know the clubs of every real season before the career (Miles Bridges' 550 games were all in
            // Charlotte): "more than for anyone else" only when no club could have had more of them.
            bool longest = c.GamesByTeam.Values.Max() == here, most = c.SurelyMost(HumanTeam.Id) && (c.RealHonours || !People.SecondCareers.IsReal(p));   // a real man the career book has nothing on had a past too
            bool counted = !RealWorld.RealCareers.Unrecorded(p.Name);   // H1006: "3 seasons" was only the part played here
            lines.Add($"{p.Name} leaves the game{(counted ? $" after {RealWorld.RealCareers.SeasonsText(p.Name, c)}, " : " after ")}{(here == c.Games && RealWorld.RealCareers.GamesKnown(p.Name, c) ? $"all {here:N0} of his games in your colours" : $"{here:N0} {(RealWorld.RealCareers.GamesKnown(p.Name, c) ? $"of his {c.Games:N0} games" : "games")} {(most ? "in your colours, more than for anyone else" : "in your colours")}")}. "
                + $"{(counted ? "Career" : "In the seasons played here")}: {c.Points:N0} points, {c.Rebounds:N0} rebounds, {c.Assists:N0} assists."
                + (c.Titles > 0 ? $" {c.Titles} title{(c.Titles == 1 ? "" : "s")}." : "")
                + (longest && !InCollege && PyramidLevelOf(HumanTeam) == 1 ? " If he makes the Hall of Fame, his number goes up in your rafters." : ""));
        }
        return lines.Count == 0 ? "" : "\n\n" + string.Join("\n\n", lines);
    }

    private void BeginOffseason()
    {
        foreach (var l in ActiveLoans.ToList()) EndLoan(l);   // run 488 (review): every loan is home before the summer's business
        KeepClosingSquads();   // run 534: for the next season preview (reads only)
        LogAbility();   // run 367: before the summer's development
        FoldRivalries(); // W5 (run 246): the finished season heats your rivalries (no random draw)
        World.ManagedClubId = Employed && Abroad && !InCollege ? HumanTeam.Id : null;
        World.BarredFromManaged = BarredFromYou;   // H338 (run 407)
        var collegeBefore = Employed && InCollege ? HumanTeam.Roster.ToList() : null;
        NewWindow();
        var outcome = new SeasonOutcome { Standings = Standings, Midseason = Midseason };
        outcome.RegularSeason.AddRange(Results.Values);
        Postseason!.FillOutcome(outcome);

        Phase = SessionPhase.Offseason;
        SummerBegan = Today;   // run 458 (K79): the summer's own first day, for the jump once the summer's clock has moved
        MarkFacilityDecider();
        Offseason = new Offseason(League, outcome, Stats, _rng) { HumanTeamId = ControlledTeamId, PendingCommitments = PendingCommitments, BarredFromHuman = BarredFromYou };
        DraftBoard.Clear();   // run 365: a new class, a new board
        int firstNewStaff = League.NextStaffId;
        Offseason.Begin();
        SecondCareersSummer(Offseason.Season + 1, firstNewStaff); // W4 (run 243): retirees join the book; some new staff candidates are former players
        _summerNotes = new();
        if (Employed && Offseason.Report.StaffLeft.Count > 0)
            SummerNote($"{Count(Offseason.Report.StaffLeft.Count, "staff contract")} ran out",
                string.Join("\n", Offseason.Report.StaffLeft.Select(st => $"{st.Name} ({Staff.RoleWords(st.Role, CollegeWords)}) has left: his contract ended without an extension."))
                + "\n\nHire replacements on the Staff & Training page; interview candidates first.", "Staff");
        CoachGrowth();
        // The world's summer starts too: overseas contracts end and some players enter the shared free-agent pool.
        var recruiting = World.College?.Season.Recruiting;
        World.BeginSummer(Offseason.Season + 1, _sim, League.FreeAgents);
        SecondGenerationSummer(Offseason.Season + 1); // W3 (run 231): sons of retired players in the new classes; no random draw
        Hardwood.Core.World.WorldMarket.Attach(World, Offseason, _sim);
        // H108 (run 112): "overseas" means clubs abroad; players leaving G League or pyramid clubs aren't listed here.
        var abroad = World.LeftClub.Where(x => x.player.CurrentAbility >= Hardwood.Core.World.GameWorld.NablCalibre
                && World.LeagueOf(x.from) is { } lc && !Hardwood.Core.World.UsaPyramid.IsPyramid(lc.Key)).OrderByDescending(x => x.player.CurrentAbility).Take(8).ToList();
        if (abroad.Count > 0 && !InCollege)
            SummerNote("Overseas free agents", "These players' overseas contracts have ended and they're free to sign anywhere:\n"
                + string.Join("\n", abroad.Select(x => $"{x.player.Name} ({x.player.PrimaryPosition}, {x.player.Age(Offseason.Date)}, {x.player.CurrentAbility} CA), last with {x.from.FullName}")), "World");
        Offseason.AiReSignAll(exceptTeamId: ControlledTeamId);
        // Seniors who committed during the season sign before free agency opens (decision #157).
        SignCommittedGraduates(recruiting);
        // Danny's draft (D40, real careers): the lottery runs now, and the picks are made before free agency opens.
        if (CollegeDraft.SetUp(Offseason, League, World, _rng)) AnnounceDraftLottery();

        AnnounceAwards(Offseason.Summary!);
        PlanHonourNights(); // run 453: the Hall's induction night, jersey nights and statues
        PostGreatFarewells(); // H981 (run B2)
        PostAlmanac(); // W2 (run 225): the season's almanac, after the summer's retirements and Hall of Fame
        FacilitiesSummerNews();
        // Run 42 (review #12, Top fix 1): in the NBA the summer's notes ride in "Contract decisions"; elsewhere they post as before.
        bool fold = Employed && collegeBefore == null && !Abroad;
        if (!fold) FlushSummerNotes();
        PruneAlumni();
        PruneTies(); // career ties (run 396): ties of players who left the game
        RefreshProPitch();
        if (!Employed) return; // out of work: the rest of these messages are about your team
        if (collegeBefore != null)
        {
            // College (C2): no contracts. Seniors graduate into the pros and the signed class enrolls (#162).
            var now = HumanTeam.Roster.ToHashSet();
            var left = collegeBefore.Where(p => !now.Contains(p)).ToList();
            _myGraduates = left.Select(p => p.Id).ToHashSet();
            var joined = HumanTeam.Roster.Where(p => !collegeBefore.Contains(p)).OrderByDescending(p => p.CurrentAbility).ToList();
            BoostersSummerNote(); // CS7 (run 170)
            Post("Graduation and enrollment",
                (left.Count > 0 ? $"Graduated into the pros: {string.Join(", ", left.Select(p => $"{p.Name} ({p.PrimaryPosition}, {p.CurrentAbility})"))}." : "Nobody graduated this year.")
                + "\n\n" + (joined.Count > 0 ? $"Your new class: {string.Join(", ", joined.Select(p => $"{p.Name} ({p.PrimaryPosition}, CA {p.CurrentAbility}, {NewcomerPotential(p)}{(World.College?.WalkOnIds.Contains(p.Id) == true ? ", walk-on" : "")})"))}." : "No new players enrolled.")
                + $"\n\nNext season by class: {ClassCounts()}."
                + $"\n\nRoster: {HumanTeam.Roster.Count} players. The pros' summer runs until the new season; your program has nothing to sign, so press Continue to move it along.", "Roster");
            return;
        }
        if (Abroad)
        {
            _summerRoster = HumanTeam.Roster.Select(p => p.Id).ToList();
            var waiting = MyExpiring;
            Post("Summer: contract decisions", (waiting.Count == 0 ? "No contracts expire this summer." :
                    $"{waiting.Count} contract{(waiting.Count == 1 ? " is" : "s are")} up: {string.Join(", ", waiting.Select(p => $"{p.Name} (asks {Budgets.Wage(DemandOf(p).Wage)})"))}. Talk to {(waiting.Count == 1 ? "him" : "them")} on the Offseason page, or let {(waiting.Count == 1 ? "him" : "them")} go.")
                + (GoingUpToTop ? $"\n\nNext season you play in the {Hardwood.Core.Names.Brand.Top}, so its free agents will talk to you once free agency opens, after the draft. Your budget is next season's ({MyBudgetLine})."
                    : $"\n\nFree agents can be signed all summer within your budget ({MyBudgetLine}).")   // H804 (run 597)
                + $" Anyone you haven't renewed leaves when the summer ends, and the season can't start with fewer than {MyRosterMin}"
                + (Delegated.Signings ? " (your sporting director makes up the numbers if you leave it short)." : ": sign them yourself, or hand the summer signings to your sporting director (Staff page, Delegate).") , "Roster");
            return;
        }

        var retired = Offseason.Report.Retired.Where(p => p.InjuryHistory != null).ToList();
        var ours = Offseason.Report.Retired.Where(p => HumanTeamHad(p)).ToList();
        if (ours.Count > 0) Post("Retirements", string.Join(", ", ours.Select(p => p.Name)) + (ours.Count == 1 ? " has" : " have") + " retired." + LegendFarewells(ours), "Roster");
        // H229 (run 232, the review of PR #301): a rookie extension's raise lands on your payroll this summer, so say so.
        var raises = Offseason.Report.RookieExtensions.Where(x => x.team == HumanTeam).ToList();
        if (raises.Count > 0) Post(raises.Count == 1 ? $"{raises[0].player.Name}'s extension starts" : "Rookie extensions start",
            string.Join("\n", raises.Select(x => $"{x.player.Name}'s rookie deal is over and the extension he signed starts: ${x.from / 1e6:F2}M → ${x.to / 1e6:F2}M a season for {x.player.Contract!.Years} more seasons."))
            + $"\n\nPayroll now ${ContractMarket.Payroll(HumanTeam) / 1e6:F1}M.", "Roster");
        if (Offseason.Report.Lottery is { } lottery)
        {
            int ourPick = lottery.Order.IndexOf(HumanTeam) + 1;
            Post("Draft lottery results",
                $"You pick {Ordinal(ourPick)} in the first round." + (lottery.Jumps.Count > 0 ? "\n" + string.Join("\n", lottery.Jumps.Select(j => $"{j.team.Abbreviation} moved from {Ordinal(j.preLotterySlot)} to {Ordinal(j.pick)}")) : ""), "League");
        }
        var staffGone = Offseason.Report.StaffReleased.Where(x => x.team == HumanTeam).Select(x => $"{x.staff.Name} ({Staff.RoleWords(x.staff.Role, CollegeWords)})").ToList();
        if (staffGone.Count > 0) Post("Staff contracts expired", $"{string.Join(", ", staffGone)} left at the end of their deals. Hire replacements from the staff market.", "Staff");
        var expiring = Offseason.Expiring[HumanTeam.Id];
        var dev = Offseason.Report.Development.Where(d => d.Player.TeamId == HumanTeam.Id && Math.Abs(d.NewCa - d.OldCa) >= 6).OrderByDescending(d => d.NewCa - d.OldCa).ToList();
        if (dev.Count > 0) SummerNote("Player development since the autumn", string.Join("\n", dev.Select(d => $"{d.Player.Name}: {(d.NewCa > d.OldCa ? "+" : "")}{d.NewCa - d.OldCa} ability{LateBloomerNote(d)}")), "Roster");
        var notes = _summerNotes ?? new();
        _summerNotes = null;
        Post("Contract decisions",
            (expiring.Count == 0 ? "No contracts expire this summer." : $"{expiring.Count} contracts have expired: {string.Join(", ", expiring.Select(p => $"{p.Name} (asks {Budgets.Money(DemandOf(p).Wage)}{RenewalPersonalityNote(p)})"))}. Talk to each one or release him, then continue to free agency.")
            + $"\n\nThe owner has set next season's budget: {MyBudgetLine}."
            + string.Concat(notes.Select(n => $"\n\n{n.title}:\n{n.body}")), "Roster");
    }

    /// <summary>W7b (run 253): a late bloomer's summer jump says so (", a late bloomer at 25").</summary>
    private static string LateBloomerNote(DevelopmentReport d) =>
        d.NewCa - d.OldCa >= 6 && d.Age is >= 24 and <= Hardwood.Core.People.Personalities.LateBloomerShownTo && Hardwood.Core.People.Personalities.IsLateBloomer(d.Player) ? $": a late bloomer, at {d.Age}" : "";

    /// <summary>W7b (run 253): why his renewal ask is what it is, only when who he is really moved it (the league's
    /// maximum and floor can swallow the change) and only for a player who will talk at all.</summary>
    private string RenewalPersonalityNote(Player p)
    {
        if (Offseason.WontReSign(p) || p.TeamId != HumanTeam.Id) return "";
        long with = DemandOf(p).Wage;
        long without = ContractTalks.Demand(p, HumanTeam, ContractDate, MyTalksScale, League.Finance, renewal: true, floor: MyAskingFloor(p), personality: false).Wage;
        if (with > without * 1.005) return "; a mercenary: he asks more to stay";
        if (with < without * 0.995)
        {
            bool loyal = Hardwood.Core.People.Personalities.IsLoyal(p), home = Hardwood.Core.People.Personalities.IsHomebody(p);
            if (loyal || home)
                return loyal && home ? "; loyal and a homebody: a discount to stay" : loyal ? "; loyal: a discount to stay" : "; a homebody: a discount to stay";
        }
        return "";
    }

    /// <summary>The summer's smaller notes (staff whose deals ran out, your growth as a coach, overseas free agents, player
    /// development), gathered while the offseason opens so an NBA summer brings one message, not five (run 42).</summary>
    private List<(string title, string body, string category)>? _summerNotes;

    private void SummerNote(string title, string body, string category)
    {
        if (_summerNotes != null) _summerNotes.Add((title, body, category));
        else Post(title, body, category);
    }

    private void FlushSummerNotes()
    {
        var notes = _summerNotes;
        _summerNotes = null;
        if (notes != null) foreach (var (t, b, c) in notes) Post(t, b, c);
    }

    private void AnnounceAwards(SeasonSummary summary)
    {
        var a = summary.Awards;
        if (a == null) return;
        var all = League.AllActivePlayers.Concat(League.FreeAgents).Concat(League.Retired).ToDictionary(p => p.Id);
        string Name(int? id) => id is { } i && all.TryGetValue(i, out var p) ? p.Name : "-";
        string Voting(List<VoteLine> v) => string.Join("\n", v.Take(5).Select((l, i) => $"{i + 1}. {l.Name} ({l.Team}) {l.Share * 100:F0}% — {l.StatLine}"));
        // Run 454 (awards night, `danny-choices-dec16`): the one message (critic review #4) tells the night: the stage, the
        // MVP's presenter (a Hall of Famer) and each winner's acceptance line (a stable hash, no draw).
        string? City(int? id) => id is { } i && all.TryGetValue(i, out var p) && p.TeamId is { } t ? League.Teams.FirstOrDefault(x => x.Id == t)?.City : null;
        bool Champ(int? id) => id is { } i && all.TryGetValue(i, out var p) && p.TeamId == summary.ChampionTeamId;
        string Said(int? id, string award) => id is { } i && all.TryGetValue(i, out var p) ? $"\n{p.Name}: {AwardsNight.Speech(p.Name, award, summary.Season, City(id), Champ(id) || AwardsNight.HasRing(League, i) || p.TeamId == null)}" : "";
        var parts = new List<string> { AwardsNight.Opening($"The {Hardwood.Core.Names.Brand.TopShort}", AwardsPresenter(summary.Season)) };
        parts.Add($"MVP: {Name(a.Mvp)}{Said(a.Mvp, "MVP")}\n{Voting(a.MvpVoting)}");
        if (a.RoyVoting.Count > 0) parts.Add($"Rookie of the Year: {Name(a.Roy)}{Said(a.Roy, "ROY")}\n{Voting(a.RoyVoting)}");
        parts.Add($"Defensive Player of the Year: {Name(a.Dpoy)}{Said(a.Dpoy, "DPOY")}\n{Voting(a.DpoyVoting)}");
        if (a.SixthManVoting.Count > 0) parts.Add($"Sixth Man of the Year: {Name(a.SixthMan)}{Said(a.SixthMan, "Sixth Man")}\n{Voting(a.SixthManVoting)}");
        if (a.CoachOfYearTeamId is { } coy) parts.Add($"Coach of the Year: {(a.CoachOfYearName.Length > 0 ? a.CoachOfYearName + ", " : "")}{League.TeamById(coy).FullName}. {a.CoachOfYearNote}"
            + (coy == HumanTeam.Id ? $" That's you. Your speech: {AwardsNight.Speech(a.CoachOfYearName, "Coach", summary.Season, null)}" : ""));
        parts.Add(string.Join("\n", a.AllLeague.Select((t, i) => $"All-League {(i == 0 ? "first" : i == 1 ? "second" : "third")} team: {string.Join(", ", t.Select(id => Name(id)))}")));
        if (summary.FinalsMvpPlayerId is { } fm) parts.Add($"Finals MVP: {Name(fm)} ({League.TeamById(summary.ChampionTeamId).FullName}).");
        var ours = a.AllLeague.SelectMany(t => t).Where(id => all.TryGetValue(id, out var p) && p.TeamId == HumanTeam.Id).Select(id => Name(id)).ToList();
        if (ours.Count > 0) parts.Insert(1, $"Your All-League honourees: {string.Join(", ", ours)}.");
        PostPro($"Awards night: {Name(a.Mvp)} is MVP", string.Join("\n\n", parts), "Awards",
            $"The {Hardwood.Core.Names.Brand.TopShort}'s MVP is {Name(a.Mvp)}; Defensive Player of the Year {Name(a.Dpoy)}.");   // run 472: the digest's line
        // K89 (run 532): your own award, or your player's, isn't a line in the league's message only.
        if (InNabl && Job.HiredSeason <= summary.Season)
        {
            var won = new List<(string, string)>();
            foreach (var (id, what) in new[] { (a.Mvp, "MVP"), (summary.FinalsMvpPlayerId, "Finals MVP"), (a.Dpoy, "Defensive Player of the Year"), (a.Roy, "Rookie of the Year"), (a.SixthMan, "Sixth Man of the Year") })
                if (id is { } i && all.TryGetValue(i, out var p) && p.TeamId == HumanTeam.Id) won.Add((p.Name, what));
            TellProHonours(Hardwood.Core.Names.Brand.TopShort, a.CoachOfYearTeamId == HumanTeam.Id && a.CoachOfYearName == Coach.Name, a.CoachOfYearNote, won);
        }
        // Run 453 (honours at the arena): the Hall class and the retired jerseys are told on their own nights (PlanHonourNights).
    }

    /// <summary>Run 454: the Hall of Famer who hands over the MVP (one of the three highest Hall scores still in the save, by
    /// a stable hash of the season), or null with nobody in the Hall.</summary>
    private string? AwardsPresenter(int season)
    {
        // Review (PR #535): not this summer's class, who is enshrined on its own night in September.
        var top = League.HallOfFame.Where(h => Offseason?.Report.HallOfFame.All(p => p.Id != h.PlayerId) ?? true).OrderByDescending(h => h.Score).ThenBy(h => h.PlayerId)
            .Select(h => AnyPlayer(h.PlayerId)).Where(p => p != null).Take(3).ToList();
        return top.Count == 0 ? null : top[(int)((uint)(season * 2654435761u) % (uint)top.Count)]!.Name;
    }

    /// <summary>
    /// The inbox line for a Hall of Fame induction. H36 (bug hunt, Nov 16; run 79): a real veteran's career is seeded with
    /// his real points and MVP / Finals MVP awards only (<see cref="RealWorld.RealCareers"/>), so his titles and All-Star
    /// selections count only the seasons played here; the line says so instead of "0 titles, 0 All-Star selections".
    /// </summary>
    public static string HallOfFameLine(Player h, CareerTotals c)
    {
        static string N(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";
        if (RealWorld.RealCareers.Unrecorded(h.Name))   // H1006
            return $"Hall of Fame: {h.Name} is inducted. In the seasons played here: {c.Points:N0} points, {N(c.Mvps, "MVP", "MVPs")}, {N(c.Titles, "title", "titles")}, {N(c.AllStars, "All-Star selection", "All-Star selections")}.";
        var line = $"Hall of Fame: {h.Name}, inducted after {Hardwood.Core.Presentation.Articles.With(c.Seasons)}-season career: {c.Points:N0} points, {N(c.Mvps, "MVP", "MVPs")}";
        // H496 (run 372): a career started since v0.359.0 counts his real titles and All-Star games too.
        if (c.RealHonours || !RealWorld.RealCareers.Players.ContainsKey(h.Name))
            return line + (c.FinalsMvps > 0 && c.RealHonours ? $", {N(c.FinalsMvps, "Finals MVP", "Finals MVPs")}" : "") + $", {N(c.Titles, "title", "titles")}, {N(c.AllStars, "All-Star selection", "All-Star selections")}.";
        if (c.FinalsMvps > 0) line += $", {N(c.FinalsMvps, "Finals MVP", "Finals MVPs")}";
        line += ".";
        if (c.Titles > 0 || c.AllStars > 0)
            line += $" In the seasons played here: {N(c.Titles, "title", "titles")}, {N(c.AllStars, "All-Star selection", "All-Star selections")}.";
        return line;
    }

    private bool HumanTeamHad(Player p) => Stats.TryGetValue(p.Id, out var s) && s.TeamId == HumanTeam.Id;

    /// <summary>Move the offseason forward one phase: re-signing → draft (AI picks until you're on the clock) → free agency → new season.</summary>
    public void AdvanceOffseason()
    {
        if (Offseason == null) return;
        LeaveLiveGame();   // K65 (run 354): a tournament game left unfinished gives the plan back
        Offseason.HumanTeamId ??= ControlledTeamId; // a restored summer (a save made mid-draft) didn't carry it
        Offseason.BoardPick = ScoutsPick;
        // Clubs answer your summer applications at each step (#651), in work or out of it (H75, run 97).
        // N3a (run 326): while your nation's summer tournament holds the summer, the clubs' summer business is done.
        if (Offseason.Phase != OffseasonPhase.Complete) { if (Employed) CareerMarketStep(); else SummerJobMarket(); }
        if (!StoppedToWatch) DeniedMovesDay();   // K100 (run 558); W1: once for the summer's last step
        switch (Offseason.Phase)
        {
            case OffseasonPhase.ReSigning:
                Offseason.AdvanceToDraft();
                if (Offseason.CollegeDraftOn)
                {
                    SummerClockTo(SummerCalendar.DraftNight(SummerYear)); // run 458 (K79): draft night is its own day
                    // D40: the computer clubs pick until you're on the clock (or the draft is over).
                    Offseason.AutoDraftUntil(ControlledTeamId);
                    // Review #12, Top fix 1 (run 42): no separate "on the clock" message: the lottery message says how to pick,
                    // and the Offseason page's Draft tab and the assistant show the pick waiting.
                    if (Offseason.DraftComplete) AdvanceOffseason();
                    break;
                }
                if (League.Finance.OpenMarket)
                {
                    SummerClockTo(SummerCalendar.FreeAgencyOpens(SummerYear)); // run 458 (K79): no draft for you: free agency's day
                    OpenFreeAgencyOnTheOpenMarket();
                    break;
                }
                SummerClockTo(SummerCalendar.DraftNight(SummerYear));
                Offseason.AutoDraftUntil(ControlledTeamId);
                if (Offseason.DraftComplete) AdvanceOffseason();
                else Post("You're on the clock", $"Pick {Offseason.NextPickIndex + 1} (round {Offseason.CurrentRound}). {Offseason.Prospects.Count} prospects remain.", "Draft");
                break;
            case OffseasonPhase.Draft when Offseason.CollegeDraftOn:
                // Run 365 (review): a new job taken mid-draft whose pick is still to come: the draft stops at it first.
                if (Employed && Offseason.OnTheClock != HumanTeam && Offseason.PickOwners.Skip(Offseason.NextPickIndex).Contains(HumanTeam))
                {
                    Offseason.AutoDraftUntil(HumanTeam.Id);
                    break;
                }
                Offseason.AdvanceToFreeAgency(); // your scouts make any pick you haven't
                AnnounceDraft();
                SummerClockTo(SummerCalendar.FreeAgencyOpens(SummerYear)); // run 458 (K79): free agency opens on its own day
                // Run 338: the real world's college draft (D40) took this path, which skipped K1's start-of-free-agency choice,
                // so a relegated club's stars used their release clauses only at the summer's end, after every club had signed,
                // and opened the season unsigned (Zion Williamson, Brandon Ingram, Trae Young and Darius Garland on seed 2026).
                UseReleaseClauses();
                RelegationSales();   // U4 (run 483, K1): a club going down sells its rotation players up
                OpenFreeAgencyOnTheOpenMarket();
                break;
            case OffseasonPhase.Draft:
                SummerClockTo(SummerCalendar.FreeAgencyOpens(SummerYear));
                Offseason.AdvanceToFreeAgency();
                UseReleaseClauses();   // K1 (run 111): before anyone signs, so released stars are in the top league's pool
                RelegationSales();     // U4 (run 483, K1): a club going down sells its rotation players up
                SnapFreeAgencyClass(); // run 519: the tracker's top ten, before anyone moves
                Hardwood.Core.World.WorldMarket.AiMoves(World, Offseason, ControlledTeamId);
                Offseason.AiFreeAgency(ControlledTeamId);
                foreach (var (title, body) in World.News) PostWorld(title, body); MaybePostDigest(); // run 42: the summer's headlines wait (one digest a summer, at the new season)
                World.News.Clear(); World.CollegeTitles.Clear();
                var ours = Offseason.Report.Draft.Where(d => d.Team == HumanTeam).ToList();
                if (InNabl && !League.Finance.OpenMarket) Post("Draft complete", string.Join("\n", ours.Select(d => $"Round {d.Round}, pick {d.Pick}: {d.Player.Name} ({d.Player.PrimaryPosition}, age {d.Player.Age(Offseason.Date)}, {d.Player.CurrentAbility}/{d.Player.PotentialAbility})")) + $"\n\nFree agency is open. You have {HumanTeam.Roster.Count} players; {League.Finance.Describe(ContractMarket.Payroll(HumanTeam))}. Rosters need {League.Finance.RosterMin} to {League.Finance.RosterMax}.", "Draft");
                break;
            case OffseasonPhase.FreeAgency:
                int levelBefore = MyLevel; string leagueBefore = HumanLeagueName;
                // L5 (run 485, review): the money before the moves, which Complete() makes (EndSummer → Promote → Rescale).
                (long Revenue, long Budget)? moneyBefore = Employed && !InCollege && HumanTeam.Money.Ready ? (HumanTeam.Money.Revenue, HumanTeam.Money.WageBudget) : null;
                Offseason.DelegateSignings = Delegated.Signings;
                Offseason.DelegateStaff = Delegated.StaffHiring;
                if (Employed && (InNabl || GoingUpToTop)) Offseason.HumanBudgetCap = MySummerBudget;
                Offseason.HumanAskFloor = Employed && InNabl ? MyRelegationFloor : null;   // run 255: the director meets the same asks
                Offseason.HumanRosterMin = Employed && InNabl && GoingDown() ? GameWorld.RosterMinimum : null;
                World.DelegateSignings = Employed && Delegated.Signings;
                World.HumanClubId = Employed && !InCollege ? HumanTeam.Id : null;
                SummerClockTo(SummerCalendar.SummerCloses(SummerYear)); // run 458 (K79): the end-of-summer fill is dated when it happens
                LeagueMarketsSummer(opening: false);   // H1044 (run L3): the window's last deals, before the clubs fill their squads
                Offseason.Complete();
                TellUnsignedGreats();   // H981 (run B2): Jimmy Butler and Draymond Green went unsigned, and one line named them
                PostSummerSignings();
                CloseSummerOpenings();
                _summerLeagueBefore = (levelBefore, leagueBefore);
                _summerMoneyBefore = moneyBefore;
                if (NationalJobState.Code != null || StopToWatch && TournamentOf(Today.Year) != null)   // W1 (run 583): the summer may stand here a while
                {
                    NationalJobState.SummerLevelBefore = levelBefore; NationalJobState.SummerLeagueBefore = leagueBefore;
                    NationalJobState.SummerRevenueBefore = moneyBefore?.Revenue; NationalJobState.SummerBudgetBefore = moneyBefore?.Budget;
                }
                if (BeforeJumpCallUpStep()) break; // run 420: the Olympic qualifiers' or U23 Nations Cup's twelve first
                if (TournamentStep()) break; // N3a (run 326): your nation's summer tournament first
                if (WatchStop()) return; // W1 (run 583): and not saved: a save draws, and the career would play on differently
                FinishSummer();
                break;
            case OffseasonPhase.Complete:
                if (BeforeJumpCallUpStep()) break; // run 420
                if (TournamentStep()) break; // N3a: your nation's next game day
                if (WatchStop()) return; // W1
                FinishSummer();
                break;
        }
        SaveNow();
    }

    /// <summary>N3a (run 326): the club's level and league before the summer's end (for the promotion message). After a held
    /// summer they come from the save (<see cref="NationalCoaching.SummerLevelBefore"/>): the clubs have already moved.</summary>
    private (int Level, string League)? _summerLeagueBefore;
    /// <summary>L5 (run 485): your club's revenue and wage budget before the summer's moves (for the move message's money line).</summary>
    private (long Revenue, long Budget)? _summerMoneyBefore;

    /// <summary>The summer's end: the new season starts (after any summer tournament your nation played day by day).</summary>
    private void FinishSummer()
    {
        var job = NationalJobState;
        var (levelBefore, leagueBefore) = job is { SummerLevelBefore: { } lv, SummerLeagueBefore: { } lg } ? (lv, lg)
            : _summerLeagueBefore ?? (MyLevel, HumanLeagueName);
        var moneyBefore = job is { SummerRevenueBefore: { } rv, SummerBudgetBefore: { } bg } ? (rv, bg) : _summerMoneyBefore;
        _summerLeagueBefore = null; _summerMoneyBefore = null;
        job.SummerLevelBefore = null; job.SummerLeagueBefore = null; job.SummerTitle = null; job.SummerNextDay = null;
        job.SummerRevenueBefore = null; job.SummerBudgetBefore = null;
        long revenueBefore = moneyBefore?.Item1 ?? 0, budgetBefore = moneyBefore?.Item2 ?? 0;
        int clubBefore = Employed ? HumanTeam.Id : -1;
        StartNewSeason();
        if (!Employed) CarrySummerSearch();
        // Promotion and relegation happen at the end of the summer (decision #79).
        if (Employed && HumanLeagueName != leagueBefore)
        {
            bool up = MyLevel > 0 && MyLevel < levelBefore;
            // A relegated club's first season down is a rebuild: no mid-season sacking (critic review #5).
            // K7 (run 115): once per job; a second relegation is no free season.
            if (!up && !Job.RebuildUsed) { Job.ProtectedSeason = League.Season; Job.ProtectedReason = "rebuild"; Job.RebuildUsed = true; }
            Post(up ? $"Promoted to {Names.Words.TheLeague(HumanLeagueName)}!" : $"Relegated to {Names.Words.TheLeague(HumanLeagueName)}",   // H954 (bug run B12): "the"
                (up ? $"{HumanTeam.TheFullNameCap} go up from {Names.Words.TheLeague(leagueBefore)} to {Names.Words.TheLeague(HumanLeagueName)}. The owner has set new budgets and expectations for life at the higher level."
                   : $"{HumanTeam.TheFullNameCap} drop from {Names.Words.TheLeague(leagueBefore)} to {Names.Words.TheLeague(HumanLeagueName)}. Every contract has been cut to this league's pay scale (never below half), deals signed this summer too; the owner expects you to bounce back.")
                + (HumanTeam.Id == clubBefore ? MoveMoneyLine(up, revenueBefore, budgetBefore, leagueBefore) : ""), "Board");
        }
    }

    /// <summary>
    /// L5 (run 485): what a move between leagues does to the money, for the promotion or relegation message: revenue and the
    /// wage budget against last season's, the parachute going down, and a line on tight lower-division money. Empty when the
    /// money hasn't been set (an older save's first summer).
    /// </summary>
    internal string MoveMoneyLine(bool up, long revenueBefore, long budgetBefore, string leagueBefore)
    {
        var m = HumanTeam.Money;
        if (!m.Ready || revenueBefore <= 0) return "";
        static string M(long v) => Budgets.Money(v);
        string line = $" The money: revenue {M(m.Revenue)} this season and a wage budget of {M(m.WageBudget)} (in {Names.Words.TheLeague(leagueBefore)} they'd have been {M(revenueBefore)} and {M(budgetBefore)}).";
        if (up && m.Revenue > revenueBefore * 3 / 2) line += $" Promotion is the big money jump at this level: about {m.Revenue / (double)revenueBefore:0.0} times the revenue.";
        if (!up && m.Parachute > 0) line += $" A parachute of {M(m.Parachute)} comes on top this season, less each year after.";
        if (m.Tight) line += " Money is tight down here: the owner lets most of the revenue go on wages, so the gate, results and any player you sell decide whether the books balance.";
        return line;
    }
}
