using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V21 (`claude/danny-pixel-100-ideas-dec28.md`, I3): the medals after an Olympic final. The three fives wait behind the steps, are called up in turn (bronze, silver, gold), get their medals, and the flags go up behind
/// them. The third step is there only when the game for third place was played (<see cref="ArenaNight.Third"/>).
/// </summary>
public sealed partial class PixelMatch
{
    /// <summary>One of the three steps: where its middle is (feet along the court), how high it is (art pixels), who has it.</summary>
    public sealed record Step(int Place, double X, int High, uint Metal, string Code, string Name, uint Colour, uint Trim)
    {
        /// <summary>When its five are called up, in seconds of the show.</summary>
        public double At => PixelProgram.MedalAt[Place - 1];
    }
    /// <summary>A step's width (art pixels), the feet at which its people stand and wait, and the feet from one man to the next.</summary>
    public const int StepWide = 92; public const double StepY = 22.8, WaitY = 18.6, ManGap = 2.95; private const double BlockFar = 21.4, BlockNear = 24;
    private const double RiseAt = 3.1, Risen = 3.9;
    /// <summary>The steps of the show on the floor, best first (tests read them).</summary>
    public IReadOnlyList<Step> Podiums { get; private set; } = Array.Empty<Step>();

    private void Podium(PixelStage s, PixelStage.Actor[] ten, double t, double end)
    {
        var n = s.Program.Night; bool home = s.Program.HomeWon; double apart = StepWide / (double)PixelArena.FootX; Step Of(int place, bool ours) => new(place, place == 1 ? 47 : 47 - apart, place == 1 ? 28 : 20, place == 1 ? PixelHost.Gold : PixelHost.Silver, PixelFont.Plain(ours ? n.HomeCode : n.AwayCode), PixelFont.Plain(ours ? n.HomeName : n.AwayName), Hex(ours ? n.HomeColour : n.AwayColour), Hex(ours ? n.HomeTrim : n.AwayTrim));
        var steps = new List<Step> { Of(1, home), Of(2, !home) }; if (n.Third is { } third) steps.Add(new(3, 47 + apart, 14, PixelHost.Bronze, PixelFont.Plain(third.Code), PixelFont.Plain(third.Name), Hex(third.Colour), Hex(third.Trim))); Podiums = steps;
        s.House.AddRange(new[] { (t, 0.0), (t + 0.9, 0.8) }); s.Pools.Add(new(t + 1.2, end + 1, _ => new(47, 19), 190)); s.Board.Add((t, end, "MEDAL CEREMONY"));
        uint rug = _arena.House.Paint; s.Props.Add((0, (c, at) => Carpet(c, steps.Count, rug, at - t)));
        foreach (var step in steps)
        {
            // Nearest first along the row, so that nobody crosses another on the way.
            var men = (step.Place == 3 ? n.Third!.Men.Take(5).Select((m, i) => { var a = new PixelStage.Actor(new(98.5, 12 + i * 2.6)) { Art = new PixelMan(_look(m.Who), PixelKit.Of(step.Colour, step.Trim), m.Number), Who = m.Who, Comes = t + 0.9 }; s.Cast.Add(a); return a; }) : ten.Where(a => a.Home == (step.Place == 1 == home))).ToList();
            men = men.OrderBy(a => a.Place(t).X).ThenBy(a => a.Slot).ThenBy(a => a.Who!.Id).ToList();
            for (int i = 0; i < men.Count; i++)
            {
                var a = men[i]; double x = step.X + (i - (men.Count - 1) / 2.0) * ManGap, called = t + step.At + i * 0.07; bool fit = !People.Hurt.ContainsKey(a.Who!); a.GoBy(step.Place == 3 ? t + 0.9 : t + 0.05, t + RiseAt + 0.3, new(x, WaitY), 24); a.Go(called, new(x, StepY), 8);
                int high = step.High; a.Up = q => q < called ? 0 : high * Ease((q - called) / 0.42) + 5 * Math.Sin(Math.PI * Math.Clamp((q - called) / 0.5, 0, 1)); a.Medal = (called + 0.9, step.Metal, step.Colour);
                a.Does.Add((called + 1 + i % 3 * 0.12, called + 1.9 + i % 2 * 0.3, i % 4 == 3 || !fit ? Act.Signal : Act.Cheer, step.Place == 1 && fit && i % 2 == 0 ? 5 : 0)); if (step.Place == 1) for (double at = called + 3.2 + i % 3 * 0.3; at < end; at += 2.6 + i % 2 * 0.4) a.Does.Add((at, at + 1.2, i % 4 == 3 || !fit ? Act.Signal : Act.Cheer, fit && i % 3 != 1 ? 5 : 0));
            }
            s.Props.Add((BlockFar, (c, at) => StepBlock(c, step, at - t))); s.Props.Add((WaitY - 2.4, (c, at) => Pole(c, step, at - t)));
            if (step.Place < 3) s.Cheers.Add((t + step.At + 0.3, step.Place == 1 == home, step.Place == 1 ? 1.5 : 0.9)); else foreach (bool side in new[] { true, false }) s.Cheers.Add((t + step.At + 0.3, side, 0.5));
        }
        s.Confetti = t + steps[0].At + 0.8; for (double at = t + steps[0].At + 2; at < end; at += 1.2) s.Cheers.Add((at, home, 1.05));
    }

