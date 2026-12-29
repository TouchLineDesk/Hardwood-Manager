using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>
/// K75 B (run 439, critic review #34, Danny's pick in <c>danny-choices-dec14-evening</c>): recruiting gets its moments.
/// <list type="bullet">
/// <item><b>An official visit at a chosen home game.</b> Instead of a weekend on campus (which stays, for when there is no
/// game), the coach books one of his program's coming home games for a senior's official visit (the same
/// <see cref="OfficialVisitHours"/>, once). The visit lands after the game: the result and the crowd decide how much it
/// sells. A win by 10 or more in front of a full house sells about 1.5× a plain weekend; a loss in a half-empty gym about
/// 0.6×. On average it is no free bonus (<see cref="VisitResultLift"/>, <see cref="VisitCrowdLift"/>): a good home team with
/// a loud building gains, a struggling one is better off with the weekend. At most <see cref="VisitGuestsPerGame"/> a game.</item>
/// <item><b>National Signing Day</b> (<see cref="SignAll"/>): one message with the class reveal (who signed with you today,
/// who chose elsewhere) and the class-rank race (this morning v tonight, and your class's rank through the year from the
/// Monday marks in <see cref="ClassRace"/>).</item>
/// </list>
/// No random draw: the shared stream and every computer school's recruiting are unchanged.
/// </summary>
public sealed partial class CollegeWorld
{
    /// <summary>Most recruits on an official visit at one home game.</summary>
    public const int VisitGuestsPerGame = 4;

    /// <summary>The home games offered for a visit on the Recruiting page (the next few, by date).</summary>
    public const int VisitGamesShown = 3;

    /// <summary>The result's part of a game visit: a win by 10+ 1.3, a win 1.15, a loss by 5 or fewer 0.9, a bigger loss 0.7.</summary>
    public static double VisitResultLift(int margin) => margin >= 10 ? 1.3 : margin > 0 ? 1.15 : margin >= -5 ? 0.9 : 0.7;

    /// <summary>The crowd's part: a full house (95%+) 1.15, a big crowd (80%+) 1.05, a fair one (65%+) 1.0, else 0.85.</summary>
    public static double VisitCrowdLift(double fill) => fill >= 0.95 ? 1.15 : fill >= 0.8 ? 1.05 : fill >= 0.65 ? 1.0 : 0.85;

    public static string CrowdWord(double fill) => fill >= 0.95 ? "a full house" : fill >= 0.8 ? "a big crowd" : fill >= 0.65 ? "a fair crowd" : "a half-empty gym";

    /// <summary>A campus game's crowd (the fill and the count): the program's tradition and arena, and a big game (a rival, or a
    /// ranked visitor) as the arena's dressing reads it. Before tip-off the visitor's rank is today's; after, the rank it had then.</summary>
    public (double Fill, int Count) CrowdAt(CollegeGame g)
    {
        int seats = Math.Max(2000, Program(g.HomeId)?.ArenaCapacity ?? 0);
        double fill = Program(g.HomeId) is { } home ? CampusFill(home, g.AwayId, g) : ArenaDress.CampusCrowd(40, seats, false);
        return (fill, (int)Math.Round(seats * fill / 10.0) * 10);
    }

    /// <summary>A rival or a ranked visitor: the nights that draw whatever the season.</summary>
    public bool IsBigNight(CollegeGame g) => RivalryOf(g.HomeId, g.AwayId) != null || (g.Played ? g.AwayRank : Rank(g.AwayId)) is <= 25 || IsOpeningNight(g);

