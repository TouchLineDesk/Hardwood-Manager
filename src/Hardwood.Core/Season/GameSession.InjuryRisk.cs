using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>Run 613: the injury risk the pages draw, read with the game's own settings. Nothing is saved and nothing is drawn from a stream.</summary>
public sealed partial class GameSession
{
    /// <summary>The day the pages read his injury risk on: your club's next game, else today.</summary>
    public DateOnly RiskDay => NextClubGame?.Date ?? Today;

    /// <summary>A man's injury risk at <paramref name="minutes"/> in your club's game on <paramref name="on"/>. A man of another club is read as
    /// if he played for you, when he could (<see cref="RiskCountsYourStaff"/>); otherwise only his own parts count.</summary>
    public InjuryRisk InjuryRiskOf(Player p, double minutes, DateOnly on) =>
        InjuryRisk.Of(p, minutes, on, _sim.Config, RiskCountsYourStaff(p) ? HumanTeam : null, InCollege,
            Employed && p.TeamId == HumanTeam.Id ? InjuryEngine.ShortBenchRisk(HumanTeam, on) : 1);

    /// <summary>Your staff's part belongs in his risk: you have a club, and he is yours or a pro your pro club could sign.</summary>
    public bool RiskCountsYourStaff(Player p) => Employed && (p.TeamId == HumanTeam.Id || !InCollege && ClassYearOf(p) == null);

    /// <summary>How much likelier tired legs make him to get hurt, at a tiredness the pages have read (1 is fresh).</summary>
    public double TiredRisk(double tiredness) => Tiredness.InjuryFactor(tiredness, _sim.Config);
}
