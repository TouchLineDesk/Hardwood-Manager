using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 344 (queue item 3, `danny-squad-mockup-dec5`): one of the Squad page's six tiles. Each opens the tab (and view) it is about.</summary>
public sealed record SquadTile(string Key, string Value, string Sub, IBrush SubBrush, IBrush Edge, string Tip, IRelayCommand Go);

/// <summary>Run 344: one of the Squad page's three tabs (Players, Rotation, Morale). A greyed tab says why in its tooltip.</summary>
public sealed record SquadTab(string Label, bool Active, bool Enabled, string Tip, IBrush Fg, IBrush Edge, IRelayCommand Go);

/// <summary>
/// Run 344: the top of the Squad page, shared by its three tabs. Danny merged the Roster, Rotation and Squad pages into one
/// "Squad" page (`danny-squad-mockup-dec5`): the title and a headline, six tiles (Players, Wages, Injured, Expiring, Team
/// Chemistry, Unhappy), then the tabs. Each tab is still its own page underneath (Roster = Players, Rotation, Squad =
/// Morale), so every link and test that opens one keeps working; the sidebar has one "Squad" entry for all three.
/// </summary>
public sealed class SquadHeaderModel
{
    public string Headline { get; init; } = "";
    public IBrush HeadlineBrush { get; init; } = Muted;
    public IReadOnlyList<SquadTile> Tiles { get; init; } = Array.Empty<SquadTile>();
    public IReadOnlyList<SquadTab> Tabs { get; init; } = Array.Empty<SquadTab>();
    public bool HasTiles => Tiles.Count > 0;
    public bool HasHeadline => Headline.Length > 0;

    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    public static readonly IBrush Red = B("#EF4444"), Amber = B("#F59E0B"), Green = B("#22C55E"), Line = B("#3A4150"), Gold = B("#C9A24A");
    public static readonly IBrush SoftRed = B("#F3A0A0"), SoftAmber = B("#F0C56A"), SoftGreen = B("#7FDCA0"), Ink = B("#E8EBF0"), Muted = B("#9AA3B2"), Clear = Brushes.Transparent;

    /// <summary>The three tabs: the page each one is, and its label.</summary>
    public static readonly (string Page, string Label)[] TabPages = { ("Roster", "Players"), ("Rotation", "Rotation"), ("Squad", "Morale") };

