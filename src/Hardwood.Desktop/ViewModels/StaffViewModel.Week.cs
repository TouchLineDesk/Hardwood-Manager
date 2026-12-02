using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 287 (S2): one slot of the practice calendar: a session in its colour, or a game / travel / recovery drawn
/// over it from this week's schedule.</summary>
public sealed record WeekCell(int Slot, int Day, int Part, string Text, string Sub, IBrush Fill, bool IsSchedule, string Tip)
{
    /// <summary>A slot with a game, travel or recovery in it this week isn't painted (Paint checks it; the cell still shows its tip) (your session there shows in other weeks).</summary>
    public bool Paintable => !IsSchedule;
    public StaffViewModel? Owner { get; init; }
}

/// <summary>Run 287 (S2): a session on the palette; the picked one is what a click on the calendar puts in a slot.</summary>
public sealed partial class SessionChoice : ObservableObject
{
    public required PracticeSession Session { get; init; }
    public required string Name { get; init; }
    public required IBrush Fill { get; init; }
    public required string Tip { get; init; }
    [ObservableProperty] private bool _picked;
    public StaffViewModel? Owner { get; set; }
}

/// <summary>Run 287 (S2): a day's column header: the day, its date this week and its load.</summary>
public sealed record WeekDay(string Name, string Date, string Load, IBrush LoadBrush, string Tip);

public sealed partial class StaffViewModel
{
    public static readonly IBrush GameFill = new SolidColorBrush(Color.Parse("#B8862B"));
    public static readonly IBrush TravelFill = new SolidColorBrush(Color.Parse("#6B5B4A"));
    public static readonly IBrush RecoveryFill = new SolidColorBrush(Color.Parse(PracticeWeek.Of(PracticeSession.Recovery).Colour));
    private static readonly Dictionary<PracticeSession, IBrush> SessionFills =
        PracticeWeek.All.ToDictionary(i => i.Session, i => (IBrush)new SolidColorBrush(Color.Parse(i.Colour)));

    [ObservableProperty] private List<WeekCell> _weekCells = new();
    [ObservableProperty] private List<WeekDay> _weekDays = new();
    public List<SessionChoice> SessionChoices { get; } = PracticeWeek.All.Select(i => new SessionChoice
    {
        Session = i.Session, Name = i.Name, Fill = SessionFills[i.Session],
        Tip = $"{i.Name} ({i.Kind}): {i.Text} Load {i.Load:0.#}" + (i.Trains is { } g ? $"; works on {AreaName(g)}." : "."),
        Picked = i.Session == PracticeSession.Shooting,
    }).ToList();
    [ObservableProperty] private SessionChoice? _brush;
    /// <summary>Bug finder (run 287): a palette press must show something: the line names the picked session.</summary>
    public string BrushLine => Brush is { } b ? $"Picked: {b.Name} ({PracticeWeek.Of(b.Session).Kind.ToLowerInvariant()}, load {PracticeWeek.Of(b.Session).Load:0.#}). Click a slot to put it there." : "";
    partial void OnBrushChanged(SessionChoice? value) => OnPropertyChanged(nameof(BrushLine));
    [ObservableProperty] private string _weekSummary = "";
    [ObservableProperty] private string _weekTilt = "";
    [ObservableProperty] private bool _weekIsYours;

    public string WeekHelp => "Pick a session, then click a slot to put it there. Your week repeats every week; this week's games, "
        + "the travel day before a road game and the recovery morning after a game are drawn over it. The week's load is the "
        + "training intensity the game reads" + (StaffTrainsHere ? ", so it moves growth and injuries exactly as the slider does." : ": in this league it changes injuries, not growth.");

    /// <summary>Review (run 287): the focus table says "Balanced" for players your week tilts, so its help names the lean.</summary>
    private string WeekLeanNote => Session.HumanTeam.Training is { Week: not null } plan && PracticeWeek.Tilt(plan.Sessions()) is { } t
        ? $" Players on Balanced follow your week's lean: {AreaName(t)}." : "";

    private static string AreaName(AttrGroup g) => g switch
    {
        AttrGroup.Shooting => "shooting", AttrGroup.Playmaking => "ball-handling and passing", AttrGroup.Defense => "defence",
        AttrGroup.Mental => "reads and decisions", _ => "strength and conditioning",
    };

    [RelayCommand]
    private void PickSession(SessionChoice choice)
    {
        foreach (var c in SessionChoices) c.Picked = c == choice;
        Brush = choice;
    }

    [RelayCommand]
    private void Paint(WeekCell cell)
    {
        if (_loading || !Session.Employed || !TrainingManual || !cell.Paintable) return;
        var pick = Brush ?? SessionChoices.First(c => c.Picked);
        var plan = Session.HumanTeam.Training;
        if (plan.Sessions()[cell.Slot] == pick.Session) return;   // review: no change, so the ready week and its intensity stay
        plan.Set(cell.Slot, pick.Session);
        AfterWeekChanged();
    }

