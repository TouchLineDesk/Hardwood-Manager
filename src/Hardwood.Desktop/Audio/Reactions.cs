using Hardwood.Core.Engine;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.Audio;

/// <summary>The sounds of a game (M6, run 153; design §F): the crowd's reactions, the referee's whistle and the buzzer.
/// The crowd beds are not cues: they loop all game and their mix is set by <see cref="CrowdMix"/>.</summary>
public enum Cue
{
    /// <summary>A home make (cheer-1 or cheer-3, alternating).</summary>
    Cheer,
    /// <summary>A big home moment: a three, a dunk, an and-one, a block, a steal, an away foul or a late lead change (cheer-2).</summary>
    BigCheer,
    /// <summary>Applause: a substitution or a period's end.</summary>
    Applause,
    /// <summary>A fan's whistle at an away free-throw trip (now and then).</summary>
    FanWhistle,
    /// <summary>The crowd is bummed: an away basket, or the home side losing the ball. The bed dips for a moment (no file
    /// yet: Danny's notes have no crowd "aww" to use, so it's the bed's dip, not a sound made in code).</summary>
    Groan,
    /// <summary>A foul called on the home side: the crowd boos the call (run 157). Until the Splice boos land in the intake,
    /// the crowd's own bed swells under the whistle (the mixer plays a <c>crowd-boo-*.ogg</c> as soon as one is embedded).</summary>
    Boo,
    /// <summary>The referee's pea whistle (code-made): every stoppage (run 303: a foul, a dead-ball turnover, out of
    /// bounds, a timeout, a dead-ball substitution, a period's end; see <see cref="Reactions.Stoppages"/>).</summary>
    Whistle,
    /// <summary>The period buzzer (code-made).</summary>
    Buzzer,
    /// <summary>The house erupts: a home dunk, an and-one or a late lead change (run 160; the pack's eruption, else
    /// the big cheer).</summary>
    Erupt,
    /// <summary>The student section's chant and claps (pack only, <c>crowd-student-2</c>): after the house erupts (the
    /// students lead it, run 295), at a timeout, and at an away airball. College home side only (run 295, #1051).</summary>
    Student,
    /// <summary>Run 295 (A2): the student section's "DE-FENSE" stomp while the visitors are in the half court at a close
    /// score, louder late (pack only, <c>crowd-student-1</c>: the stomp; no voiced "DE-FENSE" clip yet).</summary>
    Defence,
    /// <summary>Run 295 (A2): the students behind the basket as a visitor steps to the line (the chant's clip, panned to
    /// that end; pack only).</summary>
    Distract,
    /// <summary>Run 295 (A2): the stomp stops (the visitors' trip is over): the mixer fades any <see cref="Defence"/> out.</summary>
    Hush,
    /// <summary>"Ohh": a home three that rims out in a close game (the pack's file; nothing without it).</summary>
    Oh,
    // The court (run 160; pack only, panned to where the play is; never made in code).
    /// <summary>One dribble while the ball is carried.</summary>
    Bounce,
    /// <summary>A sneaker squeak on a cut, a drive or a closeout.</summary>
    Squeak,
    /// <summary>The net on a made jumper, three or free throw.</summary>
    Swish,
    /// <summary>A finish at the rim off the glass (a made layup).</summary>
    Finish,
    /// <summary>A miss off the rim.</summary>
    Rim,
    /// <summary>A miss off the backboard.</summary>
    Backboard,
    /// <summary>A dunk: the backboard slam.</summary>
    Slam,
    /// <summary>Run 293 (A1): a make that touches the rim on the way in (the rim's clip, lighter and higher, just before the net).</summary>
    RimIn,
    /// <summary>Run 293 (A1): a long miss off the back of the rim (the rim's clip, heavier and lower).</summary>
    BackIron,
    // The band (run 160; pack only).
    /// <summary>The drumline's cadence at a dead ball: before the tip and at each period's end.</summary>
    Drumline,
    /// <summary>The brass section's stab after a big home play.</summary>
    Brass,
    /// <summary>The home band's fight song (fight songs A, run 161): before the tip, at halftime and on a home win. With no
    /// band (the pros) the drumline plays instead.</summary>
    FightSong,
    /// <summary>The song's last strain: after a home run of 8-0 or more, at the next dead ball.</summary>
    FightHit,
}

/// <summary>The home side's run so far, carried from one possession to the next (the band's hit, run 161).</summary>
public sealed class BandRun
{
    /// <summary>Home points since the visitors last scored.</summary>
    public int Points { get; set; }
    /// <summary>The band has already played this run's hit.</summary>
    public bool Played { get; set; }
}

