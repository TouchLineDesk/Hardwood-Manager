using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 545: a man on the bench row: his name, his energy and his fouls.</summary>
public sealed record BenchRowChip(Player Player, string Name, string Note, IBrush NoteFg, bool On, bool Enabled, string Tip, Action Do)
{
    public IRelayCommand Pick => new RelayCommand(Do, () => Enabled);
    public string Key => $"{Player.Id}|{Name}|{Note}|{On}|{Enabled}|{Tip}";
}

/// <summary>The assistant's line: who is speaking, what he says, and the one button ("" for none).</summary>
public sealed record BenchTip(string Who, string Text, string Button, Action? Do)
{
    public bool HasButton => Button.Length > 0;
    public IRelayCommand Go => new RelayCommand(() => Do?.Invoke());
}

/// <summary>
/// Run 545 (Danny's `danny-match-screen-dec24`, slice 2's rest): the row over the controls. On the right your bench: click a man,
/// then the man he replaces on the court. On the left your assistant's one line with one button: what waits for a dead ball, or the
/// change worth most now (<see cref="LiveAdvice.Best"/>), and nothing when no change is worth calling Good.
/// </summary>
public sealed partial class LiveGameViewModel
{
    /// <summary>How many men the row has room for (the view says).</summary>
    public int BenchRoom { get => _benchRoom; set { if (_benchRoom == value) return; _benchRoom = value; UpdateBenchRow(); } }
    private int _benchRoom = 8;
    [ObservableProperty] private IReadOnlyList<BenchRowChip> _benchChips = Array.Empty<BenchRowChip>();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasMoreBench), nameof(MoreBenchText))] private int _moreBench;
    public bool HasMoreBench => MoreBench > 0;
    public string MoreBenchText => $"+{MoreBench}";
    [ObservableProperty] private BenchTip _benchTip = new("YOUR ASSISTANT", "", "", null);

    /// <summary>The man picked on the row, waiting for a click on the man he replaces.</summary>
    [ObservableProperty] private Player? _benchMan;
    partial void OnBenchManChanged(Player? value) => UpdateBenchRow();

    private void PickBench(Player p)
    {
        if (LastTrip()) return;
        CloseQuick(); ShowBreak = false; Sheet = -1;
        BenchMan = BenchMan == p ? null : p;
    }

    /// <summary>The rest of the bench: the players' panel lists them all.</summary>
    [RelayCommand] public void AllBench() => Open("subs");

    // ---------------------------------------------------------------- the assistant's line
    private LiveAdvice.Change? _tip;
    private int _planAt = -LiveAdvice.Rest, _subsAt = -LiveAdvice.Rest, _subsWas = -LiveAdvice.Rest;
    /// <summary>What he looked at when he last spoke, so he never says "nothing better" of something he left alone.</summary>
    private (bool Men, bool Plans) _looked;
    private void DropTip() { _tip = null; _looked = default; }

    /// <summary>As a trip begins on screen: the change worth most to the ten now in the picture. One already offered stays while it is still Good.</summary>
    private void FindTip()
    {
        var was = _tip;
        DropTip();
        if (Watching || AssistantRuns || !BenchShown || Complete || _possIndex == 0 || Sides(playing: true) is not { } sides) return;
        bool plans = !LateOn && _possIndex - _planAt >= LiveAdvice.Rest, subs = !_live.LineupPending(Us) && _possIndex - _subsAt >= LiveAdvice.Rest;
        var box = UsHome ? _live.Result.Home : _live.Result.Away;
        // The five in the picture, though the engine may have changed them after this trip: going quiet would give that away.
        var bench = subs ? OurPlayers.Select(x => x.Player).Where(p => !sides.Us.Five.Contains(p) && !LineShown(box, p).FouledOut).ToList() : new List<Player>();
        bool college = _live.Rules.OneAndOne;
        _looked = (bench.Count > 0 && !college, plans);
        if (was != null && StillGood(was, sides, bench, plans, college) is { } still) _tip = still;
        else _tip = LiveAdvice.Best(sides.Us, sides.Them, bench, plans, _live.Config, college);
    }

    private LiveAdvice.Change? StillGood(LiveAdvice.Change c, (FloorSide Us, FloorSide Them) sides, List<Player> bench, bool plans, bool college)
    {
        var (us, them) = sides;
        double gain = c.In != null ? us.Five.Contains(c.Out!) && bench.Contains(c.In) ? LiveAdvice.Sub(us, c.Out!, c.In, them, _live.Config, college).Total : 0
            : !plans || c.System == us.Tactic.System || c.Scheme == us.Tactic.Scheme ? 0
            : c.System is { } s ? LiveAdvice.Offence(us, them, them.Tactic.Scheme, us.Tactic.System, s, _live.Config, college).Total
            : LiveAdvice.Defence(us, them, them.Tactic.System, us.Tactic.Scheme, c.Scheme!.Value, _live.Config, college).Total;
        return LiveAdvice.Tag(gain) == AdviceTag.Good ? c with { Gain = gain } : null;
    }

    private BenchTip TipNow()
    {
        const string he = "YOUR ASSISTANT";
        if (Complete) return new(he, "The game is over.", "", null);
        if (BenchMan is { } man) return InFor(man);
        if (SubWaiting && SubChip.Length > 0) return new("WAITING", $"{SubChip}.", "Cancel sub", CancelSub);
        if (TimeoutWaiting) return new("WAITING", "Timeout at the next dead ball.", "Cancel timeout", CancelTimeout);
        if (InTimeout && WhitePick is { } picked) return new("PICKED", $"{PlayName(picked.Play)} for {Nm(picked.Man)}, when you press Play.", "Drop it", () => { WhitePick = null; Status = "Play called off."; UpdateBenchRow(); });
        if (PlayWaiting) return new("WAITING", $"{PlayChip}.", "Cancel play", CancelPlay);
        if (AssistantRuns) return new(he, "I'm running this one: lineup, plan, subs and timeouts.", "Take over", TakeOver);   // SA1 (run 579)
        if (Sides(playing: true) is not { } sides) return new(he, "", "", null);
        var (us, them) = sides;
        bool college = _live.Rules.OneAndOne;
        // A plan already on (the halftime read, or one picked on the Tactics tab) is no longer advice.
        if (_tip is not { } tip || tip.System == us.Tactic.System || tip.Scheme == us.Tactic.Scheme) return new(he, Nothing(), "", null);
        if (tip.In is { } go)
        {
            var g = LiveAdvice.Sub(us, tip.Out!, go, them, _live.Config, college);
            return new(he, $"{Nm(go)} for {Nm(tip.Out!)}." + (Explain ? $" {SubWhy(g, 1)}" : ""), "Make the sub", () => SubFor(tip.Out!, go));
        }
        if (tip.System is { } system)
        {
            var g = LiveAdvice.Offence(us, them, them.Tactic.Scheme, us.Tactic.System, system, _live.Config, college);
            return new(he, $"Attack with {Systems.Name(system).ToLowerInvariant()}." + (Explain ? $" {PlanWhy(g, "what you run now", "how they defend", most: 1)}" : ""), "Do it", () => { if (!LastTrip()) Change("system", Systems.Name(system), x => x.System = system); });
        }
        var scheme = tip.Scheme!.Value;
        var d = LiveAdvice.Defence(us, them, them.Tactic.System, us.Tactic.Scheme, scheme, _live.Config, college);
        return new(he, $"Defend with {TacticSnapshot.SchemeWords(scheme)}." + (Explain ? $" {PlanWhy(d, "what you run now", "what they run", attack: false, most: 1)}" : ""), "Do it", () => { if (!LastTrip()) Change("scheme", Systems.Name(scheme), x => x.Scheme = scheme); });
    }
    private string Nothing() => _possIndex == 0 ? ""
        : _looked.Men && _looked.Plans ? "No sub, offence or defence is clearly better right now."
        : _looked.Men ? "Nobody on your bench is clearly better right now."
        : _looked.Plans ? "No offence or defence is clearly better right now."
        : LateOn ? "Your late-game plan is on."
        : _possIndex - _planAt < LiveAdvice.Rest || _possIndex - _subsAt < LiveAdvice.Rest ? "Giving your last change time to work." : "";
    private static string TheirScheme(DefensiveScheme s) => $"their {Systems.Name(s).ToLowerInvariant()}{(s == DefensiveScheme.Man ? " defence" : "")}";
    private static string TheirSystem(OffensiveSystem s) => $"their {Systems.Name(s).ToLowerInvariant()} offence";

    /// <summary>A man is picked: click the one he replaces, or take the best of the five for it with the button.</summary>
    private BenchTip InFor(Player man)
    {
        string who = $"{Nm(man).ToUpperInvariant()} IN";
        if (Sides(playing: true) is not { } sides) return new(who, "", "", null);
        var asked = _live.LineupPending(Us) && _asked is { Count: 5 } a ? a : null;
        var outs = sides.Us.Five.Where(p => asked?.Contains(p) != false)
            .Select(p => (P: p, Gain: LiveAdvice.Sub(sides.Us, p, man, sides.Them, _live.Config, _live.Rules.OneAndOne))).OrderByDescending(x => x.Gain.Total).ThenBy(x => x.P.Id).ToList();
        if (outs.Count == 0) return new(who, "All five are already coming off.", "", null);
        var (best, gain) = outs[0];
        return new(who, $"Click the man he replaces on the court. {(LiveAdvice.Tag(gain.Total) == AdviceTag.Poor ? "It costs least for" : "Best for")} {Nm(best)}" + (Explain ? $": {SubWhy(gain, 1)[6..]}" : "."), $"For {Nm(best)}", () => SubFor(best, man));
    }

    // ---------------------------------------------------------------- the row
    private void UpdateBenchRow()
    {
        if (_live == null) return;
        var box = UsHome ? _live.Result.Home : _live.Result.Away;
        var floor = FiveShown(UsHome);
        if (BenchMan is { } gone && (Complete || floor.Contains(gone) || LineShown(box, gone).FouledOut)) { BenchMan = null; return; }   // it comes back here
        // Only the men you asked for: the engine's own subs come after the trip on screen, and would give it away.
        var next = _live.LineupPending(Us) && _asked != null ? _asked : new List<Player>();
        // The best first, so the ones there is no room for are the last he would use.
        var men = OurPlayers.Select(x => x.Player).Where(p => !floor.Contains(p)).OrderBy(p => LineShown(box, p).FouledOut).ThenByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        int show = Math.Min(men.Count, BenchRoom);
        var chips = men.Take(show).Select(p =>
        {
            var l = LineShown(box, p);
            bool going = !Complete && next.Contains(p), can = !Complete && !l.FouledOut && !going;
            string note = l.FouledOut ? "Fouled out" : going ? "Going in" : $"{100 * l.Energy:0}% · {l.Fouls}F";
            string tip = l.FouledOut ? $"{p.Name} has fouled out" : going ? $"{p.Name} goes in at the next dead ball" : !can ? "The game is over" : $"{p.Name}, {p.PrimaryPosition}: {100 * l.Energy:0}% energy, {l.Fouls} {(l.Fouls == 1 ? "foul" : "fouls")}. Click, then click the man he replaces";
            return new BenchRowChip(p, Nm(p), note, l.FouledOut ? LvRedText : going ? LvGreenText : LvMuted, p == BenchMan, can, tip, () => PickBench(p));
        }).ToList();
        if (!chips.Select(c => c.Key).SequenceEqual(BenchChips.Select(c => c.Key))) BenchChips = chips;
        MoreBench = men.Count - show;
        var line = TipNow();
        if ((line.Who, line.Text, line.Button) != (BenchTip.Who, BenchTip.Text, BenchTip.Button)) BenchTip = line;
    }
}