    /// <summary>A carpet under the steps, rolled out from the middle: the tournament's name is on the wood there.</summary>
    private static void Carpet(PixelCanvas c, int steps, uint paint, double t)
    {
        double open = Ease((t - 1.4) / 1.4); if (open <= 0) return; int left = R(PixelArena.Sx(47) - StepWide * 1.5) - 10, right = R(PixelArena.Sx(47) + StepWide * (steps > 2 ? 1.5 : 0.5)) + 10, mid = R(PixelArena.Sx(47)), top = R(PixelArena.Sy(WaitY)) - 14, foot = R(PixelArena.Sy(BlockNear)) + 44; if (steps < 3) right = mid + 112; left = mid - R((mid - left) * open); right = mid + R((right - mid) * open);
        c.Rect(left - 1, top - 1, right - left + 2, foot - top + 2, PixelHead.Ink); c.Rect(left, top, right - left, foot - top, Shade(paint, 0.8)); for (int y = top; y < foot; y += 3) for (int x = left; x < right; x++) c.Dim(x, y, 0.93); if (right - left > 12) c.Frame(left + 3, top + 3, right - left - 6, foot - top - 6, PixelHost.Gold);
    }

    /// <summary>One step: its place on the front, and the flag of whoever stands on it once they are called.</summary>
    private static void StepBlock(PixelCanvas c, Step s, double t)
    {
        int high = R(s.High * Ease((t - RiseAt) / (Risen - RiseAt))); if (high < 1) return; int mid = R(PixelArena.Sx(s.X)), l = mid - StepWide / 2, far = R(PixelArena.Sy(BlockFar)) - high, near = R(PixelArena.Sy(BlockNear)) - high; uint face = Hex("#E9E6EF"), side = Hex("#B9B4C9");
        c.Rect(l - 1, far - 1, StepWide + 2, near - far + high + 2, PixelHead.Ink); c.Rect(l, far, StepWide, near - far, face); c.Rect(l, near, StepWide, high, side); c.Rect(l, near, StepWide, Math.Min(high, 3), s.Metal); if (high < s.High) return;
        string place = s.Place.ToString(System.Globalization.CultureInfo.InvariantCulture); bool called = t >= s.At; int foot = near + 3, room = high - 3, y = foot + (room - 7) / 2; PixelFont.Draw(c, place, called ? l + 10 : mid - 2, y, Hex("#3A3650"), true);
        if (called) { const int w = 15, h = 10; int x = mid - w / 2, top = foot + (room - h) / 2; c.Rect(x - 1, top - 1, w + 2, h + 2, PixelHead.Ink); c.Blit(PixelNation.Cloth(s.Code, s.Colour, s.Trim, w, h), x, top); }
    }

