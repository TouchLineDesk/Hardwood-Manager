using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// W1 (run 583, `claude/danny-watch-mode-dec29.md`): somebody else's game, to watch only. Neither side is yours: the home side stands
/// where the page keeps "us", the coach's controls are away, nothing is asked of the engine, and the words name both clubs.
/// </summary>
public sealed partial class LiveGameViewModel
{
    /// <summary>You only watch this one.</summary>
    public bool Watching { get; }
    public bool Coaching => !Watching;
    /// <summary>Your own live game of the same day, over but not yet written down (null: you had none, or it was simulated).</summary>
    private readonly GameSimulator.LiveGame? _own;
    private readonly CompetitionBrand? _ownBrand;

    public string YoursTab => Watching ? Us.Abbreviation : "Yours";
    public string YoursTip => Watching ? $"{Us.TheFullNameCap}: the five on the floor, how tired they are, and the bench (S)" : "Your five, how tired they are, and the bench (S)";
    public string TheirsTab_ => Watching ? Them.Abbreviation : "Theirs";
    public string TheirsTip => Watching ? $"{Them.TheFullNameCap}: the five on the floor" : "Their five on the floor";
    public int PanelColumns => Watching ? 4 : 3;
    public string BenchHead => Watching ? "BENCH" : "BENCH · SEND IN FOR THE MOST TIRED";
    public string TimeoutsTip => Watching ? $"Timeouts left: {Us.Abbreviation}, then {Them.Abbreviation}" : "Timeouts left: yours, then theirs";
    public string OurTagTip => Watching ? $"What {Us.Abbreviation} are running" : "What your side is running";
    public string TheirTagTip => Watching ? $"What {Them.Abbreviation} are running" : "What they are running";
    public string MomentumTip => Watching ? $"Each bar is a minute of play: up, {Us.Abbreviation} won it; down, {Them.Abbreviation} did" : "Each bar is a minute of play: up and green, you won it; down and red, they did";
    public string PanelTip => Watching ? "Open the panel: both fives, stats and plays" : "Open the panel: your players, matchups, theirs, tactics, stats and plays";
    public string BroadcastTip => Watching ? "Sit back and watch: only the court" : "Sit back and watch: only the court. Your assistant still makes the subs and calls timeouts";
    public string ControlsTip => Watching ? "Show the controls: box score, step and sound" : "Show the controls: timeout, subs, your plan, matchups, box score, step and sound";
    public string ContinueTip => Watching ? "Leave the game" : "Record the result and move on";

    /// <summary>The assistant's panel has no side to talk about: it says what is on.</summary>
    private (string Headline, string Title, IReadOnlyList<string> Why) WatchRead() =>
        (_live.Complete ? $"Final: {AwayName} {AwayScore}, {HomeName} {HomeScore}."
            : $"You're watching {AwayName} {(_live.Result.Neutral ? "v" : "at")} {HomeName}. Nothing here needs you.", "", Array.Empty<string>());

    /// <summary>The top bar's line: both clubs and the score, away first as the headline has them.</summary>
    private string WatchLine(string period) => $"{(_live.Complete ? "Final" : "Watching")}: {AwayName} {AwayScore}, {HomeName} {HomeScore}{(_live.Complete ? "" : $" · {period}")}";

    private bool _left;
    /// <summary>The game is played out and the day closed with it, once: at Continue, or when the career is left in the middle of it (else a
    /// save would keep half a day, without your own game).</summary>
    public void LeaveWatch()
    {
        if (!Watching || _left) return;
        _left = true;
        _timer.Stop();
        if (!_live.Complete) _live.Finish();
        ReleaseAudio();
        if (IsNationalGame) Session.EndSummerGame(); else Session.FinishLiveDay(_own, _played);
    }

    private void ContinueWatching()
    {
        var day = Session.Today;
        LeaveWatch();
        // Yours, if you had one that day: played on screen before this one, or simulated.
        var mine = IsNationalGame ? null : _own?.Result ?? (Session.Employed ? _played.FirstOrDefault(r => r.Home.Team == Session.HumanTeam || r.Away.Team == Session.HumanTeam)
            ?? Session.MyGames().LastOrDefault(g => g.Played && g.Date == day)?.Result : null);
        Shell.AfterWatch(_live.Result, mine, mine == null ? Brand : _ownBrand);
    }
}
