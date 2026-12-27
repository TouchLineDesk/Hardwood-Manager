namespace Hardwood.Core.People;

/// <summary>One answer to a press question or a locker-room situation, with a plain hint of what it will do.</summary>
public sealed class DecisionOption
{
    public string Label { get; set; } = "";
    public string Hint { get; set; } = "";
    /// <summary>K100 (run 558): what the answer is, for a moment whose answers vary. Null elsewhere and in older saves.</summary>
    public string? Key { get; set; }
}

/// <summary>
/// A moment that needs the coach (roadmap: people part 2): a press conference question or a locker-room situation.
/// It waits a week; if you don't answer, your assistant gives the safe answer for you.
/// </summary>
public sealed class PendingDecision
{
    public int Id { get; set; }
    /// <summary>"press" or "locker".</summary>
    public string Kind { get; set; } = "press";
    /// <summary>Which situation (losing-streak, feud, late, ...): decides the effects of each answer.</summary>
    public string Topic { get; set; } = "";
    public int TeamId { get; set; }
    public DateOnly Created { get; set; }
    public DateOnly Expires { get; set; }
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public List<DecisionOption> Options { get; set; } = new();
    /// <summary>The answer your assistant gives if the week runs out.</summary>
    public int SafeOption { get; set; }
    public List<int> PlayerIds { get; set; } = new();
    /// <summary>K100 (run 558): the wage a raise would put him on. 0 elsewhere and in older saves.</summary>
    public long Amount { get; set; }
    public int? Chosen { get; set; }
    public bool Auto { get; set; }
    public string? Outcome { get; set; }
    /// <summary>The inbox message that brought it (the inbox shows the answers under it).</summary>
    public int MessageId { get; set; }
    public bool Open => Chosen == null;
}

/// <summary>A lasting lift (or dent) to a team's spirit from something the coach did: it shifts chemistry's target while it lasts.</summary>
public sealed class SpiritEffect
{
    public int TeamId { get; set; }
    public double Amount { get; set; }
    public DateOnly Until { get; set; }
    public string Reason { get; set; } = "";
}

/// <summary>The press room and the locker room: open moments, recent answers and the spirit they left. Saved as JSON in meta.</summary>
public sealed class MediaDesk
{
    public List<PendingDecision> Decisions { get; set; } = new();
    public List<SpiritEffect> Spirit { get; set; } = new();
    public int NextId { get; set; } = 1;
    public DateOnly LastPress { get; set; }
    public DateOnly LastLocker { get; set; }
    /// <summary>Players the press has already asked about, and when (so the same unhappy player isn't a story every week).</summary>
    public Dictionary<int, DateOnly> AskedAbout { get; set; } = new();
    /// <summary>Answers given in the last four months (a repeated line counts for less).</summary>
    public List<SaidLine> Said { get; set; } = new();
    /// <summary>When each situation last came up (the same locker-room story doesn't repeat for months).</summary>
    public Dictionary<string, DateOnly> LastTopic { get; set; } = new();
    /// <summary>H837 (run 552): how often each locker-room moment has come up, so the next one is told another way. Older saves load with none.</summary>
    public Dictionary<string, int> Told { get; set; } = new();
    /// <summary>Counts by kind and answer, for the critic bot and the tests.</summary>
    public int Answered { get; set; }
    public int AutoAnswered { get; set; }
    /// <summary>The pre-game studio show's tracked picks (#446). Older saves load with none.</summary>
    public StudioDesk Studio { get; set; } = new();
    /// <summary>W1 (run 221): the columnists' preseason picks and their verdicts. Older saves load with none.</summary>
    public ColumnBook Columns { get; set; } = new();

    public IEnumerable<PendingDecision> OpenFor(int teamId) => Decisions.Where(d => d.Open && d.TeamId == teamId);
    public PendingDecision? Find(int id) => Decisions.FirstOrDefault(d => d.Id == id);
    public PendingDecision? ForMessage(int messageId) => Decisions.FirstOrDefault(d => d.MessageId == messageId);
}

/// <summary>The studio panel's picks on your games (#446, run 45), graded at the final.</summary>
public sealed class StudioDesk
{
    public List<StudioPickRecord> Picks { get; set; } = new();
    /// <summary>Run 235: the debates and hot takes on your games, graded at the final. Older saves load with none.</summary>
    public List<Hardwood.Core.Season.StudioTakeRecord> Takes { get; set; } = new();

    /// <summary>Run 235: a panelist's hot takes this season (landed, missed).</summary>
    public (int landed, int missed) TakeRecord(string analyst, int season)
    {
        var mine = Takes.Where(t => t.Kind == Hardwood.Core.Season.StudioTakeRecord.Take && t.Yes == analyst && t.Season == season && t.Held != null).ToList();
        return (mine.Count(t => t.Held == true), mine.Count(t => t.Held == false));
    }

    /// <summary>Run 235: a panelist's debates this season (right, wrong), on either side.</summary>
    public (int right, int wrong) DebateRecord(string analyst, int season)
    {
        var mine = Takes.Where(t => t.Kind == Hardwood.Core.Season.StudioTakeRecord.Debate && (t.Yes == analyst || t.No == analyst) && t.Season == season && t.Held != null).ToList();
        int right = mine.Count(t => (t.Held == true) == (t.Yes == analyst));
        return (right, mine.Count - right);
    }

    /// <summary>An analyst's record on your games in a season.</summary>
    public (int wins, int losses) Record(string analyst, int season)
    {
        var mine = Picks.Where(p => p.Analyst == analyst && p.Season == season && p.Correct != null).ToList();
        return (mine.Count(p => p.Correct == true), mine.Count(p => p.Correct == false));
    }
}

/// <summary>One analyst's pick for one game.</summary>
public sealed class StudioPickRecord
{
    public string Key { get; set; } = "";
    public DateOnly Date { get; set; }
    public int Season { get; set; }
    public string Analyst { get; set; } = "";
    public int HomeId { get; set; }
    public int AwayId { get; set; }
    public int PickId { get; set; }
    public int Margin { get; set; }
    public bool? Correct { get; set; }
    public string Final { get; set; } = "";
}

/// <summary>An answer given, and when.</summary>
public sealed class SaidLine
{
    public string Key { get; set; } = "";
    public DateOnly Date { get; set; }
}
