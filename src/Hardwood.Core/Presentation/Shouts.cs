using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>The ten touchline shouts (M3 of the 2D match engine, `claude/match-engine-2d-design.md` C; Danny's answer 4,
/// #1027): one-tap moves of the tactic levers the engine already reads every possession. No new engine effect.</summary>
public enum Shout { PushPace, SlowDown, AttackPaint, HuntThrees, CrashGlass, GetBack, Pressure, PackPaint, FeedStar, DoubleStar }

/// <summary>What one shout does, and the words for it.</summary>
/// <param name="Label">The button.</param>
/// <param name="Tip">The tooltip: what it changes, by how much.</param>
/// <param name="Says">The commentary line, after the team's name ("Duke" + " push the pace").</param>
/// <param name="Opposite">The shout it cancels (Push the pace and Slow it down can't both be on), or null.</param>
public sealed record ShoutInfo(Shout Shout, string Label, string Tip, string Says, Shout? Opposite);

/// <summary>
/// A shout that is on: the lever it moved and by how much it actually moved (after the lever's limits), so cancelling
/// puts back exactly that much, even if the slider was moved by hand in between.
/// </summary>
public sealed record ActiveShout(Shout Shout, double Moved, bool? WasDoubling, double PaceFrom = 0, double PaceNormal = Paces.Nba)
{
    /// <summary>Run 545: the seconds played when it was called.</summary>
    public double At { get; init; }
}

/// <summary>Run 545: why a shout can't be called now.</summary>
public enum ShoutBlock { None, TooSoon, Full }

/// <summary>The shouts' rules (pure: they move a <see cref="Tactic"/>'s levers and put them back).</summary>
public static class Shouts
{
    /// <summary>How far each shout moves its lever.</summary>
    public const double PaceStep = 6;   // possessions per 48
    public const int ThreeStep = 20, GlassStep = 25, AggressionStep = 20, StarStep = 20;

    /// <summary>Run 545 (Danny's `danny-match-screen-dec24`, slice 3): how many can be on at once, how long one lasts and how long the
    /// team needs before the next, in seconds of game time.</summary>
    public const int MostOn = 2;
    public const double Lasts = 180, Wait = 45;

    /// <summary>Can <paramref name="s"/> be called now? One that is on can always be called off, and one takes its opposite's place.</summary>
    /// <param name="lastCalled">The seconds played at the last call (calling it off doesn't end the wait), or null.</param>
    public static ShoutBlock Blocked(IReadOnlyList<ActiveShout> active, Shout s, double? lastCalled, double now) =>
        active.Any(a => a.Shout == s) ? ShoutBlock.None
        : lastCalled is { } last && now - last < Wait ? ShoutBlock.TooSoon
        : active.Count(a => a.Shout != Info(s).Opposite) >= MostOn ? ShoutBlock.Full : ShoutBlock.None;

    /// <summary>Would <paramref name="s"/> change anything? Not when its lever is already as far that way as it goes. Changes nothing itself.</summary>
    public static bool Moves(Tactic t, IReadOnlyList<ActiveShout> active, Shout s, double paceNormal = Paces.Nba)
    {
        var copy = new Tactic(); TacticPreset.From(t, "").ApplyTo(copy);
        if (Info(s).Opposite is { } opp && active.FirstOrDefault(a => a.Shout == opp) is { } o) Cancel(copy, o);
        var a = Apply(copy, s, paceNormal);
        return a.Moved != 0 || a.WasDoubling == false;
    }

    /// <summary>Take off the shouts that have worn off by <paramref name="now"/>, putting their levers back; the ones taken off.</summary>
    public static IReadOnlyList<ActiveShout> WearOff(Tactic t, List<ActiveShout> active, double now)
    {
        var over = active.Where(a => now - a.At >= Lasts - 1e-6).ToList();
        foreach (var a in over) { Cancel(t, a); active.Remove(a); }
        return over;
    }

    /// <summary>H437: a pace inside your league's range (<see cref="Paces.Reach"/> either side of its normal). A club that
    /// already plays outside it isn't pulled in: "Slow it down" used to speed an 86 club up to the NBA slider's 88.</summary>
    private static double InRange(double pace, double from, double normal) =>
        Math.Clamp(pace, Math.Min(normal - Paces.Reach, from), Math.Max(normal + Paces.Reach, from));

    public static readonly IReadOnlyList<ShoutInfo> All = new[]
    {
        new ShoutInfo(Shout.PushPace, "Push the pace", $"Pace +{PaceStep:0} (possessions per 48). More fast breaks, more possessions.", "push the pace", Shout.SlowDown),
        new ShoutInfo(Shout.SlowDown, "Slow it down", $"Pace −{PaceStep:0}. Walk it up and use the clock.", "slow it down and work the clock", Shout.PushPace),
        new ShoutInfo(Shout.AttackPaint, "Attack the paint", $"3PT −{ThreeStep} (three-point emphasis). Drives and post touches; the shooters come in closer.", "attack the paint", Shout.HuntThrees),
        new ShoutInfo(Shout.HuntThrees, "Hunt threes", $"3PT +{ThreeStep} (three-point emphasis). Four out, the shooters spread to the arc.", "spread the floor and hunt threes", Shout.AttackPaint),
        new ShoutInfo(Shout.CrashGlass, "Crash the glass", $"Glass +{GlassStep} (offensive glass). More bodies to the rim on a miss, fewer back on defence.", "send everyone to the offensive glass", Shout.GetBack),
        new ShoutInfo(Shout.GetBack, "Get back", $"Glass −{GlassStep} (offensive glass). Sprint back after a shot instead of crashing.", "get back on defence after every shot", Shout.CrashGlass),
        new ShoutInfo(Shout.Pressure, "Pressure the ball", $"Pressure +{AggressionStep} (defensive aggression). Tighter on the ball: more turnovers forced.", "turn up the pressure on the ball", Shout.PackPaint),
        new ShoutInfo(Shout.PackPaint, "Pack the paint", $"Pressure −{AggressionStep} (defensive aggression). Sit back: fewer turnovers forced.", "sag off and pack the paint", Shout.Pressure),
        new ShoutInfo(Shout.FeedStar, "Feed the star", $"Stars +{StarStep} (star usage). Run more of the offence through your best scorers.", "run everything through their star", null),
        new ShoutInfo(Shout.DoubleStar, "Double their star", "Double On. Their best scorer is doubled: he shoots less and worse, his teammates get open looks.", "send a double at the other team's best scorer", null),
    };

    public static ShoutInfo Info(Shout s) => All[(int)s];

    /// <summary>Turn a shout on: move its lever (within its limits) and say how far it moved.</summary>
    public static ActiveShout Apply(Tactic t, Shout s, double paceNormal = Paces.Nba)
    {
        switch (s)
        {
            case Shout.PushPace: case Shout.SlowDown:
            {
                double before = t.Pace;
                t.Pace = InRange(before + (s == Shout.PushPace ? PaceStep : -PaceStep), before, paceNormal);
                return new ActiveShout(s, t.Pace - before, null, before, paceNormal);
            }
            case Shout.AttackPaint: case Shout.HuntThrees:
            {
                int before = t.ThreePointEmphasis;
                t.ThreePointEmphasis = Math.Clamp(t.ThreePointEmphasis + (s == Shout.HuntThrees ? ThreeStep : -ThreeStep), 0, 100);
                return new ActiveShout(s, t.ThreePointEmphasis - before, null);
            }
            case Shout.CrashGlass: case Shout.GetBack:
            {
                int before = t.CrashGlass;
                t.CrashGlass = Math.Clamp(t.CrashGlass + (s == Shout.CrashGlass ? GlassStep : -GlassStep), 0, 100);
                return new ActiveShout(s, t.CrashGlass - before, null);
            }
            case Shout.Pressure: case Shout.PackPaint:
            {
                int before = t.DefensiveAggression;
                t.DefensiveAggression = Math.Clamp(t.DefensiveAggression + (s == Shout.Pressure ? AggressionStep : -AggressionStep), 0, 100);
                return new ActiveShout(s, t.DefensiveAggression - before, null);
            }
            case Shout.FeedStar:
            {
                int before = t.StarUsage;
                t.StarUsage = Math.Clamp(t.StarUsage + StarStep, 0, 100);
                return new ActiveShout(s, t.StarUsage - before, null);
            }
            default:
            {
                bool was = t.DoubleStar;
                t.DoubleStar = true;
                return new ActiveShout(s, 0, was);
            }
        }
    }

    /// <summary>Turn a shout off: put back what it moved (the lever stays within its limits).</summary>
    public static void Cancel(Tactic t, ActiveShout a)
    {
        switch (a.Shout)
        {
            case Shout.PushPace: case Shout.SlowDown: t.Pace = InRange(t.Pace - a.Moved, a.PaceFrom, a.PaceNormal); break;
            case Shout.AttackPaint: case Shout.HuntThrees: t.ThreePointEmphasis = Math.Clamp(t.ThreePointEmphasis - (int)a.Moved, 0, 100); break;
            case Shout.CrashGlass: case Shout.GetBack: t.CrashGlass = Math.Clamp(t.CrashGlass - (int)a.Moved, 0, 100); break;
            case Shout.Pressure: case Shout.PackPaint: t.DefensiveAggression = Math.Clamp(t.DefensiveAggression - (int)a.Moved, 0, 100); break;
            case Shout.FeedStar: t.StarUsage = Math.Clamp(t.StarUsage - (int)a.Moved, 0, 100); break;
            default: t.DoubleStar = a.WasDoubling ?? false; break;
        }
    }

    /// <summary>
    /// Toggle a shout in a set of active ones: on (cancelling its opposite first), or off if it was on. Returns true if
    /// it is now on.
    /// </summary>
    public static bool Toggle(Tactic t, List<ActiveShout> active, Shout s, double paceNormal = Paces.Nba, double now = 0)
    {
        var on = active.FirstOrDefault(a => a.Shout == s);
        if (on != null) { Cancel(t, on); active.Remove(on); return false; }
        if (Info(s).Opposite is { } opp && active.FirstOrDefault(a => a.Shout == opp) is { } o) { Cancel(t, o); active.Remove(o); }
        active.Add(Apply(t, s, paceNormal) with { At = now });
        return true;
    }

    /// <summary>Cancel every active shout, newest first (at the final: shouts are for this game only).</summary>
    public static void ClearAll(Tactic t, List<ActiveShout> active)
    {
        for (int i = active.Count - 1; i >= 0; i--) Cancel(t, active[i]);
        active.Clear();
    }
}

/// <summary>A team's tactics at one moment, to say on the commentary bar what changed since (M3).</summary>
public sealed record TacticSnapshot(OffensiveSystem System, DefensiveScheme Scheme, double Pace, int Threes, int Glass, int Aggression, int Star, bool Double, bool Press = false)
{
    /// <summary>H437: the league's normal pace, so the rail's word fits the league.</summary>
    public double PaceNormal { get; init; } = Paces.Nba;
    public static TacticSnapshot Of(Tactic t, double paceNormal = Paces.Nba) => new(t.System, t.Scheme, t.Pace, t.ThreePointEmphasis, t.CrashGlass, t.DefensiveAggression, t.StarUsage, t.DoubleStar, t.FullCourtPress) { PaceNormal = paceNormal };

    /// <summary>
    /// The changes from <paramref name="before"/> to now, as commentary phrases after the team's name ("switch to a 2-3
    /// zone", "push the pace"). Shouts turned on in between are named as shouts, and their levers aren't named twice.
    /// Small slider nudges (under 3 pace or 10 points) aren't called out.
    /// </summary>
    public List<string> ChangesFrom(TacticSnapshot before, IEnumerable<Shout> newShouts)
    {
        var said = new List<string>();
        var shouts = newShouts.ToHashSet();
        if (System != before.System) said.Add(OffenceWords(System));
        if (Scheme != before.Scheme) said.Add($"switch to {SchemeWords(Scheme)}");
        if (Press != before.Press) said.Add(Press ? "go to the full-court press" : "call off the press"); // run 194
        foreach (var s in shouts.OrderBy(s => (int)s)) said.Add(Shouts.Info(s).Says);
        bool Lever(params Shout[] ss) => ss.Any(shouts.Contains);
        if (!Lever(Shout.PushPace, Shout.SlowDown) && Math.Abs(Pace - before.Pace) >= 3) said.Add(Pace > before.Pace ? "pick up the pace" : "take some air out of the ball");
        if (!Lever(Shout.HuntThrees, Shout.AttackPaint) && Math.Abs(Threes - before.Threes) >= 10) said.Add(Threes > before.Threes ? "look for more threes" : "look to get into the paint");
        if (!Lever(Shout.CrashGlass, Shout.GetBack) && Math.Abs(Glass - before.Glass) >= 10) said.Add(Glass > before.Glass ? "send more to the offensive glass" : "get back after their shots");
        if (!Lever(Shout.Pressure, Shout.PackPaint) && Math.Abs(Aggression - before.Aggression) >= 10) said.Add(Aggression > before.Aggression ? "pressure the ball harder" : "sit back on defence");
        if (!Lever(Shout.FeedStar) && Math.Abs(Star - before.Star) >= 10) said.Add(Star > before.Star ? "go to their best scorers more" : "spread the ball around");
        if (!Lever(Shout.DoubleStar) && Double != before.Double) said.Add(Double ? "send a double at the other team's best scorer" : "stop doubling the other team's best scorer");
        return said;
    }

    public static string OffenceWords(OffensiveSystem s) => s switch
    {
        OffensiveSystem.Balanced => "go back to a balanced offence",
        OffensiveSystem.PickAndRoll => "go to the pick-and-roll",
        OffensiveSystem.Motion => "switch to motion",
        OffensiveSystem.PostCentric => "start going inside to the post",
        OffensiveSystem.PaceAndSpace => "switch to pace and space",
        _ => "clear out for isolations",
    };
    public static string SchemeWords(DefensiveScheme s) => s switch
    {
        DefensiveScheme.Man => "man-to-man",
        DefensiveScheme.SwitchEverything => "switching everything",
        DefensiveScheme.Zone23 => "a 2-3 zone",
        DefensiveScheme.Zone131 => "a 1-3-1 zone",
        DefensiveScheme.MatchUpZone => "a match-up zone",
        _ => "drop coverage",
    };

    /// <summary>One commentary line for a team's changes ("Duke switch to a 2-3 zone and push the pace"), or null.</summary>
    public static string? Line(string team, IReadOnlyList<string> changes) => changes.Count switch
    {
        0 => null,
        1 => $"{team} {changes[0]}",
        _ => $"{team} {string.Join(", ", changes.Take(changes.Count - 1))} and {changes[^1]}",
    };
}
