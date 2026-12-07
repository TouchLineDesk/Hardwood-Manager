using Hardwood.Core.International;
using Hardwood.Core.Engine;

namespace Hardwood.Core.Season;

/// <summary>N4 (run 335): one of your nation's games in its next qualifying window, with your club's game that day (null when the
/// club is idle) and who you coach on a clash day.</summary>
public sealed record NationalWindowGame(NationalFixture Fixture, string Opponent, bool Home, MyGame? Club, bool CoachNation)
{
    /// <summary>Your club or program plays the same day.</summary>
    public bool Clash => Club != null;
    public string Id => GameSession.ClashId(Fixture);
    /// <summary>Run 366: you have chosen (an undecided clash is the club's).</summary>
    public bool Decided { get; init; }
}

/// <summary>
/// N4 (run 335, <c>claude/national-team-manager-plan.md</c>): club and country on the same day. A November or February window game
/// can fall on a day your club or program plays. You choose which one to coach (the International page, per game); your
/// assistant coaches the other in the full engine. With no choice made the club is yours, as before N4, so a career that never
/// chooses plays exactly as it did. Nothing here draws: the club's game uses the same stream draw whether it is watched or not.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>N4: a window game's id for <see cref="NationalCoaching.CoachNation"/>:
    /// The window and the day: "on Nov 28 I'm with the nation" (one game a day per nation).</summary>
    public static string ClashId(NationalFixture f) => $"{f.Key}|{f.Day:yyyy-MM-dd}";

    /// <summary>N4: you chose to coach this national game on a day your club also plays.</summary>
    public bool CoachesNation(NationalFixture f) => NationalJobState.CoachNation.Contains(ClashId(f));

    private (DateOnly Day, string Code, int Played, int Chosen, int Club, IReadOnlyList<NationalWindowGame> Games)? _windowGamesCache;

    /// <summary>
    /// N4: your nation's games still to play in its next qualifying window (the one running, or the next one on the calendar),
    /// each with your club's game that day. Empty with no national job, between cycles or with no game for your nation (a bye).
    /// Reads only, once a day (the group draw is kept only when the window is played).
    /// </summary>
    public IReadOnlyList<NationalWindowGame> MyNationalWindowGames
    {
        get
        {
            var job = NationalJobState;
            if (job.Code is not { } code) return Array.Empty<NationalWindowGame>();
            int clubId = Employed ? HumanTeam.Id : int.MinValue; // review: a new club (or none) the same day re-reads the club's games
            if (_windowGamesCache is { } c && c.Day == Today && c.Code == code && c.Played == job.Games.Count && c.Chosen == job.CoachNation.Count && c.Club == clubId)
                return c.Games;
            var list = new List<NationalWindowGame>();
            var h = World.International;
            foreach (var w in FibaCalendar.From(Today, 2).Where(e => e.Kind == FibaEventKind.Window && e.End > Today).OrderBy(e => e.Start).Take(2))
            {
                if (h.Windows.Any(x => x.Key == Qualifying.KeyOf(w))) continue; // already played
                var teams = NationalTeams.For(this, w.Start < Today ? Today : w.Start);
                var ranked = FibaRanking.Apply(teams, FibaRanking.Current(h, teams));
                if (ranked.All(t => t.Nation.Code != code || t.Rank <= 0)) break;
                var mine = Qualifying.FixturesOf(Qualifying.CycleFor(h, w, ranked, keep: false), w)
                    .Where(x => (x.Home == code || x.Away == code) && x.Day >= Today
                                && !job.Games.Any(g => g.Key == x.Key && g.Home == x.Home && g.Away == x.Away))
                    .OrderBy(x => x.Day).ToList();
                if (mine.Count == 0) continue;
                var club = Employed ? MyGames().Where(g => !g.Played).GroupBy(g => g.Date).ToDictionary(g => g.Key, g => g.First()) : new();
                foreach (var f in mine)
                {
                    string opp = f.Home == code ? f.Away : f.Home;
                    var cg = club.GetValueOrDefault(f.Day);
                    list.Add(new NationalWindowGame(f, ranked.FirstOrDefault(t => t.Nation.Code == opp)?.Name ?? opp, f.Home == code, cg,
                        cg != null && job.CoachNation.Contains(ClashId(f)))
                        { Decided = job.CoachNation.Contains(ClashId(f)) || job.CoachClub?.Contains(ClashId(f)) == true });
                }
                break;
            }
            _windowGamesCache = (Today, code, job.Games.Count, job.CoachNation.Count, clubId, list);
            return list;
        }
    }

    /// <summary>N4: the window games that fall on one of your club's game days.</summary>
    public IReadOnlyList<NationalWindowGame> MyNationalClashes => MyNationalWindowGames.Where(g => g.Clash).ToList();

    /// <summary>N4: today's clash, if your nation and your club both play today (null otherwise).</summary>
    public NationalWindowGame? ClashToday =>
        MyNationalGameToday is { } f && ClubGameToday ? MyNationalWindowGames.FirstOrDefault(g => g.Id == ClashId(f)) : null;

    /// <summary>N4: choose who you coach on a clash day: the nation (<paramref name="nation"/>) or the club. Returns the line the
    /// page shows, or why it can't be changed.</summary>
    public string ChooseClash(NationalFixture f, bool nation)
    {
        var job = NationalJobState;
        if (job.Code == null) return "You don't coach a national team.";
        var g = MyNationalWindowGames.FirstOrDefault(x => x.Id == ClashId(f));
        if (g == null) return "That game has been played.";
        if (!g.Clash) return $"Your club doesn't play on {f.Day:MMM d}: you coach {job.Name} that day.";
        string id = ClashId(f);
        job.CoachNation.Remove(id);
        job.CoachClub?.Remove(id);
        if (nation) job.CoachNation.Add(id); else (job.CoachClub ??= new()).Add(id);
        _windowGamesCache = null;
        string club = Employed ? HumanTeam.City : "the club"; // review: as the page's rows name it
        return nation
            ? $"{f.Day:MMM d}: you coach {job.Name} v {g.Opponent}; your assistant takes {club}."
            : $"{f.Day:MMM d}: you coach {club}; your assistant takes {job.Name}.";
    }

    /// <summary>N4: the clash lines for the call-up messages ("" when the window has none).</summary>
    private string ClashLines()
    {
        var clashes = MyNationalClashes;
        if (clashes.Count == 0) return "";
        string club = Employed ? HumanTeam.City : "your club";
        return "\n\nSame day as your club:\n" + string.Join("\n", clashes.Select(g =>
                   $"• {g.Fixture.Day:MMM d}: {(g.Home ? "v" : "at")} {g.Opponent} · {club} {(g.Club!.Home ? "v" : "at")} {g.Club.Opponent.City}"
                   + $" · you coach {(g.CoachNation ? NationalJobState.Name : club)}"))
               + "\nChoose on the International page; your assistant coaches the other.";
    }

    /// <summary>N4: on a clash day you spent with the nation, how the club's game went under your assistant.</summary>
    private void ReportClubByAssistant(List<GameResult> played)
    {
        if (!Employed) return;
        var r = played.FirstOrDefault(x => x.Home.Team.Id == HumanTeam.Id || x.Away.Team.Id == HumanTeam.Id);
        if (r == null) return;
        bool home = r.Home.Team.Id == HumanTeam.Id;
        var (us, them) = home ? (r.Home, r.Away) : (r.Away, r.Home);
        bool won = us.Points > them.Points;
        var top = us.Lines.Where(l => l.Seconds > 0).OrderByDescending(l => l.Points).FirstOrDefault();
        Post($"{HumanTeam.City} {(won ? "beat" : "lost to")} {them.Team.City} {Math.Max(us.Points, them.Points)}-{Math.Min(us.Points, them.Points)} (your assistant)",
            $"You were with {NationalJobState.Name}, so your assistant coached {HumanTeam.FullName} {(home ? "at home" : "on the road")}. "
            + (top != null ? $"{top.Player.Name} led the way with {top.Points} points." : ""), "Results");
    }
}
