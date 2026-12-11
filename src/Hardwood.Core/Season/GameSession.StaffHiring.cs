using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>Hiring and releasing staff. (Moved out of GameSession.cs; no logic changes.)</summary>
public sealed partial class GameSession
{
    // ------------------------------------------------------------------------------------------
    // Staff
    // ------------------------------------------------------------------------------------------
    /// <summary>What a staff member would be paid at your club: NABL wages at home, your league's scale abroad.</summary>
    public long StaffPayFor(Staff st) => !Abroad ? Generation.StaffGenerator.SalaryFor(st)   // H505 (run 372): by his ratings, not his last salary
        : Math.Max(1_000, (long)Math.Round(Generation.StaffGenerator.SalaryFor(st) * Budgets.StaffScale(MySalaryScale) / 1000) * 1000);

    public bool HireStaff(Staff st, long? wage = null, int? years = null)
    {
        if (!Employed) return false;   // run 81 (code review, like H43): out of work there are no staff of yours to change
        if (!League.FreeStaff.Remove(st)) return false;
        var existing = HumanTeam.Staff.FirstOrDefault(x => x.Role == st.Role);
        if (existing != null) { HumanTeam.Staff.Remove(existing); existing.TeamId = null; League.FreeStaff.Add(existing); }
        st.TeamId = HumanTeam.Id;
        st.ContractYears = years ?? Math.Max(1, st.ContractYears);
        st.Salary = wage ?? StaffPayFor(st);
        HumanTeam.Staff.Add(st);
        Post($"Hired {st.Name}", $"{st.Name} joins as {Staff.RoleWords(st.Role, CollegeWords)} {(InNabl ? $"on {Hardwood.Core.Presentation.Articles.With(st.ContractYears)}-year deal at" : "for")} ${st.Salary / 1e6:F2}M{(InNabl ? "" : " a year")}." + (existing != null ? $" {existing.Name} has been let go." : ""), "Staff");
        SaveNow();
        return true;
    }

    public void FireStaff(Staff st)
    {
        if (!Employed) return;   // run 81 (code review, like H43)
        if (!HumanTeam.Staff.Remove(st)) return;
        st.TeamId = null;
        League.FreeStaff.Add(st);
        Post($"Released {st.Name}", $"{Staff.RoleName(st.Role, CollegeWords)} {st.Name} has left the organisation.", "Staff");
        SaveNow();
    }
}
