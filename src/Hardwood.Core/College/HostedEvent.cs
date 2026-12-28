using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>I3 (`danny-invitationals-dec10`, host your own): the formats a hosted event can take. <see cref="Bracket12"/> is shown
/// greyed (a field of twelve needs byes the bracket engine doesn't draw yet).</summary>
public enum HostFormat { Bracket4, Bracket8, Bracket12, RoundRobin, Showcase }

/// <summary>
/// I3: the coached program's own invitational, as the event builder sets it. Kept in the program's <see cref="NonConferencePlan"/>
/// (saved with the program's books as JSON; an older save has none). It's played from <see cref="FirstSeason"/> on, every season,
/// with whatever the spec says when that season's field is set (Aug 15): the builder is locked from Aug 15 until the season is drawn.
/// </summary>
public sealed class HostedEvent
{
    public string Name { get; set; } = "";
    /// <summary>One of <see cref="CollegeWorld.HostSymbols"/>.</summary>
    public string Symbol { get; set; } = "ball";
    /// <summary>One of <see cref="CollegeWorld.HostShapes"/> (circle, shield, hexagon, diamond, square).</summary>
    public string Shape { get; set; } = "circle";
    /// <summary>An uploaded logo's file name, copied into the careers folder's "Event logos" folder (null: the crest is drawn).</summary>
    public string? Logo { get; set; }
    public string Main { get; set; } = "#1B2433";
    public string Trim { get; set; } = "#E2C172";
    /// <summary>One of <see cref="CollegeWorld.HostSlots"/>' keys.</summary>
    public string Slot { get; set; } = "december";
    /// <summary>"" plays in the host's own arena; otherwise one of <see cref="CollegeWorld.HostCities"/>.</summary>
    public string City { get; set; } = "";
    public HostFormat Format { get; set; } = HostFormat.Bracket4;
    /// <summary>"" any region, else one of the five recruiting regions (a rule: bids from elsewhere are turned down).</summary>
    public string Region { get; set; } = "";
    public int MinPrestige { get; set; }
    /// <summary>The appearance fee the event pays each visitor.</summary>
    public long Fee { get; set; } = 50_000;
    /// <summary>What each visitor pays to enter (a buy-in; 0 for none).</summary>
    public long BuyIn { get; set; }
    /// <summary>The average ticket, in dollars.</summary>
    public int Ticket { get; set; } = 30;
    /// <summary>Programs the host invites by hand (they answer 7 days later).</summary>
    public List<int> Invites { get; set; } = new();
    /// <summary>The day each invitation went out (it's answered 7 days later; one sent before bids open is answered from then).</summary>
    public Dictionary<int, DateOnly> InvitedOn { get; set; } = new();
    /// <summary>The host's answers to bids, "season:programId" → accepted (true) or turned down (false).</summary>
    public Dictionary<string, bool> Picks { get; set; } = new();
    public int FirstSeason { get; set; }
    /// <summary>The hosting program's id.</summary>
    public int Host { get; set; }
    public DateOnly CreatedOn { get; set; }
    /// <summary>The event's own standing, 20-95 (starts at 45): a strong field and a full arena build it, an empty one costs it.</summary>
    public double Standing { get; set; } = 45;
    /// <summary>The seasons whose standing and money have been settled (so a reload can't count one twice).</summary>
    public List<int> Settled { get; set; } = new();

    public InvitationalKind Kind => Format == HostFormat.Showcase ? InvitationalKind.Showcase : InvitationalKind.Bracket;
    public int Size => Format switch { HostFormat.Bracket8 => 8, HostFormat.Bracket12 => 12, _ => 4 };
    public HostedEvent Copy()
    {
        var c = (HostedEvent)MemberwiseClone();
        c.Invites = Invites.ToList(); c.InvitedOn = new(InvitedOn); c.Picks = new(Picks); c.Settled = Settled.ToList();
        return c;
    }
}

/// <summary>I3: the builder's live projection: bids expected against open places, and one season's money.</summary>
public sealed record HostProjection(int ExpectedBids, int OpenPlaces, int Crowd, int Seats, long Gate, long Tv, long BuyIns, long Fees, long Venue)
{
    public long Net => Gate + Tv + BuyIns - Fees - Venue;
}

