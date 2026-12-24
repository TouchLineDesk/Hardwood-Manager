using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Honours at the arena (Danny's `danny-choices-dec16`, run 453; the first of the living-universe nights). The summer
/// decides the honours (<see cref="Offseason"/>'s Hall class and retired numbers, unchanged); each is now told on its own
/// night: the Hall's induction in early September (each inductee's short speech line), a jersey raised to the rafters at
/// the club's first home game of the season, and a statue for the very greatest after the new year. News budget
/// (`danny-safeguards-dec14`): the summer's honours message (every pro career, every summer) is gone; a night reaches the
/// inbox only when it's your club, your opponent that night, or a man who played for you; the rest ride in the digest.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The summer: one night per honour the summer decided, and the Hall's class announced in the digest.</summary>
    private void PlanHonourNights()
    {
        KeepClubBooks(); // run 490 (L7): the pyramid's season into its clubs' books; their retired legends' numbers
        KeepLowerCareers(); // run 493 (L9): the pyramid's season into its men's lower-league careers
        PlanAnniversary(); // run 490: your club's 25th, 50th or 75th season
        var rep = Offseason!.Report;
        var book = League.Honours;
        int year = Offseason.Season + 1;
        if (rep.HallOfFame.Count > 0)
        {
            var day = HonourNights.HallDay(year);
            book.Nights.Add(new HonourNight { Kind = "hall", PlayerIds = rep.HallOfFame.Select(p => p.Id).ToList(), Year = year, From = day });
            PostWorld($"Hall of Fame: the class of {year} is announced",
                $"{NameList(rep.HallOfFame.Select(p => p.Name).ToList())} {(rep.HallOfFame.Count == 1 ? "is" : "are")} voted into the Hall of Fame; "
                + $"the class is enshrined on {day:MMMM d}.\n\n" + string.Join("\n", rep.HallOfFame.Select(h => HallOfFameLine(h, League.Careers[h.Id]))));
        }
        foreach (var (p, team) in rep.RetiredNumbers)
        {
            book.Nights.Add(new HonourNight { Kind = "jersey", ClubId = team.Id, PlayerIds = { p.Id }, Year = year, From = new DateOnly(year, 9, 1) });
            if (League.Careers.TryGetValue(p.Id, out var c) && c.HallScore >= HonourNights.StatueLine)
                book.Nights.Add(new HonourNight { Kind = "statue", ClubId = team.Id, PlayerIds = { p.Id }, Year = year, From = HonourNights.StatueFrom(year) });
        }
    }

    /// <summary>Each day: the nights whose day has come. A club's night waits for its home game (played today).</summary>
    private void HonourNightsDay() => RunHonourNights(jump: false);

    /// <summary>The summer's jump to the new season: the Hall's induction night it passed is told, dated its Saturday.</summary>
    private void HonourNightsOverSummer() => RunHonourNights(jump: true);

    private void RunHonourNights(bool jump)
    {
        var book = League.Honours;
        if (book.Nights.Count == 0) return;
        foreach (var n in book.Nights.Where(n => n.On == null && Today >= n.From).ToList())
        {
            // Review: a night is marked told only when it can be told (a man the save no longer has waits, then drops).
            if (n.Kind == "hall") { if (TellHallNight(n, jump ? n.From : Today)) n.On = jump ? n.From : Today; continue; }
            if (jump) continue;   // a club's night waits for its home game
            var g = Schedule.FirstOrDefault(x => x.Date == Today && x.Home.Id == n.ClubId && Results.ContainsKey(x.Index));
            Team? home = g?.Home, away = g?.Away;
            // Run 490 (L7): a lower club's night waits for its home game in its own league (or a cup), played today.
            if (g == null && WorldHomeGameToday(n.ClubId, played: true) is { } f && World.TeamById(f.HomeId) is { } h && World.TeamById(f.AwayId) is { } a)
            { home = h; away = a; }
            if (home == null || away == null) continue;
            if (!TellClubNight(n, home, away)) continue;
            n.On = Today; n.OpponentId = away.Id;
        }
        // Told nights leave the book after a while (statues stay in Statues); a club night that never found a home game
        // (the club went down the pyramid) is dropped after a year.
        book.Nights.RemoveAll(n => n.On is { } d ? Today.DayNumber - d.DayNumber > HonourNights.KeepDays : Today.DayNumber - n.From.DayNumber > 400);
    }

    /// <summary>Tonight's ceremony before the tip, for the live game: a jersey raised or a statue unveiled by the home club.</summary>
    public List<string> HonourNightTip(Team home, Team away)
    {
        var lines = new List<string>();
        bool tonight = Schedule.Any(x => x.Date == Today && x.Home == home && x.Away == away)
            || WorldHomeGameToday(home.Id, played: false)?.AwayId == away.Id;   // run 490: a lower club's floor too
        if (!tonight) return lines;
        foreach (var n in League.Honours.Nights.Where(n => n.On == null && n.ClubId == home.Id && Today >= n.From && n.Kind != "hall"))
        {
            if (n.Kind == "anniversary")
            {
                if (FoundedOf(home) is { } founded) lines.Add(AnniversaryTip(home, n, founded));
                continue;
            }
            if (n.PlayerIds.Count == 0 || AnyPlayer(n.PlayerIds[0]) is not { } p) continue;
            lines.Add(n.Kind == "statue"
                ? $"Before the tip, {home.City} unveiled a statue of {p.Name} outside the arena. He's courtside tonight, to a standing ovation."
                : $"Before the tip, {home.Name} raise {p.Name}'s jersey to the rafters. {SeasonsAt(p.Id, home)} The crowd won't sit down.");
        }
        return lines;
    }

    /// <summary>A player of yours: he played for the club you coach now (in any year), or for you in college. Review:
    /// not "played for you" at an earlier pro club (the career book counts games by club, not by coach).</summary>
    private bool HonouredIsYours(int id) =>
        Employed && (League.Careers.TryGetValue(id, out var c) && c.GamesByTeam.ContainsKey(HumanTeam.Id)
            || League.Honours.Clubs.TryGetValue(HumanTeam.Id, out var b) && b.Men.ContainsKey(id)   // run 490: a lower club's man
            || AnyPlayer(id) is { } p && PlayedForYou(p) != null);

    private bool TellHallNight(HonourNight n, DateOnly night)
    {
        var who = n.PlayerIds.Select(id => (id, p: AnyPlayer(id))).Where(x => x.p != null && League.Careers.ContainsKey(x.id)).ToList();
        if (who.Count == 0) return false;
        var names = who.Select(x => x.p!.Name).ToList();
        var lines = new List<string>
        {
            $"{NameList(names)} {(night < Today ? $"{(names.Count == 1 ? "was" : "were")} enshrined in the Hall of Fame on {night:dddd, MMMM d}" : $"{(names.Count == 1 ? "is" : "are")} enshrined in the Hall of Fame tonight")}, the class of {n.Year}.",
        };
        foreach (var (id, p) in who)
        {
            var c = League.Careers[id];
            var club = MainClub(c);
            lines.Add($"{p!.Name}{(club != null ? $" ({club.FullName})" : "")}: {HonourNights.Speech(p.Name, c, club?.City, n.Year)}");
        }
        string title = $"Hall of Fame night: the class of {n.Year} is enshrined";
        string body = string.Join("\n\n", lines);
        // The summer jumps to the new season's first day, so a night told at the jump is dated its own Saturday.
        if (!InCollege && who.Any(x => HonouredIsYours(x.id))) Post(title, body, "Awards", on: night < Today ? night : null);
        else PostWorld(title, body);
        return true;
    }

    private bool TellClubNight(HonourNight n, Team home, Team away)
    {
        if (n.Kind == "anniversary") return TellAnniversary(n, home, away);
        if (n.PlayerIds.Count == 0 || AnyPlayer(n.PlayerIds[0]) is not { } p) return false;
        string title, body;
        if (n.Kind == "statue")
        {
            if (!League.Honours.Statues.TryGetValue(home.Id, out var list)) League.Honours.Statues[home.Id] = list = new();
            if (!list.Contains(p.Id)) list.Add(p.Id);
            title = $"{home.FullName} unveil a statue of {p.Name}";
            body = $"Before tonight's game against the {away.FullName}, the {home.FullName} unveiled a statue of {p.Name} outside the arena: "
                + $"one of the very greatest to play the game. {SeasonsAt(p.Id, home)}"
                + (League.Careers.TryGetValue(p.Id, out var c) ? $"\n\n{HallOfFameLine(p, c).Replace("Hall of Fame: ", "")}" : "");
        }
        else
        {
            title = JerseyNightTitle(home, p);
            body = $"Before tonight's game against the {away.FullName}, the {home.FullName} retired {p.Name}'s jersey. {SeasonsAt(p.Id, home)} "
                + "His banner hangs in the rafters for good, and nobody wears it again.";
        }
        bool yours = Employed && !InCollege && (home == HumanTeam || away == HumanTeam || HonouredIsYours(p.Id));
        if (yours) Post(title, body, "Awards");
        // Run 490 (measured): about 20 lower clubs a summer retire a legend's number once their books are old; a night that
        // isn't yours stays on that club's Team page and out of the digest (news budget).
        else if (League.Teams.Contains(home)) PostWorld(title, body);
        return true;
    }

    /// <summary>"He played 9 seasons here." from his games with the club (about 75 games a season).</summary>
    private string SeasonsAt(int id, Team club)
    {
        if (BookSeasonsAt(id, club) is { } kept) return kept;   // run 490 (L7): a lower club's legend, from its book
        if (!League.Careers.TryGetValue(id, out var c) || !c.GamesByTeam.TryGetValue(club.Id, out int games) || games <= 0) return "";
        return GamesLine(games) + ".";
    }

    internal static string GamesLine(int games)
    {
        int seasons = Math.Max(1, (int)Math.Round(games / 75.0));
        return $"He played {games:N0} games for them, about {seasons} season{(seasons == 1 ? "" : "s")}";
    }

    private Team? MainClub(CareerTotals c) =>
        c.GamesByTeam.Count == 0 ? null : League.Teams.Concat(World.Clubs).FirstOrDefault(t => t.Id == c.GamesByTeam.OrderByDescending(kv => kv.Value).First().Key);

    private static string NameList(List<string> names) =>
        names.Count <= 1 ? string.Join("", names) : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];
}
