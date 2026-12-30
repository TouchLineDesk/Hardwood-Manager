using Avalonia.Media;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// N2 part 2 (run 587, `claude/usa-depth-plan.md`): the Pre-game page for a national game. The same page as a club's: the hero with the round and what it is for,
/// the last meeting, both sides' last five, the fives, the plans and the keys, then Watch live or Simulate. The sides are the ones the live game will dress. A
/// nation has no studio show, so there is no link to one.
/// </summary>
public sealed partial class PreGameViewModel
{
    private readonly NationalFixture? _fixture;
    /// <summary>The page is your nation's, not your club's.</summary>
    public bool ForNation => _fixture != null;
    /// <summary>The day the lineups are read on: none for a nation, whose roster is its twelve (as its live game dresses it).</summary>
    private DateOnly? On(MyGame game) => ForNation ? null : game.Date;

    /// <summary>The record between the two and their last meeting, under the hero ("" for clubs).</summary>
    public string PastLine { get; private set; } = "";
    public bool HasPast => PastLine.Length > 0;
    private IBrush? NationEdge { get; set; }

    /// <summary>The club/nation switch follows the page's side before Tactics or Rotation opens.</summary>
    private void ToSide() { if (ForNation) Shell.TurnToNation(); }

    private void BuildNation(GameSession s)
    {
        if (s.NationGameAhead() is not { } g) return;
        var game = g.Game;
        _rest = null;
        UsTeam = g.Us; ThemTeam = g.Them;
        var look = new BroadcastLook(g.Look);
        NationEdge = look.TopInk;

        // The hero
        UsName = g.Us.FullName; ThemName = g.Them.FullName;
        string Side(bool ours, int rank, string record) => string.Join(" · ", new[] { rank > 0 ? $"World No. {rank}" : "", record, g.Tournament ? "" : game.Home == ours ? "Home" : "Away" }.Where(x => x.Length > 0));
        UsRecord = Side(true, g.OurRank, g.OurRecord); ThemRecord = Side(false, g.TheirRank, g.TheirRecord);
        When = $"{game.Date:ddd, MMM d}".ToUpperInvariant() + $" · {g.Channel}";
        Venue = g.Venue; WinShare = g.Chance;
        Brand = g.Brand; RoundLogo = "";
        CompName = game.Competition; CompSub = g.Stakes;
        RoundMark = string.Join(" · ", new[] { game.Stage, g.Rivals ? "Rivals" : "" }.Where(x => x.Length > 0)).ToUpperInvariant();
        (Big, BigTitle, BigTag, BigRound) = g.Chip.Length > 0 ? (true, game.Stage.ToUpperInvariant(), g.Chip, game.Competition) : (false, "", "", "");
        PastLine = string.Join(" ", new[] { g.RecordLine.Length > 0 ? g.RecordLine + "." : "", g.LastMet }.Where(x => x.Length > 0));

        PreFormRow Row(Team t, IReadOnlyList<bool> f, int pending = 0) => new(t.Abbreviation, f.Select(w => w ? new PreFormBlock("W", EdgeGreen, B("#06210F")) : new PreFormBlock("L", EdgeRed, Brushes.White)).ToList(), pending > 0 ? $"{pending} result{(pending == 1 ? "" : "s")} to come" : f.Count == 0 ? "No games yet" : "");
        Form = new[] { Row(g.Us, g.OurForm), Row(g.Them, g.TheirForm, g.TheirPending) };
        BuildFives(s, game);
        BuildPlans(s, game);
        _baseTiles = new[] { NationRest(s, g), StrengthTile(g), PastTile(g) };
        SetTiles();
        StartProjection(s, game);
    }

    /// <summary>REST, as a club's: only a tournament's days count as a run of games; the club season before it isn't read here.</summary>
    private static BoxTile NationRest(GameSession s, NationAhead g)
    {
        string Words(int? d) => d switch { null or > 13 => g.Tournament ? "Opening game" : "First of the window", 0 => "2nd day running", 1 => "1 day off", _ => $"{d} days off" };
        var tired = Core.Engine.CoachAi.Rotation(g.Us, null).Where(p => s.ShowsTired(p, g.Fixture.Day)).ToList();
        string tip = "Days since each side's last game as a nation. A night's minutes leave players tired, their club's included, and days off take it away."
            + (tired.Count > 0 ? $" Tired in your rotation: {string.Join(", ", tired.Select(p => p.Name))}." : " Nobody in your rotation is tired.");
        return new("REST", tired.Count > 0 ? $"{tired.Count} tired" : Words(g.OurRest), tired.Count > 0 ? Amber : Grey, $"{g.Them.Abbreviation}: {Words(g.TheirRest).ToLowerInvariant()}", tired.Count > 0 ? EdgeAmber : EdgeGrey, tip);
    }

    private static BoxTile StrengthTile(NationAhead g)
    {
        double gap = Math.Round(g.OurStrength) - Math.Round(g.TheirStrength);
        return new("TOP-8 STRENGTH", $"{g.OurStrength:0} v {g.TheirStrength:0}", gap > 0 ? Green : gap < 0 ? Red : Grey, gap == 0 ? "Level" : $"{(gap > 0 ? g.Us : g.Them).Abbreviation} by {Math.Abs(gap):0}",
            gap > 0 ? EdgeGreen : gap < 0 ? EdgeRed : EdgeGrey, "The ability of each side's best eight, the best men counting most. The win chance starts from it.");
    }

    private static BoxTile PastTile(NationAhead g)
    {
        var p = g.Past;
        if (p.Games == 0) return new("HEAD TO HEAD", "None yet", Grey, "in your career", EdgeGrey, g.LastMet.Length > 0 ? g.LastMet : "They haven't met since your career began");
        return new("HEAD TO HEAD", $"{p.Won}-{p.Lost}", p.Won > p.Lost ? Green : p.Won < p.Lost ? Red : Grey, p.Last is { } m ? $"Last: {(m.Winner == p.Code ? "W" : "L")} {m.Won}-{m.Lost}, {m.Year}" : "",
            p.Won > p.Lost ? EdgeGreen : p.Won < p.Lost ? EdgeRed : EdgeGrey, g.LastMet);
    }

    /// <summary>Points a game of a nation's men, from the club season each has played most in.</summary>
    private static Dictionary<int, (int G, double Ppg)> NationScoring(GameSession s, Team us, Team them) => us.Roster.Concat(them.Roster).DistinctBy(p => p.Id)
        .Select(p => (p.Id, Line: GameNightViewModel.ClubSeason(s, p))).Where(x => x.Line != null).ToDictionary(x => x.Id, x => (x.Line!.Value.G, x.Line.Value.Pts));
}
