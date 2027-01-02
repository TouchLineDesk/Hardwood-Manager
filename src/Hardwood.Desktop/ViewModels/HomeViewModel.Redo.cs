using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 343: one block of Home's "Last 5 games" tile.</summary>
public sealed record FormBlock(string R, IBrush Bg, IBrush Fg, string Tip);

/// <summary>Run 343: one of Home's five tiles (RECORD, LAST 5 GAMES, BOARD APPROVAL RATING, TEAM CHEMISTRY, INJURIES).</summary>
public sealed record HomeTile(string Key, string Value, IBrush ValueBrush, string Sub, IBrush SubBrush, string Tip, IBrush Border, IReadOnlyList<FormBlock>? Blocks = null)
{
    public bool ShowValue => Blocks == null;
    public bool ShowBlocks => Blocks != null;
    public IReadOnlyList<FormBlock> BlockList => Blocks ?? Array.Empty<FormBlock>();
}

/// <summary>Run 343: one row of Home's "Needs you" list (Danny's Home mock-up): a tag, what it is, one button.</summary>
public sealed class NeedItem
{
    public required string Tag { get; init; }
    public required IBrush TagBg { get; init; }
    public required IBrush TagFg { get; init; }
    public required string Title { get; init; }
    public string Sub { get; init; } = "";
    public required string Button { get; init; }
    public required IBrush ButtonBg { get; init; }
    public required IBrush ButtonFg { get; init; }
    public required IBrush Border { get; init; }
    public required IBrush TitleFg { get; init; }
    public bool Done { get; init; }
    public bool Blocks { get; init; }
    public string Tip { get; init; } = "";
    public IRelayCommand? Command { get; init; }
}

/// <summary>Run 343: a bar pair in the next-game panel (us vs them).</summary>
public sealed record CompareRow(string Key, string UsValue, string ThemValue, double UsWidth, double ThemWidth, IBrush UsBrush, string Tip)
{
    public string UsAbbr { get; init; } = "";
    public string ThemAbbr { get; init; } = "";
}

/// <summary>Run 343: a headline in "Latest Headline News": click to read it in place, with a button to its page.</summary>
public sealed partial class NewsItem : ObservableObject
{
    public required string Tag { get; init; }
    public required IBrush TagBg { get; init; }
    public required IBrush TagFg { get; init; }
    public required string Text { get; init; }
    public required string Date { get; init; }
    public required string Body { get; init; }
    public required string LinkText { get; init; }
    public bool HasLink => LinkText.Length > 0;
    public required IRelayCommand Toggle { get; init; }
    public required IRelayCommand OpenLink { get; init; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Caret))] private bool _isOpen;
    public string Caret => IsOpen ? "▴" : "▾";
    public FontWeight Weight { get; init; } = FontWeight.SemiBold;
}

/// <summary>Run 343: an FM-style standings row on Home: place, zone (P / 3P / R, UP / DOWN), crest, record and averages.</summary>
public sealed class HomeStandRow
{
    public int Pos { get; init; }
    public string Inf { get; init; } = "";
    public required IBrush Edge { get; init; }
    public required IBrush Tint { get; init; }
    public required Team Team { get; init; }
    public required string Name { get; init; }
    public int W { get; init; }
    public int L { get; init; }
    public string Pct { get; init; } = "";
    public string GB { get; init; } = "";
    public string PF { get; init; } = "";
    public string PA { get; init; } = "";
    public string Diff { get; init; } = "";
    public required IBrush DiffBrush { get; init; }
    public FontWeight Weight { get; init; } = FontWeight.SemiBold;
    public required IBrush NameBrush { get; init; }
    public string ZoneTip { get; init; } = "";
}

/// <summary>Run 343: one of the standings toggle's two buttons.</summary>
public sealed record StandMode(string Key, string Label, IBrush Bg, IBrush Fg, IRelayCommand Pick);

/// <summary>Run 343: a legend entry under Home's standings.</summary>
public sealed record LegendItem(string Code, IBrush Brush, string Text);

public sealed partial class HomeViewModel
{
    // ---- palette (the mock-up's; red/green always paired with a letter or a word, H344)
    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    public static readonly IBrush Red = B("#EF4444"), Amber = B("#F59E0B"), Blue = B("#60A5FA"), Green = B("#22C55E");
    public static readonly IBrush SoftRed = B("#F3A0A0"), SoftGreen = B("#7FDCA0"), SoftAmber = B("#F0C56A"), Ink = B("#E8EBF0"), Muted2 = B("#9AA3B2");
    private static readonly IBrush DarkInk = B("#06210F"), White = B("#FFFFFF"), PanelLine = B("#262C38"), ChipBg = B("#222834"), Gold = B("#C9A24A"), GoldInk = B("#14110A");
    private static readonly IBrush RedBorder = B("#7A3030"), AmberBorder = B("#5A4520"), InfoBorder = B("#2C3340");
    private static readonly IBrush InfoTagBg = B("#2B3A55"), InfoTagFg = B("#CFE0FF"), DoneTagBg = B("#1E3A2A"), AmberInk = B("#1F1400");
    private static readonly IBrush TintGreen = B("#16281D"), TintBlue = B("#16213A"), TintRed = B("#2C1717"), TintMine = B("#26303F"), NoTint = B("#1B2029"), MineName = B("#E2C172");

    public const string Greeting = "Good morning, coach";
    [ObservableProperty] private string _homeHeadline = "";
    [ObservableProperty] private IBrush _homeHeadlineBrush = Brushes.Gray;
    public ObservableCollection<HomeTile> Tiles { get; } = new();
    public ObservableCollection<FormBlock> Last5 { get; } = new();
    [ObservableProperty] private string _last5Sub = "";
    [ObservableProperty] private IBrush _last5SubBrush = Brushes.Gray;
    [ObservableProperty] private string _last5Tip = "";
    public ObservableCollection<NeedItem> Needs { get; } = new();
    [ObservableProperty] private string _needsOpenText = "";
    [ObservableProperty] private bool _showNext;
    [ObservableProperty] private string _nextTitle = "";
    [ObservableProperty] private string _winChanceText = "";
    [ObservableProperty] private IBrush _winChanceBrush = Brushes.Gray;
    [ObservableProperty] private string _usAbbr = "";
    [ObservableProperty] private string _themAbbr = "";
    public ObservableCollection<CompareRow> Compare { get; } = new();
    [ObservableProperty] private string _likelyText = "";
    [ObservableProperty] private string _nextTip = "";
    public ObservableCollection<NewsItem> Headlines { get; } = new();
    /// <summary>H523 (run 383): the news card's line when it has no headline (a champion's summer Home had an empty card).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasNewsEmpty))] private string _newsEmpty = "";
    public bool HasNewsEmpty => NewsEmpty.Length > 0;
    public ObservableCollection<HomeStandRow> Stand { get; } = new();
    public ObservableCollection<StandMode> StandModes { get; } = new();
    public ObservableCollection<LegendItem> Legend { get; } = new();
    [ObservableProperty] private string _standCaption = "";
    /// <summary>Run 476 (L3; K8): the promotion race in one line above the table, once 20 or fewer league games are left.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasRace))] private string _raceLine = "";
    public bool HasRace => RaceLine.Length > 0;
    [ObservableProperty] private string _standMode = "div";
    partial void OnStandModeChanged(string value) { if (Session is { } s && s.Employed) BuildStandings(s); }
    private bool _open;

