using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>Run 393 (I2): what happened at an invitational in a season. A bracket keeps its champion and the final; a showcase keeps
/// its two results (<see cref="Line"/>, "Duke 81-74 Kansas"), and every program that played (<see cref="Ids"/>).</summary>
public sealed record InvitationalResult(int? ChampionId, int? RunnerUpId, string Line, int[]? Ids = null)
{
    /// <summary>Review (run 393): whether a program played in it (by id, not by name: "Kansas" isn't "Arkansas").</summary>
    public bool Played(int id) => ChampionId == id || RunnerUpId == id || Ids?.Contains(id) == true;
}

/// <summary>Run 393: one line of an event's Past champions (the season's year is the season's start, 2027 = 2027-28).</summary>
public sealed record PastChampion(int Year, InvitationalResult Result);

public sealed partial class CollegeWorld
{
    // ------------------------------------------------------------------------------------------
    // Run 393 (I2, `danny-invitationals-dec10`): the fields are played into the season. Each event has its own dates (Thanksgiving
    // week, Christmas in Honolulu, the showcase nights); brackets are seeded by rating, showcases are a one-night doubleheader.
    // Nothing here reads the world's random stream.

    /// <summary>An event with an entry bar of this prestige or more (or invite only) is a big field: the AD allows a win for it.</summary>
    public const double BigEventPrestige = 60;

    public static bool IsBigEvent(InvitationalEvent e) => e.InviteOnly || e.MinPrestige >= BigEventPrestige;

    /// <summary>The fourth Thursday of November.</summary>
    public static DateOnly Thanksgiving(int year)
    {
        var d = new DateOnly(year, 11, 1);
        while (d.DayOfWeek != DayOfWeek.Thursday) d = d.AddDays(1);
        return d.AddDays(21);
    }

    /// <summary>
    /// An event's game days in <paramref name="year"/>'s season, one per round (a showcase has one). None falls on a non-conference
    /// game day (<see cref="NonConferenceDates"/>: Tuesdays, Fridays and November Saturdays outside Thanksgiving week), so an event
    /// never costs a program one of its dates: opening night is the day before the first one, the opening-week card a Thursday,
    /// Feast Week's card the Monday, the Thanksgiving brackets Thursday, Friday and Sunday (New York's four Wednesday and Friday),
    /// early December a Wednesday, mid-December the 20th, and Honolulu Christmas Eve, Christmas Day and the 27th.
    /// </summary>
    public static List<DateOnly> EventDates(InvitationalEvent e, int year) => EventDatesOf(e, year);

    private static List<DateOnly> EventDatesOf(InvitationalEvent e, int year)
    {
        var t = Thanksgiving(year);
        var first = NonConferenceDates(year)[0];
        DateOnly Next(DateOnly from, DayOfWeek day) { var d = from; while (d.DayOfWeek != day) d = d.AddDays(1); return d; }
        if (e.IsOwn) return HostedEventDates(e, year);
        return e.Key switch
        {
            "ignition" => new() { first.AddDays(-1) },
            "crown" => new() { Next(first.AddDays(1), DayOfWeek.Thursday) },
            "neon" => new() { t.AddDays(-3) },
            "courage" => new() { Next(new DateOnly(year, 12, 1), DayOfWeek.Wednesday) },
            "queencity" => new() { new DateOnly(year, 12, 20) },
            "empire" => new() { t.AddDays(-1), t.AddDays(1) },
            "mele" => new() { new DateOnly(year, 12, 24), new DateOnly(year, 12, 25), new DateOnly(year, 12, 27) },
            _ => new() { t, t.AddDays(1), t.AddDays(3) },
        };
    }

    public static InvitationalEvent? EventNamed(string? name) => name == null ? null : Catalog.FirstOrDefault(e => e.Name == name);
    public static bool IsCatalogEvent(string? name) => EventNamed(name) != null;

    /// <summary>
    /// The fields <paramref name="year"/>'s season plays, in catalogue order: the accepted bids, the hosts, the invited four, the
    /// waitlist and the Aug 15 draw (<see cref="Field"/>). The coached program's bids are answered first on a copy (its replies
    /// are posted on their own days by the session; a turned-down bracket bid sends the backup), so the field played is the one
    /// the inbox announces. A field the bids and the draw leave short is made up by a stable hash; nobody plays two events of a kind.
    /// </summary>
    private List<(InvitationalEvent Event, List<int> Field)> PlayedFields(int year, CollegeSeason s)
    {
        var result = new List<(InvitationalEvent Event, List<int> Field)>();
        NonConferencePlan? plan = null;
        List<InvitationalBid>? saved = null;
        int? me = ManagedProgramId is { } m && Program(m) != null ? m : null;
        if (me is { } mine && PlanOf(mine) is { } p)
        {
            plan = p;
            saved = p.Bids.Select(b => b.Copy()).ToList();
            AnswerBids(mine, FieldsSetOn(year).AddDays(-1));
            SettleWaitlist(mine, year);
        }
        try
        {
            var day = FieldsSetOn(year);
            var taken = new Dictionary<InvitationalKind, HashSet<int>> { [InvitationalKind.Bracket] = new(), [InvitationalKind.Showcase] = new() };
            var own = OwnEvent(year);
            if (own != null) taken[own.Kind].Add(own.HostId!.Value); // I3: the host plays its own event, no other of the kind
            foreach (var e in Catalog)
            {
                var field = Field(e, year, day).Where(r => r.Status is BidStatus.Accepted or BidStatus.Host or BidStatus.Drawn)
                    .Select(r => r.ProgramId).Where(i => Program(i) != null && !taken[e.Kind].Contains(i)).Distinct().Take(e.Size).ToList();
                if (field.Count < e.Size)
                {
                    var spare = Programs.Select(t => t.Id).Where(i => !taken[e.Kind].Contains(i) && !field.Contains(i) && i != me)
                        .OrderBy(i => EntryBlock(e, i) == null ? 0 : 1).ThenBy(i => Stir(year, i, StableKey(e.Key) % 1000 + 29)).Take(e.Size - field.Count);
                    field.AddRange(spare);
                }
                if (field.Count != e.Size) continue;
                taken[e.Kind].UnionWith(field);
                s.InvitationalFields[e.Key] = field;
                result.Add((e, field));
            }
            if (own != null && OwnPlayedField(own, year, result, me) is { } ownField)
            {
                s.InvitationalFields[OwnKey] = ownField;
                s.HostedSpec = HostedFor(year)!.Copy();
                result.Add((own, ownField));
            }
        }
        finally { if (plan != null) plan.Bids = saved!; }
        // The AD allows a win for a big field (read when next season's target is set).
        if (me is { } id)
        {
            var big = result.FirstOrDefault(x => x.Field.Contains(id) && IsBigEvent(x.Event)).Event;
            if (big != null || PlanOf(id) != null)
            {
                Program(id)!.Money.Program.Schedule ??= new NonConferencePlan();
                var pl = PlanOf(id)!;
                pl.BigEvent = big?.Name ?? "";
                pl.BigEventYear = year;
            }
        }
        return result;
    }

