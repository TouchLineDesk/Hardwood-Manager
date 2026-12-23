using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using static Hardwood.Core.Season.FreeAgencyTracker;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 519: one row of the free agency tracker (the top ten as the market opened, where each stands now).</summary>
public sealed record TrackerRow(FreeAgencyTracker.Row Row, bool Agreed)
{
    public string Rank => Row.Rank.ToString();
    public Player Player => Row.Player;
    public string Name => Row.Player.Name;
    public string CA => Row.Player.CurrentAbility.ToString();
    public string PA => Row.Player.PotentialAbility.ToString();
    public string Meta => $"{Row.Player.PrimaryPosition} · {Row.Age}";
    public string Line => Row.LeftYou && Row.Status == Status.Market ? "Your player last season" : Row.Line;
    public string Chip => Row.Chip;
    public IBrush ChipBg => Row.Status switch
    {
        Status.Market => Drawn.B("#2A3242"),
        Status.Signed => Drawn.B("#34D399"),
        Status.ReSigned => Drawn.B("#6EA8FF"),
        Status.Yours => Drawn.B("#F2B632"),
        _ => Drawn.B("#3A4152"),
    };
    public IBrush ChipFg => Row.Status is Status.Market or Status.Retired ? Drawn.B("#C8CDD6") : Drawn.B("#0D1220");
    /// <summary>Your signing (or the man who left you) is warm; the AGREED card's row is lit.</summary>
    public IBrush Bg => Agreed ? Drawn.B("#2A2A1C") : Row.Status == Status.Yours || Row.LeftYou ? Drawn.B("#221E15") : Drawn.B("#161D2C");
    public IBrush RankFg => Row.Status == Status.Market ? Drawn.B("#F2B632") : Drawn.B("#7D889C");
    public string Tip => (Row.LeftYou && Row.Status is not (Status.Market or Status.Yours) ? "He left you this summer. " : "") + Row.Status switch
    {
        Status.Market => $"{Name} is still a free agent{(Row.LastClub.Length > 0 ? $"; he left {Row.LastClub}" : "")}.",
        Status.Retired => $"{Name} retired this summer.",
        Status.ReSigned => $"{Name} went back to {Row.LastClub}{(Row.HasDeal ? $": {DealText(Row.Salary, Row.Years)}" : "")}.",
        Status.Yours when Row.LeftYou => $"{Name} re-signed with you{(Row.HasDeal ? $": {DealText(Row.Salary, Row.Years)}" : "")}.",
        Status.Yours => $"{Name} signed for you{(Row.HasDeal ? $": {DealText(Row.Salary, Row.Years)}" : "")}.",
        _ => $"{Name} signed with {Row.Club?.FullName}{(Row.HasDeal ? $": {DealText(Row.Salary, Row.Years)}" : "")}{(Row.LastClub.Length > 0 ? $" (from {Row.LastClub})" : "")}.",
    };
}

/// <summary>
/// Run 519 (broadcast package item 5, `danny-broadcast-graphics-dec22`; Danny's canvas board "Free agency tracker"): the summer
/// page's "Free agency tracker" tab, an HSN board over the page's full width: the top ten free agents as the market opened with
/// a status chip each, the headline deal as the AGREED card with the SIGNED stamp, signed-so-far progress and your wage room.
/// Everything is read from the career (<see cref="GameSession.FreeAgencyBoard"/>).
/// </summary>
public sealed partial class OffseasonViewModel
{
    /// <summary>The Free agency tracker tab's index in the summer's tabs.</summary>
    public const int TrackerTab = 6;
    public bool IsTracker => InOffseason && Tab == TrackerTab;
    private bool ShowTracker => _trackerBoard != null;
    private FreeAgencyTracker.Board? _trackerBoard;

