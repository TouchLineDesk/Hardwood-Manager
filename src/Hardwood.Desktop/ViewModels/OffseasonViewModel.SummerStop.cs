using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

using static Hardwood.Desktop.ViewModels.TalkViewModel;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One open deal on the summer stop (H323, run 341).</summary>
public sealed class SummerStopRow
{
    public required Player Player { get; init; }
    public Team? Team { get; init; }
    public string Name => Player.Name;
    /// <summary>"SF · 30 · ability 151 · asks $41.2M × 4".</summary>
    public string Line { get; init; } = "";
    public bool Starter { get; init; }
    public bool CanReSign { get; init; }
    public string ReSignTip { get; init; } = "";
}

/// <summary>
/// H323 (run 341, Danny's approved mock-up https://claude.ai/artifact/XzNiFy37AuaCfJ8FixBLjp, "Before free agency"): Continue
/// stops here while any deal is undecided. Each row is Re-sign at ask / Negotiate / Let go, the tiles update as you decide,
/// and the way on stays locked until every deal is decided.
/// </summary>
public sealed partial class OffseasonViewModel
{
    private static readonly IBrush StopGood = new SolidColorBrush(Color.Parse("#7FDCA0"));
    private static readonly IBrush StopWarn = new SolidColorBrush(Color.Parse("#F0C56A"));
    private static readonly IBrush StopBad = new SolidColorBrush(Color.Parse("#F3A0A0"));

    [ObservableProperty] private bool _showSummerStop;
    public ObservableCollection<SummerStopRow> StopRows { get; } = new();
    [ObservableProperty] private string _stopTitle = "BEFORE FREE AGENCY";
    [ObservableProperty] private string _stopHeadline = "";
    [ObservableProperty] private string _stopLine = "";
    [ObservableProperty] private string _stopRoomText = "";
    [ObservableProperty] private IBrush _stopRoomBrush = StopGood;
    [ObservableProperty] private string _stopRosterText = "";
    [ObservableProperty] private IBrush _stopRosterBrush = StopGood;
    [ObservableProperty] private string _stopStartersText = "0";
    [ObservableProperty] private IBrush _stopStartersBrush = StopGood;
    [ObservableProperty] private string _stopFooter = "";
    [ObservableProperty] private string _stopLeaveText = "Continue";
    [ObservableProperty] private bool _canLeaveStop;
    /// <summary>The starters among the open deals when the stop opened (marks and the "Starters leaving" tile are read
    /// against them, so letting one go doesn't promote a bench player to "starter" mid-list; review, PR #417).</summary>
    private readonly HashSet<int> _stopStarters = new();
    [ObservableProperty] private string _stopLeaveTip = "";
    private int _stopSeason = -1;
    private OffseasonPhase? _stopPhase;

    /// <summary>Open the stop (the shell's Continue does, when <see cref="GameSession.SummerStopDue"/>).</summary>
    public void OpenSummerStop()
    {
        var s = Session;
        if (_stopSeason != s.League.Season || _stopPhase != s.Offseason?.Phase)
        {
            _stopStarters.Clear();
            foreach (var p in s.SummerStopOpen.Where(s.IsMyStarter)) _stopStarters.Add(p.Id);
        }
        _stopSeason = s.League.Season;
        _stopPhase = s.Offseason?.Phase;
        BuildSummerStop();
        ShowSummerStop = true;
        Status = StopHeadline;   // the press says why it stopped (the bug finder's "Continue does nothing" check reads it)
    }

