using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 529 (broadcast package item 6, Danny's canvas board "Milestone chase", `danny-broadcast-graphics-dec22`): the career round
/// numbers within reach this season: your players', your own coaching wins, and the league's biggest. The steps are the ones the game
/// already tells on their own (<see cref="CareerWatch.Big"/>, <see cref="LowerCareers.Yours"/>, 1,000 college points,
/// <see cref="College.CoachingLegacy.WinMarks"/>), so a player's chase ends in your inbox too, or below the top league (<see cref="LowerCareers.Letter"/>) at least on this board (a pro coach's own wins are told here and on
/// the Profile page only). Built by
/// <see cref="GameSession.MilestoneChase"/>. Read only: nothing is saved and nothing random is drawn.
/// </summary>
public sealed record MilestoneChase(MilestoneChase.Chase? Lead, IReadOnlyList<MilestoneChase.Chase> Others, MilestoneChase.Landed? Passed)
{
    /// <summary>One chase. <see cref="Player"/> null: you, chasing coaching wins. <see cref="Games"/>: how many more games it takes at
    /// <see cref="PerGame"/>. <see cref="On"/>, <see cref="Against"/>: the game that would be, this season (null once its games are played, or with
    /// no game on the calendar yet).</summary>
    public sealed record Chase(Player? Player, Team Team, string Name, string Stat, int At, int Total, int From, double PerGame, Ledger In, bool Mine)
    {
        public int Need => At - Total;
        public int Games { get; init; }
        /// <summary>This season's games are played: it would come next season.</summary>
        public bool NextSeason { get; init; }
        public DateOnly? On { get; init; }
        public Team? Against { get; init; }
        public bool AtHome { get; init; }
        /// <summary>Out hurt until this day; <see cref="On"/> counts from his return.</summary>
        public DateOnly? OutUntil { get; init; }
        /// <summary>What the mark means ("He'd be the 28th player to get there."), or empty.</summary>
        public string Place { get; init; } = "";
        public bool You => Player == null;
        /// <summary>How far he is from the last round number to this one, 0 to 1.</summary>
        public double Share => Math.Clamp((Total - From) / (double)Math.Max(1, At - From), 0, 1);
        public string Label => LabelOf(Stat, At, In);
        public string NeedText => $"{Need:N0} to go";
        public string Key => $"{Player?.Id ?? 0}|{Stat}|{At}";
    }

    /// <summary>A mark passed in the last <see cref="Fresh"/> days by one of your players, or by you.</summary>
    public sealed record Landed(Player? Player, Team Team, string Name, string Stat, int At, Ledger In, DateOnly On, Team? Against, bool AtHome, bool Neutral, string Line, string Place)
    {
        public string Label => LabelOf(Stat, At, In);
    }

    /// <summary>The career the number belongs to: the top league's, the US leagues below it, college, or yours on the bench.</summary>
    public enum Ledger { Top, Lower, College, ProBench, CollegeBench }

    /// <summary>The chases listed beside the big one.</summary>
    public const int Listed = 4;
    /// <summary>How many days a passed mark stays news.</summary>
    public const int Fresh = 7;

    public static string LabelOf(string stat, int at, Ledger career) => career switch
    {
        Ledger.Lower => $"{at:N0} {stat} {LowerCareers.Where}",
        Ledger.College => $"{at:N0} college {stat}",
        Ledger.ProBench => $"{at:N0} wins as a pro head coach",
        Ledger.CollegeBench => $"{at:N0} wins as a college head coach",
        _ => $"{at:N0} career {stat}",
    };

    /// <summary>Games to a mark at a rate, or null when he isn't getting there.</summary>
    public static int? GamesTo(int need, double perGame) => need <= 0 ? null : perGame < 0.05 ? null : (int)Math.Ceiling(need / perGame - 1e-9);

    /// <summary>His rate: this season's once he has played five games of it, else his career's.</summary>
    public static double Rate(int season, int seasonGames, int career, int careerGames) =>
        seasonGames >= 5 ? (double)season / seasonGames
        : careerGames + seasonGames > 0 ? (double)(career + season) / (careerGames + seasonGames) : 0;

    /// <summary>The round number behind him (0 before the first).</summary>
    public static int Behind(IEnumerable<int> steps, int total) => steps.Where(x => x <= total).DefaultIfEmpty(0).Max();
}
