using System.Globalization;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Names;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 530 (broadcast package item 6, Danny's canvas board "Your year in review", `danny-broadcast-graphics-dec22`): the season
/// your board has just reviewed, as up to six full-screen cards: the record, the night, your player of the year, the one that
/// hurt, what the board said, and next season. It goes when the summer's business is done and the year turns. Read from the season log, the games, the box scores, the transfer log and the
/// review itself; a card with nothing true to say is left out. Nothing is saved and nothing random is drawn.
/// </summary>
public sealed record YearReview(int Season, Team Team, bool College, IReadOnlyList<YearReview.Card> Cards)
{
    public enum Kind { Record, Night, Player, Hurt, Board, Next }

    /// <summary>One card: the small heading, the headline, the sentence under it and the detail. <see cref="Who"/>: the player it is about.</summary>
    public sealed record Card(Kind Kind, string Kicker, string Big, string Line, string Small, Player? Who = null);

    /// <summary>A sale is "the one that hurt" when he was one of your best this many players.</summary>
    public const int SoldRank = 3;
    /// <summary>A quarter (or half) won by this many is worth naming.</summary>
    public const int BigPeriod = 8;

    public Card? this[Kind k] => Cards.FirstOrDefault(c => c.Kind == k);

    /// <summary>The season you've been reviewed on with the club you still have (or were just sacked by), until the next one begins.</summary>
    private static CoachLogSeason? LogOf(GameSession s) =>
        s.Coach.SeasonLog.LastOrDefault() is { } log && log.Season == s.League.Season && log.TeamId == s.HumanTeam.Id && log.Wins + log.Losses > 0
        && (log.College ? s.World.College?.Season.Year == log.Season : s.HumanLeague is not { } c || c.Season.Year == log.Season) ? log : null;

    /// <summary>There is a year to look back on.</summary>
    public static bool Ready(GameSession s) => LogOf(s) != null;

    /// <summary>This season's review message, whose link opens the board (a sacking's still opens the Board page, where the jobs are).</summary>
    public static bool IsStory(GameSession s, InboxMessage m) => m.Title == "Season review" && IsReview(m) && Ready(s) && ReviewOf(s) == m;

    private static bool IsReview(InboxMessage m) => m.Category == "Board" && m.Title is "Season review" or "You have been sacked" && m.Body.StartsWith("Goal: ", StringComparison.Ordinal);

    /// <summary>The review of the season under way or just over (a season's review comes in the spring or summer after it starts).</summary>
    private static InboxMessage? ReviewOf(GameSession s) => s.Inbox.Where(m => IsReview(m) && m.Date >= new DateOnly(s.League.Season + 1, 1, 1)).MaxBy(m => (m.Date, m.Id));

    public static YearReview? Build(GameSession s)
    {
        if (LogOf(s) is not { } log) return null;
        // Your own games: a coach who came in January isn't shown the autumn's.
        // Out of work `MyGames` leaves the National Cup out (review: a coach sacked at the review lost his cup nights).
        var all = s.Employed || log.College ? s.MyGames() : s.MyGames().Concat(s.NationalCupGamesOf(s.HumanTeam));
        var games = all.Where(g => g.Played && !g.NotCoached && !(s.Job.HiredSeason == log.Season && g.Date <= s.Job.HiredOn)).OrderBy(g => g.Date).ToList();
        if (games.Count == 0) return null;
        var cards = new[] { RecordCard(s, log, games), NightCard(s, log, games), PlayerCard(s, log, games), HurtCard(s, log, games), BoardCard(s, log), NextCard(s, log) };
        return new YearReview(log.Season, s.HumanTeam, log.College, cards.OfType<Card>().ToList());
    }

    // ------------------------------------------------------------------------------------------
    // The record

    private static Card RecordCard(GameSession s, CoachLogSeason log, List<MyGame> games)
    {
        // The games the log's record counts: the league's regular season for the pros, everything in college.
        var counted = games.Where(g => log.College || g.Group == ScheduleFilter.Regular).ToList();
        bool whole = counted.Count(g => g.Won) == log.Wins && counted.Count(g => !g.Won) == log.Losses;
        bool joined = s.Job.HiredSeason == log.Season && s.MyGames().Any(g => g.Played && g.Date <= s.Job.HiredOn);

        var line = new List<string>();
        if (joined) line.Add("Your games only.");
        else if (Before(s, log) is { } was)
        {
            int d = log.Wins - was.Wins;
            line.Add(d == 0 ? $"The same {Plural(log.Wins, "win")} as last season." : $"{(d > 0 ? "Up" : "Down")} {Plural(Math.Abs(d), "win")} on last season.");
        }
        if (log.Place > 0 && log.Table.Length > 0) line.Add($"{(joined ? "The club finished " + Nth(log.Place).ToLowerInvariant() : Nth(log.Place))} in the {log.Table}.");

        string small = "";
        if (whole)
        {
            string Of(IEnumerable<MyGame> g, string where) { var l = g.ToList(); return l.Count == 0 ? "" : $"{l.Count(x => x.Won)}-{l.Count(x => !x.Won)} {where}"; }
            var split = new[] { Of(counted.Where(g => g.Home && !g.Neutral), "at home"), Of(counted.Where(g => !g.Home && !g.Neutral), "away"), Of(counted.Where(g => g.Neutral), "on neutral courts") }.Where(x => x.Length > 0).ToList();
            small = string.Join(", ", split) + ".";
            int run = 0, best = 0;
            foreach (var g in counted) { run = g.Won ? run + 1 : 0; best = Math.Max(best, run); }
            if (best >= 3) small += $" The longest winning run was {best} games.";
        }
        return new Card(Kind.Record, "THE RECORD", $"{log.Wins}–{log.Losses}", string.Join(" ", line), small);
    }

    /// <summary>The club's season before, when it can be set beside this one: the same league and about as many games.</summary>
    private static (int Wins, int Losses)? Before(GameSession s, CoachLogSeason log)
    {
        (int Wins, int Losses)? was = s.Coach.SeasonLog.LastOrDefault(x => x.Season == log.Season - 1 && x.TeamId == log.TeamId && x.League == log.League) is { } b ? (b.Wins, b.Losses) : null;
        if (!log.College && s.InNabl && s.League.History.LastOrDefault(h => h.Season == log.Season - 1) is { } h && h.Records.FindIndex(r => r.teamId == log.TeamId) is var i and >= 0)
            was = (h.Records[i].wins, h.Records[i].losses);
        // College counts every game, so a longer March alone is a few games more.
        return was is { } w && Math.Abs(w.Wins + w.Losses - log.Wins - log.Losses) <= (log.College ? 8 : 0) ? was : null;
    }

    // ------------------------------------------------------------------------------------------
    // The night

    private static Card? NightCard(GameSession s, CoachLogSeason log, List<MyGame> games)
    {
        var wins = games.Where(g => g.Won).ToList();
        if (wins.Count == 0) return null;
        var trophies = Trophies(s, log, games);
        MyGame night; string what = "";
        if (trophies.Count > 0) (night, what) = (trophies[0].Game, trophies[0].What);
        else if (Through(log, games) is { } through) (night, what) = (through, "");
        else if (Giant(s, games) is { } giant) (night, what) = giant;
        else
        {
            night = wins.OrderByDescending(g => g.Us - g.Them).ThenByDescending(g => g.Date).First();
            what = $"Your biggest win of the season, by {night.Us - night.Them}.";
        }
        string line = what.StartsWith("Your biggest", StringComparison.Ordinal) ? what : $"{Where(log, games, night)} {what}".Trim();
        var small = new List<string>();
        if (Top(night, true) is { } top) small.Add($"{top.Player.Name} scored {top.Points}.");
        // The NBA's games and the National Cup's are saved without their quarters: a reload would lose the line.
        if (!s.InNabl && night.Competition != NationalCup.Name && BigSpell(night) is { } spell) small.Add(spell);
        if (night.Result is { Overtimes: > 0 } r) small.Add(r.Overtimes == 1 ? "It took overtime." : $"It took {r.Overtimes} overtimes.");
        if (trophies.Count > 1) small.Add($"You also won the {string.Join(" and the ", trophies.Skip(1).Select(t => t.Short))}.");
        return new Card(Kind.Night, $"THE NIGHT · {Day(night.Date)}", Score(s, night), line, string.Join(" ", small));
    }

    /// <summary>What the club won this season with you there, the biggest first, each with the game that won it.</summary>
    private static List<(MyGame Game, string What, string Short)> Trophies(GameSession s, CoachLogSeason log, List<MyGame> games)
    {
        var list = new List<(MyGame, string, string)>();
        void Won(Func<MyGame, bool> part, string what, string name) { if (games.LastOrDefault(part) is { Won: true } g) list.Add((g, what, name)); }
        int me = log.TeamId;
        if (log.Achieved == SeasonGoal.Title)
        {
            if (log.College) Won(g => g.Group == CollegeWorld.Madness, "National champions.", "national title");
            else Won(g => g.Group == ScheduleFilter.Playoffs, "Champions.", $"{log.League} title");
        }
        if (log.College)
        {
            // A conference tournament whose last game you won is yours.
            if (games.LastOrDefault(ConferenceTournament) is { Won: true } t) list.Add((t, "Conference champions.", t.Group));
            return list;
        }
        if (s.ContinentalTitleWon(me) is { } cont) Won(g => g.Competition == cont, $"{cont} champions.", cont);
        if (s.League.Cup.Winners.Any(w => w.Season == log.Season && w.WinnerId == me)) Won(g => g.Group == NbaCup.Name, "Cup winners.", NbaCup.Name);
        if (s.League.NationalCup.Winners.Any(w => w.Season == log.Season && w.WinnerId == me)) Won(g => g.Competition == NationalCup.Name, "Cup winners.", NationalCup.Name);
        if (s.CoachCups().Any(c => c.Season == log.Season && c.TeamId == me && c.Cup == Postseason.ThirdPlaceName))   // H1045 (bug run B10)
            Won(g => g.Stage == Postseason.ThirdFinal, "Third-place winners.", "third-place tournament");
        return list;
    }

    private static bool ConferenceTournament(MyGame g) => g.Group.EndsWith(" tournament", StringComparison.Ordinal) && g.Group != Postseason.ThirdPlaceName;

    /// <summary>The last knockout tie you came through: a win after which that opponent was behind you and another round came, or
    /// the promotion playoff won.</summary>
    private static MyGame? Through(CoachLogSeason log, List<MyGame> games)
    {
        var knockout = games.Where(g => log.College ? g.Group == CollegeWorld.Madness
            : Series(g) && g.Group != Postseason.ThirdPlaceName && g.Competition != NationalCup.Name && g.Competition != NbaCup.Name).ToList();
        for (int i = knockout.Count - 1; i >= 0; i--)
        {
            var g = knockout[i];
            if (!g.Won) continue;
            bool lastOfTie = !knockout.Skip(i + 1).Any(x => x.Opponent == g.Opponent && x.Stage == g.Stage && x.Competition == g.Competition);
            if (!lastOfTie) continue;
            bool more = knockout.Skip(i + 1).Any(x => x.Competition == g.Competition);
            if (more || g.Stage == UsaPyramid.PromotionRound) return g;
        }
        return null;
    }

    /// <summary>Your last National Cup win over a club from a higher tier.</summary>
    private static (MyGame Game, string What)? Giant(GameSession s, List<MyGame> games)
    {
        if (s.InCollege || s.InNabl || s.MyLevel == 0) return null;
        int Level(Team t) => s.League.Teams.Contains(t) ? 1 : s.World.LeagueOf(t) is { } c ? GameSession.LevelOf(c.Key) : 0;
        if (games.LastOrDefault(g => g.Won && g.Competition == NationalCup.Name && Level(g.Opponent) is > 0 and var l && l < s.MyLevel) is not { } g) return null;
        int up = s.MyLevel - Level(g.Opponent);
        return (g, $"You beat a club {(up == 1 ? "one tier" : $"{up} tiers")} above yours.");
    }

    /// <summary>A knockout game: not a league game nor a competition's own league stage.</summary>
    private static bool Series(MyGame g) => g.Group != ScheduleFilter.Regular && g.Stage != CompetitionSeason.RegularSeason;

    // ------------------------------------------------------------------------------------------
    // Your player of the year

    private static Card? PlayerCard(GameSession s, CoachLogSeason log, List<MyGame> games)
    {
        var stats = log.College ? CollegeStats(s, log.TeamId) : ForYou(s, games);
        int most = stats.Count == 0 ? 0 : stats.Max(x => x.Games);
        var best = stats.Where(x => x.Games > 0 && x.Games * 2 >= most).OrderByDescending(Production).ThenBy(x => x.PlayerId).FirstOrDefault();
        if (best == null || s.AnyPlayer(best.PlayerId) is not { } p) return null;
        string line = $"{F(best.Ppg)} points · {F(best.Rpg)} rebounds · {F(best.Apg)} assists.";
        if (Awards(s, log, p) is { Count: > 0 } won) line += " " + string.Join(". ", won.Take(2)) + ".";
        var small = new List<string>();
        int now = s.League.AbilityLog.GetValueOrDefault(log.Season)?.GetValueOrDefault(p.Id) is int kept and > 0 ? kept : p.CurrentAbility;
        if (s.League.AbilityLog.GetValueOrDefault(log.Season - 1)?.GetValueOrDefault(p.Id) is int was and > 0 && now != was)
            small.Add($"His ability went from {was} to {now} in a year.");
        if (log.College) { if (LastYear(s).Contains(p.Id)) small.Add("It was his last season of college ball."); }
        else if (!s.HumanTeam.Roster.Contains(p)) small.Add("He has since left the club.");
        else if (s.OnLoan(p)) small.Add("He was here on loan.");
        else if (p.Contract is { } c)
            small.Add($"He earns {Budgets.Money(c.Salary)} a year, and {(s.EndsThisSummer(p, s.HumanTeam) ? "his contract runs out this summer" : $"has {Left(s, p)} left")}.");
        return new Card(Kind.Player, "YOUR PLAYER OF THE YEAR", p.Name.ToUpperInvariant(), line, string.Join(" ", small), p);
    }

    /// <summary>What each man did for you: the box scores of your own games (review: a January signing's season line is mostly his old
    /// club's). In the NBA the regular season, as the league counts it; elsewhere every competition but the National Cup, as the Squad page does.</summary>
    private static List<PlayerSeasonStats> ForYou(GameSession s, List<MyGame> games)
    {
        var all = new Dictionary<int, PlayerSeasonStats>();
        foreach (var g in games.Where(g => s.InNabl ? g.Group == ScheduleFilter.Regular : g.Competition != NationalCup.Name))
            foreach (var l in Box(g, true)?.Lines ?? new())
            {
                if (!all.TryGetValue(l.Player.Id, out var x)) all[l.Player.Id] = x = new PlayerSeasonStats { PlayerId = l.Player.Id, TeamId = s.HumanTeam.Id };
                x.Add(l);
            }
        return all.Values.ToList();
    }

    /// <summary>College: the season's own lines (nobody changes program in mid-season, and a save drops the graduates' box lines).</summary>
    private static List<PlayerSeasonStats> CollegeStats(GameSession s, int team) => s.World.College!.Season.Stats.Where(kv => kv.Value.TeamId == team)
        .Select(kv => new PlayerSeasonStats { PlayerId = kv.Key, TeamId = team, Games = kv.Value.G, Points = kv.Value.Pts, DReb = kv.Value.Reb, Assists = kv.Value.Ast,
            Steals = kv.Value.Stl, Blocks = kv.Value.Blk, FGM = kv.Value.Fgm, FGA = kv.Value.Fga }).ToList();

    /// <summary>Production a game by the leagues' own MVP formula (<see cref="LeagueHonours.MvpScore"/>), the club's record left out.</summary>
    private static double Production(PlayerSeasonStats x) => LeagueHonours.MvpScore(new StatLine
        { G = x.Games, Pts = x.Points, Reb = x.OReb + x.DReb, Ast = x.Assists, Stl = x.Steals, Blk = x.Blocks, Fgm = x.FGM, Fga = x.FGA }, 0);

    /// <summary>What he won this season, best first (the league's vote, once it is in).</summary>
    private static List<string> Awards(GameSession s, CoachLogSeason log, Player p)
    {
        var list = new List<string>();
        if (log.College)
        {
            string year = " " + CollegeAwards.SeasonText(log.Season);
            return s.World.College!.HonoursOf(p.Id).Where(h => h.EndsWith(year, StringComparison.Ordinal)).Select(h => h[..^year.Length]).ToList();
        }
        if (s.InNabl)
        {
            if (s.League.History.LastOrDefault(h => h.Season == log.Season) is not { Awards: { } a } h) return list;
            if (a.Mvp == p.Id) list.Add($"{Brand.TopShort} MVP");
            if (h.FinalsMvpPlayerId == p.Id) list.Add("Finals MVP");
            if (a.Dpoy == p.Id) list.Add("Defensive Player of the Year");
            if (a.Roy == p.Id) list.Add("Rookie of the Year");
            if (a.SixthMan == p.Id) list.Add("Sixth Man of the Year");
            if (a.AllLeague.FindIndex(t => t.Contains(p.Id)) is var t and >= 0 and < 3) list.Add($"All-{Brand.TopShort} {new[] { "first", "second", "third" }[t]} team");
            return list;
        }
        if (s.HumanLeague?.History.LastOrDefault(h => h.Season == log.Season)?.Book?.Mvp?.PlayerId == p.Id) list.Add($"{log.League} MVP");
        return list;
    }

    // ------------------------------------------------------------------------------------------
    // The one that hurt

    /// <summary>H744 (run 536): the record card counts the league only, so a count with cup nights in it says so.</summary>
    private static string Beyond(CoachLogSeason log, int losses) => !log.College && losses > log.Losses ? " in all competitions" : "";

    private static Card? HurtCard(GameSession s, CoachLogSeason log, List<MyGame> games)
    {
        // One of your three best sold while the season was on.
        var sale = s.TransferLog.Where(r => r.FromTeamId == log.TeamId && r.Date >= games[0].Date && r.Date <= games[^1].Date && r.OldRank is >= 1 and <= SoldRank)
            .OrderBy(r => r.OldRank).ThenByDescending(r => r.Fee).FirstOrDefault();
        if (sale != null)
        {
            string to = s.FindTeam(sale.ToTeamId)?.TheFullName ?? sale.To;
            string line = $"Sold to {to} on {Date(sale.Date)}" + (sale.Fee > 0 ? $" for {Budgets.Money(sale.Fee)}." : ".");
            var met = games.Where(g => g.Opponent.Id == sale.ToTeamId && g.Date > sale.Date && g.Result != null)
                .Select(g => (g.Date, Line: Box(g, false)?.Lines.FirstOrDefault(l => l.Player.Id == sale.PlayerId && l.Seconds > 0))).Where(x => x.Line != null)
                .OrderByDescending(x => x.Line!.Points).FirstOrDefault();   // H1062 (bug run B9): MaxBy throws on none, and most men sold never come back at you
            string small = met.Line != null ? $"He scored {met.Line.Points} against you on {Date(met.Date)}." : $"He was {DeadlineDay.Place(sale.OldRank).Replace("their", "your")}.";
            return new Card(Kind.Hurt, "THE ONE THAT HURT", sale.Player.ToUpperInvariant(), line, small, s.AnyPlayer(sale.PlayerId));
        }
        var losses = games.Where(g => !g.Won).ToList();
        if (losses.Count == 0) return null;
        // The knockout defeat that ended the season; otherwise the closest one.
        var end = games[^1];
        bool over = !end.Won && (log.College ? g(end) : Series(end));
        bool g(MyGame x) => x.Group is CollegeWorld.Madness or CollegeWorld.Nit || ConferenceTournament(x);
        var hurt = over ? end : losses.OrderBy(x => x.Them - x.Us).ThenByDescending(x => x.Date).First();
        int by = hurt.Them!.Value - hurt.Us!.Value;
        string text = over ? $"{Where(log, games, hurt)} The season ended there."
            : losses.Count == 1 ? $"{Where(log, games, hurt)} The only game you lost." : $"Lost by {by}, the closest of your {losses.Count} defeats{Beyond(log, losses.Count)}.";
        var detail = new List<string>();
        if (Top(hurt, false) is { } top) detail.Add($"{top.Player.Name} scored {top.Points} for {hurt.Opponent.TheFullName}.");
        if (Top(hurt, true) is { } ours) detail.Add($"{ours.Player.Name} had {ours.Points} for you.");
        if (hurt.Result is { Overtimes: > 0 }) detail.Add("It went to overtime.");
        return new Card(Kind.Hurt, $"THE ONE THAT HURT · {Day(hurt.Date)}", Score(s, hurt), text, string.Join(" ", detail));
    }

    // ------------------------------------------------------------------------------------------
    // The board

    /// <summary>The verdict's own words, and the headline each gives. First match wins.</summary>
    private static readonly (string Says, string Big)[] Words =
    {
        ("You have been sacked", "SACKED"), ("final warning", "FINAL WARNING"), ("warning stands", "FINAL WARNING"), ("is delighted", "DELIGHTED"), ("is proud", "PROUD"),
        ("won't judge you", "NO VERDICT"), ("relieved, not pleased", "RELIEVED"), ("is pleased", "PLEASED"), ("is satisfied", "SATISFIED"), ("is content", "CONTENT"),
        ("bought you time", "GIVEN TIME"), ("gone down again", "WENT DOWN"), ("is going down", "WENT DOWN"), ("is encouraged", "ENCOURAGED"), ("sees progress", "SEES PROGRESS"), ("wanted to see progress", "WANTED PROGRESS"), ("is disappointed", "DISAPPOINTED"),
        ("hoped for more", "HOPED FOR MORE"), ("expected", "EXPECTED MORE"), ("accepts", "ACCEPTED"),
    };

    /// <summary>The headline for a verdict, or null when none of its words is known.</summary>
    public static string? WordFor(string verdict) => Words.FirstOrDefault(w => verdict.Contains(w.Says, StringComparison.Ordinal)).Big;

    private static Card? BoardCard(GameSession s, CoachLogSeason log)
    {
        bool judged = s.ReviewedThisSeason;
        string goal = "", verdict = "", big = "";
        bool sacked = false;
        if (ReviewOf(s) is { } m)
        {
            var lines = m.Body.Split('\n');
            int end = lines[0].IndexOf(". Result: ", StringComparison.Ordinal);
            if (end > 6) goal = lines[0][6..end];
            verdict = lines.Skip(1).FirstOrDefault(l => l.StartsWith(s.HumanTeam.Owner.Name, StringComparison.Ordinal)) ?? "";
            sacked = m.Title == "You have been sacked";
            // The confidence has its own place on the card.
            foreach (var tail in new[] { " Board confidence: ", " AD confidence: " })
                if (verdict.IndexOf(tail, StringComparison.Ordinal) is var at and > 0) verdict = verdict[..at];
        }
        else if (judged) goal = Board.GoalText(s.Job.Current!, s.ContextOf(s.HumanTeam));   // the message was deleted
        if (sacked) big = "SACKED";
        else if (WordFor(verdict) is { } word) big = word;
        else if (judged && s.Job.Current!.Met is { } met) big = Board.MetByGoingUp(s.Job.Current, log.College) ? "GOING UP" : met ? "GOAL MET" : "GOAL MISSED";
        if (big.Length == 0) return null;
        var small = new List<string>();
        if (goal.Length > 0) small.Add($"The goal was to {goal}." + (judged && s.Job.Current!.Met is { } ok ? Board.MetByGoingUp(s.Job.Current, log.College) ? " You fell short of it, but the club goes up." : ok ? " It was met." : " It was missed." : ""));
        if (judged && !sacked)
            small.Add($"Confidence is {s.Job.Confidence:0} of 100" + (s.Job.SeasonStartSeason == log.Season && s.Job.SeasonStartConfidence is { } from ? $"; {(s.Job.HiredSeason == log.Season ? "you" : "the season")} began at {from:0}." : "."));
        return new Card(Kind.Board, log.College ? "THE ATHLETIC DIRECTOR SAYS" : "THE BOARD SAYS", big, verdict.Length > 0 ? verdict : small[0], string.Join(" ", verdict.Length > 0 ? small : small.Skip(1)));
    }

    // ------------------------------------------------------------------------------------------
    // Next season

    private static Card NextCard(GameSession s, CoachLogSeason log)
    {
        const string Kicker = "NEXT SEASON";
        if (!s.Employed) return new Card(Kind.Next, Kicker, "START AGAIN", "You're looking for a job.", "Clubs that want a coach post their openings on the Board page.");
        string boss = log.College ? "athletic director" : "board";
        string big, line;
        if (s.GoingUp()) (big, line) = ("GOING UP", $"Next season is in the {LeagueAt(s, s.MyLevel - 1)}.");
        else if (s.GoingDown()) (big, line) = ("COME BACK UP", $"The club goes down to the {LeagueAt(s, s.MyLevel + 1)}.");
        else
        {
            big = log.Achieved == SeasonGoal.Title ? "DO IT AGAIN" : s.Job.Current?.Met switch { true => "GO FURTHER", false => "PUT IT RIGHT", _ => "GO AGAIN" };
            line = $"The {boss} sets the next goal when the new season starts.";
        }
        return new Card(Kind.Next, Kicker, big, line, log.College ? Leaving(s) : Deals(s));
    }

    private static string LeagueAt(GameSession s, int level) => level <= 1 ? Brand.Top : s.World[UsaPyramid.LowerTiers[level - 2]].Profile.Name;

    private static string Deals(GameSession s)
    {
        var own = s.HumanTeam.Roster.Where(p => !s.OnLoan(p)).ToList();   // a borrowed man's contract is his own club's
        var up = own.Where(p => s.EndsThisSummer(p, s.HumanTeam)).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        var star = own.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).FirstOrDefault();
        string first = star?.Contract != null && !up.Contains(star) ? $"{star.Name} has {Left(s, star)} left. " : "";
        // Once the summer is under way the list is what is still open: the men you've signed or let go are off it.
        if (s.ContractsCounted(s.HumanTeam)) return (first + (up.Count == 0 ? "" : $"{Plural(up.Count, "contract")} still to decide: {Names(up)}.")).Trim();
        return first + (up.Count == 0 ? "No contract runs out this summer." : $"{Plural(up.Count, "contract")} {(up.Count == 1 ? "runs" : "run")} out this summer: {Names(up)}.");
    }

    /// <summary>College: this season's final-year men, before and after the summer's first day takes them off the roster.</summary>
    private static IReadOnlyList<int> LastYear(GameSession s) => s.Phase == SessionPhase.Offseason
        ? s.GraduatesOf(s.HumanTeam, s.League.Season + 1)?.ToList() ?? new() : s.World.College!.FinalYear(s.HumanTeam).Select(p => p.Id).ToList();

    private static string Leaving(GameSession s)
    {
        var last = LastYear(s).Select(s.AnyPlayer).OfType<Player>().OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        bool gone = s.Phase == SessionPhase.Offseason;
        return last.Count == 0 ? "" : $"{Plural(last.Count, "player")} {(gone ? "graduated" : last.Count == 1 ? "graduates" : "graduate")} this summer: {Names(last)}.";
    }

    // ------------------------------------------------------------------------------------------
    // Words

    private static string Names(IReadOnlyList<Player> list)
    {
        const int shown = 3;
        var names = list.Take(list.Count == shown + 1 ? shown + 1 : shown).Select(p => p.Name).ToList();
        int more = list.Count - names.Count;
        return more > 0 ? $"{string.Join(", ", names)} and {more} more" : names.Count == 1 ? names[0] : $"{string.Join(", ", names.SkipLast(1))} and {names[^1]}";
    }

    /// <summary>The years his contract still has after this summer ("two years").</summary>
    private static string Left(GameSession s, Player p)
    {
        int n = p.Contract!.Years - (s.ContractsCounted(s.HumanTeam) ? 0 : 1);
        return Plural(Math.Max(1, n), "year");
    }

    /// <summary>"Game 6 of the Finals.", "March Madness, the Sweet 16.", "The EuroLeague semi-final."</summary>
    private static string Where(CoachLogSeason log, List<MyGame> games, MyGame g)
    {
        string stage;
        if (log.College)
            stage = g.Group == CollegeWorld.Madness ? g.Stage == CollegeWorld.RoundName(6) ? "the national championship game" : $"{g.Group}, the {g.Stage}"
                : g.Group == CollegeWorld.Nit ? $"the {g.Group}, {g.Stage.ToLowerInvariant()}"
                : ConferenceTournament(g) ? $"the {g.Group}" : g.Group == ScheduleFilter.Conference ? $"a {g.Stage} game" : "a non-conference game";
        else if (!Series(g)) stage = g.Group == ScheduleFilter.Regular ? "the regular season" : $"the {g.Competition}";
        else
        {
            string round = g.Stage.StartsWith("East ", StringComparison.Ordinal) || g.Stage.StartsWith("West ", StringComparison.Ordinal) ? g.Stage[..5] + g.Stage[5..].ToLowerInvariant()
                : g.Stage.StartsWith("Round of", StringComparison.Ordinal) || g.Stage == FinalsShow.Round ? g.Stage : g.Stage.ToLowerInvariant();
            stage = g.Competition == log.League || g.Stage == UsaPyramid.PromotionRound ? $"the {round}" : $"the {g.Competition} {round}";
            var tie = games.Where(x => x.Competition == g.Competition && x.Stage == g.Stage && x.Opponent == g.Opponent).ToList();
            if (tie.Count > 1) return $"Game {tie.IndexOf(g) + 1} of {stage}.";
        }
        return char.ToUpperInvariant(stage[0]) + stage[1..] + ".";
    }

    /// <summary>"BOS 121, OKC 112": the winner first.</summary>
    private static string Score(GameSession s, MyGame g)
    {
        string us = $"{s.HumanTeam.Abbreviation} {g.Us}", them = $"{g.Opponent.Abbreviation} {g.Them}";
        return g.Won ? $"{us}, {them}" : $"{them}, {us}";
    }

    private static TeamBox? Box(MyGame g, bool ours) => g.Result is not { } r ? null : (r.Home.Team == g.Opponent) == ours ? r.Away : r.Home;
    /// <summary>The side's top scorer. A reloaded box can miss men who have left the game world (last year's graduates): then nobody is named.</summary>
    private static PlayerLine? Top(MyGame g, bool ours) => Box(g, ours) is not { } b || b.Lines.Sum(l => l.Points) != b.Points ? null : b.Lines.Where(l => l.Points > 0).OrderByDescending(l => l.Points).ThenBy(l => l.Player.Id).FirstOrDefault();

    /// <summary>The quarter (or half) that decided it: "You won the third quarter 34-18."</summary>
    private static string? BigSpell(MyGame g)
    {
        if (g.Result is not { } r || Box(g, true)?.PointsByPeriod is not { Length: > 0 } us || Box(g, false)?.PointsByPeriod is not { Length: > 0 } them) return null;
        int n = Math.Min(r.Periods, Math.Min(us.Length, them.Length));
        if (n == 0) return null;
        int best = Enumerable.Range(0, n).MaxBy(i => us[i] - them[i]);
        return us[best] - them[best] < BigPeriod ? null : $"You won the {Nth(best + 1).ToLowerInvariant()} {(r.Periods == 2 ? "half" : "quarter")} {us[best]}-{them[best]}.";
    }

    private static string Nth(int n) => FinalFourShow.Nth(n);
    private static string Plural(int n, string word) => $"{n} {word}{(n == 1 ? "" : "s")}";
    private static string F(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    private static string Date(DateOnly d) => d.ToString("MMM d", CultureInfo.InvariantCulture);
    private static string Day(DateOnly d) => Date(d).ToUpperInvariant();
}