    /// <summary>Back to the ready week for the slider's intensity.</summary>
    [RelayCommand]
    private void ResetWeek()
    {
        if (_loading || !Session.Employed || !TrainingManual) return;
        Session.HumanTeam.Training.SetIntensity(Session.HumanTeam.Training.Intensity);
        AfterWeekChanged();
    }

    private void AfterWeekChanged()
    {
        var team = Session.HumanTeam;
        _loading = true;
        Intensity = team.Training.Intensity;   // the slider follows the week's load
        _loading = false;
        IntensityText = Describe(team.Training.Intensity);
        UpdateEffects();
        foreach (var r in Ours) r.Impact = ImpactOf(r.Staff);
        FillWeek();
        Session.SaveNow();
    }

    /// <summary>Builds the calendar for the week that holds today: your sessions, with the schedule drawn over them.</summary>
    internal void FillWeek()
    {
        Brush ??= SessionChoices.First(c => c.Picked);
        var s = Session; var plan = s.HumanTeam.Training;
        var week = plan.Sessions();
        var monday = s.Today.AddDays(-(((int)s.Today.DayOfWeek + 6) % 7));
        var games = s.Employed ? s.MyGames().Where(g => g.Date >= monday.AddDays(-1) && g.Date <= monday.AddDays(7)).ToList() : new();
        var cells = new List<WeekCell>();
        var days = new List<WeekDay>();
        for (int d = 0; d < PracticeWeek.Days; d++)
        {
            var date = monday.AddDays(d);
            var game = games.FirstOrDefault(g => g.Date == date);
            var after = games.FirstOrDefault(g => g.Date == date.AddDays(-1));
            var nextRoad = games.FirstOrDefault(g => g.Date == date.AddDays(1) && !g.Home && !g.Neutral);
            double load = 0;
            for (int part = 0; part < PracticeWeek.Parts; part++)
            {
                int slot = d * PracticeWeek.Parts + part;
                var info = PracticeWeek.Of(week[slot]);
                string when = $"{PracticeWeek.DayNames[d]} {PracticeWeek.PartNames[part].ToLowerInvariant()}";
                if (part == 2 && game != null)
                {
                    string where = game.Neutral ? "vs" : game.Home ? "vs" : "@";
                    cells.Add(new WeekCell(slot, d, part, $"{where} {game.Opponent.Abbreviation}", game.Played ? $"{game.Us}-{game.Them}" : "game", GameFill, true,
                        $"{when}: {(game.Home ? "home" : game.Neutral ? "neutral site" : "road")} game against {game.Opponent.FullName} ({game.Competition})."));
                    load += 3;
                }
                else if (part == 0 && after != null)
                    cells.Add(new WeekCell(slot, d, part, "Recovery", "after a game", RecoveryFill, true, $"{when}: recovery after last night's game (no load)."));
                else if (part == 2 && nextRoad != null)
                    cells.Add(new WeekCell(slot, d, part, "Travel", $"to {nextRoad.Opponent.Abbreviation}", TravelFill, true, $"{when}: travel to tomorrow's game at {nextRoad.Opponent.FullName}."));
                else
                {
                    cells.Add(new WeekCell(slot, d, part, info.Short, info.Kind, SessionFills[info.Session], false,
                        $"{when}: {info.Name}. {info.Text} Load {info.Load:0.#}. Click to put the picked session here."));
                    load += info.Load;
                }
            }
            var brush = load >= 6 ? StandingRow.RelegationBrush : load >= 4 ? StandingRow.PlayInBrush : StandingRow.PlayoffBrush;
            days.Add(new WeekDay(PracticeWeek.DayNames[d], date.ToString("MMM d"), $"load {load:0.#}", brush,
                $"{date:dddd, MMM d}: load {load:0.#} this week (a game counts 3). 6 or more is a heavy day."));
        }
        cells = cells.Select(c => c with { Owner = this }).ToList();
        foreach (var c in SessionChoices) c.Owner = this;
        WeekCells = cells.OrderBy(c => c.Part).ThenBy(c => c.Day).ToList(); WeekDays = days;   // row by row for the grid
        WeekIsYours = plan.Week != null;
        double total = PracticeWeek.Load(week);
        WeekSummary = $"Week load {total:0.#} of {PracticeWeek.FullLoad:0} → intensity {plan.Intensity} ({Describe(plan.Intensity).Split(':')[0].ToLowerInvariant()})"
            + (WeekIsYours ? " · your week" : " · the ready week for this intensity");
        var tilt = plan.Week != null ? PracticeWeek.Tilt(week) : null;
        WeekTilt = !StaffTrainsHere || s.InCollege
            ? (tilt is { } t0 ? $"Your week leans toward {AreaName(t0)}, but in this league what a player works on doesn't change his growth." : "")
            : tilt is { } t ? $"Your week leans toward {AreaName(t)}: players left on Balanced work on {AreaName(t)} this summer (a focus you set below still wins)."
            : "A balanced week: players left on Balanced spread their work (at least 40% of the load on one area tilts them).";
        OnPropertyChanged(nameof(WeekHelp)); OnPropertyChanged(nameof(FocusHelp));
    }
}