    /// <summary>The tasks shown today, so one handled since shows as "Done ✓" until the day changes (as drawn).</summary>
    private readonly Dictionary<string, (string title, string tag)> _shownToday = new();
    private DateOnly _shownOn;

    private void RefreshRedo(GameSession s)
    {
        Tiles.Clear(); Last5.Clear(); Needs.Clear(); Compare.Clear(); Headlines.Clear(); Stand.Clear(); StandModes.Clear(); Legend.Clear();
        BuildNews(s);
        RefreshStep(s);
        if (!s.Employed)
        {
            HomeHeadline = Subline; HomeHeadlineBrush = Muted2; ShowNext = false; StandCaption = ""; RaceLine = "";
            return;
        }
        BuildNeeds(s);
        _open = TableOpen(s);   // review (run 382): once per refresh
        BuildTiles(s);
        BuildNext(s);
        BuildStandings(s);
    }

    // ---------------------------------------------------------------- the five tiles

    private void BuildTiles(GameSession s)
    {
        var team = s.HumanTeam; var rec = s.MyRecord;
        // RECORD: the record, and where it puts you in the zone's colour.
        var (place, zone) = MyZone(s);
        string where = rec.Games == 0 ? (s.InCollege ? "Season opens soon" : "Season hasn't started")
            : s.InCollege ? CollegePlace(s) : $"{Ordinal(place.rank)} in {place.where}" + (zone.word.Length > 0 ? $" · {ZoneOrTitle(s, zone.word, _open)}" : "");
        // H1051 (bug run B10): while your nation's tournament holds the summer, these two tiles are the nation's; the club's season is over.
        bool nation = s.InSummerTournament;
        var summer = nation ? s.MySummerGames() : Array.Empty<Hardwood.Core.Season.MyGame>();
        if (nation)
            Tiles.Add(new HomeTile($"{s.NationalJobState.Code} RECORD", $"{summer.Count(g => g.Played && g.Won)}-{summer.Count(g => g.Played && !g.Won)}", Ink,
                summer.FirstOrDefault(g => !g.Played) is { } to ? $"Next: v {to.Opponent.FullName}, {to.Date:MMM d}" : "No game left", Muted2,
                $"{s.NationalJobState.Name} at the {s.SummerTournamentTitle}. {team.TheFullNameCap}'{(team.TheFullName.EndsWith('s') ? "" : "s")} season: {rec.Wins}-{rec.Losses}", PanelLine));
        else
        Tiles.Add(new HomeTile("RECORD", $"{rec.Wins}-{rec.Losses}", Ink, where, zone.brush ?? Muted2, Subline, PanelLine));

        // LAST 5 GAMES: green W / red L blocks, oldest first.
        var played = (nation ? summer : s.MyGames()).Where(g => g.Played).ToList();
        var last = played.TakeLast(5).ToList();
        foreach (var g in last)
            Last5.Add(new FormBlock(g.Won ? "W" : "L", g.Won ? Green : Red, g.Won ? DarkInk : White,
                $"{g.Date:MMM d} · {g.At} {g.Opponent.Abbreviation} · {g.Us}-{g.Them}"));
        int lw = last.Count(g => g.Won), ll = last.Count - lw;
        int streak = 0; bool? kind = null;
        for (int i = played.Count - 1; i >= 0; i--) { if (kind == null) kind = played[i].Won; if (played[i].Won != kind) break; streak++; }
        Last5Sub = last.Count == 0 ? "No games yet" : $"{lw}-{ll}" + (streak >= 2 ? $" · {(kind == true ? "won" : "lost")} the last {streak}" : "");
        Last5SubBrush = last.Count == 0 ? Muted2 : lw > ll ? SoftGreen : lw < ll ? SoftRed : Ink;
        Last5Tip = nation ? $"{s.NationalJobState.Name}'s last five games at the {s.SummerTournamentTitle}, oldest on the left" : "Your last five games in every competition, oldest on the left";
        // H937 (run 576): the Standings' last five is the league's own; say so here when a cup tie or a playoff game is among these.
        if (!nation && !s.InCollege && played.Skip(Math.Max(0, played.Count - Math.Max(5, streak))).Any(g => g.Group != Hardwood.Core.Season.ScheduleFilter.Regular)) Last5Sub += " · all games";
        Tiles.Add(new HomeTile("LAST 5 GAMES", "", Ink, Last5Sub, Last5SubBrush, Last5Tip, PanelLine, Last5.ToList()));

        // BOARD APPROVAL RATING (Danny's name for the board's confidence).
        double conf = s.Job.Confidence;
        var (mood, colour) = BoardViewModel.MoodNow(s);   // H608 (run 444): the top bar's rule, one word
        var e = s.Job.Current;
        // H446 (run 371): a finished season has no pace.
        string pace = e != null && !s.InCollege && s.HiredForNextSeason ? $" · next season's target {e.TargetWins}"   // H834 (run 550)
            : s.PromotionStillOn != null && s.GoalBeforePromotion == null ? " · the promotion playoff decides it"   // H850 (run 554)
            : s.PlayoffsMeetGoal ? $" · {char.ToLowerInvariant(s.PlayoffsPlace[0])}{s.PlayoffsPlace[1..]}: goal met"   // H845 (run 552)
            : e != null && rec.Games > 0 && !s.InCollege && rec.Games >= s.ContextOf(team).SeasonGames ? $" · {rec.Wins} wins (target {e.TargetWins})"
            : e != null && s.MyJudgedRecord is { Own: true } my && !s.InCollege ? $" · {my.Wins}-{my.Losses} under you (target {e.TargetWins})"   // H265 (run 375)
            // H859 (run 554): "on pace for 82" after one win.
            : e != null && rec.Games >= 5 && !s.InCollege ? $" · on pace for {(double)rec.Wins / rec.Games * s.ContextOf(team).SeasonGames:0} (target {e.TargetWins})"
            : e != null && !s.InCollege ? $" · target {e.TargetWins} wins" : "";
        Tiles.Add(new HomeTile(s.InCollege ? "AD APPROVAL RATING" : "BOARD APPROVAL RATING", $"{conf:0}", B(colour), mood + pace, B(colour),
            s.InCollege ? "Your athletic director's confidence in you, out of 100. The Program page has the goal." : "The owner's confidence in you, out of 100. The Board page has the goal and the verdicts.", PanelLine));

        // TEAM CHEMISTRY.
        int unhappy = team.Roster.Count(p => MoodRow.Band(p.Morale) == 0 && !s.CollegeCareerOver(p))   /* H425 (run 373): the Squad page's count */;
        string chemWord = team.Chemistry >= 75 ? "Excellent" : team.Chemistry >= 62 ? "Good" : team.Chemistry >= 48 ? "Average" : "Poor";
        var chemBrush = team.Chemistry >= 62 ? SoftGreen : team.Chemistry >= 48 ? SoftAmber : SoftRed;
        // H141 (run 382): "everyone content" ran past the tile at 1280/130%.
        Tiles.Add(new HomeTile("TEAM CHEMISTRY", $"{team.Chemistry:0}", chemBrush,
            chemWord + (unhappy == 0 ? " · all content" : $" · {unhappy} unhappy"), unhappy == 0 ? chemBrush : SoftAmber,
            string.Join("\n", Pulse.Select(p => p.Detail.Length > 0 ? $"{p.Title}: {p.Detail}" : p.Title)), PanelLine));

        // INJURIES: how many, whether starters, and when they're back.
        var hurt = team.Roster.Where(p => p.IsHurt(s.Today)).OrderBy(p => p.Injury!.ReturnDate).ToList();
        var starters = team.DepthChart?.Starters.ToHashSet() ?? new HashSet<int>();
        int hurtStarters = hurt.Count(p => starters.Contains(p.Id));
        string injSub = hurt.Count == 0 ? "Everyone fit"
            : (hurtStarters == hurt.Count && hurt.Count > 1 ? "both starters · " : hurtStarters > 0 ? $"{hurtStarters} starter{(hurtStarters == 1 ? "" : "s")} · " : "")
              + "back " + (hurt.Count > 2 ? "from " + hurt[0].Injury!.BackOn(s.Today)   // H1014 (run B2): "back Jan 2 and Jan 27 …" was cut
                  : string.Join(" and ", hurt.Select(p => p.Injury!.BackOn(s.Today))));
        if (hurt.Count == 2 && hurtStarters is > 0 and < 2) injSub = injSub.Replace("both starters · ", "");
        bool injBlock = hurt.Count > 0 && SquadRules.InjuredInRotation(s) != null;   // H447 (run 371): only an injury that holds the game
        Tiles.Add(new HomeTile("INJURIES", $"{hurt.Count}", hurt.Count == 0 ? SoftGreen : SoftRed, injSub, hurt.Count == 0 ? SoftGreen : SoftRed,
            string.Join("\n", Injuries.Select(p => p.Detail.Length > 0 ? $"{p.Title}: {p.Detail}" : p.Title)), injBlock ? RedBorder : PanelLine));
    }

