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

/// <summary>Run 287 (S2): a day's column header: the day, its date this week and its load. Run 288 (S3): the day's intensity
/// bar (<paramref name="Bar"/> 0–1 of a heavy day's 9) and a short reason under it (<paramref name="Why"/>).</summary>
public sealed record WeekDay(string Name, string Date, string Load, IBrush LoadBrush, string Tip, double Bar = 0, string Why = "")
{
    /// <summary>The bar's width in the 700-px grid (a column is about 88 px).</summary>
    public double BarWidth => Math.Round(Math.Clamp(Bar, 0, 1) * 76, 1);
}

/// <summary>Run 288 (S3): one line of the picked session's card (what it trains, its load, growth, injury risk, happiness).
/// Run 313 (Danny's `danny-staff-keep-going-dec3`): the card shows <paramref name="Short"/> (a number or a word); the full
/// sentence (<paramref name="Text"/>) is its tooltip.</summary>
public sealed record CardLine(string Label, string Text, string Short = "")
{
    public string Shown => Short.Length > 0 ? Short : Text;
}

/// <summary>Run 313: a pill on the Calendar's strip (load, intensity, whose week, happiness, lean); its sentence is the tooltip.</summary>
public sealed record WeekPill(string Text, IBrush Brush, string Tip, string Name = "");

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
    /// <summary>Bug finder (run 287): a palette press must show something: the line names the picked session.
    /// Run 313: a short line; "click a slot" is its tooltip and the Calendar's "?".</summary>
    public string BrushLine => Brush is { } b ? $"Picked: {b.Name} · {PracticeWeek.Of(b.Session).Kind.ToLowerInvariant()} · load {PracticeWeek.Of(b.Session).Load:0.#} › click a slot" : "";
    partial void OnBrushChanged(SessionChoice? value) { OnPropertyChanged(nameof(BrushLine)); FillCard(); }

    // --- Run 288 (S3): the session card, FM21's session impacts in basketball words. Every number is read from the formulas
    // the game plays with (StaffEffects.IntensityQuality / IntensityRisk, PracticeWeek's hard-day rule).
    [ObservableProperty] private string _cardTitle = "";
    [ObservableProperty] private string _cardKind = "";
    [ObservableProperty] private IBrush _cardFill = Brushes.Transparent;
    [ObservableProperty] private List<CardLine> _cardLines = new();
    /// <summary>The week's intensity bar: its load against the full 40 (0–1), and the happiness line under it.</summary>
    [ObservableProperty] private double _weekBar;
    [ObservableProperty] private string _weekMorale = "";
    public IBrush WeekBarFill => new SolidColorBrush(Accent);
    public bool HasCard => CardLines.Count > 0;
    partial void OnCardLinesChanged(List<CardLine> value) => OnPropertyChanged(nameof(HasCard));
    public double WeekBarWidth => Math.Round(Math.Clamp(WeekBar, 0, 1) * 260, 1);
    partial void OnWeekBarChanged(double value) => OnPropertyChanged(nameof(WeekBarWidth));

    internal void FillCard()
    {
        if (Brush is not { } b) { CardLines = new(); return; }
        var info = PracticeWeek.Of(b.Session);
        var team = Session.HumanTeam;
        int now = team.Training.Intensity;
        int with = Math.Min(100, now + (int)Math.Round(info.Load / PracticeWeek.FullLoad * 100));
        CardTitle = info.Name; CardKind = info.Kind; CardFill = b.Fill;
        var lines = new List<CardLine>
        {
            new("Works on", info.Session switch
            {
                PracticeSession.Off => "Nothing: rest.",
                PracticeSession.Recovery => "Nothing: treatment and the pool.",
                PracticeSession.Scrimmage => "Everything at game speed (no one area, so it never tilts the week).",
                _ => info.Trains is { } g ? char.ToUpperInvariant(AreaName(g)[0]) + AreaName(g)[1..] + "." : "—",
            } + (info.Trains != null && (!StaffTrainsHere || Session.InCollege) ? " (In this league what a player works on doesn't steer his growth.)" : ""),
            // Run 313: the card's words are short; the sentence above is the tooltip.
            info.Session switch
            {
                PracticeSession.Off => "Rest",
                PracticeSession.Recovery => "Recovery",
                PracticeSession.Scrimmage => "Everything",
                _ => info.Trains is { } g2 ? ShortArea(g2) : "—",
            } + (info.Trains != null && (!StaffTrainsHere || Session.InCollege) ? " · no growth effect" : "")),
            new("Load", info.Load <= 0 ? "None. It adds nothing to the week's intensity."
                : $"{info.Load:0.#} of the week's {PracticeWeek.FullLoad:0}: put in place of a rest slot it adds about {info.Load / PracticeWeek.FullLoad * 100:0} to the intensity (in place of another session, the difference in load).",
                info.Load <= 0 ? "None" : $"{info.Load:0.#} / {PracticeWeek.FullLoad:0} · +{info.Load / PracticeWeek.FullLoad * 100:0} intensity"),
        };
        if (info.Load > 0 && with == now)
        {
            // Run 288: at the top of the scale another session adds nothing the game reads (the intensity caps at 100).
            lines.Add(new("Growth", StaffTrainsHere ? "No more: your week is already at intensity 100, the most the game reads." : "None here: this league grows players at its standard.",
                StaffTrainsHere ? "Maxed (intensity 100)" : "League standard"));
            lines.Add(new("Injury risk", "No more: your week is already at intensity 100, so the risk is already at its highest.", "Maxed (intensity 100)"));
        }
        else if (info.Load > 0)
        {
            // Review (run 288): growth reads training quality clamped to 1–20, so the card shows what survives the clamp.
            double q = StaffEffects.TrainingQuality(team), gain = Math.Min(20, q + StaffEffects.IntensityQuality(with) - StaffEffects.IntensityQuality(now)) - Math.Min(20, q);
            if (StaffTrainsHere && gain <= 0.005)
                lines.Add(new("Growth", $"No more: your training quality ({q:0.0}) is already at 20, the most the game reads.", "Maxed (quality 20)"));
            else if (StaffTrainsHere)
                lines.Add(new("Growth", $"+{gain:0.00} training quality in place of a rest slot (your training quality is {q:0.0} now).", $"+{gain:0.00} quality"));
            else
                lines.Add(new("Growth", "None here: this league grows players at its standard.", "League standard"));
            double risk = StaffEffects.IntensityRisk(with) / StaffEffects.IntensityRisk(now) - 1;
            lines.Add(new("Injury risk", $"+{risk * 100:0.0}% on your injury risk in place of a rest slot (intensity {now} → {with}); your strength coach sets the base.",
                $"+{risk * 100:0.0}%"));
        }
        else lines.Add(new("Injury risk", "None: no load.", "None"));
        lines.Add(new("Happiness", info.Load >= PracticeWeek.LoadedSession
            ? $"A loaded session: three in one day make a hard day, {PracticeWeek.HardDayCost:0.#} off each player's morale target (a week you set)."
            : info.Load <= 0 ? $"A whole day with no load wins back {PracticeWeek.DayOffBack:0} of what hard days cost."
            : "Light: it never makes a hard day.",
            info.Load >= PracticeWeek.LoadedSession ? $"Loaded · 3 a day = −{PracticeWeek.HardDayCost:0.#} (your week)"
            : info.Load <= 0 ? $"No load · a full day off +{PracticeWeek.DayOffBack:0}" : "Light · no cost"));
        CardLines = lines;
    }
    [ObservableProperty] private string _weekSummary = "";
    [ObservableProperty] private string _weekTilt = "";
    [ObservableProperty] private bool _weekIsYours;

    public string WeekHelp => string.Join(" ", WeekHelpLines);

    /// <summary>Run 313: the Calendar's explanation lives behind its "?" (it was a paragraph under the title).</summary>
    public string[] WeekHelpLines => new[]
    {
        "Pick a session, then click a slot to put it there.",
        "Your week repeats every week; this week's games, the travel day before a road game and the recovery morning after a game are drawn over it.",
        "The week's load is the training intensity the game reads" + (StaffTrainsHere ? ", so it moves growth and injuries exactly as the slider does." : ": in this league it changes injuries, not growth."),
        $"Three loaded sessions in one day make a hard day: {PracticeWeek.HardDayCost:0.#} off each player's morale target in a week you set. A whole day off wins back {PracticeWeek.DayOffBack:0}.",
        "The ready week (from the intensity slider) costs no happiness.",
    };

    /// <summary>Run 313: the strip over the calendar: load, intensity, whose week, happiness and the week's lean, as pills.</summary>
    [ObservableProperty] private List<WeekPill> _weekPills = new();

    /// <summary>Review (run 287): the focus table says "Balanced" for players your week tilts, so its help names the lean.</summary>
    private string WeekLeanNote => Session.HumanTeam.Training is { Week: not null } plan && PracticeWeek.Tilt(plan.Sessions()) is { } t
        ? $" Players on Balanced follow your week's lean: {AreaName(t)}." : "";

    /// <summary>Run 313: the area as one or two words for pills ("Shooting", "Ball skills").</summary>
    private static string ShortArea(AttrGroup g) => g switch
    {
        AttrGroup.Shooting => "Shooting", AttrGroup.Playmaking => "Ball skills", AttrGroup.Defense => "Defence",
        AttrGroup.Mental => "Reads", _ => "Conditioning",
    };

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
        _cycled.Clear();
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
        foreach (var r in Ours) SetImpact(r);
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
            // Run 288 (S3): the day's bar and its reason (#1375: a game counts toward the day, not toward the week's pattern).
            var tomorrow = games.FirstOrDefault(g => g.Date == date.AddDays(1));
            double practice = load - (game != null ? 3 : 0);
            var (why, reason) = game != null ? ("Game", "game night (a game counts 3)")
                : tomorrow != null && practice >= 4 ? ("Game eve", $"game tomorrow: load {practice:0.#} the day before; a walkthrough keeps legs fresh")
                : PracticeWeek.IsHardDay(week, d) ? ("Hard day", $"three loaded sessions: a hard day ({PracticeWeek.HardDayCost:0.#} off each player's morale target in a week you set)")
                : PracticeWeek.DayLoad(week, d) <= 0 ? ("Day off", "no load: rest wins back some of what hard days cost")
                : load >= 6 ? ("Heavy", "a heavy day") : ("", "");
            // Review (run 288): a hard day under a game or a game eve still costs; the tip says so whatever the label.
            if (why is "Game" or "Game eve" && PracticeWeek.IsHardDay(week, d)) { why += " · hard"; reason += $"; your week's pattern makes it a hard day ({PracticeWeek.HardDayCost:0.#} off each player's morale target in a week you set)"; }
            days.Add(new WeekDay(PracticeWeek.DayNames[d], date.ToString("MMM d"), $"load {load:0.#}", brush,
                $"{date:dddd, MMM d}: load {load:0.#} this week (a game counts 3). 6 or more is a heavy day." + (reason.Length > 0 ? $" {char.ToUpperInvariant(reason[0])}{reason[1..]}." : ""),
                load / 9.0, why));
        }
        cells = cells.Select(c => c with { Owner = this }).ToList();
        foreach (var c in SessionChoices) c.Owner = this;
        WeekCells = cells.OrderBy(c => c.Part).ThenBy(c => c.Day).ToList(); WeekDays = days;   // row by row for the grid
        WeekIsYours = plan.Week != null;
        double total = PracticeWeek.Load(week);
        WeekSummary = $"Week load {total:0.#} of {PracticeWeek.FullLoad:0} → intensity {plan.Intensity} ({Describe(plan.Intensity).Split(':')[0].ToLowerInvariant()})"
            + (WeekIsYours ? " · your week" : " · the ready week for this intensity");
        WeekBar = total / PracticeWeek.FullLoad;
        int hard = PracticeWeek.HardDays(week), off = PracticeWeek.DaysOff(week);
        double cost = PracticeWeek.MoraleEffect(week);
        WeekMorale = plan.Week == null
            ? $"Happiness: the ready week costs none{(hard > 0 ? $" (its {hard} hard day{(hard == 1 ? "" : "s")} included)" : "")}; a week you set with hard days (three loaded sessions) costs a little."
            : hard == 0 ? "Happiness: no hard days, so your week costs none."
            : cost > -0.5 ? $"Happiness: {hard} hard day{(hard == 1 ? "" : "s")}, but {off} day{(off == 1 ? "" : "s")} off win it back: no cost."
            : $"Happiness: {hard} hard day{(hard == 1 ? "" : "s")} (three loaded sessions) take {-cost:0.#} off each player's morale target{(off > 0 ? $", after {off} day{(off == 1 ? "" : "s")} off" : "")}. A day off wins back {PracticeWeek.DayOffBack:0}.";
        FillCard();
        var tilt = plan.Week != null ? PracticeWeek.Tilt(week) : null;
        WeekTilt = !StaffTrainsHere || s.InCollege
            ? (tilt is { } t0 ? $"Your week leans toward {AreaName(t0)}, but in this league what a player works on doesn't change his growth." : "")
            : tilt is { } t ? $"Your week leans toward {AreaName(t)}: players left on Balanced work on {AreaName(t)} this summer (a focus you set below still wins)."
            : "A balanced week: players left on Balanced spread their work (at least 40% of the load on one area tilts them).";
        WeekPills = BuildWeekPills(plan, total, hard, cost, tilt);
        OnPropertyChanged(nameof(WeekHelp)); OnPropertyChanged(nameof(WeekHelpLines)); OnPropertyChanged(nameof(FocusHelp)); OnPropertyChanged(nameof(FocusHelpLines));
        FillDrawn(week, games);   // run 367: the tiles, the table and This week read the same plan
        FillCoaches();   // Staff F4 (run 312): the units' workloads follow the week
    }

    private static readonly IBrush PillGood = new SolidColorBrush(Color.Parse("#2E8B57")), PillWarn = new SolidColorBrush(Color.Parse("#B7791F")),
        PillBad = new SolidColorBrush(Color.Parse("#C0392B")), PillPlain = new SolidColorBrush(Color.Parse("#3A4654"));

    private List<WeekPill> BuildWeekPills(TrainingPlan plan, double total, int hard, double cost, AttrGroup? tilt)
    {
        int i = plan.Intensity;
        if (plan.Week == null) cost = 0;   // the ready week costs no happiness (its hard days included)
        var pills = new List<WeekPill>
        {
            new($"Load {total:0.#} / {PracticeWeek.FullLoad:0}", new SolidColorBrush(Accent), WeekSummary, "Load"),
            new($"Intensity {i} · {Describe(i).Split(':')[0]}", i > 70 ? PillWarn : i < 30 ? PillPlain : PillGood, $"{Describe(i)}. {IntensityHelp}", "Intensity"),
            new(plan.Week == null ? "Ready week" : "Your week", PillPlain,
                plan.Week == null ? "The ready week for this intensity: move the slider or paint a slot to make it yours." : "A week you set: \"Use the ready week\" goes back.", "Whose"),
            new(cost > -0.5 ? (hard > 0 && plan.Week != null ? $"Happiness 0 · {hard} hard" : "Happiness 0") : $"Happiness −{-cost:0.#} · {hard} hard",
                cost > -0.5 ? PillGood : PillBad, WeekMorale, "Happiness"),
        };
        if (WeekTilt.Length > 0)
            pills.Add(new(tilt is { } t ? $"Lean: {ShortArea(t)}" : "Lean: balanced", PillPlain, WeekTilt, "Lean"));
        return pills;
    }
}
