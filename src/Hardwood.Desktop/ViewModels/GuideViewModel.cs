using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Guide;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

public sealed partial class GuideTaskRow : ObservableObject
{
    public required GuideTask Task { get; init; }
    public string Title => Task.Title;
    public string Detail => OnItsPage && Task.Step is { Here.Length: > 0 } st ? st.Here : Task.Detail;
    /// <summary>Run 598: he is already on the step's page, so the card says what to do there and has no button to open it.</summary>
    public bool OnItsPage { get; init; }
    public bool HasGo => !OnItsPage;
    /// <summary>URGENT or SOON, the word Home's list gives the same task (H388); a heads-up and a game have no tag here.</summary>
    public string Tag => Task.Tag;
    public bool HasTag => Tag is "URGENT" or "SOON";
    public string GoText => Task.Step is { } st ? st.Button : Task.Button.Length > 0 ? Task.Button : Task.Page == null ? "Continue" : $"Open {Assistant.MenuName(Task.Page, College)}";
    public bool College { get; init; }
    public required IRelayCommand Go { get; init; }
    public required IRelayCommand Dismiss { get; init; }
    /// <summary>Run 598: a first-month step's second button (the staff takes it).</summary>
    public IRelayCommand? Hand { get; init; }
    public string HandText => Task.Step?.HandOff ?? "";
    public bool HasHand => HandText.Length > 0;
    public string DismissTip => Task.Step != null ? "Skip this step" : "Hide this";
    /// <summary>Review (run 512): a card for what holds the game can't be hidden (it would come straight back).</summary>
    public bool CanDismiss => !Task.Key.StartsWith("rotation-hold-", StringComparison.Ordinal);
}

/// <summary>
/// The assistant panel (decisions #115-118): a slim panel on the right of every page with what to do next as task
/// cards; the page's tip and strategy sit behind a Tips button (D63 A). Toggled from the top bar or Settings; collapses to a thin strip.
/// </summary>
public sealed partial class GuideViewModel : ObservableObject
{
    private readonly MainViewModel _shell;
    private string _page = "Home";
    private DateOnly? _lastDate;
    private SessionPhase? _lastPhase;

    public GuideViewModel(MainViewModel shell)
    {
        _shell = shell;
        _on = Settings.GuideOn;
        _collapsed = Settings.GuideCollapsed;
        _level = LevelName(Settings.GuideLevel);
    }

    private static AppSettings Settings => AppSettings.Current;

