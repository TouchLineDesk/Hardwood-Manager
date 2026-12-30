using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V17 (`claude/danny-pixel-100-ideas-dec28.md`, 45, 46, 48, 50): what a man says with his hands once a play is over: three fingers for a long three, a finger at the man who passed it to him, palms up to the
/// referee after a foul he is given, a hand out to the shooter between two free throws. All read from what happened, a few of each a game, and poses only: nobody is moved for them.
/// </summary>
public static class PixelGestures
{
    /// <summary>A three from here out (ft from the rim, as drawn) is a deep one: two feet behind the NBA's line. The engine keeps no distance of its own, and the picture's threes end a little over 26 ft out, unless one is thrown up at the horn.</summary>
    public const double Deep = 25.75;
    /// <summary>How long each lasts (s). The trip a basket ends is over 0.8 s after it, so the first two run on into the next one (<see cref="Next"/>).</summary>
    public const double Fingers = 1.4, Thanks = 1.1, Palms = 1.1, Slap = 0.65;
    /// <summary>One in this many: assisted baskets he points for, fouls he can't believe.</summary>
    public const int PointsOneIn = 3, PleadsOneIn = 3;

    /// <summary>A steady choice for a moment of a game: the same every time it is drawn, and nothing to do with the simulation's numbers.</summary>
    internal static bool OneIn(int n, Choreography c, int salt) { unchecked { uint h = 2166136261; foreach (uint v in new[] { (uint)c.Input.Seed, (uint)(c.Input.Seed >> 32), (uint)c.Input.Index, (uint)salt }) for (int i = 0; i < 4; i++) { h ^= v >> 8 * i & 255; h *= 16777619; } h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return h % (uint)n == 0; } }

    /// <summary>A foul he may well have meant: his side is behind in the last two minutes, by no more than it can still make up (<see cref="LateGame"/> fouls down 12 at most). Nobody pleads after one.</summary>
    public static bool OnPurpose(PlayEvent e, int periods) => e.Period >= periods && e.Clock <= 120 && (e.Home ? e.AwayScore - e.HomeScore : e.HomeScore - e.AwayScore) is > 0 and <= 12;

    /// <summary>Adds a trip's gestures; one that takes the place of arms in the air takes them down.</summary>
    public static void Add(Choreography c, List<PixelBeats.Beat> all)
    {
        foreach (var s in c.Ball)
        {
            if (s.Mode != BallMode.Shot || s.Holder < 0 || s.FreeThrow || PixelBeats.ShotOf(c, s) is not { Made: true } e || Array.IndexOf(c.Players, e.Actor) != s.Holder) continue;
            double far = c.PositionOf(s.Holder, s.T0).DistanceTo(new Spot(s.Holder < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25)), t = s.T1;
            PixelBeats.Beat said;
            if (e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree && far >= Deep) said = new(s.Holder, Act.Three, t + 0.12, t + 0.12 + Fingers, t, t, 0);
            else if (e.Other is { } passer && Array.IndexOf(c.Players, passer) is >= 0 and var from && from / 5 == s.Holder / 5 && OneIn(PointsOneIn, c, 1)) said = new(s.Holder, Act.Thank, t + 0.25, t + 0.25 + Thanks, t, t, 0, With: from);
            else continue;
            all.RemoveAll(b => b.Act == Act.Cheer && b.Slot == s.Holder && b.At == t); all.Add(said);
        }
        foreach (var (t, e) in c.Moments)
        {
            if (e.Kind != PlayKind.Foul || e.Actor is not { } who || Array.IndexOf(c.Players, who) is not (>= 0 and var by) || !OneIn(PleadsOneIn, c, 2 + (int)(e.Clock * 10))) continue;
            if (OnPurpose(e, c.Input.Periods)) continue;
            all.Add(new(by, Act.Plead, t + 0.12, t + 0.12 + Palms, t, t, 0));
        }
        // Between two free throws of one man: the nearest of his side holds a hand out to him, and he to them until he has the ball on the bounce or goes into his shot.
        BallSegment? last = null;
        foreach (var s in c.Ball)
        {
            if (!s.FreeThrow) continue;
            if (last is { } one && one.Holder == s.Holder && s.Holder >= 0 && s.T0 - one.T1 < 2)
            {
                double t = one.T1 + 0.05, end = Math.Min(t + Slap, s.T0 - 0.1), his = Math.Min(end, s.T0 - 0.45); int side = s.Holder / 5 * 5, mate = -1; double near = 16;
                for (int k = side; k < side + 5; k++) if (k != s.Holder && c.PositionOf(k, t).DistanceTo(c.PositionOf(s.Holder, t)) is var d && d < near - 0.01) (mate, near) = (k, d);
                if (c.Drawn is { } drawn) foreach (var b in drawn.Bounces) if (b.Holder == s.Holder && b.T > t && b.T - 0.3 < his) his = b.T - 0.3;
                if (mate >= 0) { all.Add(new(mate, Act.Five, t, end, t, end, 0, With: s.Holder)); if (his - t > 0.2) all.Add(new(s.Holder, Act.Five, t, his, t, his, 0, With: mate)); }
            }
            last = s;
        }
    }

