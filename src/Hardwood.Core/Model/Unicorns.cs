using Hardwood.Core.Engine;
using Hardwood.Core.Generation;

namespace Hardwood.Core.Model;

/// <summary>What a rare player does that his position doesn't.</summary>
public enum UnicornGift
{
    /// <summary>A power forward or a centre who passes like a point guard: the offence runs through him.</summary>
    Passer,
    /// <summary>A big man who handles the ball and makes his own shot like a guard.</summary>
    Creator,
    /// <summary>A guard or a wing who scores with his back to the basket like a centre.</summary>
    Post,
}

/// <summary>
/// D99 (run 563, Danny: "unique unicorn players like a center that can playmake should be in the game"). A role follows a man's position
/// (<see cref="Roles.Natural(Position, Role)"/>), so a centre who passes like a guard was a Post Scorer like any other. A player whose own ratings
/// for it are as good as those of a man who does it for a living <i>at his own level</i> plays his own way instead: he gets the role
/// (<see cref="Roles.Best"/>), and nobody is used to guarding it (<see cref="Edge"/>). It is read from his ratings, so it holds for real and
/// made-up players, in every league, and nothing is saved. A few made-up players are born with a gift (<see cref="Give"/>).
/// </summary>
public static class Unicorns
{
    /// <param name="Level">Each rating the gift is measured by, against the average rating of a man of his ability: about what
    /// <see cref="PlayerGenerator"/> deals the position that does this for a living (a passer: a point guard's; the post: a centre's; a creator: a little
    /// more than a shooting guard's, since many power forwards come near that).</param>
    private sealed record Way(UnicornGift Gift, Role Role, Position From, Position To, (Attr A, double Level)[] Level);

    private static readonly Way[] Ways =
    {
        new(UnicornGift.Passer, Role.PointForward, Position.PF, Position.C, new[] { (Attr.Passing, 1.30), (Attr.CourtVision, 1.30) }),
        new(UnicornGift.Creator, Role.ScoringGuard, Position.PF, Position.C, new[] { (Attr.ShotCreation, 1.25), (Attr.BallHandling, 1.25) }),
        new(UnicornGift.Post, Role.PostScorer, Position.PG, Position.SF, new[] { (Attr.PostMoves, 1.30), (Attr.Strength, 1.30) }),
    };

    /// <summary>The scale ends at 20, so nobody is asked for more than this.</summary>
    private const double Most = 19;
    /// <summary>A passer has to suit the role about as well as his best usual one, in stars. The two who score have to suit theirs better than any
    /// usual one: a guard who does everything at 20 is a guard.</summary>
    private const double Slack = 1;

    private static double Ask(Player p, double level) => Math.Min(Most, PlayerGenerator.MeanAttributeFor(p.CurrentAbility) * level);

    private static bool Skilled(Player p, Way w)
    {
        double has = 0, asked = 0;
        foreach (var (a, level) in w.Level) { has += p.Attributes[a]; asked += Ask(p, level); }
        return has >= asked;
    }
    private static bool Suited(Player p, Way w)
    {
        var usual = Roles.BestUsual(p);
        return w.Gift == UnicornGift.Passer ? Roles.Stars(p, w.Role) >= Roles.Stars(p, usual) - Slack : Roles.Score(p, w.Role) > Roles.Score(p, usual);
    }

    private static Way? WayOf(Player p)
    {
        foreach (var w in Ways)
            if (p.PrimaryPosition >= w.From && p.PrimaryPosition <= w.To && Skilled(p, w) && Suited(p, w)) return w;
        return null;
    }

    /// <summary>His gift, or null for nearly everybody.</summary>
    public static UnicornGift? Of(Player p) => WayOf(p)?.Gift;

    /// <summary>The role his gift gives him, or null.</summary>
    public static Role? RoleOf(Player p) => WayOf(p)?.Role;

    /// <summary>His gift when he is used for it, or null: a coach who gives him another role gets an ordinary player.</summary>
    public static UnicornGift? Playing(Player p, Role role) => WayOf(p) is { } w && w.Role == role ? w.Gift : null;

