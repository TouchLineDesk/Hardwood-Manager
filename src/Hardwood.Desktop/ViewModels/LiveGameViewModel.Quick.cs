using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 543: one choice in a quick control: what it is, how it compares with now, and why.</summary>
/// <param name="Tag">"Good", "OK", "Poor", "On now", or a plain fact ("Tired"); empty shows none.</param>
public sealed record QuickChoice(string Label, string Note, string Tag, IBrush TagBack, string What, string Why, bool On, bool Enabled, Action Do)
{
    public bool HasNote => Note.Length > 0;
    public bool HasTag => Tag.Length > 0;
    public bool HasWhat => What.Length > 0;
    public bool HasWhy => Why.Length > 0;
    public IRelayCommand Pick => new RelayCommand(Do, () => Enabled && !On);
    public string Key => $"{Label}|{Note}|{Tag}|{What}|{Why}|{On}|{Enabled}";
}

/// <summary>Run 543: how it has gone since a change ("Motion", "6 trips, 9 points").</summary>
public sealed record SinceRow(string Name, string Line);

/// <summary>
/// Run 543 (Danny's `danny-match-screen-dec24`, slice 2, under `danny-match-clarity-dec24`): the quick controls. A sub, a saved
/// plan, the offence, the defence or a matchup in two clicks from the bar under the court, or from a click on a player. Each choice
/// says what it does, whether it is better than now, and why; the tags come from <see cref="LiveAdvice"/>, which is
/// measured in the engine. They change what the Tactics tab changes, the same way: for this game, from the next possession.
/// </summary>
public sealed partial class LiveGameViewModel
{
    private static readonly IBrush TagGood = Hex("#1F7A4D"), TagOk = Hex("#4A5366"), TagPoor = Hex("#B3261E"), TagAmber = Hex("#A85A00"), TagNow = Hex("#6E5518");