    /// <summary>The header for the tab <paramref name="page"/> ("Roster", "Rotation" or "Squad").</summary>
    public static SquadHeaderModel Build(MainViewModel shell, string page, bool forNation = false)
    {
        var s = shell.Session!;
        var problem = SquadRules.InjuredInRotation(s);
        var tabs = new List<SquadTab>();
        foreach (var (p, label) in TabPages)
        {
            // N1b: with the nation on, "Players" is the national twelve (the Squad page's nation view); moods stay with the club.
            if (forNation && p == "Squad") continue;
            string target = forNation && p == "Roster" ? "Squad" : p;
            bool active = target == page;
            bool closed = shell.IsClosed(target);
            bool fix = p == "Rotation" && problem != null && !forNation;
            string text = fix ? "Rotation · 1 to fix" : label;
            string tip = closed ? "You aren't coaching a club: there's no rotation or dressing room of yours to manage"
                : fix ? $"{problem!.Name} is injured and still in your rotation" : label switch
                {
                    "Players" => forNation ? "Your national team's twelve" : "Every player: ability, mood, status and deals",
                    "Rotation" => "Who starts and the minutes: drag players onto the court",
                    _ => "Team chemistry, each player's mood, and talks",
                };
            tabs.Add(new SquadTab(text, active, !closed, tip, active ? Ink : fix ? SoftRed : Muted, active ? Gold : Clear,
                new RelayCommand(() => shell.Navigate(target), () => !closed)));
        }
        if (forNation || !s.Employed)
            return new SquadHeaderModel { Tabs = tabs, Headline = !forNation && !s.Employed ? "You aren't coaching a club: the Players tab shows any club's roster." : "" };

        var team = s.HumanTeam;
        var next = s.NextClubGame;
        string day = next == null ? "" : (next.Date.DayNumber - s.Today.DayNumber) switch { 0 => "tonight", 1 => "tomorrow", < 7 => next.Date.ToString("dddd"), _ => next.Date.ToString("MMM d") };
        // H686 (run 512): "Squad ready for tomorrow." sat above two hurt starters (the chart was the assistant's, so nothing held
        // the game). A hurt man in the chart that doesn't hold is named in amber, with who decides on the day.
        var standIns = problem == null && next != null ? SquadRules.HurtAllInChart(s) : new List<Player>();
        var standIn = standIns.FirstOrDefault();
        // H697 (run 516, review): a chart that holds names every hurt man in it too.
        var held = problem != null ? SquadRules.HurtAllInChart(s) : new List<Player>();
        // H940 (run 572): fewer than eight fit: who plays hurt ("Squad ready for tonight" stood over seven hurt men).
        int fitMen = next == null ? 0 : team.Roster.Count(p => p.PlaysFor(team, next.Date));
        bool shortNight = problem == null && next != null && fitMen < Hardwood.Core.Engine.Lineups.FullBench;
        var limp = shortNight ? Hardwood.Core.Engine.Lineups.PlayHurt(team, next!.Date) : new List<Player>();
        string headline = shortNight
            ? $"Ready for {day}, short-handed: {fitMen} fit" + (limp.Count == 0 ? "." : $", {SquadRules.AndList(limp.Take(2).Select(p => p.LastName).Concat(limp.Count > 2 ? new[] { $"{limp.Count - 2} more" } : Array.Empty<string>()))} {(limp.Count == 1 ? "plays" : "play")} hurt.")
            : problem != null && held.Count > 1
            ? $"One thing before {(day.Length > 0 ? day : "the next game")}: {SquadRules.AndList(held.Select(p => p.LastName))} are hurt and still in your rotation."
            : problem != null
            ? $"One thing before {(day.Length > 0 ? day : "the next game")}: {problem.LastName} is hurt and still in your rotation."
            // H697 (run 516): every hurt man in the chart is named, as the Rotation page's red line names them.
            : standIns.Count > 1 ? $"Ready for {day}, short-handed: {SquadRules.AndList(standIns.Select(p => p.LastName))} are hurt, so the assistant stands others in for them."
            : standIn != null ? $"Ready for {day}, short-handed: {standIn.LastName} is hurt, so the assistant stands someone in for him."
            : next != null ? $"Squad ready for {day}." : "";
        return new SquadHeaderModel
        {
            Tabs = tabs,
            Headline = headline,
            HeadlineBrush = problem != null ? SoftRed : standIn != null || shortNight ? SoftAmber : SoftGreen,
            Tiles = BuildTiles(shell, s, team, problem),
        };
    }

