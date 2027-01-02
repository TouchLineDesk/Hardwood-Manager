using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.World;

/// <summary>A competition outside the NABL, with its clubs (if it owns any), simulation depth, current season and history.</summary>
public sealed class WorldCompetition
{
    public required CompetitionProfile Profile { get; init; }
    /// <summary>Clubs this competition owns (domestic leagues and the guest pool). A continental competition owns none.</summary>
    public List<Team> Clubs { get; } = new();
    /// <summary>Run every game through the full match engine (decision #40); otherwise games get a quick result.</summary>
    public bool FullSim { get; set; }
    public CompetitionSeason Season { get; set; } = new();
    public List<ChampionRecord> History { get; } = new();

    public string Key => Profile.Key;
    public bool Plays => Profile.Kind != CompetitionKind.GuestPool;
    public override string ToString() => Profile.Name;
}

/// <summary>
/// Everything in the world beyond the NABL (decision #38–40): five competitions with their own clubs, players,
/// rules, money and calendar. The NABL itself is still run by <see cref="GameSession"/>; the world plays its games
/// on the same dates as the session advances, through the full engine or a quick result model.
/// </summary>
public sealed class GameWorld
{
    /// <summary>Overseas team ids start here (the NABL uses 1–30).</summary>
    public const int FirstTeamId = 1001;
    /// <summary>Roster size for every club outside the NABL.</summary>
    public const int RosterSize = 13;
    /// <summary>K13 (run 133): how far below a club's need an unsigned college graduate (with the potential to reach it) can be.</summary>
    public const int GraduateReach = 15;
    /// <summary>H29: the fewest players a club outside the NBA may carry (tiers 2-5 and abroad). One number everywhere: the
    /// sporting director fills your club to it, the assistant warns below it, minimum deals and the roster-fill reserve use it.</summary>
    public const int RosterMinimum = RosterSize - 2;
    /// <summary>The most players a club outside the NBA may carry.</summary>
    public const int RosterMaximum = RosterSize + 2;
    /// <summary>The fewest players your club abroad may start a season with (the sporting director fills to this): the league minimum (H29; was 10, one under it).</summary>
    public const int ManagedMinimum = RosterMinimum;

    private readonly Rng _rng;
    private readonly Dictionary<int, Team> _teams = new();

    public League Nabl { get; }
    /// <summary>College basketball (decisions #76, #82-85, #95-98); null in careers from before it existed.</summary>
    public College.CollegeWorld? College { get; set; }
    public List<WorldCompetition> Competitions { get; } = new();
    /// <summary>International plan I2 (run 209): the tournaments played (the World Cup). Saved as an optional world_meta row.</summary>
    public International.InternationalHistory International { get; set; } = new();
    /// <summary>Headlines (champions, Final Four) since the session last read them.</summary>
    public List<(string Title, string Body)> News { get; } = new();

    /// <summary>K16 (run 155): the titles in <see cref="News"/> that came from the college world, so a college coach's digest can keep only those. Not saved; cleared with <see cref="News"/>.</summary>
    public HashSet<string> CollegeTitles { get; } = new();

    public GameWorld(League nabl, ulong rngSeed)
    {
        Nabl = nabl;
        _rng = new Rng(rngSeed);
    }

    /// <summary>A seed to restore the world's random stream from (saved with the game).</summary>
    public ulong NextRngSeed() => _rng.NextULong();
    /// <summary>The seed a save writes; the stream restarts from it (see <see cref="Hardwood.Core.Season.GameSession.SaveRngSeed"/>).</summary>
    internal ulong SaveRngSeed() { var x = _rng.NextULong(); _savedSeed = x; return x; }
    private ulong? _savedSeed;
    /// <summary>Restart the stream from the seed the last save wrote, once that save has gone through.</summary>
    internal void RestartFromSave() { if (_savedSeed is { } x) _rng.Reseed(x); _savedSeed = null; }
    /// <summary>Back to the start of the world's stream (its seed as loaded or last saved).</summary>
    internal void RestartStream() => _rng.Reseed(_rng.Seed);

    public WorldCompetition this[string key] => Competitions.First(c => c.Key == key);
    public IEnumerable<WorldCompetition> Playing => Competitions.Where(c => c.Plays);
    public IEnumerable<Team> Clubs => Competitions.SelectMany(c => c.Clubs);
    public IEnumerable<Player> Players => Clubs.SelectMany(t => t.Roster);
    public Team? TeamById(int id) => _teams.GetValueOrDefault(id);
    /// <summary>A club in any fixture: the world's, or a top-league club playing a promotion playoff (run 102). Top-league
    /// clubs stay out of <see cref="TeamById"/>, which callers read as "a club abroad".</summary>
    public Team? FixtureTeam(int id) => _teams.GetValueOrDefault(id) ?? Nabl.Teams.FirstOrDefault(t => t.Id == id);
    /// <summary>The domestic league (or guest pool) a club belongs to.</summary>
    public WorldCompetition HomeOf(Team t) => Competitions.First(c => c.Clubs.Contains(t));

    /// <summary>The domestic league (not a continental competition or the guest pool) a club plays in, if any.</summary>
    public WorldCompetition? LeagueOf(Team t) => Competitions.FirstOrDefault(c => c.Profile.Kind == CompetitionKind.Domestic && c.Clubs.Contains(t));

    /// <summary>Every game a club has in any competition this season (league and continental), in date order.</summary>
    public IEnumerable<(WorldCompetition comp, Fixture fixture)> FixturesOf(int teamId) =>
        Playing.SelectMany(c => c.Season.Fixtures.Where(f => f.HomeId == teamId || f.AwayId == teamId).Select(f => (c, f)))
               .OrderBy(x => x.Item2.Date).ThenBy(x => x.Item2.Index);

    /// <summary>A club's unplayed game on a date (games are scheduled at the end of the previous day, playoffs included).</summary>
    public (WorldCompetition comp, Fixture fixture)? GameOn(int teamId, DateOnly date)
    {
        foreach (var x in FixturesOf(teamId)) if (!x.fixture.Played && x.fixture.Date == date) return x;
        return null;
    }

    /// <summary>
    /// Record a game played elsewhere (the human's game, through the full engine or live): score, stat lines and series.
    /// </summary>
    public void Record(WorldCompetition comp, Fixture f, GameResult r)
    {
        f.HomePts = r.Home.Points; f.AwayPts = r.Away.Points;
        // A promotion playoff's lines stay out of tier 2's stats (a top-league club's players aren't tier 2's).
        if (!UsaPyramid.IsPromotion(f.Stage)) AddLines(comp.Season.Stats, r);
        AfterResult(comp, f);
    }

    public void Index()
    {
        _teams.Clear();
        foreach (var t in Clubs) _teams[t.Id] = t;
        if (College != null) foreach (var t in College.Programs) _teams[t.Id] = t;
        MarkTightMoney();
    }

    /// <summary>L5 (run 485): money is tight in the US lower divisions. Not saved, so it's set from each club's league when the
    /// world indexes its clubs (after every move), and again once a save's money is read (<see cref="Persistence.CareerStore"/>).</summary>
    public void MarkTightMoney()
    {
        foreach (var c in Competitions) foreach (var t in c.Clubs) t.Money.Tight = UsaPyramid.TightMoney(c.Key);
    }

    // ------------------------------------------------------------------------------------------
    // Generation

    /// <summary>
    /// Build the world around an NABL league: clubs, players (ids continue after the NABL's), and the first season's
    /// fixtures. Uses its own random stream, so the NABL built from a seed is unchanged.
    /// </summary>
    /// <param name="expandTop">Grow the top league to 32 now (a new career). False when a world is built around a league that is
    /// already playing (a save from before the world, a test's session): its schedule stands, and it grows at the next summer.</param>
    /// <param name="legacyPyramid">Build the pyramid as careers before D39 A had it (six regional and sixteen local leagues
    /// below tier 3), to test how an older career converts to five tiers of 32 at its next summer.</param>
    public static GameWorld Generate(League nabl, ulong seed, IEnumerable<string> fullSim, DateOnly today, bool expandTop = true, bool legacyPyramid = false)
    {
        var world = new GameWorld(nabl, seed ^ 0x574F524C44UL);
        var rng = world._rng;
        var gen = new PlayerGenerator(new Rng(seed ^ 0x504C415945525321UL), nabl.NextPlayerId) { Names = NameBook.Of(nabl.AllActivePlayers, nabl.FreeAgents) };
        var full = new HashSet<string>(fullSim);
        int block = 0;
        var profiles = legacyPyramid
            ? Hardwood.Core.World.Competitions.Current.Where(p => p.Key is not (UsaPyramid.Tier4 or UsaPyramid.Tier5))
                .Concat(Hardwood.Core.World.Competitions.All.Where(p => p.Legacy && UsaPyramid.IsPyramid(p.Key)))
            : Hardwood.Core.World.Competitions.Current;
        foreach (var profile in profiles)
        {
            var comp = new WorldCompetition { Profile = profile, FullSim = full.Contains(profile.Key) };
            world.Competitions.Add(comp);
            if (profile.Clubs.Length == 0) continue;
            int id = FirstTeamId + 1000 * block++;
            foreach (var seedClub in profile.Clubs)
            {
                var team = NewClub(id++, seedClub, profile, rng);
                // Run 217 (K5): a real club's place in its league's hierarchy shifts its roster (the draw is the same).
                double quality = DayOneQuality(rng.NextGaussian(0, 7), seedClub, profile);
                for (int s = 0; s < RosterSize; s++) team.Roster.Add(NewPlayer(team, profile, seedClub, s, quality, today, gen, rng, foreignSlot: false));
                ApplyForeignMix(team, profile, seedClub, quality, today, gen, rng);
                comp.Clubs.Add(team);
            }
        }
        // College: every American player from 14 to 22 (decisions #82-85; D80 A).
        // R3: a real-world career (its top league is the NBA) plays with the real Division I programs.
        world.College = Hardwood.Core.College.CollegeWorld.Generate(gen, new Rng(seed ^ 0x434F4C4C45474555UL), today,
            real: Hardwood.Core.RealWorld.RealWorldData.IsReal(nabl),
            worldKey: Hardwood.Core.College.CollegeWorld.KeyOf(seed)); // H542 (run 408): bids and booked games follow the seed
        nabl.CollegeActive = true;
        nabl.NextPlayerId = gen.NextId;
        // Run 233: the leagues abroad reach their real sizes, from their own stream after the college, so nothing above moves.
        AddRealCounts(world, seed, gen, today, nabl);
        // The top league grows to 32 with the two strongest tier-2 clubs (Danny's D33 design, D36a A, #355).
        if (expandTop) UsaPyramid.ExpandTop(world, nabl, new StaffGenerator(new Rng(seed ^ 0x3332544F50UL)), today);
        world.Index();
        foreach (var c in world.Competitions.Where(c => c.Clubs.Count > 0 && c.Profile.Kind == CompetitionKind.Domestic))
            world.Levels[c.Key] = Math.Round(c.Clubs.SelectMany(t => t.Roster).Average(p => p.CurrentAbility), 1);
        world.StartSeason(nabl.Season);
        return world;
    }

    /// <summary>Run 233 (the domestic real club counts): each league's <see cref="CompetitionProfile.More"/> clubs, added after its
    /// slotted clubs with the next team ids of its block. Their own random stream and player generator (continuing the ids and
    /// the name book), so the slotted clubs, the college world and the NBA draw exactly what they drew before.</summary>
    private static void AddRealCounts(GameWorld world, ulong seed, PlayerGenerator gen, DateOnly today, League nabl)
    {
        var rng = new Rng(seed ^ 0x5245414C434E5453UL);
        var more = new PlayerGenerator(new Rng(seed ^ 0x4D4F5245504C5952UL), nabl.NextPlayerId) { Names = gen.Names };
        foreach (var comp in world.Competitions.Where(c => c.Profile.More.Length > 0 && c.Clubs.Count > 0))
        {
            int id = comp.Clubs.Max(t => t.Id) + 1;
            foreach (var seedClub in comp.Profile.More)
            {
                var team = NewClub(id++, seedClub, comp.Profile, rng);
                double quality = DayOneQuality(rng.NextGaussian(0, 7), seedClub, comp.Profile);
                for (int s = 0; s < RosterSize; s++) team.Roster.Add(NewPlayer(team, comp.Profile, seedClub, s, quality, today, more, rng, foreignSlot: false));
                ApplyForeignMix(team, comp.Profile, seedClub, quality, today, more, rng);
                comp.Clubs.Add(team);
            }
        }
        nabl.NextPlayerId = more.NextId;
    }

    private static readonly int[] SlotCa = { 138, 130, 124, 118, 113, 108, 103, 98, 93, 88, 83, 78, 72 };

    private static Team NewClub(int id, ClubSeed c, CompetitionProfile profile, Rng rng)
    {
        var (primary, secondary) = Colours(rng);
        int capacity = rng.Next(5000, 16000);
        return new Team
        {
            Id = id, City = c.City, Name = c.Name, Abbreviation = c.Abbr, Conference = Conference.East, Division = profile.Short,
            ArenaCapacity = c.Capacity > 0 ? c.Capacity : capacity, PrimaryColor = primary, SecondaryColor = secondary, LogoStyle = rng.Next(0, 5),
            // European and Asian basketball is slower than the NABL: ~72 possessions in 40 minutes.
            Tactic = new Tactic { Pace = Math.Round(rng.NextGaussian(86, 3), 1) },
        };
    }

    /// <summary>Local players of a club's country; imports get a heritage drawn from the worldwide mix (mostly American).</summary>
    private static Player NewPlayer(Team team, CompetitionProfile profile, ClubSeed club, int slot, double quality, DateOnly today,
                                    PlayerGenerator gen, Rng rng, bool foreignSlot, int? ageOverride = null, int? caOverride = null)
    {
        var pos = (Position)(slot % 5);
        int ca = caOverride ?? (int)Math.Round(SlotCa[Math.Min(slot, SlotCa.Length - 1)] + profile.StrengthOffset + quality + rng.NextGaussian(0, 5));
        // The best players outside the NABL are NABL starters, not NABL stars: compress the top end (a 165 became a 150
        // and, once free to move, walked into the NABL as a star; movement audit, Nov 9).
        if (ca > 140) ca = 140 + (int)Math.Round((ca - 140) * 0.4);
        // H123 (run 121): abroad, rate made-up pros against the real NBA. Each league has a ceiling (Spain's best are NBA
        // rotation players, the Philippines' are not), and the best of them sit just above it.
        int? ceiling = UsaPyramid.IsPyramid(profile.Key) ? null : Ceiling(profile, foreignSlot);
        if (ceiling is int cap && ca > cap) ca = Math.Min(cap + CeilingReach, cap + (int)Math.Round((ca - cap) * 0.35));
        // Run 338 (danny-nba-top-league-dec5, "the NBA should be the league with the best players overall … think of it like
        // the English Premier League"): a made-up pro outside the top league, abroad or in the USA pyramid, is rated below the
        // top league's line (ContractMarket.PrimeLine): good leagues have NBA rotation players, not NBA starters. On seed 2026
        // the world had 535 made-up pros of 30 or under at CA 125+ outside the NBA on day one (B.League 47 at CA 130+).
        ca = OutsideTop(ca);
        ca = Math.Clamp(ca, 45, 160);
        int age = ageOverride ?? (int)Math.Round(Math.Clamp(rng.NextGaussian(slot < 9 ? 27 : 23.5, 3.5), 18, 36));
        if (age < profile.MinAge) age = profile.MinAge; // pro at 22+ in the USA (decision #75; D80 A, run 128)
        string country = club.Country ?? profile.Country;
        Player p;
        if (foreignSlot)
        {
            Heritage h;
            do h = Heritages.Pick(rng); while (LocalHeritage(country) is { } local && h.Key == local.Key);
            p = gen.Generate(pos, ca, age, today, h, null);
        }
        else
        {
            var local = LocalHeritage(country) ?? Heritages.All[0];
            string nat = country == "Australia" && rng.Chance(0.12) ? "New Zealand" : country;
            p = gen.Generate(pos, ca, age, today, local, nat);
        }
        // Same for potential: players who'll become NABL stars arrive through the NABL draft, not as overseas free agents
        // (overseas players grew to 175-184 and then walked in as free agents; issue #9), they don't grow past the league's
        // reach (H123: a 19-year-old at 154 / 161 in the summer pool), and the world's best young talent reaches the top league
        // through college and the draft (run 338). H522 (run 411, D85 A): one soft rule on his own headroom instead of three
        // caps on the total. The caps put 233-264 of ~610 under-22s abroad at exactly 124 (an 18-year-old at 122 / 124 had
        // nowhere to grow, and every young buy read the same number).
        p.PotentialAbility = OutsidePotential(p.CurrentAbility, p.PotentialAbility - p.CurrentAbility, ceiling);
        p.TeamId = team.Id;
        p.Contract = NewContract(p, profile, rng.Next(1, 5), today, today.Year);
        return p;
    }

