using Hardwood.Core.Engine;
using Hardwood.Core.International;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// `danny-pick-every-squad-dec12` part 2 (run 421): the U23 side's own tactic, rotation and captains, apart from the senior
/// team's. Shown by the top bar's U23 button only in a U23 summer (your nation in the U23 Nations Cup's field, not yet played)
/// or while a U23 call-up is open; the U23 Nations Cup dresses your side with it. Saved as
/// <see cref="NationalCoaching.U23Setup"/> (left out while null, so older saves load with none).
/// </summary>
public sealed partial class GameSession
{
    private Team? _u23Side;
    private NationalTeam? _u23Team;
    private string _u23Key = "";
    private string? _u23Fresh;
    private (int Day, string Code, bool In)? _u23FieldCache;

    /// <summary>The U23 side's id (below the senior national side's).</summary>
    public const int U23SideId = NationalSideId - 1;

    /// <summary>Run 421: the year of the U23 Nations Cup your nation is about to play (this summer's, not yet played, your nation
    /// in its field), else null. A U23 call-up's year counts even before the field is looked up.</summary>
    public int? U23SummerYear
    {
        get
        {
            var job = NationalJobState;
            if (job.Code is not { } code) return null;
            if (job.CallUp is { Youth: true } c && int.TryParse(c.Key.AsSpan(3), out int cy))
                return World.International.U23Cups.Any(x => x.Year == cy) ? null : cy; // played: in the record now
            int y = Today.Year;
            if (Phase != SessionPhase.Offseason || U23Cup.EventIn(y) is null) return null;
            if (World.International.U23Cups.Any(x => x.Year == y)) return null;
            if (_u23FieldCache is { } f && f.Day == Today.DayNumber && f.Code == code) return f.In ? y : null;
            bool inField = U23Cup.FieldOf(this, y).Any(t => t.Nation.Code == code); // a world-wide pass: once a day
            _u23FieldCache = (Today.DayNumber, code, inField);
            return inField ? y : null;
        }
    }

    /// <summary>Run 421 review: the U23 Nations Cup's first day while the U23 side is shown (its rotation is read for that day).</summary>
    public DateOnly? U23CupStart => U23SummerYear is { } y && U23Cup.EventIn(y) is { } ev ? (ev.Start < Today ? Today : ev.Start) : null;

    /// <summary>Run 421: whether the U23 button shows (Danny: "shown only in a U23 summer or while a U23 call-up is open").</summary>
    public bool U23SwitchOpen => U23SummerYear != null;

    /// <summary>Run 421: the twelve the U23 side shows: the open U23 call-up's twelve, else the twelve named for the event, else your
    /// last U23 twelve, else the federation's.</summary>
    private List<int>? U23TwelveIds(int year)
    {
        var job = NationalJobState;
        if (job.CallUp is { Youth: true, Twelve.Count: > 0 } c) return c.Twelve;
        if (job.EventTwelves?.GetValueOrDefault(CallUps.U23Key(year)) is { Count: > 0 } named) return named;
        return job.U23Picks is { Count: > 0 } last ? last : null;
    }

    /// <summary>Run 421: your nation's U23 twelve as it stands (the players' clubs for the Squad page), or null outside a U23 summer.</summary>
    public NationalTeam? U23Team { get { _ = U23Side; return _u23Side == null ? null : _u23Team; } }

    /// <summary>
    /// Run 421: your U23 side as a team the Squad, Tactics and Rotation pages can show and edit, while <see cref="U23SwitchOpen"/>
    /// (null otherwise). Its tactic, depth chart and captains are your saved <see cref="NationalCoaching.U23Setup"/>; until you
    /// change something nothing is saved and the U23 Nations Cup plays the engine's own plan (as before).
    /// </summary>
    public Team? U23Side
    {
        get
        {
            var job = NationalJobState;
            if (job.Code is not { } code || U23SummerYear is not { } y || U23Cup.EventIn(y) is not { } ev)
            {
                CommitU23Side(); _u23Side = null; _u23Team = null; _u23Key = ""; return null;
            }
            var ids = U23TwelveIds(y);
            // Review (run 421): kept while the twelve doesn't change (a world-wide pass otherwise), as the senior side is.
            string key = $"{code}|{y}|{(ids == null ? "" : string.Join(",", ids))}";
            if (_u23Side != null && _u23Key == key) return _u23Side;
            CommitU23Side();
            var entries = WorldCup.Entries(this, ev.Start).Where(e => U23Cup.Eligible(e.P, y)).ToList();
            var picks = ids == null ? null : new Dictionary<string, IReadOnlyCollection<int>> { [code] = ids };
            var team = NationalTeams.Build(entries, ev.Start, picks).FirstOrDefault(t => t.Nation.Code == code);
            if (team == null) { _u23Side = null; _u23Team = null; _u23Key = ""; return null; }
            bool fresh = job.U23Setup == null;
            var setup = job.U23Setup ?? new NationalSetup();
            var side = new Team
            {
                Id = U23SideId, City = team.Name, Name = "U23", Abbreviation = code, Division = "FIBA",
                PrimaryColor = NationColours.Of(code).Primary, SecondaryColor = NationColours.Of(code).Secondary,
            };
            foreach (var x in team.Squad) side.Roster.Add(x.Player);
            side.Tactic = setup.Tactic; // the saved object itself: the pages edit it in place
            side.DepthChart = setup.Depth;
            foreach (var c in setup.Captains) side.CaptainIds.Add(c);
            if (fresh) CoachAi.AssistantSetup(side);
            _u23Fresh = fresh ? SideKey(side) : null;
            _u23Side = side; _u23Team = team; _u23Key = key;
            return side;
        }
    }

    /// <summary>Run 421: your saved U23 setup with any change made on the U23 side's pages taken in first. Null with no national
    /// job or before you change anything.</summary>
    public NationalSetup? U23SetupNow
    {
        get { CommitU23Side(); return NationalJobState.Code == null ? null : NationalJobState.U23Setup; }
    }

    /// <summary>Run 421: copy the U23 side's tactic, depth chart and captains into the saved U23 setup (never the senior one).</summary>
    private void CommitU23Side()
    {
        if (_u23Side is not { } side) return;
        var job = NationalJobState;
        if (job.Code == null || side.Abbreviation != job.Code) { _u23Side = null; _u23Team = null; _u23Key = ""; return; }
        if (job.U23Setup == null && _u23Fresh == SideKey(side)) return; // only looked at: nothing to keep
        _u23Fresh = null;
        var setup = job.U23Setup ??= new NationalSetup();
        setup.Tactic = side.Tactic;
        setup.Depth = side.DepthChart;
        setup.Captains = side.CaptainIds.OrderBy(i => i).ToList();
    }
}
