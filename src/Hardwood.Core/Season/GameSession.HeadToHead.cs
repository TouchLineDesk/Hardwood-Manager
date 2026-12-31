namespace Hardwood.Core.Season;

/// <summary>Danny's #529: your record against every opponent since the career began, kept in the save.</summary>
public sealed partial class GameSession
{
    public HeadToHeadBook HeadToHeadBook { get; set; } = new();

    /// <summary>Counts this season's results into the book (after every day, before a new season's schedule replaces them).</summary>
    public void SyncHeadToHead() => SyncHeadToHead(null);

    private void SyncHeadToHead(IReadOnlyList<MyGame>? games)
    {
        // Out of work, the book stands where you left it: the club's later games aren't yours (review of bug run B8).
        if (Employed) HeadToHeadBook.Sync(HumanTeam.Id, games ?? MyGames(), Today, WasMine);
        else if (HeadToHeadBook.Since == null) HeadToHeadBook.Sync(HumanTeam.Id, Array.Empty<MyGame>(), Today, WasMine);
    }

    /// <summary>H1039 (bug run B8): a game of this club's from your time there. You take a job between games, so one on the day you came is yours.</summary>
    public bool WasMine(MyGame g) => g.Date >= Job.HiredOn;

    /// <summary>Your club's record against <paramref name="opponent"/> since the book began.</summary>
    public H2HRecord HeadToHead(Model.Team opponent)
    {
        SyncHeadToHead();
        return HeadToHeadBook.Of(HumanTeam.Id, opponent.Id);
    }

    /// <summary>Your club's record against each opponent in <paramref name="games"/>, after one sync.</summary>
    public Dictionary<int, H2HRecord> HeadToHeads(IReadOnlyList<MyGame> games)
    {
        SyncHeadToHead(games);
        return games.Select(g => g.Opponent.Id).Distinct().ToDictionary(id => id, id => HeadToHeadBook.Of(HumanTeam.Id, id));
    }

    /// <summary>"since your career began (Oct 21, 2026)" or, for an older save, "since Oct 21, 2026".</summary>
    public string HeadToHeadSince => HeadToHeadBook.Since is not { } d ? "since your career began"
        : HeadToHeadBook.FromCareerStart ? $"since your career began ({d:MMM d, yyyy})" : $"since {d:MMM d, yyyy} (this save kept no earlier meetings)";
}