    [ObservableProperty] private bool _on;
    [ObservableProperty] private bool _collapsed;
    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private string _stageText = "";
    [ObservableProperty] private string _pageTitle = "";
    [ObservableProperty] private string _pageTip = "";
    /// <summary>
    /// D63 A (#634): the panel shows only its task cards (and the last game's card). The page's tip and the strategy
    /// list sit behind one Tips button, closed by default; it stays as you left it while you move between pages.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TipsButtonText), nameof(ShowPageTip), nameof(ShowStrategy))]
    private bool _tipsOpen;
    [RelayCommand] private void ToggleTips() => TipsOpen = !TipsOpen;
    public bool ShowPageTip => TipsOpen && PageTip.Length > 0;
    public bool ShowStrategy => TipsOpen && HasStrategy;
    public bool HasTips => PageTip.Length > 0 || HasStrategy;
    public string TipsButtonText => TipsOpen ? "Hide tips" : TipCount == 1 ? "Tips (1)" : $"Tips ({TipCount})";
    private int TipCount => (PageTip.Length > 0 ? 1 : 0) + Strategy.Count;
    /// <summary>No task cards: say so, so the panel never looks empty or broken.</summary>
    [ObservableProperty] private bool _noTasks;
    /// <summary>K37 (run 224): during a live game the rest of the list waits until you leave it.</summary>
    [ObservableProperty] private string _noTasksText = IdleNoTasks;
    public const string IdleNoTasks = "Nothing needs you right now. Press Continue when you're ready.";
    public const string LiveNoTasks = "Nothing needs you during the game. The rest waits until you leave the court.";
    [ObservableProperty] private bool _hasStrategy;
    [ObservableProperty] private string _level;
    public ObservableCollection<GuideTaskRow> Tasks { get; } = new();
    public ObservableCollection<string> Strategy { get; } = new();
    public ObservableCollection<string> LastGameWhy { get; } = new();
    [ObservableProperty] private string _lastGameTitle = "";
    [ObservableProperty] private bool _hasLastGame;
    // Pages with wide tables fold the panel to its strip unless you open it there (critic review #2: the transfer
    // market hid its CA, age and price columns behind the panel).
    private static readonly HashSet<string> WidePages = new() { "Transactions", "Roster", "Leagues", "League Leaders", "Standings", "Awards race", "Tactics", "Offseason", MainViewModel.CampusPage, MainViewModel.BlockPage };
    private bool _wide, _openedHere;
    /// <summary>H97 (run 116) folded the panel to its strip for a live game at big text. Run 355 (the live court as drawn: one
    /// right panel, no second menu): it folds at every text size; one click opens it, as on the wide pages.</summary>
    public static bool FoldsInLiveGame(double scale) => true;
    private bool _liveFold;
    /// <summary>The window has room for a wide page beside the panel (set by the window).</summary>
    public bool Roomy { get; set; }
    /// <summary>The shell's live game started (true) or ended (false).</summary>
    public void LiveGame(bool live, double scale)
    {
        if (!live && _liveRead != null) SetLive(null);
        bool fold = live && FoldsInLiveGame(scale);
        if (fold == _liveFold) return;
        _liveFold = fold;
        if (fold) _openedHere = false;
        Notify();
    }
    public bool Expanded => On && !Collapsed && (!(_wide || _liveFold) || _openedHere);
    public bool ShowStrip => On && !Expanded;

    public static readonly List<string> Levels = new() { "Grows with me", "Beginner", "Experienced", "Strategy only" };
    public List<string> LevelChoices => Levels;
    private static string LevelName(GuideLevel l) => Levels[(int)l];

    partial void OnOnChanged(bool value) { Settings.GuideOn = value; Settings.Save(); OnPropertyChanged(nameof(Expanded)); OnPropertyChanged(nameof(ShowStrip)); Refresh(); }
    partial void OnCollapsedChanged(bool value) { Settings.GuideCollapsed = value; Settings.Save(); OnPropertyChanged(nameof(Expanded)); OnPropertyChanged(nameof(ShowStrip)); }
    partial void OnLevelChanged(string value)
    {
        int i = Levels.IndexOf(value);
        if (i < 0) return;
        Settings.GuideLevel = (GuideLevel)i; Settings.Save(); Refresh();
    }

    [RelayCommand] private void Toggle() => On = !On;
    [RelayCommand]
    private void Collapse()
    {
        if ((_wide || _liveFold) && _openedHere) { _openedHere = false; Notify(); return; }
        Collapsed = true;
    }
    [RelayCommand]
    private void Expand()
    {
        if (_wide || _liveFold) _openedHere = true;
        Collapsed = false;
        Notify();
    }

    private void Notify() { OnPropertyChanged(nameof(Expanded)); OnPropertyChanged(nameof(ShowStrip)); }
    [RelayCommand]
    private void ResetDismissed()
    {
        int n = Settings.GuideProgress.Dismissed.Count;
        Settings.GuideProgress.Dismissed.Clear();
        if (_shell.Session is { } s && FirstMonth.Unhide(s, Settings.GuideProgress)) n++;   // run 598
        Settings.Save(); Refresh();
        // Review #14 bug #8: a line saying what happened.
        ResetNote = (n == 0 ? "No tips were hidden: every tip already shows" : n == 1 ? "1 hidden tip will show again" : $"{n} hidden tips will show again") + $" ({DateTime.Now:h:mm:ss tt}).";
    }
    [ObservableProperty] private string _resetNote = "";