    /// <summary>H526 (run 383): once the season's titles are in, a champion's tile names the title, not the zone that led to it
    /// ("1st in the Gulf division · NBA champions", not "· playoffs"). A relegation or promotion word still wins.</summary>
    public static string ZoneOrTitle(GameSession s, string word, bool open) =>
        !open && s.Job.Current?.Achieved == Hardwood.Core.Jobs.SeasonGoal.Title && s.SeasonHonours() is [var title, ..]
        && word is "playoffs" or "third-place tournament" or "play-in" ? title : word;

    /// <summary>H472 (run B2): your place and the table it is in, by the rule Home's RECORD tile and table use: your division in the NBA and the
    /// lower tiers ("2nd", "National Road division"), the league elsewhere.</summary>
    public static (int Rank, string Table) PlaceNow(GameSession s)
    {
        var mine = Rows(s, "div").FirstOrDefault(r => r.team == s.HumanTeam);
        return mine.team == null ? (s.MyRank, s.MyTableName) : (mine.pos, mine.group.Length > 0 ? mine.group : s.MyTableName);
    }

    private static string CollegePlace(GameSession s)
    {
        var cr = s.MyStandings[s.HumanTeam];
        return cr.Games > 0 ? $"{Ordinal(s.MyRank)} in the {s.MyConference!.Short} ({cr.Wins}-{cr.Losses})" : "Conference play starts in January";
    }

    /// <summary>Your place and its zone, as the standings table colours it.</summary>
    private ((int rank, string where) place, (string word, IBrush? brush) zone) MyZone(GameSession s)
    {
        var rows = Rows(s, "div");
        var mine = rows.FirstOrDefault(r => r.team == s.HumanTeam);
        if (mine.team == null) return ((s.MyRank, $"the {s.MyTableName}"), ("", null));
        var (inf, brush, word, _) = ZoneLook(mine.zone, s, mine.team, _open);
        return ((mine.pos, mine.group.Length > 0 ? $"the {mine.group}" : $"the {s.MyTableName}"), (word, brush));
    }

    // ---------------------------------------------------------------- Needs you

