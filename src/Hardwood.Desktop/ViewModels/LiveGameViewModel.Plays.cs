using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// Run 547 (Danny's `danny-match-screen-dec24`, slice 4, under `danny-match-clarity-dec24`): call a play. Which play, then who it is
/// for, from the bar under the court; it is run on your next half-court trip, and the court shows it. The tags and the reasons come
/// from <see cref="LiveAdvice.Play"/>, on the numbers the engine plays the trip with.
/// </summary>
public sealed partial class LiveGameViewModel
{
    /// <summary>The play picked in the first step, waiting for the man.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanQuickBack))] private CalledPlay? _quickPlay;

    public bool PlayWaiting => !Complete && _live.PlayPending(Us) != null;
    public bool PlayIdle => !PlayWaiting;
    /// <summary>"Ball screen for Booker on your next trip".</summary>
    public string PlayChip => _live.PlayPending(Us) is { } p ? $"{PlayName(p.Play)} for {Nm(p.Man)} on your next trip" : "";

    /// <summary>The called play the trip on screen runs, or null; and what the called plays have brought so far.</summary>
    private CalledPlayResult? _ranPlay;
    private int _playTrips, _playPoints;

    public static string PlayName(CalledPlay p) => p switch
    {
        CalledPlay.BallScreen => "Ball screen", CalledPlay.PostUp => "Post up", CalledPlay.OffScreen => "Off a screen", _ => "One on one",
    };
    internal static string WhatIt(CalledPlay p) => p switch
    {
        CalledPlay.BallScreen => "A teammate blocks his defender. He drives or shoots off it.",
        CalledPlay.PostUp => "He gets the ball near the basket, his back to his man.",
        CalledPlay.OffScreen => "He runs free off a teammate's block and shoots. Mostly threes.",
        _ => "The others clear out and he takes his man on.",
    };

    private void PlayChoices(List<QuickChoice> rows, FloorSide us, FloorSide them)
    {
        double read = _live.PlayRead(Us);
        var bench = new LiveAdvice.PlayBench(us, them, _live.Config, _live.Rules.OneAndOne);
        LiveAdvice.PlayGain Gain(CalledPlay p, Player m) => bench.Gain(p, m, read);
        var guards = GuardsOf(Them, them.Five, us.Five);
        string Why(Player man, LiveAdvice.PlayGain g) => PlayWhy(g, NamedGuard(man, g, guards), TheirScheme(them.Tactic.Scheme), read, Legs(us.Energy(man), _live.SubOutEnergy), zone: g.Guard == null);
        if (Explain)
            QuickNote = read >= 0.5 ? "They remember your last calls, so another one so soon is worth less. Let a few trips go by."
                : $"It is run on your next trip that isn't a fast break. He gets the shot about {10 * PlayCalling.Carry(read, _live.Config):0} times in 10, and they give him extra attention. {PlayPays}";
        // On what the picture shows: a late trip that needs a three runs only the play for one.
        int behind = UsHome ? BarAwayScore - BarHomeScore : BarHomeScore - BarAwayScore;
        if (_scriptPeriod >= _live.Result.Periods && behind is >= 3 and <= 10 && MatchFrame is { Clock: <= 60 })
            QuickNote = "Late and behind: on a trip where you need a three, only Off a screen is run.";
        if (QuickPlay is not { } play)
        {
            QuickTitle = "Which play?";
            foreach (var p in PlayCalling.All)
            {
                var (man, g) = us.Five.Select(m => (m, Gain(p, m))).OrderByDescending(x => x.Item2.Total).ThenBy(x => x.m.Id).First();
                var (tag, back) = TagOf(g.Total);
                rows.Add(new(PlayName(p), $"Best for {Nm(man)}", tag, back, WhatIt(p), Why(man, g), false, true, () => { QuickPlay = p; QuickRows.Clear(); BuildQuick(); }));
            }
            return;
        }
        QuickTitle = $"{PlayName(play)}: who is it for?";
        foreach (var (man, g) in us.Five.Select(m => (m, Gain(play, m))).OrderByDescending(x => x.Item2.Total).ThenBy(x => x.m.Id))
        {
            var (tag, back) = TagOf(g.Total);
            bool on = _live.PlayPending(Us) is { } now && now.Play == play && now.Man == man;
            rows.Add(new(Nm(man), OnHim(man, g, guards), on ? "Called" : tag, on ? TagNow : back, "", Why(man, g), on, true, () => CallFor(play, man)));
        }
    }

    /// <summary>H846 (run 552): "PF · Mason guards him": his man on the Matchups tab and on the court. The likeliest defender of a shot, worked
    /// out man by man, named one defender for two or three of your five.</summary>
    private string OnHim(Player man, LiveAdvice.PlayGain g, IReadOnlyDictionary<Player, Player> guards) =>
        g.Guard == null ? $"{man.PrimaryPosition} · against their zone" : guards.TryGetValue(man, out var d) ? $"{man.PrimaryPosition} · {Nm(d)} guards him" : $"{man.PrimaryPosition}";
    /// <summary>The defender a reason may name: only when the man on him is also the one the rating weighs most; else the reason names nobody.</summary>
    private string? NamedGuard(Player man, LiveAdvice.PlayGain g, IReadOnlyDictionary<Player, Player> guards) =>
        g.Guard is { } d && guards.TryGetValue(man, out var on) && on == d ? Nm(d) : null;

