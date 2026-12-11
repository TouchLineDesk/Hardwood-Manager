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
    /// <summary>I3: the hosting program of the coached program's own event (null for the ten).</summary>
    public int? HostId { get; init; }
    /// <summary>I3: the own event's badge shape, uploaded logo and format (null/"" for the ten: a disc and the bracket or card).</summary>
    public string Shape { get; init; } = "circle";
    public string? Logo { get; init; }
    public HostFormat? Format { get; init; }
    public string HostSlot { get; init; } = "";
    public bool IsOwn => HostId != null;
    public bool IsRoundRobin => Format == HostFormat.RoundRobin;
    public bool IsBracket => Kind == InvitationalKind.Bracket;
    public string KindText => IsRoundRobin ? "Round robin · 4" : IsBracket ? $"Bracket · {Size}" : "Showcase";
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

    /// <summary>Run 393: a copy (the season's fields answer the bids on a copy first).</summary>
    public InvitationalBid Copy() => (InvitationalBid)MemberwiseClone();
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

    /// <summary>
    /// Review (run 392): prestige as the organisers read it for a season's bidding, frozen the first time that season's bids are
    /// read (kept in the coached program's plan, so a reload or the summer's prestige moves can't change answers already given).
    /// Without a coached program, today's prestige.
    /// </summary>
    public double InvPrestige(int id)
    {
        if (ManagedProgramId is { } me && PlanOf(me) is { SnapPrestige.Count: > 0 } plan) return plan.SnapPrestige.GetValueOrDefault(id, Prestige.GetValueOrDefault(id, 50));
        return Prestige.GetValueOrDefault(id, 50);
    }

    /// <summary>Freezes prestige for <paramref name="season"/>'s bidding (once; a later season replaces it).</summary>
    public void SnapshotPrestige(int season)
    {
        if (ManagedProgramId is not { } me || Program(me) is not { } mine) return;
        mine.Money.Program.Schedule ??= new NonConferencePlan();
        var plan = mine.Money.Program.Schedule;
        if (plan.SnapSeason >= season && plan.SnapPrestige.Count > 0) return;
        plan.SnapSeason = season;
        plan.SnapPrestige = Programs.ToDictionary(t => t.Id, t => Math.Round(Prestige.GetValueOrDefault(t.Id, 50), 2));
        _cpuBids.Clear();
    }

    /// <summary>A reply comes 7-14 days after a bid, and never after the day before the fields are set.</summary>
    private static DateOnly ReplyDay(DateOnly sent, int id, string key, int season)
    {
        var d = sent.AddDays(7 + Stir(sent.DayNumber, id, StableKey(key) % 1000) % 8);
        var last = FieldsSetOn(season).AddDays(-1);
        return d > last ? (sent > last ? sent : last) : d;
    }

    /// <summary>A stable number from an event's key (FNV-1a; never string.GetHashCode).</summary>
    private static int StableKey(string key)
    {
        unchecked { uint h = 2166136261; foreach (char ch in key) { h ^= ch; h *= 16777619; } return (int)(h & 0x7fffffff); }
    }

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
        PlanOf(id)?.Bids.Where(b => b.Season == season && b.Status != BidStatus.Withdrawn && EventOf(b.Event) != null).ToList() ?? new();

    /// <summary>The travel budget the coached program's live bids (pending, queued, accepted) already spend.</summary>
    public long TravelCommitted(int id, int season, string? except = null) =>
        MyBids(id, season).Where(b => b.Event != except && b.Status is BidStatus.Pending or BidStatus.Queued or BidStatus.Accepted or BidStatus.Waitlist)
            .Sum(b => EventOf(b.Event) is { } e ? CostOf(e, b.Offer) : 0);

    private static bool IsCarolinas(string state) => state is "NC" or "SC";

    /// <summary>The program that hosts an event (it takes a place), if the world has one in that city.</summary>
    public int? HostOf(InvitationalEvent e) => e.HostId is { } own ? own : e.HostCity is { } city
        ? Programs.Where(t => t.City.Equals(city, StringComparison.OrdinalIgnoreCase)).Select(t => (int?)t.Id).FirstOrDefault()
          ?? Programs.Where(t => t.City.Contains(city, StringComparison.OrdinalIgnoreCase)).OrderBy(t => t.City.Length).Select(t => (int?)t.Id).FirstOrDefault()
        : null;

    /// <summary>The Crown Jewel Classic's fixed four: the four programs of highest prestige.</summary>
    public List<int> InvitedFour() => Programs.Select(t => t.Id).OrderByDescending(i => InvPrestige(i)).ThenBy(i => i).Take(4).ToList();

    /// <summary>The entry rules for a program, MET / SHORT / INFO. <paramref name="coachRep"/> is the coach's reputation for
    /// the coached program (null: a computer program, read by prestige).</summary>
    public List<EntryLine> EntryLines(InvitationalEvent e, int id, int? coachRep = null, long? budgetLeft = null)
    {
        var lines = new List<EntryLine>();
        double p = InvPrestige(id);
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
        double p = InvPrestige(id);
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
        SnapshotPrestige(season);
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
                if (HostsKind(id, kind)) continue; // a host plays its own event
                if (kind == InvitationalKind.Showcase && crown.Contains(id)) continue; // run 393: the invited four play the Crown Jewel
                var best = Catalog.Where(e => e.Kind == kind && !e.InviteOnly && EntryBlock(e, id) == null)
                    .OrderByDescending(e => Appeal(e, id) + Stir(season, id, StableKey(e.Key) % 1000) % 25).FirstOrDefault();
                if (best == null) continue;
                var sent = BidsOpen(season).AddDays(Stir(season, id, best.Size + 501) % Math.Max(1, window));
                var reply = ReplyDay(sent, id, best.Key, season);
                var offer = (Stir(season, id, 888) % 10) switch { 0 or 1 => BidOffer.ReturnGame, 2 => BidOffer.WaiveFee, _ => BidOffer.Standard };
                byEvent[best.Key].Add((id, sent, reply, offer));
            }
        }
        _cpuBids[season] = byEvent;
        return byEvent;
    }

    /// <summary>Whether a program hosts an event of this kind (it plays that one: no other of the kind).</summary>
    public bool HostsKind(int id, InvitationalKind kind) => Catalog.Any(e => e.Kind == kind && HostOf(e) == id);

    /// <summary>How much an event appeals to a program (its region, and money it doesn't have to spend).</summary>
    private double Appeal(InvitationalEvent e, int id)
    {
        var team = Program(id);
        double a = e.Fee / 10_000.0 - e.Travel / 20_000.0;
        if (team != null && e.Regions.Contains(RegionOf(HomeState(team)))) a += 10;
        if (e.MinPrestige > 0 && InvPrestige(id) >= e.MinPrestige) a += 4; // a program that can go big does
        return a;
    }

    /// <summary>How strongly the event wants a bid: prestige, a region it prefers, what the bid offers, and a little luck.</summary>
    private double BidScore(InvitationalEvent e, int id, BidOffer offer, int season)
    {
        var team = Program(id);
        double s = InvPrestige(id) + Stir(season, id, StableKey(e.Key) % 1000 + 7) % 9 - 4;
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
    public List<FieldRow> Field(InvitationalEvent e, int season, DateOnly asOf, bool withDraw = true)
    {
        if (e.IsOwn) return HostedFor(season) != null ? OwnField(e, season, asOf, withDraw) : new List<FieldRow>(); // I3
        var rows = new List<FieldRow>();
        var open = BidsOpen(season);
        if (e.InviteOnly)
        {
            foreach (var i in InvitedFour()) rows.Add(new(i, BidStatus.Accepted, "One of the four biggest programs", open, open, i == ManagedProgramId, InvPrestige(i)));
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
        if (asOf < FieldsSetOn(season) || !withDraw) return rows;
        // Aug 15: the waitlist first, then the conference office's draw.
        foreach (var w in waitlist.OrderByDescending(w => w.Score).ToList())
        {
            int k = rows.FindIndex(r => r.ProgramId == w.Id);
            // Run 393: a waitlisted bid the field didn't reach is answered too (it read "Waitlist" all season).
            if (taken >= e.Size) { rows[k] = rows[k] with { Status = BidStatus.TurnedDown, Why = "The waitlist didn't reach them" }; continue; }
            rows[k] = rows[k] with { Status = BidStatus.Accepted, Why = "Off the waitlist on Aug 15" };
            taken++;
        }
        var day = FieldsSetOn(season);
        if (PlayedOldEvents(season)) return rows; // review (run 393): an older build's season has no draw of these events
        // Run 393 (I2): once the season is drawn, the places the draw filled are the ones played (a new career's first season
        // was drawn before there was a coached program; a short field was made up).
        if (Season.Year == season && Season.InvitationalFields.TryGetValue(e.Key, out var played))
        {
            var placed = rows.Where(r => r.Status is BidStatus.Accepted or BidStatus.Host).Select(r => r.ProgramId).ToHashSet();
            foreach (var i in played.Where(i => !placed.Contains(i))) rows.Add(new(i, BidStatus.Drawn, "Placed by the conference office's draw", day, day, i == ManagedProgramId, 0));
            return rows;
        }
        foreach (var i in Draws(season)[e.Key]) rows.Add(new(i, BidStatus.Drawn, "Placed by the conference office's draw", day, day, i == ManagedProgramId, 0));
        return rows;
    }

    /// <summary>
    /// Review (run 392): the conference office's draw for every event of a season at once, in catalogue order, so nobody is drawn
    /// twice or into an event of a kind he already plays (a host, a bidder or an earlier draw).
    /// </summary>
    private Dictionary<string, List<int>> Draws(int season)
    {
        var result = Catalog.ToDictionary(e => e.Key, _ => new List<int>());
        var day = FieldsSetOn(season);
        foreach (var kind in new[] { InvitationalKind.Bracket, InvitationalKind.Showcase })
        {
            var events = Catalog.Where(e => e.Kind == kind).ToList();
            var pre = events.ToDictionary(e => e.Key, e => Field(e, season, day, withDraw: false));
            var busy = pre.Values.SelectMany(rows => rows.Select(r => r.ProgramId)).ToHashSet();
            if (ManagedProgramId is { } host && HostsOwnKind(host, kind, season)) busy.Add(host); // I3: it plays its own event
            // Run 393: the coached program is drawn like any other when it didn't bid for an event of this kind (one that bid is in
            // the bidders' rows above, so it isn't drawn).
            foreach (var e in events)
            {
                if (e.InviteOnly) continue;
                var rows = pre[e.Key];
                int taken = rows.Count(r => r.Status is BidStatus.Accepted or BidStatus.Host);
                int waiting = rows.Count(r => r.Status == BidStatus.Waitlist);
                int need = Math.Max(0, e.Size - taken - waiting);
                var draw = Programs.Select(t => t.Id).Where(i => !busy.Contains(i) && EntryBlock(e, i) == null)
                    .OrderBy(i => Stir(season, i, StableKey(e.Key) % 1000 + 11)).Take(need).ToList();
                foreach (var i in draw) busy.Add(i);
                result[e.Key] = draw;
            }
        }
        return result;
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
            : InvPrestige(id) >= PowerPrestige ? "A big name for TV"
            : score - InvPrestige(id) >= 5 ? "A strong bid: the terms won it" : "Meets every rule";
        return (BidStatus.Accepted, why);
    }

    /// <summary>
    /// The coached program's chances with a bid, 0-100 (the dialog's bar): the event's own rule played on a bid sent today, read
    /// as a likelihood rather than a verdict (a clear yes is "Good", a waitlist "Fair", a field that fills first a long shot).
    /// </summary>
    public int ChanceOf(InvitationalEvent e, int id, BidOffer offer, int season, DateOnly today, int? coachRep)
    {
        if (HostOf(e) == id || e.InviteOnly && InvitedFour().Contains(id)) return 100;
        if (EntryBlock(e, id, coachRep) != null) return 0;
        if (id != ManagedProgramId || PlanOf(id) is not { } plan)
        {
            int left = e.Size - Field(e, season, today).Count(r => r.Status is BidStatus.Accepted or BidStatus.Host);
            return left <= 0 ? 5 : (int)Math.Clamp(50 + (BidScore(e, id, offer, season) - Bar(e)) * 2, 5, 90);
        }
        var probe = new InvitationalBid { Event = e.Key, Season = season, Offer = offer, Sent = today, ReplyOn = ReplyDay(today, id, e.Key, season), CoachReputation = coachRep ?? 0 };
        var others = plan.Bids.Where(b => b.Season == season && b.Event == e.Key).ToList();
        foreach (var o in others) plan.Bids.Remove(o);
        plan.Bids.Add(probe);
        try
        {
            var row = Field(e, season, probe.ReplyOn, withDraw: false).First(r => r.Mine);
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
    /// H540 (run 400): the event that already fills a program's bracket or showcase slot this season without a bid of its own:
    /// one it hosts (a rotating host or its own I3 event), the Crown Jewel invitation (showcases), or a place the conference
    /// office's draw gave it. Null when the slot is empty. <paramref name="fields"/> are the season's fields as of today.
    /// </summary>
    public (string Name, string How)? SlotTakenBy(int id, InvitationalKind kind, int season, IReadOnlyDictionary<string, List<FieldRow>> fields)
    {
        if (HostsOwnKind(id, kind, season)) return (HostedFor(season)!.Name, "your own event");
        foreach (var e in EventsOf(season).Where(e => e.Kind == kind))
        {
            if (HostOf(e) == id) return (e.Name, "you're the host");
            if (e.InviteOnly && InvitedFour().Contains(id)) return (e.Name, "invited");
            if (fields.TryGetValue(e.Key, out var f) && f.Any(r => r.ProgramId == id && r.Status == BidStatus.Drawn)) return (e.Name, "the conference office's draw");
        }
        return null;
    }

    /// <summary>
    /// Run 392: sends a bid (or queues it as the backup bracket bid). One bracket bid at a time plus one backup, and one showcase.
    /// <paramref name="replaceMain"/> withdraws the pending bracket bid first (no cost). Returns null when sent, else why not.
    /// </summary>
    public string? PlaceBid(Team me, string key, BidOffer offer, bool replaceMain, DateOnly today, int coachRep)
    {
        if (EventOf(key) is not { } e) return "No such event.";
        if (!BiddingOpen(today)) return $"Bids are open from {BidsOpen(today.Year):MMM d} to {BidsClose(today.Year):MMM d}.";
        int season = InvitationalSeason(today);
        // Review (run 393): once the season is drawn (a national coach's summer walks on into June), the fields are played.
        if (Season.Year >= season) return $"The {season}-{(season + 1) % 100:00} fields are already drawn into the schedule.";
        SnapshotPrestige(season);
        var plan = PlanOf(me.Id)!;
        var mine = MyBids(me.Id, season);
        if (HostOf(e) == me.Id) return "You're the host: you're in.";
        if (Catalog.FirstOrDefault(o => o.Kind == e.Kind && HostOf(o) == me.Id) is { } hosted) return $"You host the {hosted.Name}: that's your {(e.IsBracket ? "bracket event" : "showcase")}.";
        if (mine.Any(b => b.Event == key)) return "You've already bid for this one this season.";
        if (!e.IsBracket && InvitedFour().Contains(me.Id)) return "You're in the Crown Jewel Classic: that's your showcase."; // run 393
        if (HostsOwnKind(me.Id, e.Kind, season)) return $"You host the {HostedFor(season)!.Name}: that's your {(e.IsBracket ? "bracket event" : "showcase")}."; // I3
        var same = mine.Where(b => EventOf(b.Event)!.Kind == e.Kind && b.Status is BidStatus.Pending or BidStatus.Accepted or BidStatus.Waitlist or BidStatus.Queued).ToList();
        // Review (run 392): the live bracket bid is whichever is pending or waitlisted (a backup that went out is one).
        var main = e.IsBracket ? same.FirstOrDefault(b => b.Status is BidStatus.Pending or BidStatus.Waitlist) : null;
        var queued = same.Where(b => b.Status == BidStatus.Queued).ToList();
        long freed = replaceMain && main != null ? CostOf(EventOf(main.Event)!, main.Offer) + queued.Sum(q => CostOf(EventOf(q.Event)!, q.Offer))
                   : queued.Sum(q => CostOf(EventOf(q.Event)!, q.Offer)); // a new backup replaces the queued one
        long left = TravelBudget(me.Id) - TravelCommitted(me.Id, season) + freed;
        if (EntryBlock(e, me.Id, coachRep, left - (offer == BidOffer.WaiveFee ? e.Fee : 0)) is { } block) return block + ".";
        bool backup = false;
        if (e.IsBracket)
        {
            if (same.Any(b => b.Status == BidStatus.Accepted)) return "You're already in a bracket event this season.";
            if (main != null && main.Status == BidStatus.Waitlist && !replaceMain) return $"The {EventOf(main.Event)!.Name} has you on its waitlist until {FieldsSetOn(season):MMM d}: withdraw from it to bid here.";
            foreach (var q in queued) { q.Status = BidStatus.Withdrawn; q.Reason = replaceMain ? "Withdrawn" : "Replaced"; }
            if (main != null)
            {
                if (replaceMain) { main.Status = BidStatus.Withdrawn; main.Reason = "Withdrawn"; }
                else backup = true;
            }
        }
        else if (same.Count > 0) return "One showcase bid at a time: withdraw the other first.";
        var bid = new InvitationalBid { Event = key, Season = season, Offer = offer, Backup = backup, CoachReputation = coachRep };
        if (backup) { bid.Status = BidStatus.Queued; bid.Sent = main!.ReplyOn; bid.ReplyOn = main.ReplyOn; }
        else Send(bid, today, me.Id, season);
        plan.Bids.Add(bid);
        return null;
    }

    private static void Send(InvitationalBid b, DateOnly on, int id, int season)
    {
        b.Backup = false; b.Status = BidStatus.Pending; b.Sent = on; b.ReplyOn = ReplyDay(on, id, b.Event, season);
    }

    /// <summary>Run 392: withdraws a pending or queued bid at no cost (an accepted one stands: the AD won't pull out).</summary>
    public string? WithdrawBid(Team me, string key, DateOnly today)
    {
        var b = MyBids(me.Id, InvitationalSeason(today)).FirstOrDefault(x => x.Event == key);
        if (b == null) return "No bid to withdraw.";
        if (Season.Year >= b.Season) return "The fields are already drawn into the schedule."; // review (run 393)
        if (b.Status is not (BidStatus.Pending or BidStatus.Queued or BidStatus.Waitlist)) return "An accepted bid stands: the AD won't pull out.";
        bool live = b.Status is BidStatus.Pending or BidStatus.Waitlist;
        b.Status = BidStatus.Withdrawn; b.Reason = "Withdrawn";
        // A withdrawn live bracket bid lets the backup go out today (while bids are open).
        if (live && EventOf(key)!.IsBracket)
            foreach (var q in MyBids(me.Id, b.Season).Where(x => x.Status == BidStatus.Queued))
                if (BiddingOpen(today)) Send(q, today, me.Id, b.Season); else { q.Status = BidStatus.Withdrawn; q.Reason = "Bidding had closed"; }
        return null;
    }

    /// <summary>
    /// Run 392: answers the coached program's bids whose reply falls due by <paramref name="upTo"/> (in date order, so a turned-down
    /// bracket bid sends the backup that day). Returns the replies to post, each with its date.
    /// </summary>
    public List<(InvitationalBid Bid, InvitationalEvent Event, DateOnly On)> AnswerBids(int me, DateOnly upTo)
    {
        var told = new List<(InvitationalBid, InvitationalEvent, DateOnly)>();
        if (PlanOf(me) is not { } plan) return told;
        for (int guard = 0; guard < 8; guard++)
        {
            var due = plan.Bids.Where(b => b.Status == BidStatus.Pending && b.ReplyOn <= upTo && EventOf(b.Event) != null).OrderBy(b => b.ReplyOn).FirstOrDefault();
            if (due == null) break;
            var e = EventOf(due.Event)!;
            var row = Field(e, due.Season, due.ReplyOn, withDraw: false).FirstOrDefault(r => r.Mine);
            due.Status = row?.Status is BidStatus.Accepted or BidStatus.Waitlist or BidStatus.TurnedDown ? row.Status : BidStatus.TurnedDown;
            due.Reason = row?.Why ?? "The field was full by then";
            told.Add((due, e, due.ReplyOn));
            if (e.IsBracket)
                foreach (var q in plan.Bids.Where(b => b.Season == due.Season && b.Status == BidStatus.Queued).ToList())
                {
                    if (due.Status == BidStatus.TurnedDown) Send(q, due.ReplyOn, me, due.Season);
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
            var row = Field(e, season, FieldsSetOn(season)).FirstOrDefault(r => r.Mine);
            bool inField = row?.Why == "Off the waitlist on Aug 15";
            b.Status = inField ? BidStatus.Accepted : BidStatus.TurnedDown;
            b.Reason = inField ? "Off the waitlist on Aug 15" : "The waitlist didn't reach you";
            done.Add((b, e));
        }
        // The fields are set: a backup still waiting can't go out any more.
        if (PlanOf(me) is { } plan)
            foreach (var q in plan.Bids.Where(b => b.Season == season && b.Status == BidStatus.Queued))
            { q.Status = BidStatus.Withdrawn; q.Reason = "The fields were set first"; }
        return done;
    }
}