    private static List<SquadTile> BuildTiles(MainViewModel shell, GameSession s, Team team, Player? problem)
    {
        var roster = team.Roster;
        var tiles = new List<SquadTile>();
        IRelayCommand To(string page, Action<PageViewModel>? then = null) => new RelayCommand(() =>
        {
            shell.Navigate(page);
            if (then != null && shell.CurrentPage is PageViewModel pv) then(pv);
        });

        // PLAYERS: the count against the league's maximum, and the open spots.
        int max = s.MyRosterMax, min = s.MyRosterMin, open = Math.Max(0, max - roster.Count);
        bool shortOf = !s.InCollege && roster.Count < min;
        tiles.Add(new SquadTile("PLAYERS", $"{roster.Count} / {max}",
            shortOf ? $"short: the league needs {min}" : open == 0 ? "roster full" : open == 1 ? "1 open roster spot" : $"{open} open roster spots",
            shortOf ? SoftRed : Muted, shortOf ? Red : Line, $"Players on the roster, out of the {max} the league allows", To("Roster")));

        // WAGES (college: scholarships).
        var college = s.World.College is { } cw && cw.Programs.Contains(team) ? cw : null;
        if (college != null)
        {
            int walkOns = roster.Count(p => college.WalkOnIds.Contains(p.Id));
            tiles.Add(new SquadTile("SCHOLARSHIPS", $"{roster.Count - walkOns} / 13", walkOns == 0 ? "no walk-ons" : walkOns == 1 ? "plus 1 walk-on" : $"plus {walkOns} walk-ons",
                Muted, Line, "College players are on scholarships, not wages: 13, plus up to two walk-ons", To("Roster")));
        }
        else
        {
            long payroll = ContractMarket.Payroll(team), budget = team.Money.Ready ? team.Money.WageBudget : 0;
            bool over = budget > 0 && payroll > budget;
            string sub = budget <= 0 ? "a season" : over ? $"{Budgets.Money(payroll - budget)} over the {Budgets.Money(budget)} budget" : $"{Budgets.Money(budget - payroll)} under the {Budgets.Money(budget)} budget";
            tiles.Add(new SquadTile("WAGES", Budgets.Money(payroll), sub, over ? SoftRed : budget > 0 ? SoftGreen : Muted, over ? Red : budget > 0 ? Green : Line,
                "This season's wages against the owner's wage budget. Opens the Contracts view", To("Roster", pv => (pv as RosterViewModel)?.PickView("Contracts"))));
        }

        // INJURED: red while a hurt player is still in your rotation, else amber with the return dates.
        var hurt = roster.Where(p => p.IsHurt(s.Today)).OrderBy(p => p.Injury!.ReturnDate).ToList();
        string injSub = problem != null ? $"{problem.LastName} still in your rotation"
            : hurt.Count == 0 ? "everyone fit"
            : string.Join(" · ", hurt.Take(2).Select(p => $"{p.LastName} {p.Injury!.DaysOut(s.Today)} day{(p.Injury!.DaysOut(s.Today) == 1 ? "" : "s")}")) + (hurt.Count > 2 ? " …" : "");
        tiles.Add(new SquadTile("INJURED", hurt.Count.ToString(), injSub, problem != null ? SoftRed : hurt.Count > 0 ? SoftAmber : SoftGreen,
            problem != null ? Red : hurt.Count > 0 ? Amber : Green,
            hurt.Count == 0 ? "Nobody is injured" : string.Join("\n", hurt.Select(p => $"{p.Name}: {p.Injury!.Name}, back {p.Injury.ReturnDate:MMM d}")), To("Rotation")));

        // EXPIRING (college: the seniors in their final season).
        if (college != null)
        {
            var summer = Hardwood.Core.College.CollegeWorld.SummerAfter(Hardwood.Core.College.CollegeWorld.SchoolYear(s.Today));
            var grads = roster.Where(p => p.Age(summer) >= Hardwood.Core.College.CollegeWorld.GraduateAge).ToList();
            tiles.Add(new SquadTile("FINAL SEASON", grads.Count.ToString(), grads.Count == 0 ? "nobody leaves this summer" : Names(grads),
                grads.Count > 0 ? SoftAmber : Muted, grads.Count > 0 ? Amber : Line, "Players in their last college season: they turn pro or leave next summer",
                To("Roster", pv => (pv as RosterViewModel)?.PickView("Contracts"))));
        }
        else
        {
            var ending = roster.Where(p => s.EndsThisSummer(p, team)).OrderByDescending(p => p.CurrentAbility).ToList();
            tiles.Add(new SquadTile("EXPIRING", ending.Count.ToString(), ending.Count == 0 ? "no deals end this summer" : Names(ending),
                ending.Count > 0 ? SoftAmber : Muted, ending.Count > 0 ? Amber : Line, "Deals that end this summer. Opens the Contracts view",
                To("Roster", pv => (pv as RosterViewModel)?.PickView("Contracts"))));
        }

        // TEAM CHEMISTRY (the same words and colours as Home's tile).
        string chemWord = team.Chemistry >= 75 ? "Excellent" : team.Chemistry >= 62 ? "Good" : team.Chemistry >= 48 ? "Average" : "Poor";
        var chem = team.Chemistry >= 62 ? (SoftGreen, Green) : team.Chemistry >= 48 ? (SoftAmber, Amber) : (SoftRed, Red);
        tiles.Add(new SquadTile("TEAM CHEMISTRY", $"{team.Chemistry:0}", $"{chemWord} · out of 100", chem.Item1, chem.Item2,
            "How well the group gets on: it adds or costs points on the court. The Morale tab has what drives it", To("Squad")));

        // UNHAPPY: the Mood column's bands (PeopleEngine.Mood: below 50 is "Unhappy").
        var unhappy = roster.Where(p => MoodRow.Band(p.Morale) == 0 && !s.CollegeCareerOver(p)).OrderBy(p => p.Morale).ToList();
        var lowest = roster.Where(p => !s.CollegeCareerOver(p)).OrderBy(p => p.Morale).FirstOrDefault();
        tiles.Add(new SquadTile("UNHAPPY", unhappy.Count.ToString(),
            unhappy.Count > 0 ? Names(unhappy) : lowest != null ? $"lowest {PeopleEngine.MoraleShown(lowest.Morale)}: {lowest.LastName}" : "",
            unhappy.Count > 0 ? SoftAmber : Muted, unhappy.Count > 0 ? (unhappy.Any(p => p.Morale < 35) ? Red : Amber) : Green,
            "Players whose mood is below 50. The Morale tab has why, and the talks", To("Squad")));
        return tiles;
    }

