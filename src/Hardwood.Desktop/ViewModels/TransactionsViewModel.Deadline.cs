using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using static Hardwood.Core.Season.DeadlineDay;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 521: one row of the deadline board's deals-done rail.</summary>
public sealed record DeadlineRow(Deal Deal, bool OnCard, int? Me)
{
    public string Date => Deal.Record.Date.ToString("MMM d", CultureInfo.InvariantCulture).ToUpperInvariant();
    public string Name => Deal.Record.Player;
    public string Move => $"{Short(Deal.From, Deal.Record.From)} → {Short(Deal.To, Deal.Record.To)}";
    public string FeeText => Fee(Deal.Record.Fee);
    public string Tag => Deal.Bought(Me) ? "YOU BOUGHT" : Deal.Sold(Me) ? "YOU SOLD" : Deal.Here ? "YOUR LEAGUE" : "";
    public bool HasTag => Tag.Length > 0;
    public IBrush TagBg => Deal.Yours ? Drawn.B("#F2B632") : Drawn.B("#2A3242");
    public IBrush TagFg => Deal.Yours ? Drawn.B("#0D1220") : Drawn.B("#C8CDD6");
    public IBrush Bg => OnCard ? Drawn.B("#2A2A1C") : Deal.Yours ? Drawn.B("#221E15") : Drawn.B("#161D2C");
    public string Tip => $"{Deal.Record.Date.ToString("MMM d", CultureInfo.InvariantCulture)}: {Take(Deal)}";
}

/// <summary>
/// Run 521 (broadcast package item 5, `danny-broadcast-graphics-dec22`; Danny's canvas board "Trade deadline day"): the
/// Transactions page's "Deadline day" tab in season, an HSN board: the countdown to the January window's close, the newest deal as
/// the TRANSFER ALERT card with both sides and a one-line take, the deals-done rail and the window's progress. Everything is read
/// from the career's transfer log (<see cref="GameSession.DeadlineBoard"/>).
/// </summary>
public sealed partial class TransactionsViewModel
{
    public const int DeadlineTab = 4;
    /// <summary>How many deals the rail shows before "and N more".</summary>
    public const int RailRows = 8;
    public bool IsDeadline => Tab == DeadlineTab;
    private DeadlineDay.Board? _deadline;

    [ObservableProperty] private string _deadlineKicker = "";
    [ObservableProperty] private string _deadlineTitle = "";
    [ObservableProperty] private string _deadlineCountdown = "";
    [ObservableProperty] private string _deadlineShuts = "";
    [ObservableProperty] private IReadOnlyList<DeadlineRow> _deadlineRail = Array.Empty<DeadlineRow>();
    [ObservableProperty] private string _deadlineRailHead = "";
    [ObservableProperty] private string _deadlineMore = "";
    [ObservableProperty] private string _deadlineProgress = "";
    [ObservableProperty] private double _deadlineFill;
    [ObservableProperty] private bool _hasAlert;
    [ObservableProperty] private string _alertKicker = "";
    [ObservableProperty] private string _alertName = "";
    [ObservableProperty] private string _alertBuyer = "";
    [ObservableProperty] private string _alertSeller = "";
    [ObservableProperty] private string _alertMeta = "";
    [ObservableProperty] private string _alertFee = "";
    [ObservableProperty] private string _alertCa = "";
    [ObservableProperty] private string _alertPa = "";
    [ObservableProperty] private bool _hasAlertAbility;
    [ObservableProperty] private string _alertTake = "";
    [ObservableProperty] private Player? _alertPlayer;
    [ObservableProperty] private Team? _alertTo;
    [ObservableProperty] private Team? _alertFrom;
    [ObservableProperty] private IBrush _alertFill = Drawn.B("#1A2030");
    [ObservableProperty] private string _alertEmpty = "";
    /// <summary>Bumped when the board's deals change, so the view plays its snap-in.</summary>
    [ObservableProperty] private int _deadlineStamp;
    /// <summary>Run 528: an entrance the viewer hasn't seen yet; the view plays it once the board is on screen.</summary>
    public bool DeadlineEntranceDue { get; set; }
    private string? _deadlineShown;   // review: null until drawn, so a window with no deals yet plays its entrance too

    private void ReadDeadline()
    {
        _deadline = Session.DeadlineBoard();
        if (_deadline == null && Tab == DeadlineTab) Tab = FindTab;   // the board has gone (the summer): back to the first tab
    }

