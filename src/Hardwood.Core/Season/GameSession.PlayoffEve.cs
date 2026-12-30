using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>K54 (run 501): the first playoff morning tells your series as a story of its own, not one line under
/// "Regular season complete": who, the format, who has home court, Game 1's date and how this season's meetings went.</summary>
public sealed partial class GameSession
{
    /// <summary>"Western Conference First Round: you v Houston Rockets", posted the day the regular season ends, for an NBA club
    /// whose series is drawn (the third-place tournament included). Nothing when your season is over.</summary>
    internal void PostPlayoffEve()
    {
        if (Postseason == null || HumanSeries is not { Complete: false } hs) return;
        var opp = hs.Higher == HumanTeam ? hs.Lower : hs.Higher;
        Post(PlayoffEveTitle(hs, opp), PlayoffEveBody(hs, opp), "League");
    }

    // ---- H690 (run 556): a star out of the games that matter most

    /// <summary>A star counts as missing when he is out at least this many days past your next game (most of a round).</summary>
    public const int StarOutDays = 7;

    /// <summary>Your stars (your best two, and any All-Star of this season) who miss the next game and at least a week after it.</summary>
    private List<Player> StarsHurt(DateOnly game)
    {
        var stars = HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(2).Select(p => p.Id).ToHashSet();
        if (InNabl && Midseason is { } m) stars.UnionWith(m.AllStarsEast.Concat(m.AllStarsWest));
        return HumanTeam.Roster.Where(p => stars.Contains(p.Id) && p.IsHurt(game.AddDays(StarOutDays - 1))).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
    }

    /// <summary>A man hurt before this day is no news by the playoffs: the side has long played without him.</summary>
    private DateOnly StarNewsFrom => new(League.Season + 1, 3, 1);

    /// <summary>The stars you have lately lost, while your club is in its playoffs, a play-in or a promotion playoff; empty otherwise.</summary>
    public IReadOnlyList<Player> PlayoffStarsOut => Phase != SessionPhase.Offseason && !MyGamesDone && NextClubGame is { } g
        && (StillInPlayoffs || MyPromotionTie != null || MyLeagueSeries != null || Employed && InNabl && Phase == SessionPhase.Postseason && HumanSeries is { Complete: false })
        ? StarsHurt(g.Date).Where(p => p.Injury!.Occurred >= StarNewsFrom).ToList() : Array.Empty<Player>();

