using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>W5 (run 246, `claude/world-stories-plan.md`): your club's rivalries grow from what happens in the save. Playoff
/// series, March meetings, close games and a star who left heat a rivalry; a quiet season cools it. One message a summer
/// when a rivalry turns Heated or hotter; the Schedule's head-to-head card and Home's next game say how hot it is.</summary>
public sealed partial class GameSession
{
    public RivalryBook RivalryBook => League.RivalryHeat;

    /// <summary>The heat floor for a pair: a real college rivalry starts Heated, in-state conference mates Simmering, a pro
    /// club's division rivals a little warm. Everything above it comes from games played in this save.</summary>
    public double RivalryFloor(int us, int them)
    {
        if (World.College is { } cw && cw.RivalryOf(us, them) is { } rv) return rv.InState ? 15 : 35;
        if (FindTeam(us) is { } ta && FindTeam(them) is { } tb && DerbyOf(ta, tb) is { } d) return d.SameMetro || IsDerby(ta, tb) ? Derbies.CityFloor : Derbies.StateFloor;   // L2 (run 475)
        var a = League.Teams.FirstOrDefault(t => t.Id == us);
        var b = a == null ? null : League.Teams.FirstOrDefault(t => t.Id == them);
        return a != null && b != null && a.Division == b.Division ? 10 : 0;
    }

    /// <summary>H457 (run 372): the great derbies abroad, by the clubs' full names.</summary>
    private static readonly (string, string)[] AbroadDerbies =
    {
        ("Crvena zvezda", "Partizan"), ("Real Madrid", "FC Barcelona"), ("Olympiacos", "Panathinaikos"), ("Aris Thessaloniki", "PAOK"),
        ("Fenerbahçe", "Anadolu Efes"), ("Fenerbahçe", "Galatasaray"), ("Zalgiris Kaunas", "Rytas Vilnius"), ("Maccabi Tel Aviv", "Hapoel Tel Aviv"),
        ("Olimpia Milano", "Virtus Bologna"), ("FC Barcelona", "Joventut Badalona"), ("Alba Berlin", "Bayern Munich"),
    };
    public static bool IsDerby(Team? a, Team? b) => a != null && b != null
        && AbroadDerbies.Any(d => d.Item1 == a.FullName && d.Item2 == b.FullName || d.Item1 == b.FullName && d.Item2 == a.FullName);

    /// <summary>L2 (run 475, K81): the derby between two clubs, or null: a great derby abroad, two US clubs in one city or
    /// metro (any level), or two in one state at tiers 3–5. College programs have their own rivalries (C5).</summary>
    public Derby? DerbyOf(Team? a, Team? b)
    {
        if (a == null || b == null || a.Id == b.Id || IsCollegeProgram(a) || IsCollegeProgram(b)) return null;
        if (IsDerby(a, b)) return Hardwood.Core.Season.Derbies.Abroad(a, b);
        return Hardwood.Core.Season.Derbies.Between(a, b, PyramidLevelOf(a), PyramidLevelOf(b));
    }

    /// <summary>L2: tonight's derby for your club against <paramref name="opponent"/>, or null.</summary>
    public Derby? MyDerbyWith(Team opponent) => Employed ? DerbyOf(HumanTeam, opponent) : null;

    /// <summary>Your club's rivalry with <paramref name="opponent"/>, or null when nothing has happened between you (a derby abroad
    /// is heated from the first day).</summary>
    public RivalryHeat? RivalryWith(Team opponent) => !Employed ? null : League.RivalryHeat.Of(HumanTeam.Id, opponent.Id)
        ?? (DerbyOf(HumanTeam, opponent) != null ? new RivalryHeat { ClubId = HumanTeam.Id, OpponentId = opponent.Id, OpponentName = opponent.FullName, Heat = RivalryFloor(HumanTeam.Id, opponent.Id) } : null);

    /// <summary>"Rivalry heat: Heated · 2027-28: they knocked you out in the East First Round, 4-2" (Simmering and up), or null.</summary>
    public string? RivalryHeatLine(Team opponent, int fromLevel = 1)
    {
        if (RivalryWith(opponent) is not { } r || r.Level < fromLevel) return null;
        return $"Rivalry heat: {r.Word}" + (r.Latest is { } m ? $" · {m.Line}" : "");
    }

    /// <summary>At the season's end (the offseason's first day, or the new season's for a summer that skipped it): count the
    /// finished season into the book once, note your best players, and tell any rivalry that turned Heated or hotter.</summary>
    private void FoldRivalries()
    {
        if (!Employed) return;
        var games = MyGames();
        int folded = League.RivalryHeat.Folded.Count;
        var risen = RivalryRules.FoldSeason(League.RivalryHeat, HumanTeam.Id, games, InCollege, id => RivalryFloor(HumanTeam.Id, id), t => t.FullName,
            g => g.Date > Job.HiredOn);
        if (League.RivalryHeat.Folded.Count > folded && !InCollege && games.Any(g => g.Date > Job.HiredOn)) // only the fold that counted the season notes your best players
        {
            League.RivalryHeat.CoreClubId = HumanTeam.Id;
            League.RivalryHeat.Core = HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).Take(RivalryRules.CoreSize).Select(p => p.Id).ToList();
        }
        TellRivalries(risen, "after the season");
    }

    /// <summary>At the new season's start: a star of yours who now plays for a club you meet heats that rivalry (pros only;
    /// college players don't transfer, #1086).</summary>
    private void RivalryStarsMoved()
    {
        var book = League.RivalryHeat;
        if (!Employed || InCollege || book.CoreClubId != HumanTeam.Id || book.Core.Count == 0) return;
        if (!book.SummersCounted.Add($"{HumanTeam.Id}:{League.Season}")) return;
        var opponents = MyGames().Select(g => g.Opponent).Distinct().ToList();
        var risen = new List<RivalryHeat>();
        foreach (var id in book.Core)
            foreach (var opp in opponents)
                if (opp.Roster.FirstOrDefault(p => p.Id == id) is { } p)
                {
                    var r = book.Of(HumanTeam.Id, opp.Id);
                    int was = r?.Level ?? RivalryRules.LevelOf(RivalryFloor(HumanTeam.Id, opp.Id));
                    r = RivalryRules.StarMoved(book, HumanTeam.Id, opp.Id, opp.FullName, p.Name, League.Season, RivalryFloor(HumanTeam.Id, opp.Id));
                    if (r.Level >= RivalryRules.ToldFrom && r.Level > was && r.Level > r.ToldLevel && !risen.Contains(r)) risen.Add(r);
                }
        book.Core.Clear();
        TellRivalries(risen, "over the summer");
    }

    private void TellRivalries(List<RivalryHeat> risen, string when)
    {
        if (risen.Count == 0) return;
        var lines = risen.OrderByDescending(r => r.Heat).Select(r =>
        {
            r.ToldLevel = r.Level;
            var recent = r.Moments.TakeLast(3).Select(m => m.Line);
            return $"{r.OpponentName}: {r.Word.ToLower()}.\n" + string.Join("\n", recent.Select(x => "· " + x));
        });
        string title = risen.Count == 1 ? $"Rivalry with {risen[0].OpponentName}: now {risen[0].Word.ToLower()}" /* H619 (run 468): no "is" for a plural club name */ : $"{risen.Count} rivalries have heated up";
        Post(title, $"What happened {when} has raised the temperature.\n\n" + string.Join("\n\n", lines)
            + "\n\nEvery meeting with a rival says how hot it is (Schedule, the head-to-head card). A season without a big meeting cools it.", "News");
    }
}