    /// <summary>The games of an event in this season, by round and slot (empty when it isn't this season's or wasn't played here).</summary>
    public List<CollegeGame> EventGames(InvitationalEvent e, int season) =>
        Season.Year == season ? Season.Games.Where(g => g.Event == e.Name).OrderBy(g => g.Round).ThenBy(g => g.Slot).ToList() : new();

    /// <summary>A program's short name in results ("Duke").</summary>
    public string ShortName(int id) => Program(id)?.City ?? "?";

    private string ResultLine(CollegeGame g)
    {
        int w = g.WinnerId!.Value, l = g.HomeId == w ? g.AwayId : g.HomeId;
        int wp = g.HomeId == w ? g.HomePts!.Value : g.AwayPts!.Value, lp = g.HomeId == w ? g.AwayPts!.Value : g.HomePts!.Value;
        return $"{ShortName(w)} {wp}-{lp} {ShortName(l)}";
    }

    private static int[] Ids(List<CollegeGame> games) => games.SelectMany(g => new[] { g.HomeId, g.AwayId }).Distinct().ToArray();

    /// <summary>Review (run 393): a season begun on a build before v0.380.0 plays the old holiday events, not these fields.</summary>
    public bool PlayedOldEvents(int season) => Season.Year == season && Season.InvitationalFields.Count == 0 && Season.Games.Count > 0;

    /// <summary>What happened at each of a season's invitationals that has finished (kept in the season's history line).</summary>
    public Dictionary<string, InvitationalResult> InvitationalResults(CollegeSeason s)
    {
        var d = new Dictionary<string, InvitationalResult>();
        var events = Catalog.ToList();
        if (s.HostedSpec is { } spec && s.Year == Season.Year && OwnEvent(s.Year) is { } own) events.Add(own);
        foreach (var e in events)
        {
            var games = s.Games.Where(g => g.Event == e.Name).ToList();
            if (games.Count == 0 || games.Any(g => !g.Played || g.WinnerId == null)) continue;
            if (e.IsRoundRobin)
            {
                int champ = RoundRobinChampion(games);
                d[e.Key] = new(champ, null, $"{ShortName(champ)} {games.Count(g => g.WinnerId == champ)}-{games.Count(g => (g.HomeId == champ || g.AwayId == champ) && g.WinnerId != champ)}", Ids(games));
                continue;
            }
            if (e.IsBracket)
            {
                if (!s.EventWinners.TryGetValue(e.Name, out int champ)) continue;
                var final = games.OrderBy(g => g.Round).Last();
                d[e.Key] = new(champ, final.HomeId == champ ? final.AwayId : final.HomeId, ResultLine(final), Ids(games));
            }
            else d[e.Key] = new(null, null, string.Join(" · ", games.OrderBy(g => g.Slot).Select(ResultLine)), Ids(games));
        }
        return d;
    }

    /// <summary>An event's past champions, newest first: this season's once it has finished, then the seasons kept in the history.</summary>
    public List<PastChampion> PastChampions(InvitationalEvent e)
    {
        var list = new List<PastChampion>();
        if (InvitationalResults(Season).TryGetValue(e.Key, out var now)) list.Add(new(Season.Year, now));
        foreach (var h in History.OrderByDescending(h => h.Year))
            if (h.Year != Season.Year && h.Invitationals is { } inv && inv.TryGetValue(e.Key, out var r)) list.Add(new(h.Year, r));
        return list;
    }

    /// <summary>What an event pays a program and what the trip costs it: the appearance fee (nothing for the host, or with the fee
    /// given up in the bid), the travel the program pays itself and any donation.</summary>
    public (long Fee, long Travel, long Donation) PayoutOf(InvitationalEvent e, int id, int season)
    {
        if (HostOf(e) == id) return (0, 0, 0);
        var bid = MyBids(id, season).FirstOrDefault(b => b.Event == e.Key && b.Status == BidStatus.Accepted);
        // Review (run 393): a program the draw placed didn't budget for the trip: the event covers it.
        if (bid == null) return (e.Fee, 0, 0);
        return (bid.Offer == BidOffer.WaiveFee ? 0 : e.Fee, e.Travel, e.Donation);
    }
}
