using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 349: a + or − line under a choice (the scheme, pressure, the double-team): green for what it gives, red for what it costs.</summary>
public sealed record ProCon(bool Plus, string Text, string Tip = "")
{
    public string Sign => Plus ? "+" : "−";
    public IBrush Brush => new SolidColorBrush(Plus ? Controls.StatChip.Good : Controls.StatChip.Bad);
}

/// <summary>Run 349: a pressure step (Soft, Steady, Balanced, Aggressive, Gamble) as a segmented button.</summary>
public sealed record PressureStep(string Label, int Value, bool On, bool Enabled, TacticsViewModel Owner)
{
    public IRelayCommand PickCommand => new RelayCommand(() => Owner.PickPressure(Value));
}

/// <summary>
/// Run 349 (MATCHUPS): one of their five and the defender on him. The grade compares the defender's perimeter or interior
/// defence with the man's biggest threat (1–20): Edge at +2 or more, Even from −1, Mismatch below. Pressing two defenders
/// (or dragging one onto another) swaps them.
/// </summary>
public sealed record MatchupPair(Player Them, string ThemSub, string Threat, Player You, string YouSub, bool Stopper, bool Doubled,
                                 int Grade, bool Picked, bool Enabled, TacticsViewModel Owner)
{
    public string ThemName => Them.Name;
    public string YouName => You.Name;
    public string GradeWord => Grade >= 2 ? "Edge" : Grade >= -1 ? "Even" : "Mismatch";
    public bool IsMismatch => Grade < -1;
    public IBrush GradeBrush => new SolidColorBrush(Grade >= 2 ? Controls.StatChip.Good : Grade >= -1 ? Controls.StatChip.Muted : Controls.StatChip.Bad);
    public string Tag => Stopper ? (Doubled ? "STOPPER ×2" : "STOPPER") : "";
    public bool HasTag => Stopper;
    public IBrush RingBrush => new SolidColorBrush(Picked ? Color.Parse("#F2A93B") : IsMismatch ? Color.Parse("#7A3030") : Color.Parse("#3A4150"));
    public string Tip => $"{You.Name} on {Them.Name}: {GradeWord} ({Grade:+0;-0;0}). " + (Enabled ? "Press another defender to swap them, or drag him onto another." : "");
    public IRelayCommand PickCommand => new RelayCommand(() => Owner.PickDefender(You.Id));
}

public sealed partial class TacticsViewModel
{
    // ---- Run 349 (queue item 6, Tactics part 2b, `danny-tactics-mockup-dec5`): the Defence chain ----

    /// <summary>1 · SCHEME: a card per scheme (the system cards' look).</summary>
    [ObservableProperty] private IReadOnlyList<SystemCard> _schemeCards = Array.Empty<SystemCard>();
    [ObservableProperty] private IReadOnlyList<ProCon> _schemeLines = Array.Empty<ProCon>();
    [ObservableProperty] private IReadOnlyList<PressureStep> _pressureSteps = Array.Empty<PressureStep>();
    [ObservableProperty] private IReadOnlyList<ProCon> _pressureLines = Array.Empty<ProCon>();
    [ObservableProperty] private string _doubleText = "Double-team their go-to man";
    [ObservableProperty] private string _doubleNote = "";
    [ObservableProperty] private string _doubleTip = "";
    [ObservableProperty] private bool _hasStar;
    /// <summary>2 · MATCHUPS: their five, each with your defender and the grade.</summary>
    [ObservableProperty] private IReadOnlyList<MatchupPair> _pairs = Array.Empty<MatchupPair>();
    [ObservableProperty] private string _matchupsNote = "";
    /// <summary>3 · WHAT THEY'LL GET: their projected shot shares and the Taken away / Given up rows.</summary>
    [ObservableProperty] private double[]? _theirShotShares;
    [ObservableProperty] private IReadOnlyList<MeansRow> _theirZoneRows = Array.Empty<MeansRow>();
    /// <summary>4 · WHAT IT MEANS (defence).</summary>
    [ObservableProperty] private IReadOnlyList<MeansRow> _defMeansRows = Array.Empty<MeansRow>();
    /// <summary>"Defence · 1 to fix" when a matchup is a mismatch.</summary>
    [ObservableProperty] private string _defenceTabHeader = "Defence";
    public string TheyGetTitle => NextGame is { } g ? $"3 · WHAT {g.Opponent.Abbreviation.ToUpperInvariant()} WILL GET" : "3 · WHAT THEY'LL GET";

