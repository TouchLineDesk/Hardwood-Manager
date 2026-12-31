using System.Text.Json.Nodes;
using Avalonia.Headless.XUnit;
using Hardwood.Core.Persistence;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Bug run B5: what a save left out of the inbox (H1028, H1029), and the open job that crashed the Board page (H1030).</summary>
[Collection(SharedUiState.Name)]
public sealed class BugRun5Tests : IDisposable
{
    private static readonly string Dir = Path.Combine(Path.GetTempPath(), $"hw-b5-{Guid.NewGuid():N}");
    public BugRun5Tests() => Directory.CreateDirectory(Dir);
    public void Dispose() { SqliteConnection.ClearAllPools(); try { Directory.Delete(Dir, true); } catch (IOException) { } }

    private static string Temp() => Path.Combine(Dir, $"{Guid.NewGuid():N}.hwsave");

    private static GameSession Load(string from)
    {
        SqliteConnection.ClearAllPools();
        var copy = Temp(); File.Copy(from, copy, true);
        return GameSession.Load(copy);
    }

    private static string Mail(GameSession s) => string.Join("\n", s.Inbox.Take(15).Select(m => $"{m.Date:MMdd} {m.Title}: {m.Body}"));
    private static string Digest(GameSession s) => string.Join("\n", s.WorldDigest.Select(d => $"{d.Date:MMdd} {d.Title}: {d.Line}"));

    private static GameSession OutOfWork(string path, out List<string> clubs)
    {
        var (league, _) = RealWorldData.NewWorld(55);
        var s = GameSession.NewGame(55, league.Teams[0].Id, path);
        s.Fire();
        clubs = new();
        // One opening told, so the week is running; then two more that wait for the next message.
        var pool = s.League.Teams.Where(t => t != s.HumanTeam).Take(3).ToList();
        s.CoachLeaves(pool[0]);
        for (int i = 0; i < 10 && !s.Inbox.Any(m => m.Title.Contains("new job opening")); i++) s.AdvanceDay();
        Assert.Contains(s.Inbox, m => m.Title.Contains("new job opening"));
        s.JobOpenings.Clear();
        foreach (var t in pool.Skip(1)) { s.CoachLeaves(t); clubs.Add(t.FullName); }
        Assert.Equal(2, s.JobOpenings.Count);
        return s;
    }

    [Fact]
    public void Openings_you_have_not_been_told_of_survive_a_save()
    {
        var path = Temp();
        var a = OutOfWork(path, out var clubs);
        a.SaveNow();
        var b = Load(path);
        Assert.Equal(a.JobOpenings, b.JobOpenings);
        for (int i = 0; i < 9; i++)
        {
            a.AdvanceDay(); b.AdvanceDay();
            Assert.Equal(Mail(a), Mail(b));   // the same message, on the same day
        }
        foreach (var club in clubs) Assert.Contains(b.Inbox, m => m.Title.Contains("new job opening") && m.Body.Contains(club));
    }

    [Fact]
    public void Two_weeks_of_results_are_still_two_weeks_after_a_load()
    {
        var path = Temp();
        var (league, _) = RealWorldData.NewWorld(55);
        var a = GameSession.NewGame(55, league.Teams[0].Id, path);
        a.InboxSettings.ResultsEveryOtherWeek = true;
        // To the evening before a message of two weeks: more than a week of results waiting.
        for (int i = 0; i < 60 && !a.Inbox.Any(m => m.Title.StartsWith("Last two weeks")); i++)
        {
            foreach (var d in a.OpenDecisions.ToList()) if (d.Options.Count > 0) a.Answer(d.Id, d.SafeOption);
            if (a.WeekResults.Count > 0 && a.Today.DayOfWeek == DayOfWeek.Sunday)
            {
                a.SaveNow();
                var b = Load(path);
                Assert.Equal(a.WeeklyMarks, b.WeeklyMarks);
                Assert.NotNull(b.WeeklyMarks.Results);
                a.AdvanceDay(); b.AdvanceDay();
                Assert.Equal(Mail(a), Mail(b));
            }
            else a.AdvanceDay();
        }
        Assert.Contains(a.Inbox, m => m.Title.StartsWith("Last two weeks"));
    }

