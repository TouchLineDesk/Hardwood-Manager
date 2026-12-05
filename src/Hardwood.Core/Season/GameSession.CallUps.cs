using Hardwood.Core.International;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// N2 (run 334, <c>claude/national-team-manager-plan.md</c>): call-ups as an event. Two weeks before a qualifying window your nation
/// plays, the federation names a provisional squad of sixteen (your picks among the available, then the best of the rest); you
/// choose the twelve from it until the day before the window opens, when the twelve are fixed. A summer tournament names its
/// sixteen when the tournament opens and fixes the twelve on your first game day. A pick who is hurt on the deadline withdraws and
/// the best of the standby players takes his place. Being called up lifts a player for the event; being cut stings for a few
/// weeks. Nothing here draws: the AI's picks for every other nation, and every stream, are unchanged.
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
            var pool = NationalTeams.For(this, Today, window: true).FirstOrDefault(t => t.Nation.Code == code)?.Pool;
            if (pool != null) OpenCallUp(Qualifying.KeyOf(w), CallUps.WindowName(w), summer: false, w.Start.AddDays(-1), w.End, pool);
        }
        if (job.CallUp is { Final: false, Summer: false } c && Today >= c.Deadline)
            FixCallUp(NationalTeams.For(this, Today, window: true).FirstOrDefault(t => t.Nation.Code == code)?.Pool);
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
        if (!plays) _noCallUp = code + Qualifying.KeyOf(w); // asked once a window, not every day of its two weeks (not saved)
        return plays;
    }

    private string? _noCallUp;

    /// <summary>N2: the federation names the provisional squad (best first) with your twelve marked.</summary>
    private void OpenCallUp(string key, string name, bool summer, DateOnly deadline, DateOnly ends, IReadOnlyList<NationalPick> bestFirst)
    {
        var job = NationalJobState;
        var (prov, twelve) = CallUps.Name(bestFirst, job.Picks);
        if (prov.Count == 0) return;
        var c = new NationalCallUp
        {
            Key = key, Event = name, Summer = summer, Named = Today, Deadline = deadline < Today ? Today : deadline, Ends = ends,
            Provisional = prov, Twelve = twelve,
        };
        job.CallUp = c;
        var byId = bestFirst.ToDictionary(x => x.Player.Id);
        foreach (var id in prov)
            job.CallUpLines.Add(new CallUpLine(id, $"Called up by {job.Name} for {name}", CallUps.CalledUpLift, Today, summer ? CareerYearStart() : ends));
        string Row(int id) => byId.TryGetValue(id, out var x)
            ? $"• {x.Player.Name}, {x.Player.PrimaryPosition} ({(x.Club == null ? "free agent" : x.Club.FullName)})" + (twelve.Contains(id) ? "" : " · standby")
            : "";
        string when = c.Deadline == Today ? "today" : $"by {c.Deadline:MMM d}";
        Post($"{job.Name}: {prov.Count} called up for {name}",
            $"The federation has named your provisional squad. Twelve go: choose them on the International page {when}.\n\n"
            + string.Join("\n", prov.Select(Row).Where(r => r != "")) + (summer ? "" : ClashLines()), "World");
        RefreshInternationalMoods();
        _nationalSideQuick = "";
        if (Today >= c.Deadline && !summer) FixCallUp(bestFirst);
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
        var (twelve, withdrawn) = CallUps.Fix(c, availableBestFirst, Describe);
        c.Twelve = twelve;
        c.Withdrawn = withdrawn;
        c.Cut = c.Provisional.Where(id => !twelve.Contains(id) && withdrawn.All(w => w.PlayerId != id)).ToList();
        c.Final = true;
        // The summer's twelve are your picks from now on, with a withdrawn pick kept in place of the man who stood in for him.
        if (c.Summer)
        {
            var stand = withdrawn.Where(x => x.ReplacedBy != null).ToDictionary(x => x.ReplacedBy!.Value, x => x.PlayerId);
            job.Picks = twelve.Select(id => stand.GetValueOrDefault(id, id)).ToList();
        }
        var cutSet = c.Cut.ToHashSet();
        job.CallUpLines.RemoveAll(l => cutSet.Contains(l.PlayerId) && l.Effect > 0);
        foreach (var id in c.Cut)
            job.CallUpLines.Add(new CallUpLine(id, $"Cut from {job.Name}'s twelve for {c.Event}", CallUps.CutHit, Today, c.Ends.AddDays(CallUps.CutDays)));
        foreach (var x in withdrawn) if (x.ReplacedBy is { } r && !c.Provisional.Contains(r))
            job.CallUpLines.Add(new CallUpLine(r, $"Called up by {job.Name} for {c.Event}", CallUps.CalledUpLift, Today, c.Summer ? CareerYearStart() : c.Ends));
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
        if (job.Code is not { } code || job.CallUp is { } existing && existing.Key == key) return;
        var pool = NationalTeams.For(this, Today).FirstOrDefault(t => t.Nation.Code == code)?.Pool;
        if (pool == null) return;
        OpenCallUp(key, $"the {title}", summer: true, firstGame, CareerYearStart(), pool); // the summer's call-up lasts to the jump
    }

    /// <summary>N2: the summer tournament's deadline (your first game day): fix the twelve before the game.</summary>
    private bool FixSummerCallUp()
    {
        var job = NationalJobState;
        if (job.Code is not { } code || job.CallUp is not { Summer: true, Final: false } c || Today < c.Deadline) return false;
        FixCallUp(NationalTeams.For(this, Today).FirstOrDefault(t => t.Nation.Code == code)?.Pool);
        return true;
    }

    /// <summary>N2: put a player in the call-up's twelve or take him out (he stays in the sixteen), call up a seventeenth when
    /// there's room, or say why not. Null when done.</summary>
    public string? ToggleCallUpPick(int playerId)
    {
        var job = NationalJobState;
        if (job.CallUp is not { } c) return "No call-up is open.";
        if (c.Final) return $"The twelve for {c.Event} are named.";
        if (c.Twelve.Remove(playerId)) { _nationalSideQuick = ""; return null; }
        if (c.Provisional.Contains(playerId))
        {
            if (c.Twelve.Count >= NationalTeams.SquadSize) return "Your twelve is full: drop someone first.";
            if (AnyPlayer(playerId) is { } who && !who.IsAvailable(Today)) return $"{who.Name} can't play now.";
            c.Twelve.Add(playerId); _nationalSideQuick = ""; return null;
        }
        if (c.Provisional.Count >= NationalCallUp.Max) return $"{NationalCallUp.Max} are called up: release a standby player first.";
        if (MyNationNow is not { } team || team.Pool.All(x => x.Player.Id != playerId)) return "He isn't available for this call-up.";
        c.Provisional.Add(playerId);
        if (c.Twelve.Count < NationalTeams.SquadSize) c.Twelve.Add(playerId);
        job.CallUpLines.Add(new CallUpLine(playerId, $"Called up by {job.Name} for {c.Event}", CallUps.CalledUpLift, Today, c.Summer ? CareerYearStart() : c.Ends));
        RefreshInternationalMoods();
        _nationalSideQuick = "";
        return null;
    }

    /// <summary>N2: send a standby player (in the sixteen, not the twelve) home before the deadline.</summary>
    public string? ReleaseFromCallUp(int playerId)
    {
        var job = NationalJobState;
        if (job.CallUp is not { Final: false } c) return "No call-up is open.";
        if (c.Twelve.Contains(playerId)) return "Drop him from the twelve first.";
        if (!c.Provisional.Remove(playerId)) return "He isn't called up.";
        job.CallUpLines.RemoveAll(l => l.PlayerId == playerId && l.Effect > 0);
        RefreshInternationalMoods();
        return null;
    }

    /// <summary>N2: the call-up's twelve back to the federation's best of the sixteen.</summary>
    private void ResetCallUp()
    {
        var job = NationalJobState;
        if (job.CallUp is not { Final: false } c || MyNationNow is not { } team) return;
        var prov = c.Provisional.ToHashSet();
        c.Twelve = NationalTeams.PickTwelve(team.Pool.Where(x => prov.Contains(x.Player.Id)).ToList()).Select(x => x.Player.Id).ToList();
        _nationalSideQuick = "";
    }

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
        if (job.Code is { } code && job.CallUp is { Summer: true, Final: false })
            FixCallUp(NationalTeams.For(this, Today).FirstOrDefault(t => t.Nation.Code == code)?.Pool);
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
