using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One fact tile on the profile card ("LAST SEASON · 14.2 pts").</summary>
public sealed record CardFact(string Key, string Value, string Ink, string Tip = "");

/// <summary>One 1–20 rating on the profile card, drawn in the five rating tiers (<see cref="RatingTiers"/>).</summary>
public sealed class CardAttr
{
    public required string Label { get; init; }
    public int Value { get; init; }
    /// <summary>What is shown: the number, or the scouts' range ("9-14") while he isn't fully known.</summary>
    public required string Text { get; init; }
    public string Ink => RatingTiers.Ink(Value);
    public string Fill => RatingTiers.Fill(Value);
    public string Bar => RatingTiers.Bar(Value);
    /// <summary>The bar's width out of 90 px (a rating of 20 fills it).</summary>
    public double BarWidth => Math.Clamp(Value, 1, 20) * 4.5;
    public string Tip => $"{Label}: {Text} of 20 · {RatingTiers.Word(Value)}";
}

/// <summary>One of the five attribute groups (Shooting, Playmaking, Defense, Mental, Physical).</summary>
public sealed record CardGroup(string Name, IReadOnlyList<CardAttr> Attrs);

/// <summary>
/// Run 342 (queue item 1; Danny's `danny-player-names-open-profile-dec5`): the profile card that opens over the page when a
/// player's name is clicked, without losing your place. Built as drawn in the approved mock-up (Transactions and The summer
/// boards): a header with an initials ring in his tier colour, position, age, height, club and contract; CA / PA in tier
/// colours with "GOLD NOW · DIAMOND CEILING"; four facts (last season, personality, morale, fits you?); his attributes
/// 1–20 in the game's five groups as your scouts see them, in the five rating tiers; a staff note; "Open his full profile"
/// (the Player page) and Back. Every value is the game's own; nothing is made up for the card.
/// </summary>
public sealed partial class PlayerCardViewModel : ViewModelBase
{
    private readonly MainViewModel _shell;
    public Player Player { get; }

    public PlayerCardViewModel(MainViewModel shell, Player player)
    {
        _shell = shell;
        Player = player;
        var s = shell.Session!;
        var p = player;
        double k = Scouting.Knowledge(s.HumanTeam, p);
        Knowledge = k;
        Name = p.Name;
        Initials = InitialsOf(p.Name);

        var club = p.TeamId is { } id ? s.FindTeam(id) : null;
        var cls = PlayerViewModel.ShownClass(s, p);
        string age = cls is { } c ? $"{c.Short} · age {p.Age(s.Today)}" : $"Age {p.Age(s.Today)}";
        string pos = p.PrimaryPosition + (p.SecondaryPosition is { } sp ? "/" + sp : "");
        Sub = $"{pos} · {age} · {PlayerRow.FormatHeight(p.HeightCm)} · {(club != null ? CollegeRank.Prefix(club, club.FullName) : IsFreeAgent(s, p) ? "Free agent" : "No club yet")}";
        Contract = ContractLine(s, p);

        Ca = Scouting.Ability(p, k).ToString();
        Pa = PlayerViewModel.PotentialText(s, p, k);
        var caTier = PortraitTiers.Body(AbilityBadge.HighOf(Ca) ?? p.CurrentAbility);
        var paTier = PortraitTiers.Badge(AbilityBadge.HighOf(Pa) ?? p.PotentialAbility);
        CaInk = PortraitTiers.NumberInk(caTier);
        PaInk = PortraitTiers.NumberInk(paTier);
        TiersLine = $"{caTier.Name.ToUpperInvariant()} NOW · {paTier.Name.ToUpperInvariant()} CEILING";
        TiersTip = $"Ability {Ca} of 200 ({caTier.Name}) · could reach {Pa} ({paTier.Name})";
        Band = "#33" + CaInk.TrimStart('#');

        Facts = new[] { LastSeason(s, p), Personality(s, p, k), Youth(s, p) ?? Morale(s, p), Fit(s, p, k) };

        Groups = Enum.GetValues<AttrGroup>().Select(g => new CardGroup(GroupName(g),
            AttrInfo.All.Where(a => AttrInfo.GroupOf(a) == g).Select(a =>
            {
                var r = Scouting.Attribute(p, a, k);
                int v = (int)Math.Round(r.Mid);
                return new CardAttr { Label = Pretty(a), Value = v, Text = r.Low == r.High ? r.Low.ToString() : r.ToString() };
            }).ToList())).ToList();
        AttrHeading = "ATTRIBUTES · 1 TO 20";
        StaffNote = Note(s, p, k, Groups);
    }

