using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 368: a post on Staff search: who holds it, his key rating, and whether it's strong, average, your weak spot or empty.</summary>
public sealed record RoleCard(StaffRole Role, string Title, string Holder, int Value, string Note, IBrush NoteFg, bool On, string Tip, IRelayCommand Go)
{
    public string Number => Value == 0 ? "–" : Value.ToString();
    public string Ink => RatingTiers.Ink(Value);
    public string Fill => RatingTiers.Fill(Value);
    public IBrush Bg => On ? Drawn.BlueBg : Drawn.Card;
    public IBrush Edge => On ? Drawn.Gold : Drawn.Line;
}

/// <summary>Run 368: one green (adds) or red (costs) line of a session or a candidate.</summary>
public sealed record PlanChip(string Text, IBrush Bg, IBrush Fg)
{
    public static PlanChip Add(string text) => new("+ " + text, Drawn.GreenBg, Drawn.Green);
    public static PlanChip Cost(string text) => new("− " + text, CostBg, Drawn.Red);
    /// <summary>Neither: the column has nothing to say.</summary>
    public static PlanChip Plain(string text) => new(text, Drawn.Row, Drawn.Grey);
    private static readonly IBrush CostBg = Drawn.B("#3A1E1E");
}

/// <summary>Run 368: one of the candidate's five ratings against the man in the post (gold bar = him, white tick = yours).</summary>
public sealed record VersusRow(string Label, int His, int? Mine, bool Key, string Tip)
{
    public string Ink => RatingTiers.Ink(His);
    public string Fill => RatingTiers.Fill(His);
    public double Pct => His * 5;
    public double Mark => Mine is { } m ? m * 5 : -1;
    public string MineText => Mine?.ToString() ?? "–";
    public IBrush Gold => Drawn.Gold;
    public IBrush LabelFg => Key ? Drawn.Ink : Drawn.Muted;
    public FontWeight Weight => Key ? FontWeight.ExtraBold : FontWeight.Normal;
}

/// <summary>Run 368: the compare-and-hire panel.</summary>
public sealed record HirePanel(string Initials, string Name, string Sub, string Versus, List<VersusRow> Ratings, List<PlanChip> Adds, List<PlanChip> Costs,
    string Answer, IBrush AnswerBg, IBrush AnswerEdge, string Button, bool Enabled, string Why, IBrush WhyFg, IBrush Edge)
{
    public bool HasAnswer => Answer.Length > 0;
}

/// <summary>Run 368 (queue item 16, `danny-staff-search-mockup-dec5`): Staff search as drawn. A card per post, its candidates, and one
/// candidate against the man you have, then Interview and Hire on his terms. Run 459: the mock-up's own offer is the talks strip
/// (<see cref="StaffTalkViewModel"/>: wage, years, post); its "staff budget room" isn't here: the game has no staff budget (wages come out of the club's money).</summary>
public sealed partial class StaffViewModel
{
    public const string AllFilter = "All", ComeFilter = "Would come", BetterFilter = "Better than yours", StarFilter = "★ Shortlist";