    /// <summary>How full a program's gym is: tradition, seats, a big night, and how the season is going. <paramref name="g"/> is the game
    /// (null: an ordinary night now); a played one is read as it stood at tip-off.</summary>
    public double CampusFill(Team home, int awayId, CollegeGame? g = null)
    {
        double tradition = Tradition.TryGetValue(home.Id, out var tr) ? tr : Prestige.GetValueOrDefault(home.Id, 40);
        bool big = g != null ? IsBigNight(g) : awayId != 0 && (RivalryOf(home.Id, awayId) != null || Rank(awayId) is <= 25);
        if (g != null && IsOpeningNight(g)) return 1;   // run 575
        int? rank = g is { Played: true } ? g.HomeRank : Rank(home.Id);
        return ArenaDress.CampusCrowd(tradition, Math.Max(2000, home.ArenaCapacity), big, SeasonCrowd(home.Id, rank, g is { Played: true } ? g.Date : null));
    }

    /// <summary>
    /// H889 (run 560; a 27-7 Murray State drew the same 7,360 from November to March): what the season adds to an ordinary crowd, as a
    /// share of the seats. The record so far, up to <see cref="WinningCrowd"/> for a team winning 85% and down to <see cref="LosingCrowd"/>
    /// for one winning 15%, counting in full after <see cref="CrowdGames"/> games, and a place in the Top 25. Nothing is drawn or saved.
    /// </summary>
    public double SeasonCrowd(int programId, int? rank, DateOnly? before = null)
    {
        int played = 0, won = 0;
        foreach (var g in Season.Games)
        {
            if (!g.Played || g.HomeId != programId && g.AwayId != programId || before is { } day && g.Date >= day) continue;
            played++;
            if (g.WinnerId == programId) won++;
        }
        double form = played == 0 ? 0 : Math.Clamp(((double)won / played - 0.5) / 0.35, -1, 1) * Math.Min(1, played / (double)CrowdGames);
        return form * (form > 0 ? WinningCrowd : LosingCrowd) + (rank is <= 10 ? 0.1 : rank is <= 25 ? 0.06 : 0);
    }

    /// <summary>H895 (run 560): the round of a conference tournament game ("Quarterfinal", "Round 2"), or an event game's kind ("Invitational");
    /// "" for a game that isn't an event's.</summary>
    public string EventRound(CollegeGame g)
    {
        if (g.Event == null) return "";
        if (g.Stage != "Conference tournament") return g.Stage;
        // A full field of four or eight keeps no bracket (AddBracket): its first round is every team in it.
        int slots = Season.Brackets.TryGetValue(g.Event, out var b) ? b.Count : 2 * Season.Games.Count(x => x.Event == g.Event && x.Round == 0);
        return (RoundsOf(slots) - 1 - g.Round) switch { 0 => "Final", 1 => "Semifinal", 2 => "Quarterfinal", _ => $"Round {g.Round + 1}" };
    }

    public const double WinningCrowd = 0.2, LosingCrowd = 0.08;
    public const int CrowdGames = 12;

    /// <summary>The coached program's coming home games a senior could visit for: on campus, not yet played, after today, in his
    /// recruiting window (from <see cref="CommitmentsOpen"/> to before <see cref="SigningDay"/>), with a guest place left.</summary>
    public List<CollegeGame> VisitGames(Team t, Recruit r, DateOnly today) =>
        GamesOf(t.Id).Where(g => g.HomeId == t.Id && !g.IsNeutral() && !g.Played && g.Date > today
                                 && g.Date >= CommitmentsOpen(r.ClassOf) && g.Date < SigningDay(r.ClassOf)
                                 && Guests(t, g.Date) < VisitGuestsPerGame)
                     .OrderBy(g => g.Date).ToList();

    /// <summary>Recruits booked for the coached program's game on a day.</summary>
    public int Guests(Team t, DateOnly day) => Recruits.Values.Count(x => x.CourtedBy == t.Id && x.VisitGame == day);

