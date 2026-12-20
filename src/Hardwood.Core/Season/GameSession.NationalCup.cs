using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>L11 (run 496): the National Cup in the career (<see cref="NationalCup"/>).</summary>
public sealed partial class GameSession
{
    /// <summary>This season's National Cup, or null (none drawn yet, an older career's season begun before it, or a world
    /// without the cup's shape).</summary>
    public NationalCupSeason? NationalCupNow => League.NationalCup.Current is { } c && c.Season == League.Season ? c : null;

    /// <summary>Your club's next National Cup game, played or not, in the newest round it was drawn in; or null.</summary>
    public NationalCupTie? MyNationalCupTie => Employed && NationalCupNow is { } c
        ? c.Ties.Where(t => t.Has(HumanTeam.Id)).OrderByDescending(t => t.Round).FirstOrDefault() : null;

    /// <summary>A club's tier: 1 in the NBA, 2–5 in the US pyramid, 0 anywhere else.</summary>
    public int UsTier(int id)
    {
        if (League.Teams.Any(t => t.Id == id)) return 1;
        return World.TeamById(id) is { } t && World.LeagueOf(t) is { } c ? UsaPyramid.Level(c.Key) : 0;
    }

    /// <summary>The cup's calendar, at the end of each day: the first round drawn from Oct 20, each tie played on its night,
    /// and the next round drawn once a round is played.</summary>
    private void NationalCupDay()
    {
        if (!NationalCup.Fits(World)) return;
        var cup = NationalCupNow;
        if (cup == null)
        {
            if (Today < new DateOnly(League.Season, 10, 20) || Today > NationalCup.LastStart(League.Season)) return;
            League.NationalCup.Current = cup = new NationalCupSeason { Season = League.Season };
            DrawNationalRound(cup, 0);
            return;
        }
        var due = cup.Ties.Where(t => !t.Played && t.Date <= Today).ToList();
        if (due.Count == 0) return;
        foreach (var tie in due) PlayNationalTie(cup, tie);
        if (!cup.RoundDone) return;
        int round = cup.Newest;
        TellNationalRound(cup, round);
        if (cup.RoundsDrawn < NationalCup.RoundsBuilt) DrawNationalRound(cup, cup.RoundsDrawn);
    }

    /// <summary>Every night a club already has: the world's fixtures, the top league's schedule and both cups' games.</summary>
    private Dictionary<int, HashSet<DateOnly>> ClubNights()
    {
        var map = new Dictionary<int, HashSet<DateOnly>>();
        void Add(int id, DateOnly d) { if (!map.TryGetValue(id, out var s)) map[id] = s = new(); s.Add(d); }
        foreach (var c in World.Playing) foreach (var f in c.Season.Fixtures) { Add(f.HomeId, f.Date); Add(f.AwayId, f.Date); }
        foreach (var g in Schedule) { Add(g.Home.Id, g.Date); Add(g.Away.Id, g.Date); }
        if (Cup is { } nba) foreach (var t in nba.Ties) { Add(t.HomeId, t.Date); Add(t.AwayId, t.Date); }
        if (NationalCupNow is { } nc) foreach (var t in nc.Ties.Where(t => t.Date != default)) { Add(t.HomeId, t.Date); Add(t.AwayId, t.Date); }
        return map;
    }

    private void DrawNationalRound(NationalCupSeason cup, int round)
    {
        var pool = cup.RoundsDrawn == 0 ? new List<(int, int)>()
            : cup.RoundTies(cup.Newest).Select(t => (t.WinnerId!.Value, t.WinnerTier!.Value)).ToList();
        foreach (var key in new[] { UsaPyramid.Tier2, UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 })
        {
            int tier = UsaPyramid.Level(key);
            if (NationalCup.EntryRound(tier) == round) pool.AddRange(World[key].Clubs.Select(t => (t.Id, tier)));
        }
        var ties = NationalCup.Draw(round, pool, People.MediaCast.Hash($"{Seed}:national-cup:{cup.Season}:{round}"));
        var nights = ClubNights();
        var empty = new HashSet<DateOnly>();
        var from = NationalCup.Nominal(cup.Season, round);
        if (from < Today.AddDays(7)) from = Today.AddDays(7);
        foreach (var t in ties)
        {
            var h = nights.GetValueOrDefault(t.HomeId) ?? empty; var a = nights.GetValueOrDefault(t.AwayId) ?? empty;
            // Review (run 496): look up to ten weeks on before giving up; a tie that still finds no clear night keeps the round's
            // date and is named in the diagnostics (CalendarCheck), never silently squeezed.
            t.Date = NationalCup.Night(from, h, a, reach: 70) ?? from;
        }
        cup.Ties.AddRange(ties);
        cup.RoundsDrawn = round + 1;
        TellNationalDraw(cup, round, ties);
    }

