using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests;

/// <summary>H501 (run 449): a top-league club's biggest win and longest win streak are kept across seasons.</summary>
public class ClubRecordsKeptTests
{
    [Fact]
    public void A_club_keeps_its_biggest_win_and_streak_into_later_seasons()
    {
        var book = new RecordBook();
        var d = new DateOnly(2026, 11, 1);
        // 2026-27: a 30-point win and a five-game streak.
        foreach (int m in new[] { 5, 30, 2, 1, 7, -3 }) book.NoteClub(1, m, "DET", 2026, d = d.AddDays(2), "x vs");
        // 2027-28: smaller wins, a three-game streak; the run starts again with the season.
        foreach (int m in new[] { 4, 9, 12, -1 }) book.NoteClub(1, m, "BOS", 2027, d = d.AddDays(2), "y at");
        var c = book.Clubs[1];
        Assert.Equal(30, c.BiggestWin!.Value);
        Assert.Equal("DET", c.BiggestWin.Opponent);
        Assert.Equal(2026, c.BiggestWin.Season);
        Assert.Equal(5, c.LongestStreak);
        Assert.Equal(2026, c.StreakSeason);
        // A run carried to the end of one season doesn't continue into the next.
        var b2 = new RecordBook();
        foreach (int m in new[] { 1, 1, 1 }) b2.NoteClub(2, m, "A", 2026, d, "");
        foreach (int m in new[] { 1, 1 }) b2.NoteClub(2, m, "A", 2027, d, "");
        Assert.Equal(3, b2.Clubs[2].LongestStreak);
        Assert.Equal(2, b2.Clubs[2].Run);
    }

    [Fact]
    public void Consider_feeds_both_clubs_and_the_book_survives_a_save()
    {
        var league = new WorldGenerator(new Rng(61)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var sim = new GameSimulator();
        var book = new RecordBook();
        var day = new DateOnly(2026, 11, 1);
        var games = Enumerable.Range(0, 40).Select(i => sim.Simulate(league.Teams[0], league.Teams[1 + i % 10], Rules.Nba, 500 + (ulong)i)).ToList();
        foreach (var g in games) book.Consider(g, day = day.AddDays(1), 2026);
        int best = games.Select(g => g.Home.Points - g.Away.Points).Max();
        if (best > 0) Assert.Equal(best, book.Clubs[league.Teams[0].Id].BiggestWin!.Value);
        int streak = 0, run = 0;
        foreach (var g in games) { run = g.Home.Points > g.Away.Points ? run + 1 : 0; streak = Math.Max(streak, run); }
        Assert.Equal(streak, book.Clubs[league.Teams[0].Id].LongestStreak);
        Assert.Equal(11, book.Clubs.Count);   // the home club and its ten opponents
        // Saved with the league as JSON (meta record_book): the clubs' bests come back.
        var back = Hardwood.Core.Persistence.SaveFile.FromJson<RecordBook>(Hardwood.Core.Persistence.SaveFile.ToJson(book))!;
        Assert.Equal(book.Clubs[league.Teams[0].Id].LongestStreak, back.Clubs[league.Teams[0].Id].LongestStreak);
        Assert.Equal(book.Clubs[league.Teams[0].Id].BiggestWin?.Value, back.Clubs[league.Teams[0].Id].BiggestWin?.Value);
        // An older save's book (no Clubs) loads empty.
        var old = Hardwood.Core.Persistence.SaveFile.FromJson<RecordBook>("{\"Games\":{},\"Milestones\":[],\"FirstSeason\":2026}")!;
        Assert.Empty(old.Clubs);
    }
}