public sealed partial class CollegeWorld
{
    // ------------------------------------------------------------------------------------------
    // I3 (`danny-invitationals-dec10`): host your own. Unlocks at prestige 70 and $750K in the program fund. The event is an
    // InvitationalEvent with the key "own"; computer programs bid for it on their own hashes (a separate roll, so no catalogue
    // event's bids or field move), the host answers the bids and sends invitations, and the field is filled after every
    // catalogue event's (a program already in an event that day is left out). Nothing reads the world's random stream.

    public const string OwnKey = "own";
    public const double HostPrestige = 70;
    public const long HostFund = 750_000;

    public static readonly IReadOnlyList<string> HostSymbols = new[] { "ball", "crown", "bridge", "palm", "card", "sun", "city", "ribbon", "queen", "volcano", "star", "flame" };
    public static readonly IReadOnlyList<string> HostShapes = new[] { "circle", "shield", "hexagon", "diamond", "square" };
    public static readonly IReadOnlyList<(string Key, string Label)> HostSlots = new[]
    {
        ("opening", "Opening week"), ("feast", "Feast Week"), ("thanksgiving", "Thanksgiving"), ("december", "Early December"), ("christmas", "Christmas week"),
    };
    public static readonly IReadOnlyList<string> HostCities = new[] { "Las Vegas", "Nashville", "Atlantic City", "Orlando", "Phoenix", "Chicago", "Brooklyn", "Anaheim" };
    public static readonly IReadOnlyList<string> HostRegions = new[] { "Northeast", "Southeast", "Midwest", "Southwest", "West" };
    /// <summary>The 20 colour presets (main and trim pick from the same list).</summary>
    public static readonly IReadOnlyList<string> HostColours = new[]
    {
        "#1B2433", "#123A4A", "#0F4A46", "#103A2A", "#3B2A6B", "#3A1420", "#4A2A10", "#24272E", "#7A1F2B", "#0E3B7A",
        "#E2C172", "#F6D58A", "#FFC46B", "#FF9A6B", "#FF8FC8", "#CDB8FF", "#7FC4FF", "#8FD3E8", "#9EF0C4", "#F2F4F7",
    };

    /// <summary>The coached program's hosted event spec (null: none).</summary>
    public HostedEvent? Hosted(int id) => PlanOf(id)?.Hosted;

    /// <summary>The spec played in <paramref name="season"/> (null: the program hosts nothing that season).</summary>
    public HostedEvent? HostedFor(int season)
    {
        if (ManagedProgramId is not { } me) return null;
        // Once a season is drawn, it plays the spec it was drawn with (a change made since applies from the next one).
        if (Season.Year == season && Season.Games.Count > 0) return Season.HostedSpec is { } drawn && drawn.Host == me ? drawn : null;
        return Hosted(me) is { } h && season >= h.FirstSeason ? h : null;
    }

    /// <summary>Why the coached program can't host yet (null: it can).</summary>
    public string? HostBlock(int id)
    {
        double p = Prestige.GetValueOrDefault(id, 50);
        long fund = Program(id) is { } t ? ProgramBuilding.FundOf(t, p) : 0;   // H923
        if (p < HostPrestige && fund < HostFund) return $"Needs prestige {HostPrestige:0} (now {p:0}) and {Money(HostFund)} in the program fund (now {Money(fund)})";
        if (p < HostPrestige) return $"Needs prestige {HostPrestige:0} (now {p:0})";
        if (fund < HostFund) return $"Needs {Money(HostFund)} in the program fund (now {Money(fund)})";
        return null;
    }

    /// <summary>The first season a change made today can apply to: the next season not yet drawn, if its field isn't set yet.
    /// Null between Aug 15 and the day that season is drawn (the field is set: the builder is locked).</summary>
    public int? HostEditSeason(DateOnly today)
    {
        int next = Season.Year + 1;
        return today >= FieldsSetOn(next) ? null : next;
    }

