using Hardwood.Core.Engine;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.International;

/// <summary>
/// Run 471 (USA depth plan, the window half of S2 + S4): a player called up for a FIBA window misses his club's games that week,
/// outside the NBA (whose clubs keep their players, K42). His nation still has him; his club plays without him from the eve of his
/// nation's first window game to its last; the record is saved and comes back on load.
/// </summary>
public class WindowDutyTests
{
    private readonly ITestOutputHelper _out;
    public WindowDutyTests(ITestOutputHelper output) => _out = output;

    private static GameSession Career(ulong seed, Func<GameWorld, Team>? pick = null, string? path = null)
    {
        var world = GameSession.NewGame(seed, humanTeamId: 1, savePath: null).World;
        var club = pick?.Invoke(world);
        return GameSession.NewGame(seed, club?.Id ?? 1, path);
    }

    /// <summary>Play to the first day a window's twelves are named (the November window), at most to mid-December.</summary>
    private static WindowDuty FirstDuty(GameSession s)
    {
        int guard = 0;
        while (s.World.International.Duty is not { Count: > 0 } && s.Today < new DateOnly(2026, 12, 15) && guard++ < 120) s.AdvanceDay();
        Assert.NotNull(s.World.International.Duty);
        return s.World.International.Duty![0];
    }

    [Theory]
    [InlineData(2026UL)]
    [InlineData(77UL)]
    public void A_window_takes_its_twelves_from_clubs_outside_the_NBA_for_its_week(ulong seed)
    {
        var s = Career(seed);
        var duty = FirstDuty(s);
        var w = FibaCalendar.InYear(2026).First(e => e.Kind == FibaEventKind.Window && Qualifying.KeyOf(e) == duty.Key);
        _out.WriteLine($"seed {seed}: window {duty.Key} ({w.Start:MMM d}–{w.End:MMM d}), named {s.Today:MMM d}: {duty.Lines.Count} players away");
        var clubs = s.World.Clubs.Concat(s.World.College?.Programs ?? new List<Team>()).ToDictionary(t => t.Id);
        foreach (var g in duty.Lines.GroupBy(l => clubs.TryGetValue(l.ClubId, out var c) ? (s.World.Competitions.FirstOrDefault(x => x.Clubs.Contains(c))?.Key ?? "college") : "?")
                     .OrderByDescending(g => g.Count()).Take(12))
            _out.WriteLine($"  {g.Key}: {g.Count()}");
        Assert.NotEmpty(duty.Lines);
        Assert.Equal(w.Start, s.Today); // named at the end of the window's eve (the call-up deadline), so today is its first day
        var nba = s.League.Teams.Select(t => t.Id).ToHashSet();
        Assert.DoesNotContain(duty.Lines, l => nba.Contains(l.ClubId));            // K42: the NBA keeps its players
        Assert.All(duty.Lines, l => Assert.True(l.From >= w.Start && l.Until < w.End && l.From < l.Until));

        // Each away man is in his nation's window twelve, off his club's sheet on those days, and on his nation's.
        var twelves = NationalTeams.For(s, w.Start, window: true).ToDictionary(t => t.Nation.Name);
        var people = s.World.Clubs.Concat(s.World.College?.Programs ?? new List<Team>()).SelectMany(t => t.Roster.Select(p => (p, t))).ToDictionary(x => x.p.Id);
        foreach (var l in duty.Lines.Take(60))
        {
            var (p, club) = people[l.PlayerId];
            Assert.Equal(l.ClubId, club.Id);
            Assert.Contains(twelves[l.Nation].Squad, x => x.Player.Id == p.Id);
            Assert.True(p.PlaysFor(club, l.From.AddDays(-1)) || !p.IsAvailable(l.From.AddDays(-1)));
            Assert.False(p.PlaysFor(club, l.From));
            Assert.False(p.PlaysFor(club, l.Until));
            Assert.DoesNotContain(p, club.Available(l.Until));
            Assert.Equal(p.IsAvailable(l.Until.AddDays(1)), p.PlaysFor(club, l.Until.AddDays(1)));
            var side = twelves[l.Nation].Side(-910_001);
            if (p.IsAvailable(l.From)) Assert.True(p.PlaysFor(side, l.From)); // the nation still has him
        }

        // Play the window out: nobody away plays a club game in his days, and the record goes once the window is played.
        // Run 489: a window can add a man in its days (WindowDuty's late call-ups), so check the lines named on its first day.
        var named = duty.Lines.ToList();
        var games = new Dictionary<int, int>();
        int Games(int id) => s.World.Competitions.Sum(c => c.Season.Stats.TryGetValue(id, out var st) ? st.G : 0);
        foreach (var l in named) games[l.PlayerId] = Games(l.PlayerId);
        int guard = 0;
        while (s.Today <= w.End && guard++ < 20) s.AdvanceDay();
        int lastAway = named.Max(l => l.Until.DayNumber);
        Assert.True(s.Today.DayNumber > lastAway);
        int playedInWindow = named.Count(l => Games(l.PlayerId) > games[l.PlayerId]
            && s.World.Competitions.Any(c => c.Season.Fixtures.Any(f => f.Date >= l.From && f.Date <= l.Until && f.Played && (f.HomeId == l.ClubId || f.AwayId == l.ClubId))));
        int clubGames = named.Count(l => s.World.Competitions.Any(c => c.Season.Fixtures.Any(f => f.Date >= l.From && f.Date <= l.Until && (f.HomeId == l.ClubId || f.AwayId == l.ClubId))));
        _out.WriteLine($"  {clubGames} of {named.Count} away players' clubs played in their days");
        // A club game outside the days can still add to G (the window's last days are free again), so check the days directly:
        foreach (var l in named)
        {
            var (p, club) = people[l.PlayerId];
            for (var d = l.From; d <= l.Until; d = d.AddDays(1)) Assert.DoesNotContain(p, club.Available(d));
        }
        Assert.True(clubGames > 0, "some away player's club should have a game in his days");
        Assert.True(s.World.International.Windows.Any(x => x.Key == duty.Key));
        Assert.True(s.World.International.Duty == null || s.World.International.Duty.All(d => d.Key != duty.Key));
        Assert.Contains(s.Inbox, m => m.Title.StartsWith("FIBA window") && m.Body.Contains("Clubs outside the NBA released"));
        _ = playedInWindow;
    }