    /// <summary>How tired a man is, in the live page's own three steps.</summary>
    public enum LegState { Fresh, Tiring, Tired }

    /// <summary>H860 (run 556): one rule for the Sub card's tag and a play's reason ("Fresh" on one card and "he is tired" on the next were the
    /// same man at 91%).</summary>
    public static LegState Legs(double energy, double subOut) =>
        energy < subOut ? LegState.Tired : energy < Controls.MatchCourt.TiredBelow ? LegState.Tiring : LegState.Fresh;
    /// <summary>What his energy costs a play, said no harder than the Sub card says it.</summary>
    private static string LegsWords(LegState s) => s switch { LegState.Tired => "he is tired", LegState.Tiring => "he is tiring", _ => "he isn't at full energy" };

    /// <summary>Why a play is worth it, or not: the parts of the number behind its tag, the biggest first.</summary>
    /// <param name="legs">His energy as the Sub card tags it (<see cref="Legs"/>).</param>
    /// <param name="guard">The man likeliest to be on him, or null in a zone (<paramref name="zone"/>) or when it isn't one man.</param>
    public static string PlayWhy(LiveAdvice.PlayGain g, string? guard, string theirs, double read, LegState legs, int most = 2, bool zone = false)
    {
        // H846 (run 552): against man defence the likeliest men on his shots needn't be the one the board names as his.
        string Name(string named, string inZone, string nobody) => guard != null ? $"{guard} {named}" : zone ? inZone : nobody;
        var parts = new (double By, string Better, string Worse)[]
        {
            (g.Shots, "his shot from it beats your usual one", "your usual shot is better"),
            (g.Matchup, Name("struggles to stop him", "they are weak where he is", "they struggle to stop him"), Name("is tough on him", "they are strong where he is", "they defend him well")),
            (g.Skill, "he is good at it", "it isn't his game"),
            (g.Against, $"it works better against {theirs}", $"it works worse against {theirs}"),
            (g.Finds, "he finds the open man if they take it away", ""),   // D99 (run 563)
            (g.Legs, "", LegsWords(legs)),
            (g.Seen, "", read >= 0.5 ? "they remember your last calls" : "they will load up on him"),
        }.OrderByDescending(x => Math.Abs(x.By)).ToList();
        // That they load up on the man you call for, or remember your calls, is true of every play, and the card's note says it: said here
        // only when it is what makes a Poor one Poor.
        bool decides = LiveAdvice.Tag(g.Total) == AdviceTag.Poor && LiveAdvice.Tag(g.Total - g.Seen) != AdviceTag.Poor;
        if (!decides)
            parts.RemoveAll(x => x.By == g.Seen);
        double lead = parts.Where(x => x.By * g.Total > 0).Select(x => Math.Abs(x.By)).DefaultIfEmpty(0).Max();
        bool Says(double by) => Math.Abs(by) >= Worth || LiveAdvice.Tag(g.Total) != AdviceTag.Ok && by * g.Total > 0 && Math.Abs(by) >= lead;
        return Because(g.Total, parts.Where(x => x.By > 0 && x.Better.Length > 0 && Says(x.By)).Take(most).Select(x => x.Better), (decides ? parts.Where(x => x.By < 0 && x.By != g.Seen && Says(x.By)).Take(most - 1).Concat(parts.Where(x => x.By == g.Seen)) : parts.Where(x => x.By < 0 && Says(x.By)).Take(most)).Select(x => x.Worse), "little between it and what you run");
    }

    private void CallFor(CalledPlay play, Player man)
    {
        if (LastTrip()) return;
        Status = _live.RequestPlay(Us, play, man) ? $"{PlayChip}." : "No play: the game is over.";
        RaiseWaiting(); CloseQuick(); UpdateBenchRow();
    }

    [RelayCommand]
    public void CancelPlay()
    {
        if (!PlayWaiting) return;
        _live.CancelPlay(Us);
        Status = "Play called off.";
        RaiseWaiting(); BuildQuick(); UpdateBenchRow();
    }

    /// <summary>The engine has played a trip: was the called play run on it, is it still waiting, or has its man gone off?</summary>
    private void PlayRan(PlayRequest? asked, int before)
    {
        var all = _live.Result.CalledPlays;
        _ranPlay = all.Count > before ? all[^1] : null;
        if (_ranPlay is { } now) Status = $"{PlayName(now.Play)} for {Nm(now.Man)}: now.";   // H840 (run 549)
        if (asked != null && _ranPlay == null && _live.PlayPending(Us) == null)
            Status = _live.PlayLost(Us) == PlayLoss.NeedThree ? "No play: you need a three. Off a screen is the one for that." : $"No play: {Nm(asked.Man)} has come off.";
    }

    /// <summary>The trip has played out on screen: count it, and say how the play went.</summary>
    private void PlayDone()
    {
        if (_ranPlay is not { } r) return;
        _ranPlay = null;
        _playTrips++; _playPoints += r.Points;
        Status = $"{PlayName(r.Play)} for {Nm(r.Man)}: " + (r.Points > 0 ? GameCalls.Pts(r.Points) : r.GotIt ? "he got the shot, no points" : r.Shot ? "he was covered" : "no shot") + ".";
        ShowSince();
    }
    private SinceRow? PlaysSoFar => _playTrips == 0 ? null : new("Your called plays", $"{GameCalls.Pts(_playPoints)} in {(_playTrips == 1 ? "1 trip" : $"{_playTrips} trips")}");
}
