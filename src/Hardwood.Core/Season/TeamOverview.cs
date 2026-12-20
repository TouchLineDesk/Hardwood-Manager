using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>O1 (run 328): one header rank chip ("PPG · 3rd · 114.2").</summary>
public sealed record OverviewRank(string Label, string Value, int Rank, int Of, bool Higher)
{
    /// <summary>"3rd of 32", or "" before the first game.</summary>
    public string RankText => Rank <= 0 ? "" : $"{TeamOverview.Ordinal(Rank)} of {Of}";
    /// <summary>Top third good, bottom third bad (for the chip's colour; the rank is always written too, H344).</summary>
    public string Tone => Rank <= 0 || Of < 3 ? "" : Rank <= Math.Ceiling(Of / 3.0) ? "good" : Rank > Of - Math.Ceiling(Of / 3.0) ? "bad" : "";
}

/// <summary>An owner's (or AD's) trait as a 1–20 bar with its word.</summary>
public sealed record OverviewTrait(string Label, int Value, string Tip)
{
    public string Word => Value <= Jobs.Owner.CarefulLine ? "Low" : Value >= Jobs.Owner.WinNowLine ? "High" : "Average";
}

/// <summary>One award's winners for this club ("MVP": 2025-26 · Name).</summary>
public sealed record OverviewAward(string Name, IReadOnlyList<(string Season, string Winner)> Winners)
{
    public int Count => Winners.Count;
}

/// <summary>
/// O1 (run 328, Danny's `danny-team-overview-tactics-dec4`): everything the Team page's Overview tab shows, read from what the
/// world records. View only. A fact the world has no data for is left out, never filled in (#O-c): a club abroad or in the
/// pyramid has no record of past seasons' tables, so its all-time record is this season's.
/// </summary>
public sealed class TeamOverview
{
    public required Team Team { get; init; }
    public bool College { get; init; }
    public string Record { get; init; } = "";
    public string Streak { get; init; } = "";
    public List<OverviewRank> Ranks { get; init; } = new();
    public List<(string Label, string Value)> Info { get; init; } = new();
    public string BossTitle { get; init; } = "Owner";
    public string BossName { get; init; } = "";
    public string BossStyle { get; init; } = "";
    public List<OverviewTrait> Traits { get; init; } = new();
    public List<(string Label, string Value)> Numbers { get; init; } = new();
    public List<OverviewAward> Awards { get; init; } = new();
    public List<string> TitleSeasons { get; init; } = new();
    public List<(string Number, string Name)> Retired { get; init; } = new();

    private const string CompetitionSeasonRegular = World.CompetitionSeason.RegularSeason;   // "Regular season", the NABL's stage too