    private void BuildNeeds(GameSession s)
    {
        if (_shownOn != s.Today) { _shownToday.Clear(); _shownOn = s.Today; }
        var now = new List<NeedItem>();
        var seen = new HashSet<string>();
        // 1. Questions (Danny's Inbox rule): they block the game until answered.
        foreach (var q in InboxRules.Questions(s))
        {
            bool today = InboxRules.DueToday(s, q);
            string key = $"q-{q.Id}";
            seen.Add(key);
            _shownToday[key] = (q.Title, today ? "URGENT" : "SOON");
            now.Add(Need(today ? "URGENT" : "SOON", q.Title, today ? "Answer today: the game waits for you" : "Answer before the game moves on", "Answer",
                new RelayCommand(() => Shell.OpenQuestion(q.MessageId)), blocks: true,
                tip: "A question waits for your answer: Continue, Sim week and Next game stay locked until you answer it in the Inbox."));
        }
        // Run 366: a call-up that's due holds the game too.
        bool callUp = s.CallUpStopDue;
        if (callUp)
        {
            seen.Add("callup");
            string title = $"Pick {s.NationalJobState.Name}'s twelve";
            _shownToday["callup"] = (title, "URGENT");
            now.Add(Need("URGENT", title, $"Due now for {s.MyCallUp!.Event}: the game waits for you", "Pick twelve", new RelayCommand(() => Shell.HoldForCallUp()), blocks: true,
                tip: "Continue, Sim week and Next game stay locked until your nation's twelve is confirmed."));
        }
        // 2. The assistant's list (minus its first-steps tour and the questions, which are above).
        var progress = AppSettings.Current.GuideProgress;
        var all = Hardwood.Core.Guide.Assistant.OneMoodCard(Hardwood.Core.Guide.Assistant.Tasks(s, Hardwood.Core.Guide.GuideStage.Experienced, progress), t => !progress.Dismissed.Contains(t.Key))
            .Where(t => t.Priority < 50 && !t.Key.StartsWith("decision-") && !(callUp && t.Key.StartsWith("callup-")) && !progress.Dismissed.Contains(t.Key))
            .Where(t => !t.Key.StartsWith("fund-", StringComparison.Ordinal) || !Hardwood.Core.Guide.Assistant.ReminderQuiet(s, t, progress))   // run 603
            .Where(t => NextStep == null || !Hardwood.Core.Guide.Assistant.OfStep(t, NextStep)).OrderBy(t => t.Priority).ToList();
        foreach (var t in all.Skip(5)) seen.Add(t.Key);   // review (run 343): pushed out of the top five is not "Done"
        foreach (var t in all.Take(5))
        {
            string tag = t.Tag;   // H388: unread mail is INFO; the assistant's card says the same word
            seen.Add(t.Key);
            _shownToday[t.Key] = (t.Title, tag);
            var page = t.Page;
            now.Add(Need(tag, t.Title, FirstSentence(t.Detail), t.Button.Length > 0 ? t.Button : ButtonFor(page, t.Key),
                new RelayCommand(() => { if (t.About is { } man) Shell.OpenTalk(man); else if (Hardwood.Core.Guide.Assistant.OpensChoice(t)) Shell.OpenChoice(Hardwood.Core.Guide.Assistant.IsLoanAsk(t)); else if (page != null) Shell.Navigate(page); }), blocks: false, tip: t.Detail));
        }
        // 3. Handled since this morning: a green Done until the day changes.
        // H658 (run 486): unread mail's key carries the newest message's id, so each new message left a "DONE · N unread messages"
        // row behind. Mail is done only when no mail row is open, and then once (the latest).
        bool mailOpen = seen.Any(k => k.StartsWith("inbox-", StringComparison.Ordinal));
        string? lastMail = _shownToday.Keys.LastOrDefault(k => k.StartsWith("inbox-", StringComparison.Ordinal) && !seen.Contains(k));
        foreach (var put in _shownToday.Keys.Where(progress.Dismissed.Contains).ToList()) _shownToday.Remove(put);   // H1057 (bug run B10): put away isn't done
        foreach (var (key, (title, _)) in _shownToday.Where(kv => !seen.Contains(kv.Key) && (!kv.Key.StartsWith("inbox-", StringComparison.Ordinal) || !mailOpen && kv.Key == lastMail)).ToList())
            now.Add(new NeedItem
            {
                Tag = "DONE", TagBg = DoneTagBg, TagFg = SoftGreen, Title = title, Button = "Done ✓", ButtonBg = B("#1D222C"), ButtonFg = SoftGreen,
                Border = InfoBorder, TitleFg = Muted2, Done = true, Tip = "Handled today",
            });
        foreach (var n in now) Needs.Add(n);
        int open = now.Count(n => !n.Done);
        int questions = now.Count(n => n.Blocks) - (callUp ? 1 : 0);
        NeedsOpenText = open == 0 ? "all done" : $"{open} open";
        bool urgent = now.Any(n => n.Blocks && n.Tag == "URGENT");
        HomeHeadline = questions > 0 ? $"Answer {questions} question{(questions == 1 ? "" : "s")} before the game moves on."
            : callUp ? $"Pick {s.NationalJobState.Name}'s twelve before the game moves on."
            : now.Any(n => !n.Done && n.Tag == "URGENT") ? $"{FirstWord(now.First(n => !n.Done && n.Tag == "URGENT").Title)}: sort it before the next game."
            : open > 0 ? Hardwood.Core.Guide.Assistant.EasyLine(s) : s.SeasonStartHold() != null ? "The new season waits for your roster." : "All clear. Ready to play on.";
        var hurtIn = questions == 0 ? SquadRules.InjuredInRotation(s) : null;   // run 374 review: it holds the game too
        if (hurtIn != null) HomeHeadline = $"Take {hurtIn.LastName} out of your rotation before the game moves on"
            + (hurtIn.Injury is { } hin && hin.IsOut(s.Today) ? $": he's hurt until {hin.BackOn(s.Today)}." : ".");   // H686 (run 512): the reason
        HomeHeadlineBrush = questions > 0 || callUp || hurtIn != null ? (urgent ? SoftRed : SoftAmber) : now.Any(n => !n.Done && n.Tag == "URGENT") || open > 0 && Hardwood.Core.Guide.Assistant.Worry(s) != null ? SoftAmber : SoftGreen;
        if (questions == 0 && !callUp && hurtIn == null && open > 0 && now.Any(n => !n.Done && n.Tag == "URGENT")) HomeHeadline = "Ready to play on, but one thing is urgent.";
        // H690 (run 556): the assistant's own headline for a star out of the playoffs or a promotion playoff, not "when you have time".
        else if (questions == 0 && !callUp && hurtIn == null && Hardwood.Core.Guide.Assistant.GameNews(s, all) is { } news) { HomeHeadline = news; HomeHeadlineBrush = SoftAmber; }
        // Run 598: a first month's step is the one thing to do; a worry or an urgent line above still speaks first.
        if (NextStep != null && hurtIn == null && HomeHeadlineBrush == SoftGreen) HomeHeadline = "Your next step is below.";
        if (Needs.Count == 0) Needs.Add(Clear());
    }

    /// <summary>The one row when nothing is open, in the button's own words (H654, run B4).</summary>
    private NeedItem Clear() => new()
    {
        Tag = "CLEAR", TagBg = DoneTagBg, TagFg = SoftGreen, Title = NextStep != null ? "Nothing else needs you" : Shell.PlayOnLine.Length > 0 ? "Nothing needs you" : "The game waits for you", Sub = Shell.PlayOnLine.Length > 0 ? Shell.PlayOnLine : Shell.HeldLine,
        Button = Shell.ContinueText == MainViewModel.OpenGameText ? MainViewModel.OpenGameText : "Continue", ButtonBg = NextStep != null ? ChipBg : Gold, ButtonFg = NextStep != null ? Ink : GoldInk, Border = InfoBorder, TitleFg = Ink, Command = Shell.ContinueCommand, Tip = "Play on",
    };
    public void SayClear() { if (Needs.Count == 1 && Needs[0].Tag == "CLEAR") Needs[0] = Clear(); }

    private static string FirstWord(string title) => title.Length > 48 ? title[..48].TrimEnd() + "…" : title;

    private NeedItem Need(string tag, string title, string sub, string button, IRelayCommand cmd, bool blocks, string tip)
    {
        var (tagBg, tagFg, border, btnBg, btnFg) = tag switch
        {
            "URGENT" => (Red, White, RedBorder, Gold, GoldInk),
            "SOON" => (Amber, AmberInk, AmberBorder, ChipBg, Ink),
            _ => (InfoTagBg, InfoTagFg, InfoBorder, ChipBg, Ink),
        };
        return new NeedItem { Tag = tag, TagBg = tagBg, TagFg = tagFg, Title = title, Sub = sub, Button = button, ButtonBg = btnBg, ButtonFg = btnFg,
            Border = border, TitleFg = Ink, Blocks = blocks, Tip = tip, Command = cmd };
    }

