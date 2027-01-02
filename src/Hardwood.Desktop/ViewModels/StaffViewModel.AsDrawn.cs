using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 367: one row of the staff table: you, a staff member, or an empty post (<paramref name="Value"/> 0).</summary>
public sealed record StaffLine(string Name, string Initials, IBrush Dot, string Role, string Attr, int Value, double Mark, string Rank, string RankTip,
    string Effect, IBrush EffectFg, string EffectTip, string Contract, IBrush ContractFg, string ContractTip, string Button, bool Gold, string ButtonTip, IRelayCommand? Go, IRelayCommand? Open, Staff? Who = null)
{
    public bool Vacant => Value == 0;
    public string Number => Vacant ? "–" : Value.ToString();
    public string Ink => RatingTiers.Ink(Value);
    public string Fill => RatingTiers.Fill(Value);
    public IBrush Bar => Drawn.B(RatingTiers.Bar(Value));
    public double Pct => Value * 5;
    public string ValueTip => Vacant ? "Nobody in the post: it works at 0" : $"{Attr} {Value} of 20 · {RatingTiers.Word(Value)}";
    public IBrush NameFg => Vacant ? Drawn.Red : Drawn.Ink;
    public bool HasButton => Go != null;
    public bool HasOpen => Open != null;
    public bool PlainName => Open == null;
}

/// <summary>Run 367: a day of "This week": a practice day you can click, or a flat game, travel or recovery tile.</summary>
public sealed record WeekTile(int Day, string Head, string Label, string Sub, IBrush SubFg, bool Practice, IBrush Bg, IBrush Fg, double Load, IBrush LoadBrush, string Tip, IRelayCommand<int>? Cycle)
{
    public bool Fixed => !Practice;
    /// <summary>False while your development coach plans training: the day is greyed with the reason.</summary>
    public bool CanChange { get; init; } = true;
}

/// <summary>Run 367 (queue item 15, `danny-staff-player-mockup-approved-dec5`): the Overview as drawn. One line naming the weak spot, four
/// tiles, one table of your staff (key rating, against the league, what it does for you, contract) and this week.</summary>
public sealed partial class StaffViewModel
{
    [ObservableProperty] private string _headLine = "";
    [ObservableProperty] private List<RecruitTile> _tiles = new();
    [ObservableProperty] private List<StaffLine> _lines = new();
    [ObservableProperty] private List<WeekTile> _weekTiles = new();
    [ObservableProperty] private string _weekLoad = "";
    [ObservableProperty] private IBrush _weekLoadFg = Drawn.Green;
    [ObservableProperty] private string _wagesLine = "";
    /// <summary>"VS LEAGUE" where the league's clubs have a staff to compare with (the NBA), else "OUT OF 20".</summary>
    public string BarHead => Session.InNabl ? "VS LEAGUE" : "OUT OF 20";
    /// <summary>The profile panel under the table: the man picked.</summary>
    public bool HasPick => SelectedOurs != null;
    [ObservableProperty] private List<CardAttr> _pickRatings = new();
    [RelayCommand] private void ClosePick() => SelectedOurs = null;

    /// <summary>H570: the picked man's row reads "Shown", so "Profile" always changes what you see.</summary>
    private List<StaffLine> MarkPicked(List<StaffLine> lines) => lines.Select(l =>
    {
        if (l.Who == null || l.Gold) return l;
        bool picked = l.Who == SelectedOurs?.Staff;
        string tip = l.ButtonTip.StartsWith(ShownTip, StringComparison.Ordinal) ? l.ButtonTip[ShownTip.Length..] : l.ButtonTip;
        return l with { Button = picked ? "Shown" : "Profile", ButtonTip = picked ? ShownTip + tip : tip };
    }).ToList();

    private const string ShownTip = "His panel is open under the table: press to close it. ";

    /// <summary>H570: the view brings the panel into view on every pick (the panel only scrolled itself in the first time it appeared).</summary>
    public Action? PickOpened { get; set; }

