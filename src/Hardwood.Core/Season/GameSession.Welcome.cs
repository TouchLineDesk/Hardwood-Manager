using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// K26 (run 179; critic review #22 item 4): the college coach's first day. A college career's Welcome used to call him
/// "head coach and general manager", lead with the NBA champions and explain NBA contracts and salaries. These are the
/// college versions of the three welcomes (a new career, a new job, a new season), written for a college coach: the
/// program and its conference, the athletic director and the goal, the rival, the scholarships open and the recruiting
/// guide, and the first game. Nothing here draws a random number.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Words a college coach's welcomes never use (the pro front office's).</summary>
    public static readonly string[] ProOnlyWelcomeWords = { "general manager", "salary", "salaries", "NBA champions", "Finals MVP", "contracts", "owner", "wage" };

    /// <summary>"Your rival is the Louisville Cardinals (the Battle of the Bluegrass; at home on Dec 20)." / "Your in-state rival is …":
    /// the program's first rival in a sentence, with the date you meet this season, or null.</summary>
    public string? RivalLine()
    {
        if (!InCollege || World.College is not { } c) return null;
        var (rivalry, rivalId) = c.RivalsOf(HumanTeam.Id).FirstOrDefault();
        if (rivalry == null || c.Programs.FirstOrDefault(t => t.Id == rivalId) is not { } rival) return null;
        var notes = new List<string>();
        if (rivalry.Name != null) notes.Add(rivalry.Label);
        if (MyGames().FirstOrDefault(g => !g.Played && g.Opponent == rival && g.Date >= Today) is { } meet)
            notes.Add($"{(meet.Neutral ? "on a neutral court" : meet.Home ? "at home" : "away")} on {meet.Date:MMM d}");
        return $"Your {(rivalry.InState ? "in-state " : "")}rival is {rival.TheFullName}{(notes.Count > 0 ? $" ({string.Join("; ", notes)})" : "")}.";
    }

    /// <summary>The AD's goal for this season in a sentence: "Athletic director X wants you to make March Madness (around 20 regular-season wins)."</summary>
    private string CollegeGoalLine()
    {
        if (Job.Current is not { } e) return "";
        string goal = e.Survive ? Jobs.Board.SurviveText(e) : Jobs.Board.GoalText(e, ContextOf(HumanTeam));
        return $"Athletic director {HumanTeam.Owner.Name} wants you to {goal.TrimEnd('.')} (the AD reckons that takes about {e.TargetWins} regular-season wins).";   // H248 (run 385): one goal, not two
    }

    /// <summary>The recruiting line: scholarships open in the class you recruit now, signing day, the guide.</summary>
    private string CollegeRecruitingLine()
    {
        if (!TrailOpen) return "";
        var c = World.College!;
        int cls = c.RecruitingClass(Today);
        int open = c.OpenScholarships(HumanTeam, cls);
        string spots = open switch
        {
            0 => $"Every scholarship in the Class of {cls} is already taken, so this year's trail is about next year's class.",
            1 => $"You have one scholarship open in the Class of {cls}.",
            _ => $"You have {open} scholarships open in the Class of {cls}.",
        };
        return $"\n\nRecruiting: {spots} Signing day is {CollegeWorld.SigningDay(cls):MMMM d}. You have {CollegeWorld.WeeklyHours} coach hours a week: "
            + "the Recruiting page shows who could pick you, with the buttons to offer, call and visit. A prospect can only commit to you once you've offered. "
            + "Your assistant spends any hours you leave unused (Staff page, delegation).";
    }

    private string CollegeFirstGameLine(string lead) => FirstGameSentence(lead, NextMyGame, AssistantRunsGames);

    /// <summary>"Your first game is at the Kentucky Wildcats on Tue, Nov 3: …", or, with no game left this season (a summer
    /// hire, review of run 179), a line that doesn't repeat itself.</summary>
    public static string FirstGameSentence(string lead, MyGame? g, bool assistantRuns = false)
    {
        if (g == null) return $"{lead}Your schedule for next season comes out in the fall; until then, the summer is for recruiting and your roster.";
        string where = g.Neutral ? $"against {g.Opponent.TheFullName} on a neutral court" : g.Home ? $"at home to {g.Opponent.TheFullName}" : $"at {g.Opponent.TheFullName}";
        return $"{lead}Your first game is {where} on {g.Date:ddd, MMM d}: {(assistantRuns ? "press Continue when you're ready." : "set your rotation and tactics, then press Continue.")}";
    }

    /// <summary>K45 (run 224; critic #25): the pro career's first message, under 120 words: the job, the owner's goal,
    /// the first opponent and the reigning champions. Where the data comes from is in <see cref="ProWorldNoteBody"/>.</summary>
    public string ProWelcomeBody()
    {
        string goal = "";
        if (Job.Current is { } e)
        {
            string g = Jobs.Board.GoalText(e, ContextOf(HumanTeam));
            goal = $" Owner {HumanTeam.Owner.Name} wants you to {g.TrimEnd('.')} ({Jobs.Board.TargetClause(e, "the owner")}).";   // H248 (run 385)
        }
        string text = $"You are the new head coach and general manager of {HumanTeam.TheFullName} ({HumanLeagueName}).{goal}\n\n"
            + (NextMyGame is { } next ? FirstGameSentence("", next, AssistantRunsGames) : AssistantRunsGames ? "Press Continue when you're ready." : "Set your rotation and tactics, then press Continue.") // review: no college summer line
            + (AssistantRunsGames ? " " + RunsFromTheStart : "");
        // H366 (run 320): below the NBA the coach's own league leads, and only the NBA's rosters are called real. H296: abroad,
        // the NBA champions aren't his world's news; his league's clubs are real and its players made up.
        if (MyLevel >= 2 && MyLeagueFormatShort() is { } format)
            text += $"\n\n{format} See \"About this world\".";
        else if (MyLevel == 0 && Hardwood.Core.RealWorld.RealWorldData.IsReal(League))
            text += $"\n\nThe {HumanLeagueName}'s players are made up. See \"About this world\".";   // review: not every club abroad is real (the BAL's Kinshasa Leopards)
        else if (Hardwood.Core.RealWorld.RealWorldData.Seasons.LastOrDefault() is { } last)
            text += $"\n\nThe reigning NBA champions are the {last.Champion} ({last.Label}). The rosters, contracts and history are real"
                + (NbaDifferencesShort() is { } diff ? $"; the league isn't quite: {diff}. See \"About this world\"." : ": see \"About this world\".");
        return text;
    }

    /// <summary>H366 (run 320; panel: Sam): how a lower tier of the USA pyramid works, one short line each: its size and layout,
    /// who goes up, who goes down, and what's made up. Empty in the NBA, abroad and in college.</summary>
    public List<string> MyLeagueFormat()
    {
        var lines = new List<string>();
        if (InCollege || MyLevel < 2 || HumanLeague is not { } c) return lines;
        string top = Hardwood.Core.Names.Brand.Top;
        bool national = UsaPyramid.IsNational(c.Key);
        lines.Add($"Tier {MyLevel} of 5: {c.Clubs.Count} clubs" + (national ? ", two conferences of four divisions of four." : "."));
        if (national)
        {
            string NameAt(int level) => level == 1 ? $"the {top}"
                : World.Competitions.FirstOrDefault(x => UsaPyramid.IsNational(x.Key) && UsaPyramid.Level(x.Key) == level)?.Profile.Name is { } n ? $"the {n}" : $"tier {level}";
            if (MyLevel == 2 && UsaPyramid.PlaysPromotion(World, League))
                lines.Add($"Up: each division winner plays a best-of-three promotion playoff against the {top} club last in its division; the winner plays in the {top} next season.");
            else lines.Add($"Up: each division winner goes up to {NameAt(MyLevel - 1)}.");
            lines.Add(MyLevel < 5 ? $"Down: the last club in each division drops to {NameAt(MyLevel + 1)}." : "Down: nobody; this is the bottom tier.");
        }
        // H593 (run 444): the real-world G League's clubs are the real G League's (run 376, #1670); only the players are made up.
        bool realTier2 = Hardwood.Core.RealWorld.RealWorldData.IsReal(League) && HumanLeague?.Key == UsaPyramid.Tier2;
        lines.Add(realTier2 ? $"Its clubs are the real {HumanLeague!.Profile.Name}'s; the players are made up, and the {top} above it is the real one."
            : Hardwood.Core.RealWorld.RealWorldData.IsReal(League)
            ? $"Its clubs and players are made up; the {top} above it is the real one."
            : "Its clubs and players are made up.");
        return lines;
    }

    /// <summary>The Welcome's sentence for <see cref="MyLeagueFormat"/>: "The ABA is tier 3 of 5: division winners go up, the last
    /// in each division goes down. Its clubs and players are made up; the NBA above it is the real one.", or null.</summary>
    public string? MyLeagueFormatShort()
    {
        var lines = MyLeagueFormat();
        if (lines.Count == 0 || HumanLeague is not { } c) return null;
        bool national = UsaPyramid.IsNational(c.Key);
        string moves = !national ? "" : MyLevel == 2 && UsaPyramid.PlaysPromotion(World, League)
            ? ": division winners play the promotion playoff, the last in each division goes down"
            : MyLevel < 5 ? ": division winners go up, the last in each division goes down" : ": division winners go up; it's the bottom tier";
        return $"The {c.Profile.Name} is tier {MyLevel} of 5{moves}. {lines[^1]}";
    }

    /// <summary>H268/H270 (run 318): how this game's NBA differs from the real one, one short line each, read from the world
    /// itself (the clubs, the division format, the promotion playoff, the open market). Empty outside the real-world USA
    /// pyramid (abroad, college, a made-up league), where the NBA isn't the player's world.</summary>
    public List<string> NbaDifferences()
    {
        var lines = new List<string>();
        if (InCollege || MyLevel < 1 || !Hardwood.Core.RealWorld.RealWorldData.IsReal(League)) return lines;
        var expansion = Hardwood.Core.RealWorld.RealWorldData.Expansion
            .Select(x => League.Teams.FirstOrDefault(t => t.Abbreviation == x.Abbr)).OfType<Team>().ToList();
        if (expansion.Count > 0)
            lines.Add($"{League.Teams.Count} clubs: the real ones plus {(expansion.Count == 1 ? "a new franchise" : "two new franchises")}, {string.Join(" and ", expansion.Select(t => t.TheFullName))}.");
        if (Postseason.UsesDivisions(League))
            lines.Add("Eight divisions of four. The top two in each make the playoffs (no play-in); each division's third plays the third-place tournament for a prize and an extra pick.");
        string tier2 = World.Competitions.FirstOrDefault(c => c.Key == UsaPyramid.Tier2)?.Profile.Name ?? "the tier below";
        if (UsaPyramid.PlaysPromotion(World, League))
            lines.Add($"Relegation: the last club in each division plays a best-of-three against the {tier2}'s division winner, and the loser plays next season in the {tier2}.");
        else if (Postseason.UsesDivisions(League))
            lines.Add($"Relegation: the last club in each division drops to the {tier2}, and its division winner comes up.");
        if (League.Finance.OpenMarket)
            lines.Add($"No trades: players move between clubs for a transfer fee (Transactions › Find players) while the window is open, in the summer and in January. Free agents can be signed in season too.");
        return lines;
    }

    /// <summary>The Welcome's few words for <see cref="NbaDifferences"/>: "32 clubs, relegation and no trades", or null.</summary>
    public string? NbaDifferencesShort()
    {
        var lines = NbaDifferences();
        if (lines.Count == 0) return null;
        var bits = new List<string>();
        if (lines.Any(l => l.Contains("new franchise"))) bits.Add($"{League.Teams.Count} clubs");
        if (lines.Any(l => l.StartsWith("Relegation"))) bits.Add("relegation");
        if (lines.Any(l => l.StartsWith("No trades"))) bits.Add("no trades");
        return bits.Count switch { 0 => null, 1 => bits[0], _ => string.Join(", ", bits.Take(bits.Count - 1)) + " and " + bits[^1] };
    }

    /// <summary>K45 (run 224): the data-provenance paragraphs the pro Welcome used to carry.</summary>
    public string ProWorldNoteBody()
    {
        var text = "";
        if (Hardwood.Core.RealWorld.RealWorldData.Seasons.LastOrDefault() is { } last)
            text = $"The reigning NBA champions are the {last.Champion} ({last.Label}; Finals MVP {last.FinalsMvp}). The league's whole history, records and every franchise's titles are on the History page."
                + $"\n\nThe {Hardwood.Core.Names.Brand.Top}'s rosters are the real ones: every player who had played in 2026-27 by Nov 11, 2026, rated from his numbers this season and last (checked {Hardwood.Core.RealWorld.RealPlayers.Checked}). Contracts, birthdays, heights and head coaches are real too (checked {Hardwood.Core.RealWorld.RealPlayers.RostersChecked}): this season's salary for each season left on his deal. Players on real rosters who hadn't played yet this season are rated from last season (everyone starts healthy). Careers before this season are real for the league's leading veterans (checked {Hardwood.Core.RealWorld.RealCareers.Checked}), so the records book and the NBA's records to beat start from the real past."
                + (World.College?.IsReal == true ? $" College basketball has every Division I program in its 2026-27 conference, with its real name, colours and tournament history (checked {Hardwood.Core.RealWorld.RealColleges.Checked}); the college players and coaches are made up." : "")
                + "\n\nThe clubs abroad carry their real names, cities and arenas; their players are made up.";
        else text = "The league, its clubs and its players are made up. The History page keeps the league's records as you play.";
        // H268/H270 (run 318): an NBA fan meets 32 clubs, divisions of four, relegation and no trades; say so on day one.
        // It goes first: it's what changes how the season is played.
        if (NbaDifferences() is { Count: > 0 } diff)
            text = $"How {(MyLevel >= 2 ? "the" : "this")} {Hardwood.Core.Names.Brand.Top}{(MyLevel >= 2 ? " above you" : "")} differs from the real one:\n" + string.Join("\n", diff.Select(l => "• " + l))
                + (MyLevel >= 2 ? "" : "\nThe Standings page's key marks the playoff, third-place and relegation places.") + "\n\n" + text;
        // H366 (run 320): a lower-tier coach reads his own league first.
        if (MyLeagueFormat() is { Count: > 0 } own && HumanLeague is { } mine)
            text = $"How the {mine.Profile.Name} works:\n" + string.Join("\n", own.Select(l => "• " + l))
                + (MyLevel < 5 ? "\nThe Standings page's key marks the promotion and relegation places." : "\nThe Standings page's key marks the promotion places.") + "\n\n" + text;
        // Run 472 (L1/K71): a coach abroad reads his own league first, then the NBA's story.
        if (MyLevel == 0 && !InCollege && HumanLeague is { } abroad && abroad.Profile.Kind != Hardwood.Core.World.CompetitionKind.Continental)
            text = $"Your league: the {abroad.Profile.Name}" + (abroad.Profile.Country.Length > 0 ? $" ({abroad.Profile.Country})" : "")
                + $", {abroad.Clubs.Count} clubs. Its tables, results and leaders are on the Leagues page, its champions on History; at the end of its season you'll hear its champion and its own awards.\n\n"
                + $"The {Hardwood.Core.Names.Brand.TopShort}:\n" + text;
        if (LeftOutLine() is { } gone) text += "\n\n" + gone;
        if (TrailOpen) text += $"\n\nRecruiting: you have {College.CollegeWorld.WeeklyHours} coach hours a week for high-school prospects (College page, Recruiting). Pitch, call, visit and offer; a prospect can only commit to you once you've offered. Your assistant spends any hours you leave unused (Staff page, delegation).";
        return text;
    }

    /// <summary>Run 461: the leagues this world was built without (the world setup's choice), or null.</summary>
    public string? LeftOutLine()
    {
        var names = World.LeftOut.Select(k => Hardwood.Core.World.Competitions.All.FirstOrDefault(p => p.Key == k))
            .OfType<Hardwood.Core.World.CompetitionProfile>().Select(p => p.Country.Length > 0 ? $"{p.Country}'s {p.Name}" : p.Name).ToList();
        if (names.Count == 0) return null;
        string list = names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];
        return $"Left out of this world, as you chose: {list}. {(names.Count == 1 ? "Its" : "Their")} clubs and players aren't in the game, "
            + $"so national teams pick only from players who play elsewhere: a nation left with fewer than {International.NationalTeams.MinPool} drops out of FIBA events.";
    }

    /// <summary>The college career's first message (a new career).</summary>
    public string CollegeWelcomeBody()
    {
        var conf = MyConference;
        var lines = new List<string>
        {
            $"You're the new head coach of {HumanTeam.TheFullName}{(conf != null ? $" ({conf.Name})" : "")}. {CollegeGoalLine()}".TrimEnd(),
        };
        if (RivalLine() is { } rival) lines.Add(rival);
        var text = string.Join(" ", lines) + "\n\n" + CollegeFirstGameLine("") + (AssistantRunsGames ? " " + RunsFromTheStart : "");
        text += CollegeRecruitingLine();
        if (World.College?.IsReal == true)
            text += $"\n\nThe colleges, their conferences and their history are real, and so are the {Hardwood.Core.Names.Brand.TopShort}'s players. The college players and coaches are made up.";
        if (LeftOutLine() is { } gone) text += "\n\n" + gone;
        return text;
    }

    /// <summary>A new college job (after a move or a sacking).</summary>
    public string CollegeHiredBody()
    {
        var conf = MyConference;
        var text = $"Athletic director {HumanTeam.Owner.Name} has hired you as head coach of {HumanTeam.TheFullName}{(conf != null ? $" ({conf.Name})" : "")}."
            + ((MyRecord.Games == 0 || Job.HiredSeason > League.Season) && CollegeGoalLine() is { Length: > 0 } goal ? " " + goal.Replace($"Athletic director {HumanTeam.Owner.Name} wants", "The AD wants") : "")   // H1120 (bug run B18): Home's first step says this letter has the goal; a hire in mid-season has it in the letter under this one
            + (RivalLine() is { } rival ? " " + rival : "")
            + (AssistantRunsGames ? " " + RunsHereToo : "")
            + "\n\n" + CollegeFirstGameLine("");
        return text + CollegeRecruitingLine();
    }

    /// <summary>A new college season.</summary>
    public string CollegeSeasonWelcomeBody()
    {
        var c = World.College!;
        var champ = c.History.LastOrDefault();
        string lead = champ != null ? $"Last season's national champions: {champ.Champion} (over {champ.RunnerUp}). " : "";
        return CollegeFirstGameLine(lead) + (RivalLine() is { } rival ? "\n\n" + rival : "") + (ScheduleLine() is { } sched ? "\n\n" + sched : "");
    }

    /// <summary>Run 192: the season's non-conference slate and strength of schedule, and where next season's is planned.</summary>
    public string? ScheduleLine()
    {
        if (World.College is not { } c || c.NonConferenceSummary(HumanTeam.Id) is not { Length: > 0 } slate) return null;
        string sos = c.ScheduleStrength(HumanTeam.Id) is { } st ? $" Strength of schedule: {Hardwood.Core.Presentation.GameCalls.Ordinal(st.Rank)} of {st.Of}." : "";
        return $"Your schedule: {slate}{sos} Next season's non-conference plan is on the {JobsPage}.";
    }
}
