using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V28: after a shot that won it at the horn he runs to half court with his arms up, his side after him, and the bench comes off its chairs into it (<see cref="PixelMob"/>). The game has nobody anywhere by then; the walks are the picture's own, as at the handshakes.</summary>
public sealed partial class PixelMatch
{
    /// <summary>Where they stand round him, from him (ft): the four who were on the floor first, those before him to the side so he is seen; then the bench, behind and at the ends.</summary>
    private static readonly (double X, double Y)[] Round = { (-2.6, 0.9), (2.6, 0.7), (-1.6, -1.7), (1.7, -1.9), (0, -4), (-4.9, -0.4), (4.9, -0.6), (-3.6, -3.1), (3.7, -3.4), (-6.6, -2.2), (6.8, -2.5) };
    /// <summary>At most this many come off the bench.</summary>
    public const int MobBench = 7;

    private void Mob(PixelStage s, PixelStage.Actor[] ten, ChoreoFrame f, double t, double end)
    {
        bool home = s.Program.HomeWon, storm = PixelProgram.Storms(s.Program.Night, home); var hero = ten.First(a => a.Who == s.Program.Hero);
        // (Students on the floor have the middle of it: he is this side of them.)
        var middle = storm ? new Spot(47, 43) : new Spot(47, 27); double there = hero.Go(t + 0.05, middle, 24), last = StaysOn(s.Program) ? s.Program.Length : end;
        hero.Does.Add((t, there, Act.Cheer, -1)); for (double at = there; at < last - 0.2; at += 1.5) hero.Does.Add((at, Math.Min(last - 0.1, at + 1.15), Act.Cheer, 6)); s.Focuses.Add((t, there + 0.3, hero));
        if (last <= end) hero.Looks.Add((end, 0, 1));
        // The nearest of them to each side goes to that side, so that nobody runs through him.
        var men = ten.Where(a => a.Home == home && a != hero && !People.Hurt.ContainsKey(a.Who!)).ToList();
        if (f.Script?.Input is { Dressed: { } all, HomeDressed: { } ours })
            men.AddRange(all.Where(q => ours.Contains(q) == home && Array.IndexOf(s.Five, q) < 0 && !People.Hurt.ContainsKey(q) && !People.Carrying.ContainsKey(q)).OrderByDescending(q => q.CurrentAbility).ThenBy(q => q.Id).Take(MobBench).Select(q => OffTheBench(s, q, home)).ToList());
        var free = Round.Take(men.Count).ToList();
        for (int i = 0; i < men.Count; i++)
        {
            var a = men[i]; var from = a.Place(t); var spots = i < 4 ? free.Take(Math.Max(1, 4 - i)).ToList() : free; var to = spots.OrderBy(q => Math.Pow(middle.X + q.X - from.X, 2) + Math.Pow(middle.Y + q.Y - from.Y, 2)).First(); free.Remove(to);
            // They get to him just after he is there, and press in on him.
            var wide = new Spot(middle.X + to.X * 1.35, middle.Y + to.Y * 1.25); double takes = Math.Max(0.45, from.DistanceTo(wide) / 24 * 1.25), at = a.Go(Math.Max(t + 0.12 + i * 0.06, there - takes + 0.1 + i * 0.09), wide, 24); at = a.Go(at, new(middle.X + to.X, middle.Y + to.Y), 9);
            a.Does.Add((t, at, Act.Cheer, -1)); a.Looks.Add((at - 0.1, -Math.Sign(to.X), to.Y > 0 ? -0.3 : 0.3)); if (to.X == 0) a.Looks.Add((at - 0.1, 0, 1));
            if (last <= end) a.Looks.Add((end, 0, 1));   // (whatever comes next has them face us, unless it says otherwise)
            for (double q = at + i % 3 * 0.13; q < last - 0.3; q += 1.2 + i % 4 * 0.12) a.Does.Add((q, Math.Min(last - 0.1, q + 0.95), i % 4 == 2 ? Act.Signal : Act.Cheer, 4 + i % 3));
        }
        // The other side goes slowly towards its own bench.
        int side = home ? 5 : 0; for (int i = 0; i < 5; i++) { var a = ten[side + i]; var at = a.Place(t); double off = t + 0.3 + i * 0.15; var to = new Spot(at.X + ((side == 0 ? 60 : 34) + (i - 2) * 4 - at.X) * 0.5, Math.Max(4, at.Y * 0.7)); a.Go(off, Spot.Lerp(at, to, Math.Min(1, (end - 0.2 - off) * 5 / 1.25 / Math.Max(0.1, at.DistanceTo(to)))), 5); }   // (no further than he gets by the end of it)
        s.Board.Add((t, end, "AT THE BUZZER!")); for (double at = t; at < last; at += 1.1) s.Cheers.Add((at, home, 1.5));
    }

    /// <summary>With the students on the floor and only the card to come, they go on to the end of the show.</summary>
    private static bool StaysOn(PixelProgram p) => PixelProgram.Storms(p.Night, p.HomeWon) && p.Main.Kind == MomentKind.Star;

    /// <summary>Somebody of the squad in his chair at first, or where the last act has left him.</summary>
    private PixelStage.Actor OffTheBench(PixelStage s, Player q, bool home)
    {
        if (s.Cast.FirstOrDefault(a => a.Who == q) is { } on) return on;
        var a = new PixelStage.Actor(SeatOf(q, home)) { Art = Of(q, home).Art, Who = q, Home = home }; s.Cast.Add(a); _benches.Out.Add(q); return a;
    }
    /// <summary>Those off the bench whom the act after the mob has no place for go back to it as it begins.</summary>
    private void ToTheirSeats(PixelStage s, PixelProgram p)
    {
        if (p.Parts.Count < 2 || p.Parts[0].Kind != MomentKind.Mob || StaysOn(p)) return; double t = p.Parts[1].From;
        foreach (var a in s.Cast) if (a.Who is { } q && a.Slot < 0 && a.Free(t)) a.GoBy(t + 0.05, t + 2.2, SeatOf(q, a.Home), 22);
    }
}