    private void FillPick()
    {
        if (Lines is { Count: > 0 } ls) Lines = MarkPicked(ls);
        PickRatings = SelectedOurs is { } r ? r.Bars.Select(b => new CardAttr { Label = b.Tip.Split(':')[0], Value = b.Value, Text = b.Value.ToString() }).ToList() : new();
        OnPropertyChanged(nameof(HasPick));
    }

    private static string Signed(double change) => Math.Round(change * 100) is var p && p == 0 ? "Level" : p < 0 ? $"▼ {-p:0}%" : $"▲ {p:0}%";
    private static IBrush Fewer(double change) => Math.Round(change * 100) switch { < 0 => Drawn.Green, > 0 => Drawn.Red, _ => Drawn.Ink };
    private static IBrush TierFg(double v) => RatingTiers.Of((int)v) switch { RatingTiers.Tier.Elite or RatingTiers.Tier.Good => Drawn.Green, RatingTiers.Tier.Average => Drawn.Amber, _ => Drawn.Red };

    private void FillDrawn(PracticeSession[] week, List<MyGame> games)
    {
        var s = Session; var t = s.HumanTeam; bool college = s.CollegeWords;
        // Only the NBA's clubs all have a staff the game rates (runs 286 and 301's reviews); elsewhere the bars have no league mark.
        var league = s.InNabl ? s.League.Teams : (IReadOnlyList<Team>)new[] { t };
        (double Average, int Rank, int Of)? Rank(Func<Team, double> f, bool high) => StaffRanks.RankOf(t, league, f, high);
        string Place((double Average, int Rank, int Of)? r) => r is { } x ? $"{Drawn.Ord(x.Rank)} of {x.Of}" : "";

        double tq = StaffEffects.TrainingQuality(t), inj = StaffEffects.InjuryRiskFactor(t, college: s.InCollege), rec = StaffEffects.RecoveryFactor(t);
        var tr = Rank(x => StaffEffects.TrainingQuality(x), true); var ir = Rank(x => StaffEffects.InjuryRiskFactor(x, college: s.InCollege), false);
        var rr = Rank(x => StaffEffects.RecoveryFactor(x), false);
        double injury = inj / (ir?.Average ?? 1) - 1, layoff = rec / (rr?.Average ?? 1) - 1;
        string than = ir != null ? "than average" : "than normal";
        string Compare(double change, string less, string more) => Math.Round(change * 100) == 0 ? (ir != null ? "about the league's average" : "about normal") : $"{(change < 0 ? less : more)} {than}";
        Tiles = new()
        {
            new("TRAINING", $"{tq:0.0} / 20", StaffTrainsHere ? TierFg(tq) : Drawn.Ink,
                !StaffTrainsHere ? "not used for growth here" : RatingTiers.Word((int)tq) + (tr != null ? " · " + Place(tr) : ""), Drawn.Line,
                StaffTrainsHere ? "The quality of your practice sessions: your development coach (70%), your assistant (30%), your own Development rating and the practice facility." : TrainingNote),
            new("INJURIES", Signed(injury), Fewer(injury), Compare(injury, "fewer", "more"), Drawn.Line,
                $"Injury risk ×{inj:0.00}" + (ir is { } i ? $" · the league's average is ×{i.Average:0.00} · {Place(ir)}" : " · 1.00 is normal") + ". Your strength coach, your last two weeks of practice and the medical centre set it."),
            new("RECOVERY", Signed(layoff), Fewer(layoff), Compare(layoff, "shorter layoffs", "longer layoffs"), Drawn.Line,
                $"Time out injured ×{rec:0.00}" + (rr is { } q ? $" · the league's average is ×{q.Average:0.00} · {Place(rr)}" : " · 1.00 is normal") + $". Your {Staff.RoleWords(StaffRole.Physio, college)} and the medical centre set it."),
            new("RATINGS", "Exact", Drawn.Green, s.InCollege ? "every recruit's and rival's ratings known" : "every player's ratings known", Drawn.Line,
                $"There is no scouting: every player's attributes, ability and potential are exact on every page. Your {Staff.RoleWords(StaffRole.Scout, college)} keeps his recruiting work."),
        };

        var lines = new List<StaffLine>();
        var me = s.Coach; int tactics = me[CoachAttr.Tactics]; double fit = me.FitMultiplier - 1;
        lines.Add(new($"{me.Name} (you)", Initials2(me.Name), new SolidColorBrush(ThemeService.AccentFor(t)), "Head coach", "Tactics", tactics, -1, "", "Your own rating, out of 20. Other head coaches aren't rated this way.",
            Math.Round(fit * 100) == 0 ? "Plans that suit your players: normal effect" : $"Plans that suit your players: {Signed(fit)} effect", fit > 0.004 ? Drawn.Green : fit < -0.004 ? Drawn.Red : Drawn.Grey,
            Coach.Describe(CoachAttr.Tactics) + " All your ratings are on your Profile page.", "–", Drawn.Muted, "", "", false, "", null, null));
        var empty = new List<StaffRole>();
        foreach (var role in Enum.GetValues<StaffRole>())
        {
            string title = Staff.RoleName(role, college), key = StaffCards.KeyName(role);
            bool growthOnly = role == StaffRole.DevelopmentCoach && !StaffTrainsHere;   // his rating changes nothing here
            var find = new RelayCommand(() => FindFor(role));
            if (Ours.FirstOrDefault(r => r.Staff.Role == role) is not { } row)
            {
                empty.Add(role);
                lines.Add(new("Vacant", "", StaffCards.Neutral, title, key, 0, -1, "", "", VacancyText(role), growthOnly ? Drawn.Grey : Drawn.Red, growthOnly ? "In this league your staff don't change growth." : "An empty post works at 0: worse than any coach.", "–", Drawn.Muted, "", "Find one", true, "Show the staff market for this role", find, null));
                continue;
            }
            var st = row.Staff;
            var rank = s.InNabl ? StaffRanks.Post(t, league, role) : null;
            bool isWeak = WeakScore(role) != null;
            // "Find better" is a promise: somebody better is on the market and would come.
            bool better = isWeak && s.League.FreeStaff.Any(x => x.Role == role && x.KeyAttribute > st.KeyAttribute && s.Interview(x).Willing);
            var open = new RelayCommand(() => PickOurs(row));
            var (text, fg) = EffectOf(st, rank?.Average, league);
            bool ending = s.StaffDealEnding(st);
            lines.Add(new(st.Name, Initials(st), StaffCards.RoleBrush(role), title, key, st.KeyAttribute, rank is { } r2 ? r2.Average * 5 : -1, rank is { } r3 ? Drawn.Ord(r3.Rank) : "",
                rank is { } r4 ? $"{key} {st.KeyAttribute}: {Drawn.Ord(r4.Rank)} of {r4.Of} in the league · average {r4.Average:0.0}" : $"{key} {st.KeyAttribute} of 20. Other {(college ? "programs" : "clubs in this league")} aren't rated coach by coach.",
                text, fg, row.JobTip + (rank != null && role is StaffRole.StrengthCoach or StaffRole.Physio ? $"\n\nAgainst the league's average man in the post, his style ({st.Style.ToLowerInvariant()}) included." : "")
                    + (role is StaffRole.StrengthCoach ? "\n\nThe INJURIES tile above is the whole effect: him, your last two weeks of practice and the medical centre."
                       : role is StaffRole.Physio ? "\n\nThe RECOVERY tile above is the whole effect: him and the medical centre." : ""),
                s.StaffDealEnds(st) is not { } ends ? "No end date" : ending ? "Ends this summer" : $"to {ends}", ending ? Drawn.Amber : Drawn.Grey,
                (s.StaffDealEnds(st) == null ? "Staff contracts don't run out in this league" : ending ? "Press Profile to extend his deal, or he leaves this summer" : $"His deal ends in the summer of {s.StaffDealEnds(st)}") + $" · {row.Salary} a season",
                better ? "Find better" : "Profile", better, better ? "Better candidates on the market would come" : isWeak ? "Nobody better on the market would come right now" : "His ratings, and extend or release him",
                better ? find : open, open, st));
        }
        Lines = MarkPicked(lines);
        string Names(IEnumerable<StaffRole> rs) => string.Join(", ", rs.Select(r => Staff.RoleWords(r, college)));
        HeadLine = empty.Count > 0 ? $"{Drawn.Plural(empty.Count, "post")} empty: {Names(empty)}."
            : WeakSpot() is { } w ? $"Every post filled. Your {Staff.RoleWords(w, college)} is the weak spot." : NoWeakSpotLine(college);
        OnPropertyChanged(nameof(TabLine));
        WagesLine = $"Staff wages {PlayerViewModel.Money(t.Staff.Sum(x => x.Salary))} a season · {(s.InCollege ? "paid by the athletic department" : "outside the wage budget")}";
        OnPropertyChanged(nameof(BarHead));
        FillPick();
        FillWeekTiles(week, games);
    }