    private TacticProjection.Line? _defDflt;
    private int? _pickedDefender;
    private int _mismatches;

    /// <summary>The five pressure steps on the engine's aggression scale (0–100).</summary>
    public static readonly (string Label, int Value)[] PressureScale = { ("Soft", 10), ("Steady", 30), ("Balanced", 50), ("Aggressive", 70), ("Gamble", 90) };
    public static int PressureIndex(double v) => Enumerable.Range(0, PressureScale.Length).MinBy(i => Math.Abs(PressureScale[i].Value - v));

    /// <summary>Run 349: a pressure step was pressed.</summary>
    public void PickPressure(int value)
    {
        if (!CanPickPlan) return;
        Aggression = value;   // OnAggressionChanged applies it and refreshes, like the slider
    }


    /// <summary>Their probable five and ours for the next game, and the man their plan runs through (the page calls him their go-to man).</summary>
    private (List<Player> Theirs, List<Player> Ours, Player? Star)? Fives()
    {
        var next = NextGame;
        if (next == null) return null;
        var theirs = TacticSetups.StartingFive(next.Opponent, next.Date, Rest);
        var ours = TacticSetups.StartingFive(Me, next.Date, Rest);   // H571 (run 508)
        if (theirs.Count < 5 || ours.Count < 5) return null;
        var star = Hardwood.Core.Season.OpponentRead.GoToMan(Me, next.Opponent, next.Date, College);
        return (theirs, ours, star != null && theirs.Contains(star) ? star : null);
    }

    /// <summary>The man's biggest threat (1–20) and its word: shooting, creating or slashing for guards and wings; post, stretch or rim for bigs.</summary>
    public static (string Word, int Value, bool Interior) Threat(Player p)
    {
        var a = p.Attributes;
        if (p.PrimaryPosition is Position.PF or Position.C)
        {
            var opts = new[] { ("POST", a[Attr.PostMoves]), ("STRETCH", a[Attr.ThreePoint]), ("RIM", (a[Attr.Dunk] + a[Attr.CloseShot]) / 2) };
            var best = opts.MaxBy(o => o.Item2);
            return (best.Item1, best.Item2, best.Item1 != "STRETCH");
        }
        var w = new[] { ("SHOOTER", a[Attr.ThreePoint]), ("CREATOR", a[Attr.ShotCreation]), ("SLASHER", a[Attr.Layup]) }.MaxBy(o => o.Item2);
        return (w.Item1, w.Item2, false);
    }

    /// <summary>A defender's number against a threat: perimeter defence, or interior defence for a threat in the paint.</summary>
    public static int DefenceAgainst(Player d, bool interior) => interior ? d.Attributes[Attr.InteriorDefense] : d.Attributes[Attr.PerimeterDefense];
    /// <summary>
    /// How a man does against his man. H452 (run 373): a third of the gap between his defence and the threat, and a point for
    /// every <see cref="AbilityPoint"/> of ability between them. The attribute gap alone called half of all NBA match-ups
    /// mismatches (Jalen Williams, 152, on an 11-point scorer) and a 145 on Jokić even. A man ten or more better than his man
    /// is never a mismatch.
    /// </summary>
    public static double Balance(Player d, Player them)
    {
        var t = Threat(them);
        int better = d.CurrentAbility - them.CurrentAbility;
        double b = (DefenceAgainst(d, t.Interior) - t.Value) * 0.35 + better / AbilityPoint;
        return better >= 10 ? Math.Max(b, -Beaten) : b;
    }
    public const double AbilityPoint = 12;
    /// <summary>K88 (run 532): the ability gap at which a match-up is theirs, always.</summary>
    public const int Outclassed = 15;
    /// <summary>What a good scorer has over any defender: his best skill is set against one of the defender's, so it isn't a weakness.</summary>
    public const double Beaten = 1.75;

