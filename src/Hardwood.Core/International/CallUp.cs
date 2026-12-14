namespace Hardwood.Core.International;

/// <summary>A morale line from a call-up or a cut (N2, run 334), kept by player id until <see cref="Until"/>.</summary>
public sealed record CallUpLine(int PlayerId, string Reason, double Effect, DateOnly From, DateOnly Until);

/// <summary>A pick who couldn't go (hurt on the deadline) and who took his place.</summary>
public sealed record CallUpWithdrawal(int PlayerId, string Name, string Why, int? ReplacedBy, string ReplacedName);

/// <summary>
/// N2 (run 334, <c>claude/national-team-manager-plan.md</c>): your call-up for one event your nation plays: a provisional squad of
/// up to <see cref="NationalCallUp.Max"/> named before it, then the final twelve by its deadline. Saved inside
/// <see cref="NationalCoaching"/> as an optional field (null on older saves and between events).
/// </summary>
public sealed class NationalCallUp
{
    public const int Max = 16;

    /// <summary>"2026-11" for a window, "WC2027" / "OLY2028" / "CONT2029" for a summer tournament.</summary>
    public string Key { get; set; } = "";
    /// <summary>"the November window", "the World Cup 2027".</summary>
    public string Event { get; set; } = "";
    public bool Summer { get; set; }
    /// <summary>Run 420 (`danny-pick-every-squad-dec12`): the U23 Nations Cup's call-up (under-23s only; the U23 twelve, never the
    /// senior picks). Left out of the save when false, so an older save reads as before.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Youth { get; set; }
    /// <summary>Run 420: a call-up for an event played whole at the summer's jump (the Olympic qualifying tournaments, the U23
    /// Nations Cup): the summer waits for it before it ends.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool BeforeJump => CallUps.IsBeforeJumpKey(Key);
    /// <summary>Run 430 (the youth pipeline): a youth event's call-up (the U19 World Cup: 19; a U18 championship: 18), players
    /// under the limit by birth year only, the high-school prospects included; its twelve is the event's alone. Null for every
    /// other call-up (left out of the save, so an older save reads as before).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? AgeLimit { get; set; }
    /// <summary>Run 430 (review): a call-up for the senior team (neither the U23 side nor a youth event): only its twelve dresses the
    /// senior nation.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool Senior => !Youth && AgeLimit == null;
    public DateOnly Named { get; set; }
    /// <summary>The day the twelve are fixed (a window: the day before it opens; a summer tournament: your first game day).</summary>
    public DateOnly Deadline { get; set; }
    /// <summary>The event's last day: the call-up is cleared after it.</summary>
    public DateOnly Ends { get; set; }
    /// <summary>The provisional squad, best first as named (up to sixteen).</summary>
    public List<int> Provisional { get; set; } = new();
    /// <summary>Your twelve from the provisional squad (until the deadline you can change it; then it's fixed).</summary>
    public List<int> Twelve { get; set; } = new();
    /// <summary>True once the deadline has passed and the twelve are named.</summary>
    public bool Final { get; set; }
    /// <summary>Run 366 (`danny-international-mockup-approved-dec5`): you pressed "Confirm the twelve".</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Confirmed { get; set; }
    /// <summary>Run 366: a confirmed pick dropped out and you've been asked who replaces him, so only you (or, on a game day, a
    /// career driven without the buttons) settles it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Asked { get; set; }
    /// <summary>Run 366: the event's first game day (a window's 4th day; your nation may open later, <see cref="Season.GameSession.CallUpDay"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public DateOnly FirstGame => Summer ? Deadline : Ends.AddDays(-5);
    public List<int> Cut { get; set; } = new();
    public List<CallUpWithdrawal> Withdrawn { get; set; } = new();
}

/// <summary>N2 (run 334): the call-up's rules, pure (no draw, nothing written).</summary>
public static class CallUps
{
    /// <summary>Run 420: the keys of the events played whole at the summer's jump that your nation's call-up covers.</summary>
    public static string QualifyingKey(int year) => $"OQT{year}";
    public static string U23Key(int year) => $"U23{year}";
    public static bool IsBeforeJumpKey(string key) => key.StartsWith("OQT", StringComparison.Ordinal) || key.StartsWith("U23", StringComparison.Ordinal)
        || key.StartsWith("U19", StringComparison.Ordinal) || key.StartsWith("U18", StringComparison.Ordinal); // run 430: the youth events

    /// <summary>How long before a window its call-up opens (run 366: four weeks, Danny's #1508 change).</summary>
    public const int WindowNotice = 28;
    /// <summary>Morale: called up, cut from the provisional squad.</summary>
    public const double CalledUpLift = 2, CutHit = -3;
    /// <summary>A cut is felt this long after the event.</summary>
    public const int CutDays = 21;

