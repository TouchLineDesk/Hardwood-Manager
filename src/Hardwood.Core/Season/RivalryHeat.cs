using System.Text.Json.Serialization;

namespace Hardwood.Core.Season;

/// <summary>One thing that happened between your club and a rival: "2027-28: they knocked you out in the second round, 4-3".</summary>
public sealed class RivalryMoment
{
    /// <summary>The season label it belongs to ("2027-28"), or "summer 2028" for a move over the summer.</summary>
    public string When { get; set; } = "";
    public string Text { get; set; } = "";
    /// <summary>The heat it added.</summary>
    public int Heat { get; set; }
    [JsonIgnore] public string Line => $"{When}: {Text}";
}

/// <summary>Your club's rivalry with one opponent: how hot it is and why (W5, run 246).</summary>
public sealed class RivalryHeat
{
    public int ClubId { get; set; }
    public int OpponentId { get; set; }
    public string OpponentName { get; set; } = "";
    /// <summary>0–100. Cools by <see cref="RivalryRules.Cooling"/> each season, and never below the pair's floor.</summary>
    public double Heat { get; set; }
    /// <summary>The highest level the inbox has told (so a rise is told once, and a rivalry that cooled can be told again).</summary>
    public int ToldLevel { get; set; }
    /// <summary>The moments, oldest first (at most <see cref="RivalryRules.MaxMoments"/>).</summary>
    public List<RivalryMoment> Moments { get; set; } = new();
    [JsonIgnore] public int Level => RivalryRules.LevelOf(Heat);
    [JsonIgnore] public string Word => RivalryRules.Words[Level];
    /// <summary>The newest moment with heat in it, or null.</summary>
    [JsonIgnore] public RivalryMoment? Latest => Moments.LastOrDefault();
}

/// <summary>
/// W5 (run 246, `claude/world-stories-plan.md`): your club's rivalries grow from what happens in the save. Saved as optional
/// meta <c>rivalry_heat</c>; an older save starts empty and fills from its next season. Nothing here draws a random number.
/// </summary>
public sealed class RivalryBook
{
    /// <summary>Key "club:opponent".</summary>
    public Dictionary<string, RivalryHeat> Pairs { get; set; } = new();
    /// <summary>The seasons already counted, as "club:first game's date".</summary>
    public HashSet<string> Folded { get; set; } = new();
    /// <summary>Your best players when the last season ended (for "he left you for them"): club id and player ids.</summary>
    public int CoreClubId { get; set; }
    public List<int> Core { get; set; } = new();
    /// <summary>The summers whose moves were already counted, as "club:year".</summary>
    public HashSet<string> SummersCounted { get; set; } = new();

    public static string Key(int club, int opponent) => $"{club}:{opponent}";
    public RivalryHeat? Of(int club, int opponent) => Pairs.TryGetValue(Key(club, opponent), out var r) ? r : null;
    public IEnumerable<RivalryHeat> OfClub(int club) => Pairs.Values.Where(p => p.ClubId == club);

    internal RivalryHeat Get(int club, int opponent, string name)
    {
        if (!Pairs.TryGetValue(Key(club, opponent), out var r)) Pairs[Key(club, opponent)] = r = new RivalryHeat { ClubId = club, OpponentId = opponent };
        if (name.Length > 0) r.OpponentName = name;
        return r;
    }
}

/// <summary>The rules: what heats a rivalry and how fast it cools. All of it reads finished games; no random number.</summary>
public static class RivalryRules
{
    public static readonly string[] Words = { "Cool", "Simmering", "Heated", "Fierce", "Bitter" };
    private static readonly int[] Steps = { 0, 15, 35, 60, 80 };
    /// <summary>The level the inbox and Home start talking at (Heated).</summary>
    public const int ToldFrom = 2;
    /// <summary>What a season leaves of last season's heat above the pair's floor.</summary>
    public const double Cooling = 0.6;
    public const int Meeting = 1, CloseGame = 2, CloseMargin = 3, BigStage = 25, Final = 10, Epic = 8, StarLeft = 12, MaxMoments = 8;
    /// <summary>Your best players at a season's end whose next club is noted.</summary>
    public const int CoreSize = 3;

    public static int LevelOf(double heat)
    {
        int l = 0;
        for (int i = 1; i < Steps.Length; i++) if (heat >= Steps[i]) l = i;
        return l;
    }

    /// <summary>"2027-28" for a season whose first game is in <paramref name="year"/> (Oct–Dec) or the next (Jan–Jun).</summary>
    public static string SeasonLabel(DateOnly firstGame)
    {
        int y = firstGame.Month >= 7 ? firstGame.Year : firstGame.Year - 1;
        return $"{y}-{(y + 1) % 100:00}";
    }