    /// <summary>The attributes alone, as the engine plays a shot: what a switch in the game is judged by.</summary>
    public static int SkillGap(Player d, Player them) { var t = Threat(them); return DefenceAgainst(d, t.Interior) - t.Value; }

    /// <summary><see cref="Balance"/> in whole steps: 2 or more is an Edge, −2 or less a Mismatch.</summary>
    public static int Grade(Player d, Player them)
    {
        double b = Balance(d, them);
        // K88 (run 532): a man this much better has the better of it whatever one attribute says (54 v 81 read "Even").
        if (them.CurrentAbility - d.CurrentAbility >= Outclassed) b = Math.Min(b, -2 - Beaten);
        return (int)Math.Round(b < 0 ? Math.Min(0, b + Beaten) : b, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Who guards whom, as the engine will play it: by position (the head coach's matchups), then your matchups where both
    /// men start, then the stopper on their star (the engine's first rule).
    /// </summary>
    public static Dictionary<int, Player> Pairing(Tactic t, List<Player> theirs, List<Player> ours, Player? star, int? stopperId)
    {
        var map = new Dictionary<int, Player>();
        for (int i = 0; i < theirs.Count && i < ours.Count; i++) map[theirs[i].Id] = ours[i];
        void Put(int them, Player d)
        {
            var was = map.FirstOrDefault(kv => kv.Value.Id == d.Id);
            if (was.Value != null && was.Key != them && map.TryGetValue(them, out var old)) map[was.Key] = old;   // swap, so each defender has one man
            map[them] = d;
        }
        if (t.Matchups != null)
            foreach (var th in theirs)
                if (t.Matchups.TryGetValue(th.Id, out var did) && ours.FirstOrDefault(p => p.Id == did) is { } d) Put(th.Id, d);
        if (star != null && stopperId is { } sid && ours.FirstOrDefault(p => p.Id == sid) is { } st) Put(star.Id, st);
        return map;
    }

    /// <summary>Review: a stopper picked on Roles &amp; plans swaps into the matchups too, so no defender has two men.</summary>
    private void KeepPairingWhole()
    {
        if (Tac.Matchups == null || Fives() is not { } f || f.Star == null) return;
        var map = Pairing(Tac, f.Theirs, f.Ours, f.Star, Tac.StarStopperId);
        Tac.Matchups = Merge(map, f.Theirs);
    }

    /// <summary>The matchups to save: this opponent's five as paired; his bench's old entries dropped (review: a sub must not
    /// bring a second man for a defender); other opponents' entries kept.</summary>
    private Dictionary<int, int> Merge(Dictionary<int, Player> map, List<Player> theirs)
    {
        var m = Tac.Matchups != null ? new Dictionary<int, int>(Tac.Matchups) : new Dictionary<int, int>();
        if (NextGame?.Opponent is { } opp) foreach (var p in opp.Roster) m.Remove(p.Id);
        foreach (var kv in map) m[kv.Key] = kv.Value.Id;
        return m;
    }

    /// <summary>Writes a pairing: the matchups for their five and the stopper (whoever guards their star; none when the
    /// page sees no star, so an old stopper can't override the matchups unseen).</summary>
    private void WritePairing(Dictionary<int, Player> map, Player? star)
    {
        var theirs = Fives()?.Theirs ?? new List<Player>();
        SetIfEmployed(() =>
        {
            Tac.Matchups = Merge(map, theirs);
            Tac.StarStopperId = star != null && map.TryGetValue(star.Id, out var st) ? st.Id : null;
            MatchupsPicked();
        });
        _loading = true;
        SelectedStopper = Stoppers.FirstOrDefault(s => s.Player?.Id == Tac.StarStopperId) ?? SelectedStopper;
        _loading = false;
        UpdateFitSummary();
    }

    /// <summary>Run 349: a defender was pressed. The first press picks him; a second defender swaps the two.</summary>
    public void PickDefender(int id)
    {
        if (!CanPickPlan || Fives() is not { } f) return;
        if (_pickedDefender is not { } first || first == id) { _pickedDefender = _pickedDefender == id ? null : id; RefreshDefence(); return; }
        _pickedDefender = null;
        SwapDefenders(first, id);
    }

    /// <summary>Run 349: two defenders swap their men (a press on each, or a drag of one onto the other).</summary>
    public void SwapDefenders(int a, int b)
    {
        if (!CanPickPlan || a == b || Fives() is not { } f) return;
        var map = Pairing(Tac, f.Theirs, f.Ours, f.Star, ShownStopper);
        var ka = map.FirstOrDefault(kv => kv.Value.Id == a); var kb = map.FirstOrDefault(kv => kv.Value.Id == b);
        if (ka.Value == null || kb.Value == null) return;
        map[ka.Key] = kb.Value; map[kb.Key] = ka.Value;
        _pickedDefender = null;
        WritePairing(map, f.Star);
    }

    /// <summary>Run 349: Suggest matchups: the pairing whose worst grade is best (then the best total), over all 120.</summary>
    [RelayCommand]
    private void SuggestMatchups()
    {
        if (!CanPickPlan || Fives() is not { } f) return;
        var best = Best(f.Theirs, f.Ours);
        _pickedDefender = null;
        WritePairing(best, f.Star);
        Status = "Matchups set: the best defender left on each of their threats.";
    }

    public static Dictionary<int, Player> Best(List<Player> theirs, List<Player> ours)
    {
        IEnumerable<int[]> Perms(int[] a) => a.Length <= 1 ? new[] { a } : a.SelectMany((x, i) => Perms(a.Where((_, j) => j != i).ToArray()).Select(r => r.Prepend(x).ToArray()));
        int[]? bestP = null; double bs = double.MinValue;
        foreach (var p in Perms(Enumerable.Range(0, ours.Count).ToArray()))
        {
            var g = theirs.Select((t, i) => Balance(ours[p[i]], t)).ToList();
            double s = g.Min() * 10 + g.Sum();
            if (s > bs) { bs = s; bestP = p; }
        }
        return theirs.Select((t, i) => (t.Id, ours[bestP![i]])).ToDictionary(x => x.Id, x => x.Item2);
    }

    /// <summary>The stopper the next game will play: his while he decides, else yours.</summary>
    private int? ShownStopper => ShowsHisPlan ? HisPlanForNext(Me)?.Stopper : Tac.StarStopperId;
    private bool ShownDouble => ShowsHisPlan ? HisPlanForNext(Me)?.Double ?? false : Tac.DoubleStar;

    /// <summary>Run 349: the scheme cards, pressure, the double-team and the matchups (the projection's rows follow in <see cref="ApplyDefenceProjection"/>).</summary>
    private void RefreshDefence()
    {
        bool can = CanPickPlan;
        var next = NextGame;
        var on = next?.Date ?? Session.Today;
        var rot = CoachAi.Rotation(Me, on);
        var shown = ShownScheme;
        var lvl = Lvl;
        SchemeCards = Schemes.Select(o =>
        {
            var why = Hardwood.Core.Model.Systems.Reasons(o.Scheme!.Value, rot, lvl);
            var top = why.FirstOrDefault();
            string reason = o.Scheme == DefensiveScheme.Man ? "The baseline: asks nothing special" : top == null ? "" : Compact(Short(top.Text));
            var col = o.Scheme == DefensiveScheme.Man || top == null || Math.Abs(top.Effect) < 0.025 ? Controls.StatChip.Muted
                : top.Effect > 0 ? Controls.StatChip.Good : Controls.StatChip.Bad;
            return new SystemCard(o, o.Scheme == shown, can, reason, col, this);
        }).ToList();

        int pi = PressureIndex(ShowsHisPlan ? CoachAi.AssistantPressure : Tac.DefensiveAggression);
        PressureSteps = PressureScale.Select((p, i) => new PressureStep(p.Label, p.Value, i == pi, can, this)).ToList();

        // MATCHUPS
        var f = Fives();
        var list = new List<MatchupPair>();
        _mismatches = 0;
        if (f is { } v)
        {
            var map = Pairing(ShowsHisPlan ? new Tactic() : Tac, v.Theirs, v.Ours, v.Star, ShownStopper);   // his: by position, his stopper on their star
            foreach (var th in v.Theirs)
            {
                var d = map[th.Id];
                var t = Threat(th);
                int g = Grade(d, th);
                if (g < -1) _mismatches++;
                string themSub = $"{th.PrimaryPosition}" + (th == v.Star ? " · go-to man" : "");
                string youSub = $"{d.PrimaryPosition} · {(t.Interior ? "interior" : "perimeter")} D {DefenceAgainst(d, t.Interior)}";
                list.Add(new MatchupPair(th, themSub, $"{t.Word} {t.Value}", d, youSub, th == v.Star, th == v.Star && ShownDouble, g, _pickedDefender == d.Id, can, this));
            }
            string whose = ShowsHisPlan || Tac.Matchups == null ? " · by position" : "";
            MatchupsNote = (_mismatches > 0 ? $"{_mismatches} mismatch{(_mismatches == 1 ? "" : "es")} to fix" : "No mismatches") + whose;
        }
        else MatchupsNote = next == null ? "No game ahead to set them against" : "Not enough healthy players";
        Pairs = list;
        DefenceTabHeader = _mismatches > 0 ? $"Defence · {_mismatches} to fix" : "Defence";

        // The double-team
        HasStar = f?.Star != null;
        var star = f?.Star;
        DoubleText = ShownDouble ? $"✓ Double-teaming {star?.LastName ?? "their star"}" : "Double-team their go-to man";
        if (star != null && f is { } ff)
        {
            var open = ff.Theirs.Where(p => p != star).MaxBy(p => p.Attributes[Attr.ThreePoint]);
            DoubleNote = open != null ? $"Open looks: {open.LastName} ({open.Attributes[Attr.ThreePoint]} from three)" : "Open looks for the others";
            DoubleTip = $"{star.Name} shoots less and worse; his teammates get open looks.";
        }
        else { DoubleNote = next == null ? "No game ahead" : "No clear star to double"; DoubleTip = ""; }

        ApplyDefenceProjection();
        OnPropertyChanged(nameof(TheyGetTitle));
    }

    private static readonly string[] TheirZoneWho = { "finishes at the rim", "from close range", "from mid-range", "from three", "from three" };
    private static readonly Attr[] TheirZoneAttr = { Attr.Layup, Attr.CloseShot, Attr.MidRange, Attr.ThreePoint, Attr.ThreePoint };

    /// <summary>Run 349: the scheme's and pressure's lines, WHAT THEY'LL GET and WHAT IT MEANS from the finished projection.</summary>
    private void ApplyDefenceProjection()
    {
        var p = _proj; var d = _defDflt;
        var next = NextGame;
        var on = next?.Date ?? Session.Today;
        var rot = CoachAi.Rotation(Me, on);
        var theirFive = next != null ? TacticSetups.StartingFive(next.Opponent, on, Rest) : new List<Player>();

        // The selected scheme's + and − lines, naming your players (its fit reasons), and what it does to their shots.
        var lines = new List<ProCon>();
        var scheme = ShownScheme;
        if (scheme == DefensiveScheme.Man)
        {
            lines.Add(new ProCon(true, "Solid baseline: no holes to aim at"));
            var worst = Pairs.Where(x => x.IsMismatch).MinBy(x => x.Grade);
            lines.Add(new ProCon(false, worst != null ? $"{Lineups.Label(worst.You, Me.Roster)} on {worst.Them.LastName} is a mismatch" : "Lives on your matchups (all fine now)",
                "Man-to-man lives on your matchups: each man guards his own."));
        }
        else
        {
            var why = Hardwood.Core.Model.Systems.Reasons(scheme, rot, Lvl);
            var good = why.Where(r => r.Effect >= 0.025).MaxBy(r => r.Effect);
            var bad = why.Where(r => r.Effect <= -0.025).MinBy(r => r.Effect);
            if (good != null) lines.Add(new ProCon(true, Compact(Short(good.Text), Who(good.Text)), good.Text));
            if (bad != null) lines.Add(new ProCon(false, Compact(Short(bad.Text), Who(bad.Text)), bad.Text));
            if (good == null && bad == null) lines.Add(new ProCon(true, "Your defenders suit it about as well as most", Hardwood.Core.Model.Systems.Describe(scheme)));
        }
        // Their shots: the biggest clear change against the plain defence, as a + or −.
        if (p != null && d != null)
        {
            var moves = Enumerable.Range(0, 5).Select(i => (i, diff: (p.TheirZoneShare[i] - d.TheirZoneShare[i]) * 100))
                .Where(x => Math.Abs(x.diff) >= 1 && TacticProjection.Clear(p, d, TacticProjection.Stat.TheirZone0 + x.i, x.diff / 100)).OrderByDescending(x => Math.Abs(x.diff)).ToList();
            foreach (var m in moves.Take(2))
                lines.Add(new ProCon(m.diff < 0, $"{(m.diff < 0 ? "Takes away" : "Gives up")} {ZoneNames[m.i].ToLowerInvariant()} ({Signed(m.diff, "0")} pts)",
                    "The change in their share of shots from there, against a plain man-to-man, in the engine's projection."));
        }
        SchemeLines = lines;

        // Pressure: what the engine's pressure does: more turnovers forced, paid for in fouls (#1350, run 405).
        int pi = PressureIndex(ShowsHisPlan ? CoachAi.AssistantPressure : Tac.DefensiveAggression);
        string tov = p != null ? $"{p.TheirTurnovers:0.0} a game" : "";
        string fls = p != null ? $": {p.Fouls:0.0} a game" : "";
        const string pressTip = "Pressure moves the turnovers you force and the fouls you commit together: more of both above the middle, fewer of both below it. Your defenders' steals, perimeter defence and discipline matter more.";
        PressureLines = pi switch
        {
            2 => new[] { new ProCon(true, "The usual balance" + (tov.Length > 0 ? $": {tov} turnovers" : ""), pressTip) },
            > 2 => new[] { new ProCon(true, (pi == 4 ? "The most turnovers forced" : "More turnovers forced") + (tov.Length > 0 ? $": {tov}" : ""), pressTip), new ProCon(false, "More fouls" + fls, pressTip) },
            _ => new[] { new ProCon(false, (pi == 0 ? "Almost no turnovers forced" : "Fewer turnovers forced") + (tov.Length > 0 ? $": {tov}" : ""), pressTip), new ProCon(true, "Fewer fouls" + fls, pressTip) },
        };

        // 3 · WHAT THEY'LL GET: their shots against your defence, against how they shoot against a plain one.
        TheirShotShares = p?.TheirZoneShare;
        TheirZoneRows = p == null || d == null ? Array.Empty<MeansRow>() : Enumerable.Range(0, 5).Select(i =>
        {
            double diff = (p.TheirZoneShare[i] - d.TheirZoneShare[i]) * 100;
            bool clear = Math.Abs(diff) >= 1 && TacticProjection.Clear(p, d, TacticProjection.Stat.TheirZone0 + i, diff / 100);
            string word = !clear ? "About normal" : diff < 0 ? "Taken away" : "Given up";
            var col = !clear ? Controls.StatChip.Muted : diff < 0 ? Controls.StatChip.Good : Controls.StatChip.Bad;
            var who = theirFive.MaxBy(x => x.Attributes[TheirZoneAttr[i]]);
            string whoLine = who != null ? $"{who.LastName} {TheirZoneWho[i]} ({who.Attributes[TheirZoneAttr[i]]})" : "";
            return new MeansRow(ZoneNames[i], $"{p.TheirZoneShare[i] * 100:0}%", word, col,
                $"{p.TheirZoneShare[i] * 100:0}% of their shots against your defence; {d.TheirZoneShare[i] * 100:0}% against a plain man-to-man. {whoLine}");
        }).ToList();

        // 4 · WHAT IT MEANS (defence), against the same plan with a plain defence.
        DefMeansRows = p == null || d == null ? Array.Empty<MeansRow>() : new[]
        {
            Means(p, d, TacticProjection.Stat.AllowedPer100, "Their points per 100", $"{p.AllowedPer100:0.0}", p.AllowedPer100 - d.AllowedPer100, 1, false, "0.0", "Points they score per 100 possessions."),
            Means(p, d, TacticProjection.Stat.PointsAgainst, "Their points a game", $"{p.PointsAgainst:0.0}", p.PointsAgainst - d.PointsAgainst, 1, false, "0.0", "Points they score a game."),
            Means(p, d, TacticProjection.Stat.TheirTurnovers, "Turnovers you force", $"{p.TheirTurnovers:0.0}", p.TheirTurnovers - d.TheirTurnovers, 1, true, "0.0", "Their turnovers a game."),
            Means(p, d, TacticProjection.Stat.Fouls, "Fouls a game", $"{p.Fouls:0.0}", p.Fouls - d.Fouls, 1, false, "0.0", "Your fouls a game."),
            Means(p, d, TacticProjection.Stat.DefRebShare, "Defensive rebounds", $"{p.DefRebShare * 100:0}%", (p.DefRebShare - d.DefRebShare) * 100, 100, true, "0", "The share of their misses you rebound."),
            new MeansRow("Mismatches", _mismatches == 0 ? "None" : $"{_mismatches}", _mismatches == 0 ? "" : "see MATCHUPS", _mismatches == 0 ? Controls.StatChip.Good : Controls.StatChip.Bad,
                Tac.Matchups != null && !ShowsHisPlan
                    ? "Matchups graded Mismatch on the left. The projection plays your matchups, so their cost is already in the numbers above."
                    : "Matchups graded Mismatch on the left, by position: the head coach's way, which the engine follows loosely (a defender at the man's position most of the time). Set them (swap or Suggest) and the engine plays them."),
        }.Select(r => r with { Tip = r.Tip.Replace("the system's own mix of plays at normal pace", "a plain man-to-man at Balanced pressure") }).ToList();
    }

    /// <summary>A reason in at most seven words (danny-less-text-fm-layout-dec2; the full one is in the tooltip): "Label: level"
    /// plus who, then without who, then the label plus who, then the label alone (its colour says strength or weakness).</summary>
    private static string Compact(string reason, string who = "")
    {
        static int Words(string x) => x.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        string label = reason.IndexOf(": ", StringComparison.Ordinal) is var c and > 0 ? reason[..c] : reason;
        foreach (var x in new[] { reason + who, reason, label + who, label })
            if (Words(x) <= 7) return x;
        return label;
    }

    /// <summary>"(best is Queta, 9)" → " (Queta 9)", so a reason names the player.</summary>
    private static string Who(string reason)
    {
        int i = reason.IndexOf("(best is ", StringComparison.Ordinal);
        if (i < 0) return "";
        var inner = reason[(i + 9)..].TrimEnd(')');
        int c = inner.LastIndexOf(", ", StringComparison.Ordinal);
        if (c <= 0) return "";
        var name = inner[..c]; int sp = name.LastIndexOf(' ');
        return $" ({(sp > 0 ? name[(sp + 1)..] : name)} {inner[(c + 2)..]})";   // last name: "(Barnes 18)"
    }
}
