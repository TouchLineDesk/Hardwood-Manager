using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.People;

/// <summary>One retired player's life after playing (W4, run 243): his career as it stood when he retired, and the job he
/// took, if any.</summary>
public sealed class SecondCareer
{
    public int PlayerId { get; set; }
    public string Name { get; set; } = "";
    /// <summary>The summer (July year) he joined the book: the summer he retired, or the first summer this build saw him.</summary>
    public int Retired { get; set; }
    /// <summary>His playing career ("9 seasons, 1 title, 12.4 ppg, mostly with the Boston Celtics").</summary>
    public string Career { get; set; } = "";
    /// <summary>"played his last season for you" or "a Duke graduate", when he's one of yours; "" otherwise.</summary>
    public string Yours { get; set; } = "";
    /// <summary>Null while he has no job; "staff" (a staff post) or "head coach".</summary>
    public string? Job { get; set; }
    /// <summary>The staff member he became (a staff job), or null.</summary>
    public int? StaffId { get; set; }
    /// <summary>The job's title ("Assistant coach", "Head coach").</summary>
    public string Role { get; set; } = "";
    /// <summary>A head coach's bench: the invented name he took it from (it stays spoken for while he holds the bench, so the
    /// name draws run as before).</summary>
    public string? DrawnName { get; set; }
    /// <summary>The summer or season (year) he took the job.</summary>
    public int JobYear { get; set; }
    /// <summary>The club the inbox has told you about (a staff post's club, or the bench he took); null until told.</summary>
    public int? ToldTeamId { get; set; }
    /// <summary>Whether the inbox has told you about the job (a market candidate who is yours is told once, unsigned).</summary>
    public bool ToldOnMarket { get; set; }

    /// <summary>Career ties step 6: the system and scheme he played in under you (his last season with your club, or his
    /// college seasons with you), kept the summer he retired; a bench of his leans to them. Null when he never played for you,
    /// or when the game doesn't know what you ran then.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public Hardwood.Core.Model.OffensiveSystem? LeanSystem { get; set; }
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public Hardwood.Core.Model.DefensiveScheme? LeanScheme { get; set; }
    /// <summary>"played his last season for you", "played for you at Duke Blue Devils, 2027-29": where he learned it.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? LeanFrom { get; set; }

    [System.Text.Json.Serialization.JsonIgnore] public bool IsYours => Yours.Length > 0;
}

/// <summary>Every retired player who could work in the game again (saved as JSON in meta <c>second_careers</c>; older saves
/// start empty and fill from <see cref="League.Retired"/> the next summer).</summary>
public sealed class SecondCareerBook
{
    public List<SecondCareer> People { get; set; } = new();
    /// <summary>Summers already worked through (each summer's market is filled once).</summary>
    public List<int> Summers { get; set; } = new();

    public SecondCareer? Of(int playerId) => People.FirstOrDefault(x => x.PlayerId == playerId);
    public SecondCareer? OfStaff(int staffId) => People.FirstOrDefault(x => x.StaffId == staffId);
    public SecondCareer? Coach(string name) => People.FirstOrDefault(x => x.Job == "head coach" && x.Name == name);
}

/// <summary>
/// W4 of `claude/world-stories-plan.md`, former players get new jobs. Each summer the save's retirees with a long career join
/// a book (real players too, as FM does: a job is an event in the save like a signing, with no words put in anyone's mouth;
/// #1267, Danny's veto).
/// Some of them become the summer's new staff candidates (assistant, development and strength coaches and scouts, never the
/// physio), and some later fill a head coach's bench that would have gone to an invented name. Yours come first.
/// No random draw and no change to any rating: a staff candidate keeps the ratings, age, pay and contract the market drew for
/// him and takes only the player's name, and only when their ages match (so every later draw runs as before); a bench takes
/// a former player when a hash of the save's seed and the drawn name says so.
/// </summary>
public static class SecondCareers
{
    /// <summary>A career long enough to be remembered: at least this many seasons and games in this save.</summary>
    public const int MinSeasons = 3, MinGames = 150;
    /// <summary>At most this many staff candidates a summer are former players.</summary>
    public const int MaxStaffPerSummer = 3;
    /// <summary>A former player is a head coach no sooner than this many summers after he retired, and no older than <see cref="MaxCoachAge"/>.</summary>
    public const int CoachWait = 2, MinCoachAge = 36, MaxCoachAge = 62, MaxStaffAge = 60;
    /// <summary>The share of new head coaches (in percent) who are former players, while any are waiting.</summary>
    public const int CoachShare = 25;