/// <summary>One sound at a time on the possession's playback clock (seconds into the possession on screen).</summary>
public sealed record SoundCue(double T, Cue Kind, double Gain = 1.0, double Pan = 0)
{
    /// <summary>The cues that still play at 4× and 8×: the biggest reactions, the buzzer and the band at a period's end;
    /// run 295 (K63: "repeats itself at speed") adds the students' chant, the boos, the whistle and the net or slam of a
    /// make, so a fast game still tells the plays apart (the dribbles, squeaks and stomp stay 1×/2× sounds).</summary>
    public bool Big => Kind is Cue.BigCheer or Cue.Erupt or Cue.Buzzer or Cue.Drumline or Cue.FightSong
        or Cue.Student or Cue.Boo or Cue.Whistle or Cue.Swish or Cue.Slam or Cue.Hush;

    /// <summary>Run 296 (A3): the band's moment this cue stands for (the tip, a timeout, a run's sting, halftime, a home
    /// win). With a tune for it in Danny's private band folder, that tune plays instead; without one, the cue as before.</summary>
    public BandMoment Moment { get; init; }
}

/// <summary>
/// The reaction schedule for one possession (pure, testable): read from the choreography's <see cref="Choreography.Moments"/>,
/// which are the engine's own events at the time they land on screen. No event, no sound.
/// The crowd belongs to the home side, as the floor does (a neutral site's crowd follows the home side too).
/// Run 157 (Danny's play-test note, Nov 22): boos on a home foul, a cheer on an away foul, a big cheer on a home steal or
/// a dunk, a groan when the home side loses the ball, and a crowd beaten into silence: down <see cref="BlowoutDeficit"/>
/// or more, only the big home plays (and the boos) get a reaction.
/// </summary>
public static class Reactions
{
    /// <summary>Down this many or more, the home crowd has given up on the small things (Danny: "goes quiet when the home
    /// team starts to really get beat hard").</summary>
    public const int BlowoutDeficit = CrowdCalls.BlowoutDeficit;

