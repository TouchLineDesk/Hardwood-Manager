using System.Text.Json;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>H451 (run 358, hunt 66's High): moods were saved only for NBA players, free agents and the club you coach. A player
/// relegated with his club or sold abroad lost his in the first save and load after a summer, which moved his fee and, months
/// later, results.</summary>
public class Run358MoodReloadTests
{
    private readonly ITestOutputHelper _out;
    public Run358MoodReloadTests(ITestOutputHelper output) => _out = output;

    private static IEnumerable<Player> Everyone(GameSession s) => s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.World.Players)
        .Concat(s.World.College?.Players ?? Enumerable.Empty<Player>()).Concat(s.Offseason?.Prospects ?? Enumerable.Empty<Player>()).DistinctBy(p => p.Id);

    private static string Mood(Player p) =>
        $"{p.Morale:R}|{p.UnhappyWeeks}|{p.TradeRequested}|{p.LastTalk}|{p.DistrustUntil}|{p.MoodBoost:R}|{p.BoostUntil}|{p.BoostReason}|{p.LastLeaderTalk}|{p.ComplaintStage}|{p.ComplaintDate}";

    private static Dictionary<string, string> Moods(GameSession s)
    {
        // The deal too: a load used to write a buyout clause into every relegated player's contract.
        var d = Everyone(s).ToDictionary(p => $"{p.Id} {p.Name}", p => Mood(p) + (p.Contract is { } c ? $"|{c.Salary}x{c.Years} clause {c.Buyout} {c.RelegationRelease}" : ""));
        foreach (var t in s.League.Teams.Concat(s.World.Clubs).Concat(s.World.College?.Programs ?? Enumerable.Empty<Team>()).DistinctBy(t => t.Id))
            d[$"club {t.Id} {t.FullName}"] = $"{t.Chemistry:R}|" + string.Join(",", t.WeeksTogether.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value}"));
        return d;
    }

    private GameSession SaveAndLoad(GameSession s, string path, string copy, string where)
    {
        s.SaveNow();
        SqliteConnection.ClearAllPools();
        File.Copy(path, copy, true);
        var back = GameSession.Load(copy);
        var (a, b) = (Moods(s), Moods(back));
        var diff = a.Where(x => b.GetValueOrDefault(x.Key) != x.Value).Select(x => $"{x.Key}: {x.Value} -> {b.GetValueOrDefault(x.Key)}").ToList();
        _out.WriteLine($"{where} ({s.Today}): {a.Count} players and clubs, {diff.Count} changed by the reload, file {new FileInfo(path).Length / 1e6:0.0} MB");
        if (Environment.GetEnvironmentVariable("HW_RELOAD_PROBE") != null) Probe(s, back);
        Assert.True(diff.Count == 0, $"{where}: {diff.Count} changed, e.g.\n" + string.Join("\n", diff.Take(8)));
        return back;
    }

    /// <summary>Everything else a player carries, for a look by hand (HW_RELOAD_PROBE=1).</summary>
    private void Probe(GameSession s, GameSession back)
    {
        var other = Everyone(back).ToDictionary(p => p.Id);
        var seen = new Dictionary<string, (int N, string Eg)>();
        foreach (var p in Everyone(s))
        {
            if (!other.TryGetValue(p.Id, out var q)) { seen["missing"] = (seen.GetValueOrDefault("missing").N + 1, p.Name); continue; }
            foreach (var prop in typeof(Player).GetProperties().Where(x => x.GetIndexParameters().Length == 0))
                if (JsonSerializer.Serialize(prop.GetValue(p)) is var x && JsonSerializer.Serialize(prop.GetValue(q)) is var y && x != y)
                    seen[prop.Name] = (seen.GetValueOrDefault(prop.Name).N + 1, $"{p.Name} {(x.Length > 400 ? x[..400] : x)} -> {(y.Length > 400 ? y[..400] : y)}");
        }
        foreach (var (k, v) in seen) _out.WriteLine($"   probe {k}: {v.N}, e.g. {v.Eg}");
    }

    private static string Scores(GameSession s) => string.Join(" ", s.Results.OrderBy(r => r.Key).Select(r => $"{r.Key}:{r.Value.Home.Points}-{r.Value.Away.Points}"));

    [Fact]
    public void A_summer_then_a_reload_keeps_every_mood_and_the_same_next_season()   // run 428: seed 70 (52 leave the NBA; seed 68 now has 13 after full-weight fan money); run 373: seed 68 (43)
    {
        var dir = Path.Combine(Path.GetTempPath(), "hw-run358-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(70, 2026, GameSession.DefaultFullSim);
            var s = GameSession.NewGame(70, league.Teams.First(t => t.Abbreviation == "OKC").Id, path);
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 500) s.AdvanceDay();
            var nba = s.League.AllActivePlayers.Select(p => p.Id).ToHashSet();
            while (s.Phase == SessionPhase.Offseason && guard++ < 1000)
            {
                var at = s.Offseason?.Phase;
                if (at == OffseasonPhase.Draft) SaveAndLoad(s, path, Path.Combine(dir, "draft.hwsave"), "The draft");
                while (s.Phase == SessionPhase.Offseason && s.Offseason?.Phase == at && guard++ < 1000) s.AdvanceOffseason();
            }
            Assert.NotEqual(SessionPhase.Offseason, s.Phase);
            // A tier-2 club's draft pick has a clause until the club goes up, and none in the NBA.
            Assert.All(s.League.AllActivePlayers.Where(p => p.Contract is { TeamOption: true }), p => Assert.Equal(0, p.Contract!.Buyout));
            int left = s.World.Players.Count(p => nba.Contains(p.Id) && p.Morale != 60);
            _out.WriteLine($"{left} players left the NBA with a mood of their own");
            Assert.True(left > 10); // run 497: 17 on this seed once the NBA's schedule kept the cup's nights (was > 20)

            var back = SaveAndLoad(s, path, Path.Combine(dir, "new-season.hwsave"), "The new season");
            var until = new DateOnly(s.League.Season + 1, 1, 20);
            while (s.Today < until && guard++ < 2000) { s.AdvanceDay(); back.AdvanceDay(); }
            Assert.Equal(until, s.Today);
            Assert.Equal(until, back.Today);
            Assert.Equal(Scores(s), Scores(back));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
