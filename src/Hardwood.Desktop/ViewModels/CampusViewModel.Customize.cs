using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Visual run V15: one thing to choose about the campus, and its choices.</summary>
public sealed record CampusChoice(string Title, IReadOnlyList<CampusPlace> Items);

/// <summary>
/// Visual run V15 (`danny-campus-extras-dec24`): making the campus his own (the building style, what stands on the green, the time of year and the arena's name), Main Street's card, and the line on a rival's paint or a parade. All of it for show:
/// it goes through <see cref="Hardwood.Core.Season.GameSession.SetCampusLook"/>.
/// </summary>
public sealed partial class CampusViewModel
{
    [ObservableProperty] private bool _customizing;
    [ObservableProperty] private IReadOnlyList<CampusChoice> _choices = Array.Empty<CampusChoice>();
    /// <summary>The name in the box, saved only by the button (or Enter).</summary>
    [ObservableProperty] private string _arenaDraft = "";
    [ObservableProperty] private string _arenaNote = "";
    [ObservableProperty] private bool _hasGivenName;
    public int ArenaNameMax => CampusLook.NameMax;
    /// <summary>Your own campus, as it stands today.</summary>
    public bool CanCustomize => _visit == null && IsOpen && !Past;
    public bool ShowCustomize => Customizing && CanCustomize;
    public bool HasArenaNote => ArenaNote.Length > 0;
    partial void OnArenaNoteChanged(string value) => OnPropertyChanged(nameof(HasArenaNote));
    partial void OnIsOpenChanged(bool value) => TellCustomize();
    private void TellCustomize() { OnPropertyChanged(nameof(CanCustomize)); OnPropertyChanged(nameof(ShowCustomize)); }
    partial void OnCustomizingChanged(bool value) { if (value) { Picked = null; ArenaNote = ""; Naming = false; ArenaDraft = Read?.ArenaName ?? ""; Choose(); SectionDraft = Read?.Look.Section is { Length: > 0 } own ? own : StudentSection.Suggest(Session.HumanTeam); } TellCustomize(); }
    [RelayCommand] private void ToggleCustomize() => Customizing = CanCustomize && !Customizing;

    private void Choose()
    {
        if (!CanCustomize || Read is not { } r) { Choices = Array.Empty<CampusChoice>(); return; }
        var look = r.Look; HasGivenName = look.Arena.Length > 0; ChooseNames(look);
        CampusPlace P(string label, CampusLook to) => new(label, to == look, new RelayCommand(() => Take(to)));
        Choices = new CampusChoice[]
        {
            new("Building style", new[] { P("Brick", look with { Style = CampusStyle.Brick }), P("Stone", look with { Style = CampusStyle.Stone }), P("Modern", look with { Style = CampusStyle.Modern }) }),
            new("On the green", new[] { P("Fountain", look with { Green = CampusGreen.Fountain }), P("Mascot statue", look with { Green = CampusGreen.Statue }), P("Gardens", look with { Green = CampusGreen.Gardens }) }),
            new("Time of year", new[] { P("By the date", look with { Time = null }), P("Spring", look with { Time = CampusTime.Green }), P("Fall", look with { Time = CampusTime.Fall }), P("Winter", look with { Time = CampusTime.Winter }) }),
        };
    }

    private void Take(CampusLook look) { if (!CanCustomize) return; ArenaNote = ""; Session.SetCampusLook(look); bool night = Night; Refresh(); Night = night; Choose(); }

    [RelayCommand]
    private void NameArena()
    {
        if (!CanCustomize || Read is not { } r) return; string name = CampusLook.Clean(ArenaDraft);
        if (name.Length == 0) { ArenaNote = "Type a name first."; return; }
        Take(r.Look with { Arena = name }); ArenaDraft = Read!.ArenaName; ArenaNote = HasGivenName ? $"It is {ArenaDraft} now, on the floor and on the broadcast." : "That is its own name.";
    }
    [RelayCommand] private void OwnArenaName() { if (!CanCustomize || Read is not { } r) return; Take(r.Look with { Arena = "" }); ArenaDraft = Read!.ArenaName; ArenaNote = "Its own name is back."; }

    /// <summary>A rival's paint on the green, or a parade: a sentence after the next home game, or "".</summary>
    private static string LifeLine(CampusRead r)
    {
        string on = r.Look.Green switch { CampusGreen.Statue => "statue", CampusGreen.Gardens => "gardens", _ => "fountain" };
        return (r.Life.Rival is { } t && r.Life.RivalDay is { } d ? $" {t.City} fans have been at the {on} with a paintbrush: the rivalry game is on {d.ToString("dddd", CultureInfo.InvariantCulture)}." : "") + (r.Life.Parade.Length > 0 ? $" There is a parade on Main Street for {r.Life.Parade}." : "");
    }

    /// <summary>Main Street's card: what is open, what has closed, and the rank the next place waits for.</summary>
    private void StreetCard(CampusRead r)
    {
        HasBuild = false; CanBuild = false; CardReason = ""; BuildCommand.NotifyCanExecuteChanged(); CardName = NameOf(Controls.CampusSpot.Street);
        if (r.Street.Count == 0) { CardLevel = "Not kept"; CardText = "This save has no record of the street that day."; Pips = Array.Empty<Avalonia.Media.IBrush>(); return; }
        string List(ShopState s) => string.Join(", ", r.Street.Where(x => x.State == s).Select(x => x.Name)); int open = r.Street.Count(x => x.State == ShopState.Open);
        CardLevel = open == 0 ? "Nothing open" : $"{open} of {r.Street.Count} open"; Pips = r.Street.Select(x => x.State == ShopState.Open ? SquadHeaderModel.Gold : Track).ToList();
        var next = r.Street.FirstOrDefault(x => x.State != ShopState.Open);
        var lines = new List<string>(); if (open > 0) lines.Add($"Open: {List(ShopState.Open)}."); if (List(ShopState.Closed) is { Length: > 0 } shut) lines.Add($"Closed: {shut}.");
        if (Past) lines.Add($"The program was No.\u00A0{r.PrestigeRank} in the country by prestige.");
        else lines.Add(r.PrestigeRank > 0 ? $"The street follows the program's prestige, No.\u00A0{r.PrestigeRank} in the country{(next == null ? "." : next.OpensAt >= r.PrestigeRank ? $": the {next.Name} needs a winning season." : $": the {next.Name} opens at No.\u00A0{next.OpensAt}.")}" : "The street follows the program's prestige."); CardText = string.Join("\n", lines);
    }
}
