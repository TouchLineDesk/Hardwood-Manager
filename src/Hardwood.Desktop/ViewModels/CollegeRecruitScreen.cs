using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using System.Linq;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 282: one school on a prospect's list, on his recruiting screen.</summary>
public sealed record RecruitSchoolRow(int Place, Team Program, string Name, double Chance, string ChanceText, string Gap, bool IsYou, bool CutoffAfter, bool Detached, string Tip)
{
    public string PlaceText => Detached ? $"{Place}." : $"{Place}";
    public double ChanceBar => Chance * 100;
    public Avalonia.Media.FontWeight Weight => IsYou ? Avalonia.Media.FontWeight.Bold : Avalonia.Media.FontWeight.Normal;
    public Avalonia.Media.IBrush ChanceBrush => IsYou ? CollegeCards.InterestBrush(75) : CollegeCards.InterestBrush(35);
}

/// <summary>Run 282: one line of "you against the leader", factor by factor.</summary>
public sealed record RecruitFactorRow(string Factor, string You, string Them, string Edge, bool YouLead, bool TheyLead)
{
    public Avalonia.Media.IBrush EdgeBrush => YouLead ? CollegeCards.InterestBrush(75) : TheyLead ? new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#E0A030")) : Avalonia.Media.Brushes.Gray;
}

/// <summary>
/// Run 282 (Danny's Dec 1 note `-recruiting`: "i should click a recruit i want and it takes me to a new recruitment screen
/// specific to that player. your interest is 8. 8 of what … where does that rank me in his top 5 schools. show me something
/// like EA sports recruting"): a prospect's own recruiting screen. A card press (or a row in the table) opens it in place of
/// the board; "Back to your board" returns. It shows his profile, your interest on its 0–100 scale, his schools ranked with
/// the chance he'd pick each today and the top-5 cutoff, your place among them, you against the leader factor by factor,
/// what he cares about, what you've done, and the actions. Presentation only: no rule, RNG or save change.
/// </summary>
public sealed partial class CollegeViewModel
{
    [ObservableProperty] private bool _recruitOpen;
    public bool BoardShown => !RecruitOpen;
    partial void OnRecruitOpenChanged(bool value) { OnPropertyChanged(nameof(BoardShown)); if (value) FillRecruitScreen(); else _screenPlayer = null; }
    /// <summary>The prospect the screen shows (review: a refresh that re-picks someone else closes it instead).</summary>
    private Player? _screenPlayer;

    public ObservableCollection<RecruitSchoolRow> RecruitSchools { get; } = new();
    public ObservableCollection<RecruitFactorRow> RecruitFactors { get; } = new();
    [ObservableProperty] private string _recruitRanks = "";
    [ObservableProperty] private string _recruitBio = "";
    [ObservableProperty] private string _recruitStars = "";
    [ObservableProperty] private string _recruitPlace = "";
    [ObservableProperty] private string _recruitPlaceSub = "";
    [ObservableProperty] private string _recruitPlaceShort = "";
    [ObservableProperty] private string _recruitInterestHeader = "";
    [ObservableProperty] private string _recruitInterestText = "";
    [ObservableProperty] private double _recruitInterest;
    [ObservableProperty] private string _recruitInterestHelp = "";
    [ObservableProperty] private string _recruitSchoolsNote = "";
    [ObservableProperty] private string _recruitFactorsHeader = "";
    [ObservableProperty] private string _recruitCares = "";
    [ObservableProperty] private string _recruitCaresSub = "";
    [ObservableProperty] private string _recruitDecision = "";
    [ObservableProperty] private string _recruitDone = "";
    [ObservableProperty] private string _recruitHours = "";
    [ObservableProperty] private string _recruitPosition = "";
    [ObservableProperty] private Player? _recruitPlayer;
    [ObservableProperty] private string _recruitStarsOn = "";
    [ObservableProperty] private string _recruitStarsOff = "";
    [ObservableProperty] private Avalonia.Media.IBrush? _recruitInterestBrush;
    public bool HasRecruitFactors => RecruitFactors.Count > 0;
    public string RecruitInterestTip => "His goodwill toward your program, 0 to 100: calls, visits, an offer and your road trips raise it (scouting doesn't), and it fades 1% a week while he's undecided. "
        + "It is one part of what he weighs (the courting line below): prestige, home, playing time and winning count too.";

