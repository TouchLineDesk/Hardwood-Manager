using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>One of your players in the "open to offers" list.</summary>
public sealed record SalePick(Player Player, string Label)
{
    public override string ToString() => Label;
}

/// <summary>A player who is open to offers, and where that stands.</summary>
public sealed record SaleRow(Player Player, string Sub, string Status, IRelayCommand TakeOff);

/// <summary>K78 (run 612): "open to offers" on the Bids for your players tab. You pick a man and see, before you decide, what he's worth,
/// how many clubs could take him today and what he'd make of it.</summary>
public sealed partial class TransactionsViewModel
{
    public ObservableCollection<SaleRow> ForSale { get; } = new();
    public bool HasForSale => ForSale.Count > 0;
    [ObservableProperty] private IReadOnlyList<SalePick> _salePicks = Array.Empty<SalePick>();
    [ObservableProperty] private SalePick? _salePick;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSalePick))] private IReadOnlyList<DrawnFact> _saleFacts = Array.Empty<DrawnFact>();
    public bool HasSalePick => SaleFacts.Count > 0;
    [ObservableProperty] private string _saleText = "";
    [ObservableProperty] private string? _saleBlocked;
    [ObservableProperty] private bool _canOffer;
    private bool _fillingSale;
    partial void OnSalePickChanged(SalePick? value) { if (!_fillingSale) LookAtSale(); }

    /// <summary>Opens the tab with him picked (his own page's button).</summary>
    public void OpenSale(Player p)
    {
        Tab = IncomingTab;
        SalePick = SalePicks.FirstOrDefault(x => x.Player == p);
        SaleAsked = true;
        SaleOpened?.Invoke();
    }
    /// <summary>The view still has to bring the card into view (it may not exist yet when the page is opened).</summary>
    public bool SaleAsked { get; set; }
    public event Action? SaleOpened;

    private void FillSale()
    {
        var s = Session; var kept = SalePick?.Player;
        _fillingSale = true;
        SalePicks = s.HumanTeam.Roster.Where(p => !s.UpForSale(p)).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id)
            .Select(p => new SalePick(p, $"{p.Name} · {p.PrimaryPosition} · {p.CurrentAbility} · {Budgets.Money(p.Contract?.Salary ?? 0)}")).ToList();
        SalePick = SalePicks.FirstOrDefault(x => x.Player == kept);
        _fillingSale = false;
        LookAtSale();
        ForSale.Clear();
        foreach (var man in s.ForSaleNow())
        {
            var p = man;
            ForSale.Add(new SaleRow(p, $"{p.PrimaryPosition} · {p.CurrentAbility} · {Budgets.Money(p.Contract?.Salary ?? 0)} a year", s.SaleStatus(p), new RelayCommand(() => { IncomingReply = Session.TakeOffSale(p); Update(); })));
        }
        OnPropertyChanged(nameof(HasForSale));
    }

    private void LookAtSale()
    {
        var s = Session;
        if (SalePick?.Player is not { } p || !s.HumanTeam.Roster.Contains(p)) { SaleFacts = Array.Empty<DrawnFact>(); SaleText = ""; SaleBlocked = null; CanOffer = false; return; }
        SaleBlocked = s.CannotOffer(p); CanOffer = SaleBlocked == null;
        if (!CanOffer) { SaleFacts = Array.Empty<DrawnFact>(); SaleText = SaleBlocked!; return; }
        var buyers = s.BuyersFor(p); var (mood, says) = s.ViewOnSale(p);
        SaleFacts = new[]
        {
            new DrawnFact("YOUR VALUE ON HIM", Budgets.Money(s.ValueOf(p, s.MySalaryScale)), Drawn.Ink),
            new DrawnFact("CLUBS THAT WOULD BID TODAY", buyers.Clubs.ToString(), buyers.Clubs > 0 ? Drawn.Green : Drawn.Red),
            new DrawnFact("HIS MOOD WHILE HE'S UP", mood == 0 ? "No change" : $"{mood:+0;−0}", mood < 0 ? Drawn.Amber : Drawn.Green),
        };
        SaleText = string.Join(" ", new[] { says, s.WhyNobodyBids(p, buyers), s.OffersStart(p) ?? "", s.SaleBlocked() ?? "" }.Where(x => x.Length > 0));
    }

    [RelayCommand]
    private void OfferHim()
    {
        if (SalePick?.Player is not { } p || !CanOffer) return;
        IncomingReply = Session.OfferForSale(p);
        SalePick = null;
        Update();
        Shell.RefreshHeader();
    }
}
