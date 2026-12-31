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
        bool w = n.Wildcard; string name = Presentation.ClubNames.Call(t, opp);
        // Review (PR #318): before the tip only; once tonight is recorded, the lines already hold it.
        var lines = Results.ContainsKey(n.Index) ? Unplay(n, t, opp) : n.Lines;
        var now = NbaCup.FateOf(lines, t.Id, w);
        var line = lines.First(r => r.TeamId == t.Id);
        if (now == NbaCup.Fate.WonGroup) return $"{name} have already won {n.Group.Name}: they're in the quarter-finals";
        if (now == NbaCup.Fate.Out) return $"{name} are already out of the {NbaCup.Name}: tonight counts in the standings only";
        var ifWin = NbaCup.FateOf(NbaCup.After(lines, t.Id, opp.Id), t.Id, w);
        var ifLose = NbaCup.FateOf(NbaCup.After(lines, opp.Id, t.Id), t.Id, w);
        if (ifWin == NbaCup.Fate.WonGroup) return $"Win tonight and {name} win {n.Group.Name} and a quarter-final place";
        if (ifLose == NbaCup.Fate.Out) return $"Lose tonight and {name} are out of the {NbaCup.Name}";
        if (ifLose == NbaCup.Fate.RunnerUpOnly && now == NbaCup.Fate.Alive)
            return $"Lose tonight and {name} need the best runner-up's place";
        if (now == NbaCup.Fate.RunnerUpOnly) return $"{name} can't win {n.Group.Name} now: the best runner-up's place is all that's left";
        int left = line.Left;
        if (line.Wins + line.Losses == 0) return $"{name} open {n.Group.Name} play tonight: {left} group games to play";
        return $"{name} are {line.Wins}-{line.Losses} in {n.Group.Name}, with {left} group game{(left == 1 ? "" : "s")} to play, tonight's included";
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
        if (Employed && !InCollege && !InNabl)
        {
            // H951 (run 576): the week's news kept every bulletin as it was written: "the final is set" six days after the final. Each one
            // takes the place of the cup's last.
            WorldDigest.RemoveAll(d => d.Title.StartsWith($"The {NbaCup.Name}: ", StringComparison.Ordinal));
            PostWorld(title, body);
        }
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
    private GameSimulator.LiveGame? PlayCupTies(bool clubLive, List<GameResult> played, WatchGame? want = null)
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
            ulong seed = _rng.NextULong();
            if (Asked(want, home, away))   // W1 (run 583): yours is never offered, unless you are out of work
            {
                _held = new HeldGame { Live = _sim.StartLive(home, away, rules, seed, Today), At = played.Count, Record = x => RecordCupTie(tie, x), Cup = tie };
                continue;
            }
            var r = _sim.Simulate(home, away, rules, seed, keepLog: human, date: Today);
            if (_held is { } first) first.After.Add(() => RecordCupTie(tie, r)); else RecordCupTie(tie, r);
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
        string where = tie.Neutral ? $"in {NbaCup.Venue}" : us == r.Home ? "at home" : them.Team.InTheirCity;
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
            if (inj.AttributeLoss <= 0 && days <= KnockDays) { WeekKnocks.Add($"{p.Name}: {inj.Name}, out about {DayCount(days)} (back {inj.ReturnDate:MMM d})"); continue; }
            Post(InjuryTitle(p, inj), $"Out approximately {DayCount(days)} (expected return {inj.ReturnDate:MMM d}).{(inj.AttributeLoss > 0 ? " The medical staff expect some lasting loss of athleticism." : "")}", "Medical");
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
            string movedQf = Rescheduled(RestAroundCupTies(cup));
            string Table(CupGroup g) => g.Name + ": " + string.Join(", ", NbaCup.Table(League, cup, g, Schedule, Results).Select(r => $"{r.Team.Abbreviation} {r.Wins}-{r.Losses}"));
            var mineTie = cup.Ties.FirstOrDefault(t => t.HomeId == HumanTeam.Id || t.AwayId == HumanTeam.Id);
            string you = !Employed || Abroad ? "" : mineTie != null
                ? $"You're through: {NbaCup.Line(League, mineTie)}.\n\n"
                : MyCupGroup != null ? "You're out of the cup.\n\n" : "";
            PostCup($"The {NbaCup.Name}: the quarter-finals", you + string.Join("\n", cup.Ties.Select(t => NbaCup.Line(League, t))) +
                "\n\nThe groups:\n" + string.Join("\n", cup.Groups.Select(Table)) + movedQf);
            return;
        }
        if (cup.WinnerId != null || cup.Ties.Any(t => !t.Played)) return;
        var next = NbaCup.NextRound(cup);
        if (next.Count > 0)
        {
            var done = cup.Ties.Where(t => t.Round == (next[0].Round == NbaCup.Final ? NbaCup.SemiFinal : NbaCup.QuarterFinal)).ToList();
            cup.Ties.AddRange(next);
            string moved = Rescheduled(RestAroundCupTies(cup));
            // H529: the title names the round just drawn ("is set"), and the body leads with it; the results of the round
            // just played follow under their own name, so the list's first line is never a semi-final called "the final".
            bool toFinal = next[0].Round == NbaCup.Final;
            PostCup($"The {NbaCup.Name}: the {(toFinal ? "final is set" : "semi-finals are set")}",
                $"Next, in {NbaCup.Venue}:\n" + string.Join("\n", next.Select(t => NbaCup.Line(League, t))) +
                $"\n\nThe {(toFinal ? "semi-finals" : "quarter-finals")}:\n" + string.Join("\n", done.Select(t => NbaCup.Line(League, t))) + moved);
            return;
        }
        if (cup.Ties.FirstOrDefault(t => t.Round == NbaCup.Final) is { Played: true } final)
        {
            cup.WinnerId = final.WinnerId;
            var w = League.TeamById(final.WinnerId!.Value); var ru = League.TeamById(final.LoserId!.Value);
            string score = $"{Math.Max(final.HomePoints!.Value, final.AwayPoints!.Value)}-{Math.Min(final.HomePoints!.Value, final.AwayPoints!.Value)}";
            League.Cup.Winners.Add(new CupWinner(cup.Season, w.Id, ru.Id, score, final.TopScorer));
            KeepCup(NbaCup.Name, w.Id, ru.Id, score);   // K95 (run 546)
            int titles = League.Cup.Winners.Count(x => x.WinnerId == w.Id);
            PostCup($"{w.FullName} win the {NbaCup.Name}",
                $"{w.FullName} beat {ru.FullName} {score} in the final in {NbaCup.Venue}" + (final.TopScorer != null ? $"; {final.TopScorer} led the winners" : "") + "." +
                (titles > 1 ? $" Their {Presentation.GameCalls.Ordinal(titles)} cup." : "") +
                (Employed && w == HumanTeam ? " Silverware in December." : ""));
        }
    }

    /// <summary>
    /// S4 (run 470, Danny's limit: back-to-backs only between regular-season games): a regular-season game the day before or
    /// after a club's cup knockout game (or a knockout night still ahead of a club alive in the cup) is moved, as the real NBA
    /// reschedules around its cup nights. First to the nearest free day (after today, inside the regular season, not a knockout
    /// night) where neither club plays, neither has a knockout game beside it, and neither would then play three days running
    /// or four games in five days (nearest first, anywhere in the rest of the season); failing that, it swaps days with another
    /// unplayed game within three weeks whose two clubs can take its day under the same rules. No random draw; a game with
    /// neither stays where it is.
    /// </summary>
    private List<(ScheduledGame Game, DateOnly To)> RestAroundCupTies(CupSeason cup)
    {
        if (Schedule.Count == 0) return new();
        var (q1, q2, sf, fi) = NbaCup.KnockoutNights(cup.Season);
        var koNights = new HashSet<DateOnly> { q1, q2, sf, fi };
        var tieNights = new HashSet<(int, DateOnly)>();
        foreach (var t in cup.Ties) { tieNights.Add((t.HomeId, t.Date)); tieNights.Add((t.AwayId, t.Date)); }
        var played = new HashSet<(int, DateOnly)>(tieNights);
        // Clubs still alive (in the newest round) keep the later knockout nights clear too.
        var newest = cup.Ties.Where(t => t.Round == cup.Ties[^1].Round).ToList();
        foreach (var t in newest)
            foreach (var night in koNights.Where(n => n > t.Date))
            { tieNights.Add((t.HomeId, night)); tieNights.Add((t.AwayId, night)); }
        // Run 497: no move lands on the National Cup's rest days (none in a world without the cup).
        koNights.UnionWith(NationalRestDays());
        return RestAroundTies(tieNights, played, koNights);
    }

    /// <summary>H1017 (run 594): the most games one chain of moves may shift, and how many moves are tried for each length.</summary>
    private const int LongestChain = 5, ChainTries = 20000;

    /// <summary>The moves behind <see cref="RestAroundCupTies"/>, shared with the National Cup's NBA rounds (run 497):
    /// <paramref name="tieNights"/> are the (club, night) pairs no regular-season game may sit on or beside;
    /// <paramref name="games"/> the cup games themselves, counted as nights for the three-in-five rule; no game moves onto a
    /// night in <paramref name="blocked"/>; a swap looks up to <paramref name="swapReach"/> days away (the NBA Cup's three weeks).
    /// <paramref name="avoid"/> (run 497) are nights no game may move onto or beside, though games already there aren't moved.
    /// With <paramref name="kick"/> (the National Cup, run 497), a game that can neither move nor swap tries one more step: a day
    /// where one of its clubs is clear and the other would be once one of that club's nearby games moves to a third day (or, with
    /// both blocked, once one nearby game of each moves). With <paramref name="chain"/> (H1017, run 594), a last step: up to
    /// <see cref="LongestChain"/> games move, each making room for the one before.</summary>
    private List<(ScheduledGame Game, DateOnly To)> RestAroundTies(HashSet<(int, DateOnly)> tieNights, HashSet<(int, DateOnly)> games, HashSet<DateOnly> blocked,
        int swapReach = 21, bool kick = false, HashSet<(int, DateOnly)>? avoid = null, bool chain = false)
    {
        var moves = new List<(ScheduledGame, DateOnly)>();
        if (Schedule.Count == 0) return moves;
        var lastDay = Schedule.Max(g => g.Date);
        var koNights = blocked;
        bool NearTie(int id, DateOnly d) => tieNights.Contains((id, d.AddDays(-1))) || tieNights.Contains((id, d)) || tieNights.Contains((id, d.AddDays(1)));
        var nights = new Dictionary<int, SortedSet<DateOnly>>();
        SortedSet<DateOnly> Of(int id) => nights.TryGetValue(id, out var n) ? n : nights[id] = new SortedSet<DateOnly>();
        foreach (var g in Schedule) { Of(g.Home.Id).Add(g.Date); Of(g.Away.Id).Add(g.Date); }
        foreach (var (id, d) in games) Of(id).Add(d);
        bool Fits(int id, DateOnly d)
        {
            var n = Of(id);
            if (n.Contains(d) || NearTie(id, d)) return false;
            if (avoid != null && (avoid.Contains((id, d.AddDays(-1))) || avoid.Contains((id, d)) || avoid.Contains((id, d.AddDays(1))))) return false;
            var near = n.GetViewBetween(d.AddDays(-4), d.AddDays(4)).Append(d).OrderBy(x => x).ToList();
            for (int i = 2; i < near.Count; i++) if (near[i].DayNumber - near[i - 2].DayNumber == 2) return false;
            for (int i = 3; i < near.Count; i++) if (near[i].DayNumber - near[i - 3].DayNumber < 5) return false;
            return true;
        }
        // H930 (run 570): the cups moved 25 to 30 league games into the All-Star break each season, two or three of them on All-Star
        // Sunday. A game now looks everywhere else first; then the break's first and last day, then the 15th and 16th, and the
        // Sunday only when a club's limit (no game beside a cup tie) would go otherwise: 3 games in 13 seasons.
        int breakDays = 0;
        bool Open(DateOnly d) => d > Today && d <= lastDay && !koNights.Contains(d)
            && (!ScheduleBuilder.AllStarBreak(d) || breakDays >= d.Day switch { 13 or 17 => 1, 14 => 3, _ => 2 });
        void Take(ScheduledGame g) { Of(g.Home.Id).Remove(g.Date); Of(g.Away.Id).Remove(g.Date); }
        void Put(ScheduledGame g, DateOnly d) { Of(g.Home.Id).Add(d); Of(g.Away.Id).Add(d); }
        for (int i = 0; i < Schedule.Count; i++)
        {
            var g = Schedule[i];
            if (Results.ContainsKey(g.Index) || g.Date <= Today || !(NearTie(g.Home.Id, g.Date) || NearTie(g.Away.Id, g.Date))) continue;
            for (breakDays = 0; breakDays <= 3 && !Move(i); breakDays++) { }
        }
        return moves;

        bool Move(int i)
        {
            var g = Schedule[i];
            Take(g);
            DateOnly? to = null;
            int reach = 2 * Math.Max(lastDay.DayNumber - g.Date.DayNumber, g.Date.DayNumber - Today.DayNumber);
            for (int k = 1; k <= reach && to == null; k++)
            {
                var d = g.Date.AddDays(k % 2 == 1 ? (k + 1) / 2 : -k / 2);
                if (Open(d) && Fits(g.Home.Id, d) && Fits(g.Away.Id, d)) to = d;
            }
            if (to is { } day) { Put(g, day); Schedule[i] = g with { Date = day }; moves.Add((g, day)); return true; }
            // A swap: another unplayed game, nearest first, whose clubs are clear of the cup.
            int swap = -1;
            foreach (int j in Enumerable.Range(0, Schedule.Count).OrderBy(j => Math.Abs(Schedule[j].Date.DayNumber - g.Date.DayNumber)))
            {
                var o = Schedule[j];
                if (Math.Abs(o.Date.DayNumber - g.Date.DayNumber) > swapReach) break;
                if (j == i) continue;
                if (Results.ContainsKey(o.Index) || !Open(o.Date) || o.Home == g.Home || o.Home == g.Away || o.Away == g.Home || o.Away == g.Away) continue;
                Take(o);
                bool ok = Fits(g.Home.Id, o.Date) && Fits(g.Away.Id, o.Date) && Fits(o.Home.Id, g.Date) && Fits(o.Away.Id, g.Date);
                Put(o, o.Date);
                if (ok) { swap = j; break; }
            }
            if (swap < 0 && kick && Kick(i)) return true;
            if (swap < 0 && chain && Chain(i)) return true;
            if (swap < 0) { Put(g, g.Date); return false; }
            var other = Schedule[swap];
            Take(other);
            Put(g, other.Date); Put(other, g.Date);
            Schedule[i] = g with { Date = other.Date };
            Schedule[swap] = other with { Date = g.Date };
            moves.Add((g, other.Date)); moves.Add((other, g.Date));
            return true;
        }

        // H1017 (run 594): the NBA's last weeks are so full that a cup final can need three or four games to move. g (taken off its
        // night) takes a day that one nearby game blocks, that game takes another's day, and so on until one fits: the shortest
        // chain first, nearest days first, no game twice, within a budget of tries. Deterministic.
        bool Chain(int i)
        {
            for (int length = 3; length <= LongestChain; length++)
            {
                int tries = ChainTries;
                var path = new List<(int Game, DateOnly To)>();
                if (!Go(i, length - 1, path, ref tries)) continue;
                foreach (var (j, to) in path) { moves.Add((Schedule[j], to)); Schedule[j] = Schedule[j] with { Date = to }; }
                return true;
            }
            return false;
        }

        // Finds a day for game i, which is off its night; true leaves every game of the path on its new night.
        bool Go(int i, int left, List<(int Game, DateOnly To)> path, ref int tries)
        {
            var g = Schedule[i];
            int reach = lastDay.DayNumber - Today.DayNumber;
            for (int k = 1; k <= 2 * reach; k++)
            {
                var y = g.Date.AddDays(k % 2 == 1 ? (k + 1) / 2 : -k / 2);
                if (!Open(y) || NearTie(g.Home.Id, y) || NearTie(g.Away.Id, y)) continue;
                bool hf = Fits(g.Home.Id, y), af = Fits(g.Away.Id, y);
                if (hf && af) { Put(g, y); path.Add((i, y)); return true; }
                if (left == 0 || !hf && !af) continue;
                int x = hf ? g.Away.Id : g.Home.Id;
                for (int j = 0; j < Schedule.Count; j++)
                {
                    var h = Schedule[j];
                    if (h.Home.Id != x && h.Away.Id != x || j == i || Math.Abs(h.Date.DayNumber - y.DayNumber) > 4) continue;
                    if (h.Date <= Today || Results.ContainsKey(h.Index) || path.Any(m => m.Game == j)) continue;
                    if (--tries < 0) return false;
                    Take(h);
                    if (Fits(g.Home.Id, y) && Fits(g.Away.Id, y))
                    {
                        Put(g, y); path.Add((i, y));
                        if (Go(j, left - 1, path, ref tries)) return true;
                        path.RemoveAt(path.Count - 1); Take(g with { Date = y });
                    }
                    Put(h, h.Date);
                }
            }
            return false;
        }

        // Run 497: g (taken off its night) goes to day y once one game h of the club that blocks y moves to a day z where
        // both its clubs fit. Nearest y first, then nearest z; deterministic.
        bool Kick(int i)
        {
            var g = Schedule[i];
            int reach = lastDay.DayNumber - Today.DayNumber;
            for (int k = 1; k <= 2 * reach; k++)
            {
                var y = g.Date.AddDays(k % 2 == 1 ? (k + 1) / 2 : -k / 2);
                if (!Open(y) || Of(g.Home.Id).Contains(y) || Of(g.Away.Id).Contains(y) || NearTie(g.Home.Id, y) || NearTie(g.Away.Id, y)) continue;
                bool hf = Fits(g.Home.Id, y), af = Fits(g.Away.Id, y);
                if (hf && af) continue; // both fit was tried
                if (!hf && !af) { if (DoubleKick(i, y)) return true; continue; }
                int x = hf ? g.Away.Id : g.Home.Id;
                for (int j = 0; j < Schedule.Count; j++)
                {
                    var h = Schedule[j];
                    if (j == i || Results.ContainsKey(h.Index) || h.Date <= Today || Math.Abs(h.Date.DayNumber - y.DayNumber) > 4) continue;
                    if (h.Home.Id != x && h.Away.Id != x) continue;
                    if (h.Home.Id == (hf ? g.Home.Id : g.Away.Id) || h.Away.Id == (hf ? g.Home.Id : g.Away.Id)) continue;
                    Take(h);
                    if (Fits(g.Home.Id, y) && Fits(g.Away.Id, y))
                    {
                        Put(g, y);
                        for (int m = 1; m <= 2 * reach; m++)
                        {
                            var z = h.Date.AddDays(m % 2 == 1 ? (m + 1) / 2 : -m / 2);
                            if (!Open(z) || !Fits(h.Home.Id, z) || !Fits(h.Away.Id, z)) continue;
                            Put(h, z);
                            Schedule[i] = g with { Date = y }; Schedule[j] = h with { Date = z };
                            moves.Add((g, y)); moves.Add((h, z));
                            return true;
                        }
                        Of(g.Home.Id).Remove(y); Of(g.Away.Id).Remove(y);
                    }
                    Put(h, h.Date);
                }
            }
            return false;
        }

        // Run 497: both of g's clubs are blocked on y; one nearby game of each moves to a day where its clubs fit.
        bool DoubleKick(int i, DateOnly y)
        {
            var g = Schedule[i];
            int reach = lastDay.DayNumber - Today.DayNumber;
            List<int> Near(int id) => Enumerable.Range(0, Schedule.Count).Where(j => j != i && !Results.ContainsKey(Schedule[j].Index)
                && Schedule[j].Date > Today && Math.Abs(Schedule[j].Date.DayNumber - y.DayNumber) <= 4
                && (Schedule[j].Home.Id == id || Schedule[j].Away.Id == id)).ToList();
            DateOnly? Spot(ScheduledGame h)
            {
                for (int m = 1; m <= 2 * reach; m++)
                {
                    var z = h.Date.AddDays(m % 2 == 1 ? (m + 1) / 2 : -m / 2);
                    if (Open(z) && Fits(h.Home.Id, z) && Fits(h.Away.Id, z)) return z;
                }
                return null;
            }
            foreach (int j1 in Near(g.Home.Id))
            foreach (int j2 in Near(g.Away.Id))
            {
                if (j1 == j2) continue;
                var h1 = Schedule[j1]; var h2 = Schedule[j2];
                Take(h1); Take(h2);
                if (Fits(g.Home.Id, y) && Fits(g.Away.Id, y))
                {
                    Put(g, y);
                    if (Spot(h1) is { } z1)
                    {
                        Put(h1, z1);
                        if (Spot(h2) is { } z2)
                        {
                            Put(h2, z2);
                            Schedule[i] = g with { Date = y }; Schedule[j1] = h1 with { Date = z1 }; Schedule[j2] = h2 with { Date = z2 };
                            moves.Add((g, y)); moves.Add((h1, z1)); moves.Add((h2, z2));
                            return true;
                        }
                        Of(h1.Home.Id).Remove(z1); Of(h1.Away.Id).Remove(z1);
                    }
                    Of(g.Home.Id).Remove(y); Of(g.Away.Id).Remove(y);
                }
                Put(h1, h1.Date); Put(h2, h2.Date);
            }
            return false;
        }
    }

    /// <summary>S4 (run 470): the cup message's line for your own games that moved for the knockout nights ("" when none).</summary>
    private string Rescheduled(List<(ScheduledGame Game, DateOnly To)> moves)
    {
        if (!Employed || !InNabl) return "";
        var mine = moves.Where(m => m.Game.Home == HumanTeam || m.Game.Away == HumanTeam).ToList();
        if (mine.Count == 0) return "";
        string One((ScheduledGame Game, DateOnly To) m) =>
            $"{(m.Game.Home == HumanTeam ? "home to the " + m.Game.Away.FullName : "at the " + m.Game.Home.FullName)} moves from {m.Game.Date:ddd, MMM d} to {m.To:ddd, MMM d}";
        return $"\n\nRescheduled around the knockout nights, so nobody plays the day before or after one: your game {string.Join("; your game ", mine.Select(One))}.";
    }
}