    [Fact]
    public void A_save_without_the_new_fields_still_loads()
    {
        var path = Temp();
        var a = OutOfWork(path, out _);
        a.SaveNow();
        SqliteConnection.ClearAllPools();
        using (var conn = new SqliteConnection($"Data Source={path}"))
        {
            conn.Open();
            using var read = conn.CreateCommand(); read.CommandText = "SELECT value FROM career_meta WHERE key = 'digest'";
            var json = JsonNode.Parse((string)read.ExecuteScalar()!)!.AsObject();
            foreach (var name in new[] { "Openings", "JobsPosted", "ResultsSince" })
                Assert.True(json.Remove(json.Select(kv => kv.Key).Single(k => k.Equals(name, StringComparison.OrdinalIgnoreCase))));
            using var write = conn.CreateCommand(); write.CommandText = "UPDATE career_meta SET value = $v WHERE key = 'digest'";
            write.Parameters.AddWithValue("$v", json.ToJsonString()); write.ExecuteNonQuery();
        }
        var b = Load(path);
        Assert.Empty(b.JobOpenings);
        Assert.Equal(Digest(a), Digest(b));
        for (int i = 0; i < 3; i++) b.AdvanceDay();
    }

    [Fact]
    public void College_news_told_after_the_days_headlines_survives_a_save()
    {
        var path = Temp();
        var (league, _) = RealWorldData.NewWorld(55);
        var a = GameSession.NewGame(55, league.Teams[0].Id, path);
        a.World.College!.News.Add(("Drake: Test Coach into the Hall of Fame", "Test Coach joins the Drake Bulldogs Hall of Fame as a head coach."));
        a.SaveNow();
        var b = Load(path);
        Assert.Contains(b.WorldDigest, d => d.Title.Contains("Test Coach"));
        Assert.Equal(Digest(a), Digest(b));
        Assert.Empty(a.World.College!.News);   // told once
        for (int i = 0; i < 3; i++) { a.AdvanceDay(); b.AdvanceDay(); Assert.Equal(Digest(a), Digest(b)); Assert.Equal(Mail(a), Mail(b)); }
    }

    [Fact]
    public void A_college_coach_reads_it_too()
    {
        var path = Temp();
        var (_, world) = RealWorldData.NewWorld(55);
        var a = GameSession.NewGame(55, world.College!.Programs.First(t => t.FullName.Contains("Drake")).Id, path);
        a.World.College!.News.Add(("Yale: Test Coach into the Hall of Fame", "Test Coach joins the Yale Bulldogs Hall of Fame as a head coach."));
        a.SaveNow();
        Assert.Contains(Load(path).WorldDigest, d => d.Title.Contains("Test Coach"));
    }

    /// <summary>H1030: a promotion moves the clubs while the tables are still last season's, and a summer with a World Cup stays there
    /// for weeks. A coach out of work with a promoted club's job open crashed on every page change.</summary>
    [AvaloniaFact]
    public void A_promoted_clubs_open_job_shows_the_season_it_had()
    {
        var path = Temp();
        var a = GameSession.NewGame(55, RealWorldData.NewWorld(55).Item1.Teams[0].Id, path);
        for (int i = 0; i < 40; i++)
        {
            foreach (var d in a.OpenDecisions.ToList()) if (d.Options.Count > 0) a.Answer(d.Id, d.SafeOption);
            a.AdvanceDay();
        }
        a.Fire();
        var tier2 = a.World[UsaPyramid.Tier2];
        var up = tier2.Clubs.First(t => t != a.HumanTeam && a.RecordOf(t).Games > 0);
        var down = a.League.Teams.First(t => t != a.HumanTeam && a.RecordOf(t).Games > 0);
        var (had, fell) = (a.RecordOf(up), a.RecordOf(down));
        tier2.Clubs.Remove(up); a.League.Teams.Add(up);
        a.League.Teams.Remove(down); tier2.Clubs.Add(down);
        Assert.False(a.Standings.Has(up));
        Assert.Equal((had.Wins, had.Losses), (a.RecordOf(up).Wins, a.RecordOf(up).Losses));
        Assert.Equal((fell.Wins, fell.Losses), (a.RecordOf(down).Wins, a.RecordOf(down).Losses));

        a.CoachLeaves(up);
        var vm = new MainViewModel(); vm.AttachSession(a);
        var board = new BoardViewModel(vm); board.Refresh();
        var row = board.Vacancies.Single(v => v.Team == up);
        Assert.Equal($"{had.Wins}-{had.Losses}", row.Record);
        vm.AfterTick();   // what every day and every step of the summer calls
    }
}