    public double Knowledge { get; }
    public string Name { get; }
    public string Initials { get; }
    public string Sub { get; }
    public string Contract { get; }
    public string Ca { get; }
    public string Pa { get; }
    public string CaInk { get; }
    public string PaInk { get; }
    public string TiersLine { get; }
    public string TiersTip { get; }
    /// <summary>The header's wash: his CA tier's ink at 20% opacity.</summary>
    public string Band { get; }
    public Avalonia.Media.Color BandColor => Avalonia.Media.Color.Parse(Band);
    public IReadOnlyList<CardFact> Facts { get; }
    public IReadOnlyList<CardGroup> Groups { get; }
    public string AttrHeading { get; }
    public string StaffNote { get; }

    /// <summary>Run 355: the Player page would leave a live game, so the button is greyed until it's over.</summary>
    public bool CanOpenFull => !_shell.InLiveGame;
    [RelayCommand] private void OpenFull() { if (!CanOpenFull) return; _shell.ClosePlayerCard(); _shell.ShowPlayer(Player); }
    [RelayCommand] private void Back() => _shell.ClosePlayerCard();

    public static string InitialsOf(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "?" : parts.Length == 1 ? parts[0][..1].ToUpperInvariant() : $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
    }

    /// <summary>The group's name as the Player page shows it.</summary>
    private static string GroupName(AttrGroup g) => g.ToString();

    private static string Pretty(Attr a) => System.Text.RegularExpressions.Regex.Replace(a.ToString(), "(?<=[a-z])([A-Z])", " $1").Replace(" And ", " and ");

    private const string Text = "#E8EBF0", Green = "#7FDCA0", Amber = "#F0C56A", Red = "#F3A0A0", Muted = "#9AA3B2";

    private static string ContractLine(GameSession s, Player p)
    {
        if (p.Contract is { } c)
            return $"{PlayerViewModel.Money(c.Salary)} a year · " + (c.Years <= 0 ? "expiring" : $"{c.Years} season{(c.Years == 1 ? "" : "s")} left") + (c.TeamOption ? " · team option" : "");
        if (s.ClassYearOf(p) != null && s.World.College is { } cw)
            return cw.WalkOnIds.Contains(p.Id) ? "Walk-on" : "On scholarship";
        if (p.TeamId != null) return "No contract";
        return "No contract";   // H545 (run 400): the line above already says "Free agent" or "No club yet"
    }

    /// <summary>This season's line once he has played (the NBA's box scores, or college's and every other competition's
    /// lines), else last season's NBA line where the save has one; otherwise "No games yet" (review, run 342: never claim he
    /// didn't play last season when the save only keeps NBA seasons).</summary>
    private static CardFact LastSeason(GameSession s, Player p)
    {
        if (s.Stats.TryGetValue(p.Id, out var cur) && cur.Games > 0)
            return new("THIS SEASON", $"{cur.Ppg:0.0} pts · {cur.Rpg:0.0} reb", Text, $"{cur.Ppg:0.0} points, {cur.Rpg:0.0} rebounds, {cur.Apg:0.0} assists in {cur.Games} games");
        int g = 0, pts = 0, reb = 0, ast = 0;
        var sources = s.World.Playing.Select(c => c.Season.Stats).ToList();
        if (s.World.College is { } cw) sources.Add(cw.Season.Stats);
        foreach (var src in sources)
            if (src.TryGetValue(p.Id, out var l)) { g += l.G; pts += l.Pts; reb += l.Reb; ast += l.Ast; }
        if (g > 0)
            return new("THIS SEASON", $"{(double)pts / g:0.0} pts · {(double)reb / g:0.0} reb", Text, $"{(double)pts / g:0.0} points, {(double)reb / g:0.0} rebounds, {(double)ast / g:0.0} assists in {g} games");
        var last = s.Save?.LoadStats(s.League.Season - 1).Where(x => x.PlayerId == p.Id && x.Games > 0).OrderByDescending(x => x.Games).FirstOrDefault();
        return last != null
            ? new("LAST SEASON", $"{last.Ppg:0.0} pts · {last.Rpg:0.0} reb", Text, $"{last.Ppg:0.0} points, {last.Rpg:0.0} rebounds, {last.Apg:0.0} assists in {last.Games} games")
            : new("THIS SEASON", "No games yet", Muted, "He hasn't played a game this season");
    }

