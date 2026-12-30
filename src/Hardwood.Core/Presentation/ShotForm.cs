using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>How a man lets a jump shot go: over his forehead, from high over his head, pushed from the chin, or with a small stop on the way up.</summary>
public enum ShotForm { Classic, High, Low, Hitch }

/// <summary>
/// Visual run V23 (`claude/danny-pixel-100-ideas-dec28.md`, 28 and 29): each man's own way of shooting, and what he does at the free-throw line before the first shot. Worked out from who he is and how tall he is, so it is the same
/// every night of his career and nothing is stored. It is how he looks, like his haircut: it says nothing about how well he shoots, and the engine never reads it.
/// </summary>
/// <param name="Dribbles">Bounces before the first free throw (fewer when he has just got there).</param>
/// <param name="Spin">He flips the ball up with spin on it first; <paramref name="Breath"/>: he takes a deep breath.</param>
public readonly record struct LineRoutine(int Dribbles, bool Spin, bool Breath)
{
    /// <summary>A man of this height (cm) or more lets it go high more often than not.</summary>
    public const int Tall = 208;

    /// <summary>How long the flip and the breath take (s).</summary>
    public const double Flips = 0.9, Breathes = 0.8;
    /// <summary>How long all of it takes (s), at so long a bounce.</summary>
    public double Lasts(double bounce) => Dribbles * bounce + (Spin ? Flips : 0) + (Breath ? Breathes : 0) + 0.45;

    private static int Lot(int id, int salt) { unchecked { uint h = 2166136261; foreach (int v in new[] { id, salt }) for (int i = 0; i < 4; i++) { h ^= (uint)(v >> 8 * i) & 255; h *= 16777619; } h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (int)(h % 100); } }

    public static ShotForm FormOf(int id, int heightCm)
    {
        int lot = Lot(id, 41); var (high, low, hitch) = heightCm >= Tall ? (42, 8, 15) : (18, 20, 18);
        return lot < high ? ShotForm.High : lot < high + low ? ShotForm.Low : lot < high + low + hitch ? ShotForm.Hitch : ShotForm.Classic;
    }
    public static ShotForm FormOf(Player p) => FormOf(p.Id, p.HeightCm);

    /// <summary>His routine: one to five bounces. A man of many bounces has no time for the rest, so he has only them.</summary>
    public static LineRoutine Of(int id)
    {
        int lot = Lot(id, 42), n = lot < 12 ? 1 : lot < 36 ? 2 : lot < 66 ? 3 : lot < 86 ? 4 : 5;
        return new(n, n <= 3 && Lot(id, 43) < 45, n <= 4 && Lot(id, 44) < 45);
    }
}
