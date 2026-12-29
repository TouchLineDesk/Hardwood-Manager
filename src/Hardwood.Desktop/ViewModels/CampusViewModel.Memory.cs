using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Visual run V16: one man on the Hall of Fame's or the plaque walk's card. A player still in the game opens his profile; a coach, or a man who has left the game, is a name.</summary>
public sealed record CampusMember(string Name, string Line, Player? Who) { public bool HasLink => Who != null; public bool NoLink => Who == null; }

/// <summary>
/// Visual run V16 (`danny-campus-extras-dec24`, 3 and 5): the Hall of Fame's card and the plaque walk's, and the names a coach can give: the court and the practice gym after a member of the Hall or a coach of ten seasons, and the student section with
/// its tradition. All for show (<see cref="Hardwood.Core.Season.GameSession.SetCampusLook"/>).
/// </summary>
public sealed partial class CampusViewModel
{
    /// <summary>The most names a card lists.</summary>
    public const int MembersMost = 6;
    [ObservableProperty] private IReadOnlyList<CampusMember> _members = Array.Empty<CampusMember>();
    [ObservableProperty] private string _membersMore = "";
    public bool HasMembers => Members.Count > 0;
    public bool HasMembersMore => MembersMore.Length > 0;
    public bool HasPips => Pips.Count > 0;
    partial void OnMembersChanged(IReadOnlyList<CampusMember> value) => OnPropertyChanged(nameof(HasMembers));
    partial void OnMembersMoreChanged(string value) => OnPropertyChanged(nameof(HasMembersMore));
    partial void OnPipsChanged(IReadOnlyList<Avalonia.Media.IBrush> value) => OnPropertyChanged(nameof(HasPips));

    /// <summary>The whole list is on the program's Team page, under Legacy.</summary>
    [RelayCommand] private void AllMembers() { Shell.ShowTeam(_visit ?? Session.HumanTeam); if (Shell.CurrentPage is TeamViewModel t) t.SelectedTab = TeamViewModel.LegacyTab; }
    [ObservableProperty] private bool _showAll;

    private void HallCard(CampusRead r)
    {
        var hall = r.Memory.Hall; Plain(CampusSpot.Hall); CardLevel = hall.Count == 0 ? "Nobody yet" : hall.Count == 1 ? "1 member" : $"{hall.Count} members";
        CardText = hall.Count > 0 ? "" : Past ? "The Hall had no members that day." : "A senior joins on the night of his last national final if his honours, his team's runs and his totals add up. A coach can join when he leaves.";
        Members = hall.Take(MembersMost).Select(h => new CampusMember(h.Name, $"{(h.IsCoach ? "Coach" : h.Pos)}, class of {h.Class}" + (h.Jersey is { } n ? $", No.\u00A0{n} retired" : ""), h.IsCoach ? null : Session.AnyPlayer(h.PlayerId))).ToList();
        MembersMore = hall.Count > MembersMost ? $"And {hall.Count - MembersMost} more." : ""; ShowAll = hall.Count > 0;
    }

    private void WalkCard(CampusRead r)
    {
        var (walk, before) = (r.Memory.Walk, r.Memory.Before); Plain(CampusSpot.Walk); int top = walk.Count(p => p.Top); string league = Hardwood.Core.Names.Brand.TopShort; bool one = walk.Count == 1;
        CardLevel = walk.Count == 0 ? "No plaques yet" : one ? "1 plaque" : $"{walk.Count} plaques";
        var lines = new List<string>(); string there = $"{(top == 0 ? "none" : $"{top}")} in the {league} now.";
        if (walk.Count == 0) lines.Add(Past ? "Nobody had left for the pros yet." : _visit == null ? "A stone goes in for every graduate of yours who turns pro." : "No graduate of this career is playing as a pro yet.");
        else if (!Past) lines.Add(_visit == null ? $"{walk.Count} of your graduates turned pro, {there}" : $"{walk.Count} graduate{(one ? "" : "s")} since this career began {(one ? "is" : "are")} playing as {(one ? "a pro" : "pros")}, {there}");
        if (before.Count > 0) lines.Add($"{before.Count} {(before.Count == 1 ? "other" : "others")} from here {(before.Count == 1 ? "is" : "are")} in the {league} now.");
        CardText = string.Join("\n", lines);
        // The men with a plaque first; where there is room, the best of the others. A past day lists them by class.
        CampusMember Man(CampusPlaque p) => new(p.Player.Name, (p.Class == 0 ? "Before this career" : $"Class of {p.Class}") + (p.Now.Length > 0 ? $", {p.Now}" : ""), p.Player);
        Members = (Past ? walk : walk.OrderByDescending(p => p.Top).ThenByDescending(p => p.Player.CurrentAbility).ThenBy(p => p.Player.Id).Concat(before.OrderByDescending(p => p.Player.CurrentAbility).ThenBy(p => p.Player.Id))).Take(MembersMost).Select(Man).ToList();
        MembersMore = walk.Count + before.Count is var all && all > MembersMost ? $"And {all - MembersMost} more." : "";
    }

