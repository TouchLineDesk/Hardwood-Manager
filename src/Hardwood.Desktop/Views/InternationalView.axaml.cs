using Avalonia.Controls;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class InternationalView : UserControl
{
    public InternationalView()
    {
        InitializeComponent();
        // When the columns stack, the gold button goes above them: it would be far below the fold.
        MainSplit.SizeChanged += (_, _) => PlaceButton();
        DataContextChanged += (_, _) => { if (DataContext is InternationalViewModel vm) vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(vm.CoachingNation)) PlaceButton(); }; PlaceButton(); };
        // A table inside a sideways ScrollViewer needs a width.
        PickWide.SizeChanged += (_, e) => PickTable.Width = Math.Max(PickColumns.MinTable, e.NewSize.Width);
        // The list takes the height the tiles, filters and buttons leave, so Confirm stays in sight.
        PickScroll.SizeChanged += (_, _) => FitList();
        PickTop.SizeChanged += (_, _) => FitList();
        PickBar.SizeChanged += (_, _) => FitList();
    }

    private void PlaceButton()
    {
        bool coach = DataContext is InternationalViewModel { CoachingNation: true }, stacked = MainSplit.Bounds.Width > 0 && MainSplit.Bounds.Width < MainSplit.StackBelow;
        PickTwelveTop.IsVisible = coach && stacked;
        PickTwelveButton.IsVisible = coach && !stacked;
    }

    private void FitList() => PickList.Height = Math.Max(260, Math.Floor(PickScroll.Bounds.Height - PickTop.Bounds.Height - PickBar.Bounds.Height - 104));
}