    /// <param name="students">Run 295 (A2): a college home side brings its student section (the same games as the band:
    /// not the pros, not a national team). The pros' crowd never chants.</param>
    public static List<SoundCue> Plan(Choreography c, bool students = false, bool neutral = false)
    {
        var cues = new List<SoundCue>();
        var input = c.Input;
        // Run 303 (Danny's note B): the referee's whistle at every stoppage, from one list.
        cues.AddRange(Whistles(c));
        if (students) StudentSection(c, cues);
        int home = input.StartHomeScore, away = input.StartAwayScore;
        // A line change (two or more walking on from the scorer's table at once) gets a ripple of applause; a single
        // sub doesn't, or the crowd would clap sixty times a game.
        if (c.Actions.Count(a => a.Tag == "sub") >= 2) cues.Add(new SoundCue(0.4, Cue.Applause, away - home >= BlowoutDeficit ? 0.25 : 0.45));
        var moments = c.Moments;
        for (int i = 0; i < moments.Count; i++)
        {
            var (t, e) = moments[i];
            int hBefore = home, aBefore = away;
            home = e.HomeScore; away = e.AwayScore;
            bool late = e.Period >= input.Periods;
            // Beaten badly as the play happens: the crowd only answers its side's big plays.
            bool beaten = aBefore - hBefore >= BlowoutDeficit;
            switch (e.Kind)
            {
                case PlayKind.Shot when e.Made:
                {
                    bool three = e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree;
                    // K61 C (run 440): on a neutral floor the visitors' end cheers its own basket (no home crowd to groan).
                    if (!e.Home && neutral) { cues.Add(new SoundCue(t, three ? Cue.BigCheer : Cue.Cheer, three ? 0.8 : 0.7)); break; }
                    if (!e.Home) { cues.Add(new SoundCue(t, Cue.Groan, beaten ? 0.35 : three ? 1.0 : 0.7)); break; }
                    // Run 237: the commentary's crowd lines (CrowdCalls) read the same and-one and lead-change rules.
                    bool andOne = CrowdCalls.IsAndOne(moments, i);
                    bool leadChange = CrowdCalls.LateLeadChange(e, input.Periods, hBefore, aBefore);
                    // Run 160: a dunk, an and-one or a late lead change brings the house down (the eruption), and the
                    // students join in unless it's a blowout; a three is the big cheer.
                    bool dunk = Choreography.IsDunk(e);
                    if (dunk || andOne || leadChange)
                    {
                        cues.Add(new SoundCue(t, Cue.Erupt, 1.0));
                        // Run 295 (A2): the students lead it (at once, not after); the pros have no student section.
                        if (students && !beaten) cues.Add(new SoundCue(t + 0.1, Cue.Student, 0.75));
                    }
                    else if (three) cues.Add(new SoundCue(t, Cue.BigCheer, 1.0));
                    else if (!beaten) cues.Add(new SoundCue(t, Cue.Cheer, 1.0));
                    break;
                }
                case PlayKind.Shot when e.Blocked:
                    // The blocker is on the other side from the shooter (e.Home is the shooter's).
                    if (!e.Home) cues.Add(new SoundCue(t, Cue.BigCheer, 1.0));
                    else if (!beaten) cues.Add(new SoundCue(t, Cue.Groan, 0.5));
                    break;
                case PlayKind.Shot when c.Airballs.Contains(e):
                    // Run 295 (A2): an airball. The visitors' draws the house's "ohh" and the students' jeer (no voiced
                    // "AIR-BALL" clip yet: the chant's clip stands in); the home side's, a groan.
                    if (e.Home) { if (!beaten) cues.Add(new SoundCue(t, Cue.Groan, 0.6)); }
                    else
                    {
                        cues.Add(new SoundCue(t, Cue.Oh, 0.7));
                        if (students) cues.Add(new SoundCue(t + 0.6, Cue.Student, 0.8));
                    }
                    break;
                case PlayKind.Shot when e.Home && Math.Abs(hBefore - aBefore) <= 6 && e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree:
                    // Run 160: in a close game, a home three that rims out gets the crowd's "ohh" (the pack's file; nothing
                    // without it). Review: not every missed three, or it's 15–20 a game.
                    cues.Add(new SoundCue(t, Cue.Oh, 0.6));
                    break;
                case PlayKind.Steal:
                    // e.Home is the stealer's side: a home steal brings them up; an away steal is the home side losing it.
                    if (e.Home) cues.Add(new SoundCue(t, Cue.BigCheer, 1.0));
                    else cues.Add(neutral ? new SoundCue(t, Cue.Cheer, 0.8) : new SoundCue(t, Cue.Groan, beaten ? 0.35 : 0.8));   // K61 C
                    break;
                case PlayKind.Turnover:
                    // A dead-ball turnover: the whistle (Whistles), then the home crowd's groan if it was theirs.
                    if (e.Home) cues.Add(new SoundCue(t + 0.2, Cue.Groan, beaten ? 0.35 : 0.7));
                    else if (neutral) cues.Add(new SoundCue(t + 0.2, Cue.Groan, 0.5));   // K61 C (review): the visitors' end groans too
                    break;
                case PlayKind.Foul:
                    // e.Home is the fouler's side. The whistle (Whistles), then the crowd's answer to the call.
                    // K61 C (review): on a neutral floor only one end answers each call, so both reactions are softer.
                    if (e.Home) cues.Add(new SoundCue(t + 0.15, Cue.Boo, beaten || neutral ? 0.6 : 1.0));
                    else if (neutral) cues.Add(new SoundCue(t + 0.15, Cue.Boo, 0.6));
                    else if (!beaten) cues.Add(new SoundCue(t + 0.15, Cue.BigCheer, 0.8));   // Danny: "cheer loudly … the away team fouls"
                    break;
                case PlayKind.FreeThrow:
                {
                    // A fan's whistle as an away shooter steps to the line, on every third possession (now and then, never random).
                    bool firstOfTrip = !(i > 0 && moments[i - 1].E.Kind == PlayKind.FreeThrow && moments[i - 1].E.Actor == e.Actor);
                    if (!e.Home && !beaten && !neutral && firstOfTrip && input.Index % 3 == 0) cues.Add(new SoundCue(Math.Max(0, t - 1.6), Cue.FanWhistle, 0.7));
                    bool lastOfTrip = !(i + 1 < moments.Count && moments[i + 1].E.Kind == PlayKind.FreeThrow && moments[i + 1].E.Actor == e.Actor);
                    // Run 295 (A2): the students behind the basket go up as a visitor steps to the line, and cheer his miss.
                    if (students && !e.Home && !beaten)
                    {
                        if (firstOfTrip) cues.Add(new SoundCue(Math.Max(0, t - 1.4), Cue.Distract, 0.7, FreeThrowPan(c, t)));
                        if (!e.Made) cues.Add(new SoundCue(t + 0.1, Cue.Cheer, 0.55));
                    }
                    if (!lastOfTrip || !e.Made) break;
                    bool leadChange = late && hBefore <= aBefore && home > away;
                    if (e.Home) { if (leadChange) cues.Add(new SoundCue(t, Cue.BigCheer, 0.6)); else if (!beaten) cues.Add(new SoundCue(t, Cue.Cheer, 0.6)); }
                    else if (neutral) cues.Add(new SoundCue(t, Cue.Cheer, 0.5));   // K61 C (review): the visitors' end
                    else if (!beaten) cues.Add(new SoundCue(t, Cue.Groan, 0.4));
                    break;
                }
                case PlayKind.PeriodEnd:
                    cues.Add(new SoundCue(c.HornAt ?? t, Cue.Buzzer, 1.0));   // K93 (run 539): as the clock gets to zero, with the last shot in the air
                    cues.Add(new SoundCue(t + 0.3, Cue.Applause, beaten ? 0.4 : 0.9));
                    break;
            }
        }
        return cues.OrderBy(q => q.T).ToList();
    }