    /// <summary>Run 338: the best rating (and potential) a made-up pro outside the top league is given: just under
    /// <see cref="ContractMarket.PrimeLine"/>.</summary>
    public const int OutsideCap = ContractMarket.PrimeLine - 1;
    /// <summary>Run 338: above this a made-up pro outside the top league is compressed toward <see cref="OutsideCap"/>.</summary>
    public const int OutsideSoftTop = 116;

    /// <summary>Run 338: a made-up pro's rating outside the top league: unchanged up to <see cref="OutsideSoftTop"/>, then a
    /// third of the excess, never above <see cref="OutsideCap"/>.</summary>
    public static int OutsideTop(int ca) =>
        ca <= OutsideSoftTop ? ca : Math.Min(OutsideCap, OutsideSoftTop + (int)Math.Round((ca - OutsideSoftTop) / 3.0));

    /// <summary>H522 (run 411): the potential a made-up pro outside the top league approaches but never reaches: the top
    /// league's line (run 338: a player in his prime of top-league calibre plays in the top league).</summary>
    public const int OutsidePotentialTop = ContractMarket.PrimeLine;
    /// <summary>H522 (run 411): the headroom (raw points) over which a player closes about two thirds of his room to
    /// <see cref="OutsidePotentialTop"/>. At 30 the under-22s abroad keep most of their old mean headroom (31.5 → 28.7 on seed 9; the loss is near the line).</summary>
    public const double OutsidePotentialScale = 30;

    /// <summary>H522 (run 411): a made-up pro's potential outside the top league, from his ability and the headroom the
    /// generator drew for his age: he keeps 1 − e^(−headroom / <see cref="OutsidePotentialScale"/>) of the room between his
    /// ability and <see cref="OutsidePotentialTop"/>, never more than he drew and never more than his league's reach (H123). Smooth in both, so
    /// potentials spread instead of piling on one number. Never below his ability.</summary>
    public static int OutsidePotential(int ca, int headroom, int? leagueCeiling)
    {
        int top = OutsidePotentialTop;
        if (leagueCeiling is int c) top = Math.Min(top, c + PotentialReach + 4);
        if (headroom <= 0 || ca >= top) return ca;
        int pa = ca + (int)Math.Round((top - ca) * (1 - Math.Exp(-headroom / OutsidePotentialScale)));
        // Review (run 411): a compression only. Far below the line the room is wider than the scale, and the curve would
        // otherwise hand a bench player more headroom than the generator drew (CA 60, 28 → 39).
        return Math.Clamp(Math.Min(pa, ca + headroom), ca, top - 1);
    }

    /// <summary>How far above its league's ceiling a made-up pro abroad can be rated (H123).</summary>
    public const int CeilingReach = 6;
    /// <summary>How far above the ceiling his potential may reach before it is compressed (H123).</summary>
    public const int PotentialReach = 8;

    /// <summary>
    /// H123 (run 121): the rating a made-up pro abroad is compressed above: 138 plus half the league's strength offset
    /// (Spain 138, Greece 136, Lithuania 134, the Philippines 128), plus 4 for an import in a league whose imports are its stars.
    /// The real NBA's top-13 average is about 110 and its stars 160+, so the best of these are NBA rotation players.
    /// </summary>
    public static int Ceiling(CompetitionProfile profile, bool import) =>
        (int)Math.Round(138 + profile.StrengthOffset / 2.0) + (import && profile.ImportsAreStars ? 4 : 0);

    /// <summary>Swap some local players for imports, up to the league's limit (imports take the top slots in China and Australia).</summary>
    private static void ApplyForeignMix(Team team, CompetitionProfile profile, ClubSeed club, double quality, DateOnly today, PlayerGenerator gen, Rng rng)
    {
        int imports = profile.ImportsAreStars ? profile.ForeignLimit : Math.Max(0, profile.ForeignLimit - rng.Next(0, 2));
        var slots = profile.ImportsAreStars
            ? Enumerable.Range(0, imports).ToList()
            : Enumerable.Range(0, 10).OrderBy(_ => rng.NextDouble()).Take(imports).ToList();
        foreach (var s in slots)
        {
            var old = team.Roster[s];
            // Stars imported into weaker leagues are good players by that league's standard.
            int? ca = profile.ImportsAreStars ? old.CurrentAbility + 12 : null;
            team.Roster[s] = NewPlayer(team, profile, club, s, quality, today, gen, rng, foreignSlot: true, caOverride: ca);
        }
    }

    /// <summary>The heritage (names and looks) of a country's own players; null for the USA and unknown countries.</summary>
    private static Heritage? LocalHeritage(string country) =>
        country is "" or "USA" ? null
            // A country's own name list (weight 0) beats a shared regional one.
            : Heritages.All.Where(h => h.Nationalities.Contains(country)).OrderBy(h => h.Weight > 0).FirstOrDefault();

    /// <summary>An overseas contract. Every one carries a buyout clause (decision #53).</summary>
    public static Contract NewContract(Player p, CompetitionProfile profile, int years, DateOnly on, int startSeason)
    {
        long salary = Salary(p, profile, on);
        return new Contract { Years = years, Salary = salary, StartSeason = startSeason, Buyout = BuyoutFor(p, salary, years, on) };
    }

    /// <summary>
    /// Buyout clause: what it costs to take a player out of his contract early. Scales with salary and years left,
    /// and is steeper for young players clubs want to keep. Real EuroLeague-level buyouts run from a few hundred
    /// thousand to several million dollars.
    /// </summary>
    public static long BuyoutFor(Player p, long salary, int yearsLeft, DateOnly on)
    {
        int age = p.Age(on);
        double youth = age <= 21 ? 2.0 : age <= 24 ? 1.5 : 1.0;
        return Math.Max(250_000, (long)Math.Round(salary * Math.Max(1, yearsLeft) * 0.8 * youth / 10_000) * 10_000);
    }

    public static long Salary(Player p, CompetitionProfile profile, DateOnly on)
    {
        var nabl = ContractMarket.MarketSalary(p.CurrentAbility, p.Age(on), Finance.HardCapDefault);
        return Math.Max(60_000, (long)Math.Round(nabl * profile.SalaryScale / 10_000) * 10_000);
    }

    /// <summary>Non-local players at a club (the domestic foreign-player limit counts these).</summary>
    public static int Imports(Team t, CompetitionProfile home, string? clubCountry = null)
    {
        var locals = home.LocalNationalities.Length > 0 ? home.LocalNationalities : new[] { clubCountry ?? "" };
        return t.Roster.Count(p => !locals.Contains(p.Nationality));
    }

    private static (string, string) Colours(Rng rng)
    {
        double hue = rng.NextDouble() * 360, sat = 0.55 + rng.NextDouble() * 0.35, val = 0.45 + rng.NextDouble() * 0.35;
        string primary = Hsv(hue, sat, val);
        string secondary = rng.Next(0, 3) switch
        {
            0 => "#F4F4F4",
            1 => "#E8B530",
            _ => Hsv((hue + 150 + rng.NextDouble() * 60) % 360, 0.6, 0.85),
        };
        return (primary, secondary);
    }

    private static string Hsv(double h, double s, double v)
    {
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        var (r, g, b) = h switch { < 60 => (c, x, 0.0), < 120 => (x, c, 0.0), < 180 => (0.0, c, x), < 240 => (0.0, x, c), < 300 => (x, 0.0, c), _ => (c, 0.0, x) };
        return $"#{(int)((r + m) * 255):X2}{(int)((g + m) * 255):X2}{(int)((b + m) * 255):X2}";
    }

    // ------------------------------------------------------------------------------------------
    // Seasons

    /// <summary>Set up every competition's season starting in <paramref name="year"/>: participants and regular-season fixtures.</summary>
    public void StartSeason(int year)
    {
        var taken = new HashSet<int>();
        foreach (var comp in Playing)
        {
            var participants = comp.Profile.Kind == CompetitionKind.Continental ? ContinentalEntrants(comp, taken) : comp.Clubs.Select(t => t.Id).ToList();
            comp.Season = new CompetitionSeason { Year = year, Participants = participants };
            comp.Season.Groups = DrawGroups(participants, comp.Profile);
            comp.Season.Fixtures = comp.Season.Groups is { } groups ? GroupRoundRobin(groups, comp.Profile, year) : RoundRobin(participants, comp.Profile, year);
        }
        RestAroundEurope();
    }

    /// <summary>S2 (run 470): a USA tier's season not yet started is drawn again on its current divisions (a real world lays its
    /// tiers out after the first season was drawn). No random numbers are read.</summary>
    public void RedrawDivisionSchedules()
    {
        foreach (var comp in Playing.Where(c => c.Profile.DivisionSchedule && c.Season.Fixtures.Count > 0 && !c.Season.Fixtures.Any(f => f.Played)))
        {
            if (!UsaPyramid.HasDivisionLayout(comp.Key, comp.Clubs)) continue;
            comp.Season.Participants = comp.Clubs.Select(t => t.Id).ToList();
            comp.Season.Fixtures = RoundRobin(comp.Season.Participants, comp.Profile, comp.Season.Year);
        }
    }

    /// <summary>
    /// H455 (run 373): a domestic game drawn on the day of, before or after one of either club's continental games moves to the
    /// nearest day both clubs are rested for (nothing that day, the day before or the day after), inside the league's own
    /// regular season; a game with no such day within three weeks stays where it was drawn. No random draw.
    /// </summary>
    private void RestAroundEurope()
    {
        var cup = new HashSet<(int, DateOnly)>();
        var all = new HashSet<(int, DateOnly)>();
        foreach (var comp in Playing)
            foreach (var f in comp.Season.Fixtures)
                foreach (int id in new[] { f.HomeId, f.AwayId })
                {
                    all.Add((id, f.Date));
                    if (comp.Profile.Kind == CompetitionKind.Continental) cup.Add((id, f.Date));
                }
        if (cup.Count == 0) return;
        var cupClubs = cup.Select(x => x.Item1).ToHashSet();
        foreach (var comp in Playing.Where(c => c.Profile.Kind == CompetitionKind.Domestic))
        {
            var fixtures = comp.Season.Fixtures;
            if (fixtures.Count == 0 || !comp.Season.Participants.Any(cupClubs.Contains)) continue;
            DateOnly first = fixtures.Min(f => f.Date), last = fixtures.Max(f => f.Date);
            foreach (var f in fixtures.Where(f => Beside(cup, f.HomeId, f.Date) || Beside(cup, f.AwayId, f.Date)).OrderBy(f => f.Date).ThenBy(f => f.Index).ToList())
            {
                all.Remove((f.HomeId, f.Date)); all.Remove((f.AwayId, f.Date));
                for (int k = 1; k <= 42; k++)
                {
                    var d = f.Date.AddDays(k % 2 == 1 ? (k + 1) / 2 : -k / 2);
                    if (d < first || d > last || Beside(all, f.HomeId, d) || Beside(all, f.AwayId, d) || Beside(cup, f.HomeId, d) || Beside(cup, f.AwayId, d)) continue;
                    f.Date = d;
                    break;
                }
                all.Add((f.HomeId, f.Date)); all.Add((f.AwayId, f.Date));
            }
        }
    }

    /// <summary>A game that day, the day before or the day after.</summary>
    private static bool Beside(HashSet<(int, DateOnly)> games, int club, DateOnly d) =>
        games.Contains((club, d)) || games.Contains((club, d.AddDays(-1))) || games.Contains((club, d.AddDays(1)));

    /// <summary>
    /// Clubs entering a continental competition: the top of each domestic league's last table (or the strongest clubs),
    /// skipping clubs already in a bigger cup this season (<paramref name="taken"/>). Careers from before a source league
    /// existed use the profile's legacy entrants (the guest pool).
    /// </summary>
    private List<int> ContinentalEntrants(WorldCompetition comp, HashSet<int> taken)
    {
        var ids = new List<int>();
        bool current = comp.Profile.Entrants.All(e => Competitions.Any(c => c.Key == e.LeagueKey));
        var entrants = current ? comp.Profile.Entrants : comp.Profile.LegacyEntrants;
        if (current && comp.Profile.Members.Length > 0)
        {
            ids = LicensedEntrants(comp.Profile, taken);
            taken.UnionWith(ids);
            return ids;
        }
        foreach (var (key, n) in entrants)
        {
            if (Competitions.FirstOrDefault(c => c.Key == key) is not { } source) continue;
            if (source.Profile.Kind == CompetitionKind.GuestPool) { ids.AddRange(source.Clubs.Take(n).Select(t => t.Id)); continue; }
            var table = source.Season.Fixtures.Any(f => f.Played) ? source.Season.Table().Select(r => r.TeamId).ToList()
                : source.Clubs.OrderByDescending(Strength).Select(t => t.Id).ToList();
            ids.AddRange(table.Where(id => !taken.Contains(id)).Take(n));
        }
        taken.UnionWith(ids);
        return ids;
    }

    /// <summary>The order a domestic league's clubs are picked in for a cup: last season's table, or by strength before any game.</summary>
    private List<int> CupOrder(WorldCompetition source) =>
        source.Season.Fixtures.Any(f => f.Played) ? source.Season.Table().Select(r => r.TeamId).ToList()
            : source.Clubs.OrderByDescending(Strength).Select(t => t.Id).ToList();

    /// <summary>
    /// Run 222: a cup with licensed clubs (the EuroLeague): every member in its source leagues enters, wherever it finished;
    /// the rest of the field comes from those leagues' tables, one club from each league in the listed order, round after round.
    /// </summary>
    private List<int> LicensedEntrants(CompetitionProfile p, HashSet<int> taken)
    {
        var members = p.Members.ToHashSet();
        var sources = p.Entrants.Select(e => Competitions.FirstOrDefault(c => c.Key == e.LeagueKey))
            .OfType<WorldCompetition>().Where(c => c.Profile.Kind == CompetitionKind.Domestic).ToList();
        var orders = sources.Select(CupOrder).ToList();
        var ids = new List<int>();
        foreach (var order in orders)
            ids.AddRange(order.Where(id => !taken.Contains(id) && _teams.TryGetValue(id, out var t) && members.Contains(t.City + "|" + t.Name)));
        int size = p.Size > 0 ? p.Size : p.Entrants.Sum(e => e.Clubs);
        bool added = true;
        while (ids.Count < size && added)
        {
            added = false;
            foreach (var order in orders)
            {
                if (ids.Count >= size) break;
                int next = order.FirstOrDefault(id => !taken.Contains(id) && !ids.Contains(id), -1);
                if (next < 0) continue;
                ids.Add(next); added = true;
            }
        }
        return ids.Take(Math.Max(size, 0)).ToList();
    }

