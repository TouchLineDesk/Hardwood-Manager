using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>Run 392 (I1, `danny-invitationals-dec10`): a bracket event (a tournament of 4 or 8) or a showcase (a one-night card).</summary>
public enum InvitationalKind { Bracket, Showcase }

/// <summary>Run 392: what a bid offers on top of the standard terms (the Bid dialog's three choices).</summary>
public enum BidOffer { Standard, ReturnGame, WaiveFee }

/// <summary>Run 392: where a bid stands. <see cref="Queued"/> is a backup bracket bid not yet sent (it goes out only if the
/// first bracket bid is turned down); <see cref="Drawn"/> is a place filled by the conference office's draw on Aug 15.</summary>
public enum BidStatus { Pending, Accepted, Waitlist, TurnedDown, Queued, Withdrawn, Drawn, Host }

/// <summary>
/// Run 392 (I1): one invitational. The ten events are original (no real event names, logos or sponsors), each tied to a slot of
/// the season (<see cref="When"/>) and a place. Entry rules: a prestige floor or ceiling, a region (<see cref="RegionHard"/>: a
/// rule; otherwise a preference, and programs from elsewhere are waitlisted), travel money, a cause, the Carolinas, or a fixed
/// invitation. <see cref="Symbol"/> names the crest's line drawing (<see cref="CollegeWorld.CrestPaths"/>).
/// </summary>
public sealed record InvitationalEvent(string Key, string Name, InvitationalKind Kind, int Size, string When, string Where,
                                       string Symbol, string Main, string Trim)
{
    public double MinPrestige { get; init; }
    public double MaxPrestige { get; init; } = 101;
    public string[] Regions { get; init; } = Array.Empty<string>();
    public bool RegionHard { get; init; }
    public string RegionText { get; init; } = "";
    /// <summary>Travel the visiting program pays itself (0: the event pays travel and hotel).</summary>
    public long Travel { get; init; }
    /// <summary>The appearance fee the event pays each visiting program.</summary>
    public long Fee { get; init; }
    /// <summary>The Courage Classic's donation to its cause, paid by each program.</summary>
    public long Donation { get; init; }
    /// <summary>The coach's reputation the event asks for (the cause event's rule). Computer programs read prestige 45+ for it.</summary>
    public int MinCoachReputation { get; init; }
    /// <summary>Queen City: a program from North or South Carolina gets in on that alone; others need <see cref="MinPrestige"/>.</summary>
    public bool CarolinasOrPrestige { get; init; }
    public bool InviteOnly { get; init; }
    /// <summary>The host program's city (the host takes one of the places), if the world has it.</summary>
    public string? HostCity { get; init; }
    /// <summary>The event's commitments shown as INFO lines (not checked).</summary>
    public string[] Info { get; init; } = Array.Empty<string>();
    /// <summary>The kinds of rule on the hub card's chips ("Region", "Prestige", "Money").</summary>
    public string[] Entry { get; init; } = Array.Empty<string>();
    public bool IsBracket => Kind == InvitationalKind.Bracket;
    public string KindText => IsBracket ? $"Bracket · {Size}" : "Showcase";
}

/// <summary>Run 392: the coached program's bid. Kept in its <see cref="NonConferencePlan"/> (saved with the program's books).</summary>
public sealed class InvitationalBid
{
    public string Event { get; set; } = "";
    public int Season { get; set; }
    public BidOffer Offer { get; set; }
    public bool Backup { get; set; }
    public DateOnly Sent { get; set; }
    public DateOnly ReplyOn { get; set; }
    public BidStatus Status { get; set; } = BidStatus.Pending;
    public string Reason { get; set; } = "";
    /// <summary>The coach's reputation when the bid went out (the cause event's rule reads it).</summary>
    public int CoachReputation { get; set; }
    /// <summary>The reply has been posted to the inbox.</summary>
    public bool Told { get; set; }
}

/// <summary>Run 392: one program's line in an event's Field &amp; bids table.</summary>
public sealed record FieldRow(int ProgramId, BidStatus Status, string Why, DateOnly Sent, DateOnly ReplyOn, bool Mine, double Score);

/// <summary>Run 392: one entry rule as the hub card and the bid dialog show it (MET / SHORT / INFO).</summary>
public sealed record EntryLine(string Text, string Tag);

public sealed partial class CollegeWorld
{
    // ------------------------------------------------------------------------------------------
    // Run 392 (I1): invitationals, bidding and fields. Everything here is computed from stable hashes of the season, the event
    // and the program (Stir), never from the world's random stream, so bidding moves no other result. The fields are kept for
    // I2, which plays them into the season; until then the season's holiday games are drawn as before.

