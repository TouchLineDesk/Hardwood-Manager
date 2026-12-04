using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

public sealed class AttrCell
{
    public required string Name { get; init; }
    public int Value { get; init; }
    public string Text { get; init; } = "";
    public string Color => Value >= 16 ? "#3FB950" : Value >= 13 ? "#A3D977" : Value >= 10 ? "#E6EAF0" : Value >= 7 ? "#D29922" : "#F85149";
}

public sealed class AttrGroupVm
{
    public required string Name { get; init; }
    public List<AttrCell> Cells { get; init; } = new();
    public string Average { get; init; } = "";
}

public sealed class SeasonLine
{
    public required string Season { get; init; }
    public required string Team { get; init; }
    public int GP { get; init; }
    public double MPG { get; init; }
    public double PPG { get; init; }
    public double RPG { get; init; }
    public double APG { get; init; }
    public string FG { get; init; } = "";
    public string TP { get; init; } = "";
    public string FT { get; init; } = "";
}

public sealed partial class PlayerViewModel : PageViewModel
{
    public Player Player { get; }
    public override string Title => Player.Name;

    /// <summary>H76 (run 97); Danny, Nov 22: no college transfers, so a college player never shows as wanting out.</summary>
    private static bool InCollegeProgram(Hardwood.Core.Season.GameSession s, Player p) => p.TeamId is { } id && s.FindTeam(id) is { } t && s.IsCollegeProgram(t);

    public PlayerViewModel(MainViewModel shell, Player player) : base(shell)
    {
        Player = player;
        Refresh();
    }

    public string Name => Player.Name;
    public Hardwood.Core.Model.Team? TeamObj => Player.TeamId is { } id ? Session.FindTeam(id)! : null;
    public double Knowledge => Core.Season.Scouting.Knowledge(Session.HumanTeam, Player);
    /// <summary>The card's foot. Run 275: null for everyone, since the card's PA badge now shows the potential (a college player's
    /// range, CP3) and the foot says how much room he has left; run 132's "POT 75-93" foot repeated it.</summary>
    public string? CardFooter => null;
    public string TierLine { get; private set; } = "";
    public string Headline { get; private set; } = "";
    public string Bio { get; private set; } = "";
    /// <summary>Run 280 (Danny's -flags): his nationality, shown with its flag in the header.</summary>
    public string Nationality { get; private set; } = "";
    public string Contract { get; private set; } = "";
    public string InjuryText { get; private set; } = "";
    public string MoodText { get; private set; } = "";
    public string Tendencies { get; private set; } = "";
    public string Honours { get; private set; } = "";
    /// <summary>Slice 11 (run 202): where a college player came from, and the stories told about him ("2026-27 · The freshman phenom").</summary>
    public string Story { get; private set; } = "";
    /// <summary>W7b (run 253): his personalities, once your staff know him ("Personality: Loyal: gives his club …"); empty otherwise.</summary>
    public string PersonalityText { get; private set; } = "";
    public List<AttrGroupVm> Groups { get; private set; } = new();
    /// <summary>Roadmap 1: the broadcast stat strip (age, size, ability, money, health, mood, this season).</summary>
    public List<Hardwood.Desktop.Controls.Chip> Chips { get; private set; } = new();
    /// <summary>His club's colour (the default accent for a free agent), for the header glow and chip edges.</summary>
    public Avalonia.Media.Color Accent => TeamObj is { } t ? ThemeService.AccentFor(t) : ThemeService.DefaultAccent;
    public string Hint { get; private set; } = "";
    public double[] RadarValues { get; private set; } = Array.Empty<double>();
    public int[] ZoneAttempts { get; private set; } = new int[5];
    public int[] ZoneMakes { get; private set; } = new int[5];
    public IReadOnlyList<Hardwood.Desktop.Controls.LineSeries> Trend { get; private set; } = Array.Empty<Hardwood.Desktop.Controls.LineSeries>();
    public string[] TrendLabels { get; private set; } = Array.Empty<string>();
    public bool HasTrend => TrendLabels.Length >= 2;
    public bool HasShots => ZoneAttempts.Sum() > 0;
    public string[] RadarLabels { get; } = { "Inside", "Mid-range", "Three", "Playmaking", "Perimeter D", "Interior D", "Rebounding", "Athleticism" };
    public ObservableCollection<SeasonLine> Seasons { get; } = new();

