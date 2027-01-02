using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Portraits;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 367: a number tile on the Player page; the ability tile also has a bar out of 200 (<paramref name="Fill"/>, with a mark at his potential).</summary>
public sealed record PlayerTile(string Key, string Value, IBrush ValueFg, string Note, IBrush NoteFg, string Tip = "", double Fill = -1, double Mark = -1)
{
    /// <summary>Run 613: a link at the tile's foot (Fitness opens the Injury risk tab).</summary>
    public string Link { get; init; } = "";
    public IRelayCommand? Go { get; init; }
    public bool HasLink => Go != null;
    public bool HasBar => Fill >= 0;
}

/// <summary>Run 367: a labelled bar (strengths out of 20, how he plays out of 100).</summary>
public sealed record PlayerBar(string Label, double Fill, IBrush Bar, string Value, string Tip);

/// <summary>Run 367: one season's ability as a column.</summary>
public sealed record AbilityColumn(string Season, int Value, double Height, IBrush Bar, string Tip);

/// <summary>
/// Run 367 (queue item 15, `danny-staff-player-mockup-approved-dec5`): the Player page as drawn. The header with his traits and two
/// buttons, the card, six tiles, four tabs, the 36 attributes in the five rating tiers, strengths as bars and ability by season.
/// </summary>
public sealed partial class PlayerViewModel
{
    public const int AttributesTab = 0, SeasonTab = 1, CareerTab = 2, MoodTab = 3, RiskTab = 4;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Tabs), nameof(IsAttributes), nameof(IsSeason), nameof(IsCareer), nameof(IsMood), nameof(IsRisk))] private int _tab;
    public bool IsAttributes => Tab == AttributesTab;
    public bool IsSeason => Tab == SeasonTab;
    public bool IsCareer => Tab == CareerTab;
    public bool IsMood => Tab == MoodTab;
    public bool IsRisk => Tab == RiskTab && HasRisk;
    /// <summary>A college player has a scholarship, not a contract.</summary>
    public bool InCollegeNow => Session.ClassYearOf(Player) != null;
    public string ContractWord => InCollegeNow ? "Scholarship" : "Contract";
    public IReadOnlyList<ViewTab> Tabs => new[] { "Attributes", "This season", "Career", $"{ContractWord} & mood" }.Concat(HasRisk ? new[] { "Injury risk" } : Array.Empty<string>())
        .Select((label, i) => new ViewTab(label, i == Tab, new RelayCommand(() => Tab = i))).ToList();
    [RelayCommand] private void ShowContract() => Tab = MoodTab;

    public IReadOnlyList<string> Traits { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<PlayerTile> Tiles { get; private set; } = Array.Empty<PlayerTile>();
    public IReadOnlyList<CardGroup> Groups { get; private set; } = Array.Empty<CardGroup>();
    public string ScoutNote { get; private set; } = "";
    public IReadOnlyList<PlayerBar> Strengths { get; private set; } = Array.Empty<PlayerBar>();
    public IReadOnlyList<PlayerBar> Style { get; private set; } = Array.Empty<PlayerBar>();
    public IReadOnlyList<AbilityColumn> AbilityColumns { get; private set; } = Array.Empty<AbilityColumn>();
    public string AbilityNote { get; private set; } = "";
    public IReadOnlyList<PlayerTile> SeasonTiles { get; private set; } = Array.Empty<PlayerTile>();
    public IReadOnlyList<CardFact> ContractFacts { get; private set; } = Array.Empty<CardFact>();
    public IReadOnlyList<FactorRow> MoodFactors { get; private set; } = Array.Empty<FactorRow>();
    public string MoodHead { get; private set; } = "";
    public string MoodNote { get; private set; } = "";
    public bool HasSeasons => Seasons.Count > 0;
    public bool NoSeasons => !HasSeasons;
    public string TalkReason => Session.Employed ? "He isn't your player" : "You aren't coaching a club";

    /// <summary>The mock-up's short attribute names, in the order of <see cref="Attr"/>.</summary>
    private static readonly string[] ShortNames =
    {
        "Close shot", "Layup", "Dunk", "Mid-range", "Three-point", "Free throw", "Shot creation", "Catch & shoot",
        "Ball handling", "Passing", "Court vision", "P&R handler", "Post moves",
        "Perimeter D", "Interior D", "Help D", "Steal", "Block", "Def. rebound", "Off. rebound",
        "Basketball IQ", "Decisions", "Composure", "Work rate", "Leadership", "Teamwork", "Discipline", "Off-ball",
        "Speed", "Acceleration", "Strength", "Vertical", "Stamina", "Agility", "Nat. fitness", "Durability",
    };

    internal static string ShortName(Attr a) => ShortNames[(int)a];

    private void FillDrawn(Player p, double k, CareerTotals? career)
    {
        var s = Session;
        Traits = Unicorns.Of(p) is { } gift ? CollectorCard.Badges(p, k).Prepend(Unicorns.Label(gift)).ToList() : CollectorCard.Badges(p, k);   // D99 (run 563)
        Groups = Enum.GetValues<AttrGroup>().Select(g => new CardGroup(g == AttrGroup.Defense ? "DEFENCE" : g.ToString().ToUpperInvariant(),
            AttrInfo.All.Where(a => AttrInfo.GroupOf(a) == g).Select(a =>
            {
                var r = Scouting.Attribute(p, a, k);
                return new CardAttr { Label = ShortNames[(int)a], Value = (int)Math.Round(r.Mid), Text = r.ToString() };
            }).ToList())).ToList();
        ScoutNote = "· out of 20";
        Strengths = CollectorCard.Areas.Select(x => (x.Name, V: x.Attrs.Average(a => Scouting.Attribute(p, a, k).Mid))).OrderByDescending(x => x.V)
            .Select(x => new PlayerBar(x.Name, x.V * 5, Drawn.B(RatingTiers.Bar((int)x.V)), $"{x.V:0.#}", $"{x.Name}: {x.V:0.0} of 20 · {RatingTiers.Word((int)x.V)}")).ToList();
        var t = p.Tendencies;
        Style = new (string Label, int V)[] { ("Three-pointers", t.ThreePointRate), ("Drives", t.DriveRate), ("Post-ups", t.PostUpRate), ("Isolation", t.IsolationRate), ("Passes first", t.PassFirst), ("Crashes glass", t.CrashGlass) }
            .Select(x => new PlayerBar(x.Label, x.V, Drawn.Bar, x.V.ToString(), $"{x.Label}: {x.V} of 100, how often he looks for it")).ToList();

        var kept = s.AbilityBySeason(p).TakeLast(8).ToList();
        bool done = s.League.Retired.Contains(p);
        if (done && kept.Count > 1) kept.RemoveAt(kept.Count - 1);   // his last season, not this one
        int low = Math.Max(0, kept.Min(x => x.Ability) - 20), high = Math.Max(low + 40, kept.Max(x => x.Ability));
        AbilityColumns = kept.Select((x, i) => new AbilityColumn(done && kept.Count == 1 ? "Final" : $"{x.Season % 100:00}-{(x.Season + 1) % 100:00}", x.Ability, 80.0 * (x.Ability - low) / (high - low),
            i == kept.Count - 1 ? Drawn.B("#5FD08A") : Drawn.B("#4A7BD1"), i == kept.Count - 1 && !done ? $"Ability {x.Ability} of 200 now" : $"Ability {x.Ability} of 200 at the end of the season")).ToList();
        AbilityNote = kept.Count > 1 || done ? "" : "Adds a column after each season in the NBA or with you";

        var mood = FillMood(p);
        FillRisk(p);
        Tiles = BuildTiles(p, k, mood);
        SeasonTiles = BuildSeason(p, career);
        ContractFacts = BuildContract(p);
    }

    /// <summary>The factors behind his mood (your players only, as on the Squad page); returns the strongest one, short.</summary>
    private (string Text, bool Up)? FillMood(Player p)
    {
        var s = Session;
        MoodFactors = Array.Empty<FactorRow>(); MoodNote = "";
        if (p.TeamId == null) { MoodHead = "No club"; MoodNote = "His mood counts once he is with a club."; return null; }
        MoodHead = $"{PeopleEngine.Mood(p.Morale)} · {PeopleEngine.MoraleShown(p.Morale)} of 100";
        if (!s.Employed || p.TeamId != s.HumanTeam.Id) { MoodNote = "Only his own coach knows why."; return null; }
        var rec = s.MyRecord;
        MoodFactors = PeopleEngine.Factors(p, s.HumanTeam, rec.Games > 0 ? rec.WinPct : 0.5, s.MoodStats(p), s.League.Finance, s.Today, s.HumanLeague?.Profile.SalaryScale ?? 1, s.InCollege)
            .OrderByDescending(x => Math.Abs(x.effect)).Select(x => new FactorRow { Reason = x.reason, Effect = x.effect }).ToList();
        if (MoodFactors.Count == 0) { MoodNote = "Nothing is moving his mood right now."; return null; }
        return (MoodFactors[0].Reason.Split(" (")[0].ToLowerInvariant(), MoodFactors[0].Positive);
    }

    /// <summary>A man with no club: retired (out of the pros if he left young, as College → Your pros says it), a free agent, or a
    /// recruit or draft prospect who hasn't had one yet.</summary>
    private string ClubLess(Player p) => Session.League.Retired.Contains(p) ? (p.Age(Session.Today) >= 28 ? "Retired" : "Out of pro basketball")
        : Session.League.FreeAgents.Contains(p) ? "Free agent" : "No club yet";

    private bool WantsOut(Player p) => p.TradeRequested && !InCollegeProgram(Session, p);

    private List<PlayerTile> BuildTiles(Player p, double k, (string Text, bool Up)? why)
    {
        var s = Session; int age = p.Age(s.Today);
        string born = $"Born {p.BirthDate:MMM d, yyyy}";
        // H187 (runs 176 and 189): after graduation day the tile reads next season's class, as Home and the card do.
        var next = NextSeasonClass(s, p);
        var first = next is { } nx ? new PlayerTile("CLASS", nx.Short, Drawn.Ink, nx.Final ? $"final season next · age {age}" : $"{nx.Long.ToLowerInvariant()} next season · age {age}", Drawn.Muted, born)
            : s.ClassYearOf(p) is { } cls ? new PlayerTile("CLASS", cls.Short, Drawn.Ink, cls.Final ? $"final season · age {age}" : $"{cls.Long.ToLowerInvariant()} · age {age}", Drawn.Muted, born)
            : new PlayerTile("AGE", age.ToString(), Drawn.Ink, age <= 23 ? "young" : age <= 30 ? "prime years" : "veteran", Drawn.Muted, born);

        string ca = Scouting.Ability(p, k).ToString(), pa = PotentialText(s, p, k);
        var tier = PortraitTiers.Body(p.CurrentAbility);
        string ability = ca == pa ? "at his peak · of 200" : $"potential {pa} · of 200", summer = "";
        // K110 B (run 581): what he has gained since the season began.
        int grown = GameSession.GrownThisSeason(p);
        if (grown > 0)
        {
            ability = $"potential {pa} · +{grown} this season";
            summer = $"\nUp {grown} since the season began. Players grow month by month, November to July.";
        }
        // CP2 (run 131): your college players' growth still to come this year, at their minutes, with what your program adds.
        if (s.InCollege && p.TeamId == s.HumanTeam.Id && s.ClassYearOf(p) is { Final: false })
        {
            var (change, fromProgram) = s.Projection(p);
            double mpg = s.World.College!.SeasonMpg(s.HumanTeam, p, s.GrowthSummer);
            string ahead = Math.Abs(change) < 0.5 ? "steady" : $"{change:+0;-0} to come";
            ability = $"potential {pa} · {(grown > 0 ? $"+{grown} so far, {ahead}" : ahead)}";
            summer += $"\nStill to come by July 1, {s.GrowthSummer.Year}, before luck: {change:+0.0;-0.0;0} at {mpg:0} minutes a game; your program's share of the year {Math.Round(fromProgram, 1) + 0.0:+0.0;-0.0;0}.";
        }

        PlayerTile contract;
        if (p.Contract is { } c)
        {
            var bits = new List<string> { c.Years <= 0 ? "expiring" : $"{c.Years} season{(c.Years == 1 ? "" : "s")}" };
            if (c.TeamOption) bits.Add("team option");
            if (c.RelegationRelease) bits.Add("relegation release");   // K1 (run 111)
            contract = new("CONTRACT", Money(c.Salary), Drawn.Ink, string.Join(" · ", bits), c.Years <= 0 ? Drawn.Amber : Drawn.Muted, "His wage a season, and the seasons left");
        }
        // CS3 (run 127): a college player isn't a free agent; he's on a scholarship (or walks on) until he turns pro.
        else if (InCollegeNow) contract = s.World.College!.WalkOnIds.Contains(p.Id) ? new("ROSTER SPOT", "Walk-on", Drawn.Ink, "no scholarship", Drawn.Muted) : new("ROSTER SPOT", "1 of 13", Drawn.Ink, "on scholarship", Drawn.Muted);
        else contract = new("CONTRACT", "None", Drawn.Amber, p.TeamId == null ? ClubLess(p).ToLowerInvariant() : "no deal", Drawn.Amber);

        var moodFg = WantsOut(p) || p.Morale < 35 ? Drawn.Red : p.Morale < 50 ? Drawn.Amber : Drawn.Green;
        var moodTile = p.TeamId == null ? new PlayerTile("MOOD", "–", Drawn.Muted, "no club", Drawn.Muted)
            : new PlayerTile("MOOD", PeopleEngine.Mood(p.Morale), moodFg, $"{PeopleEngine.MoraleShown(p.Morale)} / 100" + (WantsOut(p) ? " · has asked to leave" : why is { } w ? $" · {(w.Up ? "▲" : "▼")} {w.Text}" : ""),
                WantsOut(p) || why is { Up: false } ? Drawn.Red : why != null ? Drawn.Green : Drawn.Muted, "Every reason is on the last tab");

        string past = p.InjuryHistory.Count == 0 ? "no injury history" : $"{p.InjuryHistory.Count} past injur{(p.InjuryHistory.Count == 1 ? "y" : "ies")}";
        var fit = p.Injury is { } inj && inj.IsOut(s.Today) ? new PlayerTile("FITNESS", $"Out {inj.DaysOut(s.Today)}d", Drawn.Red, $"{inj.Name}, back {inj.BackOn(s.Today)}", Drawn.Red, past)
            : p.IsIneligible(s.Today) ? new PlayerTile("FITNESS", "Can't play", Drawn.Red, $"grades, until {p.IneligibleUntil:MMM d}", Drawn.Red, past)
            : new PlayerTile("FITNESS", "Healthy", Drawn.Green, past, Drawn.Muted, p.InjuryHistory.Count == 0 ? "" : string.Join("\n", p.InjuryHistory.TakeLast(5).Select(i => $"{i.Occurred:MMM yyyy}: {i.Name}")));
        if (HasRisk) fit = fit with { Link = $"Risk{(p.Injury is { } out1 && out1.IsOut(s.Today) ? " when back" : "")}: {RiskWord.ToLowerInvariant()} ›", Go = new RelayCommand(() => Tab = RiskTab) };
        return new()
        {
            first,
            new("HEIGHT", PlayerRow.FormatHeight(p.HeightCm), Drawn.Ink, $"{PlayerRow.FormatHeight(p.WingspanCm)} wingspan", Drawn.Muted, $"{p.HeightCm} cm · wingspan {p.WingspanCm} cm · {p.WeightKg} kg"),
            new("ABILITY", ca, Drawn.B(PortraitTiers.NumberInk(tier)), ability, Drawn.Muted, $"Ability {ca} ({tier.Name}) of potential {pa}, out of 200{summer}", p.CurrentAbility / 2.0, p.PotentialAbility / 2.0) ,
            contract, moodTile, fit,
        };
    }

    /// <summary>This season's line in his own competition (the NBA's box scores, college's or his league's lines).</summary>
    private List<PlayerTile> BuildSeason(Player p, CareerTotals? career)
    {
        var s = Session;
        int g = 0; double min = 0, pts = 0, reb = 0, ast = 0;
        // Everyone at his position in the same competition on 20 or more minutes, to say what his points are worth.
        var peers = new List<double>(); string where = "";
        void Peers(IEnumerable<Team> clubs, Func<int, (int G, double Min, double Pts)?> line, string name)
        {
            where = name;
            foreach (var x in clubs.SelectMany(c => c.Roster).Where(x => x.PrimaryPosition == p.PrimaryPosition))
                if (line(x.Id) is { G: >= 3 } l && l.Min / l.G >= 20) peers.Add(l.Pts / l.G);
        }
        if (s.Stats.TryGetValue(p.Id, out var cur) && cur.Games > 0)
        {
            (g, min, pts, reb, ast) = (cur.Games, cur.Minutes, cur.Points, cur.Rpg * cur.Games, cur.Assists);
            Peers(s.League.Teams, id => s.Stats.TryGetValue(id, out var x) ? (x.Games, x.Minutes, x.Points) : null, Hardwood.Core.Names.Brand.Top);
        }
        else
        {
            foreach (var stats in s.World.Playing.Select(c => c.Season.Stats).Append(s.World.College?.Season.Stats ?? new()))
                if (stats.TryGetValue(p.Id, out var l)) { g += l.G; min += l.Min; pts += l.Pts; reb += l.Reb; ast += l.Ast; }
            if (s.World.College is { } cw && cw.Season.Stats.ContainsKey(p.Id))
                Peers(cw.Programs, id => cw.Season.Stats.TryGetValue(id, out var x) ? (x.G, x.Min, x.Pts) : null, "college");
            else if (p.TeamId is { } tid && s.FindTeam(tid) is { } club && s.World.LeagueOf(club) is { } comp)
                Peers(comp.Clubs, id => comp.Season.Stats.TryGetValue(id, out var x) ? (x.G, x.Min, x.Pts) : null, comp.Profile.Name);
        }
        string all = career is { Games: > 0 } && Hardwood.Core.RealWorld.RealCareers.GamesKnown(p.Name, career) ? $"NBA career: {career.Games:N0} games" + (Hardwood.Core.RealWorld.RealCareers.PpgKnown(p.Name, career) ? $", {career.Ppg:0.0} ppg" : "") : "";
        if (g == 0)
            return new() { new("POINTS", "–", Drawn.Muted, "no games yet", Drawn.Muted), new("REBOUNDS", "–", Drawn.Muted, "no games yet", Drawn.Muted), new("ASSISTS", "–", Drawn.Muted, "no games yet", Drawn.Muted), new("GAMES", "0", Drawn.Ink, all, Drawn.Muted) };
        double ppg = pts / g;
        bool compare = peers.Count >= 10 && min / g >= 20;
        double avg = compare ? peers.Average() : 0;
        return new()
        {
            new("POINTS", $"{ppg:0.0}", Drawn.Ink, compare ? $"{(ppg >= avg ? "▲" : "▼")} {p.PrimaryPosition} average {avg:0.0}" : "per game", !compare ? Drawn.Muted : ppg >= avg ? Drawn.Green : Drawn.Red,
                compare ? $"The average {p.PrimaryPosition} on 20 or more minutes a game ({where})" : ""),
            new("REBOUNDS", $"{reb / g:0.0}", Drawn.Ink, "per game", Drawn.Muted),
            new("ASSISTS", $"{ast / g:0.0}", Drawn.Ink, "per game", Drawn.Muted),
            new("GAMES", g.ToString(), Drawn.Ink, $"{min / g:0} minutes a game" + (all.Length > 0 ? $" · {all}" : ""), Drawn.Muted),
        };
    }

    private List<CardFact> BuildContract(Player p)
    {
        const string ink = "#E8EBF0", amber = "#F0C56A";
        if (p.Contract is { } c)
            return new()
            {
                new("WAGE", $"{Money(c.Salary)} a season", ink),
                new("SEASONS LEFT", c.Years <= 0 ? "Expiring" : c.Years.ToString(), c.Years <= 0 ? amber : ink),
                new("TEAM OPTION", c.TeamOption ? "Yes" : "No", ink, "The club can choose to keep him for one more season"),
                new("RELEGATION RELEASE", c.RelegationRelease ? "Yes" : "No", ink, "He may leave if the club goes down"),
            };
        if (InCollegeNow)
            return new() { new("ROSTER SPOT", Session.World.College!.WalkOnIds.Contains(p.Id) ? "Walk-on" : "Scholarship", ink, "College players are paid nothing; they turn pro after their final season") };
        return new() { new("CONTRACT", "None", amber) };
    }
}
