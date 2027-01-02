using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>A staff candidate's answer in an interview: will he come, and on what terms.</summary>
/// <param name="NoEnd">Run 367: his deal doesn't run out in this league, so there is nothing to extend.</param>
public sealed record StaffAnswer(bool Willing, long Wage, int Years, string Text, bool NoEnd = false);

/// <summary>What you hand to your staff (roadmap 12, delegation). Saved with the league; older saves delegate nothing.</summary>
public sealed class Delegation
{
    /// <summary>The development coach sets each player's training focus and the intensity every week.</summary>
    public bool Training { get; set; }
    /// <summary>The head scout spends the recruiting points courting the best seniors who'd play for you.</summary>
    public bool Recruiting { get; set; }
    /// <summary>The assistant coach fronts the press and handles the locker room (staff part 2), in his own way.</summary>
    public bool Media { get; set; }
    /// <summary>The general manager decides the summer's facility projects within the owner's budget (item M, #281; D10).</summary>
    public bool Facilities { get; set; }
    /// <summary>K46 (run 229, Danny's Nov 27 decision): the sporting director makes the end-of-summer signings for your club
    /// (free agents within the budget, then minimum deals up to the roster minimum). Off unless you switch it on; older saves
    /// load with it off, so the game never signs a player for you without being asked.</summary>
    public bool Signings { get; set; }
    /// <summary>K46: the general manager fills empty staff posts at the end of the summer. Off unless you switch it on.</summary>
    public bool StaffHiring { get; set; }
    /// <summary>SA1 (run 579): the assistant ran the games at the club you last left, so he runs them at the next one. Written only
    /// as you leave a club; the switch itself is <see cref="Tactic.AssistantRuns"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Games { get; set; }
    /// <summary>What the staff did last (shown on the Staff page).</summary>
    public string LastTraining { get; set; } = "";
    public string LastRecruiting { get; set; } = "";
    public string LastMedia { get; set; } = "";
    public string LastSignings { get; set; } = "";
}

/// <summary>Staff depth (roadmap 12): interviews, staff styles in action, development projections and delegation.</summary>
public sealed partial class GameSession
{
    /// <summary>How strong a name he is (23-80), against the club's pull (prestige plus your reputation).</summary>
    private static double Standing(Staff st) => st.Reputation * 3 + 20;
    private double ClubPull => Jobs.Board.Prestige(ContextOf(HumanTeam), HumanTeam) + Coach.Reputation * 0.2;

    /// <summary>Run 368: does his style change anything in your career? Outside the NBA and college your staff don't move growth, and
    /// the recruiting points a Networker brings are only for clubs that court college seniors.</summary>
    public bool StyleCounts(Staff st) => st.Style switch
    {
        "Mentor" or "Teacher" or "Craftsman" => InNabl || InCollege,
        "Networker" => !InCollege && SeniorRecruiting,
        _ => true,
    };

    /// <summary>His style as it works for you (<see cref="StyleCounts"/>).</summary>
    public string StyleHere(Staff st) => StyleCounts(st) ? st.StyleText : $"{st.StyleText.Split(':')[0]}: no effect in your career.";

    /// <summary>
    /// Interview a candidate. Big names want a big club: if the club's pull is well short of his standing he turns you
    /// down; otherwise he names his terms (more than his usual wage when he's stepping down to join you).
    /// </summary>
    public StaffAnswer Interview(Staff st)
    {
        double gap = Standing(st) - ClubPull;
        long baseWage = StaffPayFor(st);
        int years = st.Age(Today) < 50 ? 3 : 2;
        if (StaffTalksOver(st))   // run 459: he ended the talks
            return new StaffAnswer(false, baseWage, years, $"{st.Name} has ended the talks: he won't talk to you again this season.");
        if (gap > 12)
            return new StaffAnswer(false, baseWage, years,
                $"{st.Name} thanks you for your time, but he's after a bigger club (his standing {Standing(st):0}, your club's pull {ClubPull:0}). Win more, or grow your reputation, and ask again.");
        long wage = (long)(baseWage * (1 + Math.Max(0, gap) / 60.0) / 1000) * 1000;
        string style = $"He's a {st.Style.ToLower()}: {StyleHere(st)}";
        return new StaffAnswer(true, wage, years,
            $"{st.Name} would join as {Staff.RoleWords(st.Role, CollegeWords)} for {Budgets.Wage(wage)} a year{(InNabl ? $" over {years} years" : "")}. {style}");
    }