    /// <summary>What a gift on the floor is worth to a shot, in contest points (<see cref="EngineConfig.ContestBeta"/>): a passer takes a big man away
    /// from the basket and finds the open man, so his team-mates' shots are freer; the others beat a man who never has to
    /// guard this, so their own are.</summary>
    public static double Edge(IReadOnlyList<Player> five, Tactic tactic, Player shooter, EngineConfig cfg)
    {
        double e = 0;
        for (int i = 0; i < five.Count; i++)
            if (WayOf(five[i]) is { Gift: var g } w && tactic.RoleOf(five[i]) == w.Role)   // (the gift first: nearly nobody has one)
                e = Math.Max(e, g == UnicornGift.Passer ? five[i] == shooter ? 0 : cfg.UnicornPassEdge : five[i] == shooter ? cfg.UnicornOwnEdge : 0);
        return e;
    }

    /// <summary>In a few words, for the coach who has him or meets him.</summary>
    public static string Words(UnicornGift g) => g switch
    {
        UnicornGift.Passer => "passes like a point guard",
        UnicornGift.Creator => "handles and shoots like a guard",
        _ => "scores in the post like a big man",
    };
    /// <summary>The same as a label on his page.</summary>
    public static string Label(UnicornGift g) => g switch
    {
        UnicornGift.Passer => "Passes like a guard",
        UnicornGift.Creator => "Plays like a guard",
        _ => "Scores like a big man",
    };
    /// <summary>What it does for his side.</summary>
    public static string Does(UnicornGift g) => g switch
    {
        UnicornGift.Passer => "The offence runs through him: his man has to leave the basket, and the others get open shots.",
        _ => "The men who guard his position aren't used to it, so his own shots are easier.",
    };

    // ---- Born with it ------------------------------------------------------------------------------------------------

    /// <summary>One made-up big man in this many is born with a gift (three in five of them pass, the others create), and one guard or wing in this many
    /// scores in the post: about one player in 200 over all.</summary>
    public const int BigOneIn = 120, SmallOneIn = 400;

    /// <summary>Gives a newly made player a gift, now and then (<see cref="BigOneIn"/>), and sees to it that nobody else has one by the luck of his ratings.
    /// What he gains there he gives up elsewhere, so he is as good a player as before. From a stream of his own (<paramref name="rng"/>), so the
    /// draws of everyone after him don't move.</summary>
    internal static void Give(Player p, Rng rng)
    {
        bool big = p.PrimaryPosition >= Position.PF;
        UnicornGift? gift = rng.Next(big ? BigOneIn : SmallOneIn) != 0 ? null
            : !big ? UnicornGift.Post : rng.Next(5) < 3 ? UnicornGift.Passer : UnicornGift.Creator;
        Settle(p, gift);
    }

    /// <summary>He has this gift and no other, or none: born, not made. Called when his ability has changed with the gift he had before it: growth adds about the
    /// same to every rating, so a prospect's gift was gone by the time he was a star, while others drifted into one. No draws.</summary>
    internal static void Settle(Player p, UnicornGift? gift)
    {
        if (gift is { } g) { var way = Ways.First(w => w.Gift == g); if (!Skilled(p, way) || !Suited(p, way)) Raise(p, way); }
        for (int i = 0; i < 40 && WayOf(p) is { } other && other.Gift != gift; i++)
        {
            // A point off what he does too well for his position, and on to something neither gift asks for.
            var low = other.Level.Select(l => l.A).MaxBy(a => p.Attributes[a]);
            var up = AttrInfo.All.Where(a => p.Attributes[a] < 20 && Ways.All(w => w.Level.All(l => l.A != a) && Roles.Info(w.Role).Suits.All(x => x.attr != a))).MinBy(a => p.Attributes[a]);
            p.Attributes[low]--; p.Attributes[up]++;
        }
    }

    /// <summary>Lifts what the gift asks until he has it, and takes as much off the rest, his best first.</summary>
    private static void Raise(Player p, Way way)
    {
        var at = p.Attributes;
        var suits = Roles.Info(way.Role).Suits.Select(s => s.attr).Union(way.Level.Select(l => l.A)).ToArray();
        var rest = AttrInfo.All.Where(a => !suits.Contains(a)).ToArray();
        foreach (var (a, level) in way.Level)
            while (at[a] < Ask(p, level)) Trade(a);
        // The rest of what the role asks comes along until it suits him.
        for (int i = 0; i < 200 && !Suited(p, way); i++) Trade(suits.Where(a => at[a] < 20).DefaultIfEmpty(suits[0]).MinBy(a => at[a]));

        void Trade(Attr up)
        {
            var down = rest.MaxBy(a => at[a]);   // (the first of the highest: always the same one)
            if (at[up] >= 20 || at[down] <= 2) { at[up] = Math.Min(20, at[up] + 1); return; }
            at[up]++; at[down]--;
        }
    }
}
