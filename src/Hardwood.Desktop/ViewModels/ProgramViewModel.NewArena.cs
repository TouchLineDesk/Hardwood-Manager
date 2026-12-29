using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 575: a line of the new arena's card: a label and what it comes to, green or amber when it says how something stands.</summary>
public sealed record ArenaFact(string Label, string Value, IBrush Fg);

/// <summary>
/// Run 575 (Danny, `danny-college-arena-dec24`): the brand-new arena's card on the Program page. What building one gives and what staying gives, side by side, what it costs, and whether it is smart now and why; then the saving, the
/// building and the opening. Every number is a rule of <see cref="NewArena"/>.
/// </summary>
public sealed partial class ProgramViewModel
{
    [ObservableProperty] private bool _showArena;
    [ObservableProperty] private string _arenaTag = "";
    [ObservableProperty] private IBrush _arenaTagBg = RecruitingViewModel.ChipGreyBg;
    [ObservableProperty] private IBrush _arenaTagFg = RecruitingViewModel.Grey;
    [ObservableProperty] private string _arenaStatus = "";
    [ObservableProperty] private string _arenaWhy = "";
    [ObservableProperty] private bool _arenaHasBar;
    [ObservableProperty] private double _arenaBar;
    [ObservableProperty] private IReadOnlyList<ArenaFact> _arenaNeeds = Array.Empty<ArenaFact>();
    [ObservableProperty] private IReadOnlyList<ArenaFact> _arenaBuild = Array.Empty<ArenaFact>();
    [ObservableProperty] private IReadOnlyList<ArenaFact> _arenaStay = Array.Empty<ArenaFact>();
    [ObservableProperty] private string _arenaGo = "";
    [ObservableProperty] private bool _arenaCanGo;
    [ObservableProperty] private string _arenaGoWhy = "";
    [ObservableProperty] private bool _arenaCanStop;
    /// <summary>"Break ground" was pressed once: the second press does it.</summary>
    [ObservableProperty] private bool _arenaSure;
    [ObservableProperty] private string _arenaReply = "";
    public bool HasArenaGo => ArenaGo.Length > 0;
    public bool HasArenaWhy => ArenaWhy.Length > 0;
    public bool HasArenaNeeds => ArenaNeeds.Count > 0;
    public bool HasArenaChoice => ArenaBuild.Count > 0;
    public bool HasArenaReply => ArenaReply.Length > 0;
    public IBrush ArenaGoBg => ArenaCanGo ? SquadHeaderModel.Gold : Track;
    public IBrush ArenaGoFg => ArenaCanGo ? RecruitingViewModel.GoldInk : RecruitingViewModel.Grey;
    partial void OnArenaGoChanged(string value) => OnPropertyChanged(nameof(HasArenaGo));
    partial void OnArenaWhyChanged(string value) => OnPropertyChanged(nameof(HasArenaWhy));
    partial void OnArenaNeedsChanged(IReadOnlyList<ArenaFact> value) => OnPropertyChanged(nameof(HasArenaNeeds));
    partial void OnArenaBuildChanged(IReadOnlyList<ArenaFact> value) => OnPropertyChanged(nameof(HasArenaChoice));
    partial void OnArenaReplyChanged(string value) => OnPropertyChanged(nameof(HasArenaReply));
    partial void OnArenaCanGoChanged(bool value) { OnPropertyChanged(nameof(ArenaGoBg)); OnPropertyChanged(nameof(ArenaGoFg)); ArenaNextCommand.NotifyCanExecuteChanged(); }

    private (DateOnly, int) _arenaSeen; private bool _arming;
    private static string Seats(int v) => v.ToString("N0", CultureInfo.InvariantCulture);
    private static string M(long v) => ProgramBuilding.Money(v);

    private void Tag(string text, string mood) => (ArenaTag, ArenaTagBg, ArenaTagFg) = (text,
        mood switch { "good" => RecruitingViewModel.ChipGreenBg, "ok" => RecruitingViewModel.ChipAmberBg, "poor" => RecruitingViewModel.ChipRedBg, _ => RecruitingViewModel.ChipGreyBg },
        mood switch { "good" => SquadHeaderModel.SoftGreen, "ok" => SquadHeaderModel.SoftAmber, "poor" => SquadHeaderModel.SoftRed, _ => RecruitingViewModel.Grey });