    /// <summary>K72 (run 501): with every post filled and none weak, the line still names the weakest one when it is only average, so
    /// it never reads "No weak spot" above a row in the table that says otherwise.</summary>
    private string NoWeakSpotLine(bool college)
    {
        var t = Session.HumanTeam;
        var lowest = Enum.GetValues<StaffRole>().Where(r => !(r == StaffRole.DevelopmentCoach && !StaffTrainsHere) && StaffRanks.KeyOf(t, r) > 0)
            .OrderBy(r => StaffRanks.KeyOf(t, r)).Cast<StaffRole?>().FirstOrDefault();
        if (lowest is not { } w || StaffRanks.KeyOf(t, w) >= 14) return "Every post filled. No weak spot.";
        int v = StaffRanks.KeyOf(t, w);
        return $"Every post filled, none weak. The weakest: your {Staff.RoleWords(w, college)} ({StaffCards.KeyName(w)} {v}, {RatingTiers.Word(v).ToLowerInvariant()}).";
    }

    /// <summary>K72: the note under "This week" outside the NBA and college, where a day's work doesn't change growth.</summary>
    public string WeekGrowthNote => StaffTrainsHere ? "" : "In this league what a day works on doesn't change how players grow. How hard you practise does, and it sets the injury risk too.";
    public bool HasWeekGrowthNote => !StaffTrainsHere;