    /// <summary>Book his official visit for a home game (<see cref="OfficialVisitHours"/> now, once): it lands after the game.</summary>
    public string BookVisit(Team t, Player p, Recruit r, DateOnly today, DateOnly gameDay)
    {
        if (Closed(p, r, today) is { } c) return c;
        if (r.CourtedBy == t.Id && r.VisitGame is { } booked) return $"{p.Name} is already coming to your game on {booked:ddd, MMM d}.";
        if (r.CourtedBy == t.Id && r.OfficialVisit) return $"{p.Name} has already taken his official visit to you.";
        if (today < CommitmentsOpen(r.ClassOf)) return $"Official visits open for the Class of {r.ClassOf} on {CommitmentsOpen(r.ClassOf):MMM d, yyyy}.";
        var g = GamesOf(t.Id).FirstOrDefault(x => x.Date == gameDay && x.HomeId == t.Id && !x.IsNeutral());
        if (g == null || g.Played || g.Date <= today) return $"You have no home game to come to on {gameDay:MMM d}.";
        if (g.Date >= SigningDay(r.ClassOf)) return $"That game is after signing day ({SigningDay(r.ClassOf):MMM d}).";
        if (Guests(t, gameDay) >= VisitGuestsPerGame) return $"{VisitGuestsPerGame} recruits are already coming to that game.";
        Courting(r, t);
        if (Spend(OfficialVisitHours, today) is { } no) return no;
        r.OfficialVisit = true; r.OnBoard = true; r.VisitGame = gameDay;
        var (fill, count) = CrowdAt(g);
        string opp = Program(g.AwayId)?.FullName ?? "the visitors";
        return $"{p.Name} will take his official visit at your game against {opp} on {gameDay:ddd, MMM d}. "
            + $"Expect {CrowdWord(fill)} (about {count:N0}). A win and a loud building sell it best; a loss sells it less than a weekend on campus.";
    }

    /// <summary>After the day's games: the visits booked for today's home game land (or a booking whose game is gone lands as a
    /// plain weekend). Each leaves a <see cref="Recruit.VisitNote"/> for the next results message.</summary>
    public void SettleVisits(Team t, DateOnly today)
    {
        foreach (var (id, r) in Recruits.Where(kv => kv.Value.CourtedBy == t.Id && kv.Value.VisitGame is { } d && d <= today).OrderBy(kv => kv.Value.Rank).ToList())
        {
            var day = r.VisitGame!.Value;
            r.VisitGame = null;
            var p = Prospects.FirstOrDefault(x => x.Id == id);
            if (p == null) continue;
            string who = $"{p.Name} ({StarText(r.Stars)} {p.PrimaryPosition}, No. {r.Rank})";
            if (r.CommittedTo is { } to && to != t.Id && Signed(r, today))
            {
                r.VisitNote = $"{who} had signed with {Program(to)?.FullName ?? "another school"} before his visit, so he didn't come.";
                continue;
            }
            double before = r.Interest;
            var pb = PitchBoard(p, r);
            var g = GamesOf(t.Id).FirstOrDefault(x => x.Date == day && x.HomeId == t.Id && x.Played);
            if (g == null)
            {
                Gain(r, 18 * ContactScale(r), p, t, pb);
                r.VisitNote = $"{who} came for a weekend on campus (the game he was booked for wasn't played): interest {before:0} → {r.Interest:0}.";
                continue;
            }
            int margin = g.HomePts!.Value - g.AwayPts!.Value;
            var (fill, count) = CrowdAt(g);
            double lift = VisitResultLift(margin) * VisitCrowdLift(fill);
            Gain(r, 18 * ContactScale(r) * lift, p, t, pb);
            string opp = Program(g.AwayId)?.FullName ?? "the visitors";
            string result = margin > 0 ? $"beat {opp} {g.HomePts}-{g.AwayPts}" : $"lose to {opp} {g.AwayPts}-{g.HomePts}";
            // H835 (run 550): "interest 37 → 62. It didn't help much." compared the game with a weekend on campus, which nobody can see.
            string cost = margin <= 0 ? "the defeat" : "the quiet gym";
            string verdict = lift < 1 && r.Interest - before >= 10 ? $"The visit went well; {cost} cost it {(lift >= 0.8 ? "a little" : "a good part")}."
                : lift < 1 && r.Interest > before ? $"The visit helped, but {cost} cost it {(lift >= 0.8 ? "a little" : "a good part")}."   // run 560: "interest 12 → 21. It hurt the visit."
                : lift >= 1.25 ? "It sold the visit." : lift >= 1.0 ? "It went well." : lift >= 0.8 ? "It didn't help much." : "It hurt the visit.";
            r.VisitNote = $"{who} watched you {result} in front of {CrowdWord(fill)} of {count:N0}: interest {before:0} → {r.Interest:0}. {verdict}";
        }
    }