    public static string Ordinal(int n) => n + (n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    /// <summary>Fan support in words from the fan base (0–100).</summary>
    public static string FanWord(double fanBase) => fanBase < 35 ? "Low" : fanBase < 55 ? "Average" : fanBase < 75 ? "High" : "Passionate";

    public static TeamOverview Build(GameSession s, Team t)
    {
        bool program = s.IsCollegeProgram(t);
        var cw = s.World.College;
        var home = LeagueBook.HomeOf(s, t);
        var table = home?.Table() ?? new List<BookTableRow>();
        var mine = table.FirstOrDefault(r => r.Team == t);

        // ---- the header: record, streak and ranks within the club's own league.
        string record = mine == null ? "" : $"{mine.W}-{mine.L}";
        string streak = "";
        var games = home?.Games() ?? new List<BookGame>();
        if (home != null)
        {
            var played = games.Where(g => g.Played && g.Involves(t)).OrderBy(g => g.Date).ToList();
            if (played.Count > 0)
            {
                bool Won(BookGame g) => g.Home == t ? g.HomePts > g.AwayPts : g.AwayPts > g.HomePts;
                bool last = Won(played[^1]);
                int n = 0;
                for (int i = played.Count - 1; i >= 0 && Won(played[i]) == last; i--) n++;
                streak = $"{(last ? "W" : "L")}{n}";
            }
        }
        var ranks = new List<OverviewRank>();
        if (home != null && table.Count > 0)
        {
            var stats = home.Stats();
            var teams = table.Select(r => r.Team).Distinct().ToList();
            // Points from the games played (the college table carries no points), games from the same list.
            var gp = teams.ToDictionary(x => x, _ => 0);
            var forPts = teams.ToDictionary(x => x, _ => 0.0);
            var agPts = teams.ToDictionary(x => x, _ => 0.0);
            // The pros' per-game numbers are the regular season's (the NABL's player stats are; a playoff run would otherwise
            // lower a club's APG and RPG). College stats count every game, so college does too (review, run 328).
            foreach (var g in games.Where(g => g.Played && (program || g.Stage == CompetitionSeasonRegular)))
            {
                if (gp.ContainsKey(g.Home)) { gp[g.Home]++; forPts[g.Home] += g.HomePts!.Value; agPts[g.Home] += g.AwayPts!.Value; }
                if (gp.ContainsKey(g.Away)) { gp[g.Away]++; forPts[g.Away] += g.AwayPts!.Value; agPts[g.Away] += g.HomePts!.Value; }
            }
            double Per(Team x, double total) => gp.TryGetValue(x, out var g) && g > 0 ? total / g : double.NaN;
            var pf = teams.ToDictionary(x => x, x => Per(x, forPts[x]));
            var pa = teams.ToDictionary(x => x, x => Per(x, agPts[x]));
            var byTeam = stats.GroupBy(st => st.TeamId).ToDictionary(g => g.Key, g => (Ast: g.Sum(x => x.Ast), Reb: g.Sum(x => x.Reb)));
            var ast = teams.ToDictionary(x => x, x => Per(x, byTeam.TryGetValue(x.Id, out var v) ? v.Ast : 0));
            var reb = teams.ToDictionary(x => x, x => Per(x, byTeam.TryGetValue(x.Id, out var v) ? v.Reb : 0));
            ranks.Add(Rank("PPG", pf, t, true, v => v.ToString("0.0")));
            ranks.Add(Rank("Opp PPG", pa, t, false, v => v.ToString("0.0")));
            ranks.Add(Rank("APG", ast, t, true, v => v.ToString("0.0")));
            ranks.Add(Rank("RPG", reb, t, true, v => v.ToString("0.0")));
            if (!program && t.Money.Ready)
            {
                long Payroll(Team x) => ContractMarket.Payroll(x);   // run 488: with its part of the wages of players away on loan
                var pay = teams.Where(x => x.Money.Ready).ToDictionary(x => x, x => (double)Payroll(x));
                var room = teams.Where(x => x.Money.Ready).ToDictionary(x => x, x => (double)(x.Money.WageBudget - Payroll(x)));
                ranks.Add(Rank("Payroll", pay, t, true, v => Budgets.Money((long)v), always: true));
                ranks.Add(Rank("Budget room", room, t, true, v => v < 0 ? $"−{Budgets.Money((long)-v)}" : Budgets.Money((long)v), always: true));
            }
        }

        // ---- team information.
        var info = new List<(string, string)>
        {
            ("City", t.City),
            ("Name", t.Name.Length > 0 ? t.Name : t.FullName),
            ("Abbreviation", t.Abbreviation),
            ("Fan support", $"{FanWord(t.Money.FanBase)} ({t.Money.FanBase:0})"),
        };
        if (!program && s.FoundedOf(t) is { } founded) info.Add(("Founded", founded.ToString()));   // run 490 (L7): a made-up lower club's
        if (World.RealClubs.ArenaOf(t) is { } arena) info.Add(("Arena", arena));
        info.Add(("Capacity", t.ArenaCapacity.ToString("N0")));
        if (program && cw != null && cw.ConferenceOf.TryGetValue(t.Id, out var ck)
            && Hardwood.Core.College.CollegeWorld.Conferences.FirstOrDefault(c => c.Key == ck) is { } conf)
            info.Add(("Conference", conf.Name));
        else if (s.League.Teams.Contains(t)) info.Add(("Division", $"{t.Conference} · {t.Division}"));
        if (home != null) info.Add(("League", home.Name));

        // ---- the owner (college: the athletic director). Spending and patience are his traits; the other two are derived
        // from them (#O-b), since owners have no such traits of their own yet.
        var o = t.Owner;
        int Clamp(double v) => (int)Math.Clamp(Math.Round(v), 1, 20);
        var traits = new List<OverviewTrait>
        {
            new("Willingness to spend", Clamp(o.Ambition), "His ambition: how much of the revenue he lets you spend"),
            new("Desire to win", Clamp(o.Ambition * 0.6 + (21 - o.Patience) * 0.4), "From his ambition and his patience"),
            new("Patience", Clamp(o.Patience), "How long he waits for results"),
            new("Desire for superstars", Clamp(o.Ambition * 0.6 + Math.Clamp(t.Money.FanBase, 0, 100) / 100.0 * 20 * 0.4), "From his ambition and the size of the market"),
        };

        // ---- by the numbers, titles and awards.
        var numbers = new List<(string, string)>();
        var titles = new List<(int Year, string Line)>();
        var awards = new List<OverviewAward>();
        var retired = new List<(string, string)>();
        string Season(int y) => $"{y}-{(y + 1) % 100:00}";
        string Pct(int w, int l) => w + l == 0 ? "-" : ((double)w / (w + l)).ToString(".000");

        if (program && cw != null)
        {
            int w = 0, l = 0, seasons = 0;
            foreach (var a in cw.Awards)
                if (a.Records.TryGetValue(t.Id, out var r) && r.Length >= 2 && r[0] + r[1] > 0) { w += r[0]; l += r[1]; seasons++; }
            bool current = mine != null && mine.G > 0 && !cw.Awards.Any(a => a.Year == cw.Season.Year);
            if (current) { w += mine!.W; l += mine.L; seasons++; }
            var past = cw.PastOf(t);
            numbers.Add(("Record", seasons == 0 ? "-" : $"{w}-{l}"));
            numbers.Add(("Win %", Pct(w, l)));
            numbers.Add(("Seasons", seasons.ToString()));
            numbers.Add((cw.IsReal ? "NCAA tournaments" : "Tournaments", past.Appearances.ToString()));
            numbers.Add(("Final Fours", past.FinalFours.ToString()));
            numbers.Add(("Championships", past.Titles.ToString()));
            // Title years are tournament years (2015 = the 2014-15 season), as RealTournament.Season reads them (review, run 328).
            foreach (var y in past.TitleYears) titles.Add((y, $"{Season(y - 1)} · National champions"));

            var poy = new List<(string, string)>(); var dpoy = new List<(string, string)>(); var fr = new List<(string, string)>();
            var aa = new List<(string, string)>(); var coy = new List<(string, string)>();
            var mop = new List<(string, string)>(); var cpoy = new List<(string, string)>();   // H507 (run 371)
            foreach (var a in cw.Awards.OrderByDescending(a => a.Year))
            {
                bool Ours(int pid) => a.ProgramOf.TryGetValue(pid, out var tid) && tid == t.Id;
                if (a.PlayerOfYearId is { } p1 && Ours(p1)) poy.Add((Season(a.Year), a.NameOf(p1)));
                if (a.DefensiveId is { } p2 && Ours(p2)) dpoy.Add((Season(a.Year), a.NameOf(p2)));
                if (a.FreshmanId is { } p3 && Ours(p3)) fr.Add((Season(a.Year), a.NameOf(p3)));
                if (a.OutstandingId is { } p4 && Ours(p4)) mop.Add((Season(a.Year), a.NameOf(p4)));
                foreach (var pid in a.ConferencePlayer.Values.Where(Ours)) cpoy.Add((Season(a.Year), a.NameOf(pid)));
                foreach (var pid in a.AllAmerica.SelectMany(x => x).Where(Ours)) aa.Add((Season(a.Year), a.NameOf(pid)));
                if (a.CoachProgramId == t.Id && a.CoachName.Length > 0) coy.Add((Season(a.Year), a.CoachName));
            }
            awards.Add(new("Player of the Year", poy));
            awards.Add(new("Defensive Player of the Year", dpoy));
            awards.Add(new("Freshman of the Year", fr));
            awards.Add(new("Most Outstanding Player", mop));
            awards.Add(new("Conference Player of the Year", cpoy));
            awards.Add(new("All-Americans", aa));
            awards.Add(new("Coach of the Year", coy));
            var book = cw.LegacyOf(t.Id);
            retired.AddRange(book.Rafters.Select(h => (h.Jersey!.Value.ToString(), h.Name)));
        }
        else
        {
            bool nba = s.League.Teams.Contains(t);
            var lg = s.League;
            // Run 490 (L7): a lower US club's book keeps its seasons in the pyramid (from the summer after this career began).
            var club = nba ? null : s.ClubBookOf(t);
            int w = 0, l = 0, seasons = 0;
            if (nba)
                foreach (var h in lg.History)
                    foreach (var (tid, hw, hl) in h.Records)
                        if (tid == t.Id) { w += hw; l += hl; seasons++; }
            bool currentCounted = nba && lg.History.Any(h => h.Season == lg.Season);
            if (club != null)
            {
                // Review: a relegated franchise keeps its top-league seasons in the record too.
                foreach (var h in lg.History)
                    foreach (var (tid, hw, hl) in h.Records)
                        if (tid == t.Id) { w += hw; l += hl; seasons++; }
                w += club.Wins; l += club.Losses; seasons += club.Years.Count;
                currentCounted = home != null && club.Years.Any(y => $"{y.Season}-{(y.Season + 1) % 100:00}" == home.Season);
            }
            if (mine != null && mine.G > 0 && !currentCounted) { w += mine.W; l += mine.L; seasons++; }
            bool allTime = nba || club is { Years.Count: > 0 } || lg.History.Any(h => h.Records.Any(r => r.teamId == t.Id));
            numbers.Add((allTime ? "Record" : "Record (this season)", seasons == 0 ? "-" : $"{w}-{l}"));
            numbers.Add(("Win %", Pct(w, l)));
            if (allTime) numbers.Add(("Seasons", seasons.ToString()));
            if (club != null)
            {
                // Promotions and relegations from the pyramid leagues' own books (run 473), named in the honours list.
                int ups = 0, downs = 0;
                foreach (var c in s.World.Competitions.Where(c => World.UsaPyramid.IsPyramid(c.Key)))
                    foreach (var h in c.History.Where(h => h.Book != null))
                    {
                        if (h.Book!.Up.Any(x => x.Id == t.Id)) { ups++; titles.Add((h.Season, $"{Season(h.Season)} · Promoted from {(c.Profile.Name.StartsWith("The ") ? c.Profile.Name : "the " + c.Profile.Name)}")); }
                        if (h.Book.Down.Any(x => x.Id == t.Id)) downs++;
                    }
                numbers.Add(("Promotions", ups.ToString()));
                numbers.Add(("Relegations", downs.ToString()));
            }
            int finals = 0;
            foreach (var h in lg.History)
            {
                if (h.ChampionTeamId == t.Id) { titles.Add((h.Season, $"{Season(h.Season)} · {Names.Brand.Top}")); finals++; }
                else if (h.RunnerUpTeamId == t.Id) finals++;
            }
            foreach (var c in s.World.Competitions)
                foreach (var h in c.History)
                {
                    if (h.ChampionId == t.Id) { titles.Add((h.Season, $"{Season(h.Season)} · {c.Profile.Name}")); finals++; }
                    else if (h.RunnerUpId == t.Id) finals++;
                }
            numbers.Add(("Finals", finals.ToString()));
            numbers.Add(("Championships", titles.Count(x => !x.Line.Contains(" · Promoted from ")).ToString()));

            if (nba)
            {
                var mvp = new List<(string, string)>(); var dpoy = new List<(string, string)>(); var roy = new List<(string, string)>();
                var six = new List<(string, string)>(); var fmvp = new List<(string, string)>(); var coy = new List<(string, string)>();
                foreach (var h in lg.History.OrderByDescending(h => h.Season))
                {
                    string y = Season(h.Season);
                    if (h.Awards is { } a)
                    {
                        void Take(List<VoteLine> votes, List<(string, string)> into)
                        { if (votes.FirstOrDefault() is { } v && v.Team == t.Abbreviation) into.Add((y, v.Name)); }
                        Take(a.MvpVoting, mvp); Take(a.DpoyVoting, dpoy); Take(a.RoyVoting, roy); Take(a.SixthManVoting, six);
                        if (a.CoachOfYearTeamId == t.Id) coy.Add((y, a.CoachOfYearName.Length > 0 ? a.CoachOfYearName : "-"));
                    }
                    if (h.ChampionTeamId == t.Id && h.FinalsMvpPlayerId is { } fid && s.AnyPlayer(fid) is { } fp) fmvp.Add((y, fp.Name));
                }
                awards.Add(new("MVP", mvp));
                awards.Add(new("Defensive Player of the Year", dpoy));
                awards.Add(new("Rookie of the Year", roy));
                awards.Add(new("Sixth Man of the Year", six));
                awards.Add(new("Finals MVP", fmvp));
                awards.Add(new("Coach of the Year", coy));
            }
            if (club != null)
            {
                // Run 490: each league's MVP from its book (run 473), for a lower club's own men.
                var mvps = new List<(string, string)>();
                foreach (var c in s.World.Competitions.Where(c => World.UsaPyramid.IsPyramid(c.Key)))
                    foreach (var h in c.History.Where(h => h.Book?.Mvp is { } m && m.TeamId == t.Id))
                        mvps.Add((Season(h.Season), $"{h.Book!.Mvp!.Name} ({c.Profile.Short})"));
                awards.Add(new("League MVP", mvps.OrderByDescending(x => x.Item1).ToList()));
            }
            foreach (var pid in s.RetiredNumbersOf(t))
                if (s.AnyPlayer(pid) is { } rp)
                    retired.Add(("", rp.Name + (s.League.Honours.Statues.TryGetValue(t.Id, out var st) && st.Contains(pid) ? " · statue" : "")));   // run 453
        }

        return new TeamOverview
        {
            Team = t, College = program, Record = record, Streak = streak, Ranks = ranks, Info = info,
            BossTitle = program ? "Athletic director" : "Owner", BossName = o.Name, BossStyle = o.Style,
            Traits = traits, Numbers = numbers, Awards = awards,
            TitleSeasons = titles.OrderByDescending(x => x.Year).Select(x => x.Line).ToList(), Retired = retired,
        };
    }

    private static OverviewRank Rank(string label, Dictionary<Team, double> values, Team t, bool higher, Func<double, string> fmt, bool always = false)
    {
        if (!values.TryGetValue(t, out var mine) || double.IsNaN(mine)) return new(label, always && values.TryGetValue(t, out var m) ? fmt(m) : "-", 0, 0, higher);
        var valid = values.Values.Where(v => !double.IsNaN(v)).ToList();
        int rank = 1 + valid.Count(v => higher ? v > mine + 1e-9 : v < mine - 1e-9);
        return new(label, fmt(mine), rank, valid.Count, higher);
    }
}