    public static string FirstSentence(string text)
    {
        // H856 (run 554): "A.J. Green" and "Kelly Oubre Jr. is hurt" don't end a sentence.
        int i = text.IndexOf(". ", StringComparison.Ordinal);
        while (i > 0 && (char.IsUpper(text[i - 1]) && (i == 1 || !char.IsLetter(text[i - 2])) || text[..i].EndsWith(" Jr", StringComparison.Ordinal) || text[..i].EndsWith(" Sr", StringComparison.Ordinal)))
            i = text.IndexOf(". ", i + 1, StringComparison.Ordinal);
        return i > 0 && i < 140 ? text[..(i + 1)] : text.Length > 140 ? text[..137] + "…" : text;
    }

    /// <summary>The button's verb from the page it opens (the mock-up's "Fix rotation", "Review plan", "Talk to him").</summary>
    public static string ButtonFor(string? page, string key) => page switch
    {
        "Rotation" => key.StartsWith("hurt") || key.StartsWith("back-") || key.StartsWith("inelig") ? "Fix rotation" : "Rotation",
        "Tactics" => "Review plan",
        "Squad" => key.StartsWith("room-", StringComparison.Ordinal) ? "Squad" : "Talk to him",   // H916 (run 564): five unhappy men aren't "him"
        "Inbox" => "Read",
        "Transactions" => "Transactions",
        "Board" => "Board",
        "Staff & Training" => "Staff",
        "College" => "Recruiting",
        "Offseason" => "Summer",
        "International" => "Pick twelve",
        "Roster" => "Roster",
        null => "OK",
        _ => page,
    };

    // ---------------------------------------------------------------- the next game

    private void BuildNext(GameSession s)
    {
        // K54 (bug run B11): an NBA playoff game comes from its series, so the card was missing for the whole playoffs.
        var next = s.NextClubGame;
        ShowNext = next != null;
        if (next == null) { NextTitle = ""; return; }
        var team = s.HumanTeam; var opp = next.Opponent;
        NextTitle = $"Next: {(next.Neutral ? "v" : next.Home ? "vs" : "at")} {Hardwood.Core.College.CollegeWorld.WithRank(next.OpponentRank, opp.FullName)} · {next.Date:ddd MMM d}"
                    + (next.Neutral ? " · neutral" : next.Home ? " · home" : " · away");
        // Win chance: the studio desk's line (K43), from both sides' strength on the day.
        double mine = WinChance(s, next);
        WinChanceText = $"Win chance {mine * 100:0}%";
        WinChanceBrush = mine >= 0.55 ? SoftGreen : mine <= 0.45 ? SoftRed : SoftAmber;
        UsAbbr = team.Abbreviation; ThemAbbr = opp.Abbreviation;
        var ur = s.MyRecord; var or = s.RecordOf(opp);
        double uo = ur.Games > 0 ? (double)ur.PointsFor / ur.Games : 0, to = or.Games > 0 ? (double)or.PointsFor / or.Games : 0;
        double ud = ur.Games > 0 ? (double)ur.PointsAgainst / ur.Games : 0, td = or.Games > 0 ? (double)or.PointsAgainst / or.Games : 0;
        double scale(double v, double lo, double hi) => Math.Clamp((v - lo) / Math.Max(1, hi - lo), 0.06, 1);
        double lo = Math.Min(Math.Min(uo, to), Math.Min(ud, td)) - 12, hi = Math.Max(Math.Max(uo, to), Math.Max(ud, td)) + 4;
        if (ur.Games > 0 && or.Games > 0)
        {
            Compare.Add(new CompareRow("OFFENCE (pts a game)", $"{uo:0.0}", $"{to:0.0}", scale(uo, lo, hi), scale(to, lo, hi), uo >= to ? Green : Ink, "Points scored per game this season") { UsAbbr = team.Abbreviation, ThemAbbr = opp.Abbreviation });
            // Defence: fewer allowed is better, so the bar is longer the fewer you allow.
            Compare.Add(new CompareRow("DEFENCE (allowed a game)", $"{ud:0.0}", $"{td:0.0}", scale(hi + lo - ud, lo, hi), scale(hi + lo - td, lo, hi), ud <= td ? Green : Ink, "Points allowed per game: a longer bar is a better defence") { UsAbbr = team.Abbreviation, ThemAbbr = opp.Abbreviation });
        }
        var uf = RecentForm(s, team, 5); var tf = RecentForm(s, opp, 5);
        if (uf.Count > 0 || tf.Count > 0)
            Compare.Add(new CompareRow("FORM (last 5)", uf.Count == 0 ? "-" : $"{uf.Count(x => x)}-{uf.Count(x => !x)}", tf.Count == 0 ? "-" : $"{tf.Count(x => x)}-{tf.Count(x => !x)}",
                uf.Count == 0 ? 0.06 : Math.Max(0.06, uf.Count(x => x) / 5.0), tf.Count == 0 ? 0.06 : Math.Max(0.06, tf.Count(x => x) / 5.0),
                uf.Count(x => x) >= tf.Count(x => x) ? Green : Ink, "Wins in each side's last five games") { UsAbbr = team.Abbreviation, ThemAbbr = opp.Abbreviation });
        var read = s.ReadOpponent(team, opp, next.Date);   // K111 (run 580): the Pre-game page's read, its man too
        var (sys, scheme) = (read.System, read.Scheme);
        var star = CoachAi.ScoutingReport(team, opp, next.Date, s.InCollege, read);
        // H991 (run B2): the text engine can end a line between "(1" and "6.2", so the average isn't in brackets.
        string watch = read.Scorer is { } p ? $" Watch: {p.Name}{(read.Ppg is { } v ? $", {v:0.0} a game" : "")}." : "";
        LikelyText = $"They'll likely run {Systems.Name(sys)} on offence and {Systems.Name(scheme).ToLowerInvariant()} on defence.{watch}";
        NextTip = string.Join("\n", new[] { NextDetail, CourtLine, StyleLine, star }.Where(x => !string.IsNullOrEmpty(x)));
    }

    /// <summary>Your chance in a game to come: the studio desk's line, with no home edge on a neutral court (Home's next-game
    /// card and the Pre-game page read this one rule, run 353).</summary>
    public static double WinChance(GameSession s, MyGame next)
    {
        var (margin, sd) = s.TipLine(next.Home ? s.HumanTeam : next.Opponent, next.Home ? next.Opponent : s.HumanTeam, next.Date, next.Neutral);
        double homeChance = StudioShow.Chance(margin, sd);
        return next.Home ? homeChance : 1 - homeChance;
    }

    /// <summary>A club's last <paramref name="n"/> results (true = won), oldest first, from whichever book holds its games.</summary>
    public static List<bool> RecentForm(GameSession s, Team t, int n) => PlayedGames(s, t).TakeLast(n).Select(g => g.Won).ToList();