    /// <summary>A game on the big stage: a playoff, a knockout round, March, a conference tournament. A league's regular
    /// season, a college invitational or showcase, a cup's or a continental league's group stage are not.</summary>
    public static bool IsBigStage(MyGame g, bool college)
    {
        if (college) return g.Group == College.CollegeWorld.Madness || g.Group == College.CollegeWorld.Nit || g.Group.EndsWith(" tournament") && g.Group != Postseason.ThirdPlaceName;
        if (g.Group == ScheduleFilter.Playoffs) return true;
        if (g.Group == ScheduleFilter.Regular || g.Group == Postseason.ThirdPlaceName) return false;
        string st = g.Stage;
        return st.Length > 0 && st != "Regular season" && !st.Contains("Group", StringComparison.OrdinalIgnoreCase)
            && !st.Contains("Regular", StringComparison.OrdinalIgnoreCase) && !st.Contains("League phase", StringComparison.OrdinalIgnoreCase)
            && !st.StartsWith("Round ", StringComparison.Ordinal);
    }

    /// <summary>A final: the Finals, the national championship game, a tournament's or a cup's final.</summary>
    public static bool IsFinal(string stage) => !IsPlayIn(stage) && (stage is "Finals" or "Championship" or "Final" || stage.EndsWith(" final", StringComparison.OrdinalIgnoreCase) && !stage.Contains("Semi", StringComparison.OrdinalIgnoreCase)
            && !stage.Contains("Quarter", StringComparison.OrdinalIgnoreCase) && !stage.Contains("Third", StringComparison.OrdinalIgnoreCase));