    [ObservableProperty] private IReadOnlyList<TrackerRow> _trackerLeft = Array.Empty<TrackerRow>();
    [ObservableProperty] private IReadOnlyList<TrackerRow> _trackerRight = Array.Empty<TrackerRow>();
    [ObservableProperty] private string _trackerKicker = "";
    [ObservableProperty] private string _trackerRoom = "";
    [ObservableProperty] private string _trackerRoomLine = "";
    [ObservableProperty] private bool _hasTrackerRoom;
    [ObservableProperty] private string _trackerProgress = "";
    [ObservableProperty] private double _trackerFill;
    [ObservableProperty] private bool _hasAgreed;
    [ObservableProperty] private string _agreedKicker = "";
    [ObservableProperty] private string _agreedName = "";
    [ObservableProperty] private string _agreedLine = "";
    [ObservableProperty] private string _agreedClub = "";
    [ObservableProperty] private string _agreedStamp = "SIGNED";
    [ObservableProperty] private Team? _agreedCrest;
    [ObservableProperty] private IBrush _agreedFill = Drawn.B("#1A2030");
    [ObservableProperty] private string _agreedEmpty = "";
    /// <summary>Bumped when the board's data changes, so the view plays its snap-in.</summary>
    [ObservableProperty] private int _trackerStamp;
    /// <summary>Run 528: an entrance the viewer hasn't seen yet; the view plays it once the board is on screen.</summary>
    public bool TrackerEntranceDue { get; set; }
    private string _trackerShown = "";

    private void ReadTracker() => _trackerBoard = Session is { } s && s.Employed && !s.InCollege ? s.FreeAgencyBoard() : null;

    private void DrawTracker()
    {
        var b = _trackerBoard;
        if (b == null) { TrackerLeft = TrackerRight = Array.Empty<TrackerRow>(); HasAgreed = false; return; }
        var s = Session;
        var rows = b.Rows.Select(r => new TrackerRow(r, ReferenceEquals(r, b.Agreed))).ToList();
        TrackerLeft = rows.Take(5).ToList();
        TrackerRight = rows.Skip(5).ToList();
        string when = b.Closed ? "THE SUMMER'S CLOSE" : $"{s.Today.ToDateTime(TimeOnly.MinValue).ToString("MMMM d", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant()}";
        TrackerKicker = $"HSN · {b.Year} FREE AGENCY · {when}";
        TrackerRoomLine = s.FreeAgencyRoomLine();
        HasTrackerRoom = TrackerRoomLine.Length > 0;
        TrackerRoom = HasTrackerRoom ? Budgets.Money(Math.Max(0, s.MyWageRoom)) : "";
        int n = rows.Count;
        TrackerProgress = n == 0 ? "THE CLASS HAS LEFT THE GAME" : $"{b.Signed} OF {n} SIGNED · {b.OnMarket} ON THE MARKET";
        TrackerFill = n == 0 ? 0 : 100.0 * b.Signed / n;
        if (b.Agreed is { } a)
        {
            HasAgreed = true;
            AgreedKicker = CameBack(a) ? "AGREED · STAYS" : a.Status == FreeAgencyTracker.Status.Yours ? "AGREED · YOU" : "AGREED";
            AgreedName = a.Player.Name.ToUpperInvariant();
            AgreedClub = a.Club?.FullName.ToUpperInvariant() ?? "";
            AgreedLine = FreeAgencyTracker.AgreedLine(a);
            AgreedCrest = a.Club;
            AgreedFill = Color.TryParse(a.Club?.PrimaryColor, out var fill) ? new SolidColorBrush(fill) : Drawn.B("#1A2030");
            AgreedStamp = CameBack(a) ? "RE-SIGNED" : "SIGNED";
            AgreedEmpty = "";
        }
        else
        {
            HasAgreed = false; AgreedCrest = null; AgreedFill = Drawn.B("#1A2030");
            AgreedEmpty = "No deal yet for any of the ten: the first one to sign takes this card.";
        }
        string key = string.Join(",", b.Rows.Select(r => $"{r.Player.Id}:{r.Status}"));
        if (key != _trackerShown) { _trackerShown = key; TrackerEntranceDue = true; TrackerStamp++; }
    }
}
