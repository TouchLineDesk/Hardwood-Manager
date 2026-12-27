using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>
/// Run 553 (MV1, Danny's rules of Dec 25: `claude/danny-movement-rules-dec25.md`): the drive and kick-out, planned as one
/// play. The ball swings to the man who will attack, he works his defender, the other four keep changing places round
/// him, he drives a side, the help comes, and the ball finds the man the engine says shoots.
/// Every move has a cause: the players' abilities and roles, who guards them, where the ball is, how much time there is and
/// what the engine decided. Nothing here is drawn at random: where there is a choice, the options are scored and the best is
/// taken, so the same trip is always the same picture. Presentation only: it reads the engine's plays and changes none.
/// Positions are in the basket's own frame: X is feet out from the rim towards midcourt, Y runs 0–50 across the floor.
/// </summary>
public sealed class DriveKick : HalfCourt
{
    private DriveKick(Ask a) : base(a) { }
    protected override bool RunsToShot => End is Finish.Kick or Finish.OneMore;

    /// <summary>The plan, or null when there is no time to run it.</summary>
    public static DriveKick? Plan(Ask a) { var d = new DriveKick(a); return d.Build() ? d : null; }

    private bool Build()
    {
        var e = _a.Event;
        int t = _a.Target, from = _a.From, helper = _a.Assister;
        bool three = e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree, close = e.Zone is ShotZone.Rim;
        int relay = -1;
        // 1. Who attacks, and how it ends: read back from the engine's play.
        switch (e.Kind)
        {
            case PlayKind.Turnover: Driver = t; End = Finish.Lost; break;
            case PlayKind.Steal: Driver = t; End = Finish.PickedOff; break;
            case PlayKind.Foul: Driver = t; End = Finish.Whistle; break;
            case PlayKind.Shot when helper >= 0 && helper != t:
            {
                // The assister made the pass, so the drive is his, unless he is no driver or a much better one has the ball: then
                // that man drives, and the assister moves it on.
                int better = Best(m => m != t && m != helper, Attack);
                bool onward = !close && better >= 0 && (Big(helper) && Attack(helper) < 0 || from == better && Attack(better) > Attack(helper) + 0.35 && _a.End - _a.Start > 6.5);
                Driver = onward ? better : helper;
                relay = onward ? helper : -1;
                End = onward ? Finish.OneMore : !close ? Finish.Kick : Big(t) ? Finish.Dump : Finish.Cut;
                break;
            }
            case PlayKind.Shot:
            {
                // Nobody assisted it. A miss says nothing about the pass before it, so a man who lives off the catch gets it from a
                // drive; a make with no assist is his own work.
                int other = from != t ? from : Best(m => m != t && !Big(m), Attack);
                bool catches = !e.Made && other >= 0 && !(Big(other) && Attack(other) < 0)
                    && (close ? Big(t) : Of(_a.Men[t], Attr.CatchAndShoot) + (three ? 0.25 : 0) > Of(_a.Men[t], Attr.ShotCreation, Attr.BallHandling));
                Driver = catches ? other : t;
                End = catches ? close ? Finish.Dump : Finish.Kick : close ? Finish.Own : Finish.PullUp;
                break;
            }
            default: return false;
        }
        var guard = _a.Guards[Driver];
        Beat = Math.Clamp(Of(_a.Men[Driver], Attr.BallHandling, Attr.ShotCreation, Attr.Acceleration) - Of(guard, Attr.PerimeterDefense, Attr.Agility), -1, 1);

        // 2. The time: the drive, then the pass and the shot, worked back from when the engine's play is due.
        double quick = Of(_a.Men[Driver], Attr.Speed, Attr.Acceleration);
        double drive = (1 - 0.1 * quick) * End switch
        {
            Finish.Own => 1.9,
            Finish.PullUp => e.Zone switch { ShotZone.CornerThree => 2.5, ShotZone.AboveBreakThree => 2.0, ShotZone.LongMid => 1.75, _ => 1.85 },   // with time to stop
            Finish.Lost or Finish.PickedOff or Finish.Whistle => 1.5,
            _ => 1.65,
        };
        double gather = close ? 0.35 : 0.75 - 0.15 * Of(_a.Men[t], Attr.CatchAndShoot);
        const double fly = PossessionChoreographer.PassTime, on = 0.5;   // on: how long the man in between holds it
        double after = End switch
        {
            Finish.Kick => fly + gather,
            Finish.OneMore => fly + on + fly + gather,
            Finish.Dump or Finish.Cut => 0.4 + gather,
            Finish.PickedOff => fly * 0.55,
            _ => 0.1,
        };
        PlayAt = _a.End;
        DriveAt = PlayAt - after - drive; DriveEnd = PlayAt - after;
        double before = DriveAt - _a.Start;
        int swings = from == Driver ? before >= 3.8 ? 2 : 0 : before >= 4.4 ? 2 : 1;
        if (before >= 8.5) swings = 3;
        if (before < (swings == 0 ? 0.4 : 1.1)) return false;

        // 3 and 4. The swings that get the ball to him, and the build-up.
        BuildUp(Route(from, Driver, swings, t), before, DriveAt, () => ChooseSide(End == Finish.OneMore ? relay : End is Finish.Kick or Finish.Cut or Finish.Dump ? _a.Target : -1));

        // 5. The drive, by the chosen side: a step back, then a burst past his man's hip.
        var p = _at[Driver];
        double burst = Burst(_a.Men[Driver]);
        if (End == Finish.Own) Shot = OpenSpot(e.Zone, new Spot(8, 25 + Side * 5), 0);
        else if (End == Finish.PullUp) Shot = OpenSpot(e.Zone, three ? new Spot(p.X, p.Y + Side * 6) : Polar(14, Side * 0.55), 0);
        Deep = End is Finish.Own or Finish.PullUp ? Shot : End == Finish.Lost ? Polar(12.5, Side * 0.45) : Polar(9.5 - 3.5 * Beat, Side * 0.6);
        if (End == Finish.PullUp && three)
            // One hard dribble at the rim to put his man on his heels, then back behind the line.
            Add(Driver, DriveAt, DriveAt + drive * 0.45, Toward(p, Rim, 3.2 + 1.2 * Math.Max(-0.5, Craft(Driver))), burst, burst: true);
        else
        {
            var hip = Spot.Lerp(p, Deep, 0.4);
            int way = End == Finish.Own ? AtTheRim(Driver) : 0;
            Add(Driver, DriveAt, DriveAt + drive * 0.5, hip = new Spot(hip.X, hip.Y + Side * (way < 0 ? 0.7 : 2.2)), burst, burst: true);
            // Run 559: a long step across the last man, then back to the rim.
            if (way > 0) { var step = Toward(Deep, hip, 4.5); Add(Driver, _free[Driver], DriveAt + drive * 0.78, step with { Y = step.Y - Side * 2 }, burst, burst: true); }
        }
        Add(Driver, _free[Driver], DriveEnd, Deep, burst, End is Finish.Own or Finish.PullUp, true);

        // 6. The other four move with the drive: the shooter to his shot, one man behind the ball, the rest out of its way.
        var on2 = new List<int> { Driver };
        double catchAt = PlayAt - gather;
        if (End is Finish.Kick or Finish.OneMore)
        {
            Shot = OpenSpot(e.Zone, _at[t], 6);
            ToShot(t, End == Finish.Kick ? DriveAt + 0.3 * drive : DriveEnd - 0.2, catchAt);
            on2.Add(t);
            if (relay >= 0) { Relocate(relay, DriveAt, DriveEnd + 0.2, Deep, on2, true, true, 1); on2.Add(relay); }
        }
        else if (End is Finish.Dump or Finish.Cut)
        {
            Shot = OpenSpot(e.Zone, End == Finish.Dump ? new Spot(4, 25 - Side * 8) : _at[t], 0);
            if (End == Finish.Dump) Add(t, DriveAt + React(t), DriveAt + 0.7 * drive, new Spot(3.5, 25 - Side * 8.5), Pace(_a.Men[t]));
            Add(t, Math.Max(_free[t], DriveAt + 0.35 * drive), catchAt, Shot, Burst(_a.Men[t]), true);
            on2.Add(t);
        }
        foreach (int m in Enumerable.Range(0, 5).Where(m => !on2.Contains(m)).OrderByDescending(Work).ThenBy(m => m).ToList())
        {
            Relocate(m, DriveAt, DriveEnd + 0.1, Deep, on2, false, true, 1);
            on2.Add(m);
        }
        if (End is Finish.Kick or Finish.OneMore or Finish.Dump or Finish.Cut or Finish.PickedOff)
        {
            // (A stolen pass: to the thief's own man, whose lane he jumps.)
            int to = End == Finish.OneMore ? relay : End == Finish.PickedOff ? Best(m => m != Driver, m => -0.1 * Math.Abs(_at[m].DistanceTo(Deep) - 16) + 0.5 * Of(_a.Men[m], Attr.ThreePoint) + (_a.Guards[m] == e.Actor ? 2 : 0)) : t;
            double f = End is Finish.Dump or Finish.Cut ? 0.4 : fly;
            Passes.Add(new Pass(DriveEnd, f, Driver, to));
            // 7. The ball is out: the driver gets out of the lane and the rest shift to where it went.
            var after2 = new List<int> { to, t };
            if (relay >= 0)
            {
                Passes.Add(new Pass(DriveEnd + fly + on, fly, relay, t));
                Add(relay, DriveEnd + fly - 0.1, DriveEnd + fly + on, Toward(_at[relay], _at[t], 2.5), Pace(_a.Men[relay]));
            }
            if (PlayAt - DriveEnd > 0.8)
                foreach (int m in Enumerable.Range(0, 5).Where(m => m != t && m != relay).OrderByDescending(m => m == Driver).ThenByDescending(Work).ThenBy(m => m).ToList())
                {
                    Relocate(m, DriveEnd, PlayAt + 0.3, Shot, after2, false, false, m == Driver ? 2 : 1);
                    after2.Add(m);
                }
        }
        return true;
    }

    /// <summary>The shooter to his spot: a step in to turn his man's head, then out to the ball as it comes.</summary>
    private void ToShot(int m, double t0, double t1)
    {
        double run = Burst(_a.Men[m]), needs = _at[m].DistanceTo(Shot) / (0.75 * run) + 0.5;
        double go = Math.Max(_free[m], Math.Min(t0, t1 - needs));
        if (Work(m) > -0.2 && go - _free[m] > 0.3 && go - DriveAt > -0.3)
            Add(m, Math.Max(_free[m], go - 0.55), go, Toward(_at[m], Rim, 2.6 + Work(m)), Pace(_a.Men[m]));
        Add(m, Math.Max(_free[m], go), t1, Shot, run, true);
    }
}
