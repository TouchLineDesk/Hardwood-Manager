using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 361: one line of the chosen award's vote.</summary>
public sealed record VoteBar(int Rank, string Name, Player? Player, string Sub, double Fill, string Share, string Points, bool Mine)
{
    public IBrush Bg => Mine ? Drawn.GoldBg : Brushes.Transparent;
    public IBrush BarBrush => Mine ? Drawn.Gold : Drawn.Bar;
}
/// <summary>Run 361: a line of your conference's honours.</summary>
public sealed record HonourFact(string Label, string Value, Player? Player, bool Mine)
{
    public bool HasLink => Player != null;
    public IBrush Fg => Mine ? Drawn.SoftGold : Drawn.Ink;
}
/// <summary>Run 361: a way into your program's Hall of Fame.</summary>
public sealed record HallRoute(string Label, string Verdict, bool Done, IReadOnlyList<DrawnStep> Steps)
{
    public IBrush Fg => Done ? Drawn.Green : Drawn.Amber;
}
/// <summary>Run 361: a member of a Hall of Fame, or a retired player next in line.</summary>
public sealed record HallLine(string Name, Player? Player, Team? Club, string Sub, string Career, string Year, bool Mine)
{
    public bool HasLink => Player != null;
    public IBrush Ring => Drawn.Accent(Club);
    public string Initials => string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => w[0]));
    public IBrush Bg => Mine ? Drawn.GoldBg : Drawn.Row;
}