    // ------------------------------------------------------------------------------------------
    // National Signing Day and the class-rank race

    /// <summary>The coached program's class rank each Monday of the recruiting year (two classes kept). Saved; older saves start empty.</summary>
    public List<ClassRankMark> ClassRace { get; set; } = new();

    /// <summary>Signing day's signings and losses for the coached program, gathered while <see cref="SignAll"/> runs (not saved).</summary>
    private List<(Player P, Recruit R, Team To)>? _signingDay;

    /// <summary>The coached program's rank in a class's rankings (0: no commitments yet).</summary>
    public static int RankIn(List<(Team Program, int Points, int Commits, int FiveStars, int FourStars)> ranking, int programId) =>
        ranking.FindIndex(x => x.Program.Id == programId) + 1;

    private void MarkClassRace(int cls, DateOnly day)
    {
        if (ManagedProgramId is not { } me) return;
        var ranking = ClassRanking(cls);
        int rank = RankIn(ranking, me);
        ClassRace.RemoveAll(m => m.ClassOf < cls - 1 || (m.ClassOf == cls && m.Date == day));
        ClassRace.Add(new ClassRankMark { ProgramId = me, ClassOf = cls, Date = day, Rank = rank, Points = rank > 0 ? ranking[rank - 1].Points : 0 });
    }

    /// <summary>The coached program's Monday marks for a class, oldest first (a mark from another job's program is left out).</summary>
    public List<ClassRankMark> RaceOf(int programId, int cls) => ClassRace.Where(m => m.ProgramId == programId && m.ClassOf == cls).OrderBy(m => m.Date).ToList();

    /// <summary>"↑3 since Mon" / "↓2 since Mon" / "" : the coached class's move since the last Monday mark before today.</summary>
    public string RaceMove(int programId, int cls, int rankNow, DateOnly today)
    {
        var last = RaceOf(programId, cls).LastOrDefault(m => m.Date < today && m.Rank > 0);
        if (last == null || rankNow <= 0 || last.Rank == rankNow) return "";
        return last.Rank > rankNow ? $"↑{last.Rank - rankNow} since {last.Date:MMM d}" : $"↓{rankNow - last.Rank} since {last.Date:MMM d}";
    }

