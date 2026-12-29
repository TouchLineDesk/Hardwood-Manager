using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

public sealed class HistoryRow
{
    public string Season { get; init; } = "";
    public string Champion { get; init; } = "";
    public string RunnerUp { get; init; } = "";
    public string Mvp { get; init; } = "";
    public string ScoringLeader { get; init; } = "";
    public string FinalsMvp { get; init; } = "";
    public string OurRecord { get; init; } = "";
}

/// <summary>Run 76 (review #13 rank 15): one season as a champion's card: the crest, the club's colour as a stripe,
/// who they beat and the season's MVPs. Used for this career's seasons and for the real NBA's recent past.</summary>
public sealed class SeasonCard
{
    public string Season { get; init; } = "";
    public Team? Champion { get; init; }
    public string ChampionName { get; init; } = "";
    public string Beat { get; init; } = "";
    public string Mvp { get; init; } = "";
    public string FinalsMvp { get; init; } = "";
    /// <summary>The two award labels (CS5, run 135: a college season reads "Most Outstanding Player" and "Player of the Year").</summary>
    public string FinalsMvpLabel { get; init; } = "Finals MVP ";
    public string MvpLabel { get; init; } = "MVP ";
    public string Extra { get; init; } = "";
    public bool HasExtra => Extra.Length > 0;
    public string OurRecord { get; init; } = "";
    public bool HasOurRecord => OurRecord.Length > 0;
    public bool HasCrest => Champion != null;
    public bool Mine { get; init; }
    public IBrush Stripe { get; init; } = Brushes.Gray;
    public string Tip => $"{Season}: {ChampionName} {Beat}. {FinalsMvpLabel}{FinalsMvp}. {MvpLabel}{Mvp}.";
}

/// <summary>W2 (run 225): one almanac edition on the History page's Almanac tab: the champion's crest and colour on the cover.</summary>
public sealed class AlmanacCard
{
    public AlmanacEdition Edition { get; init; } = null!;
    public Team? Champion { get; init; }
    public IBrush Stripe { get; init; } = Brushes.Gray;
    /// <summary>The list's label: "2026-27", or "2026-27 · college" in a career that has editions of both kinds.</summary>
    public string Label { get; init; } = "";
    public string Title => Edition.Title.ToUpperInvariant();
    public string Cover => Edition.Cover;
    public IReadOnlyList<AlmanacSection> Sections => Edition.Sections;
    public bool HasCrest => Champion != null;
}

/// <summary>W6 (run 249): one era on the History page's Eras tab: the club's crest and colour, "DYNASTY · 1991–98", its lines.</summary>
public sealed class EraCard
{
    public Era Era { get; init; } = null!;
    public Team? Club { get; init; }
    public IBrush Stripe { get; init; } = Brushes.Gray;
    public bool Mine { get; init; }
    public string Header => $"{Era.Kind.ToUpperInvariant()} · {Era.Titles} {(Era.College ? (Era.Titles == 1 ? "TITLE" : "TITLES") + $", {Era.FinalYears.Count} FINAL FOURS" : "TITLES")}" + (Era.Ongoing ? " · STILL GOING" : "");
    /// <summary>H259 (run 252): the club on the title line and the years on their own line, so a wrapped title never splits
    /// "1999–" from "2007".</summary>
    public string Name => $"The {Era.Club} years";
    public string Span => Era.Span;
    public IReadOnlyList<string> Lines => Era.Lines;
    public bool HasCrest => Club != null;
    // Run 361: the era as drawn: one line, and its years as chips (a title starred).
    public IBrush Banner => Drawn.Banner(Club);
    public IBrush Edge => Mine ? Drawn.Gold : Drawn.Line;
    public string Line => Era.Lines[0];
    public IReadOnlyList<string> More => Era.Lines.Skip(1).ToList();
    public IReadOnlyList<DrawnFact> Years => (Era.College ? Era.FinalYears : Era.TitleYears).Select(y => Era.TitleYears.Contains(y)
        ? new DrawnFact($"{y} ★", "", Drawn.Gold, $"Champions {y}") : new DrawnFact($"{y} F4", "", Drawn.Grey, $"Final Four {y}")).ToList();
}

