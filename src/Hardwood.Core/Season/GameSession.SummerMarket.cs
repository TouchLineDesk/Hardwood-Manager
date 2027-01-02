using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>The summer market: buyouts, stashes, free agency abroad, the lottery and the draft. (Moved out of GameSession.cs; no logic changes.)</summary>
public sealed partial class GameSession
{
    /// <summary>Buy an overseas player out of his contract and sign him; also brings over a stashed pick. Null = done, else why not.</summary>
    public string? BuyOut(Player p)
    {
        if (!Employed) return "You aren't coaching a team right now.";
        if (Abroad) return $"Only {Hardwood.Core.Names.Brand.Top} clubs buy players out of overseas contracts.";
        if (Offseason == null) return "Players can only move in the summer.";
        var terms = Hardwood.Core.World.WorldMarket.Terms(World, Offseason, HumanTeam, p);
        if (!terms.Possible) return terms.Note;
        var club = Hardwood.Core.World.WorldMarket.ClubOf(World, p);
        if (!Hardwood.Core.World.WorldMarket.BuyOut(World, Offseason, HumanTeam, p)) return "The move fell through.";
        Post($"{p.Name} signs", $"{p.Name} leaves {club?.FullName} and joins you. {terms.Note} He signs for {Budgets.Money(terms.NablSalary)} a year.", "Roster");
        SaveNow();
        return null;
    }

    /// <summary>Send one of this year's draft picks to play overseas, keeping his rights. Null = done, else why not.</summary>
    public string? Stash(Player p)
    {
        if (!Employed) return "You aren't coaching a team right now.";
        if (Abroad) return $"Only {Hardwood.Core.Names.Brand.Top} clubs have draft picks.";
        if (Offseason == null) return "Picks can only be stashed in the summer.";
        if (Hardwood.Core.World.WorldMarket.CannotStash(Offseason, HumanTeam, p) is { } why) return why;
        if (!Hardwood.Core.World.WorldMarket.Stash(World, Offseason, HumanTeam, p, new Rng(World.NextRngSeed())))
            return "No overseas club has room for him under its import limit.";
        var club = Hardwood.Core.World.WorldMarket.ClubOf(World, p)!;
        Post($"{p.Name} stashed", $"{p.Name} will play for {club.FullName}. You keep his rights and can bring him over in a later summer (buyout ${p.Contract!.Buyout / 1e6:F2}M).", "Roster");
        SaveNow();
        return null;
    }

    /// <summary>Free agency opens on the open market: the world and the computer clubs move, then your offers.</summary>
    private void OpenFreeAgencyOnTheOpenMarket()
    {
        NewWindow();
        SnapFreeAgencyClass();   // run 519: the tracker's top ten, before anyone moves
        LeagueMarketsSummer(opening: true);   // H1044 (run L3): each league's clubs buy from each other first
        Hardwood.Core.World.WorldMarket.AiMoves(World, Offseason!, ControlledTeamId);
        Offseason!.AiFreeAgency(ControlledTeamId);
        AiTransferRound(15); // the summer transfer market (decision #87)
        if (Employed && !InCollege && _rng.Chance(0.6)) MaybeBidForYourPlayer();
        foreach (var (title, body) in World.News) PostWorld(title, body); MaybePostDigest(); // run 42: the summer's headlines wait (one digest a summer, at the new season)
        World.News.Clear(); World.CollegeTitles.Clear();
        if (Employed && !InCollege) // college programs don't sign pros (C2)
        {
            var grads = League.FreeAgents.Where(p => p.RookieSeason == League.Season + 1).OrderByDescending(p => p.CurrentAbility).Take(6).ToList();
            Post("Free agency is open", $"Make offers to free agents on the Offseason page. {MyBudgetLine}."
                + (grads.Count > 0 ? $"\n\nThe best of this year's college graduates still available: {string.Join(", ", grads.Select(p => $"{p.Name} ({p.PrimaryPosition}, {p.CurrentAbility})"))}." : ""), "Roster");
        }
        StarBidsSummerDay();   // run 484 (L4): bigger clubs bid for a lower club's best players as free agency opens
        OffersSummerDay();   // K78 (run 612)
    }

    /// <summary>H59 (run 109): the same for a club below the NBA or abroad, which never drafts unless it is promoted into it.</summary>
    public const string NoPickReasonOutsideNba = "You have no pick this year: only NBA clubs draft (the top three in each division, the clubs promoted from the second tier and the third-place tournament's winner).";

    /// <summary>Why a club has no draft pick (the lottery's rule; H59 shows it on the Draft tab too).</summary>
    public const string NoPickReason = "You have no pick this year: picks go to the top three in each NBA division, the clubs promoted from the second tier, and the third-place tournament's winner.";