    private static string Names(IReadOnlyList<Player> ps) => string.Join(", ", ps.Take(3).Select(p => p.LastName)) + (ps.Count > 3 ? $" +{ps.Count - 3}" : "");
}

/// <summary>Run 344: the Squad page's one blocking rule (Danny's mock-up: "a problem that would hurt the next game blocks").</summary>
public static class SquadRules
{
    /// <summary>H686 (run 512): a player out for the next game who is in the chart (a starter or minutes), whether or not it holds
    /// the game (<see cref="InjuredInRotation"/>); null with no chart, no game, or nobody hurt in it.</summary>
    public static Player? HurtInChart(GameSession s) => HurtAllInChart(s).FirstOrDefault();

    /// <summary>H697 (run 516): every such player, starters first.</summary>
    public static List<Player> HurtAllInChart(GameSession s)
    {
        if (!s.Employed || s.Phase == SessionPhase.Offseason || s.HumanTeam.DepthChart is not { } chart || s.NextClubGame is not { } next) return new();
        return s.HumanTeam.Roster
            .Where(p => !p.IsAvailable(next.Date) && (chart.Starters.Contains(p.Id) || chart.MinutesTargets.GetValueOrDefault(p.Id) > 0))
            .OrderByDescending(p => chart.Starters.Contains(p.Id)).ThenByDescending(p => chart.MinutesTargets.GetValueOrDefault(p.Id))
            .ToList();
    }

    /// <summary>"Pritchard", "Pritchard and Queta", "Pritchard, Queta and Hauser".</summary>
    public static string AndList(IEnumerable<string> names)
    {
        var l = names.ToList();
        return l.Count <= 1 ? string.Join("", l) : string.Join(", ", l.Take(l.Count - 1)) + " and " + l[^1];
    }

    /// <summary>
    /// A player who is out for your next game but still in the rotation you set (a starter, or minutes): Continue, Sim week and
    /// Next game read "Fix rotation first" and open the Rotation tab until he's moved out. Null when nothing needs fixing,
    /// including when the rotation is left to the assistant (no chart of yours: he picks around injuries on the day).
    /// </summary>
    public static Player? InjuredInRotation(GameSession s)
    {
        if (!s.Employed || s.Phase == SessionPhase.Offseason) return null;
        var team = s.HumanTeam;
        if (team.DepthChart is not { } chart) return null;
        var next = s.NextClubGame;
        if (next == null) return null;
        // Review (run 344): with fewer than eight fit players no rotation could be put right: the engine picks who makes up the
        // numbers (Lineups.Dressed; H940, run 572), so nothing holds.
        if (team.Roster.Count(p => p.PlaysFor(team, next.Date)) < 8) return null; // run 471: away men aren't here either
        // Review (run 344): the chart the Rotation page writes for you on a first look (the assistant's undated pick) isn't a
        // rotation you set: the engine replaces a hurt starter on the day, as before. Only a chart you changed holds.
        if (RotationViewModel.ChartKey(chart) == RotationViewModel.ChartKey(RotationViewModel.Suggest(team))) return null;
        return team.Roster
            .Where(p => !p.IsAvailable(next.Date) && (chart.Starters.Contains(p.Id) || chart.MinutesTargets.GetValueOrDefault(p.Id) > 0))
            .OrderByDescending(p => chart.Starters.Contains(p.Id)).ThenByDescending(p => chart.MinutesTargets.GetValueOrDefault(p.Id))
            .FirstOrDefault();
    }
}
