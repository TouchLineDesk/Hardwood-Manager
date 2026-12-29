using System.Globalization;
using Hardwood.Core.College;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 575: the brand-new arena on the Campus page: the building site's card while it goes up, the old gym's once it is open. The plan itself is on the Program page's Overview (<see cref="ProgramViewModel"/>).</summary>
public sealed partial class CampusViewModel
{
    private static string SiteName(CampusRead r) => r.NewOpen ? "The old gym" : "New arena";

    /// <summary>"The new arena is going up. It opens in 2034." or "".</summary>
    private string SiteLine(CampusRead r) => _visit == null && r.NewArena > 0 && !r.NewOpen ? $"The new arena is going up. It opens in {NewArena.OpensBy(Session.World.College!, Session.HumanTeam, Session.NextProgramSummer)} if every summer is paid for." : "";

    private void SiteCard(CampusRead r)
    {
        HasBuild = false; CanBuild = false; CardReason = ""; BuildCommand.NotifyCanExecuteChanged(); string N(int v) => v.ToString("N0", CultureInfo.InvariantCulture);
        if (r.NewOpen) { CardName = r.OldName; CardLevel = "The old gym"; CardText = $"{N(r.OldSeats)} seats. The team played here until the new arena opened."; Pips = Array.Empty<Avalonia.Media.IBrush>(); return; }
        var a = r.Program.Money.Program.NewArena; int paid = Past ? 0 : a?.Paid ?? 0;
        CardName = "New arena"; CardLevel = "Being built"; CardText = $"It will have {N(r.NewSeats)} seats." + (Past || _visit != null ? "" : $" {paid} of {NewArena.Payments} payments made. The plan is on the Overview tab.");
        Pips = Past ? Array.Empty<Avalonia.Media.IBrush>() : Enumerable.Range(0, NewArena.Payments).Select(i => i < paid ? SquadHeaderModel.Gold : Track).ToList();
    }
}