    /// <summary>A club's played games this season in every competition the game keeps, oldest first (run 353: an opponent's
    /// playoff, cup and continental games count like yours, so both form rows cover the same stretch).</summary>
    public static List<(DateOnly Date, bool Won)> PlayedGames(GameSession s, Team t)
    {
        if (t == s.HumanTeam) return s.MyGames().Where(g => g.Played).Select(g => (g.Date, g.Won)).ToList();
        var list = new List<(DateOnly Date, bool Won)>();
        if (s.InCollege && s.World.College is { } cw)
            list.AddRange(cw.Season.Games.Where(g => g.Played && (g.HomeId == t.Id || g.AwayId == t.Id)).Select(g => (g.Date, g.WinnerId == t.Id)));
        else
        {
            list.AddRange(s.Schedule.Where(g => (g.Home == t || g.Away == t) && s.Results.ContainsKey(g.Index)).Select(g => (g.Date, s.Results[g.Index].Winner.Team == t)));
            list.AddRange(s.PlayoffSeries.Where(x => x.Higher == t || x.Lower == t).SelectMany(x => x.Games).Where(g => g.Date != null).Select(g => (g.Date!.Value, g.Winner.Team == t)));
            list.AddRange(s.World.Playing.SelectMany(c => c.Season.Fixtures).Where(f => f.Played && (f.HomeId == t.Id || f.AwayId == t.Id)).Select(f => (f.Date, f.WinnerId == t.Id)));
            if (s.Cup is { } cup) list.AddRange(cup.Ties.Where(x => x.Played && (x.HomeId == t.Id || x.AwayId == t.Id)).Select(x => (x.Date, x.WinnerId == t.Id)));
        }
        return list.OrderBy(g => g.Date).ToList();
    }

    // ---------------------------------------------------------------- Latest Headline News

    private NewsItem? FansRow(GameSession s)
    {
        if (s.MyFanMood() is not { } mood) return null;
        int run = s.MySellOutStreak();
        bool up = GameSession.FirstSeasonUp(s.HumanTeam) && s.FanNights().Count <= 5;
        string? text = mood < Hardwood.Core.Season.FanCulture.TurnLine ? $"Fans: turning on you (mood {mood:0}). Empty seats at home; a run of wins brings them back."
            : run >= 5 ? $"Fans: {run} sell-outs in a row at home (mood {mood:0})."
            : up ? $"Fans: the city has fallen for {s.HumanTeam.TheFullName} in their first season up (mood {mood:0})."
            : null;
        if (text == null) return null;
        NewsItem? f = null;
        var fav = s.FanFavourite(s.HumanTeam);
        f = new NewsItem
        {
            Tag = "FANS", TagBg = InfoTagBg, TagFg = InfoTagFg, Text = text, Date = s.Today.ToString("MMM d"),
            Body = $"The fans' mood: {Hardwood.Core.Season.FanCulture.Word(mood)} ({mood:0} of 100). Their mood fills the arena on league nights; the Board page has it beside the fan base."
                + (fav != null ? $" The crowd's favourite: {fav.Name}." : ""),
            LinkText = "", Weight = FontWeight.Normal,
            Toggle = new RelayCommand(() =>
            {
                bool open = !f!.IsOpen;
                foreach (var h in Headlines) h.IsOpen = false;
                f.IsOpen = open;
            }),
            OpenLink = new RelayCommand(() => { }),
        };
        return f;
    }

    /// <summary>K103 (run 562): a headline read from the season itself, not from a message: click to read it, with a button to its page.</summary>
    private NewsItem SeasonRow(GameSession s, string tag, string text, string body, string link, string page)
    {
        NewsItem? n = null;
        return n = new NewsItem
        {
            Tag = tag, TagBg = InfoTagBg, TagFg = InfoTagFg, Text = text, Date = s.Today.ToString("MMM d"), Body = body, LinkText = link, Weight = FontWeight.SemiBold,
            Toggle = new RelayCommand(() =>
            {
                bool open = !n!.IsOpen;
                foreach (var h in Headlines) h.IsOpen = false;
                n.IsOpen = open;
            }),
            OpenLink = new RelayCommand(() => Shell.Navigate(page)),
        };
    }

    private void BuildNews(GameSession s)
    {
        // Run 454 (milestones on the night): your players in reach of a big career step in the next game, first.
        if (s.MilestoneWatch() is { } watch)
        {
            NewsItem? w = null;
            var g = watch.Game;
            string next = $"Next: {(g.Home ? "v" : "at")} {g.Opponent.FullName}, {g.Date:ddd, MMM d}.";
            w = new NewsItem
            {
                Tag = "WATCH", TagBg = InfoTagBg, TagFg = InfoTagFg,
                Text = "Milestone watch: " + Hardwood.Core.Season.CareerWatch.WatchLine(watch.Marks[0]) + (watch.Marks.Count > 1 ? $" (+{watch.Marks.Count - 1})" : ""),
                Date = g.Date.ToString("MMM d"),
                Body = string.Join("\n", watch.Marks.Select(Hardwood.Core.Season.CareerWatch.WatchLine)) + "\n\n" + next
                    + " Watch the game to see it happen: the call comes when he passes it.",
                LinkText = "Milestone chase", Weight = FontWeight.SemiBold,
                Toggle = new RelayCommand(() =>
                {
                    bool open = !w!.IsOpen;
                    foreach (var h in Headlines) h.IsOpen = false;
                    w.IsOpen = open;
                }),
                OpenLink = new RelayCommand(() => Shell.Navigate(MainViewModel.MilestonesPage)),
            };
            Headlines.Add(w);
        }
        // Fan culture (run 455): the stands, when they have something to say (turning, a run of sell-outs, a promoted club's honeymoon).
        // K103 (run 562): the league side's run (or its end), and where the continental season stands, before the sell-outs.
        if (s.LeagueRunNews() is { } runs) Headlines.Add(SeasonRow(s, "RUN", runs.Text, runs.Body, "Schedule", "Schedule & Results"));
        if (s.ContinentalNews() is { } euro) Headlines.Add(SeasonRow(s, s.MyContinental()!.Short, euro, "Your place and the places that go on. The whole table is on Standings.", "Standings", "Standings"));
        if (FansRow(s) is { } fans) Headlines.Add(fans);
        foreach (var m in s.Inbox.Where(m => !InboxRules.IsQuestion(s, m)).Take(Math.Max(3, 6 - Headlines.Count)))   // review: six rows with the watch
        {
            NewsItem? item = null;
            var (tag, bg, fg) = InboxRules.Tag(m);
            var (link, page) = InboxRules.Link(s, m);
            item = new NewsItem
            {
                Tag = tag, TagBg = bg, TagFg = fg, Text = m.Title, Date = m.Date.ToString("MMM d"), Body = m.Body,
                LinkText = link, Weight = m.Read ? FontWeight.Normal : FontWeight.SemiBold,
                Toggle = new RelayCommand(() =>
                {
                    bool open = !item!.IsOpen;
                    foreach (var h in Headlines) h.IsOpen = false;
                    item.IsOpen = open;
                    if (open && !m.Read) { m.Read = true; Shell.RefreshHeader(); }
                }),
                OpenLink = new RelayCommand(() => { if (page != null) Shell.Navigate(page); }),
            };
            Headlines.Add(item);
        }
        NewsEmpty = Headlines.Count > 0 ? "" : s.Inbox.Any(m => InboxRules.IsQuestion(s, m))
            ? "No new stories. What's waiting on you is under Needs you."
            : "No stories yet. They arrive as the season moves.";
    }