    private (string Title, string Body) SigningDayStory(Team me, int cls, DateOnly day,
        List<(Team Program, int Points, int Commits, int FiveStars, int FourStars)> morning, List<(Player P, Recruit R, Team To)> today)
    {
        var tonight = ClassRanking(cls);
        var mine = today.Where(x => x.To.Id == me.Id).OrderBy(x => x.R.Rank).ToList();
        var lost = today.Where(x => x.To.Id != me.Id).OrderBy(x => x.R.Rank).ToList();
        var lines = new List<string> { $"National Signing Day, {day:MMMM d, yyyy}: the Class of {cls} signs, and the seniors still uncommitted pick their schools." };
        if (mine.Count > 0)
            lines.Add("Signed with us today:\n" + string.Join("\n", mine.Select(x => $"• {StarText(x.R.Stars)} {x.P.PrimaryPosition} {x.P.Name} (No. {x.R.Rank}, {x.R.HighSchool}, {StateName(x.R.State)})" + (CoachedYouth.TryGetValue(x.P.Id, out var t) ? $", who played for you on {t.Line}" : ""))));
        else lines.Add("Nobody new signed with us today.");
        if (lost.Count > 0)
            lines.Add("Chose elsewhere today:\n" + string.Join("\n", lost.Select(x => $"• {x.P.Name} ({StarText(x.R.Stars)}, No. {x.R.Rank}) signed with {x.To.FullName} (interest in you {x.R.Interest:0}" + (CoachedYouth.ContainsKey(x.P.Id) ? ", though he played for you" : "") + ")")));
        if (lost.Count > 0 && mine.Count == 0 && OpenScholarships(me, cls) <= 0) lines.Add("Our class was already full, so they couldn't choose us.");
        var signed = Recruits.Values.Where(r => r.ClassOf == cls && r.CommittedTo == me.Id).ToList();
        int now = RankIn(tonight, me.Id), was = RankIn(morning, me.Id);
        int five = signed.Count(r => r.Stars == 5), four = signed.Count(r => r.Stars == 4);
        lines.Add(signed.Count == 0 ? "Our class is empty: nobody signed with us in this class."
            : $"Our class: {signed.Count} signed" + (five + four > 0 ? $" ({string.Join(", ", new[] { five > 0 ? $"{five} five-star" : "", four > 0 ? $"{four} four-star" : "" }.Where(x => x.Length > 0))})" : "")
              + $", {tonight[now - 1].Points} points.");
        if (now > 0)
        {
            // The race through the year: the first Monday we were ranked, the turn of the year, this morning, tonight.
            var marks = RaceOf(me.Id, cls).Where(m => m.Rank > 0 && m.Date < day).ToList();
            var steps = new List<string>();
            if (marks.FirstOrDefault() is { } first) steps.Add($"No. {first.Rank} on {first.Date:MMM d}");
            if (marks.LastOrDefault(m => m.Date.Month is 1 or 2) is { } winter && winter != marks.FirstOrDefault()) steps.Add($"No. {winter.Rank} on {winter.Date:MMM d}");
            if (was > 0) steps.Add($"No. {was} this morning");
            steps.Add($"No. {now} tonight");
            lines.Add("Our class rank: " + string.Join(" → ", steps) + ".");
            if (now > 1 && tonight[now - 2].Points - tonight[now - 1].Points is var gap)
                lines.Add(gap > 0 ? $"{gap} points behind {tonight[now - 2].Program.FullName} for No. {now - 1}."
                    : $"Level on points with {tonight[now - 2].Program.FullName}, who rank No. {now - 1} on the tiebreak.");
        }
        string Move(Team t, int i)
        {
            int m = RankIn(morning, t.Id);
            return m == 0 ? "new" : m == i ? "=" : m > i ? $"↑{m - i}" : $"↓{i - m}";
        }
        var race = tonight.Take(5).Select((x, i) => $"{i + 1}. {x.Program.FullName} ({x.Points} pts, {Move(x.Program, i + 1)})").ToList();
        if (now > 5) race.Add($"{now}. {me.FullName} ({tonight[now - 1].Points} pts, {Move(me, now)})");
        if (race.Count > 0) lines.Add("The race tonight (move since this morning): " + string.Join(" · ", race) + ".");
        string title = mine.Count == 0 ? "National Signing Day: nobody new signs with us"
            : $"National Signing Day: {mine.Count} sign{(mine.Count == 1 ? "s" : "")} with us" + (now > 0 ? $", class No. {now}" : "");
        return (title, string.Join("\n", lines));
    }

    /// <summary>The visit notes waiting to be told (marked told).</summary>
    public List<string> TakeVisitNotes(Team t)
    {
        var notes = Recruits.Values.Where(r => r.CourtedBy == t.Id && r.VisitNote != null).OrderBy(r => r.Rank).ToList();
        var said = notes.Select(r => r.VisitNote!).ToList();
        foreach (var r in notes) r.VisitNote = null;
        return said;
    }
}

/// <summary>K75 B (run 439): the coached program's class rank on a Monday of the recruiting year (0: no commitments yet).</summary>
public sealed class ClassRankMark
{
    public int ProgramId { get; set; }
    public int ClassOf { get; set; }
    public DateOnly Date { get; set; }
    public int Rank { get; set; }
    public int Points { get; set; }
}
