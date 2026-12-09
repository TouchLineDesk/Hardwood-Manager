using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

public partial class StandingsView : UserControl
{
    /// <summary>Below this width the two tables stack, so every column (and the team names) fits.</summary>
    public const double SideBySideWidth = 1060;
    private bool? _sideBySide;
    /// <summary>Below this width the East and West division cards stack (Leagues).</summary>
    public const double CardsSideBySideWidth = 820;

    /// <summary>Run 383 (H377): the pro table's columns. Below <see cref="FullTableWidth"/> it drops PCT, HOME, AWAY, STRK, PPG and OPP (the layout gate: "Minnesota Timberwolves" needs about 200 px)
    /// and the team column takes what's left, so at 1280 px and 130% the table fits its column instead of scrolling sideways.</summary>
    public const string HeadWide = "44,240,40,40,54,48,58,58,114,52,54,54,60,150", RowWide = "4,40,240,40,40,54,48,58,58,114,52,54,54,60,150";
    public const string HeadNarrow = "44,*,40,40,0,48,0,0,106,0,0,0,60,124", RowNarrow = "4,40,*,40,40,0,48,0,0,106,0,0,0,60,124";
    public static readonly double FullTableWidth = Controls.TableFold.Sum(HeadWide);
    /// <summary>The narrow table's least width: its fixed columns plus 150 px for the team.</summary>
    public static readonly double NarrowTableWidth = Controls.TableFold.Sum(HeadNarrow, 150);
    /// <summary>Below this width the league chips use short names (H272).</summary>
    public const double ChipsFullWidth = 900;

    public StandingsView()
    {
        InitializeComponent();
        Tables.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Arrange(Tables.Bounds.Width); };
        StTable.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Fold(StTable.Bounds.Width); };
    }

    private void Fold(double width)
    {
        if (width <= 0) return;
        bool narrow = width - 2 < FullTableWidth;   // the card's 1 px border each side
        if (Controls.TableFold.GetFolded(StTable) != narrow)
        {
            Controls.TableFold.SetFolded(StTable, narrow);
            StTable.Classes.Set("folded", narrow);
            StTableBody.MinWidth = narrow ? NarrowTableWidth : FullTableWidth;
            // A star column measured inside a sideways ScrollViewer gets no width (infinite room), so the folded table is
            // measured at the column's width.
            StTableScroll.HorizontalScrollBarVisibility = narrow ? Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled : Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        }
        if (DataContext is ViewModels.StandingsViewModel vm) vm.Compact = width < ChipsFullWidth;
    }

    private void Arrange(double width)
    {
        bool side = width >= SideBySideWidth;
        if (_sideBySide == side) return;
        _sideBySide = side;
        Tables.ColumnDefinitions = side ? new ColumnDefinitions("*,*") : new ColumnDefinitions("*");
        Tables.RowDefinitions = side ? new RowDefinitions("Auto") : new RowDefinitions("Auto,Auto");
        Grid.SetColumn(RightTable, side ? 1 : 0);
        Grid.SetRow(RightTable, side ? 0 : 1);
        LeftTable.Margin = side ? new Thickness(0, 0, 8, 12) : new Thickness(0, 0, 0, 12);
    }
}
