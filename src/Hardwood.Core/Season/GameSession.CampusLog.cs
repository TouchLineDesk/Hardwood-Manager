using Hardwood.Core.College;

namespace Hardwood.Core.Season;

/// <summary>Visual run V13: the campus log is written as days close, on every save and on a load. No random draw, and nothing in the game reads it but the Campus page.</summary>
public sealed partial class GameSession
{
    /// <summary>Tests: a career that keeps no log, to play beside one that does.</summary>
    internal bool KeepsNoCampusLog { get; set; }
    private void NoteCampus() { if (HasProgramBuilding && !KeepsNoCampusLog) CampusLog.Note(this); }

    /// <summary>Visual run V16: the men with a game in the leagues below the top one, this season or before.</summary>
    internal IReadOnlySet<int> PlayedBelow() => LowerCareers.Past.Keys.Concat(LowerSeasonLines().Keys).ToHashSet();

    /// <summary>Visual run V15: the coach's own look for his campus (<see cref="CampusLook"/>). For show: no draw, no money, no result. The arena's real name typed in again is no new name.</summary>
    public void SetCampusLook(CampusLook look)
    {
        if (!HasProgramBuilding) return; var books = HumanTeam.Money.Program; string name = CampusLook.Clean(look.Arena); var was = books.Look; books.Look = null;
        if (string.Equals(name, CampusLook.Clean(CollegeWorld.ArenaInWords(HumanTeam)), StringComparison.OrdinalIgnoreCase)) name = "";
        // V16: a court or a gym takes a name the program can honour, or keeps the one it has.
        var had = was ?? CampusLook.Plain; var may = CampusMemory.Honourable(this, HumanTeam); string Honour(string who, string old) => who == old || may.Contains(who) ? who : "";
        string section = StudentSection.CleanName(look.Section);
        look = look with { Arena = name, Court = Honour(look.Court, had.Court), Gym = Honour(look.Gym, had.Gym), Section = section, Tradition = section.Length == 0 ? StudentTradition.None : look.Tradition }; books.Look = look == CampusLook.Plain ? null : look;
    }
}