    public static readonly IReadOnlyList<InvitationalEvent> Catalog = new InvitationalEvent[]
    {
        new("ignition", "Midnight Ignition", InvitationalKind.Showcase, 4, "Opening night", "Charlotte", "ball", "#3B2A6B", "#CDB8FF")
            { MinPrestige = 65, Fee = 150_000, Entry = new[] { "Prestige" } },
        new("crown", "Crown Jewel Classic", InvitationalKind.Showcase, 4, "Opening week", "Rotating host", "crown", "#1B2433", "#E2C172")
            { InviteOnly = true, Fee = 250_000, Entry = new[] { "Invite only" } },
        new("holycity", "Holy City Classic", InvitationalKind.Bracket, 8, "Thanksgiving", "Charleston, SC", "bridge", "#123A4A", "#8FD3E8")
            { MinPrestige = 45, Regions = new[] { "Southeast", "Northeast" }, RegionText = "Southeast or Mid-Atlantic", Fee = 90_000, HostCity = "Charleston", Entry = new[] { "Region", "Prestige" } },
        new("grandstrand", "Grand Strand Shootout", InvitationalKind.Bracket, 8, "Thanksgiving", "Myrtle Beach, SC", "palm", "#0F4A46", "#F6D58A")
            { MaxPrestige = 65, Regions = new[] { "Southeast", "Northeast", "Midwest" }, RegionHard = true, RegionText = "East of the Mississippi", Fee = 60_000, HostCity = "Coastal Carolina", Entry = new[] { "Mid-majors", "Region" } },
        new("neon", "Neon Nights Showdown", InvitationalKind.Showcase, 4, "Feast Week", "Las Vegas", "card", "#3A1420", "#FF9A6B")
            { MinPrestige = 55, Travel = 120_000, Fee = 120_000, Regions = new[] { "West", "Southwest" }, RegionText = "West Coast programs get a nudge", Entry = new[] { "Money", "Prestige" } },
        new("orange", "Orange Blossom Invitational", InvitationalKind.Bracket, 8, "Thanksgiving Day", "Orlando", "sun", "#4A2A10", "#FFC46B")
            { MinPrestige = 62, Fee = 120_000, Info = new[] { "A 20-win season helps: it's on TV" }, Entry = new[] { "Prestige", "TV draw" } },
        new("empire", "Empire City Tip-Off", InvitationalKind.Bracket, 4, "Thanksgiving", "New York", "city", "#24272E", "#D7DDE8")
            { MinPrestige = 60, Fee = 100_000, Info = new[] { "Two campus games on the road first" }, Entry = new[] { "Money", "Prestige" } },
        new("courage", "Courage Classic", InvitationalKind.Showcase, 4, "Early December", "New York", "ribbon", "#3A1530", "#FF8FC8")
            { MinCoachReputation = 40, Donation = 25_000, Fee = 80_000, Entry = new[] { "Cause" } },
        new("queencity", "Queen City Crown", InvitationalKind.Showcase, 4, "Mid-December", "Charlotte", "queen", "#142A3A", "#7FC4FF")
            { MinPrestige = 70, CarolinasOrPrestige = true, Fee = 100_000, Entry = new[] { "Region", "Brand" } },
        new("mele", "Mele Kalikimaka Classic", InvitationalKind.Bracket, 8, "Christmas", "Honolulu", "volcano", "#103A2A", "#9EF0C4")
            { Travel = 180_000, Fee = 60_000, HostCity = "Hawaii", Regions = new[] { "West" }, RegionText = "Any region; West Coast programs get a nudge", Entry = new[] { "Money" } },
    };