    /// <summary>"What it does for you": his own part, in plain words, against the league's average man in the post (the NBA) or the
    /// game's normal (10 of 20).</summary>
    private (string Text, IBrush Fg) EffectOf(Staff st, double? average, IReadOnlyList<Team> league)
    {
        double normal = average ?? 10;
        int side = st.KeyAttribute >= normal + 2 ? 1 : st.KeyAttribute <= normal - 2 ? -1 : 0;
        IBrush fg = side > 0 ? Drawn.Green : side < 0 ? Drawn.Red : Drawn.Grey;
        double Average(Func<Staff, double> share) => average == null ? 1 : league.SelectMany(t => t.Staff).Where(x => x.Role == st.Role).Select(share).DefaultIfEmpty(1).Average();
        switch (st.Role)
        {
            case StaffRole.AssistantCoach when !StaffTrainsHere:
                return ($"Your game plans, if you let him: {Hardwood.Core.Engine.CoachAi.CoachingWord(st.Coaching)}", Drawn.Grey);
            case StaffRole.AssistantCoach:
                return (side > 0 ? "Practice quality: above average" : side < 0 ? "Practice quality: below average" : "Practice quality: average", fg);
            case StaffRole.DevelopmentCoach when !StaffTrainsHere:
                return ("Players grow at the league's standard rate", Drawn.Grey);
            case StaffRole.DevelopmentCoach:
                return (side > 0 ? "Young players grow faster" : side < 0 ? "Young players grow slower" : "Young players grow at the normal rate", fg);
            case StaffRole.StrengthCoach:
                // K72 (run 501): the row says his part in words; the INJURIES tile above carries the one number (him, the intensity
                // and the medical centre together), so the page never shows two different percentages for one thing.
                double i = StaffEffects.StrengthShare(st) / Average(StaffEffects.StrengthShare) - 1;
                return (Math.Round(i * 100) == 0 ? "His part of injuries: about average" : $"His part: {(i < 0 ? "fewer" : "more")} injuries", Math.Round(i * 100) == 0 ? Drawn.Grey : Fewer(i));
            case StaffRole.Physio:
                double r = StaffEffects.PhysioShare(st) / Average(StaffEffects.PhysioShare) - 1;
                return (Math.Round(r * 100) == 0 ? "His part of layoffs: about average" : $"His part: {(r < 0 ? "shorter" : "longer")} layoffs", Math.Round(r * 100) == 0 ? Drawn.Grey : Fewer(r));
            default:
                return (side > 0 ? "Recruiting work: above average" : side < 0 ? "Recruiting work: below average" : "Recruiting work: average", fg);
        }
    }