    /// <summary>The court's sounds and the band for one possession (run 160; Danny's note: "zero basketball court noises …
    /// where is the big college band"). Pure: read from the choreography's ball, paths and moments, panned to where the
    /// play is. Nothing here touches the engine or its random stream. Run 293 (A1, Danny's Dec 2 note: "the ball hittign the
    /// rim like you hear in those real march madness broadcasts"): the dribble runs under the handler the whole time he has
    /// it, its tempo from his speed; squeaks come from the drawn paths (a hard stop or a sharp cut); each shot's sound is
    /// read from the engine's result (made, missed, blocked, the zone), with the way it goes in or out a presentation pick
    /// from the game's seed and the possession (never a new engine draw).</summary>
    /// <param name="band">K44 (run 216): only a college game has a band. The pros and national teams get the court's
    /// sounds with no fight song, drumline or brass (a pro PA or a FIBA horn waits for files).</param>
    public static List<SoundCue> Court(Choreography c, bool band = true)
    {
        var cues = new List<SoundCue>();
        var input = c.Input;
        // Before the tip: the home band's fight song (run 161; the drumline when there's no band).
        if (band && input.Index == 0) cues.Add(new SoundCue(0.1, Cue.FightSong, 0.8) { Moment = BandMoment.Pregame });
        // Run 295 (A2): the band plays into a timeout (the song's last strain), as a college band does at every stoppage.
        else if (band && TimeoutAtStart(input)) cues.Add(new SoundCue(0.6, Cue.FightHit, 0.7) { Moment = BandMoment.Timeout });
        Dribbles(c, cues);
        LooseBounces(c, cues);
        Squeaks(c, cues);
        // The rim, the glass and the net where the shot lands.
        double RimX(double t) => c.Ball.LastOrDefault(b => b.Mode == BallMode.Shot && Math.Abs(b.T1 - t) < 0.05)?.Dest.X ?? 47;
        int home = input.StartHomeScore, away = input.StartAwayScore;
        for (int i = 0; i < c.Moments.Count; i++)
        {
            var (t, e) = c.Moments[i];
            int hBefore = home, aBefore = away;
            home = e.HomeScore; away = e.AwayScore;
            switch (e.Kind)
            {
                case PlayKind.Shot when c.Airballs.Contains(e):
                {
                    // Run 295 (A2): an airball touches nothing: the ball hits the floor short of the rim.
                    double pan = Pan(RimX(t));
                    cues.Add(new SoundCue(t + 0.05, Cue.Bounce, 0.7, pan));
                    break;
                }
                case PlayKind.Shot when !e.Blocked:
                {
                    double pan = Pan(RimX(t));
                    ShotSound(e, Pick(input, i), t, pan, cues);
                    if (e.Made)
                    {
                        bool dunk = Choreography.IsDunk(e);
                        bool leadChange = e.Period >= input.Periods && hBefore <= aBefore && home > away;
                        // The brass after a home dunk or a late lead change (not in a blowout).
                        if (band && e.Home && (dunk || leadChange) && aBefore - hBefore < BlowoutDeficit) cues.Add(new SoundCue(t + 0.5, Cue.Brass, 0.7));
                    }
                    break;
                }
                case PlayKind.FreeThrow:
                {
                    // A free throw: mostly the net; one in five rattles in; a miss off the front or the back of the rim.
                    double pan = Pan(RimX(t)), u = Pick(input, i);
                    if (e.Made) { if (u < 0.2) cues.Add(new SoundCue(t - RimInLead, Cue.RimIn, 0.5, pan)); cues.Add(new SoundCue(t, Cue.Swish, 0.7, pan)); }
                    else cues.Add(new SoundCue(t, u < 0.4 ? Cue.BackIron : Cue.Rim, 0.7, pan));
                    break;
                }
                case PlayKind.PeriodEnd when band:
                {
                    // The band strikes up at the break (after the buzzer and the applause): the fight song at halftime and
                    // when the home side has won (run 161), else the drumline.
                    bool half = input.Periods >= 2 && e.Period == input.Periods / 2;
                    bool over = e.Period >= input.Periods && e.HomeScore != e.AwayScore;
                    bool song = half || over && e.HomeScore > e.AwayScore;
                    if (!over || song)
                        cues.Add(new SoundCue(t + (over ? 1.5 : 1.2), song ? Cue.FightSong : Cue.Drumline, 0.8)
                        { Moment = over && song ? BandMoment.Postgame : half ? BandMoment.Halftime : BandMoment.None });
                    break;
                }
            }
        }
        return cues.OrderBy(q => q.T).ToList();
    }

    /// <summary>K93 (run 539): the referee's whistle at a period's end follows the horn; when the clock ran out on a call (a
    /// foul and its free throws, a turnover), it comes once that is played out, with the period's line.</summary>
    public static double EndWhistle(Choreography c, double endAt) =>
        (c.HornAt is { } horn && !c.Moments.Any(m => m.T >= horn - 0.1 && m.E.Kind is PlayKind.Foul or PlayKind.Turnover or PlayKind.FreeThrow) ? horn : endAt) + HornWhistleAfter;

