using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Core.Presentation;

/// <summary>A number people in the stands wear on their backs, and the share of that side's shirts that have it.</summary>
public readonly record struct FanShirt(int Number, Player Who, double Share);

/// <summary>
/// Visual run V20 (`claude/danny-pixel-100-ideas-dec28.md`, group 4): who the people in the pixel building are: the ones who come to every home game, whose shirts they wear, the clubs' scouts at a college game with somebody to watch,
/// the owner in his suite, a country's own people, and the drummers and their leader behind a European basket. Read from the save; nothing here is drawn at random, changes the game or is saved.
/// </summary>
public sealed partial record ArenaNight
{
    /// <summary>The club whose people have their own seats (its own number, the same for good); 0: nobody's home floor.</summary>
    public int Regulars { get; init; }
    /// <summary>The share of the home seats that are somebody's own, by the club's following. (The game keeps no count of season tickets: this is of the picture alone.)</summary>
    public double RegularShare { get; init; }
    /// <summary>The numbers the two sides' people wear, the most loved man's first: the ones the men have on the floor.</summary>
    public IReadOnlyList<FanShirt> HomeShirts { get; init; } = Array.Empty<FanShirt>();
    public IReadOnlyList<FanShirt> AwayShirts { get; init; } = Array.Empty<FanShirt>();
    /// <summary>Scouts at a college game: there for the seniors in it whom the draft would take if it were held today; 0: nobody in it to watch.</summary>
    public int Scouts { get; init; }
    /// <summary>A national side's night: painted faces and great flags.</summary>
    public bool Nation { get; init; }
    /// <summary>The home club's owner, in his suite; "" where there is none (a college, a national side, a neutral floor).</summary>
    public string OwnerName { get; init; } = "";
    /// <summary>A woman, by her first name (the American owners' own list; the lists abroad are the players', all of them men's).</summary>
    public bool OwnerIsWoman => OwnerName.Split(' ')[0] is "Victoria" or "Margaret" or "Diane" or "Catherine" or "Patricia" or "Eleanor" or "Judith" or "Sandra" or "Barbara" or "Helen" or "Joan" or "Carolyn" or "Lorraine" or "Beverly" or "Gloria" or "Denise"
        or "Renee" or "Yvonne" or "Colleen" or "Marilyn" or "Rosalind" or "Felicia" or "Imogen" or "Lucinda";
    /// <summary>His club has lost as many games on end as he has patience for (<see cref="SulksAfter"/>).</summary>
    public bool OwnerSulks { get; init; }
    /// <summary>A home club of a European league: its end stands, with drums and a man who leads the songs.</summary>
    public bool Ultras { get; init; }

    /// <summary>The most scouts at one game, and how many come for one of the first few picks.</summary>
    public const int ScoutsMost = 4, TopPicks = 5;

    private ArenaNight WithFolk(GameSession s, Team home, Team away, bool college, bool nation, int run, double size)
    {
        var night = this with { Nation = nation, HomeShirts = ShirtsOf(s, home), AwayShirts = ShirtsOf(s, away), Scouts = college ? ScoutsAt(s, home, away) : 0 };
        if (nation || Shared) return night;
        return night with
        {
            Regulars = 1 + ClubIdentity.Pick(home, "regulars", 90_000), RegularShare = Math.Round(0.18 + 0.3 * Math.Clamp(size, 0, 100) / 100, 3),
            OwnerName = college ? "" : home.Owner.Name, OwnerSulks = !college && run <= -SulksAfter(home.Owner),
            Ultras = !college && s.World.LeagueOf(home) is { } league && Competitions.RegionOf(league.Profile) == "Europe",
        };
    }

    /// <summary>How many defeats on end an owner takes before he folds his arms: two when he is impatient, three, or five when he is a patient man.</summary>
    public static int SulksAfter(Jobs.Owner o) => o.Impatient ? 2 : o.IsPatient ? 5 : 3;

    /// <summary>Whose shirts a side's people wear: each man on the roster has three quarters as many as the one the crowd loves a little more (<see cref="GameSession.FansOrder"/>); the best man of a college or a country.</summary>
    internal static IReadOnlyList<FanShirt> ShirtsOf(GameSession s, Team t)
    {
        var numbers = ShirtNumbers.For(t, s.RetiredShirtsOf(t)); var men = s.FansOrder(t); if (men.Count == 0) men = t.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        double all = 0, w = 1; foreach (var _ in men) { all += w; w *= 0.75; } w = 1; var x = new List<FanShirt>(); foreach (var p in men) { x.Add(new(numbers[p], p, w / all)); w *= 0.75; } return x;
    }

    /// <summary>The seniors the June draft would take today: the best of those who leave this summer, one for each place that earns a pick: the top three of an NBA division, the winner of one below it (the summer's own rule, <see cref="CollegeDraft"/>). Empty in a world with no draft.</summary>
    internal static IReadOnlyList<Player> DraftClassNow(GameSession s)
    {
        if (!CollegeDraft.Applies(s.League, s.World) || s.World.College is not { } cw) return Array.Empty<Player>();
        int picks = CollegeDraft.PlacesPerDivision * s.League.Teams.GroupBy(t => (t.Conference, t.Division)).Count() + (s.World.Competitions.FirstOrDefault(c => c.Key == UsaPyramid.Tier2) is { } below ? UsaPyramid.Divisions(below.Key, below.Clubs).Count() : 0);
        return cw.Programs.SelectMany(cw.FinalYear).Where(p => p.Contract == null).OrderByDescending(p => ContractMarket.Value(p, s.Today)).ThenBy(p => p.Id).Take(picks).ToList();
    }
    private static int ScoutsAt(GameSession s, Team home, Team away)
    {
        var those = DraftClassNow(s); int n = 0; if (those.Count == 0) return 0; var here = home.Available(s.Today).Concat(away.Available(s.Today)).ToHashSet();
        for (int i = 0; i < those.Count; i++) if (here.Contains(those[i])) n += i < TopPicks ? 2 : 1; return Math.Min(n, ScoutsMost);
    }
}