    /// <summary>Hire on the terms he gave in the interview.</summary>
    public string HireOnTerms(Staff st)
    {
        if (!Employed) return "You aren't coaching a club right now.";   // run 81 (code review, like H43)
        var a = Interview(st);
        if (!a.Willing) return a.Text;
        if (!HireStaff(st, a.Wage, a.Years)) return $"{st.Name} is no longer available.";
        League.StaffShortlist.Remove(st.Id);   // Staff F2 (run 310): he's yours now, not a target
        SaveNow();
        return $"{st.Name} has joined: {Budgets.Wage(a.Wage)} a year{(InNabl ? $" for {a.Years} years" : "")}.";
    }

    /// <summary>
    /// Extending a staff member whose contract ends this summer (staff part 2). He asks his going rate, a little more if he's
    /// outgrown the club; a big name at a small club with a poor season may want to move on.
    /// </summary>
    public StaffAnswer StaffRenewal(Staff st)
    {
        if (!Employed) return new StaffAnswer(false, 0, 0, "You aren't coaching a club right now.");   // run 81 (code review)
        if (st.TeamId != HumanTeam.Id) return new StaffAnswer(false, 0, 0, $"{st.Name} doesn't work for you.");
        if (!InNabl) return new StaffAnswer(false, st.Salary, st.ContractYears, $"{st.Name} stays: staff contracts don't run out in this league.", NoEnd: true);   // run 367
        if (st.ContractYears > 1) return new StaffAnswer(false, st.Salary, st.ContractYears, $"{st.Name} has {st.ContractYears} years left; talk again in his final year.");
        if (StaffTalksOver(st)) return new StaffAnswer(false, st.Salary, 0, $"{st.Name} has ended the talks: he leaves when his deal ends in the summer of {StaffDealEnds(st)}.");   // run 459
        double gap = Standing(st) - ClubPull;
        double winPct = MyRecord.Games > 0 ? MyRecord.WinPct : 0.5;
        if (gap > 18 && winPct < 0.45)
            return new StaffAnswer(false, st.Salary, 0, $"{st.Name} wants to see out his contract and move to a bigger club this summer.");
        // H505 (run 372): the going rate and the premium a new man would ask, never a raise on his last salary (a physio reached $12.8M).
        long wage = (long)(StaffPayFor(st) * (1 + Math.Max(0, gap) / 60.0) / 1000) * 1000;
        int years = st.Age(Today) >= 60 ? 1 : st.Age(Today) >= 52 ? 2 : 3;
        return new StaffAnswer(true, wage, years, $"{st.Name} would sign on for {years} more year{(years == 1 ? "" : "s")} at {Budgets.Wage(wage)} a year.");
    }

    /// <summary>Extend on the terms he asked for.</summary>
    public string ExtendStaff(Staff st)
    {
        var a = StaffRenewal(st);
        if (!a.Willing) return a.Text;
        st.Salary = a.Wage;
        st.ContractYears += a.Years;
        Post($"{st.Name} extends", $"{st.Name} ({Staff.RoleWords(st.Role, CollegeWords)}) has signed on until {StaffDealEnds(st)}: {Budgets.Wage(a.Wage)} a year.", "Staff");
        SaveNow();
        return $"Done: {st.Name} stays {a.Years} more year{(a.Years == 1 ? "" : "s")} at {Budgets.Wage(a.Wage)}.";
    }

    /// <summary>Your staff whose contracts end this summer (they leave unless extended).</summary>
    /// <remarks>Run 367: only the NBA's summer runs staff contracts down, so elsewhere nobody is about to leave.</remarks>
    public List<Staff> StaffExpiring => Employed && InNabl ? HumanTeam.Staff.Where(x => x.ContractYears <= 1).ToList() : new();

    /// <summary>
    /// The assistant coach's answer to a press question or locker-room moment, by his style: a Mentor protects the squad's
    /// spirit, a Film junkie keeps it short and safe.
    /// </summary>
    internal int DelegatedAnswer(People.PendingDecision d)
    {
        var asst = HumanTeam.Staff.FirstOrDefault(x => x.Role == StaffRole.AssistantCoach);
        if (asst?.Is("Mentor") == true)
        {
            int spirit = d.Options.FindIndex(o => o.Hint.Contains("pirit up"));
            if (spirit >= 0) return spirit;
        }
        return d.SafeOption;
    }

    /// <summary>What the season's end asks of each attribute that can grow (run 361: the one rule <see cref="CoachGrowth"/> and the
    /// Profile page read).</summary>
    public const int GrowthAnswers = 5, GrowthTalks = 6, GrowthGames = 20, GrowthYoung = 3, GrowthYoungAge = 23, GrowthPoints = 2;
    public const double GrowthPct = 0.6;