    // ---- visual run V19
    /// <summary>How hard a dunk was contested to be one over a man (the engine's 1 to 20; about 11 is an ordinary shot's: at 16 there are about two a game), and how near that man was in the picture (ft).</summary>
    public const double OverHim = 16, Under = 7;
    /// <summary>How long he looks at him (s), and how many points without an answer have two men jump into each other at the timeout after them (the commentary's own first call of a run).</summary>
    public const double Look = 1.5; public const int RunFrom = GameCalls.FirstRun;

    /// <summary>In a rivalry game a man who has dunked over somebody lands and looks at him. The engine names the defender and how hard he contested it; nothing is guessed.</summary>
    public static void Stares(PixelBeats beats)
    {
        var c = beats.Script;
        foreach (var d in beats.All.Where(b => b.Act == Act.Dunk).ToList())
        {
            var hit = c.Ball.FirstOrDefault(s => s.Mode == BallMode.Shot && s.Holder == d.Slot && s.T0 == d.At); if (hit is null || PixelBeats.ShotOf(c, hit) is not { Made: true, Contest: >= OverHim, Defender: { } man } e || Array.IndexOf(c.Players, e.Actor) != d.Slot) continue;
            int him = Array.IndexOf(c.Players, man); if (him < 0 || him / 5 == d.Slot / 5 || c.PositionOf(him, d.At).DistanceTo(c.PositionOf(d.Slot, d.At)) > Under) continue;
            double from = Math.Min(d.End + 0.34 + d.Hangs, c.Length - 0.05); beats.Add(new(d.Slot, Act.Stare, from, from + Look, d.End, d.End, 0, With: him));
        }
    }

    /// <summary>At a timeout, two men of the side on a run jump into each other as the huddle forms: the pair standing side by side there. Their feet stay where the huddle has them.</summary>
    /// <param name="run">The points without an answer: + the home side's.</param>
    public static void Bumps(PixelBeats beats, int run)
    {
        var c = beats.Script; if (Math.Abs(run) < RunFrom || c.HuddleAt is not { } at) return; int first = run > 0 ? 0 : 5, a = -1, b = -1; double best = 0;
        for (int i = first; i < first + 5; i++) for (int j = i + 1; j < first + 5; j++)
        {
            var (p, q) = (c.PositionOf(i, at + 0.5), c.PositionOf(j, at + 0.5)); double dx = Math.Abs(p.X - q.X) * PixelArena.FootX, dy = Math.Abs(p.Y - q.Y) * PixelArena.FootY; if (p.DistanceTo(q) > 4 || dx is < 8 or > 19 || dy > dx * 0.9) continue;
            double fits = 100 - Math.Abs(dx - 12) - dy * 2;
            // (Nobody of theirs stands before them.)
            for (int k = first; k < first + 5; k++) if (k != i && k != j && c.PositionOf(k, at + 0.5) is var o && o.Y > Math.Min(p.Y, q.Y) - 0.2 && Math.Abs(o.X - (p.X + q.X) / 2) < 1.8) fits -= 40;
            if (fits > best) (best, a, b) = (fits, i, j);
        }
        if (a < 0) return; foreach (var (me, him) in new[] { (a, b), (b, a) }) beats.Add(new(me, Act.Bump, at + 0.05, at + 1.15, at + 0.6, at + 0.6, 11, With: him));
    }

    /// <summary>A gesture that wasn't over when its trip was: whose, at whom, and how far into the next trip it runs.</summary>
    public readonly record struct Left(Player Who, Player? At, PixelBeats.Beat Beat);
    /// <summary>What is left of a trip's gestures for the one after it.</summary>
    public static List<Left> Next(PixelBeats was)
    {
        var all = new List<Left>(); double end = was.Script.Length; var who = was.Script.Players;
        foreach (var b in was.All) if (b.Act is Act.Three or Act.Thank or Act.Stare && b.From < end && b.To > end + 0.05) all.Add(new(who[b.Slot], b.With < 0 ? null : who[b.With], b with { From = b.From - end, To = b.To - end, At = b.At - end, End = b.End - end }));
        return all;
    }
}