    /// <summary>
    /// Saves the builder's spec (creating the event or changing it). Null when saved, else why not. The spec applies from the next
    /// season not yet drawn; the event's standing, history and the host's answers carry over.
    /// </summary>
    public string? SaveHosted(int id, HostedEvent spec, DateOnly today)
    {
        if (Program(id) is not { } team) return "No program.";
        var have = Hosted(id);
        if (have == null && HostBlock(id) is { } block) return block + ".";
        if (HostEditSeason(today) is not { } season) return $"The field was set {FieldsSetOn(Season.Year + 1):MMM d}: changes open again once the season is drawn.";
        string name = spec.Name.Trim();
        if (name.Length < 3) return "Give the event a name (3 letters or more).";
        if (name.Length > 40) return "Keep the name to 40 letters.";
        if (Catalog.Any(e => e.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return "That name belongs to another event.";
        if (spec.Format == HostFormat.Bracket12) return "A field of twelve isn't playable yet: pick 4, 8, a round robin or a showcase.";
        if (!HostSymbols.Contains(spec.Symbol) || !HostShapes.Contains(spec.Shape)) return "Pick a symbol and a badge shape.";
        if (!HostSlots.Any(s => s.Key == spec.Slot)) return "Pick a holiday slot.";
        if (spec.City.Length > 0 && !HostCities.Contains(spec.City)) return "Pick a city from the list.";
        if (spec.Region.Length > 0 && !HostRegions.Contains(spec.Region)) return "Pick a region from the list.";
        if (spec.Logo != null && !System.Text.RegularExpressions.Regex.IsMatch(spec.Logo, @"^event-\d+-\d{14}\.(png|jpg|webp)$")) return "That logo file isn't one the game copied.";
        // Review: a program already in (or bidding for) one of the ten of this kind can't host that kind the same season.
        var kind = spec.Kind;
        if (MyBids(id, season).FirstOrDefault(b => EventOf(b.Event)?.Kind == kind && b.Status is BidStatus.Accepted or BidStatus.Pending or BidStatus.Waitlist or BidStatus.Queued) is { } busy)
            return busy.Status == BidStatus.Accepted
                ? $"You're in the {EventOf(busy.Event)!.Name} in {season}-{(season + 1) % 100:00}: host a {(kind == InvitationalKind.Bracket ? "showcase" : "bracket or round robin")} that season, or wait a year."
                : $"Withdraw your bid for the {EventOf(busy.Event)!.Name} first: you can't play two {(kind == InvitationalKind.Bracket ? "bracket events" : "showcases")} a season.";
        team.Money.Program.Schedule ??= new NonConferencePlan();
        var keep = have ?? new HostedEvent { FirstSeason = season, CreatedOn = today };
        var saved = spec.Copy();
        saved.Name = name;
        saved.MinPrestige = Math.Clamp(spec.MinPrestige, 0, 80);
        saved.Fee = Math.Clamp(spec.Fee, 0, 300_000);
        saved.BuyIn = Math.Clamp(spec.BuyIn, 0, 200_000);
        saved.Ticket = Math.Clamp(spec.Ticket, 10, 150);
        saved.Invites = spec.Invites.Where(i => i != id && Program(i) != null).Distinct().Take(saved.Size - 1).ToList();
        saved.FirstSeason = have == null ? season : Math.Min(keep.FirstSeason, season);
        saved.CreatedOn = keep.CreatedOn;
        saved.Standing = keep.Standing;
        saved.Settled = keep.Settled.ToList();
        saved.Picks = keep.Picks;
        saved.InvitedOn = saved.Invites.ToDictionary(i => i, i => keep.InvitedOn.TryGetValue(i, out var d) ? d : today);
        saved.Host = id;
        team.Money.Program.Schedule.Hosted = saved;
        return null;
    }

    /// <summary>The hosted event as an invitational (the key "own") for <paramref name="season"/>, or null.</summary>
    public InvitationalEvent? OwnEvent(int season)
    {
        if (HostedFor(season) is not { } h || Program(h.Host) is not { } host) return null;
        string slot = HostSlots.FirstOrDefault(s => s.Key == h.Slot).Label ?? "Early December";
        string where = h.City.Length > 0 ? h.City : $"{host.City}, home arena";
        return new InvitationalEvent(OwnKey, h.Name, h.Kind, h.Size, slot, where, h.Symbol, h.Main, h.Trim)
        {
            MinPrestige = h.MinPrestige, Fee = h.Fee, Regions = h.Region.Length > 0 ? new[] { h.Region } : Array.Empty<string>(), RegionHard = h.Region.Length > 0,
            RegionText = h.Region.Length > 0 ? $"{h.Region} programs only" : "", HostId = h.Host, HostSlot = h.Slot, Shape = h.Shape, Logo = h.Logo, Format = h.Format,
            Entry = new[] { "Yours" },
        };
    }

    /// <summary>The events of a season: the ten, then the coached program's own (if it hosts one that season).</summary>
    public List<InvitationalEvent> EventsOf(int season)
    {
        var list = Catalog.ToList();
        if (OwnEvent(season) is { } own) list.Add(own);
        return list;
    }

    /// <summary>An event by key for a season (the ten, or "own").</summary>
    public InvitationalEvent? FindEvent(string key, int season) => key == OwnKey ? OwnEvent(season) : EventOf(key);

    /// <summary>Whether the coached program hosts its own event of this kind in <paramref name="season"/> (it plays that one).</summary>
    public bool HostsOwnKind(int id, InvitationalKind kind, int season) => id == ManagedProgramId && HostedFor(season)?.Kind == kind;

    /// <summary>
    /// The hosted event's game days: free days (no non-conference date) from the slot's anchor, one per round (three for a round
    /// robin, two for a bracket of four, three for eight, one for a showcase).
    /// </summary>
    public static List<DateOnly> OwnDates(HostedEvent h, int year) => OwnDates(h.Slot, h.Format, year);

    private static List<DateOnly> HostedEventDates(InvitationalEvent e, int year) => OwnDates(e.HostSlot, e.Format ?? HostFormat.Bracket4, year);

    public static List<DateOnly> OwnDates(string slot, HostFormat format, int year)
    {
        var t = Thanksgiving(year);
        var anchor = slot switch
        {
            "opening" => NonConferenceDates(year)[0].AddDays(1),
            "feast" => t.AddDays(-3),
            "thanksgiving" => t,
            "christmas" => new DateOnly(year, 12, 19),
            _ => new DateOnly(year, 12, 2),
        };
        int n = format switch { HostFormat.Showcase => 1, HostFormat.Bracket4 => 2, _ => 3 };
        var nc = NonConferenceDates(year).ToHashSet();
        foreach (var ten in Catalog) nc.UnionWith(EventDates(ten, year)); // review: never on one of the ten events' days (the host can't play twice)
        var days = new List<DateOnly>();
        for (var d = anchor; days.Count < n; d = d.AddDays(1))
            if (!nc.Contains(d)) days.Add(d);
        return days;
    }

    /// <summary>How likely a visiting program is to bid for the hosted event, 0-0.4: the money (the fee less any buy-in), the event's
    /// standing, the venue (a destination city helps), a one-night showcase is an easy yes, and bigger names wait for bigger stages.
    /// About 18 bids from the world's programs for an eight-team field at a $60K fee and a new event's standing.</summary>
    private static double OwnAppeal(HostedEvent h, double visitor, double host)
    {
        double a = 0.01 + (h.Fee - h.BuyIn) / 1_500_000.0 + (h.Standing - 45) / 300.0 + (h.City.Length > 0 ? 0.01 : -0.005);
        if (h.Format == HostFormat.Showcase) a += 0.01;
        if (visitor > host + 8) a -= 0.02;
        return Math.Clamp(a, 0.002, 0.4);
    }

    private double OwnAppeal(HostedEvent h, int id) => OwnAppeal(h, InvPrestige(id), InvPrestige(ManagedProgramId ?? id));

    /// <summary>The computer programs' bids for the hosted event (their own roll: no catalogue event's bids move).</summary>
    public List<(int Id, DateOnly Sent, DateOnly Reply)> OwnBids(int season)
    {
        var list = new List<(int, DateOnly, DateOnly)>();
        if (OwnEvent(season) is not { } e || HostedFor(season) is not { } h) return list;
        var start = BidsOpen(season);
        if (h.FirstSeason == season && h.CreatedOn > start) start = h.CreatedOn > BidsClose(season) ? BidsClose(season) : h.CreatedOn;
        int window = Math.Max(1, BidsClose(season).DayNumber - start.DayNumber - 7);
        foreach (var t in Programs)
        {
            int id = t.Id;
            if (id == ManagedProgramId || h.Invites.Contains(id) || EntryBlock(e, id) != null) continue;
            if (Stir(season, id, 3913) % 1000 >= OwnAppeal(h, id) * 1000) continue;
            var sent = start.AddDays(Stir(season, id, 3914) % window);
            list.Add((id, sent, ReplyDay(sent, id, OwnKey, season)));
        }
        return list;
    }

    private static string PickKey(int season, int id) => $"{season}:{id}";

    /// <summary>The host's answer to a bid (null: not answered yet).</summary>
    public bool? PickOf(int season, int id) => HostedFor(season) is { } h && h.Picks.TryGetValue(PickKey(season, id), out var v) ? v : null;

    /// <summary>The host answers a bid: accept (if a place is open) or turn it down. Null when done, else why not.</summary>
    public string? AnswerOwnBid(int id, bool accept, DateOnly today)
    {
        int season = InvitationalSeason(today);
        if (OwnEvent(season) is not { } e || HostedFor(season) is not { } h) return "You don't host an event this season.";
        if (today >= FieldsSetOn(season)) return $"The field was set {FieldsSetOn(season):MMM d}.";
        var row = OwnField(e, season, today, false).FirstOrDefault(r => r.ProgramId == id);
        if (row == null || row.Status is BidStatus.Host) return "No bid from that program.";
        if (accept && row.Status != BidStatus.Accepted && OwnField(e, season, today, false).Count(r => r.Status is BidStatus.Accepted or BidStatus.Host) >= e.Size)
            return "The field is full: turn someone down first.";
        h.Picks[PickKey(season, id)] = accept;
        return null;
    }

    /// <summary>Whether an invited program says yes (a stable hash; a much bigger name is less keen, and it answers 7 days after).</summary>
    /// <remarks>Review: the money counts: every $2K of fee over the buy-in adds a point, every $2K of buy-in over the fee takes one; a smaller name's eagerness is capped at 30 points.</remarks>
    private bool InviteYes(HostedEvent h, int season, int id) =>
        Stir(season, id, 3915) % 100 < Math.Clamp(60 + Math.Min(30, (InvPrestige(h.Host) - InvPrestige(id)) * 2) + (h.Standing - 45) + (h.Fee - h.BuyIn) / 2_000.0, 3, 95);

    /// <summary>
    /// The hosted event's field: the host, the invitations (yes or no 7 days after the event was made or the invite was added,
    /// read from the spec's creation), and the bids, each answered by the host (pending until then). On Aug 15 the host's AD
    /// fills places still open with the best unanswered bids, then the conference office's draw.
    /// </summary>
    private List<FieldRow> OwnField(InvitationalEvent e, int season, DateOnly asOf, bool withDraw)
    {
        var h = HostedFor(season)!;
        int me = ManagedProgramId!.Value;
        var open = BidsOpen(season);
        var rows = new List<FieldRow> { new(me, BidStatus.Host, "Your event: always in", open, open, true, 0) };
        foreach (var i in h.Invites.Where(i => Program(i) != null))
        {
            var invited = h.InvitedOn.TryGetValue(i, out var on) && on > open ? on : open;
            var reply = invited.AddDays(7);
            bool yes = InviteYes(h, season, i);
            bool due = reply <= asOf || asOf >= FieldsSetOn(season); // still unanswered on Aug 15: the answer comes with the field
            rows.Add(new(i, !due ? BidStatus.Pending : yes ? BidStatus.Accepted : BidStatus.TurnedDown,
                !due ? $"Invited · answer due {reply:MMM d}" : yes ? "Accepted your invitation" : "Declined your invitation", invited, reply, false, InvPrestige(i)));
        }
        foreach (var (id, sent, reply) in OwnBids(season).Where(b => b.Sent <= asOf))
        {
            var pick = PickOf(season, id);
            rows.Add(new(id, pick == true ? BidStatus.Accepted : pick == false ? BidStatus.TurnedDown : BidStatus.Pending,
                pick == true ? "You accepted the bid" : pick == false ? "You turned the bid down" : "Waiting for your answer", sent, reply, false, BidScore(e, id, BidOffer.Standard, season)));
        }
        // Accepted places past the field's size (an invitation answered yes after the host filled up) wait on the list.
        int taken = 0;
        for (int k = 0; k < rows.Count; k++)
        {
            if (rows[k].Status is not (BidStatus.Accepted or BidStatus.Host)) continue;
            if (++taken > e.Size) { rows[k] = rows[k] with { Status = BidStatus.Waitlist, Why = "Said yes after the field filled" }; taken--; }
        }
        if (asOf < FieldsSetOn(season) || !withDraw) return rows;
        foreach (var w in rows.Select((r, k) => (r, k)).Where(x => x.r.Status is BidStatus.Pending or BidStatus.Waitlist).OrderByDescending(x => x.r.Score).ToList())
        {
            if (taken < e.Size) { rows[w.k] = w.r with { Status = BidStatus.Accepted, Why = "Your AD filled an open place on Aug 15" }; taken++; }
            else rows[w.k] = w.r with { Status = BidStatus.TurnedDown, Why = "No place left on Aug 15" };
        }
        if (Season.Year == season && Season.InvitationalFields.TryGetValue(OwnKey, out var played))
        {
            // Review: once the season is drawn the page shows the field played (a program already in another event that week was left out).
            for (int k = 0; k < rows.Count; k++)
                if (rows[k].Status == BidStatus.Accepted && !played.Contains(rows[k].ProgramId))
                    rows[k] = rows[k] with { Status = BidStatus.TurnedDown, Why = "Already playing another event that week" };
            var placed = rows.Where(r => r.Status is BidStatus.Accepted or BidStatus.Host).Select(r => r.ProgramId).ToHashSet();
            var day = FieldsSetOn(season);
            foreach (var i in played.Where(i => !placed.Contains(i))) rows.Add(new(i, BidStatus.Drawn, "Placed by the conference office's draw", day, day, false, 0));
        }
        return rows;
    }

    /// <summary>
    /// The live projection: computer bids expected for the spec this season against the open places, and a season's money: the
    /// gate (the crowd at the ticket price, every game in the host's arena or the city's), TV (by the event's standing and field),
    /// the buy-ins, against the fees paid and the venue.
    /// </summary>
    public HostProjection Project(int id, HostedEvent spec, int season, int? payers = null)
    {
        var host = Program(id)!;
        double hostP = InvPrestige(id);
        int expected = 0;
        foreach (var t in Programs)
        {
            if (t.Id == id || spec.Invites.Contains(t.Id)) continue;
            double p = InvPrestige(t.Id);
            if (p < spec.MinPrestige) continue;
            if (spec.Region.Length > 0 && RegionOf(HomeState(t)) != spec.Region) continue;
            double a = OwnAppeal(spec, p, hostP);
            if (Stir(season, t.Id, 3913) % 1000 < a * 1000) expected++;
        }
        int size = spec.Size, open = Math.Max(0, size - 1 - spec.Invites.Count);
        int games = spec.Format switch { HostFormat.Bracket8 => 7, HostFormat.Bracket4 or HostFormat.Showcase => 2, _ => 6 };
        int nights = spec.Format switch { HostFormat.Showcase => 1, HostFormat.Bracket4 => 2, _ => 3 };
        int seats = spec.City.Length > 0 ? 12_000 : host.ArenaCapacity;
        // The crowd: the field's draw (the host's name and the event's standing) against the ticket price.
        double fill = Math.Clamp(0.30 + (hostP - 50) / 100.0 + (spec.Standing - 45) / 150.0 - (spec.Ticket - 30) / 90.0 + (spec.City.Length > 0 ? -0.08 : 0.08), 0.05, 1.0);
        int crowd = (int)Math.Round(seats * fill / 100.0) * 100;
        long gate = (long)crowd * spec.Ticket * nights;
        long tv = (long)Math.Round((5_000 + spec.Standing * 300 + hostP * 200) * games / 10_000.0) * 10_000;
        long visitors = size - 1;
        long venue = spec.City.Length > 0 ? 60_000 * nights : 15_000 * nights;
        // Only programs that came by a bid or an invitation pay the buy-in (one the draw placed didn't ask to come).
        long paying = payers ?? Math.Min(visitors, expected + spec.Invites.Count(i => InviteYes(spec, season, i)));
        return new HostProjection(expected, open, crowd, seats, gate, tv, spec.BuyIn * paying, spec.Fee * visitors, venue);
    }

    /// <summary>
    /// After the hosted event's last game: its standing moves with the field (the visitors' average prestige against 55) and the
    /// crowd (the share of seats sold against 70%), and the program's prestige by a fifth of that (a strong event builds the
    /// program; an empty one costs it). Returns the change and the money, once a season (null: not finished or already done).
    /// </summary>
    public (double Moved, HostProjection Money, double FieldPart, double CrowdPart)? SettleHosted(int season)
    {
        if (OwnEvent(season) is not { } e || HostedFor(season) is not { } h || ManagedProgramId is not { } me) return null;
        if (Hosted(me) is not { } live || live.Settled.Contains(season) || Season.Year != season) return null;
        var games = Season.Games.Where(g => g.Event == e.Name).ToList();
        if (games.Count == 0 || games.Any(g => !g.Played)) return null;
        if (e.IsBracket && h.Format != HostFormat.RoundRobin && !Season.EventWinners.ContainsKey(e.Name)) return null;
        live.Settled.Add(season);
        var field = Season.InvitationalFields.GetValueOrDefault(OwnKey) ?? new List<int>();
        double strength = field.Where(i => i != me).Select(i => Prestige.GetValueOrDefault(i, 50)).DefaultIfEmpty(50).Average();
        int payers = OwnField(e, season, FieldsSetOn(season), false).Count(r => r.Status == BidStatus.Accepted && field.Contains(r.ProgramId))
                     + OwnField(e, season, FieldsSetOn(season), true).Count(r => r.Why.StartsWith("Your AD filled") && field.Contains(r.ProgramId));
        var money = Project(me, h, season, payers);
        double sold = money.Seats == 0 ? 0 : money.Crowd / (double)money.Seats;
        double fieldPart = (strength - 55) / 6.0, crowdPart = (sold - 0.7) * 12;
        double moved = Math.Round(Math.Clamp(fieldPart + crowdPart, -5, 5), 1);
        live.Standing = Math.Clamp(live.Standing + moved, 20, 95);
        ProgramBuilding.Ensure(Program(me)!, Prestige.GetValueOrDefault(me, 50));   // H923: books never opened are set up before the money goes in, or it would be lost
        Prestige[me] = Math.Clamp(Prestige.GetValueOrDefault(me, 50) + moved / 5, 1, 100);
        Program(me)!.Money.Program.Fund += money.Net;
        return (moved, money, fieldPart, crowdPart);
    }

    /// <summary>
    /// H541 (run 404): why the hosted event's standing moved, naming only the causes that pushed it the way it went: the field
    /// (its prestige against 55) and the crowd (the share of seats sold against 70%). George Mason's +0.5 at 4,900 of 12,000
    /// read "a strong field and a good crowd"; it was the field alone, with the crowd pulling the other way.
    /// </summary>
    public static string StandingWhy(double moved, double fieldPart, double crowdPart)
    {
        if (moved == 0) return "The event's standing held.";
        bool up = moved > 0;
        bool field = up ? fieldPart > 0 : fieldPart < 0, crowd = up ? crowdPart > 0 : crowdPart < 0;
        string cause = up
            ? field && crowd ? "A strong field and a good crowd" : crowd ? "A good crowd" + (fieldPart < 0 ? ", despite a thin field" : "") : "A strong field" + (crowdPart < 0 ? ", despite empty seats" : "")
            : field && crowd ? "A thin field and empty seats" : crowd ? "Empty seats" + (fieldPart > 0 ? ", despite a strong field" : "") : "A thin field" + (crowdPart > 0 ? ", despite a good crowd" : "");
        return $"{cause}: the event's standing {(up ? "rose" : "fell")} {Math.Abs(moved):0.#}, and your program's prestige with it.";
    }

    /// <summary>
    /// I3: the field the hosted event plays, after the ten: its accepted places, then the AD's fill and the draw; a program already
    /// playing an event on one of its days (or another of its kind) is left out and the place made up by a stable hash.
    /// </summary>
    private List<int>? OwnPlayedField(InvitationalEvent own, int year, List<(InvitationalEvent Event, List<int> Field)> played, int? me)
    {
        var dates = EventDates(own, year).ToHashSet();
        var busy = played.Where(x => x.Event.Kind == own.Kind || EventDates(x.Event, year).Any(dates.Contains)).SelectMany(x => x.Field).ToHashSet();
        int host = own.HostId!.Value;
        var field = new List<int> { host };
        foreach (var r in OwnField(own, year, FieldsSetOn(year), false).Where(r => r.Status == BidStatus.Accepted).OrderByDescending(r => r.Score))
            if (r.ProgramId != host && !busy.Contains(r.ProgramId) && !field.Contains(r.ProgramId) && field.Count < own.Size) field.Add(r.ProgramId);
        foreach (var r in OwnField(own, year, FieldsSetOn(year), true).Where(r => r.Status == BidStatus.Accepted).OrderByDescending(r => r.Score))
            if (!busy.Contains(r.ProgramId) && !field.Contains(r.ProgramId) && field.Count < own.Size) field.Add(r.ProgramId);
        if (field.Count < own.Size)
            field.AddRange(Programs.Select(t => t.Id).Where(i => !busy.Contains(i) && !field.Contains(i))
                .OrderBy(i => EntryBlock(own, i) == null ? 0 : 1).ThenBy(i => Stir(year, i, 3916)).Take(own.Size - field.Count));
        return field.Count == own.Size ? field : null;
    }

    /// <summary>I3: books the hosted event: a bracket (4 or 8, seeded by rating), a round robin of four (two games a night over three
    /// nights, everyone meets everyone) or a one-night doubleheader. In the host's own arena the host is at home in every game it plays.</summary>
    private void AddOwnEvent(CollegeSeason s, InvitationalEvent e, List<int> byRating, List<DateOnly> dates)
    {
        int? home = HostedFor(s.Year) is { City.Length: 0 } ? e.HostId : null;
        int first = s.Games.Count;
        if (e.IsRoundRobin)
        {
            var r = byRating;
            var nights = new[] { new[] { (0, 3), (1, 2) }, new[] { (0, 2), (3, 1) }, new[] { (0, 1), (2, 3) } };
            for (int n = 0; n < 3; n++)
                for (int k = 0; k < 2; k++)
                    s.Games.Add(new CollegeGame { Date = dates[n], HomeId = r[nights[n][k].Item1], AwayId = r[nights[n][k].Item2], Stage = "Invitational", Event = e.Name, Round = n, Slot = k });
        }
        else if (e.IsBracket) AddKnockout(s, e.Name, "Invitational", Seeded(byRating), dates);
        else
            for (int k = 0; k < byRating.Count / 2; k++)
                s.Games.Add(new CollegeGame { Date = dates[0], HomeId = byRating[k], AwayId = byRating[byRating.Count - 1 - k], Stage = "Showcase", Event = e.Name, Round = 0, Slot = k });
        if (home is not { } h) return;
        s.EventHosts[e.Name] = h;
        for (int i = first; i < s.Games.Count; i++) AtHome(s.Games[i], h);
    }

    /// <summary>I3: puts the host at home in a game of its own event in its arena.</summary>
    private static void AtHome(CollegeGame g, int host)
    {
        if (g.AwayId == host) (g.HomeId, g.AwayId) = (g.AwayId, g.HomeId);
        g.AtHost = g.HomeId == host;
    }

    /// <summary>The champion of a round robin: the most wins, then the head-to-head between two, then the points margin.</summary>
    private static int RoundRobinChampion(List<CollegeGame> games)
    {
        var ids = games.SelectMany(g => new[] { g.HomeId, g.AwayId }).Distinct().ToList();
        int Wins(int i) => games.Count(g => g.WinnerId == i);
        int Margin(int i) => games.Where(g => g.HomeId == i || g.AwayId == i).Sum(g => (g.HomeId == i ? 1 : -1) * (g.HomePts!.Value - g.AwayPts!.Value));
        int best = ids.Max(Wins);
        var top = ids.Where(i => Wins(i) == best).ToList();
        if (top.Count == 2 && games.FirstOrDefault(g => g.HomeId == top[0] && g.AwayId == top[1] || g.HomeId == top[1] && g.AwayId == top[0]) is { WinnerId: { } h2h }) return h2h;
        return top.OrderByDescending(Margin).ThenBy(i => i).First();
    }
}