    /// <summary>Run 392: the crest symbols' line drawings (24 × 24 SVG path data, as in the approved mock-up).</summary>
    public static readonly IReadOnlyDictionary<string, string> CrestPaths = new Dictionary<string, string>
    {
        ["ball"] = "M12 3a9 9 0 1 0 .01 0M3 12h18M12 3c3.5 3 3.5 15 0 18M12 3c-3.5 3-3.5 15 0 18",
        ["crown"] = "M4 18h16M5 18 4 8l5 4 3-6 3 6 5-4-1 10",
        ["bridge"] = "M2 19h20M7 19V5M17 19V5M7 5 2 19M7 5l5 14M17 5l-5 14M17 5l5 14",
        ["palm"] = "M12 21V11M12 11c-2-4-6-4-8-2M12 11c2-4 6-4 8-2M12 11c-1-4-4-7-7-7M12 11c1-4 4-7 7-7M3 21c2-1.5 4-1.5 6 0s4 1.5 6 0",
        ["card"] = "M6 3h12v18H6zM12 8l3 4-3 4-3-4z",
        ["sun"] = "M12 3v2M5 6l1.5 1.5M19 6l-1.5 1.5M7 14a5 5 0 0 1 10 0M3 14h18M5 18h14M8 21h8",
        ["city"] = "M3 21h18M5 21V11h4v10M9 21V6h5v15M14 21V9h5v12M11.5 6V3",
        ["ribbon"] = "M12 3c-3 0-4 3-2 6l6 12M12 3c3 0 4 3 2 6L8 21",
        ["queen"] = "M12 4a7 7 0 1 0 .01 0M14 15l5 5M8 2l1.5 2L12 1l2.5 3L16 2",
        ["volcano"] = "M2 17l7-10 2 3 2-2 9 9M2 21c3-2 6-2 9 0s6 2 9 0",
    };

    public static InvitationalEvent? EventOf(string key) => Catalog.FirstOrDefault(e => e.Key == key);

    /// <summary>Bidding opens the day after signing day (Apr 16), closes Jul 31; fields are set Aug 15. All in the season's year.</summary>
    public static DateOnly BidsOpen(int season) => SigningDay(season).AddDays(1);
    public static DateOnly BidsClose(int season) => new(season, 7, 31);
    public static DateOnly FieldsSetOn(int season) => new(season, 8, 15);

    /// <summary>The season whose invitationals the hub shows on <paramref name="today"/>: from Apr 16 the coming one, before it
    /// the one being played.</summary>
    public static int InvitationalSeason(DateOnly today) => today >= BidsOpen(today.Year) ? today.Year : today.Year - 1;
    public static bool BiddingOpen(DateOnly today) => today >= BidsOpen(today.Year) && today <= BidsClose(today.Year);

    /// <summary>Run 392: the AD's travel budget for invitational trips (grows with prestige: about $210K at 58).</summary>
    public long TravelBudget(int id) => (long)Math.Round((60_000 + Prestige.GetValueOrDefault(id, 50) * 2_600) / 5_000.0) * 5_000;

    /// <summary>What a program pays to go: its own travel plus any donation, plus the fee it gives up with <see cref="BidOffer.WaiveFee"/>.</summary>
    public static long CostOf(InvitationalEvent e, BidOffer offer) => e.Travel + e.Donation + (offer == BidOffer.WaiveFee ? e.Fee : 0);

    /// <summary>The coached program's bids for <paramref name="season"/> that still count (not withdrawn).</summary>
    public List<InvitationalBid> MyBids(int id, int season) =>
        PlanOf(id)?.Bids.Where(b => b.Season == season && b.Status != BidStatus.Withdrawn).ToList() ?? new();

    /// <summary>The travel budget the coached program's live bids (pending, queued, accepted) already spend.</summary>
    public long TravelCommitted(int id, int season, string? except = null) =>
        MyBids(id, season).Where(b => b.Event != except && b.Status is BidStatus.Pending or BidStatus.Queued or BidStatus.Accepted or BidStatus.Waitlist)
            .Sum(b => EventOf(b.Event) is { } e ? CostOf(e, b.Offer) : 0);

    private static bool IsCarolinas(string state) => state is "NC" or "SC";

    /// <summary>The program that hosts an event (it takes a place), if the world has one in that city.</summary>
    public int? HostOf(InvitationalEvent e) => e.HostCity is { } city
        ? Programs.Where(t => t.City.Equals(city, StringComparison.OrdinalIgnoreCase)).Select(t => (int?)t.Id).FirstOrDefault()
          ?? Programs.Where(t => t.City.Contains(city, StringComparison.OrdinalIgnoreCase)).OrderBy(t => t.City.Length).Select(t => (int?)t.Id).FirstOrDefault()
        : null;

    /// <summary>The Crown Jewel Classic's fixed four: the four programs of highest prestige.</summary>
    public List<int> InvitedFour() => Programs.Select(t => t.Id).OrderByDescending(i => Prestige.GetValueOrDefault(i, 50)).ThenBy(i => i).Take(4).ToList();

