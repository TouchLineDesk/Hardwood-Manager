using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Staff F4 (run 312): one unit card on Training · Coaches, FM's shape: a coloured header, stars, one dot per coach,
/// "Led by …" and the lead's workload pill. Every sentence is a tooltip.</summary>
public sealed record UnitCard(string Name, IBrush HeaderBrush, string StarsOn, string StarsHalf, string StarsOff, string StarsTip,
    List<PersonDot> Coaches, string LedBy, string LedByTip, string Workload, IBrush WorkloadBrush, string WorkloadTip,
    string Sessions, string Tip)
{
    public string Header => Name.ToUpperInvariant();
    public bool NoCoach => LedBy == "No coach";
}

/// <summary>Staff F4 (run 312): one coach's weekly workload on the strip above the cards.</summary>
public sealed record WorkloadChip(PersonDot Person, string Name, string Word, IBrush Brush, string Tip);

public sealed partial class StaffViewModel
{
    /// <summary>The Training tab's sub-tabs (FM's Training · Calendar / Coaches / Individual).</summary>
    public const int CalendarSub = 0, CoachesSub = 1, IndividualSub = 2;
    [ObservableProperty] private int _trainingSub;
    [ObservableProperty] private List<UnitCard> _unitCards = new();
    [ObservableProperty] private List<WorkloadChip> _workloads = new();
    [ObservableProperty] private string _unitsSummary = "";

    public static readonly IBrush LightBrush = StandingRow.PlayoffBrush;
    public static readonly IBrush AverageBrush = new SolidColorBrush(Color.Parse("#2F6FB3"));
    public static readonly IBrush HeavyBrush = StandingRow.RelegationBrush;
    public static IBrush WorkloadBrushOf(string word) => word switch { "Heavy" => HeavyBrush, "Average" => AverageBrush, "Light" => LightBrush, _ => StaffCards.Neutral };

    /// <summary>The "?" on the Coaches view: what the cards mean, and what they don't change.</summary>
    public static readonly string[] CoachesHelp =
    {
        "Each card is a part of your practice week and the coaches who run it: you, and the staff post that teaches it.",
        "Stars: the average of the unit's coaches' ratings for that work (out of 20, four points a star). An empty post counts 0.",
        $"Workload: the load of the sessions a coach runs this week, shared with the other coach in the unit; the physio's also counts one per injured player. Light under {TrainingUnits.AverageLoad:0}, Heavy from {TrainingUnits.HeavyLoad:0}.",
        "In the NBA and college the game reads one training quality for every area (your development coach 70%, your assistant 30%, plus intensity, your Development rating and the practice facility); elsewhere growth runs at the league's standard plus the facility. Either way the cards show who teaches what, not separate growth rates, and workload changes nothing.",
        "Change who runs practice by hiring (Staff search) or by changing the week (Calendar).",
    };

    [RelayCommand] private void OpenCalendar() { Tab = TrainingTab; TrainingSub = CalendarSub; }
    [RelayCommand] private void OpenCoaches() { Tab = TrainingTab; TrainingSub = CoachesSub; }

