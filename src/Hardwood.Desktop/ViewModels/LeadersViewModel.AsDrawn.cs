using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 363: a name in an awards race: his place, his bar against the leader's and what the number is.</summary>
public sealed record RaceRow(int Rank, string Name, Player? Player, Team? Team, double Fill, string Value, string Reason, bool Mine)
{
    public bool HasLink => Player != null;
    public bool NoLink => Player == null;
    public IBrush Fg => Mine ? Drawn.Amber : Drawn.Grey;
    public IBrush BarBrush => Mine ? Drawn.Gold : Drawn.Bar;
    public IBrush Bg => Mine ? Drawn.GoldBg : Brushes.Transparent;
}

/// <summary>Run 363: one award's race.</summary>
public sealed record RaceCard(string Name, string Tip, IReadOnlyList<RaceRow> Rows)
{
    public IBrush Edge => Rows.Any(r => r.Mine) ? Drawn.GoldLine : Drawn.Line;
    public bool IsEmpty => Rows.Count == 0;
    /// <summary>The Leaders page's strip: the first four (and the best of yours in the top ten, if he isn't one of them).</summary>
    public RaceCard Short() => this with { Rows = Rows.Take(4).Concat(Rows.Skip(4).Where(r => r.Mine).Take(Rows.Take(4).Any(r => r.Mine) ? 0 : 1)).ToList() };

    public const string VoteTip = "Share of the vote: 100 voters, five names each (10-7-5-3-1), by the same rule that decides the award.";
    public const string CoachTip = "No vote: it goes to the club furthest above where its roster ranks, with a nod to wins, and to a losing club only if there is no other. The number is where the roster ranks and where the club is.";

    /// <summary>The five races, from the race as it stands (or the season's vote).</summary>
    public static IReadOnlyList<RaceCard> From(GameSession s, AwardsRace race)
    {
        var players = s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.League.Retired).Concat(s.World.Players).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        bool Mine(int? team) => s.Employed && team == s.HumanTeam.Id;
        // A defender's reason is his defence, not his points.
        string Why(VoteLine v, bool defence) => defence && race.Stats.TryGetValue(v.PlayerId, out var x) && x.Games > 0 ? $"{(double)x.Steals / x.Games:0.0} stl, {(double)x.Blocks / x.Games:0.0} blk, {(double)x.DReb / x.Games:0.0} def reb" : v.StatLine;
        RaceCard Vote(string name, List<VoteLine> votes, bool defence = false) => new(name, VoteTip, votes.Take(10).Select((v, i) =>
        {
            int? team = race.TeamOf(v.PlayerId);
            return new RaceRow(i + 1, v.Name, players.GetValueOrDefault(v.PlayerId), team is { } id ? s.FindTeam(id) : null, 100 * v.Share / Math.Max(1e-9, votes[0].Share), v.Share < 0.005 ? "<1%" : $"{v.Share * 100:0}%", Why(v, defence), Mine(team));
        }).ToList());
        var a = race.Awards;
        IReadOnlyList<RaceRow> coaches;
        if (race.Final)
            coaches = a.CoachOfYearTeamId is { } c && s.FindTeam(c) is { } ct ? new[] { new RaceRow(1, a.CoachOfYearName.Length > 0 ? a.CoachOfYearName : ct.FullName, null, ct, 100, "Won", a.CoachOfYearNote, Mine(c)) } : Array.Empty<RaceRow>();
        else
        {
            double top = race.Coaches.Count > 0 ? Math.Max(0.01, race.Coaches[0].Score) : 1;
            double last = 100;   // H632 (run 556): a losing club stands below the rest however far it climbed, so its bar is no longer than the one above
            coaches = race.Coaches.Select((x, i) => new RaceRow(i + 1, Mine(x.Team.Id) ? "You" : x.Coach.Length > 0 ? x.Coach : x.Team.FullName, null, x.Team, last = Math.Min(last, Math.Clamp(100 * x.Score / top, 0, 100)),
                $"{Drawn.Ord(x.Expected)} → {Drawn.Ord(x.Actual)}", $"Roster ranks {Drawn.Ord(x.Expected)}, club is {Drawn.Ord(x.Actual)} at {x.Wins}-{x.Losses}", Mine(x.Team.Id))).ToList();
        }
        return new[]
        {
            Vote("Most Valuable Player", a.MvpVoting), Vote("Defensive Player of the Year", a.DpoyVoting, true), Vote("Sixth Man of the Year", a.SixthManVoting),
            new RaceCard("Coach of the Year", CoachTip, coaches), Vote("Rookie of the Year", a.RoyVoting),
        };
    }

    public static string When(AwardsRace race) => race.Final ? "The season's vote" : race.AsOf is { } d ? $"Updated every Monday · this one: {d:MMM d}" : "The regular season is over: before the vote";
    public static string Closed => $"The race opens on the first Monday after every club has played about {GameSession.RaceOpensAfter} games.";
}