    private Func<(string Headline, string Title, IReadOnlyList<string> Why)>? _liveRead;

    /// <summary>
    /// K10 (run 136): while a live game is on, the panel's headline and why-list read this game (the live page hands in
    /// its read); null puts the panel back on the day's advice and the last game.
    /// </summary>
    public void SetLive(Func<(string Headline, string Title, IReadOnlyList<string> Why)>? read)
    {
        _liveRead = read;
        Refresh(); // run 183: also drops the game-day "Next up" card while this game is on (Refresh ends with LiveTick)
    }

    /// <summary>
    /// Run 183 (the launch list): the game-day card ("Next up: vs X") is about the game you are
    /// watching, so it goes while a live game is on, final included; it named tonight's opponent beside the final score.
    /// </summary>
    /// <summary>K37 (run 224; hunt 27: "Locker room: Marshall late again" on the panel mid-game): during a live game the
    /// panel keeps only what changes this game (an injured or ineligible starter, a short roster); press, locker-room,
    /// mood, inbox, staff and money items wait until you leave the game.</summary>
    public static bool HiddenInLiveGame(GuideTask t) =>
        !(t.Key.StartsWith("hurt-", StringComparison.Ordinal) || t.Key.StartsWith(Assistant.StarOutKey, StringComparison.Ordinal) || t.Key.StartsWith("inelig-", StringComparison.Ordinal) || t.Key.StartsWith("short-", StringComparison.Ordinal));

    /// <summary>The live game moved on: refresh only the live lines (cheap; called every few possessions).</summary>
    public void LiveTick()
    {
        if (!On || _liveRead is null) return;
        var (headline, title, why) = _liveRead();
        Headline = headline;
        LastGameTitle = title;
        if (!LastGameWhy.SequenceEqual(why))
        {
            LastGameWhy.Clear();
            foreach (var w in why) LastGameWhy.Add(w);
        }
        HasLastGame = LastGameWhy.Count > 0;
    }

    /// <summary>A career was opened: start counting days from its date.</summary>
    public void NewSession() { _lastDate = null; _lastPhase = null; _liveRead = null; }

    /// <summary>The page you're looking at (for its tip and the first-steps checklist).</summary>
    public void OnPage(string page)
    {
        _page = page;
        _wide = WidePages.Contains(page); _openedHere = false;
        Notify();
        if (Settings.GuideProgress.PagesSeen.Add(page)) Settings.Save();
        if (_shell.Session is { } ms && FirstMonth.Visited(ms, page, Settings.GuideProgress)) Settings.Save();   // run 598
        // Run 598: the Squad folds the panel away, and the next step with it: in a window with room it stays open while there is one.
        if (page == "Roster" && Roomy && _shell.Session is { } rs && FirstMonth.Current(rs, Settings.GuideProgress, Settings.GuideLevel) != null) { _openedHere = true; Notify(); }
        // Run 307 (T4): a page opened in this job counts as looked at on Home's first-week cards.
        if (_shell.Session is { } fs && page is "Tactics" or "Rotation" && FirstWeek.Visited(fs, page, Settings.GuideProgress)) Settings.Save();
        Refresh();
    }

    /// <summary>After time passes: count days and finished seasons (Auto level grows with them), then refresh.</summary>
    public void OnTick()
    {
        if (_shell.Session is not { } s) return;
        var prog = Settings.GuideProgress;
        if (_lastDate is { } last && s.Today > last) prog.DaysPlayed += Math.Min(400, s.Today.DayNumber - last.DayNumber);
        if (_lastPhase is { } ph && ph != SessionPhase.Offseason && s.Phase == SessionPhase.Offseason) prog.SeasonsPlayed++;
        _lastDate = s.Today; _lastPhase = s.Phase;
        Settings.Save(); // days, seasons and strategy-note counts
        Refresh();
    }