    [Fact]
    public void Your_lower_division_club_is_told_who_is_away_and_plays_without_him()
    {
        // Find G League clubs whose players a window calls up (a first career on the same seed), then coach one of them.
        var scout = Career(2026);
        var first = FirstDuty(scout);
        var gleague = scout.World[UsaPyramid.Tier2].Clubs.Select(t => t.Id).ToHashSet();
        var candidates = first.Lines.Where(l => gleague.Contains(l.ClubId)).GroupBy(l => l.ClubId).OrderByDescending(g => g.Count()).Select(g => g.Key).Take(4).ToList();
        Assert.NotEmpty(candidates);
        foreach (int clubId in candidates)
        {
            var s = GameSession.NewGame(2026, clubId, null);
            var duty = FirstDuty(s);
            var mine = duty.Lines.Where(l => l.ClubId == clubId).ToList();
            if (mine.Count == 0) continue; // his call-up depends on the season so far: try the next club
            var away = s.HumanTeam.Roster.First(p => p.Id == mine[0].PlayerId);
            var msg = s.Inbox.LastOrDefault(m => m.Title.StartsWith("International duty", StringComparison.Ordinal));
            Assert.NotNull(msg);
            _out.WriteLine($"{s.HumanTeam.FullName}: {msg!.Title}\n{msg.Body}");
            Assert.Contains(away.Name, msg.Body);
            Assert.Contains($"({mine[0].Nation}): away {mine[0].From:MMM d}–{mine[0].Until:MMM d}", msg.Body);
            Assert.Contains(away, s.MyPlayersOnDuty);
            // Run 489: his days can start a few days into the window (by his club's games); the card shows from three days before.
            while (s.Today < away.AwayFrom!.Value.AddDays(-3)) s.AdvanceDay();
            var tasks = Hardwood.Core.Guide.Assistant.Advise(s, "Home", Hardwood.Core.Guide.GuideLevel.Experienced, new Hardwood.Core.Guide.GuideProgress()).Tasks;
            var card = tasks.FirstOrDefault(t => t.Key.StartsWith("duty-", StringComparison.Ordinal));
            Assert.NotNull(card);
            Assert.False(card!.NeedsYou); // a heads-up: the engine plays around him
            Assert.Contains($"until {mine.Max(l => l.Until):MMM d}", card.Title);
            _out.WriteLine($"Assistant: {card.Title} · {card.Detail}");
            var missed = s.GamesMissed(away).Select(g => g.Date).ToList();
            int guard = 0;
            while (s.Today <= mine[0].Until && guard++ < 20) s.AdvanceDay();
            foreach (var g in s.MyGames().Where(g => g.Played && g.Date >= mine[0].From && g.Date <= mine[0].Until && g.Result != null))
            {
                var box = g.Result!.Home.Team == s.HumanTeam ? g.Result.Home : g.Result.Away;
                Assert.DoesNotContain(box.Lines, x => x.Player.Id == away.Id && x.Seconds > 0);
                Assert.Contains(g.Date, missed);
            }
            return;
        }
        Assert.Fail("no G League club of ours had a man called up on seed 2026");
    }

