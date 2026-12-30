using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 549: one play on the timeout's whiteboard: its choice, its drawing, and the shirt number of the man it is drawn for.</summary>
public sealed record BoardPlayRow(QuickChoice C, CalledPlay Play, string Number);

/// <summary>
/// Run 549 (Danny's `danny-match-screen-dec24`, slice 4, part 2): your timeout. The game stops at the dead ball and a whiteboard shows
/// the four plays, drawn, and who should shoot, rated as "Call a play" rates them (<see cref="LiveAdvice.PlayBench"/>), for the ten who
/// come out of it. The engine has taken the timeout and not yet played the trip (<c>LiveGame.OpenTrip</c>), so nothing here is ahead of
/// the picture. Your own timeouts always stop; the ones your assistant calls to set up a late play do while "Stop at breaks" is on.
/// </summary>
public sealed partial class LiveGameViewModel
{
    /// <summary>What the trip about to be played began with, kept while the timeout holds the game.</summary>
    private (int Plays, double Elapsed, int Timeouts, int Media, List<string> Clutch)? _open;
    private bool _stepping;
    /// <summary>The court can be seen from the board while the controls are there to come back with.</summary>
    public bool CanSeeCourt => ControlsShown;

    /// <summary>The game is stopped in your timeout, whether the board is up or the court is showing.</summary>
    [ObservableProperty] private bool _inTimeout;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(BoardUp))] private bool _whiteboardUp;
    [ObservableProperty] private string _whiteTitle = "";
    [ObservableProperty] private string _whiteLeft = "";
    [ObservableProperty] private string _whiteTip = "";
    [ObservableProperty] private string _whiteNote = "";
    [ObservableProperty] private string _whiteWho = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(WhiteHasPlay), nameof(WhiteGo))] private PlayRequest? _whitePick;
    [ObservableProperty] private IReadOnlyList<BoardPlayRow> _whitePlays = Array.Empty<BoardPlayRow>();
    [ObservableProperty] private IReadOnlyList<QuickChoice> _whiteMen = Array.Empty<QuickChoice>();
    public bool WhiteHasPlay => WhitePick != null;
    public string WhiteGo => WhitePick != null ? "Run it" : "Back to the game";
    /// <summary>Measured (runs 547 and 549): what a call is worth, on both cards.</summary>
    public const string PlayPays = "A Good call helps on that one trip. Over a whole game it hardly shows.";

    /// <summary>The timeout just taken, if it is one that stops the game for you. Only while the game is being watched: Play or Step.</summary>
    private bool StopsForBoard(int before)
    {
        var all = _live.Result.Timeouts;
        if (!(Running || _stepping) || all.Count <= before || all[^1] is not { } t || t.Home != UsHome || Watching) return false;
        return t.Reason == TimeoutReason.Coach || t.Reason is TimeoutReason.LastPlay or TimeoutReason.LatePlay && PauseAtBreaks && ControlsShown;
    }

    private void OpenWhiteboard()
    {
        _timer.Stop(); Running = false;
        CloseQuick(); BenchMan = null; Sheet = -1;
        InTimeout = true;
        var t = _live.Result.Timeouts[^1];
        WhiteTitle = $"Timeout, {Short(Us)}";
        WhiteLeft = t.Reason == TimeoutReason.Coach ? $"{t.LeftText} after this one" : $"Your assistant called it {t.Why}. {char.ToUpperInvariant(t.LeftText[0])}{t.LeftText[1..]}.";
        // A play already waiting goes on the board: what is picked there is what is called when the game goes on.
        WhitePick = _live.PlayPending(Us);
        _live.CancelPlay(Us);
        RaiseTimeoutProps(); RaiseWaiting();
        SyncRead();
        // The ten who come out of it, rested, on the court and in the assistant's line too.
        ReadEnergy();
        MatchFrame = StillFrame();
        foreach (var tag in new[] { nameof(OffenceTagHome), nameof(OffenceTagAway), nameof(OurTag), nameof(TheirTag) }) OnPropertyChanged(tag);
        ShowShotClock();
        FindTip();
        Refresh();
        OnPropertyChanged(nameof(CanSeeCourt));
        ShowWhiteboard();
    }

    /// <summary>The ten who come out of the timeout, where the last trip ended: a man just in stands in the place of one who went off (the trip
    /// itself has him walk on). Drawn from a private generator, like every trip.</summary>
    private ChoreoFrame StillFrame()
    {
        var start = _spots == null ? null : new Dictionary<Player, Spot>(_spots);
        if (start != null)
            foreach (var (five, team) in new[] { (_live.HomeOnCourt, HomeTeam), (_live.AwayOnCourt, AwayTeam) })
            {
                var gone = new Queue<Player>(start.Keys.Where(p => team.Roster.Contains(p) && !five.Contains(p)).OrderBy(p => p.Id).ToList());
                foreach (var p in five.Where(p => !start.ContainsKey(p)).ToList())
                    if (gone.TryDequeue(out var off)) { start[p] = start[off]; start.Remove(off); }
            }
        return PossessionChoreographer.Build(Input(Array.Empty<PlayEvent>(), _live.Clock, _live.Clock, _live.OpenBall == true) with { Start = start }).Sample(0);
    }

    /// <summary>Put the board up, with his pick still on it. Nothing is picked for him.</summary>
    private void ShowWhiteboard()
    {
        CloseQuick(); BenchMan = null; Sheet = -1; ShowBreak = false;
        if (!BuildWhiteboard()) { WhiteboardUp = false; Status = "Timeout. Press Play to go on."; return; }
        WhiteboardUp = true;
        Status = "Timeout. Pick a play, or go back without one.";
        RaiseWaiting();
    }

    /// <summary>The board's words and choices, for the five who come out of the timeout.</summary>
    private bool BuildWhiteboard()
    {
        if (Sides(playing: true) is not { } sides) return false;
        var (us, them) = sides;
        us = us with { Five = NextFive() };
        if (us.Five.Count != 5) return false;
        double read = _live.PlayRead(Us);
        var bench = new LiveAdvice.PlayBench(us, them, _live.Config, _live.Rules.OneAndOne);
        bool ours = _live.OpenBall == UsHome, three = ours && _live.OpenNeedsThree;
        bool Runs(CalledPlay p) => !three || p == CalledPlay.OffScreen;
        var men = PlayCalling.All.ToDictionary(p => p, p => us.Five.Select(m => (Man: m, G: bench.Gain(p, m, read))).OrderByDescending(x => x.G.Total).ThenBy(x => x.Man.Id).ToList());
        // His pick can't be run any more: said here, since the status line is under the board.
        string lost = "";
        if (WhitePick is { } was && (!us.Five.Contains(was.Man) || !Runs(was.Play)))
        {
            lost = us.Five.Contains(was.Man) ? $"{PlayName(was.Play)} is off: you need a three. " : $"{PlayName(was.Play)} is off: {Nm(was.Man)} isn't in the five. ";
            WhitePick = null;
        }
        var best = men.Where(x => Runs(x.Key)).OrderByDescending(x => x.Value[0].G.Total).ThenBy(x => x.Key).First();
        bool good = LiveAdvice.Tag(best.Value[0].G.Total) == AdviceTag.Good;

        var guards = GuardsOf(Them, them.Five, us.Five);   // H846 (run 552)
        string Why(Player man, LiveAdvice.PlayGain g) => PlayWhy(g, NamedGuard(man, g, guards), TheirScheme(them.Tactic.Scheme), read, Legs(us.Energy(man), _live.SubOutEnergy), zone: g.Guard == null);
        string Number(Player p) => Numbers.TryGetValue(p, out int n) ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        const string needs = "You need a three here, so this one isn't run.";
        WhiteTip = three ? $"You need a three, and only Off a screen looks for one. Best for {Nm(best.Value[0].Man)}."
            : good ? $"{PlayName(best.Key)} for {Nm(best.Value[0].Man)}." + (Explain ? $" {Why(best.Value[0].Man, best.Value[0].G)}" : "")
            : "No play is clearly better than what you run now. Going back without one is fine.";
        bool fouls = ours && _live.Period >= _live.Result.Periods && _live.Clock <= 120 && (UsHome ? _live.HomeScore - _live.AwayScore : _live.AwayScore - _live.HomeScore) > 0;
        WhiteNote = !Explain ? "" : (ours ? $"Your ball: a play is run as you come out{(fouls ? ", unless they foul to stop the clock" : "")}. " : "Their ball: a play is run on your next trip that isn't a fast break. ")
            + $"He gets the shot about {10 * PlayCalling.Carry(read, _live.Config):0} times in 10. {PlayPays}";

        QuickChoice Choice(Player man, string label, string note, LiveAdvice.PlayGain g, string what, bool on, bool can, Action pick)
        {
            var (tag, back) = can ? TagOf(g.Total) : ("Not now", TagOk);
            return new(label, note, tag, back, Explain ? what : "", !Explain ? "" : can ? Why(man, g) : needs, on, can, pick);
        }
        WhitePlays = PlayCalling.All.Select(p =>
        {
            bool on = WhitePick?.Play == p;
            var (man, g) = on ? men[p].First(x => x.Man == WhitePick!.Man) : men[p][0];
            return new BoardPlayRow(Choice(man, PlayName(p), on ? $"For {Nm(man)}" : $"Best for {Nm(man)}", g, WhatIt(p), on, Runs(p), () => PickPlay(new(p, men[p][0].Man))), p, Number(man));
        }).ToList();
        WhiteWho = WhitePick is { } pick ? $"{PlayName(pick.Play)}: who takes the shot?" : $"{lost}Pick a play to see who suits it.";
        WhiteMen = WhitePick is not { } now ? Array.Empty<QuickChoice>()
            : men[now.Play].Select(x => Choice(x.Man, Nm(x.Man), OnHim(x.Man, x.G, guards), x.G, "", x.Man == now.Man, true, () => PickPlay(now with { Man = x.Man }))).ToList();
        return true;
    }
    private void PickPlay(PlayRequest pick) { WhitePick = pick; BuildWhiteboard(); }

    /// <summary>Put the board away and see the court, still in the timeout: a sub, another plan. "Call a play" brings the board back, and
    /// what was picked on it stays picked.</summary>
    [RelayCommand]
    public void SeeCourt()
    {
        if (!CanSeeCourt) return;
        WhiteboardUp = false;
        Status = WhitePick is { } p ? $"Timeout. Press Play to run it: {PlayName(p.Play)} for {Nm(p.Man)}. Call a play brings the board back."
            : "Timeout. Make your changes, then press Play. Call a play brings the board back.";
        UpdateBenchRow();
    }

    /// <summary>Back to the game with the play on the board, or with none.</summary>
    [RelayCommand] public void WhiteboardGo() { if (InTimeout && !Running) PlayPause(); }
    [RelayCommand]
    public void WhiteboardNone()
    {
        if (!InTimeout || Running) return;
        WhitePick = null;
        PlayPause();
    }

    /// <summary>The game goes on (Play, Step, Sim to end or a button on the board): the play he picked is called, unless its man goes off now.</summary>
    /// <returns>What the status line says.</returns>
    private string LeaveTimeout()
    {
        if (!InTimeout) return "";
        string said = "";
        if (WhitePick is { } p)
            said = !NextFive().Contains(p.Man) ? $"No play: {Nm(p.Man)} has come off." : _live.RequestPlay(Us, p.Play, p.Man) ? $"{PlayChip}." : "";
        InTimeout = false; WhiteboardUp = false; WhitePick = null;
        RaiseTimeoutProps(); RaiseWaiting(); UpdateBenchRow();
        return said;
    }
}