/// <summary>Run 363 (queue item 12, `danny-pro-leaders-mockup-dec5`, 'League leaders'): the leader cards as drawn, per game or in
/// totals, with your players in gold, and the awards race under them.</summary>
public sealed partial class LeadersViewModel
{
    [ObservableProperty] private IReadOnlyList<ViewTab> _tabs = Array.Empty<ViewTab>();
    [ObservableProperty] private IReadOnlyList<DrawnPill> _modes = Array.Empty<DrawnPill>();
    [ObservableProperty] private bool _totals;
    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private IBrush _headlineFg = Drawn.Muted;
    [ObservableProperty] private string _qualifiers = "";
    [ObservableProperty] private CompetitionBrand? _brand;
    [ObservableProperty] private bool _yoursHere;
    [ObservableProperty] private IReadOnlyList<RaceCard> _strip = Array.Empty<RaceCard>();
    [ObservableProperty] private string _stripWhen = "";
    [ObservableProperty] private string _stripTitle = "";
    public bool ShowStrip => ShowCards && Strip.Count > 0;
    partial void OnStripChanged(IReadOnlyList<RaceCard> value) => OnPropertyChanged(nameof(ShowStrip));
    partial void OnTotalsChanged(bool value) { BuildModes(); FillCards(); }
    private bool _playoffs;
    private void BuildModes()
    {
        Modes = new[] { new DrawnPill("Per game", !Totals, new RelayCommand(() => Totals = false), true), new DrawnPill("Totals", Totals, new RelayCommand(() => Totals = true), true) };
        string shots = LeagueKey == LeagueBook.CollegeKey ? "percentages need 5 field goals or 2.5 threes made a game" : $"percentages need {LeaderCards.AttemptsAGame} attempts a game";
        string games = $"{LeaderCards.GamesShare * 100:0}% of games played";
        Qualifiers = Totals ? $"Totals count every player · {shots} and {games}" : $"Qualifiers: {games} · {shots}";
        if (_playoffs) Qualifiers += " · playoff games count";   // a world league keeps one line for both
    }

