using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V10: a big moment of the pixel view.</summary>
public enum MomentKind { Banner, Seniors, Return, Lineups, Trophy, Versus, Handshake, Star, Podium, Mob }

/// <summary>Visual run V19: the player of the game as the final board names him, with his numbers on it.</summary>
public sealed record PixelStar(Player Who, bool Home, string Club, IReadOnlyList<(string Number, string Of)> Stats);

/// <summary>
/// Visual run V10 (`claude/danny-pixel-match-view-dec25.md`, PV8): what happens on the floor before the tip or after the last horn, and when: the acts in order, the men named and the words for each. Danny's rule: big games only,
/// about 15 seconds at most, and it can always be skipped. It is made from the night (<see cref="ArenaNight"/>), the fives and their numbers alone, so it is the same every time; the game waits and nothing in it changes.
/// </summary>
public sealed class PixelProgram
{
    /// <summary>One act, from and to in the watcher's seconds.</summary>
    public readonly record struct Part(MomentKind Kind, double From, double To);
    /// <summary>A man named: his plate on the floor and the line on the commentary bar. <see cref="Slot"/>: his place in the ten, or −1.</summary>
    public sealed record Card(double From, double To, Player Who, int Slot, string Small, string Big, string Line, string Under = "");

    /// <summary>How long each act lasts, and how long the ten take to come to the centre circle at the end.</summary>
    public const double BannerFor = 7.6, SeniorsFor = 8.4, ReturnFor = 6, LineupsFor = 11, ShortLineupsFor = 4.6, TrophyFor = 15, GatherFor = 1.9, VersusFor = 3, HandshakeFor = 6.2, StarFor = 4, PodiumFor = 15, MobFor = 4.8, ShortMobFor = 3.6;
    /// <summary>Visual run V21: when the gold, the silver and the bronze medallists are called up, and when their flags go up and for how long.</summary>
    public static readonly double[] MedalAt = { 8.2, 6.3, 4.4 }; public const double FlagsAt = 10.2, FlagsFor = 2.6;
    /// <summary>The longest a show before the tip may be.</summary>
    public const double Longest = 16;

    public ArenaNight Night { get; }
    public IReadOnlyList<Part> Parts { get; }
    public IReadOnlyList<Card> Cards { get; }
    public double Length { get; }
    /// <summary>Before the tip (the ten go to the centre circle at the end), or after the horn.</summary>
    public bool Pregame { get; }
    /// <summary>After the horn: who won it.</summary>
    public bool HomeWon { get; }
    public string Prize => Pregame ? "" : HomeWon ? Night.HomePrize : Night.AwayPrize;
    /// <summary>The lineups in full, a man at a time; else the home five come out together after another act.</summary>
    public bool OneByOne { get; }
    /// <summary>Visual run V19: the act the show is about, behind its title card.</summary>
    public MomentKind First => Main.Kind;
    /// <summary>Visual run V28: that act, with its times: what follows a title card, or the mob after a shot at the horn.</summary>
    public Part Main => Parts.First(p => p.Kind is not (MomentKind.Versus or MomentKind.Mob) || Parts.Count == 1);
    /// <summary>The best man of each five, for the title card.</summary>
    public (Player Home, Player Away) Faces { get; }
    public PixelStar? Star { get; private init; }
    /// <summary>Visual run V28: the man whose shot won it at the horn, or null.</summary>
    public Player? Hero { get; }

    private PixelProgram(ArenaNight night, IEnumerable<(MomentKind Kind, double For)> acts, bool pregame, bool homeWon, IReadOnlyList<Player> who, Func<Player, int> number, Player? hero = null)
    {
        (Night, Pregame, HomeWon, Hero) = (night, pregame, homeWon, hero); double at = 0; var parts = new List<Part>();
        foreach (var (kind, lasts) in acts) { parts.Add(new(kind, at, at + lasts)); at += lasts; }
        Parts = parts; Length = at + (pregame ? GatherFor : 0); OneByOne = parts.Count(p => p.Kind != MomentKind.Versus) == 1; Faces = (Best(who.Take(5)), Best(who.Skip(5).Take(5))); Cards = parts.SelectMany(p => CardsOf(p, who, number)).ToList();
    }