/// <summary>Run 361 (queue item 10, `danny-history-awards-mockup-dec5`): the Awards page as drawn, for both worlds.</summary>
public sealed partial class AwardsViewModel
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowSeasonTab))] private bool _hallShown;
    public bool ShowSeasonTab => !HallShown;
    [ObservableProperty] private List<ViewTab> _tabs = new();
    [ObservableProperty] private List<DrawnPill> _years = new();
    /// <summary>The seasons older than the pills (a long career) are in the list beside them.</summary>
    [ObservableProperty] private bool _moreYears;
    [ObservableProperty] private List<DrawnPill> _voteAwards = new();
    [ObservableProperty] private List<VoteBar> _vote = new();
    [ObservableProperty] private string _teamsTitle = "";
    [ObservableProperty] private string _confTitle = "";
    [ObservableProperty] private List<HonourFact> _confFacts = new();
    [ObservableProperty] private bool _hasConfFacts;
    [ObservableProperty] private List<HallRoute> _routes = new();
    [ObservableProperty] private string _routesTitle = "";
    [ObservableProperty] private string _routesRule = "";
    [ObservableProperty] private bool _hasRoutes;
    [ObservableProperty] private string _hallTitle = "";
    [ObservableProperty] private string _hallEmpty = "";
    [ObservableProperty] private List<HallLine> _hallLines = new();
    [ObservableProperty] private string _nextTitle = "";
    [ObservableProperty] private List<HallLine> _nextLines = new();
    [ObservableProperty] private bool _hasNext;
    public string TableToggle => ShowTable ? "Back to the cards" : IsCollege ? "Every vote and conference team" : "Every vote as a table";
    [RelayCommand] private void ToggleTable() { View = ShowTable ? "Cards" : "Full table"; OnPropertyChanged(nameof(TableToggle)); }
    public const int YearPills = 5;
    private int _voteOf;

    partial void OnHallShownChanged(bool value) => BuildTop();
    private void BuildTop()
    {
        Tabs = new() { new("Season awards", !HallShown, new RelayCommand(() => HallShown = false)), new("Hall of Fame", HallShown, new RelayCommand(() => HallShown = true)) };
        var shown = Seasons.Take(YearPills).ToList();
        if (Season != null && !shown.Contains(Season)) { if (shown.Count > 0) shown.RemoveAt(shown.Count - 1); shown.Add(Season); }
        Years = shown.Select(y => new DrawnPill(y, y == Season, new RelayCommand(() => Season = y), true)).ToList();
        MoreYears = Seasons.Count > YearPills;
        OnPropertyChanged(nameof(TableToggle));
    }

    /// <summary>Called at the end of <see cref="BuildCards"/>: the year pills, the vote and your conference's honours.</summary>
    private void BuildDrawn()
    {
        BuildTop();
        ShowVote();
        var s = Session;
        TeamsTitle = IsCollege ? "ALL-AMERICA · THREE TEAMS" : "ALL-LEAGUE · THREE TEAMS";
        ConfFacts = new(); ConfTitle = "";
        if (IsCollege && Season != null && s.World.College is { } cw && s.MyConference is { } conf && cw.Awards.FirstOrDefault(a => a.Year == int.Parse(Season[..4])) is { } aw && aw.AllConference.TryGetValue(conf.Key, out var five))
        {
            ConfTitle = $"{conf.Short.ToUpperInvariant()} HONOURS";
            Player? P(int id) => AllStarTeams.SelectMany(t => t.Players).FirstOrDefault(p => p.Player?.Id == id)?.Player;
            var h = cw.HonoursOf(aw.Year, conf.Key);
            int Prog(int id) => aw.ProgramOf.TryGetValue(id, out var x) ? x : h?.ProgramOf.GetValueOrDefault(id) ?? 0;
            string City(int id) => cw.Program(Prog(id))?.City ?? "-";
            bool Mine(int id) => s.Employed && Prog(id) == s.HumanTeam.Id;
            var facts = new List<HonourFact>();
            if (aw.ConferencePlayer.TryGetValue(conf.Key, out int poy)) facts.Add(new($"{conf.Short} Player of the Year", $"{aw.NameOf(poy)} · {City(poy)}", P(poy), Mine(poy)));
            // K74 (run 437): a season with conference honours adds the conference's defensive and freshman awards and its
            // second and third teams (older seasons kept only the first team and the Player of the Year).
            string Name(int id) => h?.Names.GetValueOrDefault(id) ?? aw.NameOf(id);
            if (h?.DefensiveId is { } dp) facts.Add(new($"{conf.Short} Defensive Player of the Year", $"{Name(dp)} · {City(dp)}", P(dp), Mine(dp)));
            if (h?.FreshmanId is { } fp) facts.Add(new($"{conf.Short} Freshman of the Year", $"{Name(fp)} · {City(fp)}", P(fp), Mine(fp)));
            var teams = h?.Teams.Count > 0 ? h.Teams : new List<List<int>> { five };
            for (int i = 0; i < teams.Count; i++)
            {
                var ours = teams[i].Where(Mine).ToList();
                if (i > 0 && ours.Count == 0) continue;
                facts.Add(new($"All-{conf.Short} {Hardwood.Core.College.CollegeAwardsText.TeamName(i)}",
                    ours.Count == 0 ? "None of yours" : $"{ours.Count} of yours: {string.Join(", ", ours.Select(Name))}", null, ours.Count > 0));
            }
            ConfFacts = facts;
        }
        HasConfFacts = ConfFacts.Count > 0;
    }

    private void ShowVote()
    {
        var lists = new[] { (IsCollege ? "Player of the Year" : "MVP", Mvp), ("Defensive", Dpoy), (IsCollege ? "Freshman" : "Rookie", Roy), ("Sixth Man", SixthMan) }.Where(x => x.Item2.Count > 0).ToList();
        if (_voteOf >= lists.Count) _voteOf = 0;
        VoteAwards = lists.Select((x, i) => new DrawnPill(x.Item1, i == _voteOf, new RelayCommand(() => { _voteOf = i; ShowVote(); }))).ToList();
        double top = lists.Count > 0 ? Math.Max(0.01, lists[_voteOf].Item2[0].ShareValue) : 1;
        Vote = lists.Count == 0 ? new() : lists[_voteOf].Item2.Select(v => new VoteBar(v.Rank, v.Name, v.Player, $"{(IsCollege ? v.Club?.City ?? v.Team : v.Team)} · {v.StatLine}", 100 * v.ShareValue / top, v.Share, $"{v.Points} pts", v.Club != null && v.Club == Session.HumanTeam && Session.Employed)).ToList();
    }

    private void BuildHall()
    {
        var s = Session;
        HasRoutes = false; NextLines = new(); HasNext = false;
        if (IsCollege && s.World.College is { } cw)
        {
            HallTitle = "COACHES' HALL OF FAME · INDUCTED IN YOUR CAREER";
            HallLines = cw.Legacy.SelectMany(b => b.Hall.Where(h => h.IsCoach).Select(h => (Club: cw.Program(b.TeamId), h))).OrderByDescending(x => x.h.Class).ThenBy(x => x.h.Name, StringComparer.Ordinal)
                .Select(x => new HallLine(x.h.Name, null, x.Club, $"Coach · {x.Club?.City}, {x.h.Years}", x.h.Line, x.h.Class.ToString(), x.h.Name == s.Coach.Name || x.Club == s.HumanTeam && s.Employed)).ToList();
            HallEmpty = HallLines.Count == 0 ? "No coach has gone in yet. A coach is inducted by his program when he leaves it, or three years later if he was let go." : "";
            if (!s.Employed || !s.InCollege) return;
            var here = s.MyCoachBook.Seasons.Where(x => x.ProgramId == s.HumanTeam.Id).ToList();
            int n = here.Count, w = here.Sum(x => x.Wins), l = here.Sum(x => x.Losses), bids = here.Count(x => x.Seed > 0), titles = here.Count(x => x.Reached >= 7);
            double pct = w / (double)Math.Max(1, w + l);
            DrawnStep Count(string label, int have, int need) => new(label, have >= need, 100.0 * Math.Min(have, need) / need, $"{have} of {need}");
            string Need(params (int Left, string One)[] gaps) => string.Join(", ", gaps.Where(g => g.Left > 0).Select(g => Drawn.Plural(g.Left, g.One)));
            int seasonsLeft = CoachingLegacy.HallSeasons - n, bidsLeft = CoachingLegacy.HallBids - bids;
            bool good = w + l > 0 && pct >= CoachingLegacy.HallPct, longDone = seasonsLeft <= 0 && bidsLeft <= 0 && good, titleDone = n >= CoachingLegacy.TitleSeasons && titles > 0;
            string longNeed = Need((seasonsLeft, "more season"), (bidsLeft, "more bid"));
            Routes = new()
            {
                new("The long road", longDone ? "Earned" : longNeed.Length > 0 ? longNeed : "Win more: .600", longDone, new[]
                {
                    Count("Seasons here", n, CoachingLegacy.HallSeasons), new DrawnStep("Win % (.600+)", good, 100 * Math.Min(1, pct / CoachingLegacy.HallPct), w + l == 0 ? "–" : Drawn.Pct(w, l)), Count("NCAA bids", bids, CoachingLegacy.HallBids),
                }),
                new("The title road", titleDone ? "Earned" : titles == 0 ? "Win a title" : Need((CoachingLegacy.TitleSeasons - n, "more season")), titleDone, new[] { Count("Seasons here", n, CoachingLegacy.TitleSeasons), Count("National titles", titles, 1) }),
            };
            HasRoutes = true;
            RoutesTitle = $"YOUR PATH INTO {s.HumanTeam.City.ToUpperInvariant()}'S HALL OF FAME";
            RoutesRule = $"A coach goes in when he leaves after {CoachingLegacy.HallSeasons}+ seasons at .600 or better with {CoachingLegacy.HallBids}+ NCAA bids, or after {CoachingLegacy.TitleSeasons}+ seasons with a national title. A season counts once it's reviewed.";
            return;
        }
        HallTitle = $"{Hardwood.Core.Names.Brand.TopShort.ToUpperInvariant()} HALL OF FAME · INDUCTED IN YOUR CAREER";
        HallLines = Hall.Select(h => Line(h.Player, h.Club, h.Year.ToString(), h.Career, h.Honours)).ToList();
        HallEmpty = HallLines.Count == 0 ? $"No class yet. A player goes in {Offseason.HallWaitSeasons} seasons after he retires, at a score of {Offseason.HallLine:0}: points, awards, All-Star games and titles." : "";
        var byId = s.League.Retired.GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        var inHall = s.League.HallOfFame.Select(h => h.PlayerId).ToHashSet();
        Team? Home(CareerTotals c) => c.GamesByTeam.Count > 0 ? s.FindTeam(c.GamesByTeam.MaxBy(x => x.Value).Key) : null;
        var waiting = s.League.HallPending.Where(kv => byId.ContainsKey(kv.Key) && !inHall.Contains(kv.Key) && s.League.Careers.ContainsKey(kv.Key)).OrderBy(kv => kv.Value).ThenByDescending(kv => s.League.Careers[kv.Key].HallScore)
            .Select(kv => { var c = s.League.Careers[kv.Key]; return Line(byId[kv.Key], Home(c), $"Class of {kv.Value}", CareerWords(byId[kv.Key], c), $"Score {c.HallScore:0}"); }).Take(10);
        var near = byId.Values.Where(p => !inHall.Contains(p.Id) && !s.League.HallPending.ContainsKey(p.Id) && s.League.Careers.TryGetValue(p.Id, out var c) && c.HallScore >= Offseason.HallLine * 0.75 && c.HallScore < Offseason.HallLine)
            .OrderByDescending(p => s.League.Careers[p.Id].HallScore).Take(5).Select(p => { var c = s.League.Careers[p.Id]; return Line(p, Home(c), "Just short", CareerWords(p, c), $"Score {Math.Floor(c.HallScore):0} of {Offseason.HallLine:0}"); });
        NextLines = waiting.Concat(near).ToList();
        HasNext = NextLines.Count > 0;
        NextTitle = "NEXT IN LINE · RETIRED PLAYERS";

        HallLine Line(Player p, Team? club, string year, string career, string more)
        {
            var retired = s.League.Teams.Concat(s.World.Clubs).FirstOrDefault(t => t.RetiredNumbers.Contains(p.Id));
            return new HallLine(p.Name, p, retired ?? club, retired != null ? $"Number retired by {retired.FullName}" : club?.FullName ?? "", career + (more.Length > 0 ? $"\n{more}" : ""), year, (retired ?? club) is { } t && t == s.HumanTeam && s.Employed);
        }
    }

    /// <summary>A career in a line; H782 (run 540): without the averages a real player's record doesn't hold.</summary>
    private static string CareerWords(Player p, CareerTotals c) =>
        !Hardwood.Core.RealWorld.RealCareers.Counted(p.Name, c) ? $"{c.Points:N0} pts in the seasons played here"   // H1006
        : Hardwood.Core.RealWorld.RealCareers.SeasonsText(p.Name, c) + (Hardwood.Core.RealWorld.RealCareers.AveragesLine(p.Name, c) is { Length: > 0 } line ? $" · {line}" : "");
}
