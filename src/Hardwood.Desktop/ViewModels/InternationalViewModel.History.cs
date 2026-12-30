using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 435: one tournament on a nation's history page.</summary>
public sealed record HistoryTourRow(string Year, string Event, string Level, string Placing, string Record, string Medal, IBrush MedalBrush, bool Coached, string Tip);

/// <summary>Run 435: one leader on a nation's history page (caps, points or a legend).</summary>
public sealed record HistoryLeaderRow(string No, Player? Player, string Name, string Years, string Main, string Sub, string Honours, string Tip)
{
    public bool HasPlayer => Player != null;
    public bool NoPlayer => Player == null;
}

/// <summary>N2 (run 585): a nation it has met: the record between them and the last meeting.</summary>
public sealed record HistoryOpponentRow(string Code, string Name, bool Rival, string Record, IBrush RecordBrush, string Last);

/// <summary>Run 435: one of your spells on a nation's history page.</summary>
public sealed record HistorySpellRow(string When, string Record, string Note, IBrush NoteBrush);

/// <summary>
/// Run 435 (`danny-queue-428-437-dec14`, the national history page): any nation's story in this career: medals by year, every
/// tournament, the qualifying cycles, caps and all-time leaders (games, points), your record as its coach and its legends.
/// </summary>
public sealed partial class InternationalViewModel
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowMain))] private bool _showHistory;
    [ObservableProperty] private string? _historyCode;
    [ObservableProperty] private string _historyTitle = "";
    [ObservableProperty] private string _historyLine = "";
    [ObservableProperty] private string _historyCycles = "";
    [ObservableProperty] private string _historyNote = "";
    [ObservableProperty] private bool _historyEmpty;
    [ObservableProperty] private bool _hasHistorySpells;
    [ObservableProperty] private bool _hasLegends;
    [ObservableProperty] private string _historyPos = "";
    public ObservableCollection<RecruitTile> HistoryTiles { get; } = new();
    public ObservableCollection<HistoryTourRow> HistoryTours { get; } = new();
    public ObservableCollection<HistoryLeaderRow> HistoryCaps { get; } = new();
    public ObservableCollection<HistoryLeaderRow> HistoryScorers { get; } = new();
    public ObservableCollection<HistoryLeaderRow> HistoryLegends { get; } = new();
    public ObservableCollection<HistorySpellRow> HistorySpells { get; } = new();
    public ObservableCollection<HistoryOpponentRow> HistoryOpponents { get; } = new();
    [ObservableProperty] private bool _hasHistoryOpponents;

    /// <summary>The nations the ‹ › buttons step through: those with any history, your own first.</summary>
    private List<(string Code, string Name)> _historyNations = new();

    /// <summary>Opens the history of your nation, or the nation picked on the World view, or the best-ranked one.</summary>
    [RelayCommand]
    private void OpenHistory()
    {
        string? code = Session.NationalJobState.Code ?? (ShowWorld ? SquadCode : null) ?? Selected?.Code ?? _teams.FirstOrDefault(t => t.Rank > 0)?.Nation.Code;
        OpenHistoryOf(code);
    }

    /// <summary>The World view's "History" button: the nation whose twelve is shown.</summary>
    [RelayCommand] private void OpenSquadHistory() => OpenHistoryOf(SquadCode);

    public void OpenHistoryOf(string? code)
    {
        if (code == null) return;
        HideViews();
        HistoryCode = code;
        ShowHistory = true;
        BuildHistory();
    }

    [RelayCommand] private void HistoryPrev() => StepHistory(-1);
    [RelayCommand] private void HistoryNext() => StepHistory(+1);

    private void StepHistory(int by)
    {
        if (_historyNations.Count == 0 || HistoryCode == null) return;
        int i = _historyNations.FindIndex(n => n.Code == HistoryCode);
        i = i < 0 ? 0 : (i + by + _historyNations.Count) % _historyNations.Count;
        HistoryCode = _historyNations[i].Code;
        BuildHistory();
    }

    private static IBrush MedalBrush(string m) => m switch { "gold" => Drawn.Gold, "silver" => Drawn.Grey, "bronze" => Drawn.B("#C98A5A"), _ => Drawn.Muted };

    private void BuildHistory()
    {
        HistoryTiles.Clear(); HistoryTours.Clear(); HistoryCaps.Clear(); HistoryScorers.Clear(); HistoryLegends.Clear(); HistorySpells.Clear(); HistoryOpponents.Clear();
        if (!ShowHistory || HistoryCode is not { } code) return;
        var s = Session;
        var playing = s.PlayingIds();
        var h = s.NationHistoryOf(code, playing);
        var wanted = h.Caps.Concat(h.Scorers).Concat(h.Legends).Select(x => x.PlayerId).ToHashSet();
        _rowPlayers = s.League.Teams.SelectMany(t => t.Roster).Concat(s.League.FreeAgents).Concat(s.World.Players)
            .Concat(s.World.College?.Players ?? Enumerable.Empty<Player>()).Concat(s.Offseason?.Prospects ?? Enumerable.Empty<Player>())
            .Where(p => wanted.Contains(p.Id)).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        _rowRetired = s.League.Retired.Where(p => wanted.Contains(p.Id)).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());

        // The nations to step through: your own, then every nation with a history, by name.
        var mine = s.NationalJobState.Code;
        _historyNations = s.NationsWithHistory();
        if (_historyNations.All(n => n.Code != code)) _historyNations.Add((code, h.Name));
        if (mine != null && _historyNations.FindIndex(n => n.Code == mine) is var mi and > 0)
        { var m = _historyNations[mi]; _historyNations.RemoveAt(mi); _historyNations.Insert(0, m); }
        int at = _historyNations.FindIndex(n => n.Code == code);
        HistoryPos = $"{at + 1} of {_historyNations.Count}";

        HistoryTitle = $"{h.Name}: national history";
        var rank = _teams.FirstOrDefault(t => t.Nation.Code == code);
        HistoryLine = h.Empty ? "No tournament or qualifying game played yet in this career."
            : $"{Drawn.Plural(h.Tournaments.Count(t => t.Level == "Senior"), "senior tournament")} · {h.Record} in senior games"
              + (rank is { Rank: > 0 } ? $" · world No. {rank.Rank}" : "");
        HistoryEmpty = h.Empty;

        HistoryTiles.Add(new("MEDALS", h.Gold + h.Silver + h.Bronze == 0 ? "–" : $"{h.Gold} · {h.Silver} · {h.Bronze}", h.Gold > 0 ? Drawn.Gold : Drawn.Ink,
            "gold · silver · bronze", h.Gold > 0 ? Drawn.GoldLine : Drawn.Line,
            "Senior medals: World Cups, Olympics and continental championships" + (h.YouthMedals > 0 ? $". Youth and U23 medals: {h.YouthMedals}." : ".")));
        HistoryTiles.Add(new("SENIOR RECORD", h.Empty ? "–" : h.Record, Drawn.Ink,
            $"{Drawn.Plural(h.Cycles.Count, "qualifying cycle")} · {Drawn.Plural(h.Tournaments.Count(t => t.Level == "Senior"), "tournament")}", Drawn.Line,
            "Every senior game: qualifying windows and tournaments (Olympic qualifiers included)"));
        var top = h.Caps.FirstOrDefault();
        HistoryTiles.Add(new("MOST CAPS", top == null ? "–" : (top.Exact ? "" : "≈") + $"{top.Games}", Drawn.Ink, top?.Name ?? "no tournament games yet", Drawn.Line, CapsTip));
        var best = h.Scorers.FirstOrDefault();
        HistoryTiles.Add(new("TOP SCORER", best == null ? "–" : (best.Exact ? "" : "≈") + best.Pts.ToString("N0", Inv), Drawn.Ink, best == null ? "no points yet" : $"{best.Name} · {best.Ppg.ToString("0.0", Inv)} a game",
            Drawn.Line, CapsTip));

        foreach (var t in Enumerable.Reverse(h.Tournaments))
            HistoryTours.Add(new(t.Year.ToString(Inv), t.Event, t.Level, t.Placing, $"{t.Won}-{t.Lost}", t.Medal == "" ? "" : t.Medal.ToUpperInvariant(), MedalBrush(t.Medal), t.Coached,
                t.Coached ? "You were the head coach" : t.Level == "Senior" ? "Senior tournament" : $"{t.Level} event: not counted in the senior record"));
        HistoryCycles = h.Cycles.Count == 0 ? "" : "Qualifying: " + string.Join(" · ", h.Cycles.Select(c => $"{c.Target} {c.Won}-{c.Lost}"));

        int n = 0;
        foreach (var x in h.Caps)
            HistoryCaps.Add(Row(++n, x, $"{x.Games}", $"{Drawn.Plural(x.Tournaments, "tournament")} · {x.Pts.ToString("N0", Inv)} pts", s));
        n = 0;
        foreach (var x in h.Scorers)
            HistoryScorers.Add(Row(++n, x, x.Pts.ToString("N0", Inv), $"{x.Ppg.ToString("0.0", Inv)} a game · {Drawn.Plural(x.Games, "game")}", s));
        n = 0;
        foreach (var x in h.Legends)
            HistoryLegends.Add(Row(++n, x, x.Medals > 0 ? Drawn.Plural(x.Medals, "medal") : $"{x.Games}", $"{Drawn.Plural(x.Games, "game")} · {x.Pts.ToString("N0", Inv)} pts", s));
        HasLegends = HistoryLegends.Count > 0;

        foreach (var o in s.NationOpponents(code))
            HistoryOpponents.Add(new(o.Opponent, o.OpponentName, o.Rival, o.Games == 0 ? "–" : $"{o.Won}-{o.Lost}", o.Won > o.Lost ? Drawn.Green : o.Won < o.Lost ? Drawn.Red : Drawn.Ink, s.LastMetLine(o)));
        HasHistoryOpponents = HistoryOpponents.Count > 0;

        foreach (var sp in h.Spells)
            HistorySpells.Add(new($"{sp.From.ToString("MMM yyyy", Inv)} – {(sp.To is { } to ? to.ToString("MMM yyyy", Inv) : "now")}", $"{sp.Won}-{sp.Lost}",
                (sp.Best != "" ? sp.Best : Drawn.Plural(sp.Tournaments, "tournament")) + (sp.Sacked ? " · sacked" : ""), sp.Sacked ? Drawn.Red : Drawn.Muted));
        HasHistorySpells = HistorySpells.Count > 0;

        HistoryNote = CapsTip + (h.Partial ? " Tournaments played before this version kept only their top scorers, so older totals are partly estimated (marked ≈)." : "");
    }

    private const string CapsTip = "Caps and points count senior tournament games (World Cups, Olympics, continental championships, Olympic qualifiers). Qualifying windows keep results only.";

    private Dictionary<int, Player> _rowPlayers = new(), _rowRetired = new();

    private HistoryLeaderRow Row(int no, NationLeader x, string main, string sub, GameSession s)
    {
        var p = _rowPlayers.GetValueOrDefault(x.PlayerId) ?? _rowRetired.GetValueOrDefault(x.PlayerId);
        string honours = string.Join(" · ", new[] { x.Golds > 0 ? $"{x.Golds} gold" : "", x.Medals - x.Golds > 0 ? Drawn.Plural(x.Medals - x.Golds, "other medal") : "", x.Awards }
            .Where(z => z != ""));
        return new HistoryLeaderRow(no.ToString(Inv), p, x.Name, x.Years + (x.Playing ? "" : _rowRetired.ContainsKey(x.PlayerId) ? " · retired" : " · no longer playing"), (x.Exact ? "" : "≈") + main, sub, honours,
            x.Exact ? $"{x.Name}: {Drawn.Plural(x.Tournaments, "tournament")}, {x.Years}" : $"{x.Name}: partly estimated from an older record (top scorers only)");
    }
}