    private void DrawDeadline()
    {
        var b = _deadline;
        if (b == null) { DeadlineRail = Array.Empty<DeadlineRow>(); HasAlert = false; return; }
        var s = Session;
        int? me = s.HumanTeam.Id;
        string date = b.Date.ToString("MMMM d", CultureInfo.InvariantCulture).ToUpperInvariant();
        DeadlineKicker = $"HSN · {b.Year} JANUARY WINDOW · {date}";
        DeadlineTitle = b.IsDeadlineShow ? "DEADLINE DAY" : "TRANSFER DEADLINE";
        DeadlineCountdown = Countdown(b);
        DeadlineShuts = b.Stage switch
        {
            Stage.Before => "THE WINDOW OPENS JAN 1",
            Stage.Shut => "SHUT ON JAN 31",
            _ => "THE WINDOW SHUTS JAN 31",
        };
        DeadlineRail = b.Deals.Take(RailRows).Select(d => new DeadlineRow(d, ReferenceEquals(d, b.Alert), me)).ToList();
        DeadlineRailHead = b.Deals.Count == 0 ? "DEALS DONE" : $"DEALS DONE · {b.Deals.Count}";
        DeadlineMore = b.Deals.Count > RailRows ? $"and {b.Deals.Count - RailRows} more earlier in the window" : "";
        int day = b.Stage switch { Stage.Before => 0, Stage.Shut => 31, _ => b.Date.Day };
        DeadlineFill = 100.0 * day / 31;
        string deals = Drawn.Plural(b.Deals.Count, "DEAL").ToUpperInvariant();
        DeadlineProgress = b.Stage switch
        {
            Stage.Before => "THE JANUARY WINDOW HASN'T OPENED",
            Stage.Shut => $"WINDOW SHUT · {deals} · {b.DeadlineCount} ON DEADLINE DAY · {Budgets.Money(b.Fees)} IN FEES",
            Stage.Day => $"DAY 31 OF 31 · {deals}{(b.TodayCount > 0 ? $" · {b.TodayCount} TODAY" : "")} · {Budgets.Money(b.Fees)} IN FEES",
            _ => $"DAY {day} OF 31 · {deals} · {Budgets.Money(b.Fees)} IN FEES",
        };
        if (b.Alert is { } a)
        {
            var r = a.Record;
            HasAlert = true;
            string when = r.Date == b.Date ? "TODAY" : r.Date == Shuts(b.Year) ? "DEADLINE DAY" : r.Date.ToString("MMM d", CultureInfo.InvariantCulture).ToUpperInvariant();
            AlertKicker = (a.Bought(me) ? "TRANSFER ALERT · YOU BUY" : a.Sold(me) ? "TRANSFER ALERT · YOU SELL" : "TRANSFER ALERT") + $" · {when}";
            AlertName = r.Player.ToUpperInvariant();
            AlertBuyer = Short(a.To, r.To).ToUpperInvariant();   // review: the club, then "GETS"
            AlertSeller = Short(a.From, r.From).ToUpperInvariant();
            AlertPlayer = a.Player;
            AlertMeta = a.Player is { } p ? $"{p.PrimaryPosition} · {p.Age(b.Date)}" : "";
            AlertCa = a.Player?.CurrentAbility.ToString() ?? ""; AlertPa = a.Player?.PotentialAbility.ToString() ?? "";
            HasAlertAbility = a.Player != null;
            AlertFee = r.Fee > 0 ? Budgets.Money(r.Fee) : "NO FEE";
            AlertTake = Take(a);
            AlertTo = a.To; AlertFrom = a.From;
            AlertFill = Color.TryParse(a.To?.PrimaryColor, out var fill) ? new SolidColorBrush(fill) : Drawn.B("#1A2030");
            AlertEmpty = "";
        }
        else
        {
            HasAlert = false; AlertTo = AlertFrom = null; AlertPlayer = null; AlertFill = Drawn.B("#1A2030");
            AlertEmpty = b.Stage == Stage.Before ? "The January window opens on Jan 1. The first deal of the window takes this card."
                : "No deals yet this window: the first one takes this card.";
        }
        string key = string.Join(",", b.Deals.Select(d => $"{d.Record.PlayerId}:{d.Record.Date.DayNumber}"));
        if (key != _deadlineShown) { _deadlineShown = key; DeadlineEntranceDue = true; DeadlineStamp++; }
    }
}