    [RelayCommand] public void Back() => Shell.GoBack();

    /// <summary>Your own player: open the Squad page with him selected, ready to talk (roadmap 1; it used to be a text hint).</summary>
    public bool CanTalk => TeamObj != null && TeamObj == Session.HumanTeam;
    [RelayCommand]
    public void TalkToHim()
    {
        var player = Player;
        // N1b review (run 325): talks are the club's; from a profile opened on the nation's pages, go back to the club first.
        if (Shell.NationActive) Shell.SetNationActive(false);
        Shell.Navigate("Squad");
        if (Shell.CurrentPage is SquadViewModel squad)
            squad.Selected = squad.Players.FirstOrDefault(r => r.Player == player) ?? squad.Selected;
    }
    /// <summary>His club (opens its team page), or null for a free agent.</summary>
    public Hardwood.Core.Model.Team? Club => Player.TeamId is { } id ? Session.FindTeam(id) : null;

    public override void Refresh()
    {
        var p = Player; var s = Session;
        // H160 (run 155): a college program's Top 25 rank goes before its name here ("#3 Duke Blue Devils"), not onto the
        // "Open team page" link, where it read "Duke Blue Devils #3 Open team page".
        var team = p.TeamId is { } id && s.FindTeam(id) is { } club ? Hardwood.Desktop.Controls.CollegeRank.Prefix(club, club.FullName) : "Free agent";
        Headline = $"{p.PrimaryPosition}{(p.SecondaryPosition is { } sp ? "/" + sp : "")} · {team}";
        // The collector card (D58 B) has no tier label, so the header names his skills instead of a card tier.
        TierLine = string.Join(" · ", CollectorCard.Badges(p, Scouting.Knowledge(s.HumanTeam, p))) + "  ·  click his card to flip it";
        Nationality = p.Nationality;
        double k = Scouting.Knowledge(s.HumanTeam, p);
        // CS3 (run 127): a college player's class year leads his line ("Senior · age 21 …").
        // H187 (run 189): after graduation day the line reads next season's class, as the card and the Class chip do.
        var nx = NextSeasonClass(s, p);
        var cy = nx ?? s.ClassYearOf(p);
        Bio = (cy is { } y ? $"{y.Long}{(nx != null ? " next season" : "")}{(y.Final ? (nx != null ? " (his final season)" : " (final season: turns pro next summer)") : "")} · " : "") + $"Age {p.Age(s.Today)} ({p.BirthDate:MMM d, yyyy}) · {PlayerRow.FormatHeight(p.HeightCm)} ({p.HeightCm} cm) · {p.WingspanCm} cm wingspan · {p.WeightKg} kg · Ability {Scouting.Ability(p, k)} / potential {PotentialText(s, p, k)}" + (k >= 0.999 ? $" · Overall {p.Overall:F1}" : $" · scouting knowledge {k * 100:F0}%");
        Contract = p.Contract is { } c ? $"${c.Salary / 1e6:F2}M per year, {(c.Years <= 0 ? "expiring" : $"{c.Years} season{(c.Years == 1 ? "" : "s")} remaining")}{(c.TeamOption ? ", team option" : "")}" : "No contract";
        InjuryText = p.Injury is { } inj && inj.IsOut(s.Today)
            ? $"{inj.Name} ({inj.Severity}) · out {inj.DaysOut(s.Today)} more days, back {inj.ReturnDate:MMM d}"
            : p.InjuryHistory.Count > 0 ? $"Healthy · {p.InjuryHistory.Count} past injur{(p.InjuryHistory.Count == 1 ? "y" : "ies")}" : "Healthy";
        MoodText = p.TeamId == null ? "" : $"Mood: {Hardwood.Core.People.PeopleEngine.Mood(p.Morale)}" + (p.TradeRequested && !InCollegeProgram(s, p) ? " · has asked to be traded" : "")
            ;
        Chips = BuildChips(p, k);
        Hint = "";
        var career = s.League.Careers.GetValueOrDefault(p.Id);
        var hall = s.League.HallOfFame.FirstOrDefault(h => h.PlayerId == p.Id);
        var retiredBy = s.League.Teams.Where(x => x.RetiredNumbers.Contains(p.Id)).Select(x => x.FullName).ToList();
        var bits = new List<string>();
        if (p.RookieSeason is { } rs) bits.Add($"Rookie season {rs}-{(rs + 1) % 100:00}");
        if (career != null)
        {
            bits.Add($"Career: {career.Seasons} seasons, {career.Games} games, {career.Points:N0} pts ({career.Ppg:F1} ppg)");
            var h = new[] { (career.Mvps, "MVP"), (career.Titles, "title"), (career.FinalsMvps, "Finals MVP"), (career.AllLeague, "All-League"), (career.AllStars, "All-Star"), (career.Dpoys, "DPOY"), (career.Roys, "ROY"), (career.SixthMen, "Sixth Man") }
                .Where(x => x.Item1 > 0).Select(x => $"{x.Item1}× {x.Item2}").ToList();
            if (h.Count > 0) bits.Add(string.Join(", ", h));
        }
        // CS5 (run 135): college honours, on a college player's page and on a graduate's for the rest of his career.
        if (s.World.College?.HonoursOf(p.Id) is { Count: > 0 } college)
            bits.Add(string.Join(" · ", college));
        if (hall != null) bits.Add($"Hall of Fame ({hall.Year})");
        if (retiredBy.Count > 0) bits.Add($"Number retired by {string.Join(", ", retiredBy)}");
        Honours = bits.Count == 0 ? "" : string.Join(" · ", bits);
        var story = new List<string>();
        if (s.LineageLine(p) is { } lineage) story.Add(lineage); // W3 (run 231): a son's father, a father's sons
        if (s.SecondCareerLine(p) is { } after) story.Add(after); // W4 (run 243): a retired player's job now
        if (s.World.College is { } cw)
        {
            if (InCollegeProgram(s, p) && cw.OriginOf(p.Id) is { } origin)
                story.Add(Hardwood.Core.College.PlayerStories.OriginLine(origin, cw.WalkOnIds.Contains(p.Id)));
            foreach (var st in s.StoriesOf(p.Id))
                story.Add($"{st.Year}-{(st.Year + 1) % 100:00} · {st.Title.Split(':')[0]}");
        }
        Story = string.Join("\n", story);
        PersonalityText = PersonalityFor(s, p, k);

        var t = p.Tendencies;
        Tendencies = $"Three-point rate {t.ThreePointRate} · drives {t.DriveRate} · post-ups {t.PostUpRate} · isolation {t.IsolationRate} · pass-first {t.PassFirst} · crash glass {t.CrashGlass}";

        double know = Scouting.Knowledge(s.HumanTeam, p);
        var a = p.Attributes;
        double Avg(params Attr[] xs) => xs.Average(x => know >= 0.999 ? a[x] : Scouting.Attribute(p, x, know).Mid);
        RadarValues = new[]
        {
            Avg(Attr.CloseShot, Attr.Layup, Attr.Dunk), Avg(Attr.MidRange, Attr.ShotCreation), Avg(Attr.ThreePoint, Attr.CatchAndShoot),
            Avg(Attr.BallHandling, Attr.Passing, Attr.CourtVision), Avg(Attr.PerimeterDefense, Attr.Steal), Avg(Attr.InteriorDefense, Attr.Block, Attr.HelpDefense),
            Avg(Attr.DefensiveRebounding, Attr.OffensiveRebounding), Avg(Attr.Speed, Attr.Acceleration, Attr.Vertical, Attr.Strength),
        };
        Groups = Enum.GetValues<AttrGroup>().Select(g => new AttrGroupVm
        {
            Name = g.ToString(),
            Average = Scouting.GroupAverage(p, g, know),
            Cells = AttrInfo.All.Where(a => AttrInfo.GroupOf(a) == g).Select(a =>
            {
                var r = Scouting.Attribute(p, a, know);
                return new AttrCell { Name = Pretty(a), Value = (int)Math.Round(r.Mid), Text = r.ToString() };
            }).ToList(),
        }).ToList();

        Seasons.Clear();
        var all = new List<Core.Season.PlayerSeasonStats>();
        if (s.Save != null) all.AddRange(s.Save.LoadStats().Where(x => x.PlayerId == p.Id && x.Season != s.League.Season));
        if (s.Stats.TryGetValue(p.Id, out var cur)) all.Add(cur);
        var ordered = all.OrderBy(x => x.Season).ToList();
        TrendLabels = ordered.Select(x => $"{x.Season % 100:00}-{(x.Season + 1) % 100:00}").ToArray();
        Trend = new[]
        {
            new Hardwood.Desktop.Controls.LineSeries { Name = "PPG", Values = ordered.Select(x => Math.Round(x.Ppg, 1)).ToArray(), Color = Avalonia.Media.Color.Parse("#F0A33A"), Emphasis = true },
            new Hardwood.Desktop.Controls.LineSeries { Name = "RPG", Values = ordered.Select(x => Math.Round(x.Rpg, 1)).ToArray(), Color = Avalonia.Media.Color.Parse("#58A6FF") },
            new Hardwood.Desktop.Controls.LineSeries { Name = "APG", Values = ordered.Select(x => Math.Round(x.Apg, 1)).ToArray(), Color = Avalonia.Media.Color.Parse("#3FB950") },
        };
        var shotSrc = cur ?? ordered.LastOrDefault();
        ZoneAttempts = shotSrc?.ZoneAttempts ?? new int[5];
        ZoneMakes = shotSrc?.ZoneMakes ?? new int[5];
        foreach (var st in all.OrderByDescending(x => x.Season))
            Seasons.Add(new SeasonLine
            {
                Season = $"{st.Season}-{(st.Season + 1) % 100:00}", Team = s.FindTeam(st.TeamId)!.Abbreviation,
                GP = st.Games, MPG = Math.Round(st.Mpg, 1), PPG = Math.Round(st.Ppg, 1), RPG = Math.Round(st.Rpg, 1), APG = Math.Round(st.Apg, 1),
                FG = st.FGA > 0 ? $"{st.FgPct * 100:F1}%" : "-", TP = st.ThreePA > 0 ? $"{st.ThreePct * 100:F1}%" : "-", FT = st.FTA > 0 ? $"{100.0 * st.FTM / st.FTA:F1}%" : "-",
            });
        OnPropertyChanged(string.Empty);
    }