    /// <summary>Run 222: the round dates for <paramref name="rounds"/> rounds. With <see cref="CompetitionProfile.RegularEnd"/> they are
    /// spread evenly over the round days up to that date (so some weeks have two rounds and some one); otherwise one round
    /// on each round day in turn.</summary>
    internal static List<DateOnly> RoundDates(CompetitionProfile p, int year, int rounds)
    {
        var days = new List<DateOnly>();
        var day = new DateOnly(year, p.Start.Month, p.Start.Day);
        if (p.RegularEnd is { } end)
        {
            var last = new DateOnly(year + 1, end.Month, end.Day);
            var slots = new List<DateOnly>();
            for (var d = day; d <= last; d = d.AddDays(1)) if (p.RoundDays.Contains(d.DayOfWeek)) slots.Add(d);
            if (slots.Count >= rounds && rounds > 0)
            {
                for (int i = 0; i < rounds; i++)
                    days.Add(slots[rounds == 1 ? 0 : (int)Math.Round(i * (slots.Count - 1) / (double)(rounds - 1))]);
                return days;
            }
        }
        for (int i = 0; i < rounds; i++)
        {
            while (!p.RoundDays.Contains(day.DayOfWeek)) day = day.AddDays(1);
            days.Add(day);
            day = day.AddDays(1);
        }
        return days;
    }

    /// <summary>Run 227: the groups of a competition played in groups (the EuroCup's two of ten), snake-drawn by strength (1st to A,
    /// 2nd and 3rd to B, 4th and 5th to A, …), so each group gets one of the two strongest clubs. No random draw. Null when the
    /// competition has one table, or too few clubs for six in each group.</summary>
    internal List<List<int>>? DrawGroups(List<int> ids, CompetitionProfile p)
    {
        int g = p.Groups;
        if (g < 2 || ids.Count < 6 * g) return null;
        var order = ids.Select(id => (id, s: _teams.TryGetValue(id, out var t) ? Strength(t) : 0)).OrderByDescending(x => x.s).ThenBy(x => x.id).Select(x => x.id).ToList();
        var groups = Enumerable.Range(0, g).Select(_ => new List<int>()).ToList();
        for (int i = 0; i < order.Count; i++)
        {
            int lap = i / g, pos = i % g;
            groups[lap % 2 == 0 ? pos : g - 1 - pos].Add(order[i]);
        }
        return groups;
    }

    /// <summary>Run 227: every group's round robin on the same round dates (round r of group A beside round r of group B).</summary>
    private List<Fixture> GroupRoundRobin(List<List<int>> groups, CompetitionProfile p, int year)
    {
        var each = groups.Select(g => Rounds(g, p.RoundRobins)).ToList();
        int count = each.Max(r => r.Count);
        var dates = RoundDates(p, year, count);
        var fixtures = new List<Fixture>();
        int idx = 0;
        for (int r = 0; r < count; r++)
            foreach (var rounds in each.Where(x => r < x.Count))
                foreach (var (h, a) in rounds[r])
                    fixtures.Add(new Fixture { Index = idx++, Date = p.TwoDayRounds && _rng.Chance(0.5) ? dates[r].AddDays(1) : dates[r], HomeId = h, AwayId = a });
        return fixtures;
    }

    /// <summary>The circle method: <paramref name="robins"/> passes, home and away alternating.
    /// H236 (run 236): the venue follows each club's slot on the circle (home on even slots, the top row and the bottom row
    /// alike), so a club that moves one slot a round alternates home and away, with at most three in a row where the circle wraps
    /// or a pass turns over. The old rule flipped on <c>(round + pair + pass) % 2</c>, which a moving club's parity never
    /// changed: the Portland Kestrels played 26 straight home games, then went away. The club fixed at slot 0 alternates by round.
    /// Odd passes swap every venue, so each pairing is played once at each end over two passes.</summary>
    public static List<List<(int h, int a)>> Rounds(List<int> ids, int robins, int extra = 0)
    {
        var teams = ids.ToList();
        // The bye takes the fixed slot (H236), so every club moves round the circle and its venues keep alternating; the club
        // facing the bye sits that round out.
        if (teams.Count % 2 == 1) teams.Insert(0, -1);
        int n = teams.Count;
        var rounds = new List<List<(int h, int a)>>();
        for (int pass = 0; pass < robins + (extra > 0 ? 1 : 0); pass++)
        {
            var rot = teams.ToList();
            // H572: the extra pass stops after its first rounds.
            int count = pass < robins ? n - 1 : Math.Min(extra, n - 1);
            for (int r = 0; r < count; r++)
            {
                var round = new List<(int, int)>();
                for (int i = 0; i < n / 2; i++)
                {
                    int a = rot[i], b = rot[n - 1 - i];
                    if (a < 0 || b < 0) continue;
                    // i = 0 is the fixed club (slot 0) against the club on the last slot; otherwise rot[i] is on slot i and
                    // rot[n - 1 - i] on slot n - 1 - i, one of them even (n is even).
                    bool aHome = i == 0 ? r % 2 == 0 : i % 2 == 0;
                    if (pass % 2 == 1) aHome = !aHome;
                    round.Add(aHome ? (a, b) : (b, a));
                }
                rounds.Add(round);
                rot.Insert(1, rot[^1]); rot.RemoveAt(rot.Count - 1);
            }
        }
        return rounds;
    }

    private List<Fixture> RoundRobin(List<int> ids, CompetitionProfile p, int year)
    {
        var rounds = (p.DivisionSchedule && Competitions.FirstOrDefault(c => c.Profile == p) is { } comp
                ? UsaPyramid.DivisionRounds(comp.Key, comp.Clubs, year) : null)
            ?? Rounds(ids, p.RoundRobins, p.ExtraRounds);
        var fixtures = new List<Fixture>();
        var dates = RoundDates(p, year, rounds.Count);
        int idx = 0;
        for (int r = 0; r < rounds.Count; r++)
        {
            var day = dates[r];
            foreach (var (h, a) in rounds[r])
                fixtures.Add(new Fixture { Index = idx++, Date = p.TwoDayRounds && _rng.Chance(0.5) ? day.AddDays(1) : day, HomeId = h, AwayId = a });
        }
        return fixtures;
    }

    /// <summary>H517 (run 410): every club outside the NBA and college measures its system and scheme fits against its own
    /// league's rotations (<see cref="Team.FitLeague"/>, from the league's strength offset); the NBA's clubs against the
    /// NBA's. Not saved, so it is set again before every day's games and on every load, after clubs change leagues.</summary>
    public void SyncFitLevels()
    {
        foreach (var t in Nabl.Teams) t.FitLeague = null;
        foreach (var c in Competitions)
        {
            if (c.Profile.Kind == CompetitionKind.Continental) continue;
            double level = Model.FitLevel.LevelOf(c.Profile.StrengthOffset);
            foreach (var t in c.Clubs) t.FitLeague = level;
        }
    }

    /// <summary>The college world's waiting headlines join the world's, marked as college stories.</summary>
    internal void TakeCollegeNews()
    {
        if (College == null) return;
        News.AddRange(College.News); foreach (var (t, _) in College.News) CollegeTitles.Add(t); College.News.Clear();
    }

    /// <summary>Play every game dated on or before <paramref name="date"/> in every competition, scheduling playoffs as they come.</summary>
    public void PlayThrough(DateOnly date, GameSimulator sim)
    {
        SyncFitLevels();
        foreach (var comp in Playing) PlayCompetition(comp, date, sim);
        if (College != null)
        {
            College.PlayThrough(date, sim, _rng);
            TakeCollegeNews();
        }
    }

    /// <summary>K110 B (run 581): one month's growth for every club and program outside the top league (<see cref="Season.MonthlyGrowth"/>), at the
    /// quality <see cref="BeginSummer"/> trains them at. A league that hasn't played yet waits: the next month pays for both.</summary>
    public void GrowMonth(DateOnly day, ulong seed)
    {
        var cfg = new DevelopmentConfig();
        foreach (var comp in Competitions)
        {
            if (comp.Clubs.Count == 0 || comp.Season.Stats.Count == 0) continue;
            foreach (var team in comp.Clubs)
            foreach (var p in team.Roster)
                Hardwood.Core.Season.MonthlyGrowth.Pro(p, day, Mpg(p.Id), 10 + StaffEffects.FacilityTraining(team, p, day), null, StaffEffects.PracticeGrowth(team), seed, cfg);
        }
        College?.GrowMonth(day, seed);
    }

    private int? _grewIn;
    /// <summary>Headless (the audits): the world's season to its end, a month's growth falling on its day.</summary>
    public void FinishSeasonsGrowing(GameSimulator sim, int season, ulong seed)
    {
        if (_grewIn == season) return;   // the audit plays the world out before the top league's season
        _grewIn = season;
        foreach (var day in Hardwood.Core.Season.MonthlyGrowth.Days(new DateOnly(season, 10, 1), new DateOnly(season + 1, 6, 30)))
        {
            PlayThrough(day.AddDays(-1), sim);
            GrowMonth(day, seed);
        }
        FinishSeasons(sim);
    }

    /// <summary>Play out every competition's season to the end (used before the yearly rollover).</summary>
    public void FinishSeasons(GameSimulator sim) => PlayThrough(DateOnly.MaxValue, sim);

    private void PlayCompetition(WorldCompetition comp, DateOnly until, GameSimulator sim)
    {
        var s = comp.Season;
        // A promotion playoff can outlast tier 2's own final (run 102): its games are still played.
        while (!s.IsComplete || PromotionPending(s))
        {
            var next = s.Fixtures.Where(f => !f.Played).OrderBy(f => f.Date).FirstOrDefault();
            if (next == null || next.Date > until)
            {
                if (!Advance(comp)) return;      // nothing new to schedule
                continue;
            }
            var day = next.Date;
            foreach (var f in s.Fixtures.Where(f => !f.Played && f.Date == day).ToList()) Play(comp, f, sim);
        }
    }

    private void Play(WorldCompetition comp, Fixture f, GameSimulator sim)
    {
        var home = FixtureTeam(f.HomeId)!; var away = FixtureTeam(f.AwayId)!;
        var stats = UsaPyramid.IsPromotion(f.Stage) ? new Dictionary<int, StatLine>() : comp.Season.Stats;
        if (comp.FullSim)
        {
            var r = sim.Simulate(home, away, FinalFourHost.RulesFor(comp, f), _rng.NextULong(), false, f.Date);
            f.HomePts = r.Home.Points; f.AwayPts = r.Away.Points;
            AddLines(stats, r);
        }
        else
        {
            var (hp, ap) = QuickSim.Play(home, away, f.Date, _rng, stats, comp.Profile.Rules, comp.Profile.PointsPerTeam, neutral: FinalFourHost.IsRound(comp.Profile, f.Stage));   // H934
            f.HomePts = hp; f.AwayPts = ap;
        }
        AfterResult(comp, f);
    }

    private static void AddLines(Dictionary<int, StatLine> stats, GameResult r)
    {
        foreach (var box in new[] { r.Home, r.Away })
        foreach (var l in box.Lines.Where(l => l.Seconds > 0))
        {
            var st = stats.TryGetValue(l.Player.Id, out var x) ? x : stats[l.Player.Id] = new StatLine();
            st.TeamId = box.Team.Id; st.G++; if (l.Started) st.Gs++; st.Min += l.Minutes; st.Pts += l.Points; st.Reb += l.Rebounds; st.Ast += l.Assists;
            st.Stl += l.Steals; st.Blk += l.Blocks; st.Fgm += l.FGM; st.Fga += l.FGA; st.Tpm += l.ThreePM; st.Tpa += l.ThreePA;
        }
    }

    internal static bool PromotionPending(CompetitionSeason s) => s.Series.Any(x => UsaPyramid.IsPromotion(x.Round) && !x.Complete);

    private void AfterResult(WorldCompetition comp, Fixture f)
    {
        if (f.SeriesId is { } sid)
        {
            var series = comp.Season.Series.First(x => x.Id == sid);
            if (f.WinnerId == series.HighId) series.HighWins++; else series.LowWins++;
            if (UsaPyramid.IsPromotion(series.Round) && series.Complete && FixtureTeam(series.WinnerId!.Value) is { } w && FixtureTeam(series.LoserId!.Value) is { } l)
            {
                string top = Hardwood.Core.Names.Brand.Top;
                bool up = series.WinnerId == series.HighId;
                News.Add(up
                    ? ($"Promotion playoff: {w.FullName} beat {l.FullName}", $"{w.FullName} beat {l.FullName} {series.Score} and will play in the {top} next season; {l.FullName} drop into {Names.Words.TheLeague(comp.Profile.Name)} at the end of the summer.")
                    : ($"Promotion playoff: {w.FullName} stay up", $"{w.FullName} beat {l.FullName} {series.Score} and keep their place in the {top}; {l.FullName} stay in {Names.Words.TheLeague(comp.Profile.Name)}."));
            }
        }
    }

    /// <summary>
    /// Start the promotion playoffs (run 102, <see cref="UsaPyramid.PlaysPromotion"/>) once both regular seasons are over: in
    /// each division, the top league's last club against the paired tier-2 division's winner, best of three, the tier-2 club
    /// at home in Games 1 and 3. Game 1 is on the next playoff day after <paramref name="today"/>. Does nothing if they've
    /// started, don't apply, or tier 2 is still in its regular season. Returns the pairings (top-league club, challenger).
    /// </summary>
    public List<(Team Top, Team Challenger)> StartPromotionPlayoffs(Season.Standings topTable, DateOnly today)
    {
        var made = new List<(Team, Team)>();
        if (!UsaPyramid.PlaysPromotion(this, Nabl)) return made;
        var t2 = this[UsaPyramid.Tier2];
        var s = t2.Season;
        // Tier 2's regular season must be over (its own playoffs may be running, or even finished).
        if (s.Stage == CompetitionSeason.RegularSeason || s.Series.Any(x => UsaPyramid.IsPromotion(x.Round))) return made;
        // A bracket seeded the old way (a save from before run 102) already has its division winners in it: no playoffs.
        if (s.Series.Any(x => x.RoundIndex == 0 && !Postseason.IsThirdPlace(x.Round))) return made;
        var order = s.Table().Select((r, i) => (r.TeamId, i)).ToDictionary(x => x.TeamId, x => x.i);
        foreach (var (conf, div) in Nabl.Teams.Select(t => (t.Conference, t.Division)).Distinct().OrderBy(x => x.Conference)
                     .ThenBy(x => Array.IndexOf(UsaPyramid.DivisionNames(x.Conference, UsaPyramid.DivisionNames(x.Conference, true).Contains(x.Division)), x.Division)).ToList())
        {
            var last = topTable.Conference(conf).Where(r => r.Team.Division == div).Select(r => r.Team).LastOrDefault();
            var winner = t2.Clubs.Where(t => t.Conference == conf && t.Division == div).OrderBy(t => order.GetValueOrDefault(t.Id, int.MaxValue)).ThenBy(t => t.Id).FirstOrDefault();
            if (last == null || winner == null) continue;
            s.Series.Add(new SeriesState { Id = s.Series.Count + 1, RoundIndex = 0, Round = UsaPyramid.PromotionRound, BestOf = UsaPyramid.PromotionBestOf, HighId = winner.Id, LowId = last.Id });
            made.Add((last, winner));
        }
        ScheduleNextGames(t2, notBefore: today.AddDays(1));
        return made;
    }