    /// <summary>The entry rules for a program, MET / SHORT / INFO. <paramref name="coachRep"/> is the coach's reputation for
    /// the coached program (null: a computer program, read by prestige).</summary>
    public List<EntryLine> EntryLines(InvitationalEvent e, int id, int? coachRep = null, long? budgetLeft = null)
    {
        var lines = new List<EntryLine>();
        double p = Prestige.GetValueOrDefault(id, 50);
        string you = $"you: {p:0}";
        var team = Program(id);
        string region = team == null ? "" : RegionOf(HomeState(team));
        if (e.InviteOnly)
        {
            lines.Add(new(InvitedFour().Contains(id) ? "Invited: one of the four biggest programs" : "Invite only: the four biggest programs", InvitedFour().Contains(id) ? "MET" : "SHORT"));
            return lines;
        }
        if (e.CarolinasOrPrestige)
        {
            bool met = team != null && IsCarolinas(HomeState(team)) || p >= e.MinPrestige;
            lines.Add(new($"A Carolinas program, or prestige {e.MinPrestige:0}+ ({you})", met ? "MET" : "SHORT"));
        }
        else if (e.MinPrestige > 0) lines.Add(new($"Prestige {e.MinPrestige:0}+ ({you})", p >= e.MinPrestige ? "MET" : "SHORT"));
        if (e.MaxPrestige <= 100) lines.Add(new($"Prestige under {e.MaxPrestige:0} ({you})", p < e.MaxPrestige ? "MET" : "SHORT"));
        if (e.Regions.Length > 0)
        {
            bool inRegion = e.Regions.Contains(region);
            lines.Add(new(e.RegionText, inRegion ? "MET" : e.RegionHard ? "SHORT" : e.Travel > 0 ? "INFO" : "WAIT"));
        }
        if (e.MinCoachReputation > 0)
        {
            bool met = coachRep is { } r ? r >= e.MinCoachReputation : p >= 45;
            lines.Add(new(coachRep is { } rr ? $"Coach reputation {e.MinCoachReputation}+ (you: {rr})" : $"Coach reputation {e.MinCoachReputation}+", met ? "MET" : "SHORT"));
        }
        if (e.Travel > 0)
        {
            string have = budgetLeft is { } b ? $" (you: {Money(b)})" : "";
            lines.Add(new($"{Money(e.Travel)} travel{have}", budgetLeft is { } bl && bl < e.Travel ? "SHORT" : "MET"));
        }
        if (e.Donation > 0) lines.Add(new($"{Money(e.Donation)} donation to the cause", "MET"));
        if (HostOf(e) is { } host && Program(host) is { } h) lines.Add(new($"Host {h.City} takes one of the {e.Size} places", "INFO"));
        foreach (var i in e.Info) lines.Add(new(i, "INFO"));
        return lines;
    }

    /// <summary>Why a program can't enter (null: it can). Waitlist-only region misses don't block.</summary>
    public string? EntryBlock(InvitationalEvent e, int id, int? coachRep = null, long? budgetLeft = null)
    {
        if (e.InviteOnly) return InvitedFour().Contains(id) ? null : "Invite only";
        double p = Prestige.GetValueOrDefault(id, 50);
        var team = Program(id);
        if (e.CarolinasOrPrestige) { if (!(team != null && IsCarolinas(HomeState(team)) || p >= e.MinPrestige)) return $"Not a Carolinas program, and prestige under {e.MinPrestige:0}"; }
        else if (p < e.MinPrestige) return $"Prestige under {e.MinPrestige:0}";
        if (p >= e.MaxPrestige) return $"Prestige {e.MaxPrestige:0} or more: it's for mid-majors";
        if (e.RegionHard && e.Regions.Length > 0 && team != null && !e.Regions.Contains(RegionOf(HomeState(team)))) return "Outside the region";
        if (e.MinCoachReputation > 0 && (coachRep is { } r ? r < e.MinCoachReputation : p < 45)) return $"Coach reputation under {e.MinCoachReputation}";
        if (budgetLeft is { } b && b < e.Travel + e.Donation) return "Over the travel budget";
        return null;
    }

    public static string Money(long v) => v >= 1_000_000 ? $"${v / 1_000_000.0:0.#}M" : v == 0 ? "$0" : $"${v / 1000}K";

    // ------------------------------------------------------------------------------------------
    // Computer programs' bids (stable hashes; one bracket and one showcase bid at most a season).

    private readonly Dictionary<int, Dictionary<string, List<(int Id, DateOnly Sent, DateOnly Reply, BidOffer Offer)>>> _cpuBids = new();