    public override void Refresh()
    {
        var s = Session;
        // A job move changes your league (code review): the page is cached, so rebuild the list when it does.
        if (LeagueName == null || !LeagueNames.Contains(LeagueName) || LeagueBook.HomeOf(s, s.HumanTeam)?.Key != _homeKey) FillLeagues();
        Tabs = LeagueTabs.For(Shell, LeagueTabs.Leaders);
        var players = s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.World.Players).Concat(s.League.Retired)
            .Concat(s.World.College?.Players ?? Enumerable.Empty<Player>())
            .Concat(s.Offseason?.Prospects ?? Enumerable.Empty<Player>())   // run 373: a senior in the draft class still led the season
            .GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        var book = LeagueBook.Get(s, LeagueKey)!;
        bool top = LeagueKey == LeagueBook.NablKey;
        var profile = s.World.Competitions.FirstOrDefault(c => c.Key == LeagueKey)?.Profile;
        Brand = top ? CompetitionBrand.League(Hardwood.Core.Names.Brand.TopShort, Hardwood.Core.Names.Brand.TopShort, true) : profile == null ? CompetitionBrand.Ncaa() : CompetitionBrand.League(profile.Name, profile.Short);
        // Double-doubles are counted from the box scores, which only the top league keeps for every game.
        var doubles = new Dictionary<int, int>();
        if (top)
            foreach (var l in s.Schedule.Where(g => s.Results.ContainsKey(g.Index)).Select(g => s.Results[g.Index]).SelectMany(r => r.Home.Lines.Concat(r.Away.Lines)))
                if (new[] { l.Points, l.Rebounds, l.Assists, l.Steals, l.Blocks }.Count(x => x >= 10) >= 2) doubles[l.Player.Id] = doubles.GetValueOrDefault(l.Player.Id) + 1;
        var games = book.Table().GroupBy(r => r.Team.Id).ToDictionary(g => g.Key, g => g.First().G);
        int most = games.Values.DefaultIfEmpty(0).Max();
        // Review: a player who moved in season belongs to his new club.
        var clubs = top ? s.LastClubs() : new Dictionary<int, int>();
        _all = book.Stats().Select(x => clubs.TryGetValue(x.PlayerId, out int c) ? x with { TeamId = c } : x).Where(x => x.G > 0 && players.ContainsKey(x.PlayerId)).Select(x => new Line(players[x.PlayerId], x.TeamId, x.G, x.Mpg, x.Ppg, x.Rpg, x.Apg, x.Spg, x.Bpg, x.FgPct, x.TpPct, x.Fga, x.Tpa)
        {
            Pts = x.Pts, Reb = x.Reb, Ast = x.Ast, Stl = x.Stl, Blk = x.Blk, Doubles = doubles.GetValueOrDefault(x.PlayerId), Qualifies = LeaderCards.Plays(x.G, games.GetValueOrDefault(x.TeamId, most)),
        }).ToList();
        _qualified = _all.Where(x => x.Qualifies).ToList();
        YoursHere = s.Employed && book.Teams.Contains(s.HumanTeam);
        _playoffs = profile != null && book.Games().Any(g => g.Played && g.Stage != Hardwood.Core.World.CompetitionSeason.RegularSeason);
        BuildModes();
        FillCards();
        FillTable();
        var race = top ? s.AwardsRaceNow() : null;
        Strip = race == null ? Array.Empty<RaceCard>() : RaceCard.From(s, race).Take(4).Select(c => c.Short()).ToList();
        StripWhen = race == null ? "" : RaceCard.When(race);
        StripTitle = race is { Final: true } ? "AWARDS · THE VOTE" : "AWARDS RACE · IF THE SEASON ENDED TODAY · % = SHARE OF THE VOTE";
    }

    /// <summary>The drawn eight; a league without box scores for every game shows minutes in place of double-doubles.</summary>
    private static readonly (string Category, string Title)[] Eight =
        { ("Points", "POINTS"), ("Rebounds", "REBOUNDS"), ("Assists", "ASSISTS"), ("Steals", "STEALS"), ("Blocks", "BLOCKS"), ("3P%", "3-POINT %"), ("FG%", "FIELD GOAL %") };

    /// <summary>H926: the fewest games before an unranked man is named under a card.</summary>
    private const int UnrankedGames = 10;

    private void FillCards()
    {
        Cards.Clear();
        var s = Session;
        var yours = new List<(Player P, string Cat)>();
        foreach (var (cat, title) in Eight.Append(LeagueKey == LeagueBook.NablKey ? (LeaderCards.DoubleDoubles, "DOUBLE-DOUBLES") : ("Minutes", "MINUTES")))
        {
            bool count = cat == LeaderCards.DoubleDoubles, pct = LeaderCards.IsPct(cat), total = Totals && !pct && cat != "Minutes";
            Func<Line, double> key = !total || count ? LineKey(cat) : cat switch { "Rebounds" => x => x.Reb, "Assists" => x => x.Ast, "Steals" => x => x.Stl, "Blocks" => x => x.Blk, _ => x => x.Pts };
            string Say(double v) => pct ? $"{v * 100:0.0}" : total || count ? $"{v:0}" : LeaderCards.PerGame(v);
            var list = (total || count ? _all : _qualified).Where(q => key(q) > 0).OrderByDescending(key).ThenBy(q => q.Games).ThenBy(q => q.Player.Id).ToList();
            bool Ours(Line q) => YoursHere && q.TeamId == s.HumanTeam.Id;
            var entries = list.Take(LeaderCards.PerCard).Select((q, i) => new LeaderEntry
            {
                Rank = i + 1, Player = q.Player, Name = q.Player.Name, Team = s.FindTeam(q.TeamId), Value = Say(key(q)), Ours = Ours(q), Fill = 100 * key(q) / key(list[0]),
            }).ToList();
            yours.AddRange(list.Take(LeaderCards.PerCard).Where(Ours).Select(q => (q.Player, title.ToLowerInvariant())));
            int mine = entries.Count(e => e.Ours), best = list.FindIndex(q => Ours(q));
            string foot = !YoursHere || list.Count == 0 ? "" : mine > 0 ? mine == 1 ? "One of yours in the top 5" : $"{mine} of yours in the top 5"
                : best >= 0 ? $"Your best: {list[best].Player.Name}, {Drawn.Ord(best + 1)} · {Say(key(list[best]))}" : "None of yours on the list";
            // H926 (run 568): your best man may have missed too many games to be ranked: "Your best: Vassell, 52nd" with Wembanyama at 27 a game.
            if (YoursHere && !total && !count && !pct && cat != "Minutes"
                && _all.Where(q => Ours(q) && !q.Qualifies && q.Games >= UnrankedGames).OrderByDescending(key).ThenBy(q => q.Player.Id).FirstOrDefault() is { } out1
                && key(out1) > (best >= 0 ? key(list[best]) : 0))
                foot = $"{out1.Player.Name} {Say(key(out1))} (too few games to be ranked)" + (mine > 0 ? $". {foot}" : "");
            Cards.Add(new LeaderCard
            {
                Category = cat, Title = title + (pct || count ? "" : total ? " · TOTAL" : " PER GAME"), Entries = entries, Peers = s.League.Teams, College = LeagueKey == LeagueBook.CollegeKey, Foot = foot,
                ShowAll = count ? null : new RelayCommand(() => ShowFull(cat)),
            });
        }
        var by = yours.GroupBy(y => y.P).Select(g => $"{g.Key.LastName} ({string.Join(", ", g.Select(y => y.Cat))})").ToList();
        HeadlineFg = by.Count > 0 ? Drawn.Green : Drawn.Muted;
        Headline = Cards.All(c => c.IsEmpty) ? "The leaders fill in after the first games." : !YoursHere ? LeagueName ?? ""
            : by.Count == 0 ? "None of your players is in a top 5." : $"{(by.Count == 1 ? "One" : by.Count)} of your players in a top 5: {string.Join(", ", by.Take(3))}{(by.Count > 3 ? $" and {by.Count - 3} more" : "")}.";
    }
}