    /// <summary>Move the competition forward when nothing is left to play: seed the playoffs, add the next game of each series, or crown a champion.</summary>
    private bool Advance(WorldCompetition comp)
    {
        var s = comp.Season;
        var p = comp.Profile;
        if (s.Fixtures.Any(f => !f.Played))
        {
            // H455 (run 373): a cup club's series can run a day or two behind the others, so each series gets its next game as
            // soon as its last one is played. Waiting for the round dated it in the past, and your game was played off screen.
            if (p.DivisionPlayoffs || s.IsComplete || !s.Series.Any(x => x.Round == s.Stage && !x.Complete && !s.Fixtures.Any(f => f.SeriesId == x.Id && !f.Played))) return false;
            ScheduleNextGames(comp);
            return true;
        }
        if (s.IsComplete)
        {
            if (!PromotionPending(s)) return false;
            ScheduleNextGames(comp);
            return true;
        }
        // A league with fewer than two clubs has nothing to play and no champion (review #11: a drained local league crashed here).
        if (s.Stage == CompetitionSeason.RegularSeason && s.Participants.Count < 2) { s.Stage = CompetitionSeason.Complete; return true; }

        if (p.DivisionPlayoffs) return AdvanceDivisions(comp);
        void FirstRound(List<int> seeds)
        {
            var order = BracketOrder(seeds.Count);
            for (int i = 0; i < order.Count; i += 2)
                s.Series.Add(new SeriesState { Id = s.Series.Count + 1, RoundIndex = 0, Round = p.Playoffs[0].Name, BestOf = p.Playoffs[0].BestOf, HighId = seeds[order[i]], LowId = seeds[order[i + 1]] });
            s.Stage = p.Playoffs[0].Name;
            ScheduleNextGames(comp);
        }
        if (s.Stage == CompetitionSeason.RegularSeason)
        {
            if (p.Playoffs.Length == 0) { Crown(comp, s.Table()[0].TeamId, s.Table()[1].TeamId); return true; }
            var rows = s.Table();
            int direct = p.Playoffs[0].Teams - 2;
            if (p.PlayIn && direct >= 1 && rows.Count >= p.Playoffs[0].Teams + 2)
            {
                // Run 222: the play-in (7v8 and 9v10, single games at the higher seed).
                s.Series.Add(new SeriesState { Id = s.Series.Count + 1, RoundIndex = -1, Round = PlayInHigh, BestOf = 1, HighId = rows[direct].TeamId, LowId = rows[direct + 1].TeamId });
                s.Series.Add(new SeriesState { Id = s.Series.Count + 1, RoundIndex = -1, Round = PlayInLow, BestOf = 1, HighId = rows[direct + 2].TeamId, LowId = rows[direct + 3].TeamId });
                s.Stage = PlayInStage;
                ScheduleNextGames(comp);
                return true;
            }
            if (GroupedKnockouts(s, p) && s.GroupTables() is [var ga, var gb])
            {
                // Run 227: 3rd-6th play the eighth-finals across the groups, at the better-placed club; each feeds the quarter-final
                // of the same slot (A1, B2, B1, A2), so the two group winners are in different halves.
                int Id(List<TableRow> g, int place) => g[place - 1].TeamId;
                foreach (var (hi, lo) in new[] { (Id(gb, 4), Id(ga, 5)), (Id(ga, 3), Id(gb, 6)), (Id(ga, 4), Id(gb, 5)), (Id(gb, 3), Id(ga, 6)) })
                    s.Series.Add(new SeriesState { Id = s.Series.Count + 1, RoundIndex = 0, Round = p.Playoffs[0].Name, BestOf = p.Playoffs[0].BestOf, HighId = hi, LowId = lo });
                s.Stage = p.Playoffs[0].Name;
                News.Add(($"{p.Name}: the groups are done",
                    $"{T2(ga[0].TeamId)} and {T2(gb[0].TeamId)} won the groups and go straight to the quarter-finals with {T2(ga[1].TeamId)} and {T2(gb[1].TeamId)}; 3rd to 6th play the eighth-finals."));
                ScheduleNextGames(comp);
                return true;
            }
            FirstRound(rows.Take(p.Playoffs[0].Teams).Select(r => r.TeamId).ToList());
            return true;
        }
        if (s.Stage is PlayInStage or PlayInFinal)
        {
            var playIn = s.Series.Where(x => x.Round is PlayInHigh or PlayInLow or PlayInFinal).ToList();
            if (playIn.Any(x => !x.Complete)) { ScheduleNextGames(comp); return true; }
            var high = playIn.First(x => x.Round == PlayInHigh);
            var low = playIn.First(x => x.Round == PlayInLow);
            if (s.Stage == PlayInStage)
            {
                // The 7v8 loser hosts the 9v10 winner for the 8th seed.
                s.Series.Add(new SeriesState { Id = s.Series.Count + 1, RoundIndex = -1, Round = PlayInFinal, BestOf = 1, HighId = high.LoserId!.Value, LowId = low.WinnerId!.Value });
                s.Stage = PlayInFinal;
                ScheduleNextGames(comp);
                return true;
            }
            var last = playIn.First(x => x.Round == PlayInFinal);
            var seeds = s.Table().Take(p.Playoffs[0].Teams - 2).Select(r => r.TeamId).ToList();
            seeds.Add(high.WinnerId!.Value); seeds.Add(last.WinnerId!.Value);
            News.Add(($"{p.Name} play-in: {_teams[high.WinnerId!.Value].FullName} and {_teams[last.WinnerId!.Value].FullName} go through",
                $"{_teams[high.WinnerId!.Value].FullName} beat {_teams[high.LoserId!.Value].FullName} for 7th place; {_teams[last.WinnerId!.Value].FullName} beat {_teams[last.LoserId!.Value].FullName} for 8th. The quarter-finals start next."));
            FirstRound(seeds);
            return true;
        }

        var active = s.Series.Where(x => x.Round == s.Stage).ToList();
        if (active.Any(x => !x.Complete)) { ScheduleNextGames(comp); return true; }

        // Review (run 222): the round comes from the stage's name, not the stored index: a save from before the EuroCup's
        // eighth-finals holds its quarter-finals at index 0, which is the eighth-finals' place now (it repeated the round).
        int named = Array.FindIndex(p.Playoffs, r => r.Name == s.Stage);
        int ri = named >= 0 ? named : active[0].RoundIndex;
        if (ri == p.Playoffs.Length - 1)
        {
            var final = active[0];
            Crown(comp, final.WinnerId!.Value, final.LoserId!.Value);
            return true;
        }
        var nextRound = p.Playoffs[ri + 1];
        if (ri == 0 && GroupedKnockouts(s, p) && active.Count == 4 && s.GroupTables() is [var a1, var b1])
        {
            // Run 227: the group winners and runners-up host the eighth-finals' winners (slot by slot: A1, B2, B1, A2).
            var direct = new[] { a1[0].TeamId, b1[1].TeamId, b1[0].TeamId, a1[1].TeamId };
            for (int i = 0; i < 4; i++)
                s.Series.Add(new SeriesState { Id = s.Series.Count + 1, RoundIndex = 1, Round = nextRound.Name, BestOf = nextRound.BestOf, HighId = direct[i], LowId = active[i].WinnerId!.Value });
            s.Stage = nextRound.Name;
            ScheduleNextGames(comp);
            return true;
        }
        // Bracket: winners of adjacent series meet; the better regular-season seed is "high".
        var table = s.Table().Select(r => r.TeamId).ToList();
        for (int i = 0; i < active.Count; i += 2)
        {
            int a = active[i].WinnerId!.Value, b = active[i + 1].WinnerId!.Value;
            bool aHigh = table.IndexOf(a) < table.IndexOf(b);
            s.Series.Add(new SeriesState { Id = s.Series.Count + 1, RoundIndex = ri + 1, Round = nextRound.Name, BestOf = nextRound.BestOf, HighId = aHigh ? a : b, LowId = aHigh ? b : a });
        }
        s.Stage = nextRound.Name;
        if (p.FinalFour && ri + 1 == p.Playoffs.Length - 2)
            News.Add(($"{p.Name} Final Four set", string.Join(", ", s.Series.Where(x => x.RoundIndex == ri + 1).SelectMany(x => new[] { x.HighId, x.LowId }).Select(id => _teams[id].FullName)) + $" will meet for the title in {FinalFourHost.Of(s.Year).City}."));
        ScheduleNextGames(comp);
        return true;
    }

    /// <summary>Run 227: a season played in two groups whose knockouts start with the eighth-finals (the EuroCup): 3rd-6th play
    /// them and the top two wait in the quarter-finals. A season saved before groups (no <see cref="CompetitionSeason.Groups"/>)
    /// keeps the 16-club bracket.</summary>
    private static bool GroupedKnockouts(CompetitionSeason s, CompetitionProfile p) =>
        s.Groups is { Count: 2 } g && g.All(x => x.Count >= 6) && p.Playoffs.Length >= 2 && p.Playoffs[0].Name == "Eighth-finals" && p.Playoffs[1].Teams == 8;

    private string T2(int id) => _teams.TryGetValue(id, out var t) ? t.FullName : "?";

    /// <summary>
    /// H333 (run 294): is a club still alive in this competition's season: not crowned, not eliminated? A club between rounds
    /// (its series won, the round's other series still playing), a direct seed waiting out the play-in, a group's top two
    /// waiting out the eighth-finals, and a participant whose regular season is done while others play on are all still in.
    /// Promotion series are left to <c>AwaitingPromotionPlayoff</c> and the open-series check.
    /// </summary>
    public static bool StillIn(CompetitionSeason s, CompetitionProfile? p, int teamId)
    {
        if (s.IsComplete || !s.Participants.Contains(teamId)) return false;
        if (s.Stage == CompetitionSeason.RegularSeason) return true;
        var last = s.Series.Where(x => !UsaPyramid.IsPromotion(x.Round) && (x.HighId == teamId || x.LowId == teamId))
                           .OrderBy(x => x.Id).LastOrDefault();
        if (last != null)
        {
            if (!last.Complete) return true;
            if (last.Round == ThirdFinal) return false;          // that bracket's last game
            return last.WinnerId == teamId || last.Round == PlayInHigh;   // the 7v8 loser plays for the 8th seed
        }
        if (p is null || p.Playoffs.Length == 0) return false;
        // Not in any series yet: a seed that skips the opening round.
        if (s.Stage is PlayInStage or PlayInFinal)
            return s.Table().Take(p.Playoffs[0].Teams - 2).Any(r => r.TeamId == teamId);
        if (s.Stage == p.Playoffs[0].Name && GroupedKnockouts(s, p) && s.GroupTables() is [var a, var b])
            return a.Take(2).Concat(b.Take(2)).Any(r => r.TeamId == teamId);
        return false;
    }

    /// <summary>H333: <see cref="StillIn(CompetitionSeason, CompetitionProfile?, int)"/> in any competition being played.</summary>
    public bool StillInAny(int teamId) => Playing.Any(c => StillIn(c.Season, c.Profile, teamId));

    /// <summary>Run 222: the play-in's rounds (the names hold "Play-In", which the bracket view leaves out, as it does the NBA's).</summary>
    public const string PlayInStage = "Play-In", PlayInHigh = "Play-In 7/8", PlayInLow = "Play-In 9/10", PlayInFinal = "Play-In Final";

    public const string ThirdQuarters = Postseason.ThirdQuarters, ThirdSemis = Postseason.ThirdSemis, ThirdFinal = Postseason.ThirdFinal;

    /// <summary>
    /// The division format (D36, #364): at the end of the regular season each conference's eight seeds play 1v8, 4v5, 3v6, 2v7,
    /// winners of adjacent series meet, the conference champions play the final; the third-placed teams play their own bracket
    /// (best of three) in step with the first three rounds. The tournament's winner takes a trophy and prize money.
    /// </summary>
    private bool AdvanceDivisions(WorldCompetition comp)
    {
        var s = comp.Season;
        var p = comp.Profile;
        if (s.Stage == CompetitionSeason.RegularSeason)
        {
            var table = s.Table();
            var clubs = s.Participants.Select(id => _teams[id]).ToList();
            // Run 102: tier 2's division winners play the promotion playoffs instead (Danny: the runners-up play for the title).
            bool winnersOut = p.Key == UsaPyramid.Tier2 && UsaPyramid.PlaysPromotion(this, Nabl);
            if (UsaPyramid.DivisionField(p.Key, clubs, table, winnersOut) is not { } field)
            {
                Crown(comp, table[0].TeamId, table[1].TeamId);   // not (yet) four divisions of four: the table decides
                return true;
            }
            // Four seeds a conference start a round later (1v4, 2v3), eight start at the first round.
            int startRi = winnersOut ? 1 : 0;
            var first = p.Playoffs[startRi];
            var pairs = winnersOut ? new[] { (0, 3), (1, 2) } : new[] { (0, 7), (3, 4), (2, 5), (1, 6) };
            foreach (var seeds in new[] { field.East, field.West })
                foreach (var (a, b) in pairs)
                    s.Series.Add(new SeriesState { Id = s.Series.Count + 1, RoundIndex = startRi, Round = first.Name, BestOf = first.BestOf, HighId = seeds[a], LowId = seeds[b] });
            foreach (var (a, b) in new[] { (0, 7), (3, 4), (2, 5), (1, 6) })
                s.Series.Add(new SeriesState { Id = s.Series.Count + 1, RoundIndex = 0, Round = ThirdQuarters, BestOf = 3, HighId = field.Thirds[a], LowId = field.Thirds[b] });
            s.Stage = first.Name;
            ScheduleNextGames(comp);
            return true;
        }
        // The promotion playoffs run alongside and don't hold up the title bracket (run 102).
        if (s.Series.Any(x => !x.Complete && !UsaPyramid.IsPromotion(x.Round))) { ScheduleNextGames(comp); return true; }

        var tableIds = s.Table().Select(r => r.TeamId).ToList();
        int Seed(int id) { int i = tableIds.IndexOf(id); return i < 0 ? int.MaxValue : i; }
        SeriesState Pair(SeriesState x, SeriesState y, int ri, string round, int bestOf)
        {
            int a = x.WinnerId!.Value, b = y.WinnerId!.Value;
            bool aHigh = Seed(a) <= Seed(b);
            return new SeriesState { Id = s.Series.Count + 1, RoundIndex = ri, Round = round, BestOf = bestOf, HighId = aHigh ? a : b, LowId = aHigh ? b : a };
        }

        var main = s.Series.Where(x => x.Round == s.Stage).ToList();
        int ri = main[0].RoundIndex;
        if (ri == p.Playoffs.Length - 1)
        {
            // A bracket of runners-up (run 102) plays its third-place final alongside the title final: crown it first, so
            // the trophy, the prize and the history row's third-place club all land (review, run 102).
            if (s.Series.FirstOrDefault(x => x.Round == ThirdFinal) is { Complete: true } tf3 && s.ThirdPlaceId == null)
                CrownThirdPlace(comp, tf3.WinnerId!.Value, tf3.LoserId!.Value);
            Crown(comp, main[0].WinnerId!.Value, main[0].LoserId!.Value);
            return true;
        }
        var next = p.Playoffs[ri + 1];
        for (int i = 0; i + 1 < main.Count; i += 2) s.Series.Add(Pair(main[i], main[i + 1], ri + 1, next.Name, next.BestOf));

        // The third-place bracket: quarter-finals, semi-finals, final, alongside the first three rounds the title bracket plays
        // (counted from its first: a bracket of runners-up starts at the conference semi-finals, run 102).
        int firstRi = s.Series.Where(x => !Postseason.IsThirdPlace(x.Round) && !UsaPyramid.IsPromotion(x.Round)).Min(x => x.RoundIndex);
        int step = ri - firstRi;
        string? thirdFrom = step == 0 ? ThirdQuarters : step == 1 ? ThirdSemis : null;
        if (thirdFrom != null)
        {
            var done = s.Series.Where(x => x.Round == thirdFrom).ToList();
            string to = step == 0 ? ThirdSemis : ThirdFinal;
            for (int i = 0; i + 1 < done.Count; i += 2) s.Series.Add(Pair(done[i], done[i + 1], ri + 1, to, 3));
        }
        else if (s.Series.FirstOrDefault(x => x.Round == ThirdFinal) is { Complete: true } tf && s.ThirdPlaceId == null)
            CrownThirdPlace(comp, tf.WinnerId!.Value, tf.LoserId!.Value);

        s.Stage = next.Name;
        ScheduleNextGames(comp);
        return true;
    }

