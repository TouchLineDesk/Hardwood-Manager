using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>N6 (run 428): one window or tournament of your spell on the Federation view.</summary>
public sealed record FederationRow(string When, string Name, string Result, string Verdict, string Mood, IBrush MoodBrush, string Tip);

/// <summary>N6 (run 428, `danny-queue-428-437-dec14`): the Federation view, the nation's Board: the target, your record, the
/// federation's confidence, what the next window or tournament asks, every event of your spell, and the sack when it came.</summary>
public sealed partial class InternationalViewModel
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowMain))] private bool _showFederation;
    [ObservableProperty] private bool _hasFederation;
    [ObservableProperty] private string _fedTitle = "";
    [ObservableProperty] private string _fedLine = "";
    [ObservableProperty] private IBrush _fedLineBrush = Drawn.Muted;
    [ObservableProperty] private string _fedAsk = "";
    [ObservableProperty] private string _fedRule = "";
    [ObservableProperty] private string _fedButton = "Federation";
    [ObservableProperty] private bool _fedEmpty;
    public ObservableCollection<RecruitTile> FedTiles { get; } = new();
    public ObservableCollection<FederationRow> FedEvents { get; } = new();

    [RelayCommand] private void OpenFederation() { ShowWorld = false; Picking = false; ShowFederation = true; }

    private static IBrush BandBrush(int c) => c >= 70 ? Drawn.Green : c >= 50 ? Drawn.Ink : c >= 30 ? Drawn.Amber : Drawn.Red;
    private static IBrush BandEdge(int c) => c >= 70 ? Drawn.GreenBar : c >= 50 ? Drawn.Line : c >= 30 ? Drawn.GoldLine : Drawn.RedBar;

    private void BuildFederation()
    {
        FedTiles.Clear(); FedEvents.Clear();
        var f = Session.Federation(_teams);
        HasFederation = f != null;
        if (f == null) { ShowFederation = false; FedEmpty = true; FedTitle = FedLine = FedAsk = FedRule = ""; return; }
        bool current = f.Until == null;
        FedButton = current ? "Federation" : "Last national job";
        FedTitle = $"{f.Name} federation";
        (FedLine, FedLineBrush) = f.Sacked ? ($"Sacked on {D(f.Until!.Value)}.", Drawn.Red)
            : !current ? ($"You stepped down on {D(f.Until!.Value)}.", Drawn.Muted)
            : ($"Head coach since {D(f.Since)} · {f.Band.ToLowerInvariant()}.", BandBrush(f.Confidence));
        FedAsk = f.Ask;
        FedRule = f.SackRule;

        FedTiles.Add(new("CONFIDENCE", $"{f.Confidence}", BandBrush(f.Confidence), f.Sacked ? "the federation ended it" : f.Band, BandEdge(f.Confidence),
            $"{GameSession.FederationStart} when you were hired; windows move it 2 a win and 2 a loss (8 at most), tournaments by the verdict "
            + "(delighted +20, pleased +12, satisfied +3, disappointed −15; a sack −40, and 20 at most after it). An Olympic qualifier isn't judged. It's the federation's mood: only a tournament's own result can end the job."));
        FedTiles.Add(new("YOUR RECORD", f.Record, Drawn.Ink, f.Events.Count == 0 ? "no games yet" : $"{Drawn.Plural(f.Events.Count(e => !e.Tournament), "window")} · {Drawn.Plural(f.Events.Count(e => e.Tournament), "tournament")}",
            Drawn.Line, "Every qualifier and tournament game your nation played while you were its head coach"));
        FedTiles.Add(new("WORLD RANK", f.Rank > 0 ? $"#{f.Rank}" : "–", Drawn.Ink, "the seed the federation judges by", Drawn.Line,
            "A tournament's target is your seed: your place in its field by world rank"));
        FedTiles.Add(new("NEXT", current && f.Next != "" ? f.Next : "–", Drawn.Ink,
            current && f.NextDay is { } d ? (d.Year == Session.Today.Year ? D(d) : d.ToString("MMM yyyy", Inv)) : current ? "nothing drawn yet" : "no job",
            current && f.Next != "" ? Drawn.GoldLine : Drawn.Line, f.Ask));

        foreach (var e in Enumerable.Reverse(f.Events))
            FedEvents.Add(new(e.End.ToString("MMM yyyy", Inv), e.Name, e.Result, e.Tournament ? e.Verdict : "",
                e.Mood > 0 ? $"+{e.Mood}" : e.Mood.ToString(Inv), e.Mood > 0 ? Drawn.Green : e.Mood < 0 ? Drawn.Red : Drawn.Muted,
                e.Tournament ? $"The federation is {e.Verdict}" : "A window moves the federation's mood, never the job"));
        FedEmpty = FedEvents.Count == 0;
    }
}
