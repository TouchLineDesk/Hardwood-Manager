using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>W1 (run 583): one of tonight's NBA games, with its Watch button.</summary>
public sealed record WatchRow(Team Home, Team Away, string Text, string Note, string Button, bool On, string Tip, IRelayCommand Go)
{
    public bool HasNote => Note.Length > 0;
}

/// <summary>W1 (run 583, `claude/danny-watch-mode-dec29.md`): the games of other NBA clubs tonight. On a night off one starts at once; on a night
/// you play it is marked, and comes after your own.</summary>
public sealed partial class ScheduleViewModel
{
    public ObservableCollection<WatchRow> WatchRows { get; } = new();
    [ObservableProperty] private bool _hasWatch;
    [ObservableProperty] private string _watchTitle = "";
    [ObservableProperty] private string _watchNote = "";

    private void FillWatch(GameSession s)
    {
        WatchRows.Clear();
        bool mine = s.HumanPlaysToday;
        foreach (var g in s.GamesToWatch)
        {
            bool on = s.WatchAsked is { } w && w.Home == g.Home && w.Away == g.Away;
            string names = $"{g.Away.FullName} at {g.Home.FullName}";
            WatchRows.Add(new(g.Home, g.Away, $"{g.Away.Abbreviation} at {g.Home.Abbreviation}", g.Note, on ? "Picked" : "Watch", on,
                on ? $"{names}: on after your game. Press again to leave it." : mine ? $"{names}: watch it after your game tonight." : $"{names}: watch it now. The day is played with it.",
                new RelayCommand(() => _ = Shell.WatchTonight(g))));
        }
        HasWatch = WatchRows.Count > 0;
        WatchTitle = $"Tonight in the {Hardwood.Core.Names.Brand.TopShort}";
        WatchNote = mine ? "You play tonight: the one you pick comes after your game." : "Watching one plays the day. The result is the same as without you.";
    }
}