    /// <summary>What a league's third-place winners are paid, and the title of the story that says they won.</summary>
    internal static long ThirdPlacePrizeOf(WorldCompetition comp) => (long)(Budgets.LeagueRevenue(comp.Profile.SalaryScale) * Postseason.ThirdPlacePrize);
    internal static string ThirdPlaceTitle(Team winner, WorldCompetition comp) => $"{winner.FullName} win the {comp.Profile.Name}'s {Postseason.ThirdPlaceName}";

    /// <summary>The third-place tournament's trophy and prize money (D36c A): a share of the league's revenue, half to the runner-up.</summary>
    private void CrownThirdPlace(WorldCompetition comp, int winner, int runnerUp)
    {
        var s = comp.Season;
        s.ThirdPlaceId = winner; s.ThirdPlaceRunnerUpId = runnerUp;
        long prize = ThirdPlacePrizeOf(comp);
        _teams[winner].Money.Balance += prize;
        _teams[runnerUp].Money.Balance += prize / 2;
        News.Add((ThirdPlaceTitle(_teams[winner], comp),
            $"{_teams[winner].FullName} beat {_teams[runnerUp].FullName} in the {comp.Profile.Name}'s third-place final and take the trophy and {Franchise.Money(prize)} in prize money."));
    }

    /// <summary>Add the next game for every series in the current round that needs one.</summary>
    private void ScheduleNextGames(WorldCompetition comp, DateOnly? notBefore = null)
    {
        var s = comp.Season;
        var p = comp.Profile;
        var lastPlayed = s.Fixtures.Where(f => f.Played).Select(f => f.Date).DefaultIfEmpty(new DateOnly(s.Year, p.Start.Month, p.Start.Day)).Max();
        if (notBefore is { } nb && lastPlayed < nb.AddDays(-1)) lastPlayed = nb.AddDays(-1);
        HashSet<(int, DateOnly)>? busy = null;
        foreach (var series in s.Series.Where(x => (x.Round == s.Stage || (s.Stage == PlayInStage && x.Round is PlayInHigh or PlayInLow)
                     || (p.DivisionPlayoffs && Postseason.IsThirdPlace(x.Round)) || UsaPyramid.IsPromotion(x.Round)) && !x.Complete).ToList())
        {
            if (s.Fixtures.Any(f => f.SeriesId == series.Id && !f.Played)) continue;
            int gameNo = series.HighWins + series.LowWins + 1;
            var prev = s.Fixtures.Where(f => f.SeriesId == series.Id).Select(f => f.Date).DefaultIfEmpty(lastPlayed).Max();
            DateOnly date;
            // Run 222: the play-in is single games too, but in the regular playoff weeks.
            if (p.FinalFour && series.BestOf == 1 && series.RoundIndex >= p.Playoffs.Length - 2)
            {
                // Final Four weekend in late May: semi-finals on Friday, the final on Sunday.
                var friday = new DateOnly(s.Year + 1, 5, 20);
                while (friday.DayOfWeek != DayOfWeek.Friday) friday = friday.AddDays(1);
                date = series.RoundIndex == p.Playoffs.Length - 1 ? friday.AddDays(2) : friday;
                if (date <= prev) date = prev.AddDays(2);
                if (series.RoundIndex == p.Playoffs.Length - 2) ClearFinalFour(series, date);
            }
            else
            {
                // Run 222: never on a day either club already plays in another competition (a domestic playoff game against
                // a EuroCup round, or a cup knockout against a domestic playoff game already set).
                busy ??= BusyElsewhere(comp);
                // H455 (run 373): a club still playing elsewhere gets the first day, whatever the weekday, with no game of either
                // club's the day before or after. With none inside nine days (or in time for the Final Four) only the same day is
                // ruled out, as before; a series with a Final Four to reach takes any weekday then too.
                bool near = NearGames(series, prev, busy);
                // S1/S4 (run 470, Danny's limit): a day off before every playoff game, Game 1 too (the round before, or the
                // regular season's last night, may have been the day before).
                date = prev.AddDays(2);
                if (near && RestedDay(series, prev, busy, p.FinalFour ? FinalFourPace(s, series, gameNo) : null) is { } rested) date = rested;
                else
                {
                    var first = date;
                    while (!(near && p.FinalFour) && !p.PlayoffDays.Contains(date.DayOfWeek) || busy.Contains((series.HighId, date)) || busy.Contains((series.LowId, date)))
                        date = date.AddDays(1);
                    // S4: and a day off from either club's games elsewhere (a domestic playoff beside a EuroLeague game), when
                    // such a day comes within three weeks; otherwise only the same day is ruled out, as before.
                    var around = new HashSet<(int, DateOnly)>(busy);
                    foreach (var f in s.Fixtures.Where(f => f.SeriesId != series.Id))
                    { around.Add((f.HomeId, f.Date)); around.Add((f.AwayId, f.Date)); }
                    if (Beside(around, series.HighId, date) || Beside(around, series.LowId, date))
                        for (var d = date.AddDays(1); d <= first.AddDays(21); d = d.AddDays(1))
                            if ((near && p.FinalFour || p.PlayoffDays.Contains(d.DayOfWeek)) && !Beside(around, series.HighId, d) && !Beside(around, series.LowId, d)
                                && !(p.FinalFour ? d > FinalFourPace(s, series, gameNo) : false)) { date = d; break; }
                    // A continental series on the Final Four's pace can't wait: the clubs' domestic games beside it move instead.
                    if (Beside(busy, series.HighId, date) || Beside(busy, series.LowId, date)) { ClearBeside(comp, new[] { series.HighId, series.LowId }, date); busy = null; }
                }
            }
            bool highHome = series.BestOf switch { 3 => gameNo != 2, 5 => gameNo is 1 or 2 or 5, 7 => gameNo is 1 or 2 or 5 or 7, _ => true };
            s.Fixtures.Add(new Fixture
            {
                Index = s.Fixtures.Count, Date = date, Stage = series.Round, SeriesId = series.Id,
                HomeId = highHome ? series.HighId : series.LowId, AwayId = highHome ? series.LowId : series.HighId,
            });
        }
    }

    /// <summary>H455: the latest day a game before the Final Four may wait for: the play-in by April 24, then four days a game.</summary>
    private static DateOnly FinalFourPace(CompetitionSeason s, SeriesState series, int gameNo) =>
        series.Round == PlayInFinal ? new DateOnly(s.Year + 1, 4, 24) : series.RoundIndex < 0 ? new DateOnly(s.Year + 1, 4, 22)
        : new DateOnly(s.Year + 1, 5, 16).AddDays(-4 * (series.BestOf - gameNo));

    private static bool IsFinalFourSemi(WorldCompetition c, Fixture f) =>
        c.Profile.FinalFour && c.Profile.Playoffs.Length >= 2 && f.Stage == c.Profile.Playoffs[^2].Name;

    /// <summary>H455: the Final Four has fixed days, so its clubs' domestic games already set from the day before the semi-final to
    /// the day after the final move to the first rested day after it.</summary>
    private void ClearFinalFour(SeriesState series, DateOnly semi)
    {
        var clubs = new[] { series.HighId, series.LowId };
        var domestic = Playing.Where(c => c.Profile.Kind == CompetitionKind.Domestic && c.Season.Participants.Any(clubs.Contains)).ToList();
        foreach (var c in domestic)
            foreach (var f in c.Season.Fixtures.Where(f => !f.Played && f.Date >= semi.AddDays(-1) && f.Date <= semi.AddDays(3)
                         && (clubs.Contains(f.HomeId) || clubs.Contains(f.AwayId))).ToList())
            {
                var others = c.Season.Fixtures.Where(x => x != f).SelectMany(x => new[] { (x.HomeId, x.Date), (x.AwayId, x.Date) }).ToHashSet();
                others.UnionWith(BusyElsewhere(c));
                var d = semi.AddDays(4);
                while (Beside(others, f.HomeId, d) || Beside(others, f.AwayId, d)) d = d.AddDays(1);
                f.Date = d;
            }
    }

    /// <summary>S4 (run 470): the unplayed games of <paramref name="clubs"/> in other domestic competitions on the day before, of or
    /// after <paramref name="day"/> move to the first later day on which neither of their clubs plays the day before, of or after.</summary>
    private void ClearBeside(WorldCompetition comp, int[] clubs, DateOnly day)
    {
        foreach (var c in Playing.Where(c => c != comp && c.Profile.Kind == CompetitionKind.Domestic && c.Season.Participants.Any(clubs.Contains)))
            foreach (var f in c.Season.Fixtures.Where(f => !f.Played && f.Date >= day.AddDays(-1) && f.Date <= day.AddDays(1)
                         && (clubs.Contains(f.HomeId) || clubs.Contains(f.AwayId))).ToList())
            {
                var others = c.Season.Fixtures.Where(x => x != f).SelectMany(x => new[] { (x.HomeId, x.Date), (x.AwayId, x.Date) }).ToHashSet();
                others.UnionWith(BusyElsewhere(c));
                var d = day.AddDays(2);
                while (Beside(others, f.HomeId, d) || Beside(others, f.AwayId, d)) d = d.AddDays(1);
                f.Date = d;
            }
    }

    private static bool NearGames(SeriesState series, DateOnly prev, HashSet<(int, DateOnly)> busy) =>
        Enumerable.Range(0, 10).Any(i => busy.Contains((series.HighId, prev.AddDays(i))) || busy.Contains((series.LowId, prev.AddDays(i))));

    /// <summary>H455: the next day, by <paramref name="latest"/>, clear of both clubs' other games by a day each side (null when there's none inside nine days).</summary>
    private static DateOnly? RestedDay(SeriesState series, DateOnly prev, HashSet<(int, DateOnly)> busy, DateOnly? latest)
    {
        for (int i = 2; i <= 9; i++)
            if (prev.AddDays(i) is var d && !(d > latest) && !Beside(busy, series.HighId, d) && !Beside(busy, series.LowId, d)) return d;
        return null;
    }

    /// <summary>Every (club, day) with a game in a competition other than <paramref name="comp"/>, for this competition's clubs
    /// (built once per scheduling pass; review, run 222).</summary>
    private HashSet<(int, DateOnly)> BusyElsewhere(WorldCompetition comp)
    {
        var mine = comp.Season.Participants.ToHashSet();
        var busy = new HashSet<(int, DateOnly)>();
        foreach (var c in Playing)
        {
            if (c == comp || !c.Season.Participants.Any(mine.Contains)) continue;
            foreach (var f in c.Season.Fixtures)
            {
                // H455: a Final Four club keeps the final's day (two after the semi-final) free before the final is drawn.
                bool semi = IsFinalFourSemi(c, f);
                foreach (int id in new[] { f.HomeId, f.AwayId })
                    if (mine.Contains(id)) { busy.Add((id, f.Date)); if (semi) busy.Add((id, f.Date.AddDays(2))); }
            }
        }
        return busy;
    }

    private void Crown(WorldCompetition comp, int champion, int runnerUp)
    {
        var s = comp.Season;
        s.ChampionId = champion; s.RunnerUpId = runnerUp; s.Stage = CompetitionSeason.Complete;
        var c = _teams[champion]; var r = _teams[runnerUp];
        comp.History.Add(new ChampionRecord(s.Year, champion, runnerUp, c.FullName, r.FullName,
            s.ThirdPlaceId is { } tp && _teams.TryGetValue(tp, out var tpt) ? tpt.FullName : null)
        {
            // Run 473 (L1 part 2): a league keeps its season (best record, MVP, leaders) for History, its records and the Almanac.
            Book = comp.Profile.Kind == CompetitionKind.Domestic ? LeagueHonours.Book(comp) : null,
        });
        News.Add(($"{c.FullName} win the {comp.Profile.Name}", $"{c.FullName} beat {r.FullName} to win the {s.Year}-{(s.Year + 1) % 100:00} {comp.Profile.Name}."));
    }

    /// <summary>Seed order for a bracket of n (power of two) so that 1 and 2 can only meet in the final.</summary>
    private static List<int> BracketOrder(int n)
    {
        var order = new List<int> { 0 };
        while (order.Count < n)
        {
            int m = order.Count * 2;
            order = order.SelectMany(x => new[] { x, m - 1 - x }).ToList();
        }
        return order;
    }

    /// <summary>A club's strength: the weighted ability of its best eight players.</summary>
    public static double Strength(Team t) => QuickSim.Strength(t);

    // ------------------------------------------------------------------------------------------
    // Yearly turnover: the summer has a start and an end so players can move between leagues in between.

    /// <summary>Summer (calendar year) whose start has run; the save keeps it so a reload mid-summer is consistent.</summary>
    public int SummerStarted { get; set; }
    /// <summary>Summer whose end has run (overseas rosters filled, next season started).</summary>
    public int SummerEnded { get; set; }

    /// <summary>The club abroad you coach (set by the session): its contracts are yours to decide, not the computer's.</summary>
    public int? ManagedClubId { get; set; }
    /// <summary>H338 (run 407, set by the session): players the club you coach released and may not sign back yet. Your
    /// sporting director and the summer's fill skip them. Not saved: the session keeps the list.</summary>
    public Func<Player, bool>? BarredFromManaged { get; set; }
    /// <summary>K46 (run 230): you handed the end-of-summer signings to your sporting director (the session's
    /// <c>Delegation.Signings</c>, set before each summer's end; not saved). Off: the world signs nobody for your club in its
    /// summer refill; only the reported one-year fill to the league minimum (H88) remains, for a caller that skips the
    /// session's hold.</summary>
    public bool DelegateSignings { get; set; }
    /// <summary>Run 230: your pro club, wherever it plays (set by the session before the summer's end; not saved). A top-league
    /// club relegated into tier 2 at the rollover isn't <see cref="ManagedClubId"/> yet, so the refill that tops relegated
    /// clubs up to <see cref="RosterSize"/> on multi-year deals used to sign for it without asking; now it gets only the reported
    /// one-year fill to the league minimum, like a club abroad.</summary>
    public int? HumanClubId { get; set; }
    /// <summary>Your club abroad's expiring players this summer, waiting for you to renew or release them (saved).</summary>
    public Dictionary<int, List<Player>> AwaitingDecision { get; } = new();

    /// <summary>A contract abroad at an agreed wage (with its buyout clause, decision #53).</summary>
    public static Contract ContractAt(Player p, long wage, int years, DateOnly on, int startSeason) =>
        new() { Years = years, Salary = wage, StartSeason = startSeason, Buyout = BuyoutFor(p, wage, years, on) };

    /// <summary>NABL-level ability: overseas players at least this good test the open market when their deals end.</summary>
    public const int NablCalibre = 135;