    [ObservableProperty] private StaffRole _searchRole;
    [ObservableProperty] private string _searchFilter = AllFilter;
    [ObservableProperty] private List<RoleCard> _roleCards = new();
    [ObservableProperty] private List<DrawnPill> _searchPills = new();
    [ObservableProperty] private string _searchTitle = "";
    [ObservableProperty] private string _searchCount = "";
    [ObservableProperty] private string _searchLine = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasHire)), NotifyPropertyChangedFor(nameof(HireEdge))] private HirePanel? _hirePanel;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasEmptyNote))] private string _emptyNote = "";
    /// <summary>Run 459: the offer strip for the interviewed candidate (null until he has named his terms, or once hired).</summary>
    [ObservableProperty] private StaffTalkViewModel? _searchTalk;
    public bool HasEmptyNote => EmptyNote.Length > 0;
    public bool HasHire => HirePanel != null;
    public IBrush? HireEdge => HirePanel?.Edge;
    public string KeyHead => StaffCards.KeyName(SearchRole)[..3].ToUpperInvariant();

    /// <summary>You (or a "Find one" button) chose the post; until then the page opens on the one that needs you most.</summary>
    private bool _rolePicked;
    /// <summary>The candidate you clicked: a filter may hide him, and he comes back with the list.</summary>
    private Staff? _wanted;
    /// <summary>Who has told you his terms (an interview is free and stays answered).</summary>
    private readonly HashSet<int> _interviewed = new();
    /// <summary>The man just hired and the one he replaced: the panel and the card keep showing them until you press something else.</summary>
    private (Staff Him, Staff? Before, DateOnly Day)? _hired;

    [RelayCommand] private void PickCandidate(StaffRow row) => PickMarket(row);
    public void PickMarket(StaffRow row) { _hired = null; _rolePicked = true; _wanted = row.Staff; SelectedMarket = row; FillRoleCards(); FillHire(); }
    [RelayCommand] private void Star(StaffRow row) => ToggleShortlist(row);

    /// <summary>A post's card: its whole market, never a leftover shortlist view.</summary>
    public void SetRole(StaffRole role)
    {
        _rolePicked = true; _hired = null; _wanted = null;
        SearchRole = role; SearchFilter = AllFilter;
        SelectedMarket = null;
        FillMarket();
    }

    /// <summary>"Find one" and "Find better" on the Overview.</summary>
    public void FindFor(StaffRole role) { Tab = SearchTab; SetRole(role); }

    public void SetFilter(string filter) { _rolePicked = true; SearchFilter = filter; FillMarket(); }

    /// <summary>The star in a row adds him to your shortlist or takes him off it (saved with the career).</summary>
    public void ToggleShortlist(StaffRow row)
    {
        row.Shortlisted = Session.ToggleShortlist(row.Staff);
        if (SearchFilter == StarFilter && !row.Shortlisted) FillMarket(); else FillSearchPills();
    }

    private void FillMarket()
    {
        if (!_rolePicked) SearchRole = NeedsYouMost();
        var keep = SelectedMarket?.Staff;
        var mine = Session.HumanTeam.Staff.FirstOrDefault(x => x.Role == SearchRole);
        var starred = Session.League.StaffShortlist.ToHashSet();
        Market.Clear();
        foreach (var st in Session.League.FreeStaff.Where(x => x.Role == SearchRole).OrderByDescending(x => x.KeyAttribute))
        {
            bool comes = Session.Interview(st).Willing;
            if (SearchFilter == ComeFilter && !comes || SearchFilter == BetterFilter && st.KeyAttribute <= (mine?.KeyAttribute ?? 0) || SearchFilter == StarFilter && !starred.Contains(st.Id)) continue;
            Market.Add(WithPast(new StaffRow { Staff = st, College = Session.CollegeWords, Age = st.Age(Session.Today), Pay = Session.StaffPayFor(st), StyleText = Session.StyleHere(st),
                                               Yours = mine?.KeyAttribute, Comes = comes, Shortlisted = starred.Contains(st.Id) }));
        }
        if (_hired is { } h && (h.Day != Session.Today || !Session.HumanTeam.Staff.Contains(h.Him))) _hired = null;
        var again = Market.FirstOrDefault(r => r.Staff == _wanted) ?? Market.FirstOrDefault(r => r.Staff == keep);
        SelectedMarket = again ?? (_hired == null ? Market.FirstOrDefault() : null);
        string role = Staff.RoleName(SearchRole, Session.CollegeWords);
        SearchTitle = $"{role} candidates";
        SearchCount = $"{Market.Count} found";
        EmptyNote = Market.Count > 0 ? "" : SearchFilter switch
        {
            ComeFilter => "Nobody here would come right now. Win more, or grow your reputation.",
            BetterFilter => "Nobody on the market is better than the man you have.",
            StarFilter => $"Nobody here is on your shortlist. Press ☆ to add a candidate.",
            _ => "Nobody on the market. Candidates appear as clubs change staff.",
        };
        OnPropertyChanged(nameof(KeyHead));
        FillSearchPills();
        FillRoleCards();
        FillHire();
    }

    /// <summary>Run 613: a post whose rating changes nothing in your career: the scout (scouting was removed), and the development coach where
    /// your staff don't change growth.</summary>
    private bool RatingIdle(StaffRole role) => role == StaffRole.Scout || role == StaffRole.DevelopmentCoach && !StaffTrainsHere;

    /// <summary>Run 367's rule for a weak post (#1645), read by the Overview and by Staff search: a Weak or Poor rating, or the bottom quarter
    /// of the NBA. Null for an empty post, a strong one, or one whose rating changes nothing here; the lowest score is the weak spot.</summary>
    private double? WeakScore(StaffRole role)
    {
        var t = Session.HumanTeam;
        int v = StaffRanks.KeyOf(t, role);
        if (v == 0 || RatingIdle(role)) return null;
        var rank = Session.InNabl ? StaffRanks.Post(t, Session.League.Teams, role) : null;
        // K72 (run 501): where the assistant's job is the game plan (outside the NBA and college), his row reads his Coaching as the
        // plan's words (CoachAi.CoachingWord), and under 12 that's "patchy, often misreads": a weak spot, not "No weak spot".
        int line = role == StaffRole.AssistantCoach && !StaffTrainsHere ? AssistantPlanLine : 10;
        if (v >= line && !(rank is { } r && r.Rank > r.Of * 0.75)) return null;
        return rank is { } k ? -k.Rank : v;
    }

    /// <summary>K72: the Coaching at which an assistant's game plans stop being "patchy" (<see cref="Hardwood.Core.Engine.CoachAi.CoachingWord"/>).</summary>
    public const int AssistantPlanLine = 12;

    private StaffRole? WeakSpot() => Enum.GetValues<StaffRole>().Where(r => WeakScore(r) != null).OrderBy(r => WeakScore(r)).Cast<StaffRole?>().FirstOrDefault();

    /// <summary>The post to open on: an empty one, else the weak spot, else the lowest key rating.</summary>
    private StaffRole NeedsYouMost()
    {
        var posts = Enum.GetValues<StaffRole>().OrderBy(r => RatingIdle(r) ? 1 : 0).ThenBy(r => StaffRanks.KeyOf(Session.HumanTeam, r)).ToList();
        return StaffRanks.KeyOf(Session.HumanTeam, posts[0]) == 0 ? posts[0] : WeakSpot() ?? posts[0];
    }

    private void FillSearchPills()
    {
        int listed = Session.League.FreeStaff.Count(x => x.Role == SearchRole && Session.IsShortlisted(x));
        SearchPills = new[] { AllFilter, ComeFilter, BetterFilter, StarFilter }
            .Where(f => f != BetterFilter || Session.HumanTeam.Staff.Any(x => x.Role == SearchRole) || SearchFilter == f)
            .Select(f => new DrawnPill(f == StarFilter ? $"{f} {listed}" : f, f == SearchFilter, new RelayCommand(() => SetFilter(f)))).ToList();
    }

    private void FillRoleCards()
    {
        var t = Session.HumanTeam; bool college = Session.CollegeWords;
        var cards = new List<RoleCard>(); var empty = new List<StaffRole>(); var weak = WeakSpot();
        foreach (var role in Enum.GetValues<StaffRole>())
        {
            var st = t.Staff.FirstOrDefault(x => x.Role == role);
            int v = st?.KeyAttribute ?? 0;
            bool isNew = st != null && st == _hired?.Him;
            if (st == null) empty.Add(role);
            cards.Add(new(role, Staff.RoleName(role, college).ToUpperInvariant(), st == null ? "Vacant" : isNew ? $"{st.Name} (new)" : st.Name, v,
                "", Drawn.Muted, role == SearchRole, st == null ? VacancyText(role) : $"{StaffCards.KeyName(role)} {v} of 20 · {RatingTiers.Word(v)}", new RelayCommand(() => SetRole(role))));
        }
        RoleCards = cards.Select(c => c.Role == _hired?.Him.Role ? c with { Note = "✓ Hired", NoteFg = Drawn.Green }
            : c.Value == 0 ? c with { Note = "Vacant: no one does this job", NoteFg = Drawn.Red }
            : c.Role == weak ? c with { Note = "Your weak spot", NoteFg = Drawn.Red }
            : c.Value >= 14 ? c with { Note = "Strong", NoteFg = Drawn.Green }
            : c.Value >= 10 ? c with { Note = "Average" } : c with { Note = "Weak", NoteFg = Drawn.Amber }).ToList();
        string Posts() => empty.Count == 1 ? $"The {Staff.RoleWords(empty[0], college)} post is empty." : $"{empty.Count} posts are empty.";
        SearchLine = string.Join(" ", new[]
        {
            weak is { } w ? $"Your weak spot: the {Staff.RoleWords(w, college)} ({StaffCards.KeyName(w)} {StaffRanks.KeyOf(t, w)})." : "",
            empty.Count > 0 ? Posts() : weak == null ? "Every post filled. No weak spot." : "",
        }.Where(x => x.Length > 0));
        OnPropertyChanged(nameof(TabLine));
    }

    private static string KeyMeans(StaffRole r, bool trains) => r switch
    {
        StaffRole.AssistantCoach => trains ? "better practice, and better game plans when he makes them" : "better game plans when he makes them",
        StaffRole.DevelopmentCoach => trains ? "faster growth, the young most of all" : "no effect on growth in this league",
        StaffRole.StrengthCoach => "fewer injuries",
        StaffRole.Physio => "injured players back sooner",
        _ => "no effect in your career",
    };

    /// <summary>The candidate (or the man just hired) against the one in the post.</summary>
    private void FillHire()
    {
        var him = _hired?.Him ?? SelectedMarket?.Staff;
        if (him == null) { HirePanel = null; CanHire = false; SearchTalk = null; return; }
        var s = Session; bool hired = _hired != null, college = s.CollegeWords;
        // Run 459 (review): the post picked in the talks strip decides whose place he takes.
        var post = !hired && SearchTalk?.Staff == him ? SearchTalk.Role : him.Role;
        var yours = hired ? _hired!.Value.Before : s.HumanTeam.Staff.FirstOrDefault(x => x.Role == post);
        var a = hired ? new StaffAnswer(true, him.Salary, him.ContractYears, "") : s.Interview(him);
        bool asked = hired || _interviewed.Contains(him.Id);
        long wage = post != him.Role && !hired ? s.StaffOpening(him, post).Wage : asked && a.Willing ? a.Wage : s.StaffPayFor(him);
        string key = StaffCards.KeyName(post), means = KeyMeans(post, StaffTrainsHere);
        int rate = StaffTalks.Rating(him, post);
        string M(long v) => PlayerViewModel.Money(v);
        var adds = new List<PlanChip>(); var costs = new List<PlanChip>();
        int gap = StaffTalks.Rating(him, post) - (yours?.KeyAttribute ?? 0);
        bool idle = RatingIdle(post);
        if (idle) adds.Add(PlanChip.Plain($"{key} {rate}: {means}"));
        else if (yours == null) adds.Add(PlanChip.Add($"{key} {rate}: {means}"));
        else if (gap > 0) adds.Add(PlanChip.Add($"{gap} {key}: {means}"));
        else if (gap == 0) adds.Add(PlanChip.Plain($"Same {key} as {yours.LastName}"));
        else costs.Add(PlanChip.Cost($"{-gap} {key}: weaker than {yours.LastName}"));
        bool sameStyle = yours?.Style == him.Style;
        string style = $"{him.Style}: {s.StyleHere(him).TrimEnd('.')}";
        if (!sameStyle) adds.Add(s.StyleCounts(him) ? PlanChip.Add(style) : PlanChip.Plain(style));
        if (adds.Count == 0) adds.Add(PlanChip.Plain("Nothing new"));
        if (yours != null && !sameStyle && s.StyleCounts(yours)) costs.Add(PlanChip.Cost($"{yours.LastName}'s style goes ({yours.Style.ToLowerInvariant()}): {yours.StyleText.TrimEnd('.')}"));
        long more = wage - (yours?.Salary ?? 0);
        if (yours == null) costs.Add(PlanChip.Cost($"{M(wage)} a year"));
        else if (more > 0) costs.Add(PlanChip.Cost($"{M(more)} a year more than {yours.LastName}"));
        else if (more < 0) adds.Add(PlanChip.Add($"{M(-more)} a year less than {yours.LastName}"));
        if (yours != null) costs.Add(PlanChip.Cost($"{yours.Name} {(hired ? "was" : "is")} released to make room"));

        CanHire = !hired && asked && a.Willing;
        // Run 459: once he has named his terms, make your own offer (wage, years, post); "Hire on his terms" still takes his.
        SearchTalk = !CanHire || !s.Employed ? null : SearchTalk?.Staff == him ? SearchTalk : new StaffTalkViewModel(s, him, AfterSearchOffer, FillHire);
        string answer = hired ? $"{him.Name} has joined: {M(him.Salary)} a year{(s.InNabl ? $" for {Drawn.Plural(him.ContractYears, "year")}" : "")}." : !a.Willing || asked ? a.Text : "";
        HirePanel = new(Initials(him), him.Name, $"{him.Age(s.Today)} · {(hired ? Staff.RoleName(him.Role, college) : "Out of work")} · {him.Style}",
            yours == null ? "HIM vs NOBODY (VACANT)" : $"HIM vs {yours.Name.ToUpperInvariant()} ({(hired ? "BEFORE" : "YOURS")})",
            StaffCards.Versus(him, yours, StaffTrainsHere), adds, costs, answer,
            hired ? Drawn.B("#15241B") : !a.Willing ? Drawn.B("#2A1616") : Drawn.BlueBg, hired ? Drawn.GreenBar : !a.Willing ? Drawn.RedBar : Drawn.Blue,
            hired ? "✓ Hired" : asked && a.Willing ? "Hire on his terms" : "Interview", !hired && a.Willing && s.Employed,
            hired ? "He starts today." : !a.Willing ? "Greyed out: he won't talk to a club your size yet." : !asked ? "An interview is free: he names his terms."
                : yours == null ? "He fills the empty post." : $"Hiring replaces {yours.Name}.",
            hired ? Drawn.Green : !a.Willing ? Drawn.Red : Drawn.Muted, hired ? Drawn.GreenBar : !a.Willing ? Drawn.B("#5A2A2A") : Drawn.Gold);
    }

    /// <summary>The panel's one button: Interview, then Hire on his terms.</summary>
    [RelayCommand] private void HireStep() { if (CanHire) Hire(); else InterviewCandidate(); }

    /// <summary>Interview the selected candidate: will he come, and for what (roadmap 12).</summary>
    public void InterviewCandidate()
    {
        if (SelectedMarket == null) return;
        _rolePicked = true; _wanted = SelectedMarket.Staff;
        _interviewed.Add(SelectedMarket.Staff.Id);
        FillHire();
    }

    /// <summary>Run 459: after an offer from the talks strip: a signing reads as "Hire on his terms" does; ended talks re-read the market.</summary>
    private void AfterSearchOffer(StaffReply r, Staff? before)
    {
        if (r.Accepted && SearchTalk?.Staff is { } st && Session.HumanTeam.Staff.Contains(st))
        {
            _rolePicked = true; _hired = (st, before, Session.Today); _wanted = null; SelectedMarket = null; Status = "";
            SearchTalk = null;
            Shell.AfterTick();
        }
        else if (r.WalkedAway) { Status = r.Text; FillHire(); Shell.AfterTick(); }
    }

    public void Hire()
    {
        if (SelectedMarket?.Staff is not { } st || !CanHire) return;
        var before = Session.HumanTeam.Staff.FirstOrDefault(x => x.Role == st.Role);
        string said = Session.HireOnTerms(st);
        _rolePicked = true;
        if (Session.HumanTeam.Staff.Contains(st)) { _hired = (st, before, Session.Today); _wanted = null; SelectedMarket = null; Status = ""; } else Status = said;
        Shell.AfterTick();
    }
}