/// <summary>W6: a decade's two all-decade teams as text lines ("G  Shai Gilgeous-Alexander (OKC) · 3 MVPs …").</summary>
public sealed class DecadeCard
{
    public string Title { get; init; } = "";
    public string Note { get; init; } = "";
    public IReadOnlyList<string> First { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Second { get; init; } = Array.Empty<string>();
}

/// <summary>A real NBA season (R1, #191): the History page's "NBA history" tab.</summary>
public sealed record RealSeasonRow(string Season, string Champion, string RunnerUp, string FinalsMvp, string Mvp, bool Ours);

/// <summary>A real NBA record card: the mark, its holder and when; run 76 adds his photo when he's in the game, else the
/// club's crest, and the club's colour as a stripe.</summary>
public sealed record RealRecordCard(string Label, string Value, string Holder, string When)
{
    public Player? Player { get; init; }
    public Team? Club { get; init; }
    public IBrush Stripe { get; init; } = new SolidColorBrush(ThemeService.DefaultAccent);
    public bool HasPhoto => Player != null;
    public bool HasCrest => Player == null && Club != null;
    public bool HasIcon => Player == null && Club == null;
    public bool Broken => Holder.EndsWith("· new record", StringComparison.Ordinal);
}

/// <summary>K12b (run 137): one real NCAA tournament on the History page's College records tab.</summary>
public sealed record RealCollegeRow(string Season, string Champion, string RunnerUp, string Score, string FinalFour, string Note, bool Ours);

/// <summary>A franchise's real titles, with its crest and colour (run 76).</summary>
public sealed record RealTitlesRow(string Team, int Titles, string Last, bool Ours)
{
    public Team? Club { get; init; }
    public IBrush Stripe { get; init; } = Brushes.Gray;
}

/// <summary>One line of a records table: rank, the number, who and when.</summary>
public sealed record RecordRow(int Rank, string Value, string Who, string When, bool Ours);

/// <summary>A records-book table (roadmap 4): "Points in a game", top five. Run 76: the holder (#1) leads the card with his
/// photo (or the club's crest for a team record) and the club's colour; the rest follow as lines.</summary>
public sealed record RecordTable(string Title, IReadOnlyList<RecordRow> Rows)
{
    public bool Empty => Rows.Count == 0;
    public Player? Leader { get; init; }
    public Team? LeaderClub { get; init; }
    public IBrush Stripe { get; init; } = new SolidColorBrush(Color.Parse("#2A323D"));
    /// <summary>Run 361: your club's best in this column ("" when none is kept).</summary>
    public string OurBest { get; init; } = "";
    public RecordRow? Top => Rows.Count > 0 ? Rows[0] : null;
    public bool HasTop => Rows.Count > 0;
    public IReadOnlyList<RecordRow> Rest => Rows.Skip(1).ToList();
    public bool HasPhoto => Leader != null;
    public bool HasCrest => Leader == null && LeaderClub != null;
    public bool TopOurs => Rows.Count > 0 && Rows[0].Ours;
}

public sealed partial class HistoryViewModel : PageViewModel
{
    public override string Title => "History";
    public ObservableCollection<HistoryRow> Rows { get; } = new();
    [ObservableProperty] private string _summary = "";
    // The living history, part 1 (roadmap 4): records book and milestones.
    [ObservableProperty] private List<RecordTable> _gameRecords = new();
    [ObservableProperty] private List<RecordTable> _seasonRecords = new();
    [ObservableProperty] private List<RecordTable> _careerRecords = new();
    [ObservableProperty] private List<string> _milestones = new();
    // Run 76: a record not yet set is listed in one line under its section, not as an empty card.
    public List<RecordTable> GameRecordsSet => GameRecords.Where(t => !t.Empty).ToList();
    public List<RecordTable> SeasonRecordsSet => SeasonRecords.Where(t => !t.Empty).ToList();
    public List<RecordTable> CareerRecordsSet => CareerRecords.Where(t => !t.Empty).ToList();
    public string GameRecordsToSet => ToSet(GameRecords);
    public string SeasonRecordsToSet => ToSet(SeasonRecords);
    public string CareerRecordsToSet => ToSet(CareerRecords);
    private static string ToSet(List<RecordTable> tables) => tables.Where(t => t.Empty).Select(t => t.Title).ToList() is { Count: > 0 } left
        ? (left.Count == tables.Count ? "No records yet. Each is set the first time it happens: " : "Still to be set: ") + string.Join(" · ", left) + "."
        : "";
    partial void OnGameRecordsChanged(List<RecordTable> value) { OnPropertyChanged(nameof(GameRecordsSet)); OnPropertyChanged(nameof(GameRecordsToSet)); }
    partial void OnSeasonRecordsChanged(List<RecordTable> value) { OnPropertyChanged(nameof(SeasonRecordsSet)); OnPropertyChanged(nameof(SeasonRecordsToSet)); }
    partial void OnCareerRecordsChanged(List<RecordTable> value) { OnPropertyChanged(nameof(CareerRecordsSet)); OnPropertyChanged(nameof(CareerRecordsToSet)); }
    public bool HasMilestones => Milestones.Count > 0;
    partial void OnMilestonesChanged(List<string> value) => OnPropertyChanged(nameof(HasMilestones));