    /// <summary>The computer programs' bids for a season, by event. A program bids for a bracket about a third of the time and a
    /// showcase about a fifth, on an event it can enter, picked by its appeal and a stable hash.</summary>
    public IReadOnlyDictionary<string, List<(int Id, DateOnly Sent, DateOnly Reply, BidOffer Offer)>> ComputerBids(int season)
    {
        if (_cpuBids.TryGetValue(season, out var have)) return have;
        var byEvent = Catalog.ToDictionary(e => e.Key, _ => new List<(int, DateOnly, DateOnly, BidOffer)>());
        var crown = InvitedFour();
        int window = BidsClose(season).DayNumber - BidsOpen(season).DayNumber - 7;
        foreach (var t in Programs)
        {
            int id = t.Id;
            if (id == ManagedProgramId) continue;
            foreach (var kind in new[] { InvitationalKind.Bracket, InvitationalKind.Showcase })
            {
                int roll = Stir(season, id, kind == InvitationalKind.Bracket ? 3911 : 3912) % 100;
                if (roll >= (kind == InvitationalKind.Bracket ? 34 : 22)) continue;
                var best = Catalog.Where(e => e.Kind == kind && !e.InviteOnly && HostOf(e) != id && EntryBlock(e, id) == null)
                    .OrderByDescending(e => Appeal(e, id) + Stir(season, id, e.Key.Length * 97 + e.Name[0]) % 25).FirstOrDefault();
                if (best == null) continue;
                var sent = BidsOpen(season).AddDays(Stir(season, id, best.Size + 501) % Math.Max(1, window));
                var reply = sent.AddDays(7 + Stir(season, id, 777) % 8);
                var offer = (Stir(season, id, 888) % 10) switch { 0 or 1 => BidOffer.ReturnGame, 2 => BidOffer.WaiveFee, _ => BidOffer.Standard };
                byEvent[best.Key].Add((id, sent, reply, offer));
            }
        }
        _cpuBids[season] = byEvent;
        return byEvent;
    }

    /// <summary>How much an event appeals to a program (its region, and money it doesn't have to spend).</summary>
    private double Appeal(InvitationalEvent e, int id)
    {
        var team = Program(id);
        double a = e.Fee / 10_000.0 - e.Travel / 20_000.0;
        if (team != null && e.Regions.Contains(RegionOf(HomeState(team)))) a += 10;
        if (e.MinPrestige > 0 && Prestige.GetValueOrDefault(id, 50) >= e.MinPrestige) a += 4; // a program that can go big does
        return a;
    }

    /// <summary>How strongly the event wants a bid: prestige, a region it prefers, what the bid offers, and a little luck.</summary>
    private double BidScore(InvitationalEvent e, int id, BidOffer offer, int season)
    {
        var team = Program(id);
        double s = Prestige.GetValueOrDefault(id, 50) + Stir(season, id, e.Key.Length * 131 + 7) % 9 - 4;
        if (team != null && e.Regions.Contains(RegionOf(HomeState(team)))) s += 6;
        s += offer switch { BidOffer.ReturnGame => 8, BidOffer.WaiveFee => 5, _ => 0 };
        return s;
    }

    /// <summary>The prestige-led bar a bid must clear (the event's floor, or a small name for an open event).</summary>
    private static double Bar(InvitationalEvent e) => Math.Max(e.MinPrestige, 38) + 2;