    private static CardFact Personality(GameSession s, Player p, double k)
    {
        bool known = p.TeamId == s.HumanTeam.Id || k >= PlayerViewModel.PersonalityKnown;
        if (!known) return new("PERSONALITY", "Not known yet", Muted, "Your scouts need to know him better first");
        var ks = Hardwood.Core.People.Personalities.Of(p, s.Today);
        bool college = s.ClassYearOf(p) != null;
        return ks.Count == 0
            ? new("PERSONALITY", "Nothing stands out", Text, "None of the five personalities (loyal, mercenary, mentor, late bloomer, homebody)")
            : new("PERSONALITY", string.Join(" · ", ks.Select(Hardwood.Core.People.Personalities.Word)),
                ks.Contains(Hardwood.Core.People.Personality.Mercenary) ? Amber : Text,
                string.Join("\n", ks.Select(x => $"{Hardwood.Core.People.Personalities.Word(x)}: {Hardwood.Core.People.Personalities.Meaning(x, college)}")));
    }

    /// <summary>Run 431 (youth pipeline part 2): a player with no club yet (a high-school recruit) who has played a youth event shows
    /// it in the morale slot ("USA U18 gold"); everyone else keeps his morale there (his page lists his youth events).</summary>
    private static CardFact? Youth(GameSession s, Player p)
    {
        if (p.TeamId != null || s.World.College?.RecruitOf(p) == null) return null; // review: high-school recruits only
        var youth = Hardwood.Core.International.YouthHonours.Of(s.World.International, p.Id);
        return youth.Count == 0 ? null
            : new("YOUTH", Hardwood.Core.International.YouthHonours.Best(youth)!.Short, youth.Any(x => x.Medal != "") ? Amber : Text, string.Join("\n", youth.Select(x => x.Line)));
    }

    private static CardFact Morale(GameSession s, Player p)
    {
        if (p.TeamId == null) return new("MORALE", "No club", Muted, "Morale counts once he is with a club");
        var mood = Hardwood.Core.People.PeopleEngine.Mood(p.Morale);
        string ink = p.Morale < 35 ? Red : p.Morale < 50 ? Amber : Green;
        return new("MORALE", mood, ink, $"Morale {Hardwood.Core.People.PeopleEngine.MoraleShown(p.Morale)} of 100");
    }

    /// <summary>"Fits you?": where his ability would rank in your squad (your own players by their real ability, him as your
    /// scouts see him). The top five start; the next four are the rotation.</summary>
    internal static CardFact Fit(GameSession s, Player p, double k)
    {
        var mine = s.HumanTeam;
        int ability = AbilityBadge.HighOf(Scouting.Ability(p, k).ToString()) ?? p.CurrentAbility;
        bool ours = p.TeamId == mine.Id;
        var others = mine.Roster.Where(x => x.Id != p.Id).ToList();
        int better = others.Count(x => x.CurrentAbility > ability);
        int rank = better + 1;
        string ord = Ordinal(rank);
        string tip = $"{ord} best of your {others.Count + (ours ? 1 : 0)} on ability" + (ours ? "" : " if he joined");
        if (ours)
            return rank <= 5 ? new("FITS YOU?", rank == 1 ? "Your best" : $"Your {ord} best", Green, tip)
                : rank <= 9 ? new("FITS YOU?", $"Rotation · {ord}", Text, tip)
                : new("FITS YOU?", $"Depth · {ord}", Muted, tip);
        return rank <= 5 ? new("FITS YOU?", "Would start", Green, tip)
            : rank <= 9 ? new("FITS YOU?", "Rotation", Text, tip)
            : new("FITS YOU?", "Depth only", Muted, tip);
    }

    /// <summary>A real free agent: one of the league's unsigned pros, not a high-school recruit or a draft prospect (review,
    /// run 342: those have no club either, and aren't free agents).</summary>
    private static bool IsFreeAgent(GameSession s, Player p) => p.TeamId == null && s.League.FreeAgents.Contains(p);

    private static string Ordinal(int n) => n + (n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    /// <summary>The staff's line: how well the scouts know him, and his best and weakest groups by the card's own numbers.</summary>
    private static string Note(GameSession s, Player p, double k, IReadOnlyList<CardGroup> groups)
    {
        var avg = groups.Select(g => (g.Name, Avg: g.Attrs.Average(a => a.Value))).ToList();
        var best = avg.MaxBy(x => x.Avg);
        var worst = avg.MinBy(x => x.Avg);
        string known = p.TeamId == s.HumanTeam.Id ? "Your player." : "His true ratings.";
        string inj = p.Injury is { } i && i.IsOut(s.Today) ? $" Out {GameSession.DayCount(i.DaysOut(s.Today))} ({i.Name})." : "";
        return $"{known} Best at {best.Name.ToLowerInvariant()} ({best.Avg:0.#}), weakest at {worst.Name.ToLowerInvariant()} ({worst.Avg:0.#}).{inj}";
    }
}