    /// <summary>"out until May 15", or "out for the rest of the season" when he won't be back before the summer.</summary>
    public string OutWords(Player p) => p.Injury is not { } i ? ""
        : i.ReturnDate >= new DateOnly(League.Season + 1, 7, 1) ? "out for the rest of the season" : $"out until {i.ReturnDate.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>K114 (bug run B1): every man of the rotation who misses the first game is named, the stars first (six were out, and the letter named one).</summary>
    private List<Player> EveHurt(DateOnly day)
    {
        var stars = StarsHurt(day);
        return stars.Concat(HumanTeam.Roster.Where(p => p.IsHurt(day) && InRotation(p) && !stars.Contains(p)).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id)).ToList();
    }

    /// <summary>The eve story's line for them ("You start without Stephon Castle (sprained ankle, out until May 15)."), or nothing.</summary>
    private string StarsOutEve(DateOnly? first) => first is { } day && EveHurt(day) is { Count: > 0 } hurt
        ? $"\n\nYou start without {NameList(hurt.Select(p => $"{p.Name} ({p.Injury!.InWords}, {OutWords(p)})").ToList())}." : "";

    // ---- H845 (run 552): every other league's playoffs

    /// <summary>Your own league's series now on, outside the NBA (its play-in and third-place tournament included, a promotion playoff
    /// not: that has its own story); null in the NBA, in college, and when you have none.</summary>
    public SeriesState? MyLeagueSeries => !Employed || InNabl || InCollege || HumanLeague is not { } c ? null
        : c.Season.Series.LastOrDefault(x => !x.Complete && (x.HighId == HumanTeam.Id || x.LowId == HumanTeam.Id) && !UsaPyramid.IsPromotion(x.Round));

    /// <summary>How far the club has got in its league's playoffs this season, once it is in them and until the season is reviewed: the
    /// third-place tournament is the rung below them (<see cref="Jobs.SeasonGoal.PlayIn"/>), a promotion playoff none. Null before that, when
    /// it missed them, in college, for a man hired after the season, and in a league without any.</summary>
    public Jobs.SeasonGoal? PlayoffsReached
    {
        get
        {
            // The review's own date test: in a summer held by a tournament the season has turned while last spring's bracket still stands.
            if (!Employed || InCollege || Job.Current is not { Achieved: null } e || e.Season != League.Season || HiredAfterSeason()) return null;
            Jobs.SeasonGoal got;
            if (InNabl)
            {
                if (HumanSeries is not { } mine || IsPlayIn(mine.Round)) return null;
                got = Jobs.Board.Achieved(HumanTeam, Postseason);
            }
            else
            {
                if (HumanLeague is not { } c || c.Profile.Playoffs.Length == 0
                    || !c.Season.Series.Any(x => (x.HighId == HumanTeam.Id || x.LowId == HumanTeam.Id) && x.RoundIndex >= 0 && !UsaPyramid.IsPromotion(x.Round))) return null;
                got = Jobs.Board.Achieved(HumanTeam.Id, c.Season, c.Profile);
            }
            return got >= Jobs.SeasonGoal.PlayIn ? got : null;
        }
    }

    /// <summary>Still alive in its league's playoffs (or the third-place tournament): a club can be out of them and play on in a cup.</summary>
    public bool StillInPlayoffs => PlayoffsReached != null
        && (InNabl ? !MySeasonDone : HumanLeague is { } c && GameWorld.StillIn(c.Season, c.Profile, HumanTeam.Id));

    /// <summary>The playoffs already meet the season's goal, whatever the wins say, as the owner's review will (<see cref="Jobs.Board.Judge"/>).
    /// Not "stay up" or "go straight up", which the playoffs don't decide; and third place meets only a goal of third place ("show
    /// progress" can still be missed there).</summary>
    public bool PlayoffsMeetGoal => PlayoffsReached is { } got && Job.Current is { Survive: false, PromotionGoal: false } e && RelegatedTo() is null
        && (PromotionWon || got >= e.Goal && (got > Jobs.SeasonGoal.PlayIn || e.Goal == Jobs.SeasonGoal.PlayIn));

    /// <summary>H893 (run 560): the regular season is over and a playoff can still meet the goal, or has. Not a promotion playoff that can't
    /// (an NBA club asked for the playoffs that finished last), nor the third-place tournament under a higher goal.</summary>
    public bool GoalStillAlive => PlayoffsMeetGoal || PromotionStillOn != null && GoalBeforePromotion != false
        || PromotedTo() != null && Job.Current is { Survive: false }   // going up meets it: the owner's review is still to say so
        || StillInPlayoffs && Job.Current is { Survive: false, PromotionGoal: false } e
            && !(e.Goal > Jobs.SeasonGoal.PlayIn && Season.Postseason.IsThirdPlace((InNabl ? HumanSeries?.Round
                : HumanLeague?.Season.Series.LastOrDefault(x => x.HighId == HumanTeam.Id || x.LowId == HumanTeam.Id)?.Round) ?? ""));

    /// <summary>Tiers 3 to 5: winning the division already takes the club up, which meets any goal but "stay up" (tier 2's winners still
    /// have a promotion playoff to win).</summary>
    private bool PromotionWon => HumanLeague is { } c && c.Key != UsaPyramid.Tier2 && GoingUp();

    /// <summary>"Champions", "Going up", "In the playoffs", "Out of the playoffs", "Third in the division".</summary>
    public string PlayoffsPlace => PlayoffsReached == Jobs.SeasonGoal.Title ? "Champions" : PlayoffsMeetGoal && PromotionWon && PlayoffsReached < Job.Current!.Goal ? "Going up"
        : PlayoffsReached == Jobs.SeasonGoal.PlayIn ? "Third in the division" : StillInPlayoffs ? "In the playoffs" : "Out of the playoffs";

    /// <summary>The first morning of your league's playoffs outside the NBA: who, the format, home court and Game 1's date. Called the
    /// day your first series is drawn, so once a season.</summary>
    private void LeaguePlayoffEve()
    {
        if (MyLeagueSeries is not { HighWins: 0, LowWins: 0 } x || HumanLeague is not { } c || Postseason.IsThirdPlace(x.Round)) return;
        int us = HumanTeam.Id;
        // Only your first series: the later rounds are told by the series you win.
        if (c.Season.Series.Any(o => o.Id < x.Id && (o.HighId == us || o.LowId == us) && !UsaPyramid.IsPromotion(o.Round))) return;
        if (c.Season.Fixtures.FirstOrDefault(f => f.SeriesId == x.Id) is not { Played: false } g || World.FixtureTeam(x.HighId == us ? x.LowId : x.HighId) is not { } opp) return;
        string title = LeagueEveTitle(c.Profile.Name, x.Round, opp);
        var table = c.Season.Table();
        string Rec(int id) => table.FirstOrDefault(r => r.TeamId == id) is { } r ? $"{r.Wins}-{r.Losses}" : "0-0";
        string format = x.BestOf == 1 ? "One game." : $"Best of {x.BestOf}: first to {x.WinsNeeded} wins.";
        string court = x.BestOf == 1 ? (x.HighId == us ? "It's at your place." : "It's at their place.") : x.HighId == us ? "You have home court." : "They have home court.";
        var met = c.Season.Fixtures.Where(f => f.Played && f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == us && f.AwayId == opp.Id || f.HomeId == opp.Id && f.AwayId == us)).ToList();
        int won = met.Count(f => f.WinnerId == us), lost = met.Count - won;
        string meetings = met.Count == 0 ? "You didn't meet them in the regular season."
            : won == lost ? $"The regular season's meetings were split {won}-{lost}."
            : won > lost ? $"You won the regular season's meetings {won}-{lost}." : $"They won the regular season's meetings {lost}-{won}.";
        Post(title, $"You finished {Rec(us)}; {opp.TheFullName} went {Rec(opp.Id)}. {format} {court} {(x.BestOf == 1 ? "Tip-off" : "Game 1")}: {g.Date:ddd, MMM d}.{StarsOutEve(g.Date)}\n\n{meetings}"
            + "\n\nThe bracket is on the Leagues page, under Playoffs & history.", "League");
    }

    internal static string LeagueEveTitle(string league, string round, Team opp) =>
        IsPlayIn(round) ? $"{league} · {round}: you play {opp.TheFullName}" : $"The playoffs begin: {opp.TheFullName} in the {league}'s {round}";

    internal static string PlayoffEveTitle(Series hs, Team opp) =>
        Postseason.IsThirdPlace(hs.Round) || IsPlayIn(hs.Round) ? $"{hs.Round}: you play the {opp.FullName}" : $"The playoffs begin: the {opp.FullName} in the {hs.Round}";

    /// <summary>Review (run 501): a play-in game, where "win or go home" isn't true for the 7/8 game.</summary>
    internal static bool IsPlayIn(string round) => round.Contains("Play-In", StringComparison.Ordinal);

    /// <summary>A one-game round's words: the 7/8 play-in's loser gets one more chance.</summary>
    public static string OneGameWords(string round) =>
        round.EndsWith("7/8", StringComparison.Ordinal) ? "win and you're the 7th seed; lose and you get one more chance" : "win or go home";

    internal string PlayoffEveBody(Series hs, Team opp)
    {
        bool ours = hs.Higher == HumanTeam;
        int games = hs.WinsNeeded * 2 - 1;
        string format = hs.WinsNeeded == 1 ? $"One game: {OneGameWords(hs.Round)}." : $"Best of {games}: first to {hs.WinsNeeded} wins.";
        string venues = hs.WinsNeeded switch { 1 => "", 2 => "Games 1 and 3", _ => "Games 1, 2, 5 and 7" };
        string court = hs.WinsNeeded == 1
            ? (ours ? "It's at your place." : "It's at their place.")   // run 503: was "at the Denver Nuggets's" (review: not the City, "Golden State")
            : ours ? $"You have home court: {venues} at your place." : $"They have home court: {venues} at theirs.";
        var mine = Standings[HumanTeam]; var theirs = Standings[opp];
        var met = HumanResults.Where(x => x.result.Home.Team == opp || x.result.Away.Team == opp).ToList();
        int won = met.Count(x => x.result.Winner.Team == HumanTeam);
        string meetings = met.Count == 0 ? "You didn't meet them in the regular season."
            : won * 2 == met.Count ? $"The regular season's meetings were split {won}-{met.Count - won}."
            : won * 2 > met.Count ? $"You won the regular season's meetings {won}-{met.Count - won}." : $"They won the regular season's meetings {met.Count - won}-{won}.";
        string when = hs.NextOn is { } d ? $" {(hs.WinsNeeded == 1 ? "Tip-off" : "Game 1")}: {d:ddd, MMM d}." : "";
        return $"You finished {mine.Wins}-{mine.Losses}; the {opp.FullName} went {theirs.Wins}-{theirs.Losses}. {format} {court}{when}{StarsOutEve(hs.NextOn)}\n\n{meetings}"
            + "\n\nThe bracket is on the Leagues page, under Playoffs & history.";
    }
}
