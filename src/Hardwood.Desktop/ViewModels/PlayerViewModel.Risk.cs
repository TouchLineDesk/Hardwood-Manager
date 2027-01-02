using CommunityToolkit.Mvvm.ComponentModel;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 613: one part of a player's injury risk: what it is, where he stands, and how far it moves the risk.</summary>
public sealed record RiskLine(string Icon, string Name, string State, Impact Value, string Tip);

/// <summary>
/// Run 613 (`danny-injury-balance-jan2`): the Player page's Injury risk tab, opened from the Fitness tile: one dial, a bar for each thing that
/// makes it, and a minutes slider. The numbers are the engine's own (<see cref="InjuryRisk"/>); the slider changes nothing in the game.
/// </summary>
public sealed partial class PlayerViewModel
{
    /// <summary>A man with a club, or a free agent: somebody who can play.</summary>
    public bool HasRisk { get; private set; }
    public double RiskMost { get; private set; } = 48;
    [ObservableProperty] private double _riskMinutes;
    [ObservableProperty] private Impact _risk = new(1);
    [ObservableProperty] private string _riskWord = "";
    [ObservableProperty] private Avalonia.Media.IBrush _riskInk = Avalonia.Media.Brushes.White;
    private static readonly Avalonia.Media.IBrush RiskRed = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Impact.Bad), RiskGreen = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Impact.Good);
    [ObservableProperty] private IReadOnlyList<RiskLine> _riskRows = Array.Empty<RiskLine>();

    partial void OnRiskMinutesChanged(double value) => DrawRisk();

    private void FillRisk(Player p)
    {
        var s = Session;
        HasRisk = !s.League.Retired.Contains(p) && (p.TeamId != null || s.League.FreeAgents.Contains(p));
        if (!HasRisk) { RiskRows = Array.Empty<RiskLine>(); return; }
        // A man read with your staff is read in your games; anyone else in his own club's.
        var side = s.RiskCountsYourStaff(p) ? s.HumanTeam : Club;
        RiskMost = 48 * (side == null ? 1 : GameShare(side));
        RiskMinutes = Math.Clamp(Math.Round(MinutesNow(p)), 0, RiskMost);
        DrawRisk();
    }

    /// <summary>A side's game against 48 minutes.</summary>
    private double GameShare(Team side) => ReferenceEquals(side, Session.HumanTeam) ? RotationViewModel.ScaleFor(Session, side)
        : Session.IsCollegeProgram(side) ? 40 / 48.0 : (Session.World.LeagueOf(side)?.Profile.Rules ?? Session.League.Rules).GameMinutes / 48.0;

    /// <summary>The minutes he plays now: your own man's from your rotation (the Rotation page's), anyone else's from his season so far.</summary>
    private double MinutesNow(Player p)
    {
        var s = Session;
        double Planned(Team t) => (t.DepthChart ?? RotationViewModel.Suggest(t, RotationViewModel.SuggestDate(s, s.HumanTeam))).MinutesTargets.GetValueOrDefault(p.Id) * GameShare(t);
        bool yours = s.Employed && p.TeamId == s.HumanTeam.Id;
        if (yours && p.PlaysFor(s.HumanTeam, s.RiskDay)) return Planned(s.HumanTeam);   // benched is 0, as the Rotation page says
        int games = 0; double minutes = 0;
        if (s.Stats.TryGetValue(p.Id, out var top) && top.Games > 0) (games, minutes) = (top.Games, top.Minutes);
        else foreach (var stats in s.World.Playing.Select(c => c.Season.Stats).Append(s.World.College?.Season.Stats ?? new()))
            if (stats.TryGetValue(p.Id, out var l)) { games += l.G; minutes += l.Min; }
        return games > 0 ? minutes / games : yours ? 0 : Club is { } t2 ? Planned(t2) : 30;   // 30 is the engine's normal night
    }

    private void DrawRisk()
    {
        if (!HasRisk) return;
        var s = Session; var p = Player; var on = s.RiskDay;
        bool staff = s.RiskCountsYourStaff(p), yours = staff && p.TeamId == s.HumanTeam.Id;
        var r = s.InjuryRiskOf(p, RiskMinutes, on);
        bool wide = staff && s.InCollege;
        Risk = new(r.Total, Wide: wide);
        // The word and the number take the blocks' colours, so "normal" is never red.
        RiskInk = InjuryRisk.Level(r.Total) switch { >= 4 => RiskRed, 3 => Avalonia.Media.Brushes.White, _ => RiskGreen };
        RiskWord = InjuryRisk.Word(r.Total).ToUpperInvariant();
        string legs = Tiredness.Word(s.TirednessOn(p, on)).ToLowerInvariant();
        var rows = new List<RiskLine>
        {
            new("Clock", "Minutes", $"{RiskMinutes:0} a night", new(r.Minutes), "30 minutes is a normal night. Twice the minutes is twice the risk."),
            new("Hourglass", "Age", p.Age(on).ToString(), new(r.Age), "A little safer to 25, normal to 30, then 8% more every year."),
            new("BatteryLow", "Tired legs", legs, new(r.Tired), (yours && s.NextClubGame != null && p.PlaysFor(s.HumanTeam, on) ? $"What he brings into the game on {on:ddd, MMM d}." : $"His legs on {on:ddd, MMM d}.") + " Days off take it away."),
            new("Shield", "Durability", $"{p.Attributes[Attr.Durability]} / 20", new(r.Durability), "His Durability rating: 10 is normal."),
            new("Activity", "Injury-prone", InjuryRisk.PronenessWord(p), new(r.Proneness), "Some men get hurt more than others, whatever they do."),
        };
        if (staff) rows.Add(new("Bandage", "Your staff", yours ? "your club today" : "if he joined you", new(r.Staff, Wide: wide),
            $"Your {(s.InCollege ? "strength coach, athletic trainer" : "strength coach, physio, medical center")} and last two weeks of practice: Staff & Training, Injury balance."));
        if (r.ShortBench != 1) rows.Add(new("Users", "Short bench", "fewer than eight fit", new(r.ShortBench), "The game spares a side with fewer than eight fit men, or it would lose the rest too."));
        RiskRows = rows;
    }
}
