using Hardwood.Core.College;

namespace Hardwood.Core.Season;

/// <summary>Visual run V13: the campus log is written as days close, on every save and on a load. No random draw, and nothing in the game reads it but the Campus page.</summary>
public sealed partial class GameSession
{
    /// <summary>Tests: a career that keeps no log, to play beside one that does.</summary>
    internal bool KeepsNoCampusLog { get; set; }
    private void NoteCampus() { if (HasProgramBuilding && !KeepsNoCampusLog) CampusLog.Note(this); }

    /// <summary>Visual run V15: the coach's own look for his campus (<see cref="CampusLook"/>). For show: no draw, no money, no result. The arena's real name typed in again is no new name.</summary>
    public void SetCampusLook(CampusLook look)
    {
        if (!HasProgramBuilding) return; var books = HumanTeam.Money.Program; string name = CampusLook.Clean(look.Arena); books.Look = null;
        if (string.Equals(name, CampusLook.Clean(CollegeWorld.ArenaInWords(HumanTeam)), StringComparison.OrdinalIgnoreCase)) name = "";
        look = look with { Arena = name }; books.Look = look == CampusLook.Plain ? null : look;
    }
}