    public void Refresh()
    {
        if (!On || _shell.Session is not { } s) return;
        _lastDate ??= s.Today; _lastPhase ??= s.Phase;
        var held = SquadRules.InjuredInRotation(s);
        var advice = Assistant.Advise(s, _page, Settings.GuideLevel, Settings.GuideProgress, held != null, held);
        Headline = advice.Headline;
        StageText = advice.Stage switch { GuideStage.Beginner => "Learning the ropes", GuideStage.Experienced => "Settling in", _ => "Strategy" };
        PageTitle = advice.PageTitle;
        PageTip = advice.PageTip;
        Tasks.Clear();
        // Run 598: Home shows the step large at the top of the page, so the panel doesn't say it twice.
        _stepOnHome = _page == "Home" && _shell.CurrentPage is HomeViewModel && advice.Tasks.Any(t => t.Step != null);
        if (_stepOnHome && _liveRead == null) Headline = advice.Headline.Replace("Here's what I'd do next", "Your next step is at the top of this page", StringComparison.Ordinal);
        foreach (var t in advice.Tasks.Where(t => t.Step == null || !_stepOnHome).Where(t => _liveRead == null || !HiddenInLiveGame(t)).Take(6))
            Tasks.Add(new GuideTaskRow
            {
                Task = t, College = _shell.Session is { Employed: true, InCollege: true },
                Go = new RelayCommand(() => Go(t)),
                OnItsPage = t.Step is { Here.Length: > 0 } at && (at.Page == _page || at.Key is FirstMonth.GameDay or FirstMonth.Rival && _shell.CurrentPage is PreGameViewModel),
                Hand = new RelayCommand(() => _shell.GiveStepToStaff(t.Step!)),
                Dismiss = new RelayCommand(() => { if (t.Step is { } skip) { _shell.SkipStep(skip); return; } Settings.GuideProgress.Dismissed.Add(t.Key); Settings.Save(); Refresh(); (_shell.CurrentPage as HomeViewModel)?.Refresh(); }),   // H1057: Home lists the same jobs
            });
        LastGameTitle = advice.LastGameTitle;
        LastGameWhy.Clear();
        foreach (var w in advice.LastGameWhy ?? Array.Empty<string>()) LastGameWhy.Add(w);
        HasLastGame = LastGameWhy.Count > 0;
        Strategy.Clear();
        foreach (var tip in advice.Strategy.Take(4)) Strategy.Add(tip);

        HasStrategy = Strategy.Count > 0;
        NoTasks = Tasks.Count == 0;
        SayNoTasks();
        if (_liveRead != null) LiveTick();
        OnPropertyChanged(nameof(ShowPageTip)); OnPropertyChanged(nameof(ShowStrategy));
        OnPropertyChanged(nameof(HasTips)); OnPropertyChanged(nameof(TipsButtonText));
    }

    /// <summary>H654 (run B4): by the button's own words (the shell calls this when they change), and no "nothing needs you" over a worry Home
    /// still lists or a button that waits for him.</summary>
    private bool _stepOnHome;
    public void SayNoTasks()
    {
        if (_shell.Session is not { } s) return;
        NoTasksText = _liveRead != null ? LiveNoTasks
            : _stepOnHome ? "Nothing else needs you today."
            : _shell.PlayOnLine is not { Length: > 0 } go ? _shell.HeldLine
            : (Assistant.Worry(s) == null ? "Nothing needs you right now. " : "Nothing new from me today. ") + go;
    }

    private void Go(GuideTask t)
    {
        if (t.Step is { } step) _shell.DoStep(step);
        else if (t.About is { } man) _shell.OpenTalk(man);
        else if (Assistant.OpensChoice(t)) _shell.OpenChoice(Assistant.IsLoanAsk(t));   // run 614
        else if (t.Page == null) _ = _shell.ContinueCommand.ExecuteAsync(null);
        else _shell.Navigate(t.Page);
    }
}