    /// <summary>Rebuild the rows and tiles from the session (after each decision).</summary>
    private void BuildSummerStop()
    {
        var s = Session;
        StopRows.Clear();
        if (!s.Employed || s.InCollege || s.Phase != SessionPhase.Offseason) { ShowSummerStop = false; return; }
        var team = s.HumanTeam;
        var open = s.SummerStopOpen;
        foreach (var p in open)
        {
            var d = s.PeekDemand(p);
            var blocked = s.ReSignAtAskBlocked(p);
            StopRows.Add(new SummerStopRow
            {
                Player = p, Team = team, Starter = _stopStarters.Contains(p.Id),
                Line = $"{PosText.Of(p)} · {p.Age(s.Today)} · ability {p.CurrentAbility} · asks {M(d.Wage)} × {d.Years}",
                CanReSign = blocked == null,
                ReSignTip = blocked ?? $"Sign him on his ask: {M(d.Wage)} a year for {d.Years} year{(d.Years == 1 ? "" : "s")}",
            });
        }
        int starters = StopRows.Count(r => r.Starter);
        StopTitle = s.InNabl ? "BEFORE FREE AGENCY" : "BEFORE THE SUMMER ENDS";
        StopHeadline = open.Count == 0 ? "All decided"
            : $"{open.Count} deal{(open.Count == 1 ? "" : "s")} still open" + (starters > 0 ? $", {(starters == 1 ? "1 starter" : $"{starters} starters")} among them" : "");
        StopLine = "Decide each one. Anyone you don't re-sign " + (s.InNabl ? "becomes a free agent." : "leaves when the summer ends.");
        long room = s.MyWageRoom;
        StopRoomText = room >= 0 ? M(room) : $"{M(-room)} over";
        StopRoomBrush = room >= 0 ? StopGood : StopWarn;
        int under = team.Roster.Count(p => !open.Contains(p));
        StopRosterText = $"{under} / {s.MyRosterMax}";
        StopRosterBrush = under >= s.MyRosterMin ? StopGood : StopWarn;
        int leaving = _stopStarters.Count(id => !team.Roster.Any(p => p.Id == id));   // let go here or from Contracts up
        StopStartersText = leaving.ToString();
        StopStartersBrush = leaving > 0 ? StopBad : StopGood;
        CanLeaveStop = open.Count == 0;
        StopFooter = open.Count > 0 ? "Decide every open deal to continue."
            : under < s.MyRosterMin ? $"You'll need {s.MyRosterMin - under} more in free agency." : "Ready.";
        StopLeaveText = Shell.ContinueText;
        StopLeaveTip = open.Count > 0 ? "Locked until every open deal is decided" : "Every deal is decided: the summer moves on";
    }

    [RelayCommand]
    private void StopReSign(SummerStopRow row)
    {
        var reply = Session.ReSignAtAsk(row.Player);
        AfterStopDecision(reply.Text);
    }

    [RelayCommand]
    private void StopLetGo(SummerStopRow row)
    {
        Session.ReleaseExpiring(row.Player);
        AfterStopDecision($"{row.Player.Name} leaves.");
    }

    /// <summary>Negotiate: back to Contracts up with his talks open.</summary>
    [RelayCommand]
    private void StopNegotiate(SummerStopRow row)
    {
        ShowSummerStop = false;
        Tab = ContractsTab;
        if (Expiring.FirstOrDefault(x => x.Player == row.Player) is { } er) PickExpiring(er);
        Status = $"Talking to {row.Player.Name}. Continue brings the list back while deals are open.";
    }

    [RelayCommand]
    private void CloseSummerStop() => ShowSummerStop = false;

    /// <summary>"Continue to …": every deal is decided, so the summer moves on.</summary>
    [RelayCommand]
    private void LeaveSummerStop()
    {
        if (Session.SummerStopDue) { BuildSummerStop(); return; }
        ShowSummerStop = false;
        Shell.ContinueCommand.Execute(null);
    }

    /// <summary>The stop belongs to one step of one summer: it closes once the summer has moved on.</summary>
    private void CloseStopIfMovedOn()
    {
        if (ShowSummerStop && (Session.Phase != SessionPhase.Offseason || Session.Offseason?.Phase != _stopPhase)) ShowSummerStop = false;
    }

    private void AfterStopDecision(string text)
    {
        Refresh();
        Shell.RefreshHeader();   // H654 (run B4): the last man let go can leave the roster short, and the button says so
        BuildSummerStop();
        Status = text;
    }
}