    /// <summary>Run 303 (Danny's note B): the kinds of stoppage the referee whistles.</summary>
    public enum Stop { Foul, Turnover, OutOfBounds, Timeout, Substitution, PeriodEnd }

    /// <summary>Run 303: a timeout's or a dead-ball change's whistle comes this long into the possession (as the line is said).</summary>
    public const double StartWhistleAt = 0.05;
    /// <summary>Run 303: at a period's end the referee's whistle follows the horn by this long (s).</summary>
    public const double HornWhistleAfter = 0.45;
    /// <summary>Run 303: two stoppages closer than this (s) share one whistle (a timeout and the subs made in it).</summary>
    public const double WhistleMerge = 0.5;

    /// <summary>
    /// Run 303 (Danny's note `danny-playtest-dec3-v0287`, B: "need whistles to be consistent. out of bounds, fouls, time
    /// outs, end of halfs/quarters"): every stoppage the engine records in this possession, at the time it shows on
    /// screen: a foul (in play or on a free-throw trip), a dead-ball turnover (a violation, a ball thrown away), a miss
    /// nobody rebounded going out of bounds (<see cref="Choreography.OutOfBounds"/>), a timeout (a coach's or the media
    /// timeout), a substitution at a dead ball, and each period's end (the final horn too). A steal is a live ball: no
    /// whistle. Pure.
    /// </summary>
    public static List<(double T, Stop Kind)> Stoppages(Choreography c)
    {
        var s = new List<(double T, Stop Kind)>();
        var input = c.Input;
        if (TimeoutAtStart(input)) s.Add((StartWhistleAt, Stop.Timeout));
        // A change at a dead ball (not between periods, and not the engine's live-ball sub after a rebound or a steal).
        if (input.How is PossessionStart.DeadBall or PossessionStart.AfterMake && c.Actions.Any(a => a.Tag == "sub"))
            s.Add((StartWhistleAt, Stop.Substitution));
        foreach (var (t, e) in c.Moments)
            switch (e.Kind)
            {
                case PlayKind.Foul: s.Add((t, Stop.Foul)); break;
                case PlayKind.Turnover: s.Add((t, Stop.Turnover)); break;
                case PlayKind.PeriodEnd: s.Add((EndWhistle(c, t), Stop.PeriodEnd)); break;
            }
        foreach (var t in c.OutOfBounds) s.Add((t, Stop.OutOfBounds));
        return s.OrderBy(x => x.T).ToList();
    }

    /// <summary>Run 303 (B): one whistle per stoppage (<see cref="Stoppages"/>); stoppages within <see cref="WhistleMerge"/>
    /// s of each other share one blast.</summary>
    public static List<SoundCue> Whistles(Choreography c)
    {
        var cues = new List<SoundCue>();
        foreach (var (t, _) in Stoppages(c))
            if (cues.Count == 0 || t - cues[^1].T >= WhistleMerge) cues.Add(new SoundCue(t, Cue.Whistle, 1.0));
        return cues;
    }

    private static double Pan(double x) => Math.Clamp((x - 47) / 47.0, -1, 1) * 0.8;

    /// <summary>Run 295: the end a free throw at <paramref name="t"/> is shot at (its ball's rim), as a pan.</summary>
    private static double FreeThrowPan(Choreography c, double t) =>
        Pan(c.Ball.Where(b => b.FreeThrow && b.T1 >= t - 0.05).Select(b => b.Dest.X).DefaultIfEmpty(47).First());

    /// <summary>Run 295 (A2): the possession starts out of a timeout (a coach's or the college media timeout), as the live
    /// page says it (<c>LiveGameViewModel.TimeoutLine</c> and <c>MediaLine</c>).</summary>
    public static bool TimeoutAtStart(PossessionInput input) =>
        input.Notes.Any(n => n.StartsWith("Timeout, ", StringComparison.Ordinal) || n.StartsWith("MEDIA TIMEOUT", StringComparison.Ordinal));

    /// <summary>Run 295 (A2): within this margin the students chant "DE-FENSE" on some of the visitors' trips; late (the
    /// last period) and within <see cref="ChantLateMargin"/>, on most of them, and louder; trailing by more, not at all.</summary>
    public const int ChantMargin = 10, ChantLateMargin = 6;
    /// <summary>Run 295: the share of the visitors' half-court trips the students chant on (a close game; late and close).</summary>
    public const double ChantShare = 0.45, ChantLateShare = 0.85;
    /// <summary>Run 295: the share when the home side leads by more than <see cref="ChantMargin"/> (the game's won).</summary>
    public const double ChantAheadShare = 0.25;
    /// <summary>Run 295: a half-court trip shorter than this (s) has no time for the chant.</summary>
    public const double ChantMinWindow = 4;