    // ---------------------------------------------------------------- Standings

    private record struct Row(int pos, Team team, string name, int w, int l, double pf, double pa, int games, string zone, string group);

    private void BuildStandings(GameSession s)
    {
        Stand.Clear(); StandModes.Clear(); Legend.Clear();
        var rows = Rows(s, StandMode);
        bool open = _open;
        var lead = rows.FirstOrDefault();
        foreach (var r in rows)
        {
            var (inf, edge, word, tint) = ZoneLook(r.zone, s, r.team, open);
            bool me = r.team == s.HumanTeam;
            double gb = ((lead.w - r.w) + (r.l - lead.l)) / 2.0;
            double diff = r.games > 0 ? (r.pf - r.pa) / r.games : 0;
            Stand.Add(new HomeStandRow
            {
                Pos = r.pos, Inf = inf, Edge = edge ?? Brushes.Transparent, Tint = me ? TintMine : tint, Team = r.team, Name = r.name,
                W = r.w, L = r.l, Pct = r.games == 0 ? ".000" : ((double)r.w / r.games).ToString(".000"), GB = gb <= 0 ? "—" : gb.ToString("0.#"),
                PF = r.games == 0 ? "-" : (r.pf / r.games).ToString("0.0"), PA = r.games == 0 ? "-" : (r.pa / r.games).ToString("0.0"),
                Diff = r.games == 0 ? "-" : diff.ToString("+0.0;-0.0;0.0"), DiffBrush = diff > 0 ? SoftGreen : diff < 0 ? SoftRed : Ink,
                Weight = me ? FontWeight.ExtraBold : FontWeight.SemiBold, NameBrush = me ? MineName : Ink, ZoneTip = word,
            });
        }
        var (divLabel, otherLabel) = ModeLabels(s);
        foreach (var (key, label) in new[] { ("div", divLabel), ("other", otherLabel) }.Where(x => x.Item2.Length > 0))
        {
            bool on = StandMode == key;
            StandModes.Add(new StandMode(key, label, on ? Gold : B("#1D222C"), on ? GoldInk : B("#C8CDD6"), new RelayCommand(() => StandMode = key)));
        }
        StandCaption = StandMode == "div" ? divLabel : otherLabel + (s.InNabl ? " (colours follow each club's division place)" : "");
        RaceLine = s.RaceCard();
        foreach (var l in LegendFor(s, rows, open)) Legend.Add(l);
    }

    /// <summary>The toggle's two labels: your division / your conference (NBA); conference / Top 25 (college); the
    /// division / the whole league (the pyramid); the league only elsewhere.</summary>
    private static (string div, string other) ModeLabels(GameSession s)
    {
        if (s.InCollege) return (s.MyConference?.Short ?? "Conference", "Top 25");
        if (s.InNabl) return ($"{s.HumanTeam.Division} division", s.HumanTeam.Conference.ToString());
        if (s.HumanLeague is { } hl && Hardwood.Core.World.UsaPyramid.IsPyramid(hl.Key) && LeagueBook.Get(s, hl.Key) is { } book
            && book.Table().FirstOrDefault(r => r.Team == s.HumanTeam)?.Group is { Length: > 0 } g)
            return ($"{g.Split(" · ")[^1]} division", hl.Profile.Name);
        return (s.HumanLeagueName, "");
    }

    /// <summary>H429 (run 371): a table nobody has played in yet is in alphabetical order, so its places mean nothing.</summary>
    private static List<Row> Rows(GameSession s, string mode)
    {
        var rows = AllRows(s, mode);
        return rows.Any(r => r.games > 0) ? rows : rows.Select(r => r with { zone = "" }).ToList();
    }

    private static List<Row> AllRows(GameSession s, string mode)
    {
        var list = new List<Row>();
        var me = s.HumanTeam;
        if (s.InCollege && s.World.College is { } cw)
        {
            if (mode == "other")
            {
                int k = 0;
                foreach (var t in cw.Top25()) { var r = s.CollegeRecord(t); list.Add(new Row(++k, t, t.City, r.Wins, r.Losses, r.PointsFor, r.PointsAgainst, r.Games, "", "")); }
                return list;
            }
            var conf = s.MyStandings.All();
            if (conf.Count > 0 && conf.All(r => r.Games == 0))
                conf = conf.Select(r => s.CollegeRecord(r.Team)).OrderByDescending(r => r.WinPct).ThenByDescending(r => r.Wins).ThenByDescending(r => r.PointDiff).ToList();
            int i = 0;
            foreach (var r in conf) list.Add(new Row(++i, r.Team, r.Team.City, r.Wins, r.Losses, r.PointsFor, r.PointsAgainst, r.Games, "", s.MyConference?.Short ?? ""));
            return list;
        }
        if (s.InNabl)
        {
            var confTable = s.Standings.Conference(me.Conference);
            bool divisions = Postseason.UsesDivisions(s.League);
            bool relegation = s.World.Competitions.Any(c => c.Key == Hardwood.Core.World.UsaPyramid.Tier2);
            var byDiv = confTable.GroupBy(r => r.Team.Division).ToDictionary(g => g.Key, g => g.ToList());
            string Zone(TeamRecord r)
            {
                var d = byDiv[r.Team.Division];
                int place = d.IndexOf(r) + 1;
                if (relegation && place == d.Count && r.Games > 0) return "Relegation";
                return divisions ? LeagueBook.DivisionZone(place) : confTable.IndexOf(r) < 6 ? "Playoffs" : "";
            }
            var shown = mode == "div" ? byDiv[me.Division] : confTable;
            int k = 0;
            foreach (var r in shown) list.Add(new Row(++k, r.Team, r.Team.FullName, r.Wins, r.Losses, r.PointsFor, r.PointsAgainst, r.Games, Zone(r), $"{me.Division} division"));
            return list;
        }
        if (s.HumanLeague is { } hl)
        {
            var book = LeagueBook.Get(s, hl.Key);
            var recs = s.MyStandings.All().ToDictionary(r => r.Team);
            if (book != null && Hardwood.Core.World.UsaPyramid.IsPyramid(hl.Key))
            {
                var table = book.Table();
                string? myGroup = table.FirstOrDefault(r => r.Team == me)?.Group;
                bool divisional = hl.Profile.DivisionPlayoffs && hl.Clubs.Count == Hardwood.Core.World.UsaPyramid.ProSize;
                var shown = mode == "div" && myGroup != null ? table.Where(r => r.Group == myGroup).ToList() : table.OrderByDescending(r => r.Pct).ThenByDescending(r => r.Diff).ToList();
                int k = 0;
                foreach (var r in shown)
                {
                    recs.TryGetValue(r.Team, out var tr);
                    list.Add(new Row(++k, r.Team, r.Team.FullName, r.W, r.L, tr?.PointsFor ?? 0, tr?.PointsAgainst ?? 0, tr != null ? tr.Games : r.G,
                        divisional || r.Zone != "Promotion" ? r.Zone : "Playoffs", myGroup?.Split(" · ")[^1] is { } g ? $"{g} division" : hl.Profile.Name));
                }
                return list;
            }
            int playoff = hl.Profile.Playoffs.Length > 0 ? hl.Profile.Playoffs[0].Teams : 0;
            int j = 0;
            foreach (var r in s.MyStandings.All())
            {
                j++;
                list.Add(new Row(j, r.Team, r.Team.FullName, r.Wins, r.Losses, r.PointsFor, r.PointsAgainst, r.Games, j <= playoff ? "Playoffs" : "", hl.Profile.Name));
            }
        }
        return list;
    }

