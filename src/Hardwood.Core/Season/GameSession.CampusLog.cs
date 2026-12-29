using Hardwood.Core.College;

namespace Hardwood.Core.Season;

/// <summary>Visual run V13: the campus log is written as days close, on every save and on a load. No random draw, and nothing in the game reads it but the Campus page.</summary>
public sealed partial class GameSession
{
    /// <summary>Tests: a career that keeps no log, to play beside one that does.</summary>
    internal bool KeepsNoCampusLog { get; set; }
    private void NoteCampus() { if (HasProgramBuilding && !KeepsNoCampusLog) CampusLog.Note(this); }
}