    /// <summary>
    /// Run 295 (A2, Danny's Dec 2 note: "i dont hear a student section, designated chants"): the student section's own
    /// sounds for one possession, from the choreography's windows. "DE-FENSE" (the stomp) from when the visitors set up
    /// in the half court (the set's first action) until their trip ends, on some trips in a close game, most late
    /// and close (louder), a few when well ahead (softer), none when well behind; a cheer out of a timeout. Pure; the share is a hash of the seed and the possession.
    /// </summary>
    private static void StudentSection(Choreography c, List<SoundCue> cues)
    {
        var input = c.Input;
        if (TimeoutAtStart(input)) cues.Add(new SoundCue(0.3, Cue.Student, 0.7));
        if (c.HomeOffense || c.SetAction == null) return;
        double from = c.Actions.Where(a => a.Tag == c.SetAction).Select(a => a.T).DefaultIfEmpty(double.NaN).First();
        // Review (run 295): the stomp stops at a whistle too (a foul sends the visitors to the line: a dead ball).
        double until = Math.Min(c.DefenceUntil, c.Moments.Where(m => m.E.Kind is PlayKind.Foul or PlayKind.FreeThrow or PlayKind.PeriodEnd)
            .Select(m => m.T).Concat(c.OutOfBounds).DefaultIfEmpty(double.MaxValue).Min());   // run 303: an out-of-bounds whistle too
        if (double.IsNaN(from) || until - from < ChantMinWindow) return;
        int margin = input.StartHomeScore - input.StartAwayScore;
        int period = input.Events.FirstOrDefault()?.Period ?? 1;
        bool late = period >= input.Periods;
        bool lateClose = late && Math.Abs(margin) <= ChantLateMargin;
        // Trailing by more than the margin, the section has gone quiet; well ahead, it still chants now and then, softer.
        if (margin < -ChantMargin) return;
        bool ahead = margin > ChantMargin;
        if (Pick(input, 101) >= (lateClose ? ChantLateShare : ahead ? ChantAheadShare : ChantShare)) return;
        cues.Add(new SoundCue(from, Cue.Defence, lateClose ? 0.9 : ahead ? 0.5 : late ? 0.75 : 0.6));
        cues.Add(new SoundCue(until, Cue.Hush, 1));
    }

    /// <summary>Run 293 (A1): a make's touch on the rim (or the glass) comes this long before the net.</summary>
    public const double RimInLead = 0.12;

    /// <summary>
    /// Run 293 (A1): the sound of one unblocked shot, from the engine's result. A make always ends in the net at the
    /// moment it lands (a dunk's slam, a layup off the glass or through, a jumper's swish, now and then after the rim or a
    /// bank); a miss never sounds the net (the rim out, the back iron on a long one, the glass on a short one). <paramref name="u"/>
    /// is the presentation pick in [0, 1).
    /// </summary>
    public static void ShotSound(PlayEvent e, double u, double t, double pan, List<SoundCue> cues)
    {
        bool three = e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree;
        bool mid = e.Zone is ShotZone.ShortMid or ShotZone.LongMid;
        if (e.Made)
        {
            if (Choreography.IsDunk(e)) { cues.Add(new SoundCue(t, Cue.Slam, 1.0, pan)); return; }
            if (e.Zone == ShotZone.Rim) { cues.Add(new SoundCue(t, u < 0.55 ? Cue.Finish : Cue.Swish, u < 0.55 ? 1.0 : 0.8, pan)); return; }
            // A jumper: clean (most), in off the rim, or (from mid-range) off the glass.
            if (mid && u >= 0.85) cues.Add(new SoundCue(t - RimInLead, Cue.Backboard, 0.55, pan));
            else if (u >= (three ? 0.75 : 0.65)) cues.Add(new SoundCue(t - RimInLead, Cue.RimIn, 0.6, pan));
            cues.Add(new SoundCue(t, Cue.Swish, 1.0, pan));
            return;
        }
        if (e.Zone == ShotZone.Rim)
        {
            // A missed layup: off the glass and out, or rolled off the rim.
            if (u < 0.5) { cues.Add(new SoundCue(t, Cue.Backboard, 0.9, pan)); cues.Add(new SoundCue(t + 0.15, Cue.Rim, 0.55, pan)); }
            else cues.Add(new SoundCue(t, Cue.Rim, 0.9, pan));
            return;
        }
        if (three) { cues.Add(new SoundCue(t, u < 0.4 ? Cue.BackIron : Cue.Rim, 0.95, pan)); return; }
        cues.Add(new SoundCue(t, u < 0.25 ? Cue.Backboard : u < 0.5 ? Cue.BackIron : Cue.Rim, 0.9, pan));
    }