    /// <summary>A zone's letters, colour, words and row tint (P / 3P / R in the NBA; UP / DOWN below it).</summary>
    /// <summary>H519 (run 382): your league's regular season still has games to play, so a zone is a place on the table,
    /// not a fate ("relegation place", not "relegated").</summary>
    public static bool TableOpen(GameSession s) =>
        !s.ShowsLastSeason && LeagueBook.HomeOf(s, s.HumanTeam) is { } book
        && book.Games().Any(g => g.Stage == Hardwood.Core.World.CompetitionSeason.RegularSeason && !g.Played);

    private static (string inf, IBrush? edge, string word, IBrush tint) ZoneLook(string zone, GameSession s, Team? team = null, bool open = false)
    {
        bool playoff = Hardwood.Core.World.UsaPyramid.PlaysPromotion(s.World, s.League);
        bool stayUpPlayoff = s.InNabl && playoff, goUpPlayoff = !s.InNabl && s.HumanLeague?.Key == Hardwood.Core.World.UsaPyramid.Tier2 && playoff;
        // H463, H436 (run 371): the promotion playoff (NBA last v G League division winner) decides both places, and once it's
        // played the result is what's true.
        if (team != null && (stayUpPlayoff && zone == "Relegation" || goUpPlayoff && zone == "Promotion")
            && Hardwood.Core.World.UsaPyramid.PromotionSeriesOf(s.World, team.Id) is { Complete: true } ps)
        {
            bool won = ps.WinnerId == team.Id;
            return s.InNabl ? won ? ("R", SoftGreen, "stayed up", NoTint) : ("DOWN", Red, "relegated", TintRed)
                : won ? ("UP", Green, "promoted", TintGreen) : ("PO", Blue, "lost the promotion playoff", NoTint);
        }
        // H1059 (bug run B9): your own fate can be settled weeks before the last game.
        if (open && zone == "Relegation" && team != null && team == s.HumanTeam && s.RelegatedTo() != null) return ("DOWN", Red, "relegated", TintRed);
        if (open)
            return zone switch
            {
                "Promotion" when goUpPlayoff => ("PO", Green, "promotion playoff place", TintGreen),
                "Promotion" => ("UP", Green, "promotion place", TintGreen),
                "Playoffs" or LeagueBook.QuarterZone => ("P", Green, "playoff place", TintGreen),
                "Third place" or "Play-in" or LeagueBook.EighthZone => ("3P", Blue, s.InNabl || zone == "Third place" ? "third-place spot" : "play-in place", TintBlue),
                "Relegation" => (s.InNabl && stayUpPlayoff ? "R" : "DOWN", Red, "relegation place", TintRed),
                _ => ("", null, "", NoTint),
            };
        return zone switch
        {
            "Promotion" when goUpPlayoff => ("PO", Green, "division winner: promotion playoff", TintGreen),
            "Promotion" => ("UP", Green, "division winner: promoted", TintGreen),
            "Playoffs" or LeagueBook.QuarterZone => ("P", Green, "playoffs", TintGreen),
            "Third place" or "Play-in" or LeagueBook.EighthZone => ("3P", Blue, s.InNabl || zone == "Third place" ? "third-place tournament" : "play-in", TintBlue),
            "Relegation" when s.InNabl => (stayUpPlayoff ? "R" : "DOWN", Red, stayUpPlayoff ? "promotion playoff to stay up" : "relegated", TintRed),
            "Relegation" => ("DOWN", Red, "relegated", TintRed),
            _ => ("", null, "", NoTint),
        };
    }

    private static IEnumerable<LegendItem> LegendFor(GameSession s, List<Row> rows, bool open)
    {
        if (s.InNabl)
        {
            bool stayUp = Hardwood.Core.World.UsaPyramid.PlaysPromotion(s.World, s.League);
            yield return new("P", Green, "Playoffs: 1st and 2nd in a division");
            if (Postseason.UsesDivisions(s.League)) yield return new("3P", Blue, "Third-place tournament: 3rd");
            bool settled = stayUp && rows.Any(r => r.zone == "Relegation") && rows.Where(r => r.zone == "Relegation").All(r => Hardwood.Core.World.UsaPyramid.PromotionSeriesOf(s.World, r.team.Id) is { Complete: true });
            if (settled)
            {
                yield return new("DOWN", Red, "Relegated: 4th, and lost the promotion playoff");
                if (rows.Any(r => r.zone == "Relegation" && Hardwood.Core.World.UsaPyramid.PromotionSeriesOf(s.World, r.team.Id)?.WinnerId == r.team.Id)) yield return new("R", SoftGreen, "Stayed up: won it");
            }
            else if (s.World.Competitions.Any(c => c.Key == Hardwood.Core.World.UsaPyramid.Tier2))
                yield return new(stayUp ? "R" : "DOWN", Red, stayUp ? "Promotion playoff to stay up: 4th" : open ? "Relegation place: 4th" : "Relegated: 4th");
            yield break;
        }
        var zones = rows.Select(r => r.zone).Where(z => z.Length > 0).Distinct().ToList();
        foreach (var z in new[] { "Promotion", "Playoffs", "Third place", "Relegation" }.Where(zones.Contains))
        {
            var (inf, edge, word, _) = ZoneLook(z, s, open: open);   // review (run 382): the key speaks like the rows
            yield return new(inf, edge!, char.ToUpper(word[0]) + word[1..]);
        }
    }

    [RelayCommand] private void FullStandings() => Shell.Navigate("Standings");
    [RelayCommand] private void AllNews() => Shell.Navigate("Inbox");
    [RelayCommand] private void GamePlan() => Shell.Navigate("Tactics");
}