    /// <summary>Can this retiree work in the game (a long enough career: a real player's counts his real past, which seeds
    /// <see cref="League.Careers"/>; a generated player's counts this save)?</summary>
    public static bool CanWork(League league, Player p) =>
        league.Careers.TryGetValue(p.Id, out var c) && c.Seasons >= MinSeasons && c.Games >= MinGames;

    /// <summary>A real player (his career began before the save, so only its totals are known here).</summary>
    public static bool IsReal(Player p) => RealWorld.RealNames.IsRealPlayer(p.Name) || RealWorld.RealCareers.Players.ContainsKey(p.Name);

    /// <summary>His career for the news. A real player's names no club and no titles (the save knows only his totals and
    /// his MVPs before it began): "21 seasons, 4 MVPs, 27.1 ppg".</summary>
    public static string CareerOf(Player p, CareerTotals c, Func<int, string?> teamName)
    {
        if (!IsReal(p)) return Lineage.CareerLine(c, teamName);
        var bits = new List<string>();
        if (RealWorld.RealCareers.SeasonsText(p.Name, c) is { Length: > 0 } seasons) bits.Add(seasons);   // H1006
        if (c.Mvps > 0) bits.Add($"{c.Mvps} MVP{(c.Mvps == 1 ? "" : "s")}");
        if (RealWorld.RealCareers.PpgKnown(p.Name, c)) bits.Add($"{c.Ppg:F1} ppg");   // H782 (run 540)
        return string.Join(", ", bits);
    }

    /// <summary>The roles a former player takes: not the physio (a medical job).</summary>
    public static bool Fits(StaffRole r) => r != StaffRole.Physio;

    /// <summary>H251 (run 248): a star (an MVP, an All-Star, All-League, or a long great career) coaches: an assistant's or
    /// a development job, never the fitness post or the scouting desk (Kevin Durant joined the Cavaliers as their strength
    /// coach).</summary>
    public static bool IsStar(CareerTotals? c) => c != null && (c.Mvps > 0 || c.AllStars > 0 || c.AllLeague > 0 || c.HallScore >= StarHallScore);
    public const double StarHallScore = 20;
    public static bool Fits(StaffRole r, bool star) => Fits(r) && (!star || r is StaffRole.AssistantCoach or StaffRole.DevelopmentCoach);

    /// <summary>New retirees join the book. <paramref name="yours"/> says how a retiree is one of yours ("" if not).</summary>
    public static List<SecondCareer> Enrol(League league, SecondCareerBook book, int summer, Func<Player, string> yours, Func<int, string?> teamName)
    {
        var added = new List<SecondCareer>();
        var known = new HashSet<int>(book.People.Select(x => x.PlayerId));
        foreach (var p in league.Retired)
        {
            if (known.Contains(p.Id) || !CanWork(league, p)) continue;
            var sc = new SecondCareer
            {
                PlayerId = p.Id, Name = p.Name, Retired = summer,
                Career = CareerOf(p, league.Careers[p.Id], teamName), Yours = yours(p),
            };
            book.People.Add(sc);
            added.Add(sc);
        }
        return added;
    }

    /// <summary>Order of the call: yours first, then the best careers, then by id (stable).</summary>
    private static IEnumerable<SecondCareer> Queue(League league, IEnumerable<SecondCareer> people) =>
        people.OrderByDescending(x => x.IsYours)
              .ThenByDescending(x => league.Careers.TryGetValue(x.PlayerId, out var c) ? c.HallScore : 0)
              .ThenBy(x => x.PlayerId);

    /// <summary>
    /// The summer's new staff candidates (<paramref name="fresh"/>, already on the market) take former players' names: a
    /// candidate in a role that fits whose age today is the former player's age. Returns the former players placed.
    /// </summary>
    public static List<(SecondCareer Who, Staff Staff)> ToStaff(League league, SecondCareerBook book, IReadOnlyList<Staff> fresh,
                                                              DateOnly today, Func<int, Player?> player)
    {
        var placed = new List<(SecondCareer, Staff)>();
        var used = new HashSet<int>(book.People.Where(x => x.StaffId != null).Select(x => x.StaffId!.Value));
        foreach (var sc in Queue(league, book.People.Where(x => x.Job == null)))
        {
            if (placed.Count >= MaxStaffPerSummer) break;
            if (player(sc.PlayerId) is not { } p || p.Age(today) > MaxStaffAge) continue;
            int age = p.Age(today);
            bool star = IsStar(league.Careers.GetValueOrDefault(sc.PlayerId));
            var st = fresh.Where(s => !used.Contains(s.Id) && s.TeamId == null && Fits(s.Role, star) && s.Age(today) == age)
                          .OrderBy(s => s.Id).FirstOrDefault();
            if (st == null) continue;
            st.FirstName = p.FirstName; st.LastName = p.LastName;
            sc.Job = "staff"; sc.StaffId = st.Id; sc.Role = Staff.RoleName(st.Role); sc.JobYear = today.Year;
            used.Add(st.Id);
            placed.Add((sc, st));
        }
        return placed;
    }