    /// <summary>
    /// Start of summer (the NABL offseason begins): finish every season, age and develop every player outside the NABL,
    /// retire the old, and settle expiring contracts. Clubs keep most of their players; players good enough for the
    /// NABL usually test the market, and players a club no longer wants are released. Everyone who leaves joins the
    /// shared free-agent pool, where NABL teams can sign them (decision #41).
    /// </summary>
    public void BeginSummer(int summerYear, GameSimulator sim, List<Player> freeAgents)
    {
        if (SummerStarted == summerYear) return;
        // Run 274 (H303): the top league's level for this summer's talks, read once as it starts (every player still on its
        // rosters, expiring deals included), so a free agent doesn't wait for its offers in one step and not the next.
        SummerTopLevel = Nabl.Teams.SelectMany(t => t.Roster).Select(x => (double)x.CurrentAbility).DefaultIfEmpty(0).Average();
        FinishSeasons(sim);
        var date = new DateOnly(summerYear, 7, 1);
        LeftClub.Clear(); SignedAbroad.Clear(); BuyoutMoves.Clear(); Stashes.Clear(); Departed.Clear();
        if (College != null)
        {
            // Graduation, growth and the new recruiting class (decisions #84, #98).
            var cgen = new PlayerGenerator(new Rng(_rng.NextULong()), Nabl.NextPlayerId) { Names = NameBook.Of(this, freeAgents) };
            College.Summer(date, freeAgents, cgen, new DevelopmentEngine(_rng), _rng);
            Nabl.NextPlayerId = cgen.NextId;
            TakeCollegeNews();
        }
        // Draft rights lapse once a player is 27 (he's no longer a prospect the team is waiting on).
        foreach (var p in Players.Concat(Nabl.FreeAgents)) if (p.DraftRightsTeamId != null && p.Age(date) >= 27) p.DraftRightsTeamId = null;
        // The books close abroad too: budgets for next season from revenue, fans and results (decision #88).
        foreach (var comp in Competitions.Where(c => c.Clubs.Count > 0))
        {
            var table = comp.Plays && comp.Season.Fixtures.Any(f => f.Played) ? comp.Season.Table().ToDictionary(r => r.TeamId) : new();
            Budgets.Initialize(comp.Clubs, comp.Profile.SalaryScale, _rng);
            Budgets.Summer(comp.Clubs, comp.Profile.SalaryScale,
                t => table.TryGetValue(t.Id, out var r) && r.Games > 0 ? r.Pct : 0.5,
                t => comp.Season.ChampionId == t.Id || Competitions.Any(c => c.Profile.Kind == CompetitionKind.Continental && c.Season.ChampionId == t.Id),
                summerYear - 1);
        }
        var dev = new DevelopmentEngine(_rng);
        foreach (var comp in Competitions.Where(c => c.Clubs.Count > 0))
        foreach (var team in comp.Clubs)
        {
            double clubLevel = team.Roster.Count == 0 ? 0 : team.Roster.OrderByDescending(p => p.CurrentAbility).Take(9).Average(p => p.CurrentAbility);
            // Champions get raided: their best players are courted, and the bills for a winning squad come due.
            bool champion = comp.Profile.Kind == CompetitionKind.Domestic && comp.Season.ChampionId == team.Id;
            var stars = champion ? team.Roster.OrderByDescending(p => p.CurrentAbility).Take(3).ToHashSet() : new HashSet<Player>();
            foreach (var p in team.Roster.ToList())
            {
                double mpg = Mpg(p.Id);
                dev.Develop(p, date, mpg, 10 + StaffEffects.FacilityTraining(team, p, date), practice: StaffEffects.PracticeGrowth(team)); // facilities (item M, #281)
                bool expiring = p.Contract == null || --p.Contract.Years <= 0;
                if (p.Contract != null && !expiring) p.Contract.Buyout = BuyoutFor(p, p.Contract.Salary, p.Contract.Years, date);
                var locals = LocalsOf(comp.Profile, ClubOf(comp, team));
                var departure = new Departure(p.CurrentAbility, !locals.Contains(p.Nationality));
                if (dev.ShouldRetire(p, date, mpg, seasonsLeft: !expiring) || (expiring && p.Age(date) >= 33 && _rng.Chance(0.5)))
                {
                    DepartedFrom(team).Add(departure);
                    team.Roster.Remove(p); p.TeamId = null; p.Contract = null; Nabl.Retired.Add(p);
                    continue;
                }
                if (!expiring) continue;
                if (team.Id == ManagedClubId)
                {
                    // Your club: the player waits for your decision (renew or release) during the summer.
                    if (p.Contract != null) p.Contract.Years = 0;
                    (AwaitingDecision.TryGetValue(team.Id, out var waiting) ? waiting : AwaitingDecision[team.Id] = new()).Add(p);
                    continue;
                }
                // 20% when the world had five leagues; the wider world (decision #111) has about 60% more players of NABL calibre.
                bool testsMarket = (p.CurrentAbility >= NablCalibre && p.Age(date) <= 31 && _rng.Chance(0.12))
                                   || (stars.Contains(p) && p.Age(date) <= 31 && _rng.Chance(0.45));
                bool clubWants = p.CurrentAbility >= clubLevel - 18 || p.Age(date) <= 23;
                // H61 (run 110): a player far too good for the league won't renew at its scale (Giannis re-signed in the
                // G League for $2.35M); he goes to the pool, where the top league's free agency comes first.
                // Checked after the club's draw, so the world reads the same random numbers as before.
                if (!testsMarket && clubWants && _rng.Chance(0.95) && !PricedOut(p, comp, date, renewal: true))
                    p.Contract = NewContract(p, comp.Profile, _rng.Next(1, 4), date, summerYear);
                else
                {
                    team.Roster.Remove(p); p.TeamId = null; p.Contract = null;
                    freeAgents.Add(p);
                    LeftClub.Add((p, team));
                    DepartedFrom(team).Add(departure);
                }
            }
        }
        SummerStarted = summerYear;
    }