    /// <summary>
    /// Run 392: an event's field and bids as of <paramref name="asOf"/>. Bids are answered in the order their replies fall due:
    /// one the rules shut out is turned down; one from outside a preferred region is waitlisted; one under the event's bar is
    /// turned down; the rest fill the places until the field is full. On Aug 15 the waitlist fills open places, best first,
    /// and any still open go to the conference office's draw. A reply not yet due reads Pending. The coached program's
    /// answered bids keep the answer they were given.
    /// </summary>
    public List<FieldRow> Field(InvitationalEvent e, int season, DateOnly asOf)
    {
        var rows = new List<FieldRow>();
        var open = BidsOpen(season);
        if (e.InviteOnly)
        {
            foreach (var i in InvitedFour()) rows.Add(new(i, BidStatus.Accepted, "One of the four biggest programs", open, open, i == ManagedProgramId, Prestige.GetValueOrDefault(i, 50)));
            return rows;
        }
        int taken = 0;
        if (HostOf(e) is { } host)
        {
            rows.Add(new(host, BidStatus.Host, "Host school, always in", open, open, host == ManagedProgramId, 0));
            taken = 1;
        }
        var bids = ComputerBids(season)[e.Key].Select(b => (b.Id, b.Sent, b.Reply, b.Offer, Mine: (InvitationalBid?)null)).ToList();
        if (ManagedProgramId is { } me && me != HostOf(e))
            foreach (var b in MyBids(me, season).Where(b => b.Event == e.Key && b.Status != BidStatus.Queued))
                bids.Add((me, b.Sent, b.ReplyOn, b.Offer, b));
        var waitlist = new List<(int Id, double Score, DateOnly Sent, DateOnly Reply, bool Mine)>();
        foreach (var b in bids.OrderBy(b => b.Reply).ThenBy(b => b.Id))
        {
            double score = BidScore(e, b.Id, b.Offer, season);
            BidStatus st; string why;
            if (b.Mine is { Status: not BidStatus.Pending } decided) { st = decided.Status; why = decided.Reason; }
            else (st, why) = Decide(e, b.Id, score, taken, b.Mine?.CoachReputation, season);
            if (st == BidStatus.Accepted) taken++;
            if (st == BidStatus.Waitlist) waitlist.Add((b.Id, score, b.Sent, b.Reply, b.Mine != null));
            bool due = b.Reply <= asOf || b.Mine is { Status: not BidStatus.Pending };
            rows.Add(new(b.Id, due ? st : BidStatus.Pending, due ? why : $"Reply due {b.Reply:MMM d}", b.Sent, b.Reply, b.Mine != null, score));
        }
        if (asOf < FieldsSetOn(season)) return rows;
        // Aug 15: the waitlist first, then the conference office's draw.
        foreach (var w in waitlist.OrderByDescending(w => w.Score).ToList())
        {
            if (taken >= e.Size) break;
            int k = rows.FindIndex(r => r.ProgramId == w.Id);
            rows[k] = rows[k] with { Status = BidStatus.Accepted, Why = "Off the waitlist on Aug 15" };
            taken++;
        }
        if (taken < e.Size)
        {
            var busy = Catalog.Where(o => o.Kind == e.Kind && o.Key != e.Key).SelectMany(o => FieldCore(o, season)).ToHashSet();
            foreach (var r in rows) busy.Add(r.ProgramId);
            var draw = Programs.Select(t => t.Id).Where(i => !busy.Contains(i) && i != ManagedProgramId && EntryBlock(e, i) == null)
                .OrderBy(i => Stir(season, i, e.Key.Length * 53 + 11)).Take(e.Size - taken).ToList();
            var day = FieldsSetOn(season);
            foreach (var i in draw) rows.Add(new(i, BidStatus.Drawn, "Placed by the conference office's draw", day, day, false, 0));
        }
        return rows;
    }

    /// <summary>The programs an event's field holds before the draw (host, accepted bids and its waitlist), for the draw's
    /// \"already placed\" check (no recursion into other events' draws).</summary>
    private IEnumerable<int> FieldCore(InvitationalEvent e, int season)
    {
        if (e.InviteOnly) return InvitedFour();
        var list = new List<int>();
        if (HostOf(e) is { } h) list.Add(h);
        list.AddRange(ComputerBids(season)[e.Key].Select(b => b.Id));
        return list;
    }

    private (BidStatus, string) Decide(InvitationalEvent e, int id, double score, int taken, int? coachRep, int season)
    {
        if (EntryBlock(e, id, coachRep) is { } block) return (BidStatus.TurnedDown, block);
        var team = Program(id);
        bool inRegion = team != null && e.Regions.Contains(RegionOf(HomeState(team)));
        if (taken >= e.Size) return (BidStatus.TurnedDown, "The field was full by then");
        if (e.Regions.Length > 0 && !inRegion && !e.RegionHard && e.Travel == 0) return (BidStatus.Waitlist, "Outside the region: only if places stay open");
        if (score < Bar(e)) return (BidStatus.TurnedDown, "Not enough of a draw for the organisers");
        string why = inRegion && e.Regions.Length > 0 ? "Strong fit: region and prestige both met"
            : Prestige.GetValueOrDefault(id, 50) >= PowerPrestige ? "A big name for TV"
            : score - Prestige.GetValueOrDefault(id, 50) >= 5 ? "A strong bid: the terms won it" : "Meets every rule";
        return (BidStatus.Accepted, why);
    }

