using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>Run 223: the in-season cup in the career (<see cref="NbaCup"/>).</summary>
public sealed partial class GameSession
{
    private CupTie? _liveCup;
    /// <summary>The cup knockout game being played live, or null (the floor's dressing reads it).</summary>
    public CupTie? LiveCup => _liveCup;

    /// <summary>This season's cup, or null (an older save's season in progress, or a league without the cup's shape).</summary>
    public CupSeason? Cup => League.Cup.Current is { } c && c.Season == League.Season ? c : null;

    /// <summary>Your club's knockout game tonight, if any.</summary>
    public CupTie? MyCupTieToday => Cup?.Ties.FirstOrDefault(t => t.Date == Today && !t.Played && (t.HomeId == HumanTeam.Id || t.AwayId == HumanTeam.Id));

    /// <summary>The group your club is in, or null.</summary>
    public CupGroup? MyCupGroup => Cup?.Groups.FirstOrDefault(g => g.TeamIds.Contains(HumanTeam.Id));

    /// <summary>True for a schedule game that is also a cup group game.</summary>
    public bool IsCupGame(ScheduledGame g) => Cup is { } c && c.GroupGames.Contains(g.Index);

    /// <summary>K48 (run 250): a cup group game's night, as the studio, the floor and the commentary tell it.</summary>
    /// <param name="Index">The schedule game's index (its result may already be recorded).</param>
    public sealed record CupNight(CupGroup Group, int Night, int Nights, List<CupRow> Table, List<NbaCup.GroupLine> Lines, bool Wildcard, int Index);

    /// <summary>K48: tonight's game as a cup group game, or null (not a group game, college, or no cup this season).</summary>
    public CupNight? CupGroupNight(Team home, Team away, DateOnly date)
    {
        if (InCollege || Cup is not { } cup || cup.Groups.Count == 0) return null;
        var g = Schedule.FirstOrDefault(s => s.Date == date && s.Home == home && s.Away == away);
        if (g == null || !cup.GroupGames.Contains(g.Index)) return null;
        var group = cup.Groups.FirstOrDefault(x => x.TeamIds.Contains(home.Id) && x.TeamIds.Contains(away.Id));
        if (group == null) return null;
        int nights = group.TeamIds.Count == 4 ? 3 : 5;
        int night = NbaCup.GroupNights(cup.Season).IndexOf(date) + 1;
        var table = NbaCup.Table(League, cup, group, Schedule, Results);
        var idx = cup.GroupGames.ToHashSet();
        var ids = group.TeamIds.ToHashSet();
        var pending = Schedule.Where(s => idx.Contains(s.Index) && ids.Contains(s.Home.Id) && !Results.ContainsKey(s.Index)).ToList();
        var lines = table.Select(r => new NbaCup.GroupLine(r.Team.Id, r.Wins, r.Losses, pending.Count(s => s.Home.Id == r.Team.Id || s.Away.Id == r.Team.Id))).ToList();
        return new CupNight(group, night, nights, table, lines, cup.Groups.Count == 6, g.Index);
    }

    /// <summary>K48: "group night 2 of 3".</summary>
    public static string CupNightWords(CupNight n) => n.Night > 0 ? $"group night {n.Night} of {n.Nights}" : "a group game";

    /// <summary>K48: what tonight means for one side, before the tip ("A win tonight wins East A for the Celtics").</summary>
    public string CupStakes(CupNight n, Team t, Team opp)
    {
        bool w = n.Wildcard;
        // Review (PR #318): before the tip only; once tonight is recorded, the lines already hold it.
        var lines = Results.ContainsKey(n.Index) ? Unplay(n, t, opp) : n.Lines;
        var now = NbaCup.FateOf(lines, t.Id, w);
        var line = lines.First(r => r.TeamId == t.Id);
        if (now == NbaCup.Fate.WonGroup) return $"{t.Name} have already won {n.Group.Name}: they're in the quarter-finals";
        if (now == NbaCup.Fate.Out) return $"{t.Name} are already out of the {NbaCup.Name}: tonight counts in the standings only";
        var ifWin = NbaCup.FateOf(NbaCup.After(lines, t.Id, opp.Id), t.Id, w);
        var ifLose = NbaCup.FateOf(NbaCup.After(lines, opp.Id, t.Id), t.Id, w);
        if (ifWin == NbaCup.Fate.WonGroup) return $"Win tonight and {t.Name} win {n.Group.Name} and a quarter-final place";
        if (ifLose == NbaCup.Fate.Out) return $"Lose tonight and {t.Name} are out of the {NbaCup.Name}";
        if (ifLose == NbaCup.Fate.RunnerUpOnly && now == NbaCup.Fate.Alive)
            return $"Lose tonight and {t.Name} need the best runner-up's place";
        if (now == NbaCup.Fate.RunnerUpOnly) return $"{t.Name} can't win {n.Group.Name} now: the best runner-up's place is all that's left";
        int left = line.Left;
        if (line.Wins + line.Losses == 0) return $"{t.Name} open {n.Group.Name} play tonight: {left} group games to play";
        return $"{t.Name} are {line.Wins}-{line.Losses} in {n.Group.Name}, with {left} group game{(left == 1 ? "" : "s")} to play, tonight's included";
    }