    /// <summary>
    /// H61 (run 110): the leagues open to a player for his asking floor (<see cref="ContractMarket.AskingFloor"/>): the top
    /// league at its mean ability, every domestic league where he counts as a local (the USA pyramid for Americans), and the
    /// best-paying import league abroad (run 111).
    /// </summary>
    /// Worked out once per nationality and kept until the season or the summer moves on (the summer's refill asks it for
    /// every player in the pool at every pick).
    public IReadOnlyList<(double Level, double Scale)> Options(Player p)
    {
        // Run 218 (Run198's reload test, in the real-clubs world): the stamp now holds what the list is made of, the top
        // league's mean ability and the league levels. It held only counts, so a list cached weeks earlier (or by a page that
        // asked) was still used in the summer, while a reloaded career built a fresh one: the two priced players differently
        // and drew different numbers.
        double top = RefreshOptionsStamp();
        if (_options.TryGetValue(p.Nationality, out var list)) return list;
        list = new List<(double, double)>();
        list.Add((top, 1.0));
        foreach (var c in Competitions)
            if (c.Profile.Kind == CompetitionKind.Domestic && c.Clubs.Count > 0 && Levels.TryGetValue(c.Key, out var level)
                && (c.Profile.LocalNationalities.Length > 0 ? c.Profile.LocalNationalities.Contains(p.Nationality) : c.Profile.Country == p.Nationality))
                list.Add((level, c.Profile.SalaryScale));
        // K1 part 2 (run 111): the best-paying league abroad that takes imports, so a foreign star (a Belgian CA 143) doesn't ask
        // only his home league's wage of a small club. Leagues outside the USA pyramid only: an import there is a real option.
        var abroad = Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic && c.Clubs.Count > 0 && c.Profile.ForeignLimit > 0
                && !UsaPyramid.IsPyramid(c.Key) && c.Profile.Country != p.Nationality && Levels.ContainsKey(c.Key))
            .OrderByDescending(c => c.Profile.SalaryScale).ThenBy(c => c.Key).FirstOrDefault();
        if (abroad != null) list.Add((Levels[abroad.Key], abroad.Profile.SalaryScale));
        return _options[p.Nationality] = list;
    }
    private readonly Dictionary<string, List<(double Level, double Scale)>> _options = new();

    /// <summary>Clears the cached options (and the pyramid's tiers) when what they're made of moved; returns the top league's level.</summary>
    private double RefreshOptionsStamp()
    {
        var top = Nabl.Teams.SelectMany(t => t.Roster).Select(x => (double)x.CurrentAbility).DefaultIfEmpty(0).Average();
        double levels = 0; foreach (var v in Levels.Values) levels += v;
        var stamp = (Nabl.Season, SummerStarted, SummerEnded, Competitions.Count, Levels.Count, top, levels);
        if (stamp != _optionsStamp) { _options.Clear(); _pyramidTiers = null; _optionsStamp = stamp; }
        return top;
    }
    private (int, int, int, int, int, double, double) _optionsStamp;

    /// <summary>H61 (run 110): the least this player takes to play below the top league.</summary>
    public long AskingFloor(Player p, DateOnly on) => ContractMarket.AskingFloor(p, on, Options(p));

    /// <summary>
    /// H61 (run 226): the top league's summer market is open: the world's summer has started (contracts abroad counted down)
    /// and its end (clubs abroad filling their rosters from the pool) hasn't run.
    /// </summary>
    public bool TopMarketOpen => SummerStarted > SummerEnded;

    /// <summary>Run 274 (H303): the top league's mean ability as this summer started (0: not read, an older save), kept for the
    /// summer so the rules that wait for its offers read one level from re-signing to the end of free agency. The live level
    /// (<see cref="Options"/>) moved as clubs released their expiring players and refilled: 113.6 in re-signing, 110.0 in free
    /// agency (Houston, seed 9), so Dort (CA 114) talked to a G League club in one step and waited in the next.</summary>
    public double SummerTopLevel { get; set; }

    /// <summary>Run 274 (H303): the level the summer's talks read for this player: <see cref="SummerTopLevel"/> while it's
    /// known, else the live one.</summary>
    public double TopLevelForTalks(Player p) => SummerTopLevel > 0 ? SummerTopLevel : Options(p)[0].Level;

    /// <summary>
    /// H61 (run 226): the least this player takes of a club below the top league while the top league's free agency is open:
    /// his usual floor, or, if he is good enough for the top league, most of his top-league market (he waits for its offers).
    /// Once its free agency is over and nobody there signed him, the usual floor applies (#932 "unless no better offer
    /// comes"). Only your own club's talks use it: the computer's clubs abroad sign from the pool at the end of the summer.
    /// </summary>
    /// Run 271 (review): <paramref name="relegation"/> (a top-league club's relegation summer) keeps run 265's ramp.
    public long SummerAskingFloor(Player p, DateOnly on, bool relegation = false)
    {
        long floor = AskingFloor(p, on);
        return TopMarketOpen
            ? Math.Max(floor, ContractMarket.TopLeagueFloor(p, on, TopLevelForTalks(p), relegation ? ContractMarket.TopLeagueMargin : ContractMarket.TopLeagueRampTo))
            : floor;
    }

    /// <summary>Run 271 (H282): this free agent is good enough for the top league and its free agency is still open, so he
    /// waits for its offers and won't talk to a club anywhere else yet (<see cref="ContractMarket.WaitsForTopOffers"/>).</summary>
    public bool WaitsForTopOffers(Player p) => TopMarketOpen && ContractMarket.WaitsForTopOffers(p.CurrentAbility, TopLevelForTalks(p));

    /// <summary>
    /// H61 (run 110): would this player turn down a deal in <paramref name="comp"/>? Yes when his asking floor (from the
    /// best league open to him) is more than <paramref name="comp"/> pays a player of his level.
    /// </summary>
    /// Run 247 (review): a <paramref name="renewal"/> with his own club abroad skips the home floor (he chose to be there), as
    /// your own players' renewals do.
    public bool PricedOut(Player p, WorldCompetition comp, DateOnly on, bool renewal = false) =>
        comp.Profile.Kind == CompetitionKind.Domestic
        && (renewal ? AskingFloor(p, on) : FloorIn(p, comp.Profile, on)) > Salary(p, comp.Profile, on);

    /// <summary>
    /// H61 (run 247): the least this player takes of a club in <paramref name="profile"/>'s league: his asking floor, and, for
    /// an ageing American asked to leave the USA pyramid, his home floor (<see cref="HomeFloor"/>).
    /// </summary>
    /// H320 (run 448, seen 12×): a computer club in the pyramid now meets the ladder floor too (<see cref="LadderFloor"/>, run
    /// 273), as your own club has since K51. Only your club's talks read it, so a free agent good enough for a higher tier
    /// signed with a computer club below it at that tier's scale: Andrew Wiggins at tier 3 for $0.54M, Jusuf Nurkić at tier 4
    /// for $0.46M, Kyle Anderson at tier 5 for $0.13M. Free agents only, as for your club: renewals keep the usual floor (he
    /// chose to be there, #1325) and a player under contract can't take the higher tier's offers.
    public long FloorIn(Player p, CompetitionProfile profile, DateOnly on)
    {
        long floor = AskingFloor(p, on);
        if (profile.Kind != CompetitionKind.Domestic) return floor;
        // U4 (run 483, H320): a free agent of the top league's calibre doesn't drop below the G League at all.
        if (UsaPyramid.IsPyramid(profile.Key) && p.TeamId == null && UsaPyramid.BelowSecondTier(profile.Key) && ContractMarket.TopCalibre(p)) return long.MaxValue / 4;
        return UsaPyramid.IsPyramid(profile.Key)
            ? (LadderForComputer && p.TeamId == null ? Math.Max(floor, LadderFloor(p, profile, on).Floor) : floor)
            : Math.Max(floor, HomeFloor(p, on));
    }

    /// <summary>H320 (run 448): off only for the probe's A/B (computer clubs in the pyramid without the ladder floor).</summary>
    public static bool LadderForComputer = true;

    /// <summary>
    /// H61 (run 247, #932 "US leagues carry reputation, even the lowest tier. An ageing player in America prefers the US lower
    /// tiers to going abroad, though going abroad still happens"): what it takes an American aged
    /// <see cref="ContractMarket.HomeAge"/>+ to leave the USA pyramid for a club abroad: <see cref="ContractMarket.HomePremium"/>
    /// times what the best US tier he's good enough for (his ability at or above its level) pays him. About one in three
    /// (<see cref="ContractMarket.AbroadAnyway"/>, a stable draw per player and summer, no random number) is happy to go abroad
    /// for the usual price. 0 for anyone else. Kyrie Irving (35, CA ~135) had signed in Lithuania for $0.73M, tier 3's wage:
    /// he now asks about 1.25 × the G League's.
    /// </summary>
    public long HomeFloor(Player p, DateOnly on)
    {
        if (!ContractMarket.PrefersHome(p, on)) return 0;
        double best = 0;
        foreach (var (level, scale) in PyramidTiers())
            if (p.CurrentAbility >= level && scale > best) best = scale;
        if (best <= 0) return 0;
        long market = ContractMarket.MarketSalary(p.CurrentAbility, p.Age(on), Finance.HardCapDefault);
        return (long)Math.Round(market * best * ContractMarket.HomePremium / 10_000) * 10_000;
    }

    /// <summary>
    /// K51 (run 273, the fringe-veteran half; #932 "prices follow ability everywhere"): what a free agent good enough for a
    /// higher tier of the USA pyramid asks to drop to a club in <paramref name="buyer"/>'s tier: the share of that tier's wage
    /// for his level that the top league's summer ramp uses (<see cref="ContractMarket.TopLeagueShare"/>: nothing 5 under the
    /// tier's average player, rising to <see cref="ContractMarket.OptionShare"/> at it), from the best-paying tier above. Hunt
    /// 43: Kansas City (tier 5) was told "These 24 would come" with Caris LeVert (CA 106, 32) at $320K × 2, Kris Dunn at
    /// $100K and Max Strus at $120K: NBA veterans just under run 265's −5 foot (#1324) were priced at tier 5's own scale,
    /// though the G League would pay them several times that. (0, null) outside the pyramid or when no tier above wants him.
    /// No random number is read.
    /// </summary>
    public (long Floor, string? League) LadderFloor(Player p, CompetitionProfile buyer, DateOnly on)
    {
        if (!UsaPyramid.IsPyramid(buyer.Key)) return (0, null);
        long market = ContractMarket.MarketSalary(p.CurrentAbility, p.Age(on), Finance.HardCapDefault);
        long best = 0; string? league = null;
        foreach (var c in Competitions)
        {
            if (c.Profile.Kind != CompetitionKind.Domestic || c.Clubs.Count == 0 || !UsaPyramid.IsPyramid(c.Key)
                || c.Profile.SalaryScale <= buyer.SalaryScale || !Levels.TryGetValue(c.Key, out var level)) continue;
            double share = ContractMarket.TopLeagueShare(p.CurrentAbility, level);
            if (share <= 0) continue;
            long floor = (long)Math.Round(market * c.Profile.SalaryScale * share / 10_000) * 10_000;
            if (floor > best) { best = floor; league = c.Profile.Name; }
        }
        return (best, best > 0 ? league : null);
    }

    /// <summary>The USA pyramid's leagues below the top one, by level and wage scale (kept with <see cref="Options"/>'s stamp).</summary>
    public IReadOnlyList<(double Level, double Scale)> PyramidTiers()
    {
        RefreshOptionsStamp();
        return _pyramidTiers ??= Competitions
            .Where(c => c.Profile.Kind == CompetitionKind.Domestic && c.Clubs.Count > 0 && UsaPyramid.IsPyramid(c.Key) && Levels.ContainsKey(c.Key))
            .Select(c => (Levels[c.Key], c.Profile.SalaryScale)).ToList();
    }
    private List<(double Level, double Scale)>? _pyramidTiers;

    /// <summary>A player a club lost this summer: his level and whether he filled an import slot. Clubs replace like for like.</summary>
    public sealed record Departure(int Ca, bool Import);
    /// <summary>Who each club lost at the start of this summer (saved, so a reload mid-summer replaces them properly).</summary>
    public Dictionary<int, List<Departure>> Departed { get; } = new();
    private List<Departure> DepartedFrom(Team t) => Departed.TryGetValue(t.Id, out var l) ? l : Departed[t.Id] = new();

    /// <summary>Players who left their overseas club at the start of this summer (for headlines and the audit).</summary>
    public List<(Player player, Team from)> LeftClub { get; } = new();
    /// <summary>NABL teams buying players out of overseas contracts this summer (player, club, NABL team, buyout).</summary>
    public List<(Player player, Team club, Team team, long buyout)> BuyoutMoves { get; } = new();
    /// <summary>NABL draft picks sent overseas this summer, rights kept (player, club, NABL team).</summary>
    public List<(Player player, Team club, Team team)> Stashes { get; } = new();
    /// <summary>Free agents overseas clubs signed at the end of this summer.</summary>
    public List<(Player player, Team to)> SignedAbroad { get; } = new();

    /// <summary>
    /// End of summer (after NABL free agency): overseas clubs fill their rosters from the shared free-agent pool,
    /// imports within each league's limit (decision #56) and at the club's level, then with new players if the pool
    /// runs dry; then the next season starts. Players nobody signs stay in the pool.
    /// </summary>
    public void EndSummer(int newYear, GameSimulator sim, List<Player> freeAgents)
    {
        if (SummerEnded == newYear) return;
        if (SummerStarted != newYear) BeginSummer(newYear, sim, freeAgents);
        SummerEnded = newYear;
        var date = new DateOnly(newYear, 8, 15);
        // Your club abroad: anyone you didn't renew leaves now.
        foreach (var (teamId, waiting) in AwaitingDecision)
            if (TeamById(teamId) is { } club)
                foreach (var p in waiting.Where(p => club.Roster.Contains(p)).ToList())
                {
                    club.Roster.Remove(p); p.TeamId = null; p.Contract = null; freeAgents.Add(p);
                    LeftClub.Add((p, club));
                }
        AwaitingDecision.Clear();
        var gen = new PlayerGenerator(new Rng(_rng.NextULong()), Nabl.NextPlayerId) { Names = NameBook.Of(this, freeAgents) };
        // Each club replaces the players it lost like for like: an import for an import (within the foreign limit),
        // at about the same level. Clubs take turns, best first, one replacement at a time, so the pool spreads out.
        // The pool is tried first; if nobody there fits, the club finds a new player (sometimes a younger prospect).
        // (Refilling with weak teenagers drained every overseas league by 5-10 CA a decade; balance audit, Nov 9.)
        var clubs = Competitions.Where(c => c.Clubs.Count > 0).SelectMany(c => c.Clubs.Select(t => (comp: c, team: t))).ToList();
        // Talent anchor (critic review, Nov 10): like-for-like replacement drifts down, because a 34-year-old who
        // retires at CA 80 was a 100 at his peak and gets replaced by an 80. Over 100 seasons every league outside the
        // NABL lost ~25 CA. Each league leans its signings back toward its own level.
        var lean = Competitions.Where(c => c.Clubs.Count > 0 && c.Profile.Kind == CompetitionKind.Domestic)
            .ToDictionary(c => c.Key, AnchorCorrection);
        var leagueStrength = Competitions.Where(c => c.Clubs.Count > 0 && c.Profile.Kind == CompetitionKind.Domestic)
            .ToDictionary(c => c.Key, c => c.Clubs.Average(t => Strength(t)));
        var needs = clubs.ToDictionary(x => x.team.Id, x => new Queue<Departure>(
            (Departed.TryGetValue(x.team.Id, out var d) ? d : new List<Departure>()).OrderByDescending(d => d.Ca)));
        // K46 (run 230): your club's roster before the refill, so the delegated signings can be named in the inbox.
        var managedBefore = ManagedClubId is int mb && TeamById(mb) is { } mbt ? mbt.Roster.Select(p => p.Id).ToHashSet() : null;
        bool any = true;
        while (any)
        {
            any = false;
            // Weakest clubs choose first, like a draft (critic review #2: best-first let dynasties keep the best of the pool).
            // K53 (run 445): a real club's level is its league's plus its real standing, so "weakest" is measured from there:
            // a giant that slipped below its level chooses before a small club that is merely weak.
            foreach (var (comp, team) in clubs.OrderBy(x => Strength(x.team) - StandingLift(ClubOf(x.comp, x.team))))
            {
                // You build your own squad; the sporting director only makes up the numbers if you leave it short, and
                // (K46, run 230) only when you handed him the summer signings.
                if (team.Roster.Count >= (team.Id == ManagedClubId ? ManagedMinimum : RosterSize)) continue;
                if (team.Id == ManagedClubId && !DelegateSignings) continue;
                if (team.Id == ManagedClubId) needs[team.Id].Clear();
                var club = ClubOf(comp, team);
                var locals = LocalsOf(comp.Profile, club);
                // H339 (run 386): your sporting director signs at the level of your rotation (the eighth man's), not the
                // twelfth man's: a tier-3 club left at nine signed CA 61 and 66 in a league of about 85.
                int slot = team.Id == ManagedClubId ? Math.Min(team.Roster.Count, DirectorSlot) : team.Roster.Count;
                var need = needs[team.Id].Count > 0 ? needs[team.Id].Dequeue() : new Departure(ExpectedCa(comp.Profile, team, slot), false);
                if (lean.TryGetValue(comp.Key, out var shift) && shift != 0) need = need with { Ca = need.Ca + shift };
                // Parity (critic review #2/#3: Sydney won 68 of 100 titles): a club far above its league's level can't
                // replace like for like; the market prices it out and its replacements regress toward the league.
                // K53 (run 445, Danny's approval in `danny-choices-dec14-evening`): "its league's level" is the club's own level,
                // the league's plus its real standing, so Real Madrid can stay Real Madrid while Lleida regresses sooner; a real
                // club below its level is pulled back up to it by its signings (H361, H337, H266).
                if (comp.Profile.Kind == CompetitionKind.Domestic && leagueStrength.TryGetValue(comp.Key, out var avg))
                {
                    double own = avg + StandingLift(club);
                    double excess = Strength(team) - own;
                    if (excess > 4) need = need with { Ca = need.Ca - (int)Math.Round(Math.Min(14, (excess - 4) * 0.6)) };
                    else if (StandingHold > 0 && team.Id != ManagedClubId && team.Id != HumanClubId && club.Standing != 0 && excess < -GiantSlack)
                        need = need with { Ca = need.Ca + (int)Math.Round(Math.Min(GiantPullCap, (-excess - GiantSlack) * GiantPull)) };
                }
                any = true;
                int imports = team.Roster.Count(p => !locals.Contains(p.Nationality));
                bool importRoom = imports < comp.Profile.ForeignLimit;
                // US clubs look harder for a player in the pool (college graduates fill the pyramid, decision #98).
                int window = comp.Profile.MinAge > 0 ? 12 : 8;
                var pick = freeAgents
                    .Where(p => p.Age(date) <= 33 && p.CurrentAbility >= need.Ca - window && p.CurrentAbility <= need.Ca + window)
                    .Where(p => p.Age(date) >= comp.Profile.MinAge)
                    .Where(p => locals.Contains(p.Nationality) || (importRoom && need.Import))
                    .Where(p => !PricedOut(p, comp, date)) // H61 (run 110): a star won't sign for the league's scale
                    .Where(p => team.Id != ManagedClubId || BarredFromManaged?.Invoke(p) != true)   // H338 (run 407)
                    .OrderBy(p => Math.Abs(p.CurrentAbility - need.Ca) + _rng.NextDouble() * 6)
                    .FirstOrDefault();
                // K13 (run 133, critic review #18): before a club makes up a new player, it looks at this summer's college
                // graduates nobody else signed: a 22-year-old a little below the level it needs, but with the upside to
                // reach it. Real college starters who miss the NBA play in the lower leagues or abroad; they used to
                // retire at 22 while the clubs generated strangers.
                // Run 136: also when the pool's pick falls through (the 70%/95% chance below), before a stranger is made up.
                bool takePick = pick != null && _rng.Chance(comp.Profile.MinAge > 0 ? 0.95 : 0.7);
                var graduate = !takePick ? freeAgents
                    .Where(p => p.RookieSeason == newYear && p.Age(date) <= 24 && p.Age(date) >= comp.Profile.MinAge)
                    .Where(p => p.CurrentAbility >= need.Ca - GraduateReach && p.CurrentAbility <= need.Ca + window && p.PotentialAbility >= need.Ca)
                    .Where(p => locals.Contains(p.Nationality) || (importRoom && need.Import))
                    .Where(p => !PricedOut(p, comp, date))
                    .OrderByDescending(p => p.PotentialAbility + p.CurrentAbility).ThenBy(p => p.Id)
                    .FirstOrDefault() : null;
                if (graduate != null)
                {
                    freeAgents.Remove(graduate);
                    graduate.TeamId = team.Id;
                    graduate.Contract = NewContract(graduate, comp.Profile, _rng.Next(1, 4), date, newYear);
                    team.Roster.Add(graduate);
                    SignedAbroad.Add((graduate, team));
                    continue;
                }
                if (takePick && pick != null)
                {
                    freeAgents.Remove(pick);
                    pick.TeamId = team.Id;
                    pick.Contract = NewContract(pick, comp.Profile, _rng.Next(1, 4), date, newYear);
                    team.Roster.Add(pick);
                    SignedAbroad.Add((pick, team));
                    continue;
                }
                bool prospect = _rng.Chance(0.35);
                int age = prospect ? _rng.Next(18, 22) : _rng.Next(23, 31);
                int target = (int)Math.Round(need.Ca - (prospect ? 6 : 0) + _rng.NextGaussian(0, 5));
                bool asImport = need.Import && importRoom;
                var signing = NewPlayer(team, comp.Profile, club, team.Roster.Count, 0, date, gen, _rng, foreignSlot: asImport, ageOverride: age, caOverride: target);
                signing.Contract!.StartSeason = newYear;
                team.Roster.Add(signing);
            }
        }
        Departed.Clear();
        if (managedBefore != null && ManagedClubId is int mj && TeamById(mj) is { } mt
            && mt.Roster.Where(p => !managedBefore.Contains(p.Id)).ToList() is { Count: > 0 } joinedByDirector)
            News.Add(($"{mt.FullName}: your sporting director's summer signings",
                "You handed the end-of-summer signings to your sporting director (Staff page, Delegate). He made up the numbers to the league minimum of "
                + $"{ManagedMinimum} with players at the level of your rotation:\n" + string.Join("\n", joinedByDirector.Select(p => $"{p.Name} ({p.PrimaryPosition}, CA {p.CurrentAbility}): "
                    + $"{Budgets.Money(p.Contract?.Salary ?? 0)} × {p.Contract?.Years ?? 1}"))));
        // H56 (run 87): the minimum deals your sporting director signed to make up your roster are the owner's to fund.
        if (ManagedClubId is int mid && clubs.FirstOrDefault(x => x.team.Id == mid).team is { } managed)
            Budgets.OwnerFunds(managed, ContractMarket.Payroll(managed));
        // Promotion and relegation through the USA pyramid, before next season's fixtures (decisions #78-79, #91).
        foreach (var n in UsaPyramid.Promote(this, Nabl, new StaffGenerator(new Rng(_rng.NextULong())), date)) News.Add(n);
        // Relegation releases leave gaps: those clubs sign again at their new level.
        foreach (var comp in Competitions.Where(c => c.Clubs.Count > 0 && c.Profile.Kind == CompetitionKind.Domestic))
        foreach (var team in comp.Clubs.Where(t => t.Id != ManagedClubId && t.Id != HumanClubId))
        {
            var club = ClubOf(comp, team);
            while (team.Roster.Count < RosterSize)
            {
                int target = ExpectedCa(comp.Profile, team, team.Roster.Count);
                var pick = freeAgents.Where(p => p.Age(date) <= 33 && p.Age(date) >= comp.Profile.MinAge && Math.Abs(p.CurrentAbility - target) <= 10
                        && LocalsOf(comp.Profile, club).Contains(p.Nationality) && !PricedOut(p, comp, date)).OrderBy(p => Math.Abs(p.CurrentAbility - target)).FirstOrDefault();
                if (pick != null)
                {
                    freeAgents.Remove(pick); pick.TeamId = team.Id;
                    pick.Contract = NewContract(pick, comp.Profile, _rng.Next(1, 4), date, newYear);
                    team.Roster.Add(pick); SignedAbroad.Add((pick, team));
                    continue;
                }
                var signing = NewPlayer(team, comp.Profile, club, team.Roster.Count, 0, date, gen, _rng, foreignSlot: false, ageOverride: _rng.Next(21, 30), caOverride: target);
                signing.Contract!.StartSeason = newYear;
                team.Roster.Add(signing);
            }
        }
        // H88 (run 104): your own club skips the refill above (you pick your squad), but relegation clauses run after your
        // sporting director's summer signings, so a relegated club could open the season under the minimum (Charlotte FC,
        // 10 players on Oct 22). He makes up the numbers to the minimum, and the inbox names who he signed.
        if ((ManagedClubId ?? HumanClubId) is int mine && Competitions.FirstOrDefault(c => c.Clubs.Count > 0 && c.Profile.Kind == CompetitionKind.Domestic && c.Clubs.Any(t => t.Id == mine)) is { } myComp)
        {
            var team = myComp.Clubs.First(t => t.Id == mine);
            var club = ClubOf(myComp, team);
            var made = new List<Player>();
            while (team.Roster.Count < ManagedMinimum)
            {
                int target = ExpectedCa(myComp.Profile, team, team.Roster.Count);
                var pick = freeAgents.Where(p => p.Age(date) <= 33 && p.Age(date) >= myComp.Profile.MinAge && Math.Abs(p.CurrentAbility - target) <= 10
                        && LocalsOf(myComp.Profile, club).Contains(p.Nationality) && (p.DraftRightsTeamId == null || p.DraftRightsTeamId == mine)
                        && !PricedOut(p, myComp, date) && BarredFromManaged?.Invoke(p) != true)   // H338 (run 407)
                    .OrderBy(p => Math.Abs(p.CurrentAbility - target)).ThenBy(p => p.Id).FirstOrDefault();
                Player signing;
                if (pick != null)
                {
                    freeAgents.Remove(pick); pick.TeamId = team.Id; pick.DraftRightsTeamId = null;
                    pick.Contract = NewContract(pick, myComp.Profile, 1, date, newYear);
                    team.Roster.Add(pick); SignedAbroad.Add((pick, team));
                    signing = pick;
                }
                else
                {
                    signing = NewPlayer(team, myComp.Profile, club, team.Roster.Count, 0, date, gen, _rng, foreignSlot: false, ageOverride: _rng.Next(21, 30), caOverride: target);
                    signing.Contract!.StartSeason = newYear;
                    signing.Contract.Years = 1;
                    signing.Contract.Buyout = BuyoutFor(signing, signing.Contract.Salary, 1, date); // priced for the one year (run 104 review)
                    team.Roster.Add(signing);
                }
                made.Add(signing);
            }
            if (made.Count > 0)
            {
                Budgets.OwnerFunds(team, ContractMarket.Payroll(team));
                News.Add(($"{team.FullName} make up the numbers",
                    $"{myComp.Profile.Name} needs at least {ManagedMinimum} players, and the squad was down to {team.Roster.Count - made.Count} after the summer's moves, so "
                    + (DelegateSignings ? "your sporting director signed " : "the league filled it with ")
                    + $"{string.Join(", ", made.Select(p => $"{p.Name} ({p.PrimaryPosition})"))} on one-year deals."
                    + (DelegateSignings ? "" : " Who handles the summer signings is on the Staff page (Delegate).")));
            }
        }
        SignStranded(newYear, freeAgents, date);
        // H151 (run 266): once the summer's moves are done, each league's money is set to what its squads cost (not yours).
        var keep = new HashSet<int>(new[] { ManagedClubId, HumanClubId }.OfType<int>());
        foreach (var comp in Competitions.Where(c => c.Clubs.Count > 0 && c.Profile.Kind == CompetitionKind.Domestic))
            Budgets.SettleMarket(comp.Clubs, comp.Profile.SalaryScale, keep);
        RetireFadingStars(freeAgents, date);
        Nabl.NextPlayerId = gen.NextId;
        College?.StartSeason(newYear, _rng);
        StartSeason(newYear);
    }

    /// <summary>The greats among this summer's fading stars, until the session has said goodbye (the same step; never saved).</summary>
    internal List<Player> FadedGreats { get; } = new();

    /// <summary>
    /// H61 (run 226, #932 "some fading stars retire rather than drop that far"): at the end of the summer, a free agent of
    /// top-league ability aged <see cref="ContractMarket.FadingStarAge"/>+ whom no top-league club signed retires (LeBron
    /// James, 43, had signed for tier-5 Worcester at $0.43M). Reads no random numbers. The best of them make the news.
    /// </summary>
    private void RetireFadingStars(List<Player> freeAgents, DateOnly date)
    {
        if (Nabl.Teams.Count == 0) return;
        double top = Nabl.Teams.SelectMany(t => t.Roster).Select(x => (double)x.CurrentAbility).DefaultIfEmpty(0).Average();
        if (top <= 0) return;
        var gone = freeAgents.Where(p => p.Age(date) >= ContractMarket.FadingStarAge && p.CurrentAbility >= top + ContractMarket.TopLeagueMargin)
            .Distinct().OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        foreach (var p in gone)
        {
            freeAgents.RemoveAll(x => x == p); p.TeamId = null; p.Contract = null; p.DraftRightsTeamId = null;
            if (!Nabl.Retired.Contains(p)) Nabl.Retired.Add(p);
        }
        if (gone.Count == 0) return;
        // H981 (run B2): one of the greats gets a farewell of his own from the session, not a place in this list.
        var greats = gone.Where(p => Nabl.Careers.TryGetValue(p.Id, out var c) && Season.GameSession.AmongTheGreats(p, c)).ToList();
        FadedGreats.AddRange(greats); gone.RemoveAll(greats.Contains);
        if (gone.Count == 0) return;
        string names = string.Join(", ", gone.Take(3).Select(p => $"{p.Name} ({p.Age(date)})")) + (gone.Count > 3 ? $" and {gone.Count - 3} more" : "");
        News.Add((gone.Count == 1 ? $"{gone[0].Name} retires" : $"{gone[0].Name} and {gone.Count - 1} more veterans retire",
            $"{names}: no {Hardwood.Core.Names.Brand.Top} club offered a deal this summer, and {(gone.Count == 1 ? "he" : "they")} would rather retire than play on for a smaller league's wage."));
    }

    /// <summary>#1902 (run 466): how far under the top league's mean ability a free agent still counts as "top-league level".</summary>
    public const int StrandedReach = 10;
    /// <summary>#1902: a club takes at most this many such players a summer, so they spread across the clubs that want them.</summary>
    public const int StrandedPerClub = 1;
    /// <summary>#1902: a player this age or older signs for one season, a younger one for two.</summary>
    public const int StrandedOneYearAge = 30;
    /// <summary>#1902: off only for the probe's A/B (the old rule: he sits out the season).</summary>
    public static bool SignStrandedOn = true;
    /// <summary>#1902 (run 466): who signed through <see cref="SignStranded"/> this summer (for the probe and tests).</summary>
    public List<(Player player, Team to)> StrandedSigned { get; } = new();

    /// <summary>
    /// #1902 (run 466, Danny's change in `danny-choices-dec16`: "I'd prefer NBA level free agents to find the next best club
    /// to sign for. Could be on a smaller deal with a smaller team but perhaps with a smaller total years to try and get back
    /// to the NBA"). Run 448's ladder floor priced a top-league-level free agent out of the lower tiers, so 5–17 a summer
    /// under 34 sat the season out. At the very end of the summer, after every club has made up its roster, each one still
    /// unsigned (best first; ability within <see cref="StrandedReach"/> of the top league's mean, under
    /// <see cref="ContractMarket.FadingStarAge"/>, no draft rights held) signs with the strongest club that will have him:
    /// a computer club with a roster place left (under <see cref="RosterMaximum"/>), room for him as an import if he is one,
    /// the league's age rule met, and he would be in its rotation (at least its eighth man's ability). He takes that league's
    /// own wage (a smaller deal) for one or two seasons, so he is back on the market soon. The ladder floor stands: a pyramid
    /// club below a tier that would pay him more doesn't count (in practice, the G League does and tiers 3–5 don't), nor does
    /// a club abroad for an American who would rather stay home (#932, <see cref="HomeFloor"/>). No random number is read;
    /// your own clubs are never handed a player.
    /// </summary>
    private void SignStranded(int newYear, List<Player> freeAgents, DateOnly date)
    {
        StrandedSigned.Clear();
        if (!SignStrandedOn || Nabl.Teams.Count == 0) return;
        double top = Nabl.Teams.SelectMany(t => t.Roster).Select(x => (double)x.CurrentAbility).DefaultIfEmpty(0).Average();
        if (top <= 0) return;
        var stranded = freeAgents.Where(p => p.Age(date) < ContractMarket.FadingStarAge && p.CurrentAbility >= top - StrandedReach
                && p.DraftRightsTeamId == null)
            .Distinct().OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        if (stranded.Count == 0) return;
        var clubs = Competitions.Where(c => c.Clubs.Count > 0 && c.Profile.Kind == CompetitionKind.Domestic)
            .SelectMany(c => c.Clubs.Where(t => t.Id != ManagedClubId && t.Id != HumanClubId).Select(t => (comp: c, team: t)))
            .OrderByDescending(x => Strength(x.team)).ThenBy(x => x.team.Id).ToList();
        var taken = new Dictionary<int, int>();
        foreach (var p in stranded)
        {
            foreach (var (comp, team) in clubs)
            {
                if (taken.GetValueOrDefault(team.Id) >= StrandedPerClub || team.Roster.Count >= RosterMaximum) continue;
                if (p.Age(date) < comp.Profile.MinAge) continue;
                var club = ClubOf(comp, team);
                var locals = LocalsOf(comp.Profile, club);
                if (!locals.Contains(p.Nationality) && team.Roster.Count(x => !locals.Contains(x.Nationality)) >= comp.Profile.ForeignLimit) continue;
                long wage = Salary(p, comp.Profile, date);
                if (UsaPyramid.IsPyramid(comp.Key) ? LadderFloor(p, comp.Profile, date).Floor > wage : HomeFloor(p, date) > 0) continue;
                int eighth = team.Roster.Select(x => x.CurrentAbility).OrderByDescending(x => x).Skip(DirectorSlot).DefaultIfEmpty(0).First();
                if (p.CurrentAbility < eighth) continue;
                freeAgents.RemoveAll(x => x == p);
                p.TeamId = team.Id;
                p.Contract = NewContract(p, comp.Profile, p.Age(date) >= StrandedOneYearAge ? 1 : 2, date, newYear);
                team.Roster.Add(p);
                SignedAbroad.Add((p, team));
                StrandedSigned.Add((p, team));
                taken[team.Id] = taken.GetValueOrDefault(team.Id) + 1;
                break;
            }
        }
    }

    /// <summary>Whole summer in one go (no NABL market in between): used by tests and tools that only need the world to roll on.</summary>
    public void Rollover(int newYear, GameSimulator sim)
    {
        var pool = new List<Player>();
        BeginSummer(newYear, sim, pool);
        EndSummer(newYear, sim, pool);
        foreach (var p in pool) { p.TeamId = null; Nabl.FreeAgents.Add(p); }
    }

    /// <summary>
    /// Each league's home level: its mean ability when the world was made (saved). Careers from before it was kept
    /// take the level the league has on first use, so nothing jumps.
    /// </summary>
    public Dictionary<string, double> Levels { get; } = new();

    /// <summary>Run 461 (world setup part 2, `danny-world-setup-fm-dec5`): the leagues the coach left out when the career
    /// began (saved as optional meta <c>left_out</c>; older saves: none). Read only by the words that describe the world.</summary>
    public List<string> LeftOut { get; } = new();

    /// <summary>Run 461: a league a new career may leave out: a league abroad that sends no club to a continental cup. The
    /// USA pyramid (promotion and relegation), the cups and the leagues that feed them stay, so nothing else is built
    /// differently. </summary>
    public static bool CanLeaveOut(CompetitionProfile p) =>
        p.Kind == CompetitionKind.Domestic && !UsaPyramid.IsPyramid(p.Key) && p.Clubs.Length + p.More.Length > 0
        && !Hardwood.Core.World.Competitions.Current.Any(c => c.Kind == CompetitionKind.Continental && c.Entrants.Any(e => e.LeagueKey == p.Key));

    /// <summary>Run 461: take leagues out of a world just built: their clubs and players are gone. Called once, after the
    /// whole world (and its first season) is drawn, so every stream draws what it drew before and the rest of the world is
    /// the same. A league that <see cref="CanLeaveOut"/> refuses, or the one <paramref name="keepTeam"/> plays in, stays.</summary>
    public void LeaveOut(IEnumerable<string> keys, int? keepTeam = null)
    {
        var drop = keys.ToHashSet();
        foreach (var c in Competitions.Where(c => drop.Contains(c.Key) && CanLeaveOut(c.Profile)
                     && (keepTeam is not int k || c.Clubs.All(t => t.Id != k))).ToList())
        {
            Competitions.Remove(c);
            Levels.Remove(c.Key);
            LeftOut.Add(c.Key);
        }
        Index();
    }

    /// <summary>How far to lean this summer's signings: a multiple of the gap between the league's home level and where it has drifted.</summary>
    private int AnchorCorrection(WorldCompetition c)
    {
        // The league as it stood before the summer's departures (counting them in): the players left behind are the
        // better ones, so measuring them alone would read a drained league as healthy.
        var cas = c.Clubs.SelectMany(t => t.Roster.Select(p => (double)p.CurrentAbility)
            .Concat(Departed.TryGetValue(t.Id, out var d) ? d.Select(x => (double)x.Ca) : Enumerable.Empty<double>())).ToList();
        if (cas.Count == 0) return 0;
        double now = cas.Average();
        if (!Levels.TryGetValue(c.Key, out var home)) Levels[c.Key] = home = Math.Round(now, 1);
        double gap = home - now;
        return (int)Math.Round(Math.Clamp(gap * 3.0, -12, 20));
    }

    /// <summary>H339 (run 386): the roster place your sporting director signs for (0-based: the eighth man, the end of a rotation).</summary>
    public const int DirectorSlot = 7;

    /// <summary>The ability a club expects for its next roster spot: its league's slot table, shifted by how strong the club is.</summary>
    private static int ExpectedCa(CompetitionProfile profile, Team team, int slot)
    {
        double quality = team.Roster.Count >= 5 ? Strength(team) - (SlotCa.Take(8).Zip(new[] { .18, .16, .14, .13, .12, .10, .09, .08 }, (c, w) => c * w).Sum() + profile.StrengthOffset) : 0;
        return (int)Math.Round(SlotCa[Math.Min(slot, SlotCa.Length - 1)] + profile.StrengthOffset + Math.Clamp(quality, -15, 15));
    }

    /// <summary>K53 (run 445): how far above (or below) its league's level a real club's summer signings aim, in strength points:
    /// <see cref="StandingHold"/> × its real <see cref="ClubSeed.Standing"/>. 0 = as before (the standing only shaped day one).</summary>
    public static double StandingHold { get; set; } = 1.5;
    /// <summary>K53: how much of a real club's shortfall below its own level one signing makes up, past <see cref="GiantSlack"/>.</summary>
    public static double GiantPull { get; set; } = 1.0;
    public const double GiantSlack = 2;
    public const int GiantPullCap = 10;

    private static double StandingLift(ClubSeed club) => StandingHold * club.Standing;

    /// <summary>K53 (run 445): in a league of real clubs, day one's roster quality is mostly the club's real standing
    /// (× <see cref="DayOneStanding"/>) and less the luck of the draw (× <see cref="DayOneLuck"/>), so Real Madrid open
    /// as Real Madrid. The draw is the same one, so nothing else in the stream moves. Made-up leagues keep the old rule.</summary>
    public static double DayOneStanding { get; set; } = 2.4;
    public static double DayOneLuck { get; set; } = 0.5;

    private static double DayOneQuality(double luck, ClubSeed club, CompetitionProfile profile) =>
        profile.Clubs.Any(c => c.Standing != 0) ? luck * DayOneLuck + club.Standing * DayOneStanding : luck + club.Standing;

    /// <summary>K53 (run 445): a club's real standing in its league (0 for a made-up club, or a club outside the world's leagues).</summary>
    public int StandingOf(Team team) =>
        Competitions.FirstOrDefault(c => c.Clubs.Contains(team)) is { } comp ? ClubOf(comp, team).Standing : 0;

    internal static ClubSeed ClubOf(WorldCompetition comp, Team team) =>
        comp.Profile.Clubs.Concat(comp.Profile.More).FirstOrDefault(c => c.Abbr == team.Abbreviation) ?? new ClubSeed(team.City, team.Name, team.Abbreviation);

    internal static string[] LocalsOf(CompetitionProfile profile, ClubSeed club) =>
        profile.LocalNationalities.Length > 0 ? profile.LocalNationalities : new[] { club.Country ?? "" };

    private double Mpg(int playerId)
    {
        int g = 0; double min = 0;
        foreach (var c in Playing)
            if (c.Season.Stats.TryGetValue(playerId, out var st)) { g += st.G; min += st.Min; }
        return g == 0 ? 0 : min / g;
    }
}