    /// <summary>
    /// The coached program's chances with a bid, 0-100 (the dialog's bar): the event's own rule played on a bid sent today, read
    /// as a likelihood rather than a verdict (a clear yes is "Good", a waitlist "Fair", a field that fills first a long shot).
    /// </summary>
    public int ChanceOf(InvitationalEvent e, int id, BidOffer offer, int season, DateOnly today, int? coachRep)
    {
        if (EntryBlock(e, id, coachRep) != null) return 0;
        if (id != ManagedProgramId || PlanOf(id) is not { } plan)
        {
            int left = e.Size - Field(e, season, today).Count(r => r.Status is BidStatus.Accepted or BidStatus.Host);
            return left <= 0 ? 5 : (int)Math.Clamp(50 + (BidScore(e, id, offer, season) - Bar(e)) * 2, 5, 90);
        }
        var probe = new InvitationalBid { Event = e.Key, Season = season, Offer = offer, Sent = today, ReplyOn = today.AddDays(10), CoachReputation = coachRep ?? 0 };
        var others = plan.Bids.Where(b => b.Season == season && b.Event == e.Key).ToList();
        foreach (var o in others) plan.Bids.Remove(o);
        plan.Bids.Add(probe);
        try
        {
            var row = Field(e, season, today.AddDays(10)).First(r => r.Mine);
            double margin = BidScore(e, id, offer, season) - Bar(e);
            return row.Status switch
            {
                BidStatus.Accepted => (int)Math.Clamp(68 + margin, 70, 90),
                BidStatus.Waitlist => 45,
                _ when row.Why.StartsWith("The field was full") => 18,
                _ => 8,
            };
        }
        finally { plan.Bids.Remove(probe); plan.Bids.AddRange(others); }
    }

    public static string ChanceWord(int pct) => pct >= 70 ? "Good" : pct >= 40 ? "Fair" : pct > 0 ? "Long shot" : "Not eligible";

    // ------------------------------------------------------------------------------------------
    // The coached program's bids.

    /// <summary>
    /// Run 392: sends a bid (or queues it as the backup bracket bid). One bracket bid at a time plus one backup, and one showcase.
    /// <paramref name="replaceMain"/> withdraws the pending bracket bid first (no cost). Returns null when sent, else why not.
    /// </summary>
    public string? PlaceBid(Team me, string key, BidOffer offer, bool replaceMain, DateOnly today, int coachRep)
    {
        if (EventOf(key) is not { } e) return "No such event.";
        if (!BiddingOpen(today)) return $"Bids are open from {BidsOpen(today.Year):MMM d} to {BidsClose(today.Year):MMM d}.";
        int season = InvitationalSeason(today);
        Program(me.Id)!.Money.Program.Schedule ??= new NonConferencePlan();
        var plan = PlanOf(me.Id)!;
        var mine = MyBids(me.Id, season);
        if (mine.Any(b => b.Event == key && b.Status is not BidStatus.TurnedDown)) return "You've already bid for this one.";
        if (HostOf(e) == me.Id) return "You're the host: you're in.";
        long left = TravelBudget(me.Id) - TravelCommitted(me.Id, season) + (replaceMain ? mine.Where(b => b.Backup == false && b.Status == BidStatus.Pending && EventOf(b.Event)!.IsBracket).Sum(b => CostOf(EventOf(b.Event)!, b.Offer)) : 0);
        if (EntryBlock(e, me.Id, coachRep, left - (offer == BidOffer.WaiveFee ? e.Fee : 0)) is { } block) return block + ".";
        var same = mine.Where(b => EventOf(b.Event)!.Kind == e.Kind && b.Status is BidStatus.Pending or BidStatus.Accepted or BidStatus.Waitlist or BidStatus.Queued).ToList();
        bool backup = false;
        if (e.IsBracket)
        {
            if (same.Any(b => b.Status == BidStatus.Accepted)) return "You're already in a bracket event this season.";
            var main = same.FirstOrDefault(b => !b.Backup);
            if (main != null)
            {
                if (replaceMain) { main.Status = BidStatus.Withdrawn; main.Reason = "Withdrawn"; foreach (var q in same.Where(b => b.Backup)) { q.Status = BidStatus.Withdrawn; q.Reason = "Withdrawn"; } }
                else
                {
                    foreach (var q in same.Where(b => b.Backup)) { q.Status = BidStatus.Withdrawn; q.Reason = "Replaced"; }
                    backup = true;
                }
            }
        }
        else if (same.Count > 0) return "One showcase bid at a time: withdraw the other first.";
        var bid = new InvitationalBid { Event = key, Season = season, Offer = offer, Backup = backup, CoachReputation = coachRep };
        if (backup)
        {
            var main = same.First(b => !b.Backup);
            if (main.Status is BidStatus.TurnedDown) Send(bid, today);
            else { bid.Status = BidStatus.Queued; bid.Sent = main.ReplyOn; bid.ReplyOn = main.ReplyOn; }
        }
        else Send(bid, today);
        plan.Bids.Add(bid);
        _cpuBids.Remove(season); // no effect on computer bids; keeps the cache honest after a program change
        return null;

        void Send(InvitationalBid b, DateOnly on) { b.Status = BidStatus.Pending; b.Sent = on; b.ReplyOn = on.AddDays(7 + Stir(on.DayNumber, me.Id, key.Length * 17) % 8); }
    }

