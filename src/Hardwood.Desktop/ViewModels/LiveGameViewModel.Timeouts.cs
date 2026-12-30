using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// Timeouts (#1064, run 168): the coach's button, the timeouts left on the score bug, and the commentary line when either
/// bench calls one. The engine calls the usual ones for both benches (to stop a run, draw up a late play or rest a tired
/// five); the button calls one of yours at the next dead ball.
/// </summary>
public sealed partial class LiveGameViewModel
{
    private bool UsHome => _live.Result.Home.Team == Us;
    private int OurTimeouts => _live.TimeoutsLeft(UsHome);

    /// <summary>The button's words: "Timeout · 3 left", "Timeout at the next dead ball", "No timeouts left".</summary>
    public string TimeoutButtonText => _live.TimeoutPending(Us) ? "Timeout at the next dead ball"
        : InTimeout ? $"In your timeout · {OurTimeouts} left"   // H848 (run 552)
        : OurTimeouts == 0 ? "No timeouts left" : $"Call timeout · {OurTimeouts} left";
    public bool CanCallTimeout => !Watching && !Complete && !InTimeout && OurTimeouts > 0 && !_live.TimeoutPending(Us);
    public string TimeoutTip => "Stop the game at the next dead ball: your five get a rest, and you pick the next play on a whiteboard. " +
        "Your assistant also calls them for you to stop a run, draw up a late play or rest a tired five.";

    [RelayCommand]
    private void CallTimeout()
    {
        if (LastTrip()) return;   // run 543
        if (!CanCallTimeout || !_live.RequestTimeout(Us)) return;
        Status = "Timeout called: it comes at the next dead ball.";
        RaiseTimeoutProps(); RaiseWaiting(); UpdateBenchRow();
    }

    private void RaiseTimeoutProps()
    {
        OnPropertyChanged(nameof(TimeoutButtonText)); OnPropertyChanged(nameof(CanCallTimeout));
        OnPropertyChanged(nameof(TimeoutsLine)); OnPropertyChanged(nameof(TimeoutsText)); OnPropertyChanged(nameof(TimeoutPips));
    }

    /// <summary>The commentary for timeouts the engine took in the step just played ("TIMEOUT, DUKE: to stop a 9-0 run · 3 left").</summary>
    private List<string> TimeoutNotes(int before)
    {
        var notes = new List<string>();
        var all = _live.Result.Timeouts;
        for (int i = before; i < all.Count; i++)
        {
            var t = all[i];
            var line = TimeoutLine(Short(t.Home ? HomeTeam : AwayTeam), t);
            notes.Add(line);   // the log already has the engine's own line, stamped with the right clock (review, run 168)
        }
        if (notes.Count > 0) RaiseTimeoutProps();
        return notes;
    }

    /// <summary>K38 (run 208): the college media timeouts the engine took in the step just played ("MEDIA TIMEOUT · under 12:00").</summary>
    private List<string> MediaNotes(int before)
    {
        var all = _live.Result.MediaTimeouts;
        var notes = new List<string>();
        for (int i = before; i < all.Count; i++) notes.Add(MediaLine(all[i]));
        return notes;
    }

    public static string MediaLine(MediaTimeoutCall m) => $"MEDIA TIMEOUT · under {m.Mark / 60}:00";

    public static string TimeoutLine(string team, TimeoutCall t) => $"Timeout, {team}: {t.Why} · {t.LeftText}";
}