    // ---- This week: a click on a practice day moves it through four ready days and back to the day you had. ----

    /// <summary>The days a click cycles through: two loaded sessions at most, so none of them is ever a hard day.</summary>
    public static readonly (string Name, PracticeSession[] Day)[] ReadyDays =
    {
        ("Shooting", new[] { PracticeSession.Shooting, PracticeSession.Shooting, PracticeSession.Off }),
        ("Defence", new[] { PracticeSession.Defence, PracticeSession.Defence, PracticeSession.Off }),
        ("Tactics", new[] { PracticeSession.Film, PracticeSession.TeamOffence, PracticeSession.Off }),
        ("Rest", new[] { PracticeSession.Off, PracticeSession.Off, PracticeSession.Off }),
    };

    /// <summary>The day as it was before the first click, and the plan before any click (so going all the way round puts back the
    /// ready week and its exact intensity). A plan that isn't the one the last click left (painted, reset, the slider, handed over)
    /// forgets them.</summary>
    private readonly Dictionary<int, PracticeSession[]> _cycled = new();
    private (TrainingPlan Plan, string? Week, int Intensity) _before, _left;

    private static PracticeSession[] DayOf(PracticeSession[] week, int day) => week[(day * PracticeWeek.Parts)..((day + 1) * PracticeWeek.Parts)];
    private static int ReadyIndex(PracticeSession[] day) => Array.FindIndex(ReadyDays, r => r.Day.SequenceEqual(day));

    [RelayCommand]
    private void CycleDay(int day)
    {
        if (_loading || !Session.Employed || !TrainingManual) return;
        var plan = Session.HumanTeam.Training;
        var now = DayOf(plan.Sessions(), day);
        if (_left != (plan, plan.Week, plan.Intensity)) { _cycled.Clear(); _before = (plan, plan.Week, plan.Intensity); }
        int at = ReadyIndex(now);
        if (!_cycled.TryGetValue(day, out var own)) _cycled[day] = own = now;
        var next = at < 0 ? ReadyDays[0].Day : at + 1 < ReadyDays.Length ? ReadyDays[at + 1].Day : ReadyIndex(own) < 0 ? own : ReadyDays[0].Day;
        for (int part = 0; part < PracticeWeek.Parts; part++) plan.Set(day * PracticeWeek.Parts + part, next[part]);
        var original = PracticeWeek.Decode(_before.Week) ?? PracticeWeek.Template(_before.Intensity);
        if (plan.Sessions().SequenceEqual(original)) (plan.Week, plan.Intensity) = (_before.Week, _before.Intensity);
        _left = (plan, plan.Week, plan.Intensity);
        AfterWeekChanged();
    }

