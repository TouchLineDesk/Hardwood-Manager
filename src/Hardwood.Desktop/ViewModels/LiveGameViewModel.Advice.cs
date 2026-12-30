using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 357: a switch your assistant offers: <see cref="In"/> takes the hot man, <see cref="Out"/> takes <see cref="In"/>'s.</summary>
public sealed record SwitchCall(Player Hot, Player Out, Player In, Player Other, int Straight, int OutDefence, int InDefence, bool Interior)
{
    /// <summary>H460 (run 373): the four men by surname, with an initial when two of them share it.</summary>
    public string Nm(Player p) => Lineups.Label(p, new[] { Hot, Out, In, Other });
    public string Text => $"{Nm(Hot)} has scored {Straight} straight on {Nm(Out)}. Switch {Nm(In)} onto him?";
    private string Kind => Interior ? "Interior" : "Perimeter";
    public string Plus => $"{Kind} defence {InDefence}, {Nm(Out)} {OutDefence}";
    public string Minus => $"{Nm(Out)} takes {Nm(Other)}";
    public string Tip => $"+ {Plus}\n− {Minus}\nFrom the next possession, for this game only";
}

/// <summary>
/// Run 357 (Danny's "Live court" artboard): the assistant's pop-up on the court. When one of theirs scores three straight on
/// the same defender and a better one is on the floor, he offers the switch: Do it or Leave it. The game doesn't wait, and left
/// alone it changes nothing. Do it writes the matchup the Defence tab writes (<see cref="Tactic.Matchups"/>, and the stopper when he
/// was the one beaten), for this game only.
/// </summary>
public sealed partial class LiveGameViewModel
{
    /// <summary>Straight makes before he speaks, possessions the call stays up, and possessions between calls.</summary>
    public const int HotStreak = 3, CallStays = 8, CallGap = 14;
    /// <summary>How much better the new defender's number must be.</summary>
    public const int BetterBy = 2;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasCall), nameof(CallText), nameof(CallPlus), nameof(CallMinus), nameof(CallTip))] private SwitchCall? _call;
    public string CallText => Call?.Text ?? "";
    public string CallPlus => Call?.Plus ?? "";
    public string CallMinus => Call?.Minus ?? "";
    public string CallTip => Call?.Tip ?? "";
    public bool HasCall => Call != null && !QuickOpen && !ShowBreak && !SheetOpen && !Complete;
    private int _callAt = -CallGap;
    private readonly HashSet<(int Hot, int Out)> _offered = new();
    private (Dictionary<int, int>? Matchups, int? Stopper)? _ownMatchups;
    private int? _liveStopper;

    /// <summary>The makes in a row a man has on one defender: of the shots that defender guarded, the latest ones.</summary>
    public static int StraightOn(IReadOnlyList<PlayEvent> plays, Player shooter, Player defender)
    {
        int n = 0;
        for (int i = plays.Count - 1; i >= 0; i--)
        {
            var e = plays[i];
            if (e.Kind != PlayKind.Shot || e.Actor != shooter || e.Defender != defender) continue;
            if (!e.Made) break;
            n++;
        }
        return n;
    }

    /// <summary>The switch worth offering now, or null. Zones guard areas, not men, so there's none in a zone.</summary>
    public static SwitchCall? FindSwitch(IReadOnlyList<PlayEvent> plays, Tactic ours, DefensiveScheme playing, IReadOnlyList<Player> us, IReadOnlyList<Player> them, Player? star)
    {
        if (us.Count != 5 || them.Count != 5 || playing is DefensiveScheme.Zone23 or DefensiveScheme.Zone131 or DefensiveScheme.MatchUpZone) return null;
        if (plays.LastOrDefault(e => e.Kind == PlayKind.Shot && e.Actor != null && them.Contains(e.Actor)) is not { Made: true, Actor: { } hot, Defender: { } beaten } || !us.Contains(beaten)) return null;
        int straight = StraightOn(plays, hot, beaten);
        if (straight < HotStreak) return null;
        var map = FloorPairing(ours, us, them, star);
        // With matchups or a stopper set, the beaten man must be the one assigned to him (else he was helping). With none, the
        // engine guards by position, and whoever has been on him is his man.
        if ((ours.Matchups != null || ours.StarStopperId != null && hot == star) && map[hot.Id] != beaten) return null;
        bool inside = TacticsViewModel.Threat(hot).Interior;
        int D(Player p) => TacticsViewModel.DefenceAgainst(p, inside);
        var best = them.Where(t => t != hot).Select(t => (Other: t, In: map[t.Id]))
            // Their star's stopper stays where he is; and the worse of the two matchups must come out better than it was (as Suggest matchups judges).
            .Where(x => x.In != beaten && !(x.Other == star && ours.StarStopperId == x.In.Id) && D(x.In) >= D(beaten) + BetterBy
                        && Math.Min(TacticsViewModel.SkillGap(x.In, hot), TacticsViewModel.SkillGap(beaten, x.Other)) > Math.Min(TacticsViewModel.SkillGap(beaten, hot), TacticsViewModel.SkillGap(x.In, x.Other)))
            .OrderByDescending(x => D(x.In)).ThenBy(x => x.In.Id).FirstOrDefault();
        return best.In == null ? null : new SwitchCall(hot, beaten, best.In, best.Other, straight, D(beaten), D(best.In), inside);
    }

    private static Dictionary<int, Player> FloorPairing(Tactic t, IReadOnlyList<Player> us, IReadOnlyList<Player> them, Player? star) =>
        TacticsViewModel.Pairing(t, them.OrderBy(p => p.PrimaryPosition).ThenBy(p => p.Id).ToList(), us.OrderBy(p => p.PrimaryPosition).ThenBy(p => p.Id).ToList(), star, t.StarStopperId);

    private (List<Player> Us, List<Player> Them, Player? Star) Floor()
    {
        var (us, them) = UsHome ? (_live.HomeOnCourt, _live.AwayOnCourt) : (_live.AwayOnCourt, _live.HomeOnCourt);
        return (us.ToList(), them.ToList(), them.MaxBy(p => GameSimulator.GoToWeight(p, Them.Tactic, null, BenchConfig)));
    }

    /// <summary>The call no longer holds: one of the four has gone off, he has missed on his man, or he is now their go-to man and
    /// your stopper takes him first.</summary>
    private bool Stale(SwitchCall c, List<Player> us, List<Player> them, Player? star) =>
        !us.Contains(c.Out) || !us.Contains(c.In) || !them.Contains(c.Hot) || !them.Contains(c.Other)
        || (_script == null && StraightOn(_live.Result.Plays, c.Hot, c.Out) < HotStreak)   // never ahead of the picture
        || c.Hot == star && Us.Tactic.StarStopperId is { } id && id != c.Out.Id && us.Any(p => p.Id == id);

    /// <summary>As a possession ends on screen: take down a call that's gone stale, and look for a new one.</summary>
    private void UpdateCall()
    {
        var (us, them, star) = Floor();
        if (Call is { } c)
        {
            if (Complete || _live.Complete || _possIndex - _callAt >= CallStays || Stale(c, us, them, star)) Call = null;
            return;
        }
        if (Watching || AssistantRuns || Complete || _live.Complete || _possIndex - _callAt < CallGap) return;   // SA1 (run 579): he doesn't ask a coach who handed him the games
        if (FindSwitch(_live.Result.Plays, Us.Tactic, Playing(Us, UsHome ? _clutchHome : _clutchAway).Scheme, us, them, star) is not { } found || !_offered.Add((found.Hot.Id, found.Out.Id))) return;
        _callAt = _possIndex;
        Call = found;
    }

    [RelayCommand]
    public void DoCall()
    {
        if (Call is not { } c || Complete) return;
        Call = null;
        var (us, them, star) = Floor();
        var t = Us.Tactic;
        if (Stale(c, us, them, star)) { Status = "Too late: the matchups have changed."; return; }
        _ownMatchups ??= (t.Matchups is { } own ? new Dictionary<int, int>(own) : null, t.StarStopperId);
        var m = t.Matchups is { } now ? new Dictionary<int, int>(now) : new Dictionary<int, int>();
        // With matchups already set, keep the whole five paired and drop their bench's (review: a sub coming back must not bring
        // a second man for a defender); with none, only these two men change.
        foreach (var p in Them.Roster) if (!them.Contains(p)) m.Remove(p.Id);
        if (t.Matchups != null) foreach (var kv in FloorPairing(t, us, them, star)) m[kv.Key] = kv.Value.Id;
        m[c.Hot.Id] = c.In.Id; m[c.Other.Id] = c.Out.Id;
        t.Matchups = m;
        if (_wanted != null) { _wanted[c.Hot.Id] = c.In.Id; _wanted[c.Other.Id] = c.Out.Id; }   // run 378
        if (c.Hot == star && t.StarStopperId == c.Out.Id) t.StarStopperId = _liveStopper = c.In.Id;   // the engine asks the stopper first
        Status = $"{c.Nm(c.In)} takes {c.Nm(c.Hot)}, {c.Nm(c.Out)} takes {c.Nm(c.Other)}. From the next possession, this game only.";
        Log.Insert(0, $"{ClockNow}  >> {Hardwood.Core.Presentation.ClubNames.Call(Us, Them)}: {c.Nm(c.In)} switches onto {c.Nm(c.Hot)}");
        if (IsPlays) UpdatePlays();
        NotifyRail();
    }

    [RelayCommand] public void LeaveCall() => Call = null;

    /// <summary>The game is over: the matchups and the stopper are as you had them (a stopper you picked since is kept).</summary>
    private void RestoreMatchups()
    {
        Call = null;
        if (_ownMatchups is not { } own) return;
        Us.Tactic.Matchups = own.Matchups;
        if (_liveStopper != null && Us.Tactic.StarStopperId == _liveStopper) Us.Tactic.StarStopperId = own.Stopper;
        _ownMatchups = null; _liveStopper = null; _wanted = null; _floorKey = "";
    }
}