    /// <summary>Run 293 (A1): the presentation pick for the possession's <paramref name="moment"/>-th moment, in [0, 1): a
    /// hash of the game's seed, the possession and the moment (never the engine's random stream).</summary>
    public static double Pick(PossessionInput input, int moment)
    {
        ulong z = input.Seed ^ 0x9E3779B97F4A7C15UL * (ulong)(input.Index + 1) ^ 0xBF58476D1CE4E5B9UL * (ulong)(moment + 7);
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 11) * (1.0 / (1UL << 53));
    }

    /// <summary>The first <see cref="LoudBounces"/> dribbles of a possession play at full strength; later ones softer (run
    /// 281 kept 8 and dropped the rest; run 293 keeps the rhythm going under the crowd instead).</summary>
    public const int LoudBounces = 8;

    /// <summary>
    /// Run 293 (A1): the dribble under the handler, the whole time he has the ball on the floor: a hand's rhythm whose gap
    /// follows his speed (about 0.55 s standing, 0.32 s at a sprint) and drifts a little by the possession's index, every
    /// other bounce softer. No dribble while a man is out of bounds (an inbound), at the line, or holding it for a
    /// moment (a rebound before the outlet, a catch and shoot).
    /// </summary>
    private static void Dribbles(Choreography c, List<SoundCue> cues)
    {
        int bounces = 0;
        // Run 559 (MV4): the ball on the court is drawn bouncing, so what is heard is what is seen: each time it meets the floor, a bounce pass too.
        if (c.Drawn is { } drawn)
        {
            foreach (var b in drawn.Bounces.OrderBy(b => b.T))
            {
                if (b.T >= c.Length) break;
                double gain = b.Holder < 0 ? 0.75 : (bounces % 2 == 0 ? 0.8 : 0.62) * (bounces < LoudBounces ? 1 : 0.7);
                cues.Add(new SoundCue(b.T, Cue.Bounce, gain, Pan(b.At.X)));
                bounces++;
            }
            return;
        }
        // Run 380: one man's hold drawn as two segments back to back (the play moved on while he kept it) is one hold:
        // two 0.5 s halves made no bounce, and a quick inbound after a make left the court silent for 4 s.
        var holds = new List<(int Holder, double T0, double T1)>();
        foreach (var b in c.Ball.Where(b => b.Mode == BallMode.Held && b.Holder >= 0 && !b.FreeThrow))
            if (holds.Count > 0 && holds[^1].Holder == b.Holder && Math.Abs(holds[^1].T1 - b.T0) < 0.05) holds[^1] = (b.Holder, holds[^1].T0, b.T1);
            else holds.Add((b.Holder, b.T0, b.T1));
        foreach (var b in holds.Where(h => h.T1 - h.T0 >= MinDribbleHold))
            for (double t = b.T0 + 0.3; t < b.T1 - 0.1; bounces++)
            {
                var at = c.PositionOf(b.Holder, t);
                if (at.X > 1.5 && at.X < 92.5 && at.Y > 1 && at.Y < 49)
                {
                    double gain = (bounces % 2 == 0 ? 0.8 : 0.62) * (bounces < LoudBounces ? 1 : 0.7);
                    cues.Add(new SoundCue(t, Cue.Bounce, gain, Pan(at.X)));
                }
                var (vx, vy) = c.VelocityOf(b.Holder, t);
                t += DribbleGap(c.Input.Index, bounces, Math.Sqrt(vx * vx + vy * vy));
            }
    }

    /// <summary>
    /// Run 293 (A1): a ball nobody has bounces on the floor: after a make it drops through and bounces away under the
    /// basket until it's picked up for the inbound; a long loose ball bounces as it's chased. The bounces come quicker and
    /// softer each time, from where the ball is.
    /// </summary>
    private static void LooseBounces(Choreography c, List<SoundCue> cues)
    {
        if (c.Drawn != null) return;   // run 559: heard with the dribbles, from the ball as drawn
        foreach (var b in c.Ball.Where(b => b.Mode == BallMode.Loose && b.T1 - b.T0 >= 0.8))
        {
            double t = b.T0 + 0.35, gap = 0.5, gain = 0.7;
            for (int k = 0; k < 6 && t < b.T1 - 0.1; k++, t += gap, gap *= 0.82, gain *= 0.72)
            {
                double u = (t - b.T0) / (b.T1 - b.T0);
                cues.Add(new SoundCue(t, Cue.Bounce, gain, Pan(Spot.Lerp(b.From, b.Dest, u).X)));
            }
        }
    }

    /// <summary>A hold shorter than this (s) is a catch (and shoot, or pass on), not a dribble (run 293; run 160's was 0.5).
    /// The first bounce comes 0.3 s after the catch.</summary>
    public const double MinDribbleHold = 0.6;

    /// <summary>
    /// Run 293 (A1): sneaker squeaks where a drawn man plants: a hard stop (from 11+ ft/s to under 5 within 0.3 s) or a
    /// sharp cut (55°+ at 9+ ft/s). The strongest few, at least <see cref="SqueakSpacing"/> s apart, at most
    /// <see cref="MaxSqueaks"/> a possession; the cuts, drives and closeouts the play names fill in where the paths have none.
    /// </summary>
    private static void Squeaks(Choreography c, List<SoundCue> cues)
    {
        var found = new List<(double T, double Strength, int Slot)>();
        double len = c.Length;
        for (int s = 0; s < 10; s++)
            for (double t = 0.3; t < len - 0.2; t += 0.1)
            {
                var (ax, ay) = c.VelocityOf(s, t - 0.15);
                var (bx, by) = c.VelocityOf(s, t + 0.15);
                double sa = Math.Sqrt(ax * ax + ay * ay), sb = Math.Sqrt(bx * bx + by * by);
                if (sa >= 11 && sb < 5) { found.Add((t, sa - sb, s)); continue; }
                if (sa >= 9 && sb >= 9)
                {
                    double cos = (ax * bx + ay * by) / (sa * sb);
                    if (cos <= Math.Cos(55 * Math.PI / 180)) found.Add((t, Math.Min(sa, sb) * (1 - cos), s));
                }
            }
        foreach (var a in c.Actions.Where(a => a.Tag is "cut" or "drive" or "attack-paint" or "hedge" or "switch" && a.Slot >= 0))
            found.Add((a.T + 0.1, 0.5, a.Slot));
        // The bodies landing on a rebound (the strongest squeak of a trip).
        foreach (var (t, e) in c.Moments.Where(m => m.E.Kind is PlayKind.OffensiveRebound or PlayKind.DefensiveRebound))
            if (Array.IndexOf(c.Players, e.Actor) is var slot and >= 0) found.Add((t + 0.05, 30, slot));
        // Run 559: a man who catches it and goes straight up (or moves it straight on) plants his feet.
        if (c.Drawn is { } drawn) foreach (var (t, slot) in drawn.Plants) found.Add((t, 20, slot));
        var kept = new List<(double T, double Strength, int Slot)>();
        foreach (var f in found.OrderByDescending(f => f.Strength))
        {
            if (kept.Count >= MaxSqueaks) break;
            if (kept.Any(k => Math.Abs(k.T - f.T) < SqueakSpacing)) continue;
            kept.Add(f);
        }
        foreach (var k in kept)
            cues.Add(new SoundCue(k.T, Cue.Squeak, Math.Clamp(0.45 + k.Strength / 40, 0.45, 0.8), Pan(c.PositionOf(k.Slot, k.T).X)));
    }

    /// <summary>Squeaks at least this far apart (s), so a hard stop by two men at once is one sound.</summary>
    public const double SqueakSpacing = 0.6;
    /// <summary>At most this many squeaks a possession.</summary>
    public const int MaxSqueaks = 6;

    /// <summary>The gap after the k-th dribble of a possession (run 281: 0.36–0.48 s in five steps; run 293: from the
    /// handler's speed, 0.55 s standing to 0.32 s at 20+ ft/s, with the same small drift).</summary>
    public static double DribbleGap(int possession, int k, double speed = 8)
    {
        double basis = 0.55 - 0.0115 * Math.Clamp(speed, 0, 20);
        return basis + 0.03 * (((possession * 3 + k * 2) % 5) - 2);
    }

    /// <summary>
    /// The band's hit (run 161, fight songs plan): after a home run of 8-0 or more, the song's last strain at the next dead
    /// ball (a foul, a dead-ball turnover or a period's end), once a run. <paramref name="run"/> carries the run from one
    /// possession to the next. Not in a blowout loss (the home side still down 15 or more).
    /// </summary>
    public static List<SoundCue> Band(Choreography c, BandRun run)
    {
        var cues = new List<SoundCue>();
        int home = c.Input.StartHomeScore, away = c.Input.StartAwayScore;
        foreach (var (t, e) in c.Moments)
        {
            if (e.AwayScore > away) { run.Points = 0; run.Played = false; }
            else if (e.HomeScore > home) run.Points += e.HomeScore - home;
            home = e.HomeScore; away = e.AwayScore;
            bool dead = e.Kind is PlayKind.Foul or PlayKind.Turnover or PlayKind.PeriodEnd;
            bool over = e.Kind == PlayKind.PeriodEnd && e.Period >= c.Input.Periods && home != away;
            if (dead && !over && run.Points >= 8 && !run.Played && away - home < BlowoutDeficit)
            {
                cues.Add(new SoundCue(t + 0.6, Cue.FightHit, 0.8) { Moment = BandMoment.Sting });
                run.Played = true;
            }
        }
        return cues;
    }

    /// <summary>The speed rules (design §F): at 1× and 2× everything plays; at 4× and 8× only the biggest reactions and the
    /// buzzer; Key moments plays everything.</summary>
    public static bool Plays(SoundCue cue, double rate, bool keyMoments) => keyMoments || rate <= 2 || cue.Big;
}