    /// <summary>
    /// A bench about to go to <paramref name="drawn"/> (an invented name) goes to a former player instead when the hash says
    /// so and one is waiting (retired <see cref="CoachWait"/>+ summers ago, aged 36–62, not on a bench or a staff). Returns
    /// him, already marked as a head coach, or null.
    /// </summary>
    public static SecondCareer? ForBench(League league, SecondCareerBook book, string drawn, ulong seed, DateOnly today,
                                         Func<int, Player?> player, Func<string, bool> taken)
    {
        if (book.People.Count == 0) return null;
        if (MediaCast.Hash($"{seed}:w4:{today.Year}:{drawn}") % 100 >= CoachShare) return null;
        foreach (var sc in Queue(league, book.People.Where(x => x.Job == null && x.Retired + CoachWait <= today.Year)))
        {
            if (player(sc.PlayerId) is not { } p || p.Age(today) is < MinCoachAge or > MaxCoachAge || taken(sc.Name)) continue;
            if (!StarReady(league, sc, seed, today)) continue;
            sc.Job = "head coach"; sc.Role = "Head coach"; sc.JobYear = today.Year; sc.DrawnName = drawn;
            return sc;
        }
        return null;
    }

    /// <summary>
    /// H364 (run 448, seen 21×): newly retired stars walked straight into head coaches' benches (LeBron James at the Golden
    /// State Warriors two summers after he stopped, Kawhi Leonard at the 76ers, Draymond Green at Bursaspor), because the
    /// queue puts the best careers first and the only wait was <see cref="CoachWait"/>. A star who has lived on the court
    /// rarely wants the job: only <see cref="StarCoachShare"/>% of them ever take a bench (a stable hash of the save's seed
    /// and the player, no random number), and not before <see cref="StarCoachWait"/> summers away from the game (Jason Kidd,
    /// Steve Nash and Chauncey Billups took 1, 8 and 8). Everyone else is as before. True for anyone who isn't a star.
    /// </summary>
    public static bool StarReady(League league, SecondCareer sc, ulong seed, DateOnly today)
    {
        if (!IsStar(league.Careers.GetValueOrDefault(sc.PlayerId))) return true;
        return sc.Retired + StarCoachWait <= today.Year && MediaCast.Hash($"{seed}:star-coach:{sc.PlayerId}") % 100 < StarCoachShare;
    }
    /// <summary>H364 (run 448): summers a star waits before a head coach's bench, and the share (percent) of stars who ever take one.</summary>
    public const int StarCoachWait = 5, StarCoachShare = 20;

    /// <summary>"Marcus Bell (9 seasons, 12.4 ppg, mostly with the Boston Celtics; he played his last season for you)".</summary>
    public static string Who(SecondCareer sc) => string.Join("; ", new[] { CareerWords(sc), sc.IsYours ? sc.Yours : "" }.Where(x => x.Length > 0)) is { Length: > 0 } past ? $"{sc.Name} ({past})" : sc.Name;

    /// <summary>His career as kept, without the seasons and the average of a real man whose earlier years aren't on record (H1006, bug run B1: a save
    /// made before then keeps "3 seasons, 8.8 ppg" for Luke Kennard).</summary>
    public static string CareerWords(SecondCareer sc) => !RealWorld.RealCareers.Unrecorded(sc.Name) ? sc.Career
        : string.Join(", ", sc.Career.Split(", ").Where(x => x.Length > 0 && !x.EndsWith(" season") && !x.EndsWith(" seasons") && !x.EndsWith(" ppg")));

    /// <summary>The short line on a staff card: "Former player · 9 seasons" or "Former player · played for you".</summary>
    public static string CardLine(SecondCareer sc) =>
        "Former player" + ((sc.IsYours ? sc.Yours.StartsWith("he played") ? "played for you" : sc.Yours : CareerWords(sc).Split(',')[0]) is { Length: > 0 } past ? " · " + past : "");
}