    /// <summary>D40: the lottery's order, posted when the summer opens.</summary>
    private void AnnounceDraftLottery()
    {
        var o = Offseason!;
        string Line(int i) => $"{i + 1}. {o.PickOwners[i].FullName}" + (i == o.PickOwners.Count - 1 && o.Outcome.ThirdPlaceWinner == o.PickOwners[i] ? " (the third-place tournament's extra pick)" : "");
        var ours = Enumerable.Range(0, o.PickOwners.Count).Where(i => o.PickOwners[i] == HumanTeam).Select(i => i + 1).ToList();
        // Run 472: outside the NBA with no pick, the lottery is a digest line, so the no-pick reason isn't its first sentence.
        string mine = !Employed || InCollege || (OutsideTopLeague && ours.Count == 0) ? "" : ours.Count == 0 ? (InNabl ? NoPickReason : NoPickReasonOutsideNba) + "\n\n"
            : $"You pick {string.Join(" and ", ours.Select(Ordinal))}. When the draft reaches you, choose on the Offseason page (Draft), or press Continue and your scouts pick for you.\n\n";
        // Review (run 472): a club outside the NBA that owns a pick (a tier-2 division winner) keeps the lottery as its own message.
        if (ours.Count > 0 && OutsideTopLeague) Post("The draft lottery", mine + $"The best {o.Prospects.Count} college graduates go in a one-round draft before free agency; everyone else from the class is a free agent. Every eligible club had the same odds.\n\n" + string.Join("\n", Enumerable.Range(0, o.PickOwners.Count).Select(Line)), "Draft");
        else PostPro("The draft lottery", mine + $"The best {o.Prospects.Count} college graduates go in a one-round draft before free agency; everyone else from the class is a free agent. Every eligible club had the same odds.\n\n" + string.Join("\n", Enumerable.Range(0, o.PickOwners.Count).Select(Line)), "Draft",
            o.PickOwners.Count > 0 ? $"{o.PickOwners[0].FullName} pick first in the {Hardwood.Core.Names.Brand.TopShort}'s one-round draft." : null);
    }

    /// <summary>
    /// CS4 (run 129): pro league news (the champions, the third-place tournament, the awards, the Hall of Fame, the draft
    /// lottery) is world news for a college coach: it rides in the weekly digest instead of a message of its own.
    /// </summary>
    public void PostPro(string title, string body, string category = "League", string? brief = null)
    {
        // K16 (run 155): of the pros' news, a college coach keeps only the draft's (his graduates' night).
        if (Employed && InCollege) PostWorld(title, body, college: category == "Draft");
        // Run 472 (L1, K80/K71): a coach in the pyramid or abroad reads the NBA's nights in his digest, one line each (a story
        // that names his club still comes to him: PostWorld's own rule).
        else if (OutsideTopLeague)
        {
            // Review (run 472): told once, also after a reload while the NBA's postseason stays complete and his league plays on.
            if (WorldDigest.Any(d => d.Title == title) || Inbox.Any(m => m.Date >= Today.AddDays(-60) && (m.Title == title || m.Body.Contains($"• {title}")))) return;
            PostWorld(title, brief ?? body);
        }
        else Post(title, body, category);
    }