    /// <summary>Run 361: this season's growth if it ended today, in the order the attributes are read: whether each is earned
    /// (<see cref="CoachGrowthLine.Met"/>) and whether it's one of the two the season's end would pick.</summary>
    public List<CoachGrowthLine> GrowthSoFar()
    {
        var (won, lost) = OwnSeasonRecord();   // H509 (run 371): your games, not your predecessor's
        double pct = won + lost == 0 ? 0 : (double)won / (won + lost);
        int young = HumanTeam.Roster.Count(p => p.Age(Today) <= GrowthYoungAge);
        var all = new List<CoachGrowthLine>
        {
            new(Jobs.CoachAttr.Motivation, Coach.SeasonAnswers >= GrowthAnswers, Coach.SeasonAnswers, $"you fronted {Coach.SeasonAnswers} press conferences and locker-room moments yourself"),
            new(Jobs.CoachAttr.ManManagement, Coach.SeasonTalks >= GrowthTalks, Coach.SeasonTalks, $"you held {Coach.SeasonTalks} one-on-one talks"),
            new(Jobs.CoachAttr.Tactics, won + lost >= GrowthGames && pct >= GrowthPct, (int)(pct * 20), $"{Presentation.Articles.With(won)}-{lost} season"),
            new(Jobs.CoachAttr.Development, !Delegated.Training && young >= GrowthYoung, young * 2, $"you planned training yourself for {young} young players"),
        };
        var picked = all.Where(g => g.Met && Coach[g.Attr] < Jobs.Coach.MaxAttr).OrderByDescending(g => g.Weight).Take(GrowthPoints).ToList();
        return all.Select(g => g with { Picked = picked.Contains(g) }).ToList();
    }

    /// <summary>
    /// A season on the job teaches you something (staff part 2): one point in what you did most, up to two a season, never
    /// past 20. Fronting the press yourself builds Motivation, one-on-one talks Man management, a winning season Tactics,
    /// planning your own training with young players Development.
    /// </summary>
    internal void CoachGrowth()
    {
        if (!Employed) { Coach.SeasonTalks = 0; Coach.SeasonAnswers = 0; return; }
        var grown = new List<string>();
        foreach (var (attr, why) in GrowthSoFar().Where(g => g.Picked).OrderByDescending(g => g.Weight).Select(g => (g.Attr, g.Why)))
        {
            int now = Coach[attr];
            Coach.Attributes[attr] = now + 1;
            Coach.Gains.Add(new Jobs.CoachGain(attr, League.Season + 1));
            grown.Add($"{Jobs.Coach.Label(attr)} {now} → {now + 1} ({why})");
        }
        Coach.SeasonTalks = 0; Coach.SeasonAnswers = 0;
        if (grown.Count > 0)
            SummerNote("You've grown as a coach", "A season's work shows:\n" + string.Join("\n", grown) + "\n\nYour ratings are on your Profile page.", "Staff");
    }

    /// <summary>
    /// A player's development still to come by July 1, before luck: the expected CA change at his current minutes (K110 B, run 581: the
    /// months already played are in his ability, <see cref="GrownThisSeason"/>), and how much your staff add over the whole year
    /// (against average training, quality 10).
    /// </summary>
    /// <param name="intensity">H863 (run 609): the practice load from today on; null is the week you have now.</param>
    public (double Change, double FromStaff) Projection(Player p, int? intensity = null)
    {
        var summer = GrowthSummer;
        double practice = PracticeAhead(intensity ?? HumanTeam.Training.Intensity);
        int age = p.Age(summer);
        double mpg = MyStats.TryGetValue(p.Id, out var s) ? s.Mpg : 0;
        // CP2 (run 131): a college player grows along his path, tilted by minutes, your staff, the program and his professionalism.
        // It reads the minutes the summer will (the box scores over the program's games) and the next July 1.
        if (InCollege && World.College is { } cw)
            return cw.ExpectedGrowth(HumanTeam, p, summer, practice);
        // Run 286: outside the NBA your club grows in the world's summer at the league standard (10 plus facilities, no staff
        // and no focus: `GameWorld`), so the projection reads the same number rather than promising your staff's.
        double q = InNabl ? StaffEffects.TrainingQualityFor(HumanTeam, p, summer) : 10 + StaffEffects.FacilityTraining(HumanTeam, p, summer);
        int start = p.CurrentAbility - GrownThisSeason(p);
        var (g, d) = DevelopmentEngine.Expected(p, age, mpg, q, from: start, practice: practice);
        var (g0, d0) = DevelopmentEngine.Expected(p, age, mpg, 10, from: start);
        double change = Math.Min(g * (1 - (p.Growth?.Done ?? 0)) - d, p.PotentialAbility - p.CurrentAbility);   // K110 B: the months so far are in his ability
        return (change, (g - d) - (g0 - d0));
    }

    public Delegation Delegated => League.Delegation;

