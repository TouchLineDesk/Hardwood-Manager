using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>
/// H437 (run 374): a pace is named against the league it's played in. The NBA's clubs play 99 possessions per 48, a
/// college program about 90 and every other club about 86 (<c>CollegeWorld</c>, <c>GameWorld</c>), so one NBA scale read
/// "Crawl" for nearly everyone else, and the assistant's "Normal" was the fastest game in the league.
/// </summary>
public static class Paces
{
    public const double Nba = 99, College = 90, Elsewhere = 86;

    /// <summary>The five steps, as possessions from the league's normal.</summary>
    public static readonly (string Label, double Offset)[] Steps = { ("Crawl", -9), ("Slow", -5), ("Normal", 0), ("Fast", 5), ("Run", 10) };

    /// <summary>How far from the league's normal the slider and the shouts reach.</summary>
    public const double Reach = 11;

    /// <summary>The step a pace sits on (nearest).</summary>
    public static int Index(double pace, double normal = Nba) => Enumerable.Range(0, Steps.Length).MinBy(i => Math.Abs(Steps[i].Offset - (pace - normal)));
    public static string Word(double pace, double normal = Nba) => Steps[Index(pace, normal)].Label;

    /// <summary>A pace carried from one league's scale to another's on the same step. One faster than the slider
    /// reaches was set on the NBA's scale (a relegated club's 99, an old save's 108 abroad), so it keeps its NBA step: 99 is
    /// Normal, 108 is Run. One slower than it reaches becomes Normal.</summary>
    public static double Carry(double pace, double from, double to) => pace > from + Reach ? to + Math.Clamp(pace - Nba, -Reach, Reach) : pace < from - Reach ? to : pace + (to - from);

    /// <summary>Your club changed leagues: its pace, the set-up you kept from a hand-over and your presets keep their step.</summary>
    public static void Move(Tactic t, double from, double to)
    {
        t.Pace = Carry(t.Pace, from, to);
        if (t.Own is { } own) own.Pace = Carry(own.Pace, from, to);
        foreach (var p in t.Presets) p.Pace = Carry(p.Pace, from, to);
    }
}
