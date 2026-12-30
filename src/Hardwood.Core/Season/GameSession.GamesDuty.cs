using Hardwood.Core.Engine;

namespace Hardwood.Core.Season;

/// <summary>SA1 (run 579, `claude/danny-smarter-assistant-dec28.md`): "My assistant runs the games", the one switch for your club. The Tactics page,
/// Staff &amp; Training and the live game all press this one.</summary>
public sealed partial class GameSession
{
    /// <summary>The welcome at a new club says the switch came along.</summary>
    private const string RunsHereToo = "Your assistant runs the games here; you can take them back on the Tactics page.";
    /// <summary>Run 582 (Danny: "yes on please tactics bore me"): the first message of a career that starts with the switch on.</summary>
    private const string RunsFromTheStart = "Your assistant runs the games: lineup, tactics, subs and timeouts. You can take them over on the Tactics page.";
    public bool AssistantRunsGames => Employed && HumanTeam.AssistantRunsGames;

    /// <summary>The lineup, the plan, halftime, subs and timeouts go to your assistant; what you had set is kept.</summary>
    public void HandOverGames()
    {
        if (!Employed) return;
        var next = NextClubGame;
        CoachAi.HandOverGames(HumanTeam, next?.Opponent, next?.Date ?? Today, InCollege, PaceNormalOf(HumanTeam));
    }

    /// <summary>You run your games again, as you had them before the switch.</summary>
    public void TakeBackGames()
    {
        if (Employed) CoachAi.TakeBackGames(HumanTeam, Today);
    }

    /// <summary>A save from before the switch, with "Assistant picks tactics for each opponent" ticked on Staff &amp; Training, played
    /// your club as a computer coach's (<see cref="Model.Tactic.Auto"/>): the plan, the roles and the press were his. With no rotation of yours he now runs
    /// the games, and what you had set is kept; with one, the rotation and the roles are yours and he goes on setting the plan.</summary>
    private void MoveOldTacticsDuty()
    {
        var t = HumanTeam.Tactic;
        if (!Employed || !t.Auto) return;
        t.Auto = false;
        if (HumanTeam.DepthChart != null) t.AssistantPlans = true;
        else HandOverGames();
    }
}