    /// <summary>Run 392: withdraws a pending or queued bid at no cost (an accepted one stands: the AD won't pull out).</summary>
    public string? WithdrawBid(Team me, string key, DateOnly today)
    {
        var b = MyBids(me.Id, InvitationalSeason(today)).FirstOrDefault(x => x.Event == key);
        if (b == null) return "No bid to withdraw.";
        if (b.Status is not (BidStatus.Pending or BidStatus.Queued or BidStatus.Waitlist)) return "An accepted bid stands: the AD won't pull out.";
        b.Status = BidStatus.Withdrawn; b.Reason = "Withdrawn";
        // A withdrawn first bracket bid lets the backup go out today.
        if (!b.Backup && EventOf(key)!.IsBracket)
            foreach (var q in MyBids(me.Id, b.Season).Where(x => x.Backup && x.Status == BidStatus.Queued))
            { q.Backup = false; q.Status = BidStatus.Pending; q.Sent = today; q.ReplyOn = today.AddDays(7 + Stir(today.DayNumber, me.Id, q.Event.Length * 17) % 8); }
        return null;
    }

    /// <summary>
    /// Run 392: answers the coached program's bids whose reply falls due by <paramref name="upTo"/> (in date order, so a turned-down
    /// first bracket bid sends the backup that day). Returns the replies to post, each with its date.
    /// </summary>
    public List<(InvitationalBid Bid, InvitationalEvent Event, DateOnly On)> AnswerBids(int me, DateOnly upTo)
    {
        var told = new List<(InvitationalBid, InvitationalEvent, DateOnly)>();
        if (PlanOf(me) is not { } plan) return told;
        for (int guard = 0; guard < 6; guard++)
        {
            var due = plan.Bids.Where(b => b.Status == BidStatus.Pending && b.ReplyOn <= upTo).OrderBy(b => b.ReplyOn).FirstOrDefault();
            if (due == null) break;
            var e = EventOf(due.Event)!;
            var row = Field(e, due.Season, due.ReplyOn).FirstOrDefault(r => r.Mine);
            due.Status = row?.Status is BidStatus.Accepted or BidStatus.Waitlist or BidStatus.TurnedDown ? row.Status : BidStatus.TurnedDown;
            due.Reason = row?.Why ?? "The field was full by then";
            told.Add((due, e, due.ReplyOn));
            if (e.IsBracket && !due.Backup)
                foreach (var q in plan.Bids.Where(b => b.Season == due.Season && b.Backup && b.Status == BidStatus.Queued))
                {
                    if (due.Status == BidStatus.TurnedDown) { q.Status = BidStatus.Pending; q.Sent = due.ReplyOn; q.ReplyOn = due.ReplyOn.AddDays(7 + Stir(due.ReplyOn.DayNumber, me, q.Event.Length * 17) % 8); }
                    else if (due.Status == BidStatus.Accepted) { q.Status = BidStatus.Withdrawn; q.Reason = $"Not needed: {e.Name} said yes"; }
                }
        }
        return told;
    }

    /// <summary>Run 392: on Aug 15 a waitlisted bid of the coached program is answered from the set field.</summary>
    public List<(InvitationalBid Bid, InvitationalEvent Event)> SettleWaitlist(int me, int season)
    {
        var done = new List<(InvitationalBid, InvitationalEvent)>();
        foreach (var b in MyBids(me, season).Where(b => b.Status == BidStatus.Waitlist))
        {
            var e = EventOf(b.Event)!;
            b.Status = BidStatus.Pending; // read the field as if undecided, then keep the answer
            var row = Field(e, season, FieldsSetOn(season)).FirstOrDefault(r => r.Mine);
            bool inField = row?.Why == "Off the waitlist on Aug 15";
            b.Status = inField ? BidStatus.Accepted : BidStatus.TurnedDown;
            b.Reason = inField ? "Off the waitlist on Aug 15" : "The waitlist didn't reach you";
            done.Add((b, e));
        }
        return done;
    }
}