    [Fact]
    public void A_club_dresses_nobody_away_even_on_a_short_night_and_a_national_side_still_has_him()
    {
        var day = new DateOnly(2026, 11, 27);
        var club = new Team { Id = 5, City = "Club", Name = "Club", Abbreviation = "CLB", Division = "X" };
        for (int i = 0; i < 9; i++) club.Roster.Add(new Player { Id = 100 + i, FirstName = "P", LastName = $"N{i}" });
        var away = club.Roster[0];
        away.AwayFrom = day.AddDays(-1); away.AwayUntil = day.AddDays(1); away.AwayClubId = club.Id; away.AwayWith = "Serbia";
        Assert.DoesNotContain(away, Lineups.Dressed(club, day));        // 8 here: dressed without him
        club.Roster[1].Injury = new Injury { Name = "Sprained ankle", Occurred = day.AddDays(-2), ReturnDate = day.AddDays(10) };
        var dressed = Lineups.Dressed(club, day);                          // 7 fit: the short-night fallback
        Assert.DoesNotContain(away, dressed);
        Assert.Contains(club.Roster[1], dressed);
        Assert.Contains(away, Lineups.Dressed(club, day.AddDays(2)));     // back the day after his nation's last game
        var nation = new Team { Id = -910_001, City = "Serbia", Name = "", Abbreviation = "SRB", Division = "FIBA" };
        nation.Roster.Add(away);
        Assert.True(away.PlaysFor(nation, day));
        Assert.Equal("Away to Nov 28", away.OutShort(day));
    }

    [Fact]
    public void A_save_in_the_window_keeps_who_is_away()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hw-duty-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = Career(2026, path: path);
            var duty = FirstDuty(s);
            s.AdvanceDay();
            s.SaveNow();
            var line = duty.Lines.First();
            var loaded = GameSession.Load(path);
            Assert.NotNull(loaded.World.International.Duty);
            Assert.Equal(duty.Lines.Count, loaded.World.International.Duty!.Single(d => d.Key == duty.Key).Lines.Count);
            var p = loaded.World.Clubs.Concat(loaded.World.College?.Programs ?? new List<Team>()).SelectMany(t => t.Roster).First(x => x.Id == line.PlayerId);
            Assert.Equal(line.Until, p.AwayUntil);
            Assert.Equal(line.ClubId, p.AwayClubId);
            Assert.Equal(line.Nation, p.AwayWith);
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f); }
    }
}