    /// <summary>"the November window" / "the February window".</summary>
    public static string WindowName(FibaEvent w) => $"the {w.Start.ToString("MMMM", System.Globalization.CultureInfo.InvariantCulture)} window";

    /// <summary>The first <paramref name="twelve"/> as named: the coach's own picks among the available, then the best of the rest;
    /// the provisional squad adds the next best up to <see cref="NationalCallUp.Max"/>. Best-first pool in, ids out.</summary>
    public static (List<int> Provisional, List<int> Twelve) Name(IReadOnlyList<NationalPick> bestFirst, IReadOnlyCollection<int> picks)
    {
        var twelve = (picks.Count > 0 ? NationalTeams.Chosen(bestFirst, picks) : NationalTeams.PickTwelve(bestFirst)).Select(x => x.Player.Id).ToList();
        var prov = twelve.ToList();
        foreach (var x in bestFirst)
        {
            if (prov.Count >= NationalCallUp.Max) break;
            if (!prov.Contains(x.Player.Id)) prov.Add(x.Player.Id);
        }
        // Best first, as the federation lists them.
        var order = bestFirst.Select((x, i) => (x.Player.Id, i)).ToDictionary(z => z.Id, z => z.i);
        prov = prov.OrderBy(id => order.GetValueOrDefault(id, int.MaxValue)).ToList();
        return (prov, twelve);
    }

    /// <summary>Run 366: your picks made up to twelve with the best of the rest, keeping four guards and three bigs where the pool has them.</summary>
    public static List<int> Fill(IReadOnlyList<NationalPick> bestFirst, IReadOnlyCollection<int> chosen)
    {
        var squad = bestFirst.Where(x => chosen.Contains(x.Player.Id)).Take(NationalTeams.SquadSize).ToList();
        while (squad.Count < NationalTeams.SquadSize)
        {
            int room = NationalTeams.SquadSize - squad.Count;
            int guards = Math.Max(0, NationalTeams.MinGuards - squad.Count(x => NationalTeams.Guard(x.Player)));
            int bigs = Math.Max(0, NationalTeams.MinBigs - squad.Count(x => NationalTeams.Big(x.Player)));
            var rest = bestFirst.Where(x => !squad.Contains(x)).ToList();
            var next = room > guards + bigs ? null
                : rest.FirstOrDefault(x => (guards > 0 && NationalTeams.Guard(x.Player)) || (bigs > 0 && NationalTeams.Big(x.Player)));
            next ??= rest.FirstOrDefault();
            if (next == null) break;
            squad.Add(next);
        }
        return squad.Select(x => x.Player.Id).ToList();
    }

    /// <summary>At the deadline: the twelve who go. A pick who isn't in the available pool (hurt, gone) withdraws and the best
    /// available of the provisional squad takes his place (then the pool's best, if the sixteen run out). Returns the twelve
    /// (best first) and the withdrawals.</summary>
    public static (List<int> Twelve, List<CallUpWithdrawal> Withdrawn) Fix(NationalCallUp c, IReadOnlyList<NationalPick> availableBestFirst,
        Func<int, (string Name, string Why)> describe)
    {
        var order = availableBestFirst.Select((x, i) => (x.Player.Id, i)).ToDictionary(z => z.Id, z => z.i);
        var twelve = c.Twelve.Where(order.ContainsKey).ToList();
        var gone = c.Twelve.Where(id => !order.ContainsKey(id)).ToList();
        var spare = c.Provisional.Where(id => order.ContainsKey(id) && !twelve.Contains(id)).OrderBy(id => order[id])
            .Concat(availableBestFirst.Select(x => x.Player.Id).Where(id => !c.Provisional.Contains(id))).ToList();
        var withdrawn = new List<CallUpWithdrawal>();
        foreach (var id in gone)
        {
            var (name, why) = describe(id);
            int? by = null; string byName = "";
            var next = spare.FirstOrDefault(x => !twelve.Contains(x), -1);
            if (next >= 0 && twelve.Count < NationalTeams.SquadSize) { twelve.Add(next); by = next; byName = describe(next).Name; }
            withdrawn.Add(new CallUpWithdrawal(id, name, why, by, byName));
        }
        // A twelve short for another reason (an older call-up, a pick dropped) is made up the same way.
        if (c.Provisional.Count == 0) twelve = Fill(availableBestFirst, twelve); // run 366: no sixteen to draw on
        foreach (var id in spare)
        {
            if (twelve.Count >= NationalTeams.SquadSize) break;
            if (!twelve.Contains(id)) twelve.Add(id);
        }
        return (twelve.OrderBy(id => order.GetValueOrDefault(id, int.MaxValue)).ToList(), withdrawn);
    }
}