    /// <summary>D40: who went where.</summary>
    private void AnnounceDraft()
    {
        var picks = Offseason!.Report.Draft;
        if (picks.Count == 0) return;
        RefreshProPitch(); // CP3: the drafted graduates are pros now
        string Row(DraftPick d) => $"{d.Pick}. {d.Team.Abbreviation}: {d.Player.Name} ({d.Player.PrimaryPosition}, {d.Player.CurrentAbility})";
        var first = picks[0];
        PostWorld($"Draft: {first.Player.Name} goes first to {first.Team.TheFullName}", string.Join("\n", picks.Select(Row)) + "\n\nEveryone else from this year's class is a free agent.", college: true);
        var ours = picks.Where(d => d.Team == HumanTeam).ToList();
        // CS4 (run 129): a college coach hears where his own graduates went. CP3 (run 132): after a load mid-summer the
        // graduates come from the alumni record, a class with nobody picked hears so too, and the message ends with the
        // program's pro record (the alumni tracker on the College page).
        if (Employed && InCollege && (_myGraduates ?? GraduatesOf(HumanTeam, Offseason.Season + 1)) is { Count: > 0 } grads)
        {
            var mine = picks.Where(d => grads.Contains(d.Player.Id)).ToList();
            var undrafted = grads.Count - mine.Count;
            string record = ProRecordOf(HumanTeam).Summary(Names.Brand.TopShort);
            Post(mine.Count == 0 ? "Draft: none of your graduates is picked" : mine.Count == 1 ? $"Draft: {mine[0].Player.Name} goes {Ordinal(mine[0].Pick)} to {mine[0].Team.TheFullName}" : $"Draft: {mine.Count} of your graduates are picked",
                (mine.Count == 0 ? $"The pros passed on all {grads.Count} of this year's graduates. They're free agents, and any club can still sign them."
                    : string.Join("\n", mine.Select(d => $"Pick {d.Pick}: {d.Player.Name} ({d.Player.PrimaryPosition}, {d.Player.CurrentAbility}) to {d.Team.FullName}."))
                    + (undrafted > 0 ? $"\n\n{undrafted} more of your graduates went undrafted and are free agents." : ""))
                + $"\n\nYour program in the pros: {record}. Follow them on the College page (Your pros); top recruits hear about it.", "Draft");
            _myGraduates = null;
        }
        if (Employed && !InCollege && ours.Count > 0)
        {
            // Run 458 (K79): your pick is draft night's story, not a list line: where the board had him, the studio's grade,
            // and for a top-three pick the city's welcome.
            // The draft's pool is one graduate a pick, so the drafted are the whole board the broadcast ranked (review answered).
            var board = DraftNight.BoardOf(Offseason, p => p.PotentialAbility);
            string Line(DraftPick d)
            {
                var p = d.Player;
                int rank = board.IndexOf(p) + 1;
                return $"Pick {d.Pick}: {p.Name} ({p.PrimaryPosition}, age {p.Age(Offseason.Date)}, CA {p.CurrentAbility}, potential {p.PotentialAbility}"
                    + (SchoolOfGraduate(p) is { } sch ? $", from {sch}" : "") + $"). Our board had him {DraftNight.OrdinalOf(Math.Max(1, rank))}: the studio's {DraftNight.GradeLine(Math.Max(1, rank), d.Pick, DraftNight.PassedOver(board, Offseason.Report.Draft, d))}."
                    + $"\nHis deal: ${p.Contract!.Salary / 1e6:F2}M a year for {p.Contract.Years} years (your option on the last).";
            }
            var top = ours.OrderBy(d => d.Pick).First();
            string welcome = top.Pick <= 3
                ? $"\n\n{HumanTeam.City} has its new face: {top.Player.Name} was the {DraftNight.OrdinalOf(top.Pick)} pick in the country, and the fans at the draft party chanted his name. He reports for summer workouts next week."
                : "";
            Post(ours.Count == 1 ? $"Draft night: {top.Player.Name} is yours at No. {top.Pick}" : $"Draft night: your {ours.Count} picks",
                string.Join("\n\n", ours.OrderBy(d => d.Pick).Select(Line)) + welcome
                + "\n\nThe night's broadcast is on the Offseason page (Draft night)."
                + (League.Finance.OpenMarket ? (ours.Count == 1 ? "\n\nA pick is compulsory, so the owner has added the rookie's wage to your wage budget." : "\n\nA pick is compulsory, so the owner has added each rookie's wage to your wage budget.") : ""), "Draft");
        }
    }

    /// <summary>Human draft pick; then AI picks run until the human is on the clock again or the draft ends.</summary>
    public DraftPick MakePick(Player prospect)
    {
        Offseason!.HumanTeamId ??= ControlledTeamId; // a restored summer (a save made mid-draft) didn't carry it
        var pick = Offseason.MakePick(prospect);
        Offseason.AutoDraftUntil(ControlledTeamId);
        if (Offseason.DraftComplete) AdvanceOffseason();
        SaveNow();
        return pick;
    }

    private List<int>? _summerRoster;
    /// <summary>H548: abroad, the roster the summer began with, for the "Summer business" report. Saved (optional), so a career reloaded mid-summer still gets the report.</summary>
    internal List<int>? SummerRosterIds { get => _summerRoster; set => _summerRoster = value; }
    /// <summary>This summer's graduates of the coached program, for the draft's message (not saved: a load mid-summer skips it).</summary>
    private HashSet<int>? _myGraduates;

    /// <summary>CP3: a program's graduates of one summer, from the alumni record (survives a save and load).</summary>
    internal HashSet<int>? GraduatesOf(Team program, int summer) =>
        World.College?.Alumni.Where(kv => kv.Value.ProgramId == program.Id && kv.Value.Year == summer).Select(kv => kv.Key).ToHashSet();

    /// <summary>Abroad: what the sporting director did over the summer.</summary>
    private void SummerReport()
    {
        if (_summerRoster == null) return;
        var now = HumanTeam.Roster.Select(p => p.Id).ToHashSet();
        var left = _summerRoster.Where(id => !now.Contains(id)).Select(id => League.FreeAgents.Concat(League.Retired).Concat(World.Players).Concat(League.AllActivePlayers).FirstOrDefault(p => p.Id == id)?.Name).Where(n => n != null).ToList();
        var joined = HumanTeam.Roster.Where(p => !_summerRoster.Contains(p.Id)).Select(p => $"{p.Name} ({p.PrimaryPosition}, {p.CurrentAbility})").ToList();
        Post("Summer business", (left.Count > 0 ? $"Left: {string.Join(", ", left)}." : "Nobody left.") + "\n\n"
            + (joined.Count > 0 ? $"Joined: {string.Join(", ", joined)}." : "No new signings.") + $"\n\nSquad size: {HumanTeam.Roster.Count}.", "Roster");
        _summerRoster = null;
    }
}
