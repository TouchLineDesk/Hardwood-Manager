using Hardwood.Core.College;

namespace Hardwood.Core.Season;

/// <summary>W7 of the world stories plan (run 251): your program's record chases, told in the inbox (<see cref="ProgramRecordChase"/>).</summary>
public sealed partial class GameSession
{
    private void ProgramRecordDay()
    {
        if (!Employed || !InCollege || World.College is not { } c) return;
        var books = HumanTeam.Money.Program;
        foreach (var story in ProgramRecordChase.Check(c.LegacyOf(HumanTeam.Id), c.Season, HumanTeam, books.Chases, Today))
            Post(story.Title, story.Body, "Roster");
    }
}