    private List<Hardwood.Desktop.Controls.Chip> BuildChips(Player p, double k)
    {
        var s = Session;
        var chips = new List<Hardwood.Desktop.Controls.Chip>
        {
            // H187 (run 176): after graduation day (the offseason before July) the chip reads next season's class, as Home does.
            NextSeasonClass(s, p) is { } nx
                ? new("Class", nx.Short, nx.Final ? $"final season next · age {p.Age(s.Today)}" : $"{nx.Long.ToLowerInvariant()} next season · age {p.Age(s.Today)}", nx.Final ? "info" : "")
            : s.ClassYearOf(p) is { } cls
                ? new("Class", cls.Short, cls.Final ? $"final season · age {p.Age(s.Today)}" : $"{cls.Long.ToLowerInvariant()} · age {p.Age(s.Today)}", cls.Final ? "info" : "")
                : new("Age", p.Age(s.Today).ToString(), $"born {p.BirthDate:MMM d, yyyy}"),
            new("Height", PlayerRow.FormatHeight(p.HeightCm), $"{p.HeightCm} cm · {p.WingspanCm} span · {p.WeightKg} kg"),
            new("Ability", Scouting.Ability(p, k).ToString(), k >= 0.999 ? $"overall {p.Overall:F1}" : $"scouted {k * 100:F0}%", "team"),
            s.CollegePotentialOf(p) is { } range
                ? new("Potential", range.ToString(), range.ToString() == Scouting.Ability(p, k).ToString() ? "at his peak" : "", "team")
                : new("Potential", Scouting.Potential(p, k).ToString(), Scouting.Potential(p, k).ToString() == Scouting.Ability(p, k).ToString() ? "at his peak" : "", "team"),
        };
        if (p.Contract is { } c)
            chips.Add(new("Salary", Money(c.Salary), c.Years <= 0 ? "expiring" : $"{c.Years} season{(c.Years == 1 ? "" : "s")} left{(c.TeamOption ? ", team option" : "")}{(c.RelegationRelease ? ", relegation release" : "")}", c.Years <= 0 ? "warn" : ""));   // K1 (run 111)
        // CS3 (run 127): a college player isn't a free agent; he's on a scholarship (or walks on) until he turns pro.
        else if (s.ClassYearOf(p) != null && s.World.College is { } cw)
            chips.Add(cw.WalkOnIds.Contains(p.Id) ? new("Roster spot", "Walk-on", "no scholarship") : new("Roster spot", "Scholarship", "one of 13"));
        else chips.Add(new("Contract", "None", "free agent", "warn"));
        if (p.Injury is { } inj && inj.IsOut(s.Today))
            chips.Add(new("Status", $"Out {inj.DaysOut(s.Today)}d", $"{inj.Name}, back {inj.ReturnDate:MMM d}", "bad"));
        else
            chips.Add(new("Status", "Healthy", p.InjuryHistory.Count == 0 ? "no injury history" : $"{p.InjuryHistory.Count} past injur{(p.InjuryHistory.Count == 1 ? "y" : "ies")}", "good"));
        if (p.TeamId != null)
        {
            var mood = Hardwood.Core.People.PeopleEngine.Mood(p.Morale);
            chips.Add(new("Mood", mood, p.TradeRequested && !InCollegeProgram(s, p) ? "has asked to be traded" : $"morale {Hardwood.Core.People.PeopleEngine.MoraleShown(p.Morale)}/100",
                (p.TradeRequested && !InCollegeProgram(s, p)) || p.Morale < 35 ? "bad" : p.Morale < 50 ? "warn" : "good"));
        }
        // CP2 (run 131): your college players' growth this summer, at their minutes, with what your program adds.
        if (s.InCollege && p.TeamId == s.HumanTeam.Id && s.ClassYearOf(p) is { Final: false })
        {
            var (change, fromProgram) = s.Projection(p);
            var cw = s.World.College!;
            double mpg = cw.SeasonMpg(s.HumanTeam, p, Hardwood.Core.College.CollegeWorld.NextSummer(s.Today));
            chips.Add(new("This summer", Math.Abs(change) < 0.5 ? "Steady" : $"{change:+0;-0} CA",
                $"at {mpg:0} min · " + (Math.Abs(fromProgram) < 0.05 ? "program average" : $"program {Math.Round(fromProgram, 1) + 0.0:+0.0;-0.0}"), change >= 3 ? "good" : "info"));
        }
        if (s.Stats.TryGetValue(p.Id, out var cur) && cur.Games > 0)
            chips.Add(new("Points", cur.Ppg.ToString("0.0"), $"{cur.Rpg:0.0} reb · {cur.Apg:0.0} ast · {cur.Games} gp", "info"));
        return chips;
    }

