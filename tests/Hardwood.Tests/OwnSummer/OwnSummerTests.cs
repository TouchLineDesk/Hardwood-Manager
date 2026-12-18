using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.OwnSummer;

/// <summary>
/// U2 (run 478, H661's larger half): each league's own season end. The board reviews your season the day your club plays
/// its last game (a tier-5 club out in early April heard on Jun 21 before), and the college coaching carousel turns the night
/// of the national final (it waited for the NBA Finals, Jun 9). Shared events (the draft, free agency) keep their dates.
/// </summary>
public class OwnSummerTests
{
    private readonly ITestOutputHelper _out;
    public OwnSummerTests(ITestOutputHelper output) => _out = output;

    private static void AnswerAll(GameSession s) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); }

    private static bool IsReview(InboxMessage m) => m.Title is "Season review" or "You have been sacked" && m.Category == "Board";

    [Theory]
    [InlineData(77ul)]
    [InlineData(31ul)]
    public void A_tier_five_club_is_reviewed_the_day_its_season_ends_and_once(ulong seed)
    {
        var world = GameSession.NewGame(seed, humanTeamId: 1, savePath: null).World;
        var club = world.Competitions.First(c => c.Key == UsaPyramid.Tier5).Clubs.OrderBy(t => t.Id).First();
        var s = GameSession.NewGame(seed, club.Id, null);
        int season = s.League.Season;
        int guard = 0;
        while (!s.ReviewedThisSeason && s.Phase != SessionPhase.Offseason && s.Employed && guard++ < 400) { AnswerAll(s); s.AdvanceDay(); }
        var review = s.Inbox.LastOrDefault(IsReview);
        Assert.NotNull(review);
        var lastGame = s.MyGames().Where(g => g.Played).Max(g => g.Date);
        _out.WriteLine($"{club.FullName}: last game {lastGame:MMM d yyyy}, review {review!.Date:MMM d yyyy} ({review.Title}), phase {s.Phase}");
        Assert.NotEqual(SessionPhase.Offseason, s.Phase);
        Assert.InRange(review.Date.DayNumber - lastGame.DayNumber, 0, 10);
        Assert.True(review.Date.Month <= 5, "the review comes in the spring, not with the NBA Finals");

        // The summer opens with the Finals and doesn't review the season again.
        for (int i = 0; i < 200 && s.Phase != SessionPhase.Offseason; i++) { AnswerAll(s); s.AdvanceDay(); }
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        Assert.Equal(1, s.Inbox.Count(m => IsReview(m) && m.Date >= new DateOnly(season + 1, 3, 1)));
        _out.WriteLine($"Summer opened {s.Today:MMM d yyyy}");
    }

    [Fact]
    public void The_college_carousel_turns_the_night_of_the_national_final_and_once()
    {
        var world = GameSession.NewGame(31, humanTeamId: 1, savePath: null).World;
        var s = GameSession.NewGame(31, world.College!.Programs.First(t => t.City == "UCLA").Id, null);
        int guard = 0;
        while (s.World.College!.Season.ChampionId == null && s.Phase != SessionPhase.Offseason && guard++ < 400) { AnswerAll(s); s.AdvanceDay(); }
        Assert.NotEqual(SessionPhase.Offseason, s.Phase);
        var carousel = s.Inbox.LastOrDefault(m => m.Title.StartsWith("The coaching carousel"));
        Assert.NotNull(carousel);
        _out.WriteLine($"Final {s.Today:MMM d yyyy}; {carousel!.Title} on {carousel.Date:MMM d}; review: {s.Inbox.LastOrDefault(IsReview)?.Date:MMM d}");
        Assert.Equal(4, carousel.Date.Month);
        Assert.True(s.ReviewedThisSeason || !s.Employed, "the AD's review comes with it");
        int springs = s.Carousel.Select(m => m.Year).Distinct().Count();
        for (int i = 0; i < 200 && s.Phase != SessionPhase.Offseason; i++) { AnswerAll(s); s.AdvanceDay(); }
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        Assert.Equal(1, s.Inbox.Count(m => m.Title.StartsWith("The coaching carousel") && m.Date.Year == carousel.Date.Year));
        Assert.Equal(springs, s.Carousel.Select(m => m.Year).Distinct().Count());
        Assert.True(s.Inbox.Count(m => IsReview(m) && m.Date.Year == carousel.Date.Year) <= 1);
    }
}
