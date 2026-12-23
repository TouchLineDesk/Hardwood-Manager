using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 527 (broadcast package item 6, Danny's canvas board "Hot seat and board confidence", `danny-broadcast-graphics-dec22`): your
/// board's confidence and where the next league game would send it, and the coaches around your league (your conference, in
/// college) by the chance their own club lets them go at the season's end. The chance is the game's own rule
/// (<see cref="Jobs.Board.SeasonSackChance"/>; <see cref="GameSession.CarouselFireChance"/> in college) on the wins the club is
/// heading for. Built by <see cref="GameSession.HotSeat"/>. Read only: nothing is saved and nothing random is drawn.
/// </summary>
public sealed record HotSeat(double Confidence, double? Before, double? Heading, HotSeat.NextGame? Next, HotSeat.Stage State,
                             IReadOnlyList<HotSeat.Seat> Seats, IReadOnlyList<HotSeat.NewFace> NewFaces, int MoreFaces = 0)
{
    /// <summary>Early: too few games to say. Live: the season's running total. Settled: the league has made this season's changes.</summary>
    public enum Stage { Early, Live, Settled }

    /// <summary>Your next league game, and the level your board's confidence would head for after a win and after a loss.</summary>
    public sealed record NextGame(DateOnly Date, Team Opponent, bool Home, bool Neutral, double IfWin, double IfLose);

    /// <summary>One coach. <see cref="Chance"/>: that he is let go at the season's end if it finishes as it is heading.
    /// <see cref="Heading"/>: the wins the club is heading for (its wins, once the games are played).</summary>
    public sealed record Seat(Team Team, string Coach, int Wins, int Losses, int Target, double Heading, bool Final, double Chance, int Heat, int Streak, int PoorSeasons, string Why);

    /// <summary>A coach new to his bench since the last season's changes, or a job still open (<see cref="Coach"/> empty).</summary>
    public sealed record NewFace(Team Team, string Coach, string Line);

    /// <summary>The coaches listed: the hottest seats, then the most secure one.</summary>
    public const int Hottest = 4;
    /// <summary>A run of wins or losses worth naming.</summary>
    public const int StreakNamed = 4;

    /// <summary>1 safe, 2 cool, 3 warm, 4 hot, 5 on fire. A club on its target sits at the rule's base chance (4%), so it is safe.</summary>
    public static int HeatOf(double chance) => chance switch { >= 0.40 => 5, >= 0.26 => 4, >= 0.14 => 3, >= 0.06 => 2, _ => 1 };
    public static readonly string[] HeatNames = { "", "SAFE", "COOL", "WARM", "HOT", "ON FIRE" };

    /// <summary>The wins a club is heading for: its record so far, and over the games left its own rate steadied by a fifth of a
    /// season at the target's rate (a 2-8 start isn't a 16-win season yet). Its wins, once the games are played.</summary>
    public static double WinsAhead(int wins, int losses, int seasonGames, int target)
    {
        int left = Math.Max(0, seasonGames - wins - losses);
        if (left == 0 || seasonGames <= 0) return wins;
        double steady = seasonGames * 0.2;
        return wins + left * (wins + steady * target / seasonGames) / (wins + losses + steady);
    }
}
