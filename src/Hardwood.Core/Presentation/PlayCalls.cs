namespace Hardwood.Core.Presentation;

/// <summary>
/// Run 305 (Danny's note `danny-playtest-dec3-v0287`, A: "there does not seem to be a fluidity to the offensive side
/// either - do they run formation plays or is it just random spacing and passing"): the short name a coach calls for each
/// half-court action the match view draws (<see cref="PossessionChoreographer.ActionsOf"/>), shown on the floor as the
/// play call. Each name describes what is actually drawn, so a call never promises a play the markers don't run.
/// </summary>
public static class PlayCalls
{
    private static readonly Dictionary<string, string> Names = new()
    {
        // Pick and roll: the ball screen up top, on the side, or out of horns (a big at each elbow).
        ["pnr-high"] = "HIGH PNR",
        ["pnr-side"] = "SIDE PNR",
        ["pnr-horns"] = "HORNS",
        // Motion: a down screen and a cut, a backdoor cut with a flare, a UCLA cut off the high post.
        ["down-screen"] = "PINDOWN",
        ["back-cut"] = "BACKDOOR",
        ["ucla-cut"] = "UCLA",
        // Post: the entry to the block, high-low, guards splitting the post.
        ["post-entry"] = "POST UP",
        ["high-low"] = "HIGH-LOW",
        ["post-split"] = "SPLIT POST",
        // Pace and space: four out and drive, the baseline drive with the hammer screen, a dribble handoff.
        ["drive-kick"] = "5-OUT DRIVE",
        ["hammer"] = "HAMMER",
        ["handoff"] = "DHO",
        // Isolation: the wing, up top with both sides cleared, the elbow.
        ["iso-wing"] = "ISO WING",
        ["iso-top"] = "ISO TOP",
        ["iso-elbow"] = "ISO ELBOW",
    };

    /// <summary>A walked-up trip that shot before its set had time to run (the first look off the formation).</summary>
    public const string Early = "EARLY";

    /// <summary>The call for an action tag; <paramref name="drag"/>: the four-out drive run off an early drag screen in
    /// transition. Unknown tags are shown upper-cased.</summary>
    public static string Name(string action, bool drag = false) =>
        drag && action == "drive-kick" ? "DRAG" : Names.TryGetValue(action, out var n) ? n : action.Replace('-', ' ').ToUpperInvariant();

    /// <summary>Every call a system can show, in its action order.</summary>
    public static IReadOnlyList<string> Of(Hardwood.Core.Model.OffensiveSystem s) =>
        PossessionChoreographer.ActionsOf(s).Select(a => Name(a)).ToList();
}