    /// <summary>Builds the Coaches view from this week's sessions (the same week the Calendar shows).</summary>
    internal void FillCoaches()
    {
        var s = Session; var team = s.HumanTeam; bool college = s.CollegeWords;
        if (!s.Employed) { UnitCards = new(); Workloads = new(); UnitsSummary = "Out of work: no practice to run"; return; }   // review (run 312)
        var week = team.Training.Sessions();
        int injured = team.Roster.Count(p => p.IsHurt(s.Today));
        var cards = TrainingUnits.For(team, s.Coach, s.Coach.Name, week, injured, college);
        var you = new SolidColorBrush(ThemeService.AccentFor(team));
        PersonDot Dot(TrainingUnits.Coach c) => c.IsYou
            ? new PersonDot(Initials2(c.Name), you, false, $"{c.Name}, head coach (you) · {c.RatingName} {c.Rating}")
            : c.Holder is { } h
                ? new PersonDot(Initials(h), StaffCards.RoleBrush(c.Role!.Value), false, $"{h.Name}, {Staff.RoleWords(c.Role!.Value, college)} · {c.RatingName} {c.Rating}")
                : new PersonDot("", StaffCards.RoleBrush(c.Role!.Value), true, $"{Staff.RoleName(c.Role!.Value, college)}: empty post");
        string Who(TrainingUnits.Coach c) => c.IsYou ? "You" : c.Holder!.LastName;
        string Title(TrainingUnits.Coach c) => c.IsYou ? "head coach" : StaffCards.ShortRole(c.Role!.Value, college).ToLowerInvariant();
        var list = new List<UnitCard>();
        foreach (var c in cards)
        {
            var fill = SessionFills[c.Sessions[0]];
            int full = (int)Math.Floor(c.Stars); bool half = c.Stars - full >= 0.5;
            var working = c.Coaches.Where(x => !x.Vacant).ToList();
            string ratings = string.Join(" · ", c.Coaches.Select(x => x.Vacant ? $"{Staff.RoleName(x.Role!.Value, college)}: empty" : $"{(x.IsYou ? "You" : x.Name)} {x.RatingName} {x.Rating}"));
            string starsTip = working.Count == 0
                ? "No coach: the post that runs this work is empty."
                : $"{c.Stars:0.#} of 5 stars: {ratings} (four rating points a star).";
            string sessions = c.Unit == TrainingUnits.Unit.Medical
                ? $"{c.SessionsThisWeek - injured} sessions · {injured} hurt"
                : $"{c.SessionsThisWeek} session{(c.SessionsThisWeek == 1 ? "" : "s")} a week";
            string sessionNames = string.Join(", ", c.Sessions.Select(x => PracticeWeek.Of(x).Name));
            string tip = $"{c.WorksOn}: {sessionNames}" + (c.Unit == TrainingUnits.Unit.Medical ? ", plus treating injured players." : ".")
                         + (StaffTrainsHere ? "" : " In this league growth runs at the league's standard; this work changes injuries only.");
            string ledBy = c.Lead is { } l ? $"Led by {Who(l)} ({Title(l)})" : "No coach";
            string ledTip = c.Lead is { } l2
                ? (l2.IsYou && c.Coaches.Any(x => x.Vacant) ? $"You run it: your {Staff.RoleWords(c.Coaches.First(x => x.Vacant).Role!.Value, college)} post is empty." : $"{(l2.IsYou ? "You" : l2.Name)} runs this unit.")
                : $"Hire {Hardwood.Core.Presentation.Articles.With(Staff.RoleWords(c.Coaches[0].Role!.Value, college))} on Staff search.";
            string wTip = c.Lead == null ? "Nobody runs this work."
                : $"{(c.Lead.IsYou ? "Your" : c.Lead.Name + "'s")} load this week: {c.LeadLoad:0.#} across every unit {(c.Lead.IsYou ? "you run" : "he runs")}{(c.Unit == TrainingUnits.Unit.Medical ? ", one per injured player" : "")} (Light under {TrainingUnits.AverageLoad:0}, Heavy from {TrainingUnits.HeavyLoad:0}). It changes nothing in the game.";
            list.Add(new UnitCard(c.Name, fill, new string('★', full), half ? "★" : "", new string('★', 5 - full - (half ? 1 : 0)), starsTip,
                c.Coaches.Select(Dot).ToList(), ledBy, ledTip, c.Workload, WorkloadBrushOf(c.Workload), wTip, sessions, tip));
        }
        UnitCards = list;
        Workloads = TrainingUnits.Workloads(cards).Select(w => new WorkloadChip(Dot(w.Coach), w.Coach.IsYou ? "You" : w.Coach.Holder!.LastName, w.Word, WorkloadBrushOf(w.Word),
            $"{(w.Coach.IsYou ? "You" : w.Coach.Name)}: load {w.Load:0.#} this week ({w.Word.ToLowerInvariant()}). Light under {TrainingUnits.AverageLoad:0}, Heavy from {TrainingUnits.HeavyLoad:0}.")).ToList();
        int empty = cards.SelectMany(c => c.Coaches).Where(c => c.Vacant).Select(c => c.Role).Distinct().Count();
        UnitsSummary = $"{cards.Count(c => c.Lead != null)}/{cards.Count} units led · {empty} empty post{(empty == 1 ? "" : "s")}"
                       + (StaffTrainsHere ? $" · Training {StaffEffects.TrainingQuality(team):0.0}" : " · Growth: league standard");
    }
}
