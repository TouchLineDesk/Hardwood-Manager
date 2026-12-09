using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One name on a leader card (run 64, review #13 rank 3): rank, the player, his club and the number.</summary>
public sealed class LeaderEntry
{
    public int Rank { get; init; }
    public Player? Player { get; init; }
    public string Name { get; init; } = "";
    public Team? Team { get; init; }
    public string Club => Team?.Abbreviation ?? "";
    public string Value { get; init; } = "";
    /// <summary>One of yours: shown in bold.</summary>
    public bool Ours { get; init; }
    /// <summary>Run 363: the bar, as a share of the leader's number.</summary>
    public double Fill { get; init; }
    public Avalonia.Media.IBrush Fg => Ours ? Drawn.Amber : Drawn.Grey;
    public Avalonia.Media.IBrush BarBrush => Ours ? Drawn.Gold : Drawn.Bar;
    public Avalonia.Media.IBrush Bg => Ours ? Drawn.GoldBg : Avalonia.Media.Brushes.Transparent;
    public Avalonia.Media.FontWeight Weight => Ours ? Avalonia.Media.FontWeight.Bold : Avalonia.Media.FontWeight.Normal;
}

/// <summary>A stat's leader card: the leader big (face, club colour strip, the number), then 2nd to 5th.
/// Flat properties for the leader so an empty card never binds through a null.</summary>
public sealed class LeaderCard
{
    public string Category { get; init; } = "";
    public string Title { get; init; } = "";
    public string Unit { get; init; } = "";
    public IReadOnlyList<LeaderEntry> Entries { get; init; } = Array.Empty<LeaderEntry>();
    public IRelayCommand? ShowAll { get; init; }

    // Run 363 (the drawn Leaders page): the line under the five names, and the gold of a card with one of yours on it.
    public string Foot { get; init; } = "";
    public bool Mine => Entries.Any(e => e.Ours);
    public Avalonia.Media.IBrush Edge => Mine ? Drawn.GoldLine : Drawn.Line;
    public Avalonia.Media.IBrush FootFg => Mine ? Drawn.Amber : Drawn.Muted;
    public Avalonia.Media.IBrush LeadFg => Top?.Ours == true ? Drawn.Amber : Drawn.Ink;
    public Avalonia.Media.IBrush LeadRing => Top?.Ours == true ? Drawn.Gold : Drawn.PillLine;

    public bool HasAny => Entries.Count > 0;
    public bool IsEmpty => !HasAny;
    private LeaderEntry? Top => Entries.Count > 0 ? Entries[0] : null;
    public Player? TopPlayer => Top?.Player;
    public string TopName => Top?.Name ?? "";
    public Team? TopTeam => Top?.Team;
    /// <summary>A short club name ("Lakers"): short enough to sit beside the number; the full name is on the club page.
    /// H87 (run 106): never a bare "FC" or "United", and never a nickname two clubs share (the bracket's rule).</summary>
    public string TopClub => Top?.Team is { } t ? (College ? t.City : Hardwood.Desktop.Controls.BracketView.Label(t, Peers, fits: 15)) : "";   // run 380: "Los Angeles Lakers" ran under a 54.5% at 1480 px
    /// <summary>K24 (run 162): a college leader's program is named by its school ("North Texas"), never a nickname
    /// that seven programs share ("Wildcats").</summary>
    public bool College { get; init; }
    /// <summary>The league's clubs, to tell clubs with the same nickname apart (H87).</summary>
    public IReadOnlyList<Team>? Peers { get; init; }
    public string TopValue => Top?.Value ?? "";
    public IReadOnlyList<LeaderEntry> Rest => Entries.Skip(1).ToList();
    public string EmptyText { get; init; } = "Fills in after the first games.";
}

/// <summary>The stats that get a card, in reading order, with the unit under the big number.</summary>
public static class LeaderCards
{
    public static readonly (string Category, string Title, string Unit)[] Stats =
    {
        ("Points", "Points", "points a game"),
        ("Rebounds", "Rebounds", "rebounds a game"),
        ("Assists", "Assists", "assists a game"),
        ("Steals", "Steals", "steals a game"),
        ("Blocks", "Blocks", "blocks a game"),
        ("FG%", "Field goal %", "of shots made"),
        ("3P%", "Three-point %", "of threes made"),
        ("Minutes", "Minutes", "minutes a game"),
    };

    public const int PerCard = 5;
    public const string DoubleDoubles = "Double-doubles";

    /// <summary>Run 363: one qualifying rule for League Leaders and Leagues → Stats: 70% of his club's games.</summary>
    public const double GamesShare = 0.7;
    public const int AttemptsAGame = 3;
    public static bool Plays(int games, int clubGames) => games >= Math.Max(1, (int)Math.Ceiling(clubGames * GamesShare - 1e-9));
    /// <summary>Enough shots for a percentage: 3 attempts a game, or the NCAA's 5 field goals / 2.5 threes made a game.</summary>
    public static bool Shoots(int games, int attempts, double made, bool college, bool three) =>
        games > 0 && (college || attempts >= games * AttemptsAGame) && (!college || made >= games * (three ? 2.5 : 5.0) - 1e-9);

    /// <summary>A shooting value for a card: 0.523 → "52.3%".</summary>
    public static string Pct(double v) => $"{v * 100:0.0}%";
    /// <summary>Rounded as the table rounds (Math.Round, halves to even), so a card and the table never differ by 0.1.</summary>
    public static string PerGame(double v) => Math.Round(v, 1).ToString("0.0");
    public static bool IsPct(string category) => category is "FG%" or "3P%";
}