    /// <summary>W7b (run 253): what the page says about who he is. Your own players and anyone your scouts know well
    /// (knowledge <see cref="PersonalityKnown"/>+) show their personalities; others show nothing, so a blank never reads as
    /// "no personality".</summary>
    public static string PersonalityFor(GameSession s, Player p, double knowledge)
    {
        bool known = p.TeamId == s.HumanTeam.Id || knowledge >= PersonalityKnown;
        if (!known) return "";
        return Hardwood.Core.People.Personalities.Line(p, s.Today, college: s.ClassYearOf(p) != null) is { } line ? $"Personality · {line}" : "";
    }

    public const double PersonalityKnown = 0.6;

    /// <summary>$39.6M, $850K.</summary>
    public static string Money(long v) => Math.Abs(v) >= 1_000_000 ? $"${v / 1e6:0.0#}M" : $"${v / 1e3:0}K";

    private static string Pretty(Attr a) => System.Text.RegularExpressions.Regex.Replace(a.ToString(), "(?<=[a-z])([A-Z])", " $1");

    /// <summary>H187 (run 176): a rostered college player's class next season, once this season's seniors have graduated
    /// (<see cref="HomeViewModel.ClassSummer"/>); null otherwise.</summary>
    internal static Hardwood.Core.College.ClassYear? NextSeasonClass(GameSession s, Player p)
    {
        if (s.ClassYearOf(p) == null || !HomeViewModel.ClassSummer(s).nextSeason) return null;
        return Hardwood.Core.College.CollegeWorld.ClassYearOf(p, Hardwood.Core.College.CollegeWorld.SchoolYear(s.Today) + 1);
    }

    /// <summary>H187 (run 184): the class every card, roster row and chip shows: next season's after graduation day, else this
    /// season's, so the player page's card and its Class chip agree.</summary>
    public static Hardwood.Core.College.ClassYear? ShownClass(GameSession s, Player p) => NextSeasonClass(s, p) ?? s.ClassYearOf(p);

    /// <summary>A player's potential: one exact number for everyone (run 289, Danny's "no ranges on pa").</summary>
    internal static string PotentialText(GameSession s, Player p, double k) => s.CollegePotentialOf(p)?.ToString() ?? Scouting.Potential(p, k).ToString();
}
