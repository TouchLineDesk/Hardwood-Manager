using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// Run 459 (`danny-choices-dec16`, STAFF CONTRACT TALKS): the offer strip for a staff candidate (Staff search) or one of yours
/// whose deal ends this summer (Overview): a wage stepper, the years (where staff deals run out) and, for a candidate, the post.
/// His live ask follows what you set; Make offer sends it through <see cref="GameSession.OfferStaff"/>.
/// </summary>
public sealed partial class StaffTalkViewModel : ObservableObject
{
    private readonly GameSession _s;
    private readonly Action<StaffReply, Staff?> _after;
    public Staff Staff { get; }
    public bool Renewal { get; }

    [ObservableProperty] private decimal? _wage;
    [ObservableProperty] private int _years;
    [ObservableProperty] private StaffRole _role;
    [ObservableProperty] private IReadOnlyList<DrawnPill> _yearPicks = Array.Empty<DrawnPill>();
    [ObservableProperty] private IReadOnlyList<DrawnPill> _rolePicks = Array.Empty<DrawnPill>();
    [ObservableProperty] private string _askLine = "";
    [ObservableProperty] private string _roleLine = "";
    [ObservableProperty] private IBrush _roleFg = Drawn.Muted;
    [ObservableProperty] private string _acceptText = "";
    [ObservableProperty] private IBrush _acceptFg = Drawn.Green;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasReply))] private string _reply = "";
    [ObservableProperty] private bool _canOffer;
    [ObservableProperty] private string _why = "";
    public bool HasReply => Reply.Length > 0;
    public bool ShowYears => _s.StaffYearsMatter;
    public bool ShowRoles => !Renewal;
    public string Title => Renewal ? "NEW DEAL" : "YOUR OFFER";
    public decimal WageStep => 0.01m;
    private decimal BigStep => 0.05m;

    private readonly Action? _roleChanged;

    public StaffTalkViewModel(GameSession s, Staff st, Action<StaffReply, Staff?> after, Action? roleChanged = null)
    {
        _s = s; _after = after; _roleChanged = roleChanged; Staff = st; Renewal = s.IsMyStaff(st);
        var open = s.StaffOpening(st);
        _role = st.Role; _years = open.Years;
        _wage = Math.Round(s.StaffAskNow(st, open.Years, st.Role) / 1_000_000m, 2);
        Draw();
    }

    partial void OnWageChanged(decimal? value) => Draw();
    partial void OnYearsChanged(int value) => Draw();
    partial void OnRoleChanged(StaffRole value)
    {
        // A new post has its own going rate: the box follows his ask for it.
        Wage = Math.Round(_s.StaffAskNow(Staff, Years, value) / 1_000_000m, 2);
        Draw();
        _roleChanged?.Invoke();   // the hire panel compares him with the man in this post
    }

    [RelayCommand] private void WageDown() => Wage = Math.Max(0.01m, (Wage ?? 0) - BigStep);
    [RelayCommand] private void WageUp() => Wage = (Wage ?? 0) + BigStep;

    public long WageDollars => (long)Math.Round((Wage ?? 0) * 1_000_000m / 1_000m) * 1_000;

    private void Draw()
    {
        bool college = _s.CollegeWords;
        var open = _s.StaffOpening(Staff, Role);
        YearPicks = Enumerable.Range(1, 5).Select(n => new DrawnPill(n.ToString(), n == Years, new RelayCommand(() => Years = n), Solid: true,
            Tip: n == open.Years ? "The years he wants" : Math.Abs(n - open.Years) > 1 ? $"He wants {open.Years}, give or take one" : null)).ToList();
        RolePicks = Enum.GetValues<StaffRole>().Select(r => new DrawnPill(Staff.RoleName(r, college) + (r == Staff.Role ? " (his)" : ""), r == Role,
            new RelayCommand(() => Role = r), Solid: true, Tip: $"{Hardwood.Desktop.ViewModels.StaffCards.KeyName(r)} {StaffTalks.Rating(Staff, r)}")).ToList();
        string? roleNo = Renewal ? null : StaffTalks.RoleRefusal(Staff, Role, college);
        double prem = Renewal ? 0 : StaffTalks.Premium(Staff, Role);
        RoleLine = roleNo ?? (Role == Staff.Role ? "" : prem == 0 ? $"A promotion for him: no premium. {StaffCards.KeyName(Role)} {StaffTalks.Rating(Staff, Role)}."
            : $"{(prem >= StaffTalks.StepDown ? "A step down" : "A step across")}: +{prem * 100:0}% on his pay for the post. {StaffCards.KeyName(Role)} {StaffTalks.Rating(Staff, Role)}.");
        RoleFg = roleNo != null ? Drawn.Red : Drawn.Muted;
        bool yearsOk = StaffTalks.YearsOk(open.Years, Years, ShowYears);
        long ask = _s.StaffAskNow(Staff, yearsOk ? Years : open.Years, Role);
        int round = _s.StaffTalkRound(Staff);
        AskLine = $"He asks {Hardwood.Core.Season.Budgets.Wage(ask)}" + (ShowYears ? $" × {(yearsOk ? Years : open.Years)}" : " a year") + (round > 0 ? $" · round {round + 1} of {StaffTalks.Patience + 1}" : "");
        long wage = WageDollars;
        string? cannot = _s.StaffCannotTalk(Staff);
        if (cannot != null) { AcceptText = cannot; AcceptFg = Drawn.Red; }
        else if (roleNo != null) { AcceptText = "Not in that post"; AcceptFg = Drawn.Red; }
        else if (!yearsOk) { AcceptText = $"No: he wants {open.Years} year{(open.Years == 1 ? "" : "s")}, give or take one"; AcceptFg = Drawn.Red; }
        else if (wage >= ask * 0.98) { AcceptText = "Yes, he'd sign"; AcceptFg = Drawn.Green; }
        else if (wage >= ask * 0.8) { AcceptText = "Close: he'd counter"; AcceptFg = Drawn.Amber; }
        else { AcceptText = round + 1 >= StaffTalks.Patience ? "Well short: he may end the talks" : "Well short: he'd counter"; AcceptFg = Drawn.Red; }
        CanOffer = cannot == null && roleNo == null && wage > 0;
        Why = cannot ?? roleNo ?? (wage <= 0 ? "Type a wage first." : "");
        OnPropertyChanged(nameof(ShowYears));
    }

    [RelayCommand]
    private void Offer()
    {
        if (!CanOffer) return;
        // The man in the post he'd fill (he goes if a candidate signs), read before the offer changes the staff.
        var before = Renewal ? null : _s.HumanTeam.Staff.FirstOrDefault(x => x.Role == Role && x != Staff);
        var r = _s.OfferStaff(Staff, WageDollars, Years, Role);
        Reply = r.Text;
        if (!r.Accepted && !r.WalkedAway && r.CostsRound) { Years = r.Years; Wage = Math.Round(r.Ask / 1_000_000m, 2); }
        Draw();
        _after(r, before);
    }
}
