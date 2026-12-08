using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>One instruction as the Tactics rail says it: a short label, a word or two, and its sentence for the tooltip.</summary>
public sealed record RailWord(string Label, string Value, string Tip);

/// <summary>
/// Run 309 (Tactics overhaul T5, `claude/tactics-overhaul-design.md`): the Tactics rail's short words in one place, so
/// the Tactics page (run 306), the live game's shouts and tactics drawer and the halftime read all say the same thing.
/// Pure: it reads a <see cref="Tactic"/> and changes nothing.
/// </summary>
public static class RailWords
{
    /// <summary>The words a 0–100 lever reads as: under 35, 35–65, over 65.</summary>
    public static string Describe(double v, string low, string mid, string high) => v < 35 ? low : v > 65 ? high : mid;

    /// <summary>H437 (run 374): the pace steps' own words, against your league's normal.</summary>
    public static string Pace(double pace, double normal = Paces.Nba) => Paces.Word(pace, normal);
    public static string Threes(double v) => Describe(v, "Inside-out", "Balanced", "Let it fly");
    public static string Glass(double v) => Describe(v, "Get back", "Balanced", "Crash the glass");
    public static string Pressure(double v) => Describe(v, "Contain", "Balanced", "Gamble");
    public static string Stars(double v) => Describe(v, "Share the ball", "Balanced", "Feed the stars");

    /// <summary>The OFFENCE box's words: Pace, 3PT, Glass, Stars.</summary>
    public static IReadOnlyList<RailWord> Offence(Tactic t, bool college = false, double paceNormal = Paces.Nba) => new[]
    {
        new RailWord("Pace", Pace(t.Pace, paceNormal), TacticsGuide.SliderLine(TacticsGuide.Slider.Pace, t.Pace, t.System, college, t.FullCourtPress, paceNormal)),
        new RailWord("3PT", Threes(t.ThreePointEmphasis), TacticsGuide.SliderLine(TacticsGuide.Slider.ThreeEmphasis, t.ThreePointEmphasis)),
        new RailWord("Glass", Glass(t.CrashGlass), TacticsGuide.SliderLine(TacticsGuide.Slider.CrashGlass, t.CrashGlass)),
        new RailWord("Stars", Stars(t.StarUsage), TacticsGuide.SliderLine(TacticsGuide.Slider.StarUsage, t.StarUsage)),
    };

    /// <summary>The DEFENCE box's words: Pressure, Stopper, Double (when on) and Press (college).</summary>
    public static IReadOnlyList<RailWord> Defence(Tactic t, IEnumerable<Player> roster, bool college = false, string pressTip = "")
    {
        var w = new List<RailWord> { new("Pressure", Pressure(t.DefensiveAggression), TacticsGuide.SliderLine(TacticsGuide.Slider.Aggression, t.DefensiveAggression, college: college)) };
        var stopper = t.StarStopperId is { } sid ? roster.FirstOrDefault(p => p.Id == sid) : null;
        w.Add(new RailWord("Stopper", stopper?.LastName ?? "None", stopper == null ? "Normal matchups: nobody is assigned to their best scorer." : $"{stopper.Name} guards their best scorer."));
        if (t.DoubleStar) w.Add(new RailWord("Double", "On", "Their best scorer is double-teamed: he shoots less and worse; his teammates get open looks."));
        if (college) w.Add(new RailWord("Press", t.FullCourtPress ? "On" : "Off",
            "Full-court press after every basket: more turnovers and a faster game, but a broken press gives up layups and tires your players." + (pressTip.Length > 0 ? " " + pressTip : "")));
        return w;
    }

    /// <summary>The rail word a shout moves ("Pace", "3PT", "Glass", "Pressure", "Stars", "Double").</summary>
    public static string LabelOf(Shout s) => s switch
    {
        Shout.PushPace or Shout.SlowDown => "Pace",
        Shout.AttackPaint or Shout.HuntThrees => "3PT",
        Shout.CrashGlass or Shout.GetBack => "Glass",
        Shout.Pressure or Shout.PackPaint => "Pressure",
        Shout.FeedStar => "Stars",
        _ => "Double",
    };

    /// <summary>Which box a shout belongs to: the offence's levers, or the defence's.</summary>
    public static bool IsOffence(Shout s) => s is not (Shout.Pressure or Shout.PackPaint or Shout.DoubleStar);

    /// <summary>A shout's lever as the rail reads it now ("Pace Fast", "Double On").</summary>
    public static string Now(Shout s, TacticSnapshot t) => $"{LabelOf(s)} {ValueOf(LabelOf(s), t)}";

    private static string ValueOf(string label, TacticSnapshot t) => label switch
    {
        "Pace" => Pace(t.Pace, t.PaceNormal),
        "3PT" => Threes(t.Threes),
        "Glass" => Glass(t.Glass),
        "Pressure" => Pressure(t.Aggression),
        "Stars" => Stars(t.Star),
        _ => t.Double ? "On" : "Off",
    };

    private static string NumberOf(string label, TacticSnapshot t) => label switch
    {
        "Pace" => $"{t.Pace:0}",
        "3PT" => $"{t.Threes}",
        "Glass" => $"{t.Glass}",
        "Pressure" => $"{t.Aggression}",
        "Stars" => $"{t.Star}",
        _ => "",
    };

    /// <summary>
    /// What changed between two moments, in the rail's words with the numbers: "Pace Normal → Fast (99 → 105)",
    /// "3PT Balanced (50 → 70)" when the word holds, "Double Off → On". Empty when nothing moved.
    /// </summary>
    public static List<string> Changes(TacticSnapshot a, TacticSnapshot b)
    {
        var said = new List<string>();
        foreach (var label in new[] { "Pace", "3PT", "Glass", "Pressure", "Stars", "Double" })
        {
            string na = NumberOf(label, a), nb = NumberOf(label, b), wa = ValueOf(label, a), wb = ValueOf(label, b);
            if (label == "Double") { if (wa != wb) said.Add($"Double {wa} → {wb}"); continue; }
            if (na == nb) continue;
            said.Add(wa == wb ? $"{label} {wb} ({na} → {nb})" : $"{label} {wa} → {wb} ({na} → {nb})");
        }
        return said;
    }

    /// <summary>A system or scheme as the rail names it (its proper name, not lower-cased).</summary>
    public static string Name(OffensiveSystem s) => Systems.Name(s);
    public static string Name(DefensiveScheme s) => Systems.Name(s);
}