    /// <summary>A card with nothing to build and no levels.</summary>
    private void Plain(CampusSpot spot) { HasBuild = false; CanBuild = false; CardReason = ""; BuildCommand.NotifyCanExecuteChanged(); CardName = NameOf(spot); Pips = Array.Empty<Avalonia.Media.IBrush>(); }

    // --- the names --------------------------------------------------------------------------------------------------------------------------
    /// <summary>The choices show the names instead of the look.</summary>
    [ObservableProperty] private bool _naming;
    [ObservableProperty] private IReadOnlyList<ViewTab> _customTabs = Array.Empty<ViewTab>();
    public bool Styling => !Naming;
    partial void OnNamingChanged(bool value) { OnPropertyChanged(nameof(Styling)); Tabbed(); }
    private void Tabbed() => CustomTabs = new[] { new ViewTab("Look", !Naming, new RelayCommand(() => Naming = false)), new ViewTab("Names", Naming, new RelayCommand(() => Naming = true)) };

    public const string OwnName = "As it was";
    [ObservableProperty] private IReadOnlyList<string> _honourable = Array.Empty<string>();
    [ObservableProperty] private string? _courtFor;
    [ObservableProperty] private string? _gymFor;
    public bool CanHonour => Honourable.Count > 1;
    partial void OnHonourableChanged(IReadOnlyList<string> value) => OnPropertyChanged(nameof(CanHonour));
    partial void OnCourtForChanged(string? value) { if (!_filling && value != null && Read is { } r) Take(r.Look with { Court = value == OwnName ? "" : value }); }
    partial void OnGymForChanged(string? value) { if (!_filling && value != null && Read is { } r) Take(r.Look with { Gym = value == OwnName ? "" : value }); }
    private bool _filling;   // the boxes are being filled, not chosen from

    [ObservableProperty] private string _sectionDraft = "";
    [ObservableProperty] private bool _hasSection;
    [ObservableProperty] private string _traditionLine = "";
    [ObservableProperty] private IReadOnlyList<CampusPlace> _traditions = Array.Empty<CampusPlace>();
    public int SectionNameMax => StudentSection.NameMax;

    private void ChooseNames(CampusLook look)
    {
        Tabbed(); _filling = true;
        try
        {
            var all = new[] { OwnName }.Concat(CampusMemory.Honourable(Session, Session.HumanTeam)).Concat(new[] { look.Court, look.Gym }.Where(x => x.Length > 0)).Distinct(StringComparer.Ordinal).ToList();
            if (!all.SequenceEqual(Honourable)) Honourable = all; CourtFor = look.Court.Length > 0 ? look.Court : OwnName; GymFor = look.Gym.Length > 0 ? look.Gym : OwnName;
        }
        finally { _filling = false; }
        HasSection = look.Section.Length > 0; TraditionLine = HasSection ? StudentSection.About(look.Tradition) : "";
        Traditions = Enum.GetValues<StudentTradition>().Select(t => new CampusPlace(StudentSection.TitleOf(t), t == look.Tradition, new RelayCommand(() => Take(Read!.Look with { Tradition = t })))).ToList();
    }

    [RelayCommand]
    private void NameSection()
    {
        if (!CanCustomize || Read is not { } r) return; string name = StudentSection.CleanName(SectionDraft);
        if (name.Length == 0) { ArenaNote = "Type a name first."; return; }
        Take(r.Look with { Section = name }); SectionDraft = name; ArenaNote = $"{name} it is. You will hear them at home games.";
    }
    [RelayCommand] private void ForgetSection() { if (!CanCustomize || Read is not { } r) return; Take(r.Look with { Section = "" }); SectionDraft = StudentSection.Suggest(Session.HumanTeam); ArenaNote = "They have no name again."; }
}