    /// <summary>A play-in game: a loser may still go on, so it's "beat", not "knocked out" (review).</summary>
    public static bool IsPlayIn(string stage) => stage.Contains("Play-In", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Counts one finished season of your club's games into the book (once per club and season). Every rivalry of the club
    /// cools toward its floor first; then each meeting, each close game and each big-stage meeting adds heat, and the pair's floor holds
    /// (a real college rivalry never goes cold). Returns the pairs whose level rose to <see cref="ToldFrom"/> or above.
    /// </summary>
    public static List<RivalryHeat> FoldSeason(RivalryBook book, int club, IReadOnlyList<MyGame> games, bool college,
        Func<int, double> floor, Func<Model.Team, string> nameOf, Func<MyGame, bool>? coached = null)
    {
        if (games.Count == 0 || games.Any(g => !g.Played)) return new();
        string key = $"{club}:{games.Min(g => g.Date):yyyy-MM-dd}";
        if (!book.Folded.Add(key)) return new();
        string when = SeasonLabel(games.Min(g => g.Date));
        var before = book.OfClub(club).ToDictionary(p => p.OpponentId, p => p.Level);
        foreach (var p in book.OfClub(club)) { double f = floor(p.OpponentId); p.Heat = f + Math.Max(0, p.Heat - f) * Cooling; }
        // Only the games you coached count (review): a club taken over in the summer or mid-season isn't credited with the rest.
        var played = games.Where(g => !g.NotCoached && (coached == null || coached(g))).ToList();

        foreach (var byOpp in played.GroupBy(g => g.Opponent.Id))
        {
            var opp = byOpp.First().Opponent;
            bool fresh = book.Of(club, opp.Id) == null;
            var r = book.Get(club, opp.Id, nameOf(opp));
            if (fresh) r.Heat = floor(opp.Id); // a new pair starts at its floor: what happens adds to it
            var regular = byOpp.Where(g => !IsBigStage(g, college)).ToList();
            int close = regular.Count(g => Math.Abs(g.Us!.Value - g.Them!.Value) <= CloseMargin);
            double add = regular.Count * Meeting + close * CloseGame;
            if (regular.Count >= 2 && (close >= 2 || regular.All(g => g.Won) || regular.All(g => !g.Won)))
            {
                int w = regular.Count(g => g.Won), l = regular.Count - w;
                string text = w == regular.Count ? $"you swept the season series {w}-0" : l == regular.Count ? $"they swept the season series {l}-0"
                    : $"the season series went {(w > l ? "your way" : w < l ? "their way" : "level")}, {w}-{l}, with {close} game{(close == 1 ? "" : "s")} decided by {CloseMargin} or fewer";
                r.Moments.Add(new RivalryMoment { When = when, Text = text, Heat = (int)Math.Round(add) });
            }
            // A big-stage meeting: a series (or one game) in one round.
            foreach (var round in byOpp.Where(g => IsBigStage(g, college)).GroupBy(g => (g.Group, g.Stage)))
            {
                var list = round.OrderBy(g => g.Date).ToList();
                bool wonIt = list[^1].Won;
                int w = list.Count(g => g.Won), l = list.Count - w;
                string stage = StageText(round.Key.Group, round.Key.Stage, college);
                string score = list.Count > 1 ? $", {Math.Max(w, l)}-{Math.Min(w, l)}"
                    : wonIt ? $", {list[0].Us}-{list[0].Them}" : $", {list[0].Them}-{list[0].Us}";
                bool final = IsFinal(round.Key.Stage);
                int heat = BigStage + (final ? Final : 0) + (list.Count >= 7 || list.Count == 1 && Math.Abs(list[0].Us!.Value - list[0].Them!.Value) <= CloseMargin ? Epic : 0);
                add += heat;
                string text = final || IsPlayIn(round.Key.Stage)
                    ? (wonIt ? $"you beat them in {stage}{score}" : $"they beat you in {stage}{score}")
                    : (wonIt ? $"you knocked them out in {stage}{score}" : $"they knocked you out in {stage}{score}");
                r.Moments.Add(new RivalryMoment { When = when, Text = text, Heat = heat });
            }
            r.Heat += add;
        }
        var risen = new List<RivalryHeat>();
        foreach (var p in book.OfClub(club).ToList())
        {
            p.Heat = Math.Clamp(Math.Max(p.Heat, floor(p.OpponentId)), 0, 100);
            if (p.Moments.Count > MaxMoments) p.Moments.RemoveRange(0, p.Moments.Count - MaxMoments);
            int was = before.GetValueOrDefault(p.OpponentId, LevelOf(floor(p.OpponentId)));
            if (p.Level < p.ToldLevel) p.ToldLevel = p.Level; // cooled off: a later rise is news again
            if (p.Level >= ToldFrom && p.Level > p.ToldLevel && p.Level > was) risen.Add(p);
            else if (p.Level >= ToldFrom && p.ToldLevel < p.Level && p.Level == was) p.ToldLevel = p.Level; // the floor's own level isn't news
            if (p.Heat < 1 && p.Moments.Count == 0) book.Pairs.Remove(RivalryBook.Key(p.ClubId, p.OpponentId));
        }
        return risen;
    }

    /// <summary>A star of yours now plays for <paramref name="opponent"/>: the rivalry heats up.</summary>
    public static RivalryHeat StarMoved(RivalryBook book, int club, int opponent, string opponentName, string player, int summer, double floor)
    {
        var r = book.Get(club, opponent, opponentName);
        r.Heat = Math.Clamp(Math.Max(r.Heat, floor) + StarLeft, 0, 100);
        r.Moments.Add(new RivalryMoment { When = $"summer {summer}", Text = $"{player}, one of your best players, plays for them now", Heat = StarLeft });
        if (r.Moments.Count > MaxMoments) r.Moments.RemoveRange(0, r.Moments.Count - MaxMoments);
        return r;
    }

    /// <summary>"the second round", "the Finals", "the Sweet 16", "the SEC tournament".</summary>
    public static string StageText(string group, string stage, bool college)
    {
        if (college)
        {
            if (group == College.CollegeWorld.Madness) return stage == "Championship" ? "the national championship game" : $"the {stage} of March Madness";
            if (group == College.CollegeWorld.Nit) return $"the NIT";
            return $"the {group}";
        }
        if (stage.Length == 0) return $"the {group}";
        string s = stage.StartsWith("The ", StringComparison.Ordinal) ? stage[4..] : stage;
        if (s.StartsWith("Quarter-final") || s.StartsWith("Semi-final") || s.StartsWith("Eighth-final") || s.StartsWith("Promotion")) s = char.ToLower(s[0]) + s[1..];
        // H660 (run 498): a cup's "quarter-final" names its competition ("the NBA Cup quarter-final"); the playoffs' own rounds
        // ("East First Round", "Finals") already say what they are.
        if (group.Length > 0 && group != ScheduleFilter.Playoffs && !s.Contains(group, StringComparison.OrdinalIgnoreCase)
            && (s.StartsWith("quarter-final") || s.StartsWith("semi-final") || s.StartsWith("eighth-final") || s is "Final" or "final" or "Round of 64" or "Round of 32" or "Round of 16"))
            return $"the {group} {(s is "Final" ? "final" : s)}";
        return $"the {s}";
    }
}