    /// <summary>A tie: yours through the full engine, everyone else's by quick result, each on the tie's own hashed stream.</summary>
    private void PlayNationalTie(NationalCupSeason cup, NationalCupTie tie)
    {
        var home = FindTeam(tie.HomeId); var away = FindTeam(tie.AwayId);
        ulong seed = People.MediaCast.Hash($"{Seed}:national-cup:{cup.Season}:{tie.Round}:{tie.HomeId}:{tie.AwayId}");
        if (home == null || away == null)
        {
            // A club gone (it can't be, mid-season): the other goes through.
            tie.HomePoints = home != null ? 2 : 0; tie.AwayPoints = home != null ? 0 : 2;
            return;
        }
        var comp = World.LeagueOf(home);
        var rules = comp?.Profile.Rules ?? League.Rules;
        bool mine = Employed && (home == HumanTeam || away == HumanTeam);
        if (mine)
        {
            var r = _sim.Simulate(home, away, rules, seed, keepLog: true, date: Today);
            tie.HomePoints = r.Home.Points; tie.AwayPoints = r.Away.Points; tie.Overtimes = r.Overtimes;
            var winBox = r.Home.Points > r.Away.Points ? r.Home : r.Away;
            if (winBox.Lines.Count > 0)
            {
                var top = winBox.Lines.OrderByDescending(l => l.Points).ThenBy(l => l.Player.Id).First();
                tie.TopScorer = $"{top.Player.Name} ({top.Points} points)";
            }
            TellMyNationalTie(cup, tie, r);
            return;
        }
        var (hp, ap) = QuickSim.Play(home, away, Today, new Rng(seed), new Dictionary<int, StatLine>(), rules, comp?.Profile.PointsPerTeam ?? 0);
        tie.HomePoints = hp; tie.AwayPoints = ap;
    }

    private string CupClub(int id, int tier)
    {
        var t = FindTeam(id);
        string league = t != null && World.LeagueOf(t) is { } c ? c.Profile.Short : tier == 1 ? "NBA" : "";
        return $"{t?.FullName ?? $"club {id}"} ({NationalCup.TierWord(tier)}{(tier > 1 && league != "" ? $", {league}" : "")})";
    }

    /// <summary>The format, once, with the first round.</summary>
    private static string NationalCupFormat(NationalCupSeason cup) =>
        $"Every club in the US pyramid enters, as in the FA Cup. Tiers 4 and 5 start in the first round ({NationalCup.Nominal(cup.Season, 0):MMM d}); " +
        $"tier 3 joins in the second ({NationalCup.Nominal(cup.Season, 1):MMM d}) and the G League in the third ({NationalCup.Nominal(cup.Season, 2):MMM d}); " +
        $"the NBA's 32 clubs join the 32 left in the Round of 64 in February. One game a tie, at the smaller club's arena (the club drawn first hosts " +
        "when both are in one tier), on a midweek night clear of both clubs' league games.";

    private bool MyClubInPyramid => Employed && HumanLeague is { } l && UsaPyramid.Level(l.Key) is >= 2 and <= 5 && UsaPyramid.IsNational(l.Key);

    private void TellNationalDraw(NationalCupSeason cup, int round, List<NationalCupTie> ties)
    {
        string name = NationalCup.Rounds[round];
        var mine = Employed ? ties.FirstOrDefault(t => t.Has(HumanTeam.Id)) : null;
        string format = round == 0 ? NationalCupFormat(cup) + "\n\n" : "";
        if (mine != null)
        {
            bool home = mine.HomeId == HumanTeam.Id;
            int myTier = home ? mine.HomeTier : mine.AwayTier, theirTier = home ? mine.AwayTier : mine.HomeTier;
            var opp = FindTeam(mine.Other(HumanTeam.Id));
            string why = theirTier < myTier ? $" They're {NationalCup.Gap(myTier, theirTier)} above you: a chance at a giant-killing, and the smaller club hosts."
                : theirTier > myTier ? $" They're {NationalCup.Gap(theirTier, myTier)} below you, so you go to them: the smaller club hosts, and they'll want your scalp."
                : home ? " Same tier; you were drawn first, so you host." : " Same tier; they were drawn first, so they host.";
            Post($"{NationalCup.Name} {name.ToLowerInvariant()}: {(home ? "home to" : "away at")} {opp?.Abbreviation ?? "?"}",
                format + $"You're drawn {(home ? "at home to" : "away at")} {CupClub(mine.Other(HumanTeam.Id), theirTier)}, {mine.Date:ddd, MMM d}.{why}", "League");
            return;
        }
        if (round == 0 && MyClubInPyramid)
        {
            int tier = UsaPyramid.Level(HumanLeague!.Key);
            int enter = NationalCup.EntryRound(tier);
            Post($"The {NationalCup.Name} begins", NationalCupFormat(cup) +
                $"\n\nYour club enters in the {NationalCup.Rounds[enter].ToLowerInvariant()}, drawn once the {NationalCup.Rounds[enter - 1].ToLowerInvariant()} is played.", "League");
            return;
        }
        if (round == 0) PostWorld($"The {NationalCup.Name} begins", NationalCupFormat(cup));
    }