    /// <summary>What comes before tonight's tip, or null: a regular night starts right away. One ceremony with the fives after it, or two without them.</summary>
    public static PixelProgram? Before(ArenaNight? n, IReadOnlyList<Player> who, Func<Player, int> number)
    {
        if (n == null || who.Count < 10) return null;
        var acts = new List<(MomentKind, double)>();
        if (n.Raise.Count > 0) acts.Add((MomentKind.Banner, BannerFor));
        if (n.Seniors.Count > 0) acts.Add((MomentKind.Seniors, SeniorsFor));
        if (n.Back != null) acts.Add((MomentKind.Return, ReturnFor));
        if (n.Lineups && acts.Count < 2) acts.Add(acts.Count == 0 ? (MomentKind.Lineups, LineupsFor) : (MomentKind.Lineups, ShortLineupsFor));
        while (acts.Count > 1 && acts.Sum(a => a.Item2) + GatherFor > Longest) acts.RemoveAt(acts.Count - 1);
        // Visual run V19: the title card first, on a night the fives are introduced, where there is room for it.
        if (acts.Any(a => a.Item1 == MomentKind.Lineups) && acts.Sum(a => a.Item2) + GatherFor + VersusFor <= Longest) acts.Insert(0, (MomentKind.Versus, VersusFor));
        return acts.Count == 0 ? null : new(n, acts, true, false, who, number);
    }
    private static Player Best(IEnumerable<Player> five) => five.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).First();

    /// <summary>The trophy, when the side that won tonight has won something by it.</summary>
    public static PixelProgram? After(ArenaNight? n, bool homeWon, IReadOnlyList<Player> who, Func<Player, int> number, Player? hero = null) =>
        n == null || who.Count < 10 || (homeWon ? n.HomePrize : n.AwayPrize).Length == 0 ? null : new(n, new[] { (MomentKind.Mob, ShortMobFor), n.Games > 0 ? (MomentKind.Podium, PodiumFor) : (MomentKind.Trophy, TrophyFor) }.Skip(hero != null ? 0 : 1), false, homeWon, who, number, hero);

    /// <summary>Visual run V19: the end of any game watched to its horn: the trophy if one was won; else the two sides shake hands and the player of the game has his card. After an upset the students have the floor, so nobody lines up on it.</summary>
    /// <param name="hero">Visual run V28: who won it with a shot at the horn (<see cref="PixelMob.Winner"/>): his side is all over him first.</param>
    public static PixelProgram? Closing(ArenaNight? n, bool homeWon, IReadOnlyList<Player> who, Func<Player, int> number, PixelStar? star, Player? hero = null)
    {
        if (hero != null && (who.Count < 10 || !(homeWon ? who.Take(5) : who.Skip(5).Take(5)).Contains(hero))) hero = null; if (After(n, homeWon, who, number, hero) is { } prize) return prize; if (n == null || who.Count < 10) return null;
        var acts = new List<(MomentKind, double)>(); if (hero != null) acts.Add((MomentKind.Mob, MobFor)); if (!Storms(n, homeWon)) acts.Add((MomentKind.Handshake, HandshakeFor)); if (star != null) acts.Add((MomentKind.Star, StarFor));
        return acts.Count == 0 ? null : new(n, acts, false, homeWon, who, number, hero) { Star = star };
    }
    /// <summary>The students are on the floor after it.</summary>
    public static bool Storms(ArenaNight n, bool homeWon) => homeWon && n is { Upset: true, Students: true, Split: false };

    public Part? At(double t) { foreach (var p in Parts) if (t >= p.From && t < p.To) return p; return null; }
    public Card? CardAt(double t) { foreach (var c in Cards) if (t >= c.From && t < c.To) return c; return null; }
    /// <summary>The line for the commentary bar, or "": it keeps the last one.</summary>
    public string Says(double t)
    {
        if (CardAt(t) is { } card) return card.Line; if (At(t) is not { } p) return "";
        return p.Kind switch
        {
            MomentKind.Banner => $"Before the tip, a banner goes up: {string.Join(", and ", Night.Raise.Select(r => $"{r.Event} {r.Word.ToLowerInvariant()}, {r.Season}"))}.",
            MomentKind.Versus => $"{Faces.Away.Name} against {Faces.Home.Name}.",
            MomentKind.Handshake => "The two sides shake hands.",
            MomentKind.Mob when Hero is { } h => $"{h.Name} wins it at the buzzer, and the whole side is on him.",
            MomentKind.Podium => Medals(t - p.From),
            MomentKind.Star when Star is { } best => $"Player of the game: {best.Who.Name}, {string.Join(", ", best.Stats.Take(3).Select(s => $"{s.Number} {s.Of.ToLowerInvariant()}"))}.",
            MomentKind.Seniors => "The seniors are introduced for the last time at home.",
            MomentKind.Lineups => OneByOne ? "The starting fives are introduced." : "And the home side's starting five.",
            _ => "",
        };
    }

    private string Medals(double t)
    {
        var (gold, silver) = HomeWon ? (Night.HomeName, Night.AwayName) : (Night.AwayName, Night.HomeName);
        return t >= MedalAt[0] ? $"Gold: {gold}, the Olympic champions." : t >= MedalAt[1] ? $"Silver: {silver}." : t >= MedalAt[2] && Night.Third is { } third ? $"Bronze: {third.Name}." : "The medals are next.";
    }

    private static string Place(Position p) => p switch { Position.PG => "POINT GUARD", Position.SG => "SHOOTING GUARD", Position.SF => "SMALL FORWARD", Position.PF => "POWER FORWARD", _ => "CENTER" };
    private static string Called(Player p) => (p.LastName.Length > 0 ? p.LastName : p.FirstName).ToUpperInvariant();

    private IEnumerable<Card> CardsOf(Part p, IReadOnlyList<Player> who, Func<Player, int> number)
    {
        switch (p.Kind)
        {
            case MomentKind.Lineups when OneByOne:
                // The home five a man at a time; on a neutral floor both, quicker.
                var order = Night.Shared ? Enumerable.Range(5, 5).Concat(Enumerable.Range(0, 5)).ToArray() : Enumerable.Range(0, 5).ToArray(); double from = p.From + (Night.Shared ? 0.8 : 3), each = (p.To - 0.5 - from) / order.Length;
                for (int i = 0; i < order.Length; i++)
                {
                    var x = who[order[i]]; string at = Place(x.PrimaryPosition);
                    yield return new(from + i * each, from + (i + 1) * each, x, order[i], $"{number(x)} · {at}", Called(x), $"{(at == "SMALL FORWARD" || at == "SHOOTING GUARD" || at == "POINT GUARD" || at == "POWER FORWARD" ? "At " + at.ToLowerInvariant() : "At center")}, number {number(x)}, {x.Name}.");
                }
                break;
            case MomentKind.Seniors:
                double first = p.From + 1.9, turn = (p.To - 1.3 - first) / Night.Seniors.Count;
                for (int i = 0; i < Night.Seniors.Count; i++) { var x = Night.Seniors[i]; yield return new(first + i * turn, first + (i + 1) * turn, x, who.Take(5).ToList().IndexOf(x), "SENIOR", Called(x), $"{x.Name}, a senior, at home for the last time."); }
                break;
            case MomentKind.Mob when Hero is { } h:
                yield return new(p.From + 1.5, p.To - 0.2, h, IndexOf(who, h), "AT THE BUZZER", Called(h), $"{h.Name} wins it at the buzzer, and the whole side is on him.");
                break;
            case MomentKind.Return when Night.Back is { } back:
                yield return new(p.From + 0.7, p.To - 0.4, back.Who, IndexOf(who, back.Who), "WELCOME BACK", Called(back.Who), $"{back.Who.Name} is back. He played {back.Games} games for this club, and nobody here has forgotten.", $"{back.Games} GAMES FOR THIS CLUB");
                break;
        }
    }
    private static int IndexOf(IReadOnlyList<Player> all, Player p) { for (int i = 0; i < all.Count; i++) if (all[i] == p) return i; return -1; }
}