    private static string KindOf(PracticeSession s) => PracticeWeek.Of(s) is var i && s == PracticeSession.Scrimmage ? "Scrimmage" : i.Trains switch
    {
        AttrGroup.Shooting => "Shooting", AttrGroup.Playmaking => "Skills", AttrGroup.Defense => "Defence", AttrGroup.Mental => "Tactics", AttrGroup.Physical => "Fitness", _ => "Rest",
    };

    private void FillWeekTiles(PracticeSession[] week, List<MyGame> games)
    {
        var monday = Session.Today.AddDays(-(((int)Session.Today.DayOfWeek + 6) % 7));
        var tiles = new List<WeekTile>();
        for (int d = 0; d < PracticeWeek.Days; d++)
        {
            var date = monday.AddDays(d);
            string head = $"{date:ddd d}".ToUpperInvariant();
            // The day's load as the calendar counts it (a game counts 3, 9 is the most a day holds).
            double load = WeekDays[d].Bar * 9;
            IBrush bar = load >= 6 ? Drawn.B("#F08A5D") : load >= 4 ? Drawn.SoftGold : Drawn.B("#5FD08A");
            var game = games.FirstOrDefault(g => g.Date == date);
            var road = games.FirstOrDefault(g => g.Date == date.AddDays(1) && !g.Home && !g.Neutral);
            var after = games.FirstOrDefault(g => g.Date == date.AddDays(-1));
            string tip = WeekDays[d].Tip;
            if (game != null)
                tiles.Add(new(d, head, $"{(game.Home || game.Neutral ? "vs" : "at")} {game.Opponent.Abbreviation}", game.Played ? $"{(game.Us > game.Them ? "Won" : "Lost")} {game.Us}-{game.Them}" : game.Neutral ? "Game · neutral" : game.Home ? "Game · home" : "Game · away",
                    Drawn.Muted, false, Drawn.GoldBg, Drawn.SoftGold, load / 9 * 100, bar, tip, null));
            else if (road != null)
                tiles.Add(new(d, head, "Travel", $"to {road.Opponent.Abbreviation}", Drawn.Muted, false, Drawn.Row, Drawn.Grey, load / 9 * 100, bar, tip, null));
            else if (after != null)
                tiles.Add(new(d, head, "Recovery", "after the game", Drawn.Muted, false, Drawn.B("#16251C"), Drawn.Green, load / 9 * 100, bar, tip, null));
            else
            {
                var day = DayOf(week, d);
                double own = PracticeWeek.DayLoad(week, d);
                var kinds = day.Where(x => PracticeWeek.Of(x).Load > 0).Select(KindOf).Distinct().ToList();
                var (word, fg) = own <= 0 ? ("Off", Drawn.Green) : own >= 5 ? ("Hard", Drawn.Red) : own >= 3.5 ? ("Medium", Drawn.Amber) : ("Light", Drawn.Green);
                string label = ReadyIndex(day) is >= 0 and var i ? ReadyDays[i].Name : kinds.Count == 0 ? "Rest" : kinds[0] + (kinds.Count > 1 ? $" +{kinds.Count - 1}" : "");
                tiles.Add(new(d, head, label, word, fg, true, Drawn.Row, Drawn.Ink, load / 9 * 100, bar,
                    string.Join(" · ", day.Select((x, p) => $"{PracticeWeek.PartNames[p]}: {PracticeWeek.Of(x).Name}")) + (StaffTrainsHere ? "" : "\nIn this league only a day's load counts, for growth and for injuries, not what it works on.")
                    + $"\nClick to change every {date:dddd} (your week repeats).", CycleDayCommand) { CanChange = TrainingManual });
            }
        }
        WeekTiles = tiles;
        int intensity = Session.HumanTeam.Training.Intensity;
        (WeekLoad, WeekLoadFg) = intensity > HeavyFrom ? ("Heavy: faster growth, more injuries", Drawn.Red)
            : intensity < 30 ? ("Light: fewer injuries, slower growth", Drawn.Amber) : ("Balanced", Drawn.Green);
    }
}