    /// <summary>K48: what the result meant for the cup, for the call at the final horn.</summary>
    public string CupResult(CupNight n, Team winner, Team loser, string winnerName, string loserName)
    {
        bool w = n.Wildcard;
        // The game may already be in the results (a sim to the end): then the lines already hold it.
        var before = Results.ContainsKey(n.Index) ? Unplay(n, winner, loser) : n.Lines;
        var after = Results.ContainsKey(n.Index) ? n.Lines : NbaCup.After(n.Lines, winner.Id, loser.Id);
        var wl = after.First(r => r.TeamId == winner.Id);
        if (NbaCup.FateOf(after, winner.Id, w) == NbaCup.Fate.WonGroup && NbaCup.FateOf(before, winner.Id, w) != NbaCup.Fate.WonGroup)
            return $"{winnerName} win {n.Group.Name} and go through to the {NbaCup.Name} quarter-finals";
        var lf = NbaCup.FateOf(after, loser.Id, w);
        if (lf == NbaCup.Fate.Out && NbaCup.FateOf(before, loser.Id, w) != NbaCup.Fate.Out)
            return $"{loserName} are out of the {NbaCup.Name}";
        if (lf == NbaCup.Fate.RunnerUpOnly && NbaCup.FateOf(before, loser.Id, w) == NbaCup.Fate.Alive)
            return $"{loserName} can't win {n.Group.Name} now: the best runner-up's place is all that's left";
        return $"{NbaCup.Name}, {n.Group.Name}: {winnerName} go to {wl.Wins}-{wl.Losses} in the group";
    }

    /// <summary>The lines with tonight's recorded game taken back out (the winner from the result).</summary>
    private List<NbaCup.GroupLine> Unplay(CupNight n, Team a, Team b)
    {
        var r = Results[n.Index];
        int win = r.Home.Points > r.Away.Points ? r.Home.Team.Id : r.Away.Team.Id;
        int lose = win == a.Id ? b.Id : a.Id;
        return n.Lines.Select(x => x.TeamId == win ? x with { Wins = x.Wins - 1, Left = x.Left + 1 }
            : x.TeamId == lose ? x with { Losses = x.Losses - 1, Left = x.Left + 1 } : x).ToList();
    }

    /// <summary>H255 (run 250): the cup's bulletins reach a coach outside the top league as world news.</summary>
    private void PostCup(string title, string body)
    {
        if (Employed && !InCollege && !InNabl) PostWorld(title, body);
        else PostPro(title, body);
    }

    private static string CupClubs(CupSeason cup) => cup.Groups.Sum(g => g.TeamIds.Count) switch { 30 => "Thirty", 32 => "Thirty-two", var n => n.ToString() };

    /// <summary>The draw's order: last season's win share when every club has a record, else strength (a new world).</summary>
    private Func<Team, double> CupRank()
    {
        var st = Standings;
        bool Played(Team t) => st != null && st.Has(t) && st[t].Games > 0;
        if (!League.Teams.Any(Played)) return t => Hardwood.Core.World.QuickSim.Strength(t);
        // Review (run 223): a club without a record here (promoted) is placed by its strength's rank, as a win share.
        var byStrength = League.Teams.OrderBy(t => Hardwood.Core.World.QuickSim.Strength(t)).ThenBy(t => t.Id).Select((t, i) => (t.Id, i)).ToDictionary(x => x.Id, x => x.i);
        int n = Math.Max(1, League.Teams.Count - 1);
        return t => Played(t) ? st![t].WinPct + st[t].PointDiff / 1000.0 : byStrength[t.Id] / (double)n;
    }