    private void RefreshArena(CollegeWorld c, Team t)
    {
        var b = t.Money.Program; var a = b.NewArena; int level = t.Money.Facilities.Arena.Level;
        if (!_arming) ArenaSure = false;   // looked away since: the first press asks again
        ShowArena = a != null || level >= NewArena.NeedLevel;
        ArenaNeeds = ArenaBuild = ArenaStay = Array.Empty<ArenaFact>(); (ArenaStatus, ArenaWhy, ArenaGo, ArenaGoWhy) = ("", "", "", ""); ArenaHasBar = ArenaCanGo = ArenaCanStop = false;
        if (!ShowArena) return;
        if (a is not { Stage: ArenaStage.Saving }) ArenaSure = false;
        if (_arenaSeen != (Session.Today, t.Id)) { ArenaSure = false; ArenaReply = ""; _arenaSeen = (Session.Today, t.Id); }   // yesterday's answer is old news
        int opens = NewArena.OpensBy(c, t, Session.NextProgramSummer); long gift = ProgramBuilding.Gift(c.Prestige.GetValueOrDefault(t.Id, 50), b.Boosters);
        if (a is { Stage: ArenaStage.Open })
        {
            Tag("OPEN", "good");
            ArenaStatus = $"{CollegeWorld.ArenaInWords(t) ?? $"{t.City} Arena"}: {Seats(t.ArenaCapacity)} seats, open since {a.Opened?.Year}.";
            ArenaWhy = c.Season.Year <= a.FirstSeason ? $"+{NewArena.Appeal + NewArena.OpeningAppeal:0} recruit appeal in its first season, +{NewArena.Appeal:0} after that." : $"+{NewArena.Appeal:0} recruit appeal for good.";
            return;
        }
        if (a is { Stage: ArenaStage.Building })
        {
            Tag("BEING BUILT", "ok"); ArenaHasBar = true; ArenaBar = 100.0 * a.Paid / NewArena.Payments; bool covered = b.Fund + gift >= NewArena.Payment, angry = b.Boosters < NewArena.Sour;
            ArenaStatus = $"{a.Paid} of {NewArena.Payments} payments made. {Seats(a.Seats)} seats, opening about {opens} at today's gifts" + (a.Slipped > 0 ? $" ({a.Slipped} {(a.Slipped == 1 ? "summer" : "summers")} lost so far)." : ".");
            ArenaWhy = $"Next summer's payment is {M(NewArena.Payment)}. The fund has {M(b.Fund)} and the boosters should give about {M(gift)}. " + (angry ? "But they are angry: if they still are by then, the work stops for a year." : covered ? "That is enough." : "That is not enough: the opening would slip a year.");
            return;
        }
        // The choice, before anything is built: what each side gives.
        var (now, first, settled) = NewArena.HomeCourt(c, t); double fill = c.CampusFill(t, 0); int seats = NewArena.SeatsFor(t.ArenaCapacity), gym = t.Money.Facilities.Practice.Level + (b.Pending == FacilityKind.Practice ? 1 : 0); var plain = RecruitingViewModel.Grey;
        ArenaBuild = new ArenaFact[]
        {
            new("Price", $"{M(NewArena.Price)}, {M(NewArena.Payment)} a summer, three times", plain), new("Opens", $"about {opens}, at today's gifts", plain),
            new("Recruit appeal", $"+{NewArena.Appeal + NewArena.OpeningAppeal:0} in its first season, then +{NewArena.Appeal:0} for good", SquadHeaderModel.SoftGreen),
            new("Seats", seats > t.ArenaCapacity ? $"{Seats(t.ArenaCapacity)} to {Seats(seats)}" : $"{Seats(seats)}, as now", plain),
            new("Home court", $"+{first:0.0} at first, +{settled:0.0} from the third season", first < now ? SquadHeaderModel.SoftAmber : plain),
        };
        ArenaStay = new ArenaFact[]
        {
            new("Home court", $"+{now:0.0}, as loud as ever", plain), new("Ordinary night", $"{fill * 100:0}% full", plain),
            new("The fund", gym < 5 && b.AcademicCenter < Academics.MaxCenter ? "free for the practice gym and the academic center" : gym < 5 ? "free for the practice gym" : b.AcademicCenter < Academics.MaxCenter ? "free for the academic center" : "has nothing else to build", plain),
        };
        var advice = NewArena.Advise(c, t);
        if (a == null)
        {
            var needs = NewArena.Needs(c, t); bool ready = needs.All(n => n.Met);
            if (!ready) ArenaNeeds = needs.Select(n => new ArenaFact(n.What, (n.Met ? "✓ " : "") + n.Now, n.Met ? SquadHeaderModel.SoftGreen : SquadHeaderModel.SoftAmber)).ToList();
            if (ready) Tag(advice.Word.ToUpperInvariant() + " NOW", advice.Word.ToLowerInvariant()); else Tag("NOT YET", "");
            ArenaStatus = ready ? b.Boosters < NewArena.Sour ? "The program has done enough for a brand-new arena, but not with the boosters in this mood." : "The boosters would back a brand-new arena." : "The boosters want to see more before they back one:"; ArenaWhy = ready ? advice.Why : "";
            ArenaGo = "Start saving"; ArenaCanGo = ready; ArenaGoWhy = NewArena.SaveBlocked(c, t) ?? "";
            if (ready) ArenaWhy += " Saving pledges the whole fund. You can stop, and have it back, until ground is broken.";
            return;
        }
        Tag("SAVING", "ok"); ArenaHasBar = true; ArenaBar = Math.Min(100, 100.0 * b.Fund / NewArena.GroundFund); string? no = NewArena.GroundBlocked(t);
        ArenaStatus = b.Fund >= NewArena.GroundFund ? $"The fund holds {M(b.Fund)}: enough to break ground." : $"{M(b.Fund)} of the {M(NewArena.GroundFund)} it takes to break ground."; ArenaCanGo = no == null; ArenaGoWhy = no ?? ""; ArenaCanStop = true;
        ArenaGo = ArenaSure ? "Yes, break ground: no way back" : "Break ground"; ArenaWhy = $"{advice.Word} now. {advice.Why}";
    }

    private bool MayGo() => ArenaCanGo;
    [RelayCommand(CanExecute = nameof(MayGo))]
    private void ArenaNext()
    {
        if (Session.HumanTeam.Money.Program.NewArena == null) { Did(Session.SaveForNewArena(true)); return; }
        if (!ArenaSure) { ArenaSure = true; ArenaReply = ""; _arming = true; Refresh(); _arming = false; return; }
        ArenaSure = false; Did(Session.BreakGroundOnArena());
    }
    [RelayCommand] private void ArenaStop() { ArenaSure = false; Did(Session.SaveForNewArena(false)); }
    private void Did(string line) { Refresh(); ArenaReply = line; Shell.RefreshHeader(); }
}