    // Run 76 (review #13 rank 15): Seasons opens on champion cards; the table is one switch away.
    public string[] Views { get; } = { "Cards", "Full table" };
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowCards), nameof(ShowTable))] private string _view = "Cards";
    public bool ShowCards => View == "Cards";
    public bool ShowTable => !ShowCards;
    [ObservableProperty] private List<SeasonCard> _seasonCards = new();
    /// <summary>In a real career, the real NBA's last ten champions under this career's own (empty otherwise).</summary>
    [ObservableProperty] private List<SeasonCard> _realPastCards = new();
    [ObservableProperty] private string _realPastTitle = "";
    [ObservableProperty] private string _seasonsNote = "";
    public bool HasSeasonCards => SeasonCards.Count > 0;
    public bool HasRealPast => RealPastCards.Count > 0;
    public bool HasSeasonsNote => SeasonsNote.Length > 0;
    partial void OnSeasonCardsChanged(List<SeasonCard> value) => OnPropertyChanged(nameof(HasSeasonCards));
    partial void OnRealPastCardsChanged(List<SeasonCard> value) => OnPropertyChanged(nameof(HasRealPast));
    partial void OnSeasonsNoteChanged(string value) => OnPropertyChanged(nameof(HasSeasonsNote));

    public HistoryViewModel(MainViewModel shell) : base(shell) { }

    // The real NBA's past (R1, #191), shown in a real-world career.
    [ObservableProperty] private bool _isReal;
    [ObservableProperty] private int _tab;
    [ObservableProperty] private List<RealSeasonRow> _realSeasons = new();
    [ObservableProperty] private List<RealRecordCard> _realGameRecords = new();
    [ObservableProperty] private List<RealRecordCard> _realSeasonRecords = new();
    [ObservableProperty] private List<RealRecordCard> _realCareerRecords = new();
    [ObservableProperty] private List<RealTitlesRow> _realTitles = new();
    [ObservableProperty] private string _realSummary = "";
    public string RealSource => $"Checked {RealWorldData.HistoryChecked}. {RealWorldData.HistorySource}";

    private static IBrush StripeFor(Team? club) => new SolidColorBrush(club != null ? ThemeService.AccentFor(club) : ThemeService.DefaultAccent);

    /// <summary>The club in a real franchise's place today: the 30 franchises keep ids 1-30 wherever the pyramid sends them.</summary>
    private Team? Franchise(string? abbr)
    {
        if (abbr == null) return null;
        int i = RealWorldData.Teams.ToList().FindIndex(t => t.Abbr == abbr);
        return i < 0 ? null : Session.FindTeam(i + 1);
    }

    /// <summary>Old names in the record book, as today's franchises (the history file's own rule: Seattle SuperSonics = OKC).</summary>
    private static readonly Dictionary<string, string> OldNames = new()
    {
        ["Philadelphia Warriors"] = "GSW", ["San Francisco Warriors"] = "GSW", ["New Jersey Nets"] = "BKN", ["Charlotte Bobcats"] = "CHA",
        ["Seattle SuperSonics"] = "OKC", ["Minneapolis Lakers"] = "LAL", ["Syracuse Nationals"] = "PHI", ["Vancouver Grizzlies"] = "MEM",
        ["New Orleans Hornets"] = "NOP", ["Washington Bullets"] = "WAS", ["Kansas City Kings"] = "SAC", ["San Diego Clippers"] = "LAC",
        ["Buffalo Braves"] = "LAC", ["New Orleans Jazz"] = "UTA", ["St. Louis Hawks"] = "ATL", ["Fort Wayne Pistons"] = "DET",
    };

    /// <summary>A record's club by its real name ("Utah Jazz", or an old name such as "Philadelphia Warriors"), as the club in
    /// that franchise's place today. Two holders ("San Antonio Spurs; New Jersey Nets") have no single crest.</summary>
    private Team? ClubNamed(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Contains(';')) return null;
        if (OldNames.TryGetValue(name, out var abbr)) return Franchise(abbr);
        var real = RealWorldData.Teams.FirstOrDefault(t => t.FullName == name);
        return real == null ? null : Franchise(real.Abbr);
    }

    private void BuildReal(Dictionary<int, Player> players)
    {
        var s = Session;
        IsReal = RealWorldData.IsReal(s.League);
        RealPastCards = new();
        RealPastTitle = "";
        if (!IsReal) return;
        // The real past is tied to today's franchises: the club in the Celtics' place inherits Boston's history.
        var abbrs = RealWorldData.Teams.Select(t => t.Abbr).ToList();
        string? ours = s.HumanTeam.Id is >= 1 and <= 30 && s.HumanTeam.Id <= abbrs.Count && s.Employed ? abbrs[s.HumanTeam.Id - 1] : null;
        RealSeasons = RealWorldData.Seasons.OrderByDescending(x => x.Season)
            .Select(x => new RealSeasonRow(x.Label, x.Champion, x.RunnerUp, x.FinalsMvp ?? "-", x.Mvp ?? "-", ours != null && x.ChampionFranchise == ours)).ToList();

        // Run 76: Seasons shows the real NBA's last ten champions, so a new real career's page isn't empty.
        int firstOfCareer = s.League.History.Count > 0 ? Math.Min(s.League.History.Min(h => h.Season), s.League.Season) : s.League.Season;
        RealPastCards = RealWorldData.Seasons.Where(x => x.Season < firstOfCareer)
            .OrderByDescending(x => x.Season).Take(10).Select(x =>
            {
                var club = Franchise(x.ChampionFranchise);
                return new SeasonCard
                {
                    Season = x.Label, Champion = club, ChampionName = x.Champion, Beat = $"beat the {x.RunnerUp}",
                    Mvp = x.Mvp ?? "-", FinalsMvp = x.FinalsMvp ?? "-", Stripe = StripeFor(club), Mine = ours != null && x.ChampionFranchise == ours,
                };
            }).ToList();
        if (RealPastCards.Count > 0) RealPastTitle = "Before this career: the real NBA's last ten champions";
        RealPastFootnote = "Every real season since 1946-47 is on the NBA history tab.";

        var byName = players.Values.GroupBy(p => p.Name).ToDictionary(g => g.Key, g => g.First());
        Player? Named(string name) => byName.TryGetValue(name, out var p) ? p : null;
        var marks = s.League.Records.RealMarks;
        // The records as they stand in this career (R2 part 2b): a broken record shows its new holder, and an active
        // holder's career mark (LeBron's points) grows as he plays.
        RealRecordCard Card(RealRecord r, string section)
        {
            string holder = r.Team is { Length: > 0 } t && t != "active" ? $"{r.Holder} ({t})" : r.Team == "active" ? $"{r.Holder} (active)" : r.Holder;
            RealRecordCard card;
            Player? newHolder = null; bool broken = false;
            if (RealRecordChase.KeyFor(section, r.Label) is { } key && marks.TryGetValue(key, out var m) && m.Holder != r.Holder)
            {
                card = new(r.Label, $"{m.Value:N0}", $"{m.Holder} · new record", $"{m.When} · was {r.Value} by {r.Holder}");
                // The new holder by id, not name (two players can share a name; code review).
                newHolder = m.HolderId is { } hid && players.TryGetValue(hid, out var hp) ? hp : null;
                broken = true;
            }
            else if (RealRecordChase.KeyFor(section, r.Label) is { } key2 && marks.TryGetValue(key2, out var m2)
                     && decimal.TryParse(r.Value.Replace(",", ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && (double)v < m2.Value)
                card = new(r.Label, $"{m2.Value:N0}", holder, "and counting");
            else card = new(r.Label, r.Value, holder, r.When);
            // His photo if he's in this game (LeBron, Curry, a new holder), else the club's crest (a team record, or the
            // holder's club under today's name), else the trophy.
            var player = broken ? newHolder : Named(r.Holder);
            var club = player?.TeamId is { } tid ? s.FindTeam(tid) : null;
            // A broken record never takes the old holder's club (code review): the new holder's club, or none.
            if (!broken) club ??= ClubNamed(r.Team is { Length: > 0 } rt && rt != "active" ? rt : null) ?? ClubNamed(r.Holder);
            return card with { Player = player, Club = club, Stripe = StripeFor(club) };
        }
        RealGameRecords = RealWorldData.GameRecords.Select(r => Card(r, "game")).ToList();
        RealSeasonRecords = RealWorldData.SeasonRecords.Select(r => Card(r, "season")).ToList();
        RealCareerRecords = RealWorldData.CareerRecords.Select(r => Card(r, "career")).ToList();
        RealTitles = RealWorldData.TitleTable()
            .Select(x =>
            {
                var club = Franchise(x.Team.Abbr);
                return new RealTitlesRow(x.Team.FullName, x.Titles, x.LastSeason.ToString(), x.Team.Abbr == ours) { Club = club, Stripe = StripeFor(club) };
            }).ToList();
        int mine = ours == null ? 0 : RealWorldData.Titles(ours);
        var last = RealWorldData.Seasons.Last();
        RealSummary = $"{RealWorldData.Seasons.Count} NBA seasons, 1946-47 to {last.Label}. Reigning champions: {last.Champion}."
            + (ours != null ? $" {s.HumanTeam.FullName}: {(mine == 0 ? "no titles yet" : $"{mine} title{(mine == 1 ? "" : "s")}")}." : "");
    }

    /// <summary>K14 (run 135): a college coach's History is the college game's: national champions, the Final Four's Most
    /// Outstanding Player, the National Player of the Year and his program's season. The NBA's tabs are hidden.</summary>
    [ObservableProperty] private bool _isCollege;
    public string MvpHeader => IsCollege ? "Player of the Year" : "MVP";
    public string FinalsMvpHeader => IsCollege ? "Most Outstanding" : "Finals MVP";
    partial void OnIsCollegeChanged(bool value) { OnPropertyChanged(nameof(MvpHeader)); OnPropertyChanged(nameof(FinalsMvpHeader)); OnPropertyChanged(nameof(ShowProTabs)); OnPropertyChanged(nameof(EraRule)); }
    public bool ShowProTabs => !IsCollege;

    private void RefreshCollege()
    {
        var s = Session; var cw = s.World.College!;
        IsReal = false; RealPastCards = new(); RealPastTitle = "";
        if (Tab == 2) Tab = 0; // the real NBA's records are hidden
        var cards = new List<SeasonCard>();
        int us = s.HumanTeam.Id;
        foreach (var h in cw.History.OrderByDescending(h => h.Year))
        {
            var a = cw.Awards.FirstOrDefault(x => x.Year == h.Year);
            var champ = cw.Program(h.ChampionId);
            string poy = a?.PlayerOfYearId is { } p ? $"{a.NameOf(p)} ({cw.Program(a.ProgramOf.GetValueOrDefault(p))?.Abbreviation ?? "-"})" : "-";
            string mop = a?.OutstandingId is { } m ? a.NameOf(m) : "-";
            string ours = a != null && a.Records.TryGetValue(us, out var r) && r.Length >= 3
                ? $"{r[0]}-{r[1]}" + (r[2] >= 1 ? $" · {Hardwood.Core.College.CollegeAwardsText.Reached(r[2])}" : r[2] == 0 ? " · First Four" : "")
                : "";
            Rows.Add(new HistoryRow { Season = SeasonText(h.Year), Champion = h.Champion, RunnerUp = h.RunnerUp, Mvp = poy, FinalsMvp = mop, OurRecord = ours });
            cards.Add(new SeasonCard
            {
                Season = SeasonText(h.Year), Champion = champ, ChampionName = h.Champion, Beat = $"beat {h.RunnerUp} in the final",
                Mvp = poy, FinalsMvp = mop, MvpLabel = "Player of the Year ", FinalsMvpLabel = "Most Outstanding Player ",
                Extra = a?.CoachName is { Length: > 0 } cn && cw.Program(a.CoachProgramId ?? 0) is { } ct ? $"Coach of the Year {cn} ({ct.Abbreviation})" : "",
                // Your program's season that year (named, since you may have coached elsewhere then; review, run 135).
                OurRecord = ours.Length > 0 ? $"{s.HumanTeam.Abbreviation}: {ours}" : "",
                Mine = champ != null && champ == s.HumanTeam && s.Employed, Stripe = StripeFor(champ),
            });
        }
        SeasonCards = cards;
        int titles = cw.History.Count(h => h.ChampionId == us);
        Summary = cw.History.Count == 0 ? "No college seasons finished yet."
            : $"{cw.History.Count} college season{(cw.History.Count == 1 ? "" : "s")} played · {titles} national title{(titles == 1 ? "" : "s")} for {s.HumanTeam.FullName}";
        SeasonsNote = cw.History.Count > 0 ? ""
            : "No college seasons finished in this career yet. Each one joins the list, with its national awards, when the national championship game is played."
              + (cw.IsReal ? " Until then, here is the real college game's recent past." : "");
        GameRecords = new(); SeasonRecords = new(); CareerRecords = new();
        Milestones = CollegeMilestoneLines(cw);
        BuildCollegePast(cw);
    }

    // K12b (run 137, critic review #18 item 7): the college game's past and its records book.
    [ObservableProperty] private List<RecordTable> _collegeRecords = new();
    [ObservableProperty] private List<RealCollegeRow> _collegeChampions = new();
    [ObservableProperty] private string _collegeRecordsNote = "";
    [ObservableProperty] private string _collegeSource = "";
    public bool HasCollegeChampions => CollegeChampions.Count > 0;
    partial void OnCollegeChampionsChanged(List<RealCollegeRow> value) => OnPropertyChanged(nameof(HasCollegeChampions));

    private void BuildCollegePast(Hardwood.Core.College.CollegeWorld cw)
    {
        var s = Session; int us = s.HumanTeam.Id;
        var bySchool = cw.Programs.GroupBy(t => t.City).ToDictionary(g => g.Key, g => g.First());
        Team? P(string school) => bySchool.GetValueOrDefault(school);
        var pasts = cw.Pasts();
        var titlesBy = pasts.ToDictionary(p => p.Program.City, p => p);
        // The real champions since 1985 (a real world), newest first; this career's own seasons are the cards above.
        var real = cw.IsReal ? RealCollegeHistory.Tournaments.OrderByDescending(t => t.Year).ToList() : new List<RealTournament>();
        string NthTitle(RealTournament t)
        {
            // Which title this was for the program: its titles today, less those it won after (this career's included).
            if (!titlesBy.TryGetValue(t.Champion, out var past)) return "";
            int n = past.Titles - past.TitleYears.Count(y => y > t.Year);
            return n <= 0 ? "" : $"{t.Champion}'s {Ordinal(n)} national title";
        }
        RealPastCards = real.Take(10).Select(t =>
        {
            var club = P(t.Champion);
            return new SeasonCard
            {
                Season = t.Season, Champion = club, ChampionName = club?.FullName ?? t.Champion, Beat = $"beat {t.RunnerUp} {t.Score} in the final",
                FinalsMvpLabel = "Also in the Final Four ", FinalsMvp = string.Join(" · ", t.Semifinalists), MvpLabel = "", Mvp = NthTitle(t),
                Extra = t.Vacated.Count > 0 ? $"Vacated by the NCAA: {string.Join(", ", t.Vacated)}" : "",
                Stripe = StripeFor(club), Mine = club != null && club.Id == us && s.Employed,
            };
        }).ToList();
        RealPastTitle = RealPastCards.Count > 0 ? "Before this career: the last ten national champions" : "";
        RealPastFootnote = RealPastCards.Count > 0 ? $"Every champion since {RealCollegeHistory.FirstYear} is on the College records tab." : "";
        CollegeChampions = real.Select(t => new RealCollegeRow(t.Season, t.Champion, t.RunnerUp, t.Score, string.Join(", ", t.Semifinalists),
            t.Vacated.Count > 0 ? "vacated: " + string.Join(", ", t.Vacated) : "", P(t.Champion)?.Id == us && s.Employed)).ToList();
        CollegeSource = cw.IsReal ? $"Checked {RealCollegeHistory.Checked}. {RealCollegeHistory.Source}" : "";

        // The records book: program honours (all time, this career's added) and this career's best seasons.
        RecordTable Table(string title, Func<Hardwood.Core.College.ProgramPast, int> of, Func<Hardwood.Core.College.ProgramPast, string> when)
        {
            var top = pasts.Where(p => of(p) > 0).OrderByDescending(of).ThenBy(p => p.Program.City).Take(5).ToList();
            return new RecordTable(title, top.Select((p, i) => new RecordRow(i + 1, of(p).ToString(), p.Program.FullName, when(p), p.Program.Id == us && s.Employed)).ToList())
            { LeaderClub = top.FirstOrDefault()?.Program, Stripe = StripeFor(top.FirstOrDefault()?.Program) };
        }
        int first = cw.FirstListedYear;
        var tables = new List<RecordTable>
        {
            Table("National titles", p => p.Titles, p => p.LastTitle is { } y ? $"last {y}" : $"all before {first}"),
            Table("Final Fours", p => p.FinalFours, p => p.FinalFourYears.Count > 0 ? $"last {p.FinalFourYears[^1]}" : $"all before {first}"),
            Table(cw.IsReal ? "NCAA tournaments" : "Tournaments", p => p.Appearances, p => p.Titles > 0 ? $"{p.Titles} title{(p.Titles == 1 ? "" : "s")}" : $"{p.FinalFours} Final Four{(p.FinalFours == 1 ? "" : "s")}"),
            Table($"Titles since {first}", p => p.TitleYears.Count, p => string.Join(", ", p.TitleYears)),
        };
        var best = cw.BestSeasons(5);
        var bestTop = best.Count > 0 ? cw.Program(best[0].TeamId) : null;
        tables.Add(new RecordTable("Best record (this career)", best.Select((b, i) =>
            {
                var t = cw.Program(b.TeamId);
                return new RecordRow(i + 1, $"{b.W}-{b.L}", t?.FullName ?? "-", $"{b.Year - 1}-{b.Year % 100:00}" + (b.Reach >= 1 ? $" · {Hardwood.Core.College.CollegeAwardsText.Reached(b.Reach)}" : ""), b.TeamId == us && s.Employed);
            }).ToList()) { LeaderClub = bestTop, Stripe = StripeFor(bestTop) });
        // An empty table isn't shown (its card would bind a missing leader: the bug finder's binding errors); the note says so.
        var empty = tables.Where(t => t.Empty).Select(t => t.Title).ToList();
        CollegeRecords = tables.Where(t => !t.Empty).ToList();
        var mine = pasts.FirstOrDefault(p => p.Program.Id == us);
        CollegeRecordsNote = (cw.IsReal ? $"Program honours are all-time (real history through {RealCollegeHistory.LastYear}, then this career's tournaments). " : "Program honours count this career's tournaments. ")
            + (mine != null && s.Employed && IsCollege ? $"{s.HumanTeam.FullName}: {mine.Line(first)}." : "")
            + (empty.Count > 0 ? $" Still to be set: {string.Join(" · ", empty)} (after the first season)." : "");
    }

    // W2 (run 225): the yearly almanac, every edition built from the saved history.
    [ObservableProperty] private List<AlmanacCard> _almanacs = new();
    [ObservableProperty] private AlmanacCard? _selectedAlmanac;
    public bool HasAlmanacs => Almanacs.Count > 0;
    public string AlmanacNote => HasAlmanacs
        ? $"{Almanacs.Count} edition{(Almanacs.Count == 1 ? "" : "s")}. Each comes out when the summer starts, built from what happened in this career."
        : IsCollege ? "The first almanac comes out when this career's first college season ends: the champions, the honours, your season and the columnists' calls."
        : "The first almanac comes out when this career's first season ends: the champions, the honours, your season, the columnists' calls and the Hall of Fame class.";
    partial void OnAlmanacsChanged(List<AlmanacCard> value) { OnPropertyChanged(nameof(HasAlmanacs)); OnPropertyChanged(nameof(AlmanacNote)); }

    private void BuildAlmanacs()
    {
        var s = Session; var cw = s.World.College;
        string? keep = SelectedAlmanac?.Label;
        var editions = Hardwood.Core.Season.Almanac.Editions(s);
        bool both = editions.Any(e => e.College) && editions.Any(e => !e.College);
        Almanacs = editions.Select(e =>
        {
            var champ = e.ChampionId is { } id ? (e.College && cw != null ? cw.Program(id) : s.FindTeam(id)) : null;
            return new AlmanacCard { Edition = e, Champion = champ, Stripe = StripeFor(champ), Label = e.Label + (both ? (e.College ? " · college" : " · pros") : "") };
        }).ToList();
        SelectedAlmanac = Almanacs.FirstOrDefault(a => a.Label == keep) ?? Almanacs.FirstOrDefault();
    }

    // W6 (run 249): eras and dynasties, all-decade teams, the best teams of this career and draft classes looked back on.
    [ObservableProperty] private List<EraCard> _eraCards = new();
    [ObservableProperty] private List<DecadeCard> _decadeCards = new();
    [ObservableProperty] private List<string> _bestTeams = new();
    [ObservableProperty] private List<DraftRetro> _draftClasses = new();
    [ObservableProperty] private string _erasNote = "";
    [ObservableProperty] private string _decadesNote = "";
    [ObservableProperty] private string _draftsNote = "";
    public bool HasEras => EraCards.Count > 0;
    public bool HasDecades => DecadeCards.Count > 0;
    public bool HasBestTeams => BestTeams.Count > 0;
    public bool HasDraftClasses => DraftClasses.Count > 0;
    partial void OnEraCardsChanged(List<EraCard> value) => OnPropertyChanged(nameof(HasEras));
    partial void OnDecadeCardsChanged(List<DecadeCard> value) => OnPropertyChanged(nameof(HasDecades));
    partial void OnBestTeamsChanged(List<string> value) => OnPropertyChanged(nameof(HasBestTeams));
    partial void OnDraftClassesChanged(List<DraftRetro> value) => OnPropertyChanged(nameof(HasDraftClasses));

    private void BuildEras()
    {
        var s = Session; var cw = s.World.College;
        bool college = IsCollege;
        var players = Eras.PlayersOf(s);
        var eras = college ? Eras.CollegeEras(s) : Eras.Pro(s, players: players);
        EraCards = eras.Select(e =>
        {
            var club = e.TeamId is { } id ? (college && cw != null ? cw.Program(id) : s.FindTeam(id)) : null;
            // Highlighted only when you coached part of it (review: not the 1957-69 Celtics because you coach Boston today).
            return new EraCard { Era = e, Club = club, Stripe = StripeFor(club), Mine = e.Lines.Any(l => l.StartsWith("You coached", StringComparison.Ordinal)) };
        }).ToList();
        string first = college ? (cw?.IsReal == true ? $"since {Hardwood.Core.RealWorld.RealCollegeHistory.FirstYear}" : "in this career") : (Hardwood.Core.RealWorld.RealWorldData.IsReal(s.League) ? "since 1947" : "in this career");
        ErasNote = college
            ? $"A program's run of Final Fours ({first}), none more than {Eras.CollegeGap} seasons apart, becomes an era with four Final Fours and a title, three and two titles, or three titles. This career's tournaments count on top."
            : $"A club's run of titles ({first}), none more than {Eras.ProGap} seasons apart, becomes an era at three titles and a dynasty at five. This career's titles count on top.";
        var decades = college ? Eras.CollegeDecades(s, players) : Eras.ProDecades(s, players);
        string Row(DecadePick p) => $"{(p.Slot.Length > 0 ? p.Slot : "·")}   {p.Name}" + (p.Club.Length > 0 ? $" ({p.Club})" : "") + (p.Line.Length > 0 ? $" · {p.Line}" : "");
        DecadeCards = decades.Select(d => new DecadeCard { Title = d.Title, Note = d.Note, First = d.First.Select(Row).ToList(), Second = d.Second.Select(Row).ToList() }).ToList();
        int nextDecade = college
            ? ((cw?.Awards.Count > 0 ? cw.Awards.Max(a => a.Year) : cw?.Season.Year ?? s.League.Season) / 10 * 10)
            : ((s.League.History.Count > 0 ? s.League.History.Max(h => h.Season) + 1 : s.League.Season) / 10 * 10);
        // The next decade still to be picked (review: never one whose last season has already ended).
        int lastDone = college ? (cw?.Awards.Count > 0 ? cw.Awards.Max(x => x.Year) : int.MinValue) : (s.League.History.Count > 0 ? s.League.History.Max(h => h.Season) : int.MinValue);
        while (nextDecade + 9 <= lastDone) nextDecade += 10;
        DecadesNote = $"Picked from the season honours ({(college ? "Player of the Year, All-America teams, Most Outstanding Player" : "MVP, All-League teams, All-Star games, Finals MVP")}) when a decade ends. "
            + $"The {nextDecade}s team is picked when the {Almanac.SeasonLabel(nextDecade + 9)} season ends.";
        BestTeams = college ? new() : Eras.BestPro(s).Select((b, i) => $"{i + 1}. {b.Line}" + (b.Yours ? " (yours)" : "")).ToList();
        DraftClasses = college ? new() : Eras.DraftClasses(s, 3, players);
        DraftsNote = college ? ""
            : HasDraftClasses ? "Every draft held in this career, three seasons on and later. The almanac looks back on each class five and ten years on."
            : "Each draft held in this career is looked back on here from three seasons on, and in the almanac five and ten years on.";
    }

    [ObservableProperty] private string _realPastFootnote = "Every real season since 1946-47 is on the NBA history tab.";

    public override void Refresh()
    {
        Rows.Clear();
        var s = Session;
        IsCollege = s.CollegeWords && s.World.College != null;
        if (IsCollege) { RefreshCollege(); BuildAlmanacs(); BuildEras(); BuildDrawn(Eras.PlayersOf(s)); return; }
        // H64 (run 88): award winners and record holders who moved abroad are still named (they were "-" once they left).
        var all = s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.League.Retired).Concat(s.World?.Players ?? Enumerable.Empty<Player>())
            .GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        string Name(int? id) => id is { } i && all.TryGetValue(i, out var p) ? p.Name : "-";
        var cards = new List<SeasonCard>();
        foreach (var h in s.League.History.OrderByDescending(h => h.Season))
        {
            var our = h.Records.FirstOrDefault(r => r.teamId == s.HumanTeam.Id);
            var champ = s.FindTeam(h.ChampionTeamId);
            var runner = s.FindTeam(h.RunnerUpTeamId);
            string ourRecord = our.teamId == 0 ? "" : $"{our.wins}-{our.losses}" + (h.ChampionTeamId == s.HumanTeam.Id ? " · Champions" : h.RunnerUpTeamId == s.HumanTeam.Id ? " · Finals" : "");
            Rows.Add(new HistoryRow
            {
                Season = SeasonText(h.Season),
                Champion = champ?.FullName ?? "-",
                RunnerUp = runner?.FullName ?? "-",
                Mvp = Name(h.MvpPlayerId),
                ScoringLeader = Name(h.ScoringLeaderPlayerId),
                FinalsMvp = Name(h.FinalsMvpPlayerId),
                OurRecord = ourRecord,
            });
            cards.Add(new SeasonCard
            {
                Season = SeasonText(h.Season), Champion = champ, ChampionName = champ?.FullName ?? "-",
                Beat = runner != null ? $"beat {runner.TheFullName}" : "",
                Mvp = Name(h.MvpPlayerId), FinalsMvp = Name(h.FinalsMvpPlayerId),
                Extra = h.ScoringLeaderPlayerId != null ? $"Scoring leader {Name(h.ScoringLeaderPlayerId)}" : "",
                OurRecord = ourRecord.Length > 0 ? $"You: {ourRecord}" : "",
                Mine = champ != null && champ == s.HumanTeam && s.Employed, Stripe = StripeFor(champ),
            });
        }
        SeasonCards = cards;
        BuildRecords(all);
        BuildReal(all);
        BuildAlmanacs();
        BuildEras();
        BuildDrawn(all);
        int titles = s.League.History.Count(h => h.ChampionTeamId == s.HumanTeam.Id);
        Summary = s.League.History.Count == 0 ? "No completed seasons yet." : $"{s.League.History.Count} season{(s.League.History.Count == 1 ? "" : "s")} played · {titles} title{(titles == 1 ? "" : "s")} for {s.HumanTeam.FullName}";
        SeasonsNote = s.League.History.Count > 0 ? ""
            : HasRealPast ? "No seasons finished in this career yet. Each one joins the list when its Finals end; until then, here is the real NBA's recent past."
            : "No seasons finished in this career yet. Each one joins the list when its Finals end.";
    }

    private static string Ordinal(int n) => n + ((n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
    private static string SeasonText(int season) => $"{season}-{(season + 1) % 100:00}";

    /// <summary>The records book: single-game records as kept, single-season bests from the stored stats, and career leaders including this season.</summary>
    private void BuildRecords(Dictionary<int, Player> players)
    {
        var s = Session; var book = s.League.Records; int us = s.HumanTeam.Id;
        string Abbr(int teamId) => s.FindTeam(teamId)?.Abbreviation ?? "";
        Player? P(int? id) => id is { } i && players.TryGetValue(i, out var p) ? p : null;
        RecordTable Lead(RecordTable t, Player? leader, Team? club) => t with { Leader = leader, LeaderClub = club, Stripe = StripeFor(club) };

        GameRecords = RecordBook.PlayerGame.Select(c => (c.Key, c.Label, c.Unit))
            .Concat(RecordBook.TeamGame.Select(c => (c.Key, c.Label, c.Unit)))
            .Select(c =>
            {
                var top = book.Top(c.Key).Take(5).ToList();
                var table = new RecordTable(c.Label, top.Select((e, i) => new RecordRow(i + 1, $"{e.Value:0}",
                    e.PlayerId != null ? $"{e.PlayerName} ({e.Team})" : e.Team,
                    $"vs {e.Opponent}, {(e.Date is { } d ? d.ToString("MMM d, yyyy") : SeasonText(e.Season))}", e.TeamId == us)).ToList());
                var ours = book.Top(c.Key).FirstOrDefault(e => e.TeamId == us);
                table = table with { OurBest = ours == null ? $"not in the top {RecordBook.Keep} kept" : $"{ours.Value:0}" + (ours.PlayerId != null ? $" · {ours.PlayerName}" : $" vs {ours.Opponent}") };
                return top.Count == 0 ? table : Lead(table, P(top[0].PlayerId), s.FindTeam(top[0].TeamId));
            })
            .ToList();

        // Single seasons: stored past seasons plus this one so far.
        var seasons = (s.Save?.LoadStats() ?? new List<PlayerSeasonStats>()).Where(x => x.Season != s.League.Season).Concat(s.Stats.Values).ToList();
        int minGames = Math.Max(1, s.League.Rules == Rules.Nba ? 41 : 20);
        RecordTable Season(string title, Func<PlayerSeasonStats, double> of, string fmt, int min)
        {
            var leaders = RecordBook.SeasonLeaders(seasons, of, min).ToList();
            var table = new RecordTable(title, leaders.Select((x, i) => new RecordRow(i + 1, x.Value.ToString(fmt),
                $"{(players.TryGetValue(x.Stats.PlayerId, out var p) ? p.Name : "Unknown")} ({Abbr(x.Stats.TeamId)})",
                SeasonText(x.Stats.Season) + (x.Stats.Season == s.League.Season && s.Phase != SessionPhase.Offseason ? " (so far)" : ""), x.Stats.TeamId == us)).ToList());
            var ours = RecordBook.SeasonLeaders(seasons.Where(x => x.TeamId == us), of, min).FirstOrDefault();
            if (ours.Stats != null) table = table with { OurBest = $"{ours.Value.ToString(fmt)} · {P(ours.Stats.PlayerId)?.Name ?? "Unknown"}, {SeasonText(ours.Stats.Season)}" };
            return leaders.Count == 0 ? table : Lead(table, P(leaders[0].Stats.PlayerId), s.FindTeam(leaders[0].Stats.TeamId));
        }
        SeasonRecords = new()
        {
            Season("Points per game", x => x.Ppg, "0.0", minGames),
            Season("Rebounds per game", x => x.Rpg, "0.0", minGames),
            Season("Assists per game", x => x.Apg, "0.0", minGames),
            Season("Points in a season", x => x.Points, "N0", 1),
            Season("Threes in a season", x => x.ThreePM, "N0", 1),
            Season("Blocks in a season", x => x.Blocks, "N0", 1),
        };

        // Run 361: the summer has already added the season to every career (LeBron gained it twice: 1,732 games for 1,677).
        var careers = s.Phase == SessionPhase.Offseason ? s.League.Careers : RecordBook.CareerWithCurrent(s.League.Careers, s.Stats);
        RecordTable Career(string title, Func<CareerTotals, double> of)
        {
            var leaders = RecordBook.CareerLeaders(careers, of).ToList();
            var table = new RecordTable(title, leaders.Select((c, i) => new RecordRow(i + 1, of(c).ToString("N0"),
                players.TryGetValue(c.PlayerId, out var p) ? p.Name + (p.TeamId is { } t ? $" ({Abbr(t)})" : s.League.Retired.Contains(p) ? " (retired)" : "") : "Unknown",
                players.TryGetValue(c.PlayerId, out var man) ? Hardwood.Core.RealWorld.RealCareers.GamesText(man.Name, c) : $"{c.Games:N0} games", players.TryGetValue(c.PlayerId, out var q) && q.TeamId == us)).ToList());
            if (leaders.Count == 0) return table;
            var ours = RecordBook.CareerLeaders(careers.Where(kv => P(kv.Key)?.TeamId == us).ToDictionary(kv => kv.Key, kv => kv.Value), of).FirstOrDefault();
            if (ours != null) table = table with { OurBest = $"{of(ours):N0} · {P(ours.PlayerId)!.Name}" };
            // The holder's club: where he plays now, or where he played most.
            var leader = P(leaders[0].PlayerId);
            var club = leader?.TeamId is { } tid ? s.FindTeam(tid)
                : leaders[0].GamesByTeam.Count > 0 ? s.FindTeam(leaders[0].GamesByTeam.MaxBy(x => x.Value).Key) : null;
            return Lead(table, leader, club);
        }
        CareerRecords = new()
        {
            Career("Career points", c => c.Points),
            Career("Career rebounds", c => c.Rebounds),
            Career("Career assists", c => c.Assists),
            Career("Career steals", c => c.Steals),
            Career("Career blocks", c => c.Blocks),
            Career("Games played", c => players.TryGetValue(c.PlayerId, out var man) && !Hardwood.Core.RealWorld.RealCareers.GamesKnown(man.Name, c) ? 0 : c.Games),   // H971 (run 578): no rank on a guess
            Career("Titles", c => c.Titles),
            Career("MVP awards", c => c.Mvps),
        };

        Milestones = ProMilestoneLines(book);
    }
}