/// <summary>Run 363: an All-League five if the season ended today.</summary>
public sealed record RaceTeam(string Title, IReadOnlyList<RaceRow> Players);

/// <summary>Run 363 (`danny-pro-leaders-mockup-dec5`: "the Awards race tab itself should open a full page"): the top ten for each
/// award with a reason per name, and the All-League teams. The top league's only: no other pro league here holds a vote.</summary>
public sealed partial class AwardsRaceViewModel : PageViewModel
{
    public AwardsRaceViewModel(MainViewModel shell) : base(shell) { }
    public override string Title => MainViewModel.AwardsRacePage;
    public CompetitionBrand Brand { get; } = CompetitionBrand.League(Hardwood.Core.Names.Brand.TopShort, Hardwood.Core.Names.Brand.TopShort, true);
    [ObservableProperty] private IReadOnlyList<ViewTab> _tabs = Array.Empty<ViewTab>();
    [ObservableProperty] private IReadOnlyList<RaceCard> _races = Array.Empty<RaceCard>();
    [ObservableProperty] private IReadOnlyList<RaceTeam> _teams = Array.Empty<RaceTeam>();
    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private IBrush _headlineFg = Drawn.Muted;
    [ObservableProperty] private string _when = "";
    [ObservableProperty] private bool _isOpen;

    public override void Refresh()
    {
        var s = Session;
        Tabs = LeagueTabs.For(Shell, LeagueTabs.Race);
        FillLadder();   // run 526: the HSN board over the full race
        HeadlineFg = Drawn.Muted;
        var race = s.AwardsRaceNow();
        IsOpen = race != null;
        if (race == null) { Headline = RaceCard.Closed; When = ""; Races = Array.Empty<RaceCard>(); Teams = Array.Empty<RaceTeam>(); return; }
        Races = RaceCard.From(s, race);
        When = RaceCard.When(race);
        var players = s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.League.Retired).Concat(s.World.Players).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        Teams = race.Awards.AllLeague.Select((five, i) => new RaceTeam(new[] { "FIRST TEAM", "SECOND TEAM", "THIRD TEAM" }[Math.Min(i, 2)], five.Where(players.ContainsKey).Select(id =>
        {
            int? t = race.TeamOf(id);
            return new RaceRow(0, players[id].Name, players[id], t is { } tid ? s.FindTeam(tid) : null, 0, players[id].PrimaryPosition.ToString(), "", s.Employed && t == s.HumanTeam.Id);
        }).ToList())).ToList();
        var mine = Races.Select(r => (r.Name, Row: r.Rows.FirstOrDefault(x => x.Mine))).Where(x => x.Row != null).OrderBy(x => x.Row!.Rank).ToList();
        if (mine.Count > 0)
        {
            HeadlineFg = Drawn.Green;
            Headline = string.Join(" · ", mine.Take(3).Select(x => $"{x.Row!.Name}: {Drawn.Ord(x.Row.Rank)}, {x.Name}")) + ".";
        }
        else Headline = Races[0].Rows.Count > 0 ? $"{Races[0].Rows[0].Name} {(race.Final ? "won the MVP" : "leads the MVP race")}." : "";
    }
}