    /// <summary>The control that is open ("sub", "plan", "play", "offence", "defence", "matchup"), or "".</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(QuickOpen), nameof(HasCall), nameof(CanQuickBack))] private string _quick = "";
    /// <summary>The man the second step is about: who comes out (a sub), or whose defender changes (a matchup).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanQuickBack))] private Player? _quickMan;
    [ObservableProperty] private string _quickTitle = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasQuickNote))] private string _quickNote = "";
    public bool HasQuickNote => QuickNote.Length > 0;
    public bool QuickOpen => Quick.Length > 0;
    public bool CanQuickBack => QuickMan != null || QuickPlay != null;
    public ObservableCollection<QuickChoice> QuickRows { get; } = new();

    /// <summary>The reasons are shown; a player who no longer needs them turns them off (kept in the app's settings).</summary>
    public bool Explain
    {
        get => AppSettings.Current.MatchExplain;
        set { if (AppSettings.Current.MatchExplain == value) return; AppSettings.Current.MatchExplain = value; AppSettings.Current.Save(); OnPropertyChanged(); QuickRows.Clear(); BuildQuick(); if (WhiteboardUp) BuildWhiteboard(); UpdateBenchRow(); }
    }

    /// <summary>The trip on screen is the game's last: nothing asked for now can come. Says so.</summary>
    private bool LastTrip()
    {
        if (Watching) return true;   // W1 (run 583): nobody asks you for anything, and you ask for nothing
        if (!_live.Complete) return false;
        if (!Complete) Status = "Too late: the game is over after this trip.";
        CloseQuick();
        return true;
    }

    /// <summary>Open a control; the open one's name closes it.</summary>
    [RelayCommand]
    public void OpenQuick(string which)
    {
        if (LastTrip()) return;
        if (which == "play" && InTimeout) { ShowWhiteboard(); return; }   // run 549
        if (Quick == which) { CloseQuick(); return; }
        ShowBreak = false;   // the card is over the court; "Break card" brings it back
        BenchMan = null;
        Sheet = -1; QuickMan = null; QuickPlay = null; Quick = which;
        QuickRows.Clear(); BuildQuick();
    }
    [RelayCommand] public void CloseQuick() { Quick = ""; QuickMan = null; QuickPlay = null; QuickRows.Clear(); }
    [RelayCommand] public void QuickBack() { QuickMan = null; QuickPlay = null; QuickRows.Clear(); BuildQuick(); }

    /// <summary>A player clicked on the court: yours, who should come in for him; theirs, who should guard him.</summary>
    public void PickOnCourt(Player p)
    {
        if (ShowBreak || BoardUp || SheetOpen || LastTrip()) return;
        bool ours = FiveShown(UsHome).Contains(p);
        if (!ours && !FiveShown(!UsHome).Contains(p)) return;
        // Run 545: a man picked on the bench row goes in for the one clicked.
        if (BenchMan is { } go) { if (ours) SubFor(p, go); else Status = $"{Nm(p)} is one of theirs. Click the man {Nm(go)} replaces."; return; }
        Quick = ours ? "sub" : "matchup"; QuickMan = p; QuickPlay = null;
        QuickRows.Clear(); BuildQuick();
    }

    // ---------------------------------------------------------------- the bar's words
    public bool SubWaiting => !Complete && _live.LineupPending(Us);
    public bool TimeoutWaiting => !Complete && _live.TimeoutPending(Us);
    public bool TimeoutIdle => !TimeoutWaiting;
    private (bool Sub, bool Timeout, PlayRequest? Play) _waits;
    private void RaiseWaiting()
    {
        var play = Complete ? null : _live.PlayPending(Us);
        if (_waits == (SubWaiting, TimeoutWaiting, play)) return;
        _waits = (SubWaiting, TimeoutWaiting, play);
        OnPropertyChanged(nameof(PlayWaiting)); OnPropertyChanged(nameof(PlayIdle)); OnPropertyChanged(nameof(PlayChip));
        OnPropertyChanged(nameof(SubWaiting)); OnPropertyChanged(nameof(TimeoutWaiting)); OnPropertyChanged(nameof(TimeoutIdle));
    }

    [RelayCommand]
    public void CancelSub()
    {
        if (!SubWaiting) return;
        _live.CancelLineup(Us); _asked = null;
        _subsAt = _subsWas;
        _since.RemoveAll(s => s.Kind == "sub" && s.Asked);
        SyncLineup((UsHome ? _live.HomeOnCourt : _live.AwayOnCourt).OrderBy(p => p.PrimaryPosition).ToList());
        Status = "Sub called off.";
        FindTip();
        UpdateSubChip(); UpdatePanel(); BuildQuick(); ShowSince(); RaiseWaiting();
    }
    [RelayCommand]
    public void CancelTimeout()
    {
        if (!TimeoutWaiting) return;
        _live.CancelTimeout(Us);
        Status = "Timeout called off.";
        RaiseTimeoutProps(); RaiseWaiting(); UpdateBenchRow();
    }

    // ---------------------------------------------------------------- the choices
    /// <summary>The ten in the picture, with their energy as the picture has it: advice never runs ahead of what you have seen.</summary>
    /// <param name="playing">With the late-game plan in place of the main one while it is on, as the engine plays it (a sub is about
    /// what is being run); a change of plan is about the main plan.</param>
    private (FloorSide Us, FloorSide Them)? Sides(bool playing)
    {
        var (us, them) = (FiveShown(UsHome).ToList(), FiveShown(!UsHome).ToList());
        if (us.Count != 5 || them.Count != 5) return null;
        var r = _live.Result;
        double Energy(Player p) => LineShown(r.Home.Team.Roster.Contains(p) ? r.Home : r.Away, p).Energy;
        FloorSide Side(Team t, List<Player> five, bool late)
        {
            var side = FloorSide.Of(t, t == Us ? Them : Us, five, Energy, _live.Rules.OneAndOne);
            if (!playing || !late || t.Tactic.Presets.FirstOrDefault(p => p.Name == t.Tactic.LateGamePreset) is not { } preset) return side;
            var tac = new Tactic { Roles = t.Tactic.Roles, StarStopperId = t.Tactic.StarStopperId, Levers = t.Tactic.Levers };
            preset.ApplyTo(tac);
            return side with { Tactic = tac };
        }
        return (Side(Us, us, LateOn), Side(Them, them, UsHome ? _clutchAway : _clutchHome));
    }

    private static (string, IBrush) TagOf(double gain) => LiveAdvice.Tag(gain) switch
    {
        AdviceTag.Good => ("Good", TagGood), AdviceTag.Poor => ("Poor", TagPoor), _ => ("OK", TagOk),
    };

    /// <summary>"Suits your five better, but works worse against their zone.": what speaks for it, then what speaks against it
    /// (the other way round when it is the worse choice).</summary>
    public static string Because(double gain, IEnumerable<string> plus, IEnumerable<string> minus, string none)
    {
        string p = string.Join(" and ", plus), m = string.Join(" and ", minus);
        string s = p.Length == 0 && m.Length == 0 ? none : p.Length == 0 ? m : m.Length == 0 ? p : gain >= 0 ? $"{p}, but {m}" : $"{m}, but {p}";
        return s.Length == 0 ? "" : char.ToUpperInvariant(s[0]) + s[1..] + ".";
    }

    /// <summary>The reasons for a plan's tag, each worth at least this many points per 100 trips.</summary>
    private const double Worth = 1;
    private static string PlanWhy(LiveAdvice.PlanGain g, string now, string theirs, bool attack = true, int most = 5)
    {
        var (plus, minus) = (new List<string>(), new List<string>());
        // A Good or a Poor always gives its biggest reason, even when it is made of small ones.
        double least = Worth;
        if (LiveAdvice.Tag(g.Total) != AdviceTag.Ok) least = Math.Min(least, new[] { g.Suits, g.Against, g.Known, g.Shots, g.Ball }.Max(v => v * Math.Sign(g.Total)));
        var said = new List<(double By, string Better, string Worse)>();
        void Say(double v, string better, string worse) => said.Add((v, better, worse));
        Say(g.Suits, $"suits the five out there better than {now}", $"suits the five out there less than {now}");   // H818 (run 562): against what, since the stars rate the whole rotation
        Say(g.Against, $"works better against {theirs}", $"works worse against {theirs}");
        Say(g.Known, "your team knows it better", "your team has run it less");
        Say(g.Shots, attack ? "gets you better shots" : "gives them tougher shots", attack ? "gets you worse shots" : "gives them easier shots");
        Say(g.Ball, attack ? "loses the ball less" : "wins the ball more", attack ? "loses the ball more" : "wins the ball less");
        // The biggest are the ones said, in the order above.
        var top = said.Where(x => x.By >= least).OrderByDescending(x => x.By).Take(most).Concat(said.Where(x => x.By <= -least).OrderBy(x => x.By).Take(most)).ToList();
        foreach (var x in said.Where(top.Contains)) { if (x.By > 0) plus.Add(x.Better); else minus.Add(x.Worse); }
        return Because(g.Total, plus, minus, $"little between it and {now}");
    }

    internal static string WhatIt(OffensiveSystem s) => s switch
    {
        OffensiveSystem.Balanced => "A bit of everything.",
        OffensiveSystem.PickAndRoll => "A screen frees your ball handler to drive or pass.",
        OffensiveSystem.Motion => "Cutting and passing. More open corner threes.",
        OffensiveSystem.PostCentric => "Throw it inside. Slower, closer shots.",
        OffensiveSystem.PaceAndSpace => "Run and shoot threes.",
        _ => "Your best scorer takes on his man.",
    };
    internal static string WhatIt(DefensiveScheme s) => s switch
    {
        DefensiveScheme.Man => "Each man guards his own.",
        DefensiveScheme.SwitchEverything => "Trade men on every screen.",
        DefensiveScheme.Zone23 => "Guard areas. Closes the lane, leaves threes.",
        DefensiveScheme.Drop => "Your big man stays by the rim, leaves mid-range shots.",
        DefensiveScheme.Zone131 => "Trap the ball. Steals, but open corners.",
        _ => "Guard areas, but stay close to the shooters.",
    };

    /// <summary>The open control's choices. Only a row that changed is replaced, so a possession ending never takes a button from under the mouse.</summary>
    private void BuildQuick()
    {
        if (!QuickOpen || _live == null) return;
        if (_live.Complete || Sides(playing: Quick is "sub" or "matchup" or "play") is not { } sides) { CloseQuick(); return; }
        // Whoever the second step is about has gone off: back to the first.
        if (QuickMan is { } gone && !(Quick == "sub" ? sides.Us : sides.Them).Five.Contains(gone)) QuickMan = null;
        var rows = new List<QuickChoice>();
        bool late = LateOn;
        QuickNote = "";
        switch (Quick)
        {
            case "sub": SubChoices(rows, sides.Us, sides.Them); break;
            case "matchup": MatchupChoices(rows, sides.Us, sides.Them); break;
            case "play": PlayChoices(rows, sides.Us, sides.Them); break;
            default:
                PlanChoices(rows, sides.Us, sides.Them);
                if (Quick is "offence" or "defence") { if (Explain && !late) QuickNote = NothingBeatsIt(rows); }   // the late-game note has the line then, and the tags stay
                if (late) QuickNote = $"Your late-game plan, {Us.Tactic.LateGamePreset}, is on. A change here counts when your main plan comes back.";
                break;
        }
        if (!Explain) rows = rows.Select(r => r with { What = "", Why = "" }).ToList();
        while (QuickRows.Count > rows.Count) QuickRows.RemoveAt(QuickRows.Count - 1);
        for (int i = 0; i < rows.Count; i++)
            if (i >= QuickRows.Count) QuickRows.Add(rows[i]);
            else if (QuickRows[i].Key != rows[i].Key) QuickRows[i] = rows[i];
    }

    /// <summary>
    /// K96's first half (run 548): when no other choice is Good, the card says so once, at the top, naming what you run now. When every
    /// one of them is Poor their red tags go too (Brooklyn read "Poor" 224 times in one game); each still gives its reason.
    /// </summary>
    public static string NothingBeatsIt(List<QuickChoice> rows)
    {
        var others = rows.Where(r => !r.On).ToList();
        if (rows.FirstOrDefault(r => r.On) is not { } now || others.Count == 0 || others.Any(r => r.Tag == "Good")) return "";
        bool allPoor = others.All(r => r.Tag == "Poor");
        if (!allPoor) return $"Nothing here is clearly better than {char.ToLowerInvariant(now.Label[0])}{now.Label[1..]} right now.";
        for (int i = 0; i < rows.Count; i++) if (!rows[i].On) rows[i] = rows[i] with { Tag = "" };
        return $"{now.Label} is your best choice with these five. Every other one would cost you points.";
    }

    private void PlanChoices(List<QuickChoice> rows, FloorSide us, FloorSide them)
    {
        var (t, cfg, college) = (Us.Tactic, _live.Config, _live.Rules.OneAndOne);
        var theirs = Playing(Them, UsHome ? _clutchAway : _clutchHome);
        string TheyDefend() => TheirScheme(theirs.Scheme);
        string TheyRun() => TheirSystem(theirs.System);
        QuickChoice Row(string name, string note, bool on, LiveAdvice.PlanGain g, string what, string why, Action pick)
        {
            var (tag, back) = on ? ("On now", TagNow) : TagOf(g.Total);
            return new(name, note, tag, back, what, on ? "" : why, on, true, pick);
        }
        if (Quick == "offence")
        {
            QuickTitle = "How should you attack?";
            foreach (var s in Enum.GetValues<OffensiveSystem>())
            {
                var g = LiveAdvice.Offence(us, them, theirs.Scheme, t.System, s, cfg, college);
                rows.Add(Row(Systems.Name(s), "", s == t.System, g, WhatIt(s), PlanWhy(g, Systems.Name(t.System).ToLowerInvariant(), TheyDefend()),
                    () => { Change("system", Systems.Name(s), x => x.System = s); CloseQuick(); }));
            }
        }
        else if (Quick == "defence")
        {
            QuickTitle = "How should you defend?";
            foreach (var s in Tactics.Schemes(CollegeGameNow))
            {
                var g = LiveAdvice.Defence(us, them, theirs.System, t.Scheme, s, cfg, college);
                rows.Add(Row(Systems.Name(s), "", s == t.Scheme, g, WhatIt(s), PlanWhy(g, Systems.Name(t.Scheme).ToLowerInvariant(), TheyRun(), attack: false),
                    () => { Change("scheme", Systems.Name(s), x => x.Scheme = s); CloseQuick(); }));
            }
        }
        else
        {
            QuickTitle = "Switch the whole plan";
            bool found = false;
            foreach (var p in (_tipPlan is { } tip ? new[] { tip } : Array.Empty<TacticPreset>()).Concat(t.Presets))
            {
                bool on = !found && SamePlan(p, t); found |= on;
                var g = LiveAdvice.Offence(us, them, theirs.Scheme, t.System, p.System, cfg, college) + LiveAdvice.Defence(us, them, theirs.System, t.Scheme, p.Scheme, cfg, college);
                string why = p.System == t.System && p.Scheme == t.Scheme ? "The same offence and defence, at another tempo or with other settings."
                    : PlanWhy(g, "what you run now", "what they run");
                rows.Add(Row(p.Name, "", on, g, $"{Systems.Name(p.System)}, {Systems.Name(p.Scheme).ToLowerInvariant()}, {Paces.Word(p.Pace, PaceNormal).ToLowerInvariant()} pace.", why, () => TakePlan(p)));
            }
            if (Explain) QuickNote = "Rated on the offence and defence only, not on pace or the other settings.";
            if (t.Presets.Count == 0) QuickNote = "You have no saved plans yet. Save one on the Tactics page before a game, and it is here in one click.";
        }
    }

    // ---- a saved plan ----
    private TacticPreset? _tipPlan;
    private static readonly string[] PlanLevers = { "system", "scheme", "pace", "threes", "glass", "pressure", "stars", "double", "press" };
    private static bool SamePlan(TacticPreset p, Tactic t) => p.System == t.System && p.Scheme == t.Scheme && p.Pace == t.Pace && p.ThreePointEmphasis == t.ThreePointEmphasis && p.CrashGlass == t.CrashGlass
        && p.DefensiveAggression == t.DefensiveAggression && p.StarUsage == t.StarUsage && p.DoubleStar == t.DoubleStar && p.FullCourtPress == t.FullCourtPress;
    private void TakePlan(TacticPreset p)
    {
        if (Complete) return;
        foreach (var lever in PlanLevers.Skip(1)) { _changed.Add(lever); DropShoutsOn(lever); }
        Change("system", $"Plan: {p.Name}", p.ApplyTo, follow: false);
        Track("plan", p.Name);
        CloseQuick();
    }

    // ---- a sub ----
    private void SubChoices(List<QuickChoice> rows, FloorSide us, FloorSide them)
    {
        var box = UsHome ? _live.Result.Home : _live.Result.Away;
        var asked = _live.LineupPending(Us) && _asked is { Count: 5 } a ? a : null;
        if (QuickMan is not { } man)
        {
            QuickTitle = "Who comes out?";
            foreach (var p in us.Five.OrderBy(us.Energy))
            {
                var l = LineShown(box, p);
                bool leaving = asked != null && !asked.Contains(p);
                int left = _live.FoulsToFoulOut - l.Fouls;
                var (tag, back) = leaving ? ("Coming off", TagNow) : left == 1 ? ("1 foul left", TagPoor)
                    : Legs(l.Energy, _live.SubOutEnergy) switch { LegState.Tired => ("Tired", TagPoor), LegState.Tiring => ("Tiring", TagAmber), _ => ("Fresh", TagOk) };
                string why = left == 1 ? "One more foul and he is out of the game." : l.Energy < Controls.MatchCourt.TiredBelow ? "He shoots and defends worse as he tires." : "";
                rows.Add(new(Nm(p), $"{100 * l.Energy:0}% energy · {l.Points} pts · {l.Fouls}F", tag, back, "", why, false, !leaving, () => { QuickMan = p; QuickRows.Clear(); BuildQuick(); }));
            }
            return;
        }
        QuickTitle = $"Who goes in for {Nm(man)}?";
        var five = asked != null && asked.Contains(man) ? asked : us.Five.ToList();
        var now = us with { Five = five };
        var bench = OurPlayers.Select(x => x.Player).Where(p => !five.Contains(p) && !us.Five.Contains(p) && !LineShown(box, p).FouledOut)
            .Select(p => (P: p, Gain: LiveAdvice.Sub(now, man, p, them, _live.Config, _live.Rules.OneAndOne))).OrderByDescending(x => x.Gain.Total).ThenBy(x => x.P.Id);
        foreach (var (p, gain) in bench)
        {
            var l = LineShown(box, p);
            // Under college rules a Good sub did no better than leaving it to the assistant (−0.2, se 1.5, over 3,500 games), so it is
            // not promised there. A Poor one was worse by 6.
            var (tag, back) = _live.Rules.OneAndOne && LiveAdvice.Tag(gain.Total) == AdviceTag.Good ? ("OK", TagOk) : TagOf(gain.Total);
            rows.Add(new(Nm(p), $"{p.PrimaryPosition} · {100 * l.Energy:0}% energy · {l.Fouls}F", tag, back, "", SubWhy(gain), false, true, () => SubFor(man, p)));
        }
        QuickNote = rows.Count == 0 ? "Nobody on the bench can go in."
            : Explain ? $"The five you pick stay on for about {_live.Config.ManualLineupHoldSeconds / 60:0} minutes. Then your assistant makes the subs again." : "";
    }

    /// <summary>What a sub brings and costs: the parts of the number behind its tag, the biggest first, so the words can't say
    /// one thing and the tag another.</summary>
    /// <param name="most">How many of the parts are said on each side.</param>
    public static string SubWhy(LiveAdvice.SubGain g, int most = 2)
    {
        var parts = new (double By, string Better, string Worse)[]
        {
            (g.Scoring, "a better scorer", "a worse scorer"), (g.Defending, "a better defender", "a worse defender"), (g.Boards, "a better rebounder", "a worse rebounder"),
            (g.Ball, "better on the ball", "worse on the ball"), (g.Suits, "a better fit for what you run", "a worse fit for what you run"), (g.Legs, "fresher", "more tired"),
        }.OrderByDescending(x => Math.Abs(x.By)).ToList();
        // The biggest part on the tag's own side is always said, however the rest is made up.
        double lead = parts.Where(x => x.By * g.Total > 0).Select(x => Math.Abs(x.By)).DefaultIfEmpty(0).Max();
        bool Says(double by) => Math.Abs(by) >= Worth || LiveAdvice.Tag(g.Total) != AdviceTag.Ok && by * g.Total > 0 && Math.Abs(by) >= lead;
        string s = Because(g.Total, parts.Where(x => x.By > 0 && Says(x.By)).Take(most).Select(x => x.Better), parts.Where(x => x.By < 0 && Says(x.By)).Take(most).Select(x => x.Worse), "much the same player");
        return $"He is {char.ToLowerInvariant(s[0])}{s[1..]}";
    }

    /// <summary>Ask for one man in place of another at the next dead ball; a sub already waiting is kept.</summary>
    private void SubFor(Player man, Player p)
    {
        if (LastTrip()) return;
        var next = NextFive();
        if (next.Contains(p)) Status = $"{Nm(p)} is already on his way in.";
        else if (!next.Contains(man)) Status = $"Too late: {Nm(man)} has already come off.";
        else if ((UsHome ? _live.Result.Home : _live.Result.Away).LineFor(p).FouledOut) Status = $"{Nm(p)} has fouled out.";
        else
        {
            next[next.IndexOf(man)] = p;
            AskFor(next);
            Track("sub", $"{Nm(p)} for {Nm(man)}");
            Status = $"{Nm(p)} in for {Nm(man)} at the next dead ball.";
        }
        BenchMan = null;
        RaiseWaiting(); CloseQuick(); UpdateBenchRow();
    }

    // ---- a matchup ----
    private void MatchupChoices(List<QuickChoice> rows, FloorSide us, FloorSide them)
    {
        var t = Us.Tactic;
        var scheme = Playing(Us, UsHome ? _clutchHome : _clutchAway).Scheme;
        if (IsZone(scheme))
        {
            QuickMan = null;
            QuickTitle = "Who guards whom?";
            QuickNote = $"You're in {TacticSnapshot.SchemeWords(scheme)}: your men guard areas, so nobody has one man. "
                + (scheme == t.Scheme ? "Choose man-to-man under Defence first." : "It is your late-game plan, and stays while the game is close.");
            return;
        }
        var map = FloorPairing(t, us.Five, them.Five, TheirStar(them.Five));
        var shots = _live.Result.Plays.Take(_playsShown).Where(e => e.Kind == PlayKind.Shot && e.Actor != null).ToList();
        static string Of(IReadOnlyCollection<PlayEvent> x) => x.Count == 0 ? "no shots" : $"{x.Count(e => e.Made)} of {x.Count}";
        // Measured over 23,500 games (`hardwood liveadvice --kind matchup`): the switches the engine's own numbers call good did no
        // better than leaving things alone, so none is marked Good or Poor here. The facts are given and the choice is his.
        if (Explain) QuickNote = "One switch changes little: no more than a point or two in 100 trips. So none is marked Good or Poor.";
        if (QuickMan is not { } man)
        {
            QuickTitle = "Whose defender do you want to change?";
            foreach (var p in them.Five.OrderByDescending(p => shots.Where(e => e.Actor == p && e.Made).Sum(e => e.Zone.IsThree() ? 3 : 2)).ThenBy(p => p.Id))
            {
                var d = map[p.Id];
                rows.Add(new(Nm(p), $"{Of(shots.Where(e => e.Actor == p).ToList())} tonight", "", TagOk, "",
                    shots.Where(e => e.Actor == p && e.Defender == d).ToList() is { Count: > 0 } on ? $"Guarded by {Nm(d)}: {Of(on)} on him." : $"Guarded by {Nm(d)}. No shots on him yet.", false, true, () => { QuickMan = p; QuickRows.Clear(); BuildQuick(); }));
            }
            return;
        }
        QuickTitle = $"Who guards {Nm(man)}?";
        var has = map[man.Id];
        bool inside = TacticsViewModel.Threat(man).Interior;
        int D(Player x, bool rim) => TacticsViewModel.DefenceAgainst(x, rim);
        rows.Add(new(Nm(has), $"{(inside ? "inside" : "outside")} defence {D(has, inside)}", "On now", TagNow, "", "", true, true, () => { }));
        foreach (var d in us.Five.Where(x => x != has).OrderByDescending(x => D(x, inside)).ThenBy(x => x.Id))
        {
            var other = them.Five.First(p => p.Id == map.First(kv => kv.Value == d).Key);
            bool rim = TacticsViewModel.Threat(other).Interior;
            rows.Add(new(Nm(d), $"{(inside ? "inside" : "outside")} defence {D(d, inside)}", "", TagOk, "",
                $"{Nm(has)} then takes {Nm(other)}: {(rim ? "inside" : "outside")} defence {D(has, rim)} for {Nm(d)}'s {D(d, rim)}.", false, true,
                () => { if (GuardWith(man, d)) Track("guard", $"{Nm(d)} on {Nm(man)}"); CloseQuick(); }));
        }
    }

    // ---------------------------------------------------------------- is it working?
    /// <summary>A change and what has happened since: its trips begin with the first one played under it.</summary>
    private sealed class Since
    {
        public required string Kind, Name;
        public bool Off => Kind is "offence" or "plan" or "sub" or "shout";
        public bool Def => Kind != "offence";
        /// <summary>Asked for, and the engine hasn't played a trip with it yet: it can still be called off.</summary>
        public bool Asked = true;
        /// <summary>It waits while the late-game plan is played in its place.</summary>
        public bool Held;
        public int Wait, Trips, Points, Faced, Stops, Allowed;
        private static string Trip(int n) => n == 1 ? "1 trip" : $"{n} trips";
        public string Line => Trips + Faced == 0 ? (Held ? "Waits for your main plan" : "Starts on the next trip")
            : Off && Def ? $"{Points}-{Allowed} since, {Trip(Trips + Faced)}"
            : Off ? $"{GameCalls.Pts(Points)} in {Trip(Trips)}"
            : $"{Stops} {(Stops == 1 ? "stop" : "stops")} in {Trip(Faced)}";
    }
    /// <summary>How many changes are followed.</summary>
    public const int SinceKept = 3;
    private readonly List<Since> _since = new();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSince))] private IReadOnlyList<SinceRow> _sinceRows = Array.Empty<SinceRow>();
    public bool HasSince => SinceRows.Count > 0;
    private bool LateOn => UsHome ? _clutchHome : _clutchAway;

    /// <summary>Follow a change ("offence", "defence", "plan", "sub", "guard"). A new offence ends the count of the last one and of a
    /// whole plan, a new plan ends both ends' counts; subs and matchups run beside them.</summary>
    private void Track(string kind, string name)
    {
        _since.RemoveAll(s => s.Name == name || kind switch
        {
            "offence" => s.Kind is "offence" or "plan", "defence" => s.Kind is "defence" or "plan", "plan" => s.Kind is "offence" or "defence" or "plan",
            // Another man on him: the one before no longer has him.
            "guard" => s.Kind == "guard" && s.Name.EndsWith(name[name.LastIndexOf(" on ", StringComparison.Ordinal)..], StringComparison.Ordinal), _ => false,
        });
        // The trip being drawn was already played when this was asked for.
        _since.Insert(0, new Since { Kind = kind, Name = name, Wait = _script != null ? 2 : 1, Held = kind is not ("sub" or "guard") && LateOn });
        while (_since.Count > SinceKept) _since.RemoveAt(_since.Count - 1);
        ShowSince();
    }
    /// <summary>The assistant's halftime read goes on, or comes off: what you ran before is no longer being played.</summary>
    private void EndPlanCounts() { if (_since.RemoveAll(s => s.Kind is "offence" or "defence" or "plan") > 0) ShowSince(); }
    private int _startHome, _startAway;
    /// <summary>The engine has played another trip: what was asked for before it is on.</summary>
    private void TripPlayed() { foreach (var s in _since) s.Asked = false; }
    /// <summary>A trip has played out on screen.</summary>
    private void CountTrip(bool homeOffence)
    {
        if (_since.Count == 0) return;
        int us = UsHome ? _live.HomeScore - _startHome : _live.AwayScore - _startAway, them = UsHome ? _live.AwayScore - _startAway : _live.HomeScore - _startHome;
        foreach (var s in _since)
        {
            s.Held = LateOn && s.Kind is not ("sub" or "guard");
            if (s.Wait > 0 && --s.Wait > 0 || s.Held) continue;
            if (homeOffence == UsHome) s.Trips++; else { s.Faced++; if (them == 0) s.Stops++; }
            s.Points += us; s.Allowed += them;
        }
        ShowSince();
    }
    private void ShowSince()
    {
        var rows = _since.Select(s => new SinceRow(s.Name, s.Line)).ToList();
        if (PlaysSoFar is { } plays) rows.Add(plays);
        if (!rows.SequenceEqual(SinceRows)) SinceRows = rows;
    }
}