    private void TellMyNationalTie(NationalCupSeason cup, NationalCupTie tie, GameResult r)
    {
        var us = r.Home.Team == HumanTeam ? r.Home : r.Away;
        var them = us == r.Home ? r.Away : r.Home;
        bool won = us.Points > them.Points;
        bool home = us == r.Home;
        int myTier = home ? tie.HomeTier : tie.AwayTier, theirTier = home ? tie.AwayTier : tie.HomeTier;
        string name = NationalCup.Rounds[tie.Round];
        string story = won && theirTier < myTier ? $" A giant-killing: you knocked out a club {NationalCup.Gap(myTier, theirTier)} above you."
            : !won && theirTier > myTier ? $" Knocked out by a club {NationalCup.Gap(theirTier, myTier)} below you: a giant-killing, and you were the giant."
            : "";
        int next = tie.Round + 1;
        string after = !won ? " Out of the cup; the league season goes on."
            : next < NationalCup.RoundsBuilt ? $" You're in the draw for the {NationalCup.Rounds[next].ToLowerInvariant()}."
            : $" You're in the {NationalCup.Rounds[next]}, where the NBA's 32 clubs join.";
        Post($"{NationalCup.Name} {name.ToLowerInvariant()}: {(won ? "W" : "L")} {us.Points}-{them.Points} v {them.Team.Abbreviation}",
            $"{(won ? "You beat" : "You lost to")} {them.Team.TheFullName} {Math.Max(us.Points, them.Points)}-{Math.Min(us.Points, them.Points)} " +
            $"{(home ? "at home" : $"in {them.Team.City}")}{(r.Overtimes > 0 ? " after overtime" : "")}.{story}{after}" +
            (tie.TopScorer != null ? $" Top scorer for the winners: {tie.TopScorer}." : "") +
            "\n\nCup games don't count in the league table or the season's statistics.", "Game");
        foreach (var (p, inj) in r.Injuries.Where(x => x.player.TeamId == HumanTeam.Id))
        {
            int days = inj.DaysOut(Today);
            if (inj.AttributeLoss <= 0 && days <= KnockDays) { WeekKnocks.Add($"{p.Name}: {inj.Name}, out about {days} days (back {inj.ReturnDate:MMM d})"); continue; }
            Post($"{p.Name} injured: {inj.Name}", $"Out approximately {days} days (expected return {inj.ReturnDate:MMM d}).{(inj.AttributeLoss > 0 ? " The medical staff expect some lasting loss of athleticism." : "")}", "Medical");
        }
    }

    /// <summary>The round's story for the digest: how many went to the smaller club, and the biggest giant-killings (yours is
    /// told in its own message, so it isn't repeated here).</summary>
    private void TellNationalRound(NationalCupSeason cup, int round)
    {
        var ties = cup.RoundTies(round);
        string name = NationalCup.Rounds[round];
        var kills = ties.Where(t => t.GiantKilling && !(Employed && t.Has(HumanTeam.Id)))
            .OrderByDescending(t => t.WinnerTier - t.LoserTier).ThenBy(t => t.Date).ThenBy(t => t.HomeId).ToList();
        int all = ties.Count(t => t.GiantKilling), across = ties.Count(t => t.HomeTier != t.AwayTier);
        string Line(NationalCupTie t)
        {
            int wp = Math.Max(t.HomePoints!.Value, t.AwayPoints!.Value), lp = Math.Min(t.HomePoints!.Value, t.AwayPoints!.Value);
            return $"{CupClub(t.WinnerId!.Value, t.WinnerTier!.Value)} {wp}-{lp} {CupClub(t.LoserId!.Value, t.LoserTier!.Value)}";
        }
        int next = round + 1;
        string ahead = next < NationalCup.RoundsBuilt
            ? $"{ties.Count} clubs go through to the {NationalCup.Rounds[next].ToLowerInvariant()}, where {(next == 1 ? "tier 3" : "the G League")}'s 32 clubs join them."
            : $"{ties.Count} clubs are left for the Round of 64 in February, where the NBA's 32 clubs join them.";
        int lowest = ties.Select(t => t.WinnerTier!.Value).DefaultIfEmpty(0).Max();
        int lowestCount = ties.Count(t => t.WinnerTier == lowest);
        string survivors = lowest >= 3 ? $" {lowestCount} {NationalCup.TierWord(lowest)} club{(lowestCount == 1 ? " is" : "s are")} still in." : "";
        PostWorld($"The {NationalCup.Name}: the {name.ToLowerInvariant()}",
            $"{all} of the {across} ties between clubs from different tiers went to the club from the lower tier." +
            (kills.Count > 0 ? "\n\nThe giant-killings:\n" + string.Join("\n", kills.Take(6).Select(Line)) + (kills.Count > 6 ? $"\n… and {kills.Count - 6} more." : "") : "") +
            $"\n\n{ahead}{survivors}");
    }
}