    /// <summary>The pole behind a step, and its flag: up from the winners' heads in the last part of the show, the best the highest.</summary>
    private static void Pole(PixelCanvas c, Step s, double t)
    {
        double rise = Ease((t - RiseAt) / (Risen - RiseAt)); int tall = R((s.Place == 1 ? 124 : s.Place == 2 ? 108 : 98) * rise); if (tall < 2) return; const int w = 42, h = 28; int x = R(PixelArena.Sx(s.X)) - w / 2, foot = R(PixelArena.Sy(WaitY - 2.4)), top = foot - tall;
        c.Rect(x - 1, top, 4, tall, PixelHead.Ink); c.Rect(x, top, 2, tall, Hex("#C9B48A")); c.Rect(x - 1, top - 3, 4, 4, PixelHead.Ink); c.Rect(x, top - 2, 2, 2, s.Metal); double up = Math.Clamp((t - PixelProgram.FlagsAt) / PixelProgram.FlagsFor, 0, 1); if (t < PixelProgram.FlagsAt - 0.4) return;
        var flag = PixelNation.Cloth(s.Code, s.Colour, s.Trim, w, h); int y = R(top + 2 + (tall - h - 56) * (1 - up));
        for (int i = 0; i < w; i++) { double k = t * 3.2 - i * 0.22; int dy = R(Math.Sin(k) * i / 14.0); bool fold = Math.Cos(k) < -0.35; for (int j = -1; j <= h; j++) c.Set(x + 2 + i, y + j + dy, j < 0 || j == h || i == w - 1 ? PixelHead.Ink : fold ? Shade(flag.Get(i, j), 0.86) : flag.Get(i, j)); }
    }

    /// <summary>The names under the steps, each as its five are called.</summary>
    private void Captions(PixelCanvas c, double t)
    {
        // (On a dark plate: the tournament's name is on the wood there.)
        if (t >= Risen) foreach (var s in Podiums) { int l = R(PixelArena.Sx(s.X)) - StepWide / 2, y = R(PixelArena.Sy(BlockNear)) + 1; c.Rect(l - 1, y, StepWide + 2, 24, PixelHead.Ink); c.Rect(l, y + 1, StepWide, 22, Hex("#262138")); }
        foreach (var s in Podiums) if (t >= s.At) { int mid = R(PixelArena.Sx(s.X)), y = R(PixelArena.Sy(BlockNear)) + 4; bool big = PixelFont.Width(s.Name, true) <= StepWide - 4; string name = big || PixelFont.Width(s.Name) <= StepWide - 2 ? s.Name : s.Code; Outlined(c, s.Place switch { 1 => "GOLD", 2 => "SILVER", _ => "BRONZE" }, mid, y, s.Metal, true, 1); Outlined(c, name, mid, y + 11, PixelHead.White, big || name == s.Code, 1); }
    }

    /// <summary>A medal on a man's chest, its ribbon round his neck in his country's colour.</summary>
    private static void Hang(PixelCanvas c, int x, int y, PixelMan man, uint metal, uint ribbon)
    {
        int neck = y - (man.ReachAt - 14); uint band = PixelKit.Contrast(ribbon, man.Kit.Shirt) >= 1.6 ? ribbon : PixelKit.InkOn(man.Kit.Shirt); c.Line(x - 4, neck, x - 1, neck + 3, band); c.Line(x + 3, neck, x, neck + 3, band); c.Rect(x - 3, neck + 3, 5, 5, PixelHead.Ink); c.Rect(x - 2, neck + 4, 3, 3, metal); c.Set(x - 2, neck + 4, Lit(metal, 0.6));
    }
}
