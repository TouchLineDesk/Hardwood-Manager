using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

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
    public string Headline { get; private set; } = "";
    public string Bio { get; private set; } = "";
    /// <summary>Run 280 (Danny's -flags): his nationality, shown with its flag in the header.</summary>
    public string Nationality { get; private set; } = "";
    /// <summary>Career ties step 1: "Ohio · Duke Blue Devils" (his home state when known, and his college); "" for nothing new.</summary>
    public string Roots { get; private set; } = "";
    public string RootsTip { get; private set; } = "";
    public string Honours { get; private set; } = "";
    /// <summary>Slice 11 (run 202): where a college player came from, and the stories told about him ("2026-27 · The freshman phenom").</summary>
    public string Story { get; private set; } = "";
    /// <summary>W7b (run 253): his personalities, once your staff know him ("Personality: Loyal: gives his club …"); empty otherwise.</summary>
    public string PersonalityText { get; private set; } = "";
    /// <summary>His club's colour (the default accent for a free agent), for the header glow and chip edges.</summary>
    public Avalonia.Media.Color Accent => TeamObj is { } t ? ThemeService.AccentFor(t) : ThemeService.DefaultAccent;
    public int[] ZoneAttempts { get; private set; } = new int[5];
    public int[] ZoneMakes { get; private set; } = new int[5];
    public IReadOnlyList<Hardwood.Desktop.Controls.LineSeries> Trend { get; private set; } = Array.Empty<Hardwood.Desktop.Controls.LineSeries>();
    public string[] TrendLabels { get; private set; } = Array.Empty<string>();
    public bool HasTrend => TrendLabels.Length >= 2;
    public bool HasShots => ZoneAttempts.Sum() > 0;
    public ObservableCollection<SeasonLine> Seasons { get; } = new();

    [RelayCommand] public void Back() => Shell.GoBack();

    /// <summary>Your own player: open the Squad page with him selected, ready to talk (roadmap 1; it used to be a text hint).</summary>
    public bool CanTalk => Session.Employed && TeamObj != null && TeamObj == Session.HumanTeam;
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
    /// <summary>K78 (run 612): your own pro: opens Transactions with him picked for "open to offers".</summary>
    public bool CanSell => CanTalk && !Session.InCollege;
    public string SaleWord => Session.UpForSale(Player) ? "Open to offers" : "Offer for sale";
    [RelayCommand]
    public void OpenSale()
    {
        var player = Player;
        if (Shell.NationActive) Shell.SetNationActive(false);
        Shell.Navigate("Transactions");
        (Shell.CurrentPage as TransactionsViewModel)?.OpenSale(player);
    }
    /// <summary>His club (opens its team page), or null for a free agent.</summary>
    public Hardwood.Core.Model.Team? Club => Player.TeamId is { } id ? Session.FindTeam(id) : null;

    public override void Refresh()
    {
        var p = Player; var s = Session;
        // H160 (run 155): a college program's Top 25 rank goes before its name here ("#3 Duke Blue Devils"), not onto the
        // "Open team page" link, where it read "Duke Blue Devils #3 Open team page".
        var team = p.TeamId is { } id && s.FindTeam(id) is { } club ? Hardwood.Desktop.Controls.CollegeRank.Prefix(club, club.FullName) : ClubLess(p);
        Headline = $"{p.PrimaryPosition}{(p.SecondaryPosition is { } sp ? "/" + sp : "")} · {team}";
        Nationality = p.Nationality;
        var roots = s.RootsOf(p); // career ties step 1 (run 396): his home and college, beside the flag
        // A college player's program is already in the headline: only his home beside the flag then.
        Roots = roots.ProgramId is { } rp && rp == p.TeamId ? (roots.State != null ? roots.Home : "") : roots.Short; RootsTip = roots.Tip;
        double k = Scouting.Knowledge(s.HumanTeam, p);
        // CS3 (run 127): a college player's class year leads his line ("Senior · age 21 …").
        // H187 (run 189): after graduation day the line reads next season's class, as the card and the Class chip do.
        var nx = NextSeasonClass(s, p);
        var cy = nx ?? s.ClassYearOf(p);
        Bio = (cy is { } y ? $"{y.Long}{(nx != null ? " next season" : "")}{(y.Final ? (nx != null ? " (his final season)" : " (final season: turns pro next summer)") : "")} · " : "") + $"Age {p.Age(s.Today)} ({p.BirthDate:MMM d, yyyy}) · {PlayerRow.FormatHeight(p.HeightCm)} ({p.HeightCm} cm) · {p.WingspanCm} cm wingspan · {p.WeightKg} kg · Ability {Scouting.Ability(p, k)} / potential {PotentialText(s, p, k)}" + (k >= 0.999 ? "" : $" · scouting knowledge {k * 100:F0}%");
        var career = s.League.Careers.GetValueOrDefault(p.Id);
        var hall = s.League.HallOfFame.FirstOrDefault(h => h.PlayerId == p.Id);
        var retiredBy = s.League.Teams.Where(x => x.RetiredNumbers.Contains(p.Id)).Select(x => x.FullName).ToList();
        var bits = new List<string>();
        if (p.RookieSeason is { } rs) bits.Add($"Rookie season {rs}-{(rs + 1) % 100:00}");
        if (career != null)
        {
            if (Hardwood.Core.RealWorld.RealCareers.SeasonsText(p.Name, career) is { Length: > 0 } seasons) bits.Add($"Career: {seasons}" +   // H1006
                (Hardwood.Core.RealWorld.RealCareers.GamesKnown(p.Name, career) ? $", {career.Games} games" : "") + (Hardwood.Core.RealWorld.RealCareers.PointsKnown(p.Name, career) ? $", {career.Points:N0} pts" : "") + (Hardwood.Core.RealWorld.RealCareers.PpgKnown(p.Name, career) ? $" ({career.Ppg:F1} ppg)" : ""));
            var h = new[] { (career.Mvps, "MVP"), (career.Titles, "title"), (career.FinalsMvps, "Finals MVP"), (career.AllLeague, "All-League"), (career.AllStars, "All-Star"), (career.Dpoys, "DPOY"), (career.Roys, "ROY"), (career.SixthMen, "Sixth Man") }
                .Where(x => x.Item1 > 0).Select(x => $"{x.Item1}× {x.Item2}").ToList();
            if (h.Count > 0) bits.Add(string.Join(", ", h));
        }
        // CS5 (run 135): college honours, on a college player's page and on a graduate's for the rest of his career.
        if (s.World.College?.HonoursOf(p.Id) is { Count: > 0 } college)
            bits.Add(string.Join(" · ", college));
        // Run 431 (youth pipeline part 2): his youth events and medals ("USA U18 AmeriCup 2028: gold, MVP").
        if (Hardwood.Core.International.YouthHonours.Of(s.World.International, p.Id) is { Count: > 0 } youth)
            bits.Add(string.Join(" · ", youth.Select(x => x.Line)));
        // Run 434 (the medal ceremony): his senior medals and tournament awards ("Serbia World Cup 2027: gold, MVP").
        if (Hardwood.Core.International.NationalHonours.Line(Hardwood.Core.International.NationalHonours.Of(s.World.International, p.Id)) is { Length: > 0 } medals)
            bits.Add(medals);
        if (hall != null) bits.Add($"Hall of Fame ({hall.Year})");
        if (retiredBy.Count > 0) bits.Add($"Number retired by {string.Join(", ", retiredBy)}");
        Honours = bits.Count == 0 ? "" : string.Join(" · ", bits);
        var story = new List<string>();
        if (s.LineageLine(p) is { } lineage) story.Add(lineage); // W3 (run 231): a son's father, a father's sons
        if (s.SecondCareerLine(p) is { } after) story.Add(after); // W4 (run 243): a retired player's job now
        if (s.PlayedForYou(p) is { } pf) story.Add(pf.Line); // career ties step 2 (run 397)
        if (s.World.College is { } cw)
        {
            if (InCollegeProgram(s, p) && cw.OriginOf(p.Id) is { } origin)
                story.Add(Hardwood.Core.College.PlayerStories.OriginLine(p, origin, cw.WalkOnIds.Contains(p.Id)));
            foreach (var st in s.StoriesOf(p.Id))
                story.Add($"{st.Year}-{(st.Year + 1) % 100:00} · {st.Title.Split(':')[0]}");
        }
        Story = string.Join("\n", story);
        PersonalityText = PersonalityFor(s, p, k);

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
                Season = $"{st.Season}-{(st.Season + 1) % 100:00}", Team = s.FindTeam(st.TeamId)?.Abbreviation ?? "-",
                GP = st.Games, MPG = Math.Round(st.Mpg, 1), PPG = Math.Round(st.Ppg, 1), RPG = Math.Round(st.Rpg, 1), APG = Math.Round(st.Apg, 1),
                FG = st.FGA > 0 ? $"{st.FgPct * 100:F1}%" : "-", TP = st.ThreePA > 0 ? $"{st.ThreePct * 100:F1}%" : "-", FT = st.FTA > 0 ? $"{100.0 * st.FTM / st.FTA:F1}%" : "-",
            });
        FillDrawn(p, k, career);
        OnPropertyChanged(string.Empty);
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