    /// <summary>Tonight's knockout games: everyone else's played now, yours held back as the live game when it is live.</summary>
    private GameSimulator.LiveGame? PlayCupTies(bool clubLive, List<GameResult> played)
    {
        if (Cup is not { } cup) return null;
        GameSimulator.LiveGame? live = null;
        foreach (var tie in cup.Ties.Where(t => t.Date == Today && !t.Played).ToList())
        {
            var home = League.TeamById(tie.HomeId); var away = League.TeamById(tie.AwayId);
            var rules = tie.Neutral ? League.Rules with { NeutralSite = true } : League.Rules;
            bool human = home == HumanTeam || away == HumanTeam;
            if (human && clubLive)
            {
                _liveCup = tie;
                live = _sim.StartLive(home, away, rules, _rng.NextULong(), Today);
                continue;
            }
            var r = _sim.Simulate(home, away, rules, _rng.NextULong(), keepLog: human, date: Today);
            RecordCupTie(tie, r);
            played.Add(r);
        }
        return live;
    }

    /// <summary>A knockout game's score (no standings, no season statistics: an extra game, like the real cup final).</summary>
    private void RecordCupTie(CupTie tie, GameResult r)
    {
        tie.Result = r; tie.HomePoints = r.Home.Points; tie.AwayPoints = r.Away.Points; tie.Overtimes = r.Overtimes;
        var winBox = r.Home.Points > r.Away.Points ? r.Home : r.Away;
        if (winBox.Lines.Count > 0)
        {
            var top = winBox.Lines.OrderByDescending(l => l.Points).ThenBy(l => l.Player.Id).First();
            tie.TopScorer = $"{top.Player.Name} ({top.Points} points)";
        }
        if (!Employed || (r.Home.Team != HumanTeam && r.Away.Team != HumanTeam)) return;
        var us = r.Home.Team == HumanTeam ? r.Home : r.Away;
        var them = us == r.Home ? r.Away : r.Home;
        bool won = us.Points > them.Points;
        string where = tie.Neutral ? $"in {NbaCup.Venue}" : us == r.Home ? "at home" : $"in {them.Team.City}";
        string next = !won ? (tie.Round == NbaCup.Final ? " Runners-up: the cup goes to them." : " Out of the cup; the league season goes on.")
            : tie.Round == NbaCup.Final ? " The cup is yours."
            : tie.Round == NbaCup.SemiFinal ? $" On to the final in {NbaCup.Venue}." : $" On to the semi-finals in {NbaCup.Venue}.";
        Post($"{NbaCup.Name} {tie.Round.ToLowerInvariant()}: {(won ? "W" : "L")} {us.Points}-{them.Points} v {them.Team.Abbreviation}",
            $"{(won ? "You beat" : "You lost to")} {them.Team.TheFullName} {Math.Max(us.Points, them.Points)}-{Math.Min(us.Points, them.Points)} {where}" +
            $"{(r.Overtimes > 0 ? " after overtime" : "")}.{next}" + (tie.TopScorer != null ? $" Top scorer for the winners: {tie.TopScorer}." : "") +
            "\n\nCup knockout games don't count in the standings or the season's statistics.", "Game");
        // Injuries from the game still reach you, as from a league game: knocks in the week's list, the rest on their own.
        foreach (var (p, inj) in r.Injuries.Where(x => x.player.TeamId == HumanTeam.Id))
        {
            int days = inj.DaysOut(Today);
            if (inj.AttributeLoss <= 0 && days <= KnockDays) { WeekKnocks.Add($"{p.Name}: {inj.Name}, out about {days} days (back {inj.ReturnDate:MMM d})"); continue; }
            Post($"{p.Name} injured: {inj.Name}", $"Out approximately {days} days (expected return {inj.ReturnDate:MMM d}).{(inj.AttributeLoss > 0 ? " The medical staff expect some lasting loss of athleticism." : "")}", "Medical");
        }
    }