    /// <summary>Open the picked prospect's recruiting screen (a card press or a table row).</summary>
    public void OpenRecruitScreen() { if (SelectedTrail != null && !RecruitOpen) RecruitOpen = true; }   // a new pick refills it in OnSelectedTrailChanged
    [RelayCommand] private void CloseRecruit() => RecruitOpen = false;
    [RelayCommand] private void NextRecruit() => StepRecruit(1);
    [RelayCommand] private void PrevRecruit() => StepRecruit(-1);
    public string RecruitStepText => SelectedTrail is { } s && TrailRows.IndexOf(s) is var i and >= 0 ? $"{i + 1} of {TrailRows.Count} · {TrailView}" : "";
    private void StepRecruit(int d)
    {
        if (TrailRows.Count == 0) return;
        int i = SelectedTrail is { } s ? TrailRows.IndexOf(s) : -1;
        SelectedTrail = TrailRows[((i < 0 ? 0 : i + d) % TrailRows.Count + TrailRows.Count) % TrailRows.Count];
    }

    private void FillRecruitScreen()
    {
        RecruitSchools.Clear(); RecruitFactors.Clear();
        OnPropertyChanged(nameof(RecruitStepText));
        if (!RecruitOpen || SelectedTrail?.Player is not { } p || Session.TrailWorld is not { } c || c.RecruitOf(p) is not { } r)
        {
            // Review: nothing of the last prospect lingers.
            RecruitPlayer = null; RecruitRanks = RecruitBio = RecruitStars = RecruitStarsOn = RecruitStarsOff = RecruitPlace = RecruitPlaceSub = RecruitPlaceShort = "";
            RecruitInterestText = RecruitInterestHelp = RecruitInterestHeader = RecruitSchoolsNote = RecruitFactorsHeader = RecruitCares = RecruitCaresSub = RecruitDecision = RecruitDone = "";
            RecruitInterest = 0;
            OnPropertyChanged(nameof(HasRecruitFactors)); return;
        }
        _screenPlayer = p;
        var me = Session.HumanTeam;
        var board = c.BoardFor(r.ClassOf);
        bool ours = r.CourtedBy == me.Id;
        var (stateRank, posRank) = c.ClassPlaces(p, r);
        RecruitPlayer = p;
        RecruitStars = CollegeWorld.StarText(r.Stars);
        RecruitStarsOn = CollegeCards.On(r.Stars); RecruitStarsOff = CollegeCards.Off(r.Stars);
        RecruitRanks = $"No. {r.Rank} nationally · No. {stateRank} in {CollegeWorld.StateName(r.State)} · No. {posRank} at {p.PrimaryPosition}";
        RecruitPosition = $"{p.PrimaryPosition}";
        string tag = CollegeWorld.ProspectTag(r);
        RecruitBio = $"{PlayerRow.FormatHeight(p.HeightCm)} · {r.HighSchool}, {CollegeWorld.StateName(r.State)} · Class of {r.ClassOf}"
                     + (ours && r.Scouted ? $" · your staff: {c.StaffProjection(p, r)} at 22" : $" · the services: {r.Projection} at 22") + (tag != "" ? $" · {tag}" : "");

        // Your interest, on its scale.
        double interest = CollegeWorld.InterestIn(r, me);
        RecruitInterest = interest;
        RecruitInterestBrush = CollegeCards.InterestBrush(interest);
        RecruitInterestText = $"{interest:0} of 100";
        var mine = c.AppealBreakdown(me, p, r, board);
        double courting = mine.First(x => x.Factor == "courting").Value;
        RecruitInterestHelp = (interest <= 0 ? "You haven't courted him yet. " : "")
            + $"Each point is worth {CollegeWorld.WeightOf(r):0.##} with a {CollegeWorld.StarText(r.Stars)} (the best hear from everyone). "
            + $"With your staff's everyday courting, it adds {courting:+0.#;−0.#;0} to your appeal with him (the Courting line under his schools).";

        // His schools, ranked, with the cutoff and your place.
        var o = c.Outlook(me, p, r, Session.Today, board);
        double lead = o.Schools.Count > 0 ? o.Schools[0].Appeal : o.Mine.Appeal;
        int place = 0;
        foreach (var s in o.Schools)
        {
            place++;
            bool you = s.Program == me;
            RecruitSchools.Add(new RecruitSchoolRow(place, s.Program, s.Program.FullName + (you ? " (you)" : ""), s.Chance, Pct(s.Chance),
                place == 1 ? "leads" : $"−{lead - s.Appeal:0.#}", you, place == CollegeWorld.TopSchools && o.Schools.Count > CollegeWorld.TopSchools, false,
                $"{s.Program.FullName}: appeal {s.Appeal:0.#}. He'd pick them {Pct(s.Chance)} of the time if he chose today."));
        }
        if (r.CommittedTo == null && !o.Schools.Any(x => x.Program == me))
            RecruitSchools.Add(new RecruitSchoolRow(o.MyPlace, me, me.FullName + (o.Mine.CanPick ? " (you)" : " (you, if you could)"), o.Mine.Chance, Pct(o.Mine.Chance),
                o.Schools.Count == 0 ? "leads" : $"−{Math.Max(0, lead - o.Mine.Appeal):0.#}", true, false, true,
                o.Mine.CanPick ? "Your place on his list." : "Where you'd stand if he could pick you: he can't until you offer him a scholarship (and you have one left)."));
        int open = c.OpenScholarships(me, r.ClassOf);
        string cant = open <= 0 ? "you have no scholarship left in his class" : !(ours && r.Offered) ? "you haven't offered him a scholarship" : "";
        if (r.CommittedTo is { } to)
        {
            var at = c.Program(to);
            RecruitPlace = to == me.Id ? (CollegeWorld.Signed(r, Session.Today) ? "Signed with you" : "Committed to you")
                : CollegeWorld.Signed(r, Session.Today) ? $"Signed with {at?.City}" : $"Committed to {at?.City}";
            RecruitPlaceSub = c.CommitmentText(r, Session.Today, me);
        }
        else if (o.Considered == 0)
        {
            RecruitPlace = "No school can pick him today";
            RecruitPlaceSub = "No school is recruiting him yet: he's beyond their reach or they're full. The schools reach further in March and April, and anyone may sign him on signing day."
                + (cant != "" ? $" You can't yet: {cant}." : "");
        }
        else
        {
            string ord = Ordinal(o.MyPlace);
            RecruitPlace = cant != "" ? $"You'd be {ord}, but {cant}"
                : o.MyPlace <= CollegeWorld.TopSchools ? $"You're {ord} in his top {CollegeWorld.TopSchools}" : $"You're {ord}: outside his top {CollegeWorld.TopSchools}";
            RecruitPlaceSub = (open <= 0 ? $"No offer can change that until a place opens up. At today's appeal he'd pick you {About(o.Mine.Chance)} of the time."
                : cant != "" ? $"With an offer (its lift included) he'd pick you {About(o.Mine.Chance)} of the time today." : $"He'd pick you {About(o.Mine.Chance)} of the time if he chose today.")
                + $" {o.Considered} school{(o.Considered == 1 ? " is" : "s are")} recruiting him.";
        }
        RecruitPlaceShort = r.CommittedTo != null || o.Considered == 0 ? RecruitPlace
            : open <= 0 ? $"You'd be {Ordinal(o.MyPlace)}: no scholarship left"
            : cant != "" ? $"You'd be {Ordinal(o.MyPlace)} of {o.Considered + (o.Mine.CanPick ? 0 : 1)} with an offer"
            : $"You're {Ordinal(o.MyPlace)} of {o.Considered}" + (o.MyPlace <= CollegeWorld.TopSchools ? $": in his top {CollegeWorld.TopSchools}" : "");
        RecruitInterestHeader = $"What {interest:0} of 100 means";
        // A commitment is decided: the flip rule is its own (CommitmentText says it), so no "if he chose today" list.
        if (r.CommittedTo != null) RecruitSchools.Clear();
        RecruitSchoolsNote = o.Schools.Count == 0 || r.CommittedTo != null ? ""
            : $"Ranked by how much each school appeals to him today. When he decides, luck plays a part (a cousin on the team, a coach he liked), "
              + $"so the chance is how often each would win if he chose today. The line is the cut for his top {CollegeWorld.TopSchools}."
              + (o.OthersChance >= 0.005 ? $" The other {o.Considered - o.Schools.Count} schools: {Pct(o.OthersChance)} between them." : "");

        // You against the leader (or the best rival when you lead), factor by factor.
        var rival = o.Schools.Select(x => x.Program).FirstOrDefault(x => x != me);
        if (rival != null && r.CommittedTo == null)
        {
            var theirs = c.AppealBreakdown(rival, p, r, board);
            foreach (var (factor, you) in mine)
            {
                double them = theirs.FirstOrDefault(x => x.Factor == factor).Value;
                if (Math.Abs(you) < 0.05 && Math.Abs(them) < 0.05) continue;
                double d = you - them;
                RecruitFactors.Add(new RecruitFactorRow(Cap(factor), Num(you), Num(them), Math.Abs(d) < 0.5 ? "even" : d > 0 ? $"you +{d:0.#}" : $"them +{-d:0.#}", d >= 0.5, d <= -0.5));
            }
            RecruitFactorsHeader = $"You against {rival.City}, {(o.Schools[0].Program == rival ? "the school he leans to" : "the best school after you")}";
        }
        else RecruitFactorsHeader = "";
        OnPropertyChanged(nameof(HasRecruitFactors));

        // What he cares about.
        var k = ours && r.Scouted ? CollegeWorld.PriorityOf(p) : CollegeWorld.WordOf(p);
        RecruitCares = ours && r.Scouted ? $"Cares most about {CollegeWorld.PriorityText(k)}" : $"The word: {CollegeWorld.PriorityText(k)}?";
        RecruitCaresSub = (ours && r.Scouted ? $"Your scouts found out. With him, {CollegeWorld.PriorityWeight(k)}."
            : $"The recruiting services are right about {CollegeWorld.WordAccuracy * 10:0} times in 10. Scout him (1 h) to be sure; if they're right, {CollegeWorld.PriorityWeight(k)}.");

        // When he decides (the weekly step's rule).
        RecruitDecision = r.CommittedTo != null ? ""
            : $"He can commit from {CollegeWorld.CommitmentsOpen(r.ClassOf):MMM d, yyyy}. Each week some prospects decide (the more stars, the sooner), many in the November early period "
              + $"({CollegeWorld.EarlySigningStart(r.ClassOf):MMM d}–{CollegeWorld.EarlySigningEnd(r.ClassOf):MMM d}), everyone faster in March and April, and the rest on signing day ({CollegeWorld.SigningDay(r.ClassOf):MMM d}), "
              + "when any school with a place can sign him. Lower-ranked prospects wait while the places left are few for the prospects ranked above them.";

        // What you've done.
        var did = new List<string>();
        if (ours && r.Scouted) did.Add("scouted");
        if (ours && r.Calls > 0) did.Add($"{r.Calls} call{(r.Calls == 1 ? "" : "s")}");
        if (ours && r.HomeVisit) did.Add("home visit");
        if (ours && r.OfficialVisit) did.Add("official visit");
        if (ours && r.Offered) did.Add("scholarship offered");
        else if (ours && r.OfferPulled) did.Add("offer pulled");
        if (ours && r.Pitch is { } pk) did.Add($"pitch: {CollegeWorld.PitchName(pk).ToLowerInvariant()}");
        if (ours && r.Promised) did.Add("starting role promised");
        RecruitDone = did.Count == 0 ? "Nothing yet." : Cap(string.Join(" · ", did)) + ".";
        RecruitHours = $"{Session.TrailHoursLeft} of {CollegeWorld.WeeklyHours} coach hours left this week · {open} scholarship{(open == 1 ? "" : "s")} open";
    }

    private static string About(double x) => x < 0.01 ? Pct(x) : $"about {Pct(x)}";
    private static string Pct(double x) => x <= 0 ? "0%" : x < 0.01 ? "under 1%" : $"{x * 100:0}%";
    private static string Num(double x) => Math.Abs(x) < 0.05 ? "0" : x < 0 ? $"−{-x:0.#}" : $"{x:0.#}";
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    public static string Ordinal(int n) => n + ((n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
}
