using Hardwood.Core.International;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// N2 (run 334), reworked in run 366 (`danny-international-mockup-approved-dec5`: "pick my 12 from EVERY available player"). Four
/// weeks before a qualifying window your nation plays, the call-up opens empty; you name the twelve from every eligible player
/// and confirm it by the day before the window. A summer tournament's call-up opens with the tournament and is due before your
/// first game. If the twelve isn't confirmed on the deadline, or a confirmed pick can't play, <see cref="CallUpStopDue"/> holds
/// the game's buttons until you've settled it. A career driven without the buttons gets the assistant's twelve, as before. The
/// twelve feel a lift for the event. Nothing here draws: other nations' picks, and every stream, are unchanged.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>N2: your open call-up (null when none).</summary>
    public NationalCallUp? MyCallUp => NationalJobState.Code == null ? null : NationalJobState.CallUp;

    /// <summary>N2: once a day, after the windows are played: open a window's call-up, fix its twelve at the deadline, clear it once
    /// the window is over, and let old morale lines go.</summary>
    private void NationalCallUpDay()
    {
        var job = NationalJobState;
        int pruned = job.CallUpLines.RemoveAll(l => l.Until <= Today);
        if (job.Code is not { } code) { job.CallUp = null; return; }
        if (job.CallUp is { Summer: false } done && Today >= done.Ends) { job.CallUp = null; pruned++; }
        if (job.CallUp is { Summer: true }) { if (pruned > 0) RefreshInternationalMoods(); return; }
        var h = World.International;
        var w = FibaCalendar.InYear(Today.Year).Concat(FibaCalendar.InYear(Today.Year + 1))
            .Where(e => e.Kind == FibaEventKind.Window && Today >= e.Start.AddDays(-CallUps.WindowNotice) && Today < e.End
                        && h.Windows.All(x => x.Key != Qualifying.KeyOf(e)))
            .OrderBy(e => e.Start).FirstOrDefault();
        if (w != null && job.CallUp == null && _noCallUp != code + Qualifying.KeyOf(w) && NationPlaysWindow(code, w))
        {
            // N4 (run 335): the window's group draw holds from the call-up, so the games the call-up, the International page and
            // the clash choices name are the games played (the draw reads the ranking; before, it was kept on the first game day).
            var drawTeams = NationalTeams.For(this, w.Start);
            Qualifying.CycleFor(h, w, FibaRanking.Apply(drawTeams, FibaRanking.Current(h, drawTeams)), keep: true);
            OpenCallUp(Qualifying.KeyOf(w), CallUps.WindowName(w), summer: false, w.Start.AddDays(-1), w.End);
        }
        // Run 366: a confirmed pick who can't play the next game comes back to you, up to the window's last game day: the call-up
        // reopens with a message and the buttons wait. Read after the day's games, for tomorrow on.
        if (job.CallUp is { Confirmed: true, Summer: false } named && NextCallUpGame(named, Today.AddDays(1)) != null && PoolFor(named, Today.AddDays(1)) is { } tomorrow
            && named.Twelve.Any(id => tomorrow.All(x => x.Player.Id != id)))
        {
            named.Final = named.Confirmed = false;
            named.Asked = true;
            PostWithdrawals(named, tomorrow);
            _callUpPool = null;
        }
        if (job.CallUp is { Final: false, Summer: false } c && Today >= c.Deadline && c.Named < Today && (c.Confirmed || !c.Asked))
            FixCallUp(PoolFor(c, Today.AddDays(1)));
        else if (pruned > 0) RefreshInternationalMoods();
    }

    /// <summary>N2: whether your nation has a game in this window (a qualifying group's bye leaves it out).</summary>
    private bool NationPlaysWindow(string code, FibaEvent w)
    {
        var h = World.International;
        var teams = NationalTeams.For(this, w.Start);
        var ranked = FibaRanking.Apply(teams, FibaRanking.Current(h, teams));
        bool plays = ranked.Any(t => t.Nation.Code == code && t.Rank > 0)
            && Qualifying.FixturesOf(Qualifying.CycleFor(h, w, ranked, keep: false), w).Any(x => x.Home == code || x.Away == code);
        if (!plays && ranked.Any(t => t.Nation.Code == code && t.Rank > 0)) _noCallUp = code + Qualifying.KeyOf(w); // asked once a window, not every day of its two weeks (not saved)
        return plays;
    }

    private string? _noCallUp;

    /// <summary>The call-up opens: nobody is picked yet (run 366; until then your last twelve, or the federation's, stands in).</summary>
    private bool OpenCallUp(string key, string name, bool summer, DateOnly deadline, DateOnly ends, bool youth = false, int? ageLimit = null)
    {
        var job = NationalJobState;
        job.CallUp = new NationalCallUp
        {
            Key = key, Event = name, Summer = summer, Youth = youth, AgeLimit = ageLimit, Named = Today, Deadline = deadline < Today ? Today : deadline, Ends = ends,
        };
        _nationalSideQuick = "";
        _callUpPool = null;
        if (CallUpPool() is not { Count: >= NationalTeams.SquadSize } pool) { job.CallUp = null; return false; }
        string when = job.CallUp.BeforeJump ? $"before the summer ends: it's played {deadline:MMM d} on, and Continue waits for your twelve"
            : summer ? $"before the first game ({deadline:MMM d})" : $"by {job.CallUp.Deadline:MMM d}";
        string who = ageLimit is { } lim ? $"{pool.Count:N0} under-{lim}s can be called up ({YouthCups.EligibleLine(deadline.Year, lim)}), high-school prospects included"
            : youth ? $"{pool.Count:N0} under-23s can be called up ({U23Cup.EligibleLine(deadline.Year)})" : $"{pool.Count:N0} players can be called up";
        Post($"{job.Name}: the call-up for {name} is open",
            $"Pick your {(ageLimit is { } al ? $"U{al} " : youth ? "U23 " : "")}twelve on the International page {when}. {who}; your assistant can name a twelve for you."
            + (summer ? "" : ClashLines()), "World");
        return true;
    }

    /// <summary>
    /// Run 420 (`danny-pick-every-squad-dec12`: "should be able to select the players for all international competitions"): the
    /// events played whole at the summer's jump get a call-up too. Once the summer's business is done, if your nation is in this
    /// summer's Olympic qualifying tournaments or the U23 Nations Cup, its call-up opens and the summer holds (true) until the
    /// twelve is named: the buttons wait for a confirmed twelve (<see cref="CallUpStopDue"/>); the next step names it (a career
    /// driven without the buttons gets the assistant's twelve) and goes on (false). Nothing here draws.
    /// </summary>
    internal bool BeforeJumpCallUpStep()
    {
        var job = NationalJobState;
        if (job.Code is not { } code) return false;
        if (job.CallUp is { BeforeJump: true, Final: false })
            FixCallUp(CallUpPool()); // named: on to the summer's next event, if any (run 430: a youth event and the U23 Nations Cup can share a summer)
        if (InSummerTournament) return false; // a tournament walked day by day: its qualifiers are behind it
        int y = Today.Year;
        var newYear = CareerYearStart();
        var h = World.International;
        // Run 430: the summer's events played at the jump, in date order: the youth events (the U19 World Cup, your zone's U18
        // championship), the Olympic qualifying tournament, the U23 Nations Cup. The first your nation is in and hasn't named opens.
        var events = new List<(DateOnly Start, Func<(string Key, string Name, DateOnly Start, DateOnly End, bool Youth, int? Limit)?> Open)>();
        var zone = NationalTeams.ByCode(code)?.Zone;
        foreach (var ev in YouthCups.EventsIn(y))
        {
            var e = ev;
            events.Add((e.Start, () => e.Start < newYear && h.YouthCups.All(c => c.Year != y || c.Name != e.Name)
                                        && (YouthCups.ZoneOf(e) is not { } ez || ez == zone)
                                        && YouthCups.FieldOf(this, e).Any(t => t.Nation.Code == code)
                ? (YouthCups.KeyOf(e), $"the {YouthCups.ShortName(e.Name)}", e.Start, e.End, false, YouthCups.LimitOf(e)) : null));
        }
        if (Olympics.QualifyingIn(y) is { } oqt)
            events.Add((oqt.Start, () => oqt.Start < newYear && h.Olympics.All(o => o.Year != y) && Olympics.QualifyingNations(this, y).Contains(code)
                ? (CallUps.QualifyingKey(y), $"the Olympic qualifying tournament {y}", oqt.Start, oqt.End, false, null) : null));
        if (U23Cup.EventIn(y) is { } u)
            events.Add((u.Start, () => u.Start < newYear && h.U23Cups.All(c => c.Year != y) && U23Cup.FieldOf(this, y).Any(t => t.Nation.Code == code)
                ? (CallUps.U23Key(y), $"the U23 Nations Cup {y}", u.Start, u.End, true, null) : null));
        foreach (var (_, open) in events.OrderBy(e => e.Start))
        {
            if (open() is not { } c) continue;
            if (job.EventTwelves?.ContainsKey(c.Key) == true || job.CallUp is { Final: true } done && done.Key == c.Key) continue; // named already
            if (OpenCallUp(c.Key, c.Name, summer: true, c.Start, CareerYearStart(), c.Youth, c.Limit)) return true; // review: a pool too short skips to the next event
        }
        return false;
    }

    private (string Key, IReadOnlyList<NationalPick>? Pool)? _callUpPool;

    /// <summary>Run 366: who can be named for the open call-up, best first: fit for its first game, and for a window not kept by an
    /// NBA club (K42). Null with no call-up. Worked out once a day (a world-wide pass).</summary>
    public IReadOnlyList<NationalPick>? CallUpPool()
    {
        if (MyCallUp is not { } c) return null;
        string key = $"{NationalJobState.Code}|{c.Key}|{Today.DayNumber}|{Phase}|{(Employed ? HumanTeam.Id + ":" + string.Join(",", HumanTeam.Roster.Select(p => p.Id)) : "")}";
        if (_callUpPool is { } k && k.Key == key) return k.Pool;
        var pool = PoolFor(c, Today);
        _callUpPool = (key, pool);
        return pool;
    }

    /// <summary>Run 366 (second review): your nation's next game of the call-up's window from a day on (later cycles give it one or
    /// two games a window, not three), or null.</summary>
    private DateOnly? NextCallUpGame(NationalCallUp c, DateOnly from) =>
        MyNationalWindowGames.Where(g => g.Fixture.Key == c.Key && g.Fixture.Day >= from).Select(g => (DateOnly?)g.Fixture.Day).Min();

    /// <summary>Run 366: the day the picks must be fit for, seen from a day: the next game.</summary>
    public DateOnly CallUpDay(NationalCallUp c, DateOnly from) =>
        c.Summer ? (c.Deadline > from ? c.Deadline : from) : NextCallUpGame(c, from) ?? (c.FirstGame > from ? c.FirstGame : from);

    /// <summary>Run 366: your nation's first and last game days in a window (the window's own when it has none).</summary>
    public (DateOnly First, DateOnly Last) MyWindowDays(FibaEvent w, IReadOnlyList<NationalTeam> ranked)
    {
        var days = Qualifying.FixturesOf(Qualifying.CycleFor(World.International, w, ranked, keep: false), w)
            .Where(f => f.Home == NationalJobState.Code || f.Away == NationalJobState.Code).Select(f => f.Day).ToList();
        return days.Count == 0 ? (w.Start.AddDays(3), w.End.AddDays(-1)) : (days.Min(), days.Max());
    }

    private IReadOnlyList<NationalPick>? PoolFor(NationalCallUp c, DateOnly from)
    {
        // Run 430: a youth event's pool is its own (under the limit, the high-school prospects and the federation's academy included).
        if (c.AgeLimit != null)
            return YouthEventOf(c) is { } ev ? YouthCups.Teams(this, ev).FirstOrDefault(t => t.Nation.Code == NationalJobState.Code)?.Pool : null;
        var pool = NationalTeams.For(this, CallUpDay(c, from), window: !c.Summer).FirstOrDefault(t => t.Nation.Code == NationalJobState.Code)?.Pool;
        // Run 420: the U23 Nations Cup's call-up is under-23s only (by birth year, as the event counts them).
        return pool == null || !c.Youth ? pool : pool.Where(x => U23Cup.Eligible(x.Player, c.Deadline.Year)).ToList();
    }

    /// <summary>Run 430: the youth event a call-up is for, by its key.</summary>
    public static FibaEvent? YouthEventOf(NationalCallUp c) =>
        YouthCups.EventsIn(c.Deadline.Year).FirstOrDefault(e => YouthCups.KeyOf(e) == c.Key);

    /// <summary>Run 366: a game day reached with the call-up unsettled (a career driven without the buttons): the assistant settles it.</summary>
    private void SettleCallUp() { if (MyCallUp is { Final: false, Summer: false } c) FixCallUp(PoolFor(c, Today)); }

    /// <summary>Run 366: the twelve is confirmed and all of them can play.</summary>
    public bool CallUpReady => MyCallUp is { } c && (c.Final || c.Confirmed && c.Twelve.Count == NationalTeams.SquadSize
        && CallUpPool() is { } pool && pool.Select(x => x.Player.Id).ToHashSet() is var ids && c.Twelve.All(ids.Contains));

    /// <summary>Run 366: the twelve is due and isn't settled: the game's buttons wait (the summer stop's style). Core's own
    /// <see cref="AdvanceDay"/> never waits.</summary>
    public bool CallUpStopDue => MyCallUp is { Final: false } c
        && (c.Summer ? InSummerTournament && SummerNextGameDay != null || c.BeforeJump && HoldingBeforeJump
                     : Today >= c.Deadline && Phase != SessionPhase.Offseason && NextCallUpGame(c, Today) != null)
        && !CallUpReady && CallUpPool() is { Count: >= NationalTeams.SquadSize };

    /// <summary>Run 420: the summer is held for a call-up of an event played at the jump (the summer's business done).</summary>
    private bool HoldingBeforeJump => Phase == SessionPhase.Offseason && Offseason is { Phase: OffseasonPhase.Complete };

    /// <summary>Run 366: why a player can't be named for the open call-up ("Kept by Spurs", "Out until Dec 4"), or null.</summary>
    public string? CallUpBlocked(Player p, Team? club)
    {
        if (MyCallUp is not { } c || CallUpPool() is not { } pool) return null;
        _callUpIds = ReferenceEquals(_callUpIds.Pool, pool) ? _callUpIds : (pool, pool.Select(x => x.Player.Id).ToHashSet());
        if (_callUpIds.Ids.Contains(p.Id)) return null;
        if (c.Youth && !U23Cup.Eligible(p, c.Deadline.Year)) return "Over 23";
        if (c.AgeLimit is { } lim && !YouthCups.Eligible(p, c.Deadline.Year, lim)) return $"Over {lim}";
        if (!c.Summer && NationalTeams.HeldForWindows(this, club)) return $"Kept by {(club!.Name == "" ? club.City : club.Name)}";
        return WhyOut(p, CallUpDay(c, Today));
    }
    private (IReadOnlyList<NationalPick>? Pool, HashSet<int> Ids) _callUpIds = (null, new());

    private static string WhyOut(Player p, DateOnly day) => p.IsHurt(day) && p.Injury is { } inj ? $"Out until {inj.ReturnDate:MMM d}"
        : p.IsIneligible(day) ? "Ineligible" : "Not available";

    /// <summary>Run 366: tell the coach a confirmed pick can't go, and that the choice is his.</summary>
    private void PostWithdrawals(NationalCallUp c, IReadOnlyList<NationalPick> pool)
    {
        var ids = pool.Select(x => x.Player.Id).ToHashSet();
        var people = InternationalPeople();
        string Reason(Player p) => WhyOut(p, CallUpDay(c, Today.AddDays(1))) is var why && why.StartsWith("Out", StringComparison.Ordinal) ? "out" + why[3..] : "no longer available";
        var gone = c.Twelve.Where(id => !ids.Contains(id)).Select(id => people.TryGetValue(id, out var p) ? $"{p.Name} ({Reason(p)})" : "A player").ToList();
        Post($"{NationalJobState.Name}: replace {gone.Count} of your twelve", $"Can't go to {c.Event}: {string.Join(", ", gone)}. Pick who comes in on the International page.", "World");
    }

    /// <summary>Run 366: caps under you, from a game's box.</summary>
    private void CountCaps(Engine.TeamBox box)
    {
        var caps = NationalJobState.Caps ??= new();
        foreach (var l in box.Lines.Where(l => l.Seconds > 0)) caps[l.Player.Id] = caps.GetValueOrDefault(l.Player.Id) + 1;
    }

    /// <summary>N2: the deadline: the twelve are fixed from the players available today; a hurt pick withdraws.</summary>
    private void FixCallUp(IReadOnlyList<NationalPick>? availableBestFirst)
    {
        var job = NationalJobState;
        if (job.CallUp is not { Final: false } c || availableBestFirst == null) return;
        var people = InternationalPeople();
        (string Name, string Why) Describe(int id)
        {
            if (!people.TryGetValue(id, out var p)) return ("A player", "no longer eligible");
            string why = p.IsHurt(Today) && p.Injury is { } inj ? $"{inj.Name.ToLowerInvariant()}, out until {inj.ReturnDate:MMM d}"
                : p.IsIneligible(Today) ? "academically ineligible" : "no longer available";
            return (p.Name, why);
        }
        // Run 366: nothing picked (a career driven without the page): your standing picks among the available, then the best.
        foreach (var x in availableBestFirst) people.TryAdd(x.Player.Id, x.Player); // run 430: prospects and academy players too
        if (c.Twelve.Count == 0) c.Twelve = CallUps.Name(availableBestFirst, c.AgeLimit != null ? new List<int>() : c.Youth ? job.U23Picks ?? new() : job.Picks).Twelve;
        var (twelve, withdrawn) = CallUps.Fix(c, availableBestFirst, Describe);
        c.Twelve = twelve;
        c.Withdrawn = withdrawn;
        c.Cut = c.Provisional.Where(id => !twelve.Contains(id) && withdrawn.All(w => w.PlayerId != id)).ToList();
        c.Final = true;
        c.Provisional.Clear(); // an older save's sixteen is cut once
        // The summer's twelve are your picks from now on, with a withdrawn pick kept in place of the man who stood in for him.
        if (c.Summer)
        {
            var stand = withdrawn.Where(x => x.ReplacedBy != null).ToDictionary(x => x.ReplacedBy!.Value, x => x.PlayerId);
            var keep = twelve.Select(id => stand.GetValueOrDefault(id, id)).ToList();
            // Run 420: the U23 twelve is the U23 side's alone; an event played at the jump keeps the twelve named for it.
            if (c.AgeLimit != null) { } // run 430: a youth event's twelve is its own (kept in EventTwelves below)
            else if (c.Youth) job.U23Picks = keep; else job.Picks = keep;
            if (c.BeforeJump) (job.EventTwelves ??= new())[c.Key] = twelve.ToList();
        }
        // Run 430: a youth call-up moves no morale (a college career's results stay as they were).
        bool lines = c.AgeLimit == null;
        var cutSet = c.Cut.ToHashSet();
        if (lines) job.CallUpLines.RemoveAll(l => cutSet.Contains(l.PlayerId) && l.Effect > 0);
        foreach (var id in lines ? c.Cut : new List<int>())
            job.CallUpLines.Add(new CallUpLine(id, $"Cut from {job.Name}'s twelve for {c.Event}", CallUps.CutHit, Today, c.Ends.AddDays(CallUps.CutDays)));
        // Run 366: the lift comes with a place in the twelve (a reopened call-up starts its lines again).
        string called = $"Called up by {job.Name} for {c.Event}";
        if (lines) job.CallUpLines.RemoveAll(l => l.Reason == called || l.Effect < 0 && twelve.Contains(l.PlayerId));
        _callUpPool = null;
        foreach (var id in lines ? twelve : new List<int>()) job.CallUpLines.Add(new CallUpLine(id, called, CallUps.CalledUpLift, Today, c.Summer ? CareerYearStart() : c.Ends));
        if (!c.Summer) job.LastTwelve = twelve.ToList();
        string Name(int id) => people.TryGetValue(id, out var p) ? p.Name : "?";
        var body = new List<string> { $"The twelve for {c.Event}:", string.Join(", ", twelve.Select(Name)) + "." };
        if (withdrawn.Count > 0)
            body.Add("\nWithdrawn: " + string.Join("; ", withdrawn.Select(x => $"{x.Name} ({x.Why})" + (x.ReplacedBy != null ? $", {x.ReplacedName} takes his place" : ""))) + ".");
        if (c.Cut.Count > 0) body.Add($"\nCut: {string.Join(", ", c.Cut.Select(Name))}.");
        Post($"{job.Name}'s twelve for {c.Event}", string.Join("\n", body) + (c.Summer ? "" : ClashLines()), "World");
        RefreshInternationalMoods();
        _nationalSideQuick = "";
    }

    /// <summary>N2: the summer tournament's call-up, when the tournament opens (your nation is in it).</summary>
    private void OpenSummerCallUp(string key, string title, DateOnly firstGame)
    {
        var job = NationalJobState;
        if (job.Code == null || job.CallUp is { } existing && existing.Key == key) return;
        OpenCallUp(key, $"the {title}", summer: true, firstGame, CareerYearStart()); // the summer's call-up lasts to the jump
    }

    /// <summary>N2: the summer tournament's deadline (your first game day): fix the twelve before the game.</summary>
    private bool FixSummerCallUp()
    {
        var job = NationalJobState;
        if (job.Code == null || job.CallUp is not { Summer: true, Final: false } c || Today < c.Deadline) return false;
        FixCallUp(CallUpPool());
        return true;
    }

    /// <summary>Put a player in the call-up's twelve or take him out. Null when done, otherwise why not.</summary>
    public string? ToggleCallUpPick(int playerId)
    {
        if (MyCallUp is not { } c) return "No call-up is open.";
        if (c.Final) return $"The twelve for {c.Event} are named.";
        if (c.Confirmed) return "Your twelve is confirmed: press Change the twelve first.";
        _nationalSideQuick = "";
        if (c.Twelve.Remove(playerId)) return null;
        if (c.Twelve.Count >= NationalTeams.SquadSize) return "Your twelve is full: drop someone first.";
        if (CallUpPool() is not { } pool || pool.All(x => x.Player.Id != playerId)) return "He isn't available for this call-up.";
        c.Twelve.Add(playerId);
        return null;
    }

    /// <summary>Run 366: "Assistant's twelve": the best available, with enough guards and bigs.</summary>
    public string? AssistantCallUp()
    {
        if (MyCallUp is not { Final: false, Confirmed: false } c || CallUpPool() is not { } pool) return "No call-up is open.";
        c.Twelve = NationalTeams.PickTwelve(pool).Select(x => x.Player.Id).ToList();
        _nationalSideQuick = "";
        return null;
    }

    /// <summary>Run 366: the twelve you had last time (the last window, or the last summer), as far as they can play now.</summary>
    public IReadOnlyList<int> LastCallUp => MyCallUp is not { } c ? Array.Empty<int>()
        : c.AgeLimit != null ? Array.Empty<int>()
        : (IReadOnlyList<int>?)(c.Youth ? NationalJobState.U23Picks : c.Summer ? NationalJobState.Picks : NationalJobState.LastTwelve) ?? Array.Empty<int>();

    public string? RepeatCallUp()
    {
        if (MyCallUp is not { Final: false, Confirmed: false } c || CallUpPool() is not { } pool) return "No call-up is open.";
        c.Twelve = LastCallUp.Where(id => pool.Any(x => x.Player.Id == id)).Take(NationalTeams.SquadSize).ToList();
        _nationalSideQuick = "";
        return null;
    }

    /// <summary>Run 366: confirm the twelve (all twelve picked and able to play), or say why not.</summary>
    public string? ConfirmCallUp()
    {
        if (MyCallUp is not { Final: false } c || CallUpPool() is not { } pool) return "No call-up is open.";
        if (c.Twelve.Count < NationalTeams.SquadSize) return $"Pick {NationalTeams.SquadSize - c.Twelve.Count} more to confirm.";
        int gone = c.Twelve.Count(id => pool.All(x => x.Player.Id != id));
        if (gone > 0) return gone == 1 ? "One of your twelve can't play: replace him first." : $"{gone} of your twelve can't play: replace them first.";
        c.Confirmed = true;
        return null;
    }

    /// <summary>Run 366: "Change the twelve", until it is named.</summary>
    public void ReopenCallUp() { if (MyCallUp is { Final: false } c) c.Confirmed = false; }

    /// <summary>The call-up's twelve back to the assistant's best.</summary>
    private void ResetCallUp() { ReopenCallUp(); AssistantCallUp(); }

    /// <summary>N2 review: the job is over: the call-up goes, and so do its "called up" lifts.</summary>
    private void EndCallUp()
    {
        var job = NationalJobState;
        job.CallUp = null;
        if (job.CallUpLines.RemoveAll(l => l.Effect > 0) > 0) RefreshInternationalMoods();
    }

    /// <summary>N2 review: fix a summer call-up the tournament never reached the deadline of (played at the jump).</summary>
    private void FixSummerCallUpAtJump()
    {
        var job = NationalJobState;
        if (job.Code != null && job.CallUp is { Summer: true, Final: false })
            FixCallUp(CallUpPool());
    }

    /// <summary>N2: a call-up's morale line for this player, active today, or null.</summary>
    internal InternationalMood? CallUpMood(Player p)
    {
        InternationalMood? best = null;
        foreach (var l in NationalJobState.CallUpLines)
        {
            if (l.PlayerId != p.Id || Today < l.From || Today >= l.Until) continue;
            var m = new InternationalMood(l.Reason, l.Effect, l.From, l.Until);
            if (best == null || (m.Effect > 0 && (best.Effect < 0 || m.Effect > best.Effect))) best = m;
        }
        return best;
    }
}