    /// <summary>Staff F2 (run 310): is he on your staff shortlist?</summary>
    public bool IsShortlisted(Staff st) => League.StaffShortlist.Contains(st.Id);

    /// <summary>Staff F2 (run 310): star or unstar a staff candidate; returns whether he's now on the shortlist. Saves.</summary>
    public bool ToggleShortlist(Staff st)
    {
        bool on = !League.StaffShortlist.Remove(st.Id);
        if (on) League.StaffShortlist.Add(st.Id);
        SaveNow();
        return on;
    }

    /// <summary>The development coach's weekly plan: focus each young player on his weakest area for his position, ease off when injuries pile up.</summary>
    internal void DelegatedTraining()
    {
        if (!Delegated.Training || !Employed) return;
        var t = HumanTeam;
        int hurt = t.Roster.Count(p => p.IsHurt(Today));
        // H863 (run 609): hard work is worth its injuries only where there are young players to grow.
        int growing = t.Roster.Count(p => p.Age(Today) <= 25 && p.PotentialAbility - p.CurrentAbility >= 5);
        t.Training.SetIntensity(hurt >= 3 ? 35 : hurt == 2 ? 45 : growing >= 3 ? 60 : PracticeLoad.Normal);   // run 287: his ready week for that intensity
        int changed = 0;
        foreach (var p in t.Roster)
        {
            bool developing = p.Age(Today) <= 25 && p.PotentialAbility - p.CurrentAbility >= 5;
            AttrGroup? want = developing ? Weakest(p) : null;
            t.Training.Focus.TryGetValue(p.Id, out var have);
            bool has = t.Training.Focus.ContainsKey(p.Id);
            if (want is { } w) { if (!has || have != w) { t.Training.Focus[p.Id] = w; changed++; } }
            else if (has) { t.Training.Focus.Remove(p.Id); changed++; }
        }
        var dev = t.Staff.FirstOrDefault(s => s.Role == StaffRole.DevelopmentCoach);
        Delegated.LastTraining = $"{Today:MMM d}: {(dev?.Name ?? "Your staff")} set intensity to {t.Training.Intensity} ({hurt} injured)" + (changed > 0 ? $" and changed {changed} player focus{(changed == 1 ? "" : "es")}." : ".");
    }

    /// <summary>Hand training over now (the Staff page switch) rather than waiting for Monday.</summary>
    public void DelegateTrainingNow() => DelegatedTraining();

    /// <summary>The area a player most needs for his position: the lowest of the groups that matter for it.</summary>
    public static AttrGroup Weakest(Player p)
    {
        var groups = p.PrimaryPosition switch
        {
            Position.PG => new[] { AttrGroup.Playmaking, AttrGroup.Shooting, AttrGroup.Defense, AttrGroup.Mental },
            Position.SG => new[] { AttrGroup.Shooting, AttrGroup.Defense, AttrGroup.Physical, AttrGroup.Mental },
            Position.SF => new[] { AttrGroup.Shooting, AttrGroup.Defense, AttrGroup.Physical, AttrGroup.Mental },
            _ => new[] { AttrGroup.Defense, AttrGroup.Physical, AttrGroup.Mental, AttrGroup.Shooting },
        };
        return groups.OrderBy(g => GroupAverage(p, g)).First();
    }

    private static double GroupAverage(Player p, AttrGroup g) =>
        AttrInfo.All.Where(a => AttrInfo.GroupOf(a) == g).Select(a => (double)p.Attributes[a]).DefaultIfEmpty(10).Average();

    /// <summary>The head scout's weekly round: court the three best seniors who'd get minutes here, visits first, then calls.</summary>
    internal void DelegatedRecruiting()
    {
        if (!Delegated.Recruiting || InCollege || !RecruitingOpen || Recruiting is not { } board) return;
        TopUpRecruitingPoints();
        var targets = Seniors().Take(80)
            .Where(p => board.Find(p.Id)?.CommittedTeamId == null && InterestIn(p) is { Blocked: null, Minutes: >= 70 })
            .Take(3).ToList();
        var names = new List<string>();
        foreach (var p in targets)
        {
            var st = board.Find(p.Id);
            string r = st == null || st.Visits < Hardwood.Core.College.RecruitingBoard.MaxVisits ? VisitRecruit(p) : CallRecruit(p);
            if (r.StartsWith("You ")) names.Add(p.Name);
        }
        var scout = HumanTeam.Staff.FirstOrDefault(s => s.Role == StaffRole.Scout);
        if (names.Count > 0)
            Delegated.LastRecruiting = $"{Today:MMM d}: {(scout?.Name ?? "Your scout")} courted {string.Join(", ", names)}. Offers are yours to make.";
    }
}