    /// <summary>The cup's calendar, at the end of each day: the groups on opening night, the quarter-finals once the group
    /// games are in, each next round, and the winner.</summary>
    private void NbaCupDay()
    {
        if (Phase != SessionPhase.RegularSeason || Cup is not { } cup) return;
        var groupNights = NbaCup.GroupNights(cup.Season);
        if (!cup.GroupsPosted)
        {
            cup.GroupsPosted = true;
            var mine = MyCupGroup;
            int size = cup.Groups[0].TeamIds.Count;
            var lastNight = groupNights[size == 4 ? 2 : 4];
            var ko = NbaCup.KnockoutNights(cup.Season);
            static string Word(int n) => n switch { 3 => "three", 4 => "four", 5 => "five", 6 => "six", 8 => "eight", _ => n.ToString() };
            string Group(CupGroup g) => $"{g.Name}: {string.Join(", ", g.TeamIds.Select(id => League.TeamById(id).FullName))}";
            PostCup($"The {NbaCup.Name}: the groups",
                (mine != null && Employed ? $"You're in {mine.Name}. " : "") +
                $"{CupClubs(cup)} clubs in {Word(cup.Groups.Count)} groups of {Word(size)} play {Word(NbaCup.GroupGamesEach(size))} group games each on the cup nights, {groupNights[0]:MMM d} to {lastNight:MMM d}; they count in the regular season too. " +
                (cup.Groups.Count == 6 ? "The three group winners and the best runner-up in each conference" : "The group winners") +
                $" reach the quarter-finals ({ko.qf1:MMM d} and {ko.qf2:MMM d}, at the better seed's arena); " +
                $"the semi-finals ({ko.sf:MMM d}) and the final ({ko.final:MMM d}) are in {NbaCup.Venue}. Knockout games don't count in the standings.\n\n" +
                string.Join("\n", cup.Groups.Select(Group)));
        }
        if (cup.Ties.Count == 0)
        {
            if (cup.GroupGames.Count == 0 || !cup.GroupGames.All(Results.ContainsKey)) return;
            cup.Ties.AddRange(NbaCup.QuarterFinals(League, cup, Schedule, Results));
            string Table(CupGroup g) => g.Name + ": " + string.Join(", ", NbaCup.Table(League, cup, g, Schedule, Results).Select(r => $"{r.Team.Abbreviation} {r.Wins}-{r.Losses}"));
            var mineTie = cup.Ties.FirstOrDefault(t => t.HomeId == HumanTeam.Id || t.AwayId == HumanTeam.Id);
            string you = !Employed || Abroad ? "" : mineTie != null
                ? $"You're through: {NbaCup.Line(League, mineTie)}.\n\n"
                : MyCupGroup != null ? "You're out of the cup.\n\n" : "";
            PostCup($"The {NbaCup.Name}: the quarter-finals", you + string.Join("\n", cup.Ties.Select(t => NbaCup.Line(League, t))) +
                "\n\nThe groups:\n" + string.Join("\n", cup.Groups.Select(Table)));
            return;
        }
        if (cup.WinnerId != null || cup.Ties.Any(t => !t.Played)) return;
        var next = NbaCup.NextRound(cup);
        if (next.Count > 0)
        {
            var done = cup.Ties.Where(t => t.Round == (next[0].Round == NbaCup.Final ? NbaCup.SemiFinal : NbaCup.QuarterFinal)).ToList();
            cup.Ties.AddRange(next);
            // H529: the title names the round just drawn ("is set"), and the body leads with it; the results of the round
            // just played follow under their own name, so the list's first line is never a semi-final called "the final".
            bool toFinal = next[0].Round == NbaCup.Final;
            PostCup($"The {NbaCup.Name}: the {(toFinal ? "final is set" : "semi-finals are set")}",
                $"Next, in {NbaCup.Venue}:\n" + string.Join("\n", next.Select(t => NbaCup.Line(League, t))) +
                $"\n\nThe {(toFinal ? "semi-finals" : "quarter-finals")}:\n" + string.Join("\n", done.Select(t => NbaCup.Line(League, t))));
            return;
        }
        if (cup.Ties.FirstOrDefault(t => t.Round == NbaCup.Final) is { Played: true } final)
        {
            cup.WinnerId = final.WinnerId;
            var w = League.TeamById(final.WinnerId!.Value); var ru = League.TeamById(final.LoserId!.Value);
            string score = $"{Math.Max(final.HomePoints!.Value, final.AwayPoints!.Value)}-{Math.Min(final.HomePoints!.Value, final.AwayPoints!.Value)}";
            League.Cup.Winners.Add(new CupWinner(cup.Season, w.Id, ru.Id, score, final.TopScorer));
            int titles = League.Cup.Winners.Count(x => x.WinnerId == w.Id);
            PostCup($"{w.FullName} win the {NbaCup.Name}",
                $"{w.FullName} beat {ru.FullName} {score} in the final in {NbaCup.Venue}" + (final.TopScorer != null ? $"; {final.TopScorer} led the winners" : "") + "." +
                (titles > 1 ? $" Their {Presentation.GameCalls.Ordinal(titles)} cup." : "") +
                (Employed && w == HumanTeam ? " Silverware in December." : ""));
        }
    }
}
