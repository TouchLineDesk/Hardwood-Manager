using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

public sealed partial class InboxItem : ObservableObject
{
    public required InboxMessage Message { get; init; }
    public string Date => Message.Date.ToString("MMM d");
    public string Title => Message.Title;
    public string Category => Message.Category;
    public string Icon => Message.Category switch
    {
        "Squad" => "HeartHandshake", "World" => "Globe", "Draft" => "ClipboardPen", "Roster" => "Users", "League" => "Trophy",
        "Board" => "Shield", "Staff" => "Dumbbell", "Game" => "Activity", "Trade" => "ArrowLeftRight", "Injury" => "Bandage", _ => "Newspaper",
    };
    public Avalonia.Media.IBrush IconBrush => Message.Read ? new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#8B96A5")) : new Avalonia.Media.SolidColorBrush(ThemeService.Accent);
    public string Body => Message.Body;
    [ObservableProperty] private bool _isRead;
    public string Weight => IsRead ? "Normal" : "SemiBold";

    /// <summary>A press question or locker-room moment that came with this message (people part 2).</summary>
    public Hardwood.Core.People.PendingDecision? Decision { get; init; }
    public bool HasDecision => Decision != null;
    public bool DecisionOpen => Decision is { Open: true };
    public string DecisionHeading => Decision == null ? "" : Decision.Kind == "press" ? "Your answer to the press" : "How do you handle it?";
    public List<DecisionButton> Answers { get; init; } = new();
    public IRelayCommand? AssistantCommand { get; init; }
    [ObservableProperty] private string _outcome = "";

    /// <summary>Danny's Dec 1 note (run 276): the unhappy player a "wants a word" or "requests a trade" message is about,
    /// while he's still yours. The message carries the talk: his mood, the topics, and a team leader's word.</summary>
    public Hardwood.Core.Model.Player? Subject { get; init; }
    public bool HasTalk => Subject != null;
    public string TalkHeading { get; init; } = "";
    public string TalkMood { get; init; } = "";
    public string TalkNote { get; init; } = "";
    public List<TalkAction> TalkButtons { get; init; } = new();
    public DecisionButton? LeaderButton { get; init; }
    public bool HasLeaderButton => LeaderButton != null;
    public IRelayCommand? OpenSquadCommand { get; init; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasTalkReply))] private string _talkReply = "";
    public bool HasTalkReply => !string.IsNullOrEmpty(TalkReply);

    // ---- Run 343: the Inbox as drawn (Danny's mock-up): a coloured tag, an unread dot, a red/amber edge on questions.
    public string Tag { get; init; } = "";
    public Avalonia.Media.IBrush TagBg { get; init; } = Avalonia.Media.Brushes.Gray;
    public Avalonia.Media.IBrush TagFg { get; init; } = Avalonia.Media.Brushes.White;
    /// <summary>A question still waiting for your answer (it holds the game).</summary>
    public bool IsQuestion { get; init; }
    public bool Urgent { get; init; }
    public bool Answered => Decision is { Open: false };
    public string ReplyState => IsQuestion ? (Urgent ? " · needs your answer today" : " · needs your answer") : Answered ? " · answered" : "";
    public string SubLine => Date + ReplyState + (MarketState.Length > 0 ? " · " + MarketState : "");
    /// <summary>Run 614: where a bid or a loan request stands ("answer by Jan 18", "lapsed Jan 18").</summary>
    public string MarketState { get; set; } = "";
    /// <summary>Run 614: what became of it, said over the letter once there is nothing to answer.</summary>
    public string Settled { get; set; } = "";
    public bool IsSettled => Settled.Length > 0;
    /// <summary>Run 614: it can still be answered: the button opens the choice.</summary>
    public bool CanDecide { get; set; }
    public IRelayCommand? DecideCommand { get; set; }
    public Avalonia.Media.IBrush Edge => IsQuestion ? (Urgent ? InboxBrushes.Red : InboxBrushes.Amber) : Avalonia.Media.Brushes.Transparent;
    public Avalonia.Media.IBrush DotBrush => IsRead ? Avalonia.Media.Brushes.Transparent : InboxBrushes.Blue;
    public Avalonia.Media.FontWeight TitleWeight => IsRead ? Avalonia.Media.FontWeight.SemiBold : Avalonia.Media.FontWeight.ExtraBold;
    partial void OnIsReadChanged(bool value) { OnPropertyChanged(nameof(DotBrush)); OnPropertyChanged(nameof(TitleWeight)); }
    public string From { get; init; } = "";
    public string DateFrom => From.Length > 0 ? $"{Message.Date:MMM d} · from {From}" : Message.Date.ToString("MMM d");
    public string LinkText { get; init; } = "";
    public bool HasLink => LinkText.Length > 0;
    public IRelayCommand? LinkCommand { get; init; }
    public bool CanDelete { get; init; }
    /// <summary>The page's Delete (set when the list is built).</summary>
    public IRelayCommand? DeleteCommand { get; set; }
    /// <summary>The answers as drawn: each shows its consequence in green / amber / red and ticks green when picked.</summary>
    public List<ChoiceButton> Choices { get; init; } = new();
    public bool HasChoices => Choices.Count > 0;
    public string ChoiceHead => Answered ? "ANSWERED" : Urgent ? "BEFORE YOUR NEXT GAME" : "YOUR ANSWER";
    public Avalonia.Media.IBrush ChoiceBorder => Answered ? InboxBrushes.GreenBorder : Urgent ? InboxBrushes.RedBorder : InboxBrushes.AmberBorder;
    /// <summary>A weekly results message drawn as tiles and rows (null for any other message).</summary>
    public WeekView? Week { get; init; }
    public bool IsWeek => Week != null;
    public bool ShowBody => Week == null ? Body.Length > 0 : Week.Rest.Length > 0;
    public string BodyShown => Week?.Rest ?? (IsSettled ? GameSession.WithoutTheAsk(Message) : Body);
}

public static class InboxBrushes
{
    private static Avalonia.Media.IBrush B(string hex) => new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(hex));
    public static readonly Avalonia.Media.IBrush Red = B("#EF4444"), Amber = B("#F59E0B"), Blue = B("#60A5FA"), Gold = B("#C9A24A"),
        GreenBorder = B("#3F8F5F"), RedBorder = B("#7A3030"), AmberBorder = B("#5A4520"), Good = B("#7FDCA0"), Bad = B("#F3A0A0"), Mixed = B("#F0C56A"),
        PickedBg = B("#1E3A2A"), ChoiceBg = B("#171B23"), ChoiceLine = B("#2C3340"), Faded = B("#232935"), Win = B("#22C55E"), Loss = B("#EF4444"),
        WinInk = B("#06210F"), White = B("#FFFFFF"), ChipOn = B("#C9A24A"), ChipOnInk = B("#14110A"), ChipOff = B("#1D222C"), ChipOffInk = B("#C8CDD6"),
        ReplyBg = B("#2A2414"), ReplyInk = B("#F0C56A");
}

/// <summary>Run 343: one answer under a question.</summary>
public sealed class ChoiceButton
{
    public required string Label { get; init; }
    public required string Effect { get; init; }
    public required Avalonia.Media.IBrush EffectBrush { get; init; }
    public required Avalonia.Media.IBrush Bg { get; init; }
    public required Avalonia.Media.IBrush Border { get; init; }
    public required IRelayCommand Command { get; init; }
}

/// <summary>Run 343: a filter chip ("Needs reply · 2" in amber while questions wait).</summary>
public sealed record InboxChip(string Name, string Label, Avalonia.Media.IBrush Bg, Avalonia.Media.IBrush Fg, Avalonia.Media.IBrush Border, IRelayCommand Pick);

/// <summary>Run 343: the weekly results message as drawn: three tiles, a row a game, the knocks as chips.</summary>
public sealed class WeekView
{
    public string WeekRecord { get; init; } = "";
    public Avalonia.Media.IBrush WeekBrush { get; init; } = Avalonia.Media.Brushes.White;
    public string SeasonRecord { get; init; } = "";
    public string SeasonLabel { get; init; } = "SEASON";
    public string TopScorer { get; init; } = "";
    public List<WeekGame> Games { get; init; } = new();
    public List<string> Knocks { get; init; } = new();
    public bool HasKnocks => Knocks.Count > 0;
    public string Rest { get; init; } = "";
}

public sealed class WeekGame
{
    public required string R { get; init; }
    public required Avalonia.Media.IBrush RBg { get; init; }
    public required Avalonia.Media.IBrush RFg { get; init; }
    public required string Date { get; init; }
    public required string Opp { get; init; }
    public required string Score { get; init; }
    public required string Star { get; init; }
    public bool HasBox => Box != null;
    public IRelayCommand? Box { get; init; }
}

/// <summary>One talk topic under a message about an unhappy player; a blocked one says why in its tooltip.</summary>
public sealed class TalkAction
{
    public required string Label { get; init; }
    public required string Tip { get; init; }
    public required IRelayCommand Command { get; init; }
}

/// <summary>One answer under a press question or locker-room moment, with what it will do.</summary>
public sealed class DecisionButton
{
    public required string Label { get; init; }
    public required string Hint { get; init; }
    public required IRelayCommand Command { get; init; }
}

public sealed partial class InboxViewModel : PageViewModel
{
    public override string Title => "Inbox";
    public ObservableCollection<InboxItem> Items { get; } = new();
    [ObservableProperty] private InboxItem? _selected;
    [ObservableProperty] private string _summary = "";
    /// <summary>The club in the header: set on every refresh, so it follows a new job (review #14 bug #6).</summary>
    /// H245 (run 240): out of work there is no club, so no crest, no club colours and the coach's name as the title.
    [ObservableProperty, NotifyPropertyChangedFor(nameof(TeamBrush)), NotifyPropertyChangedFor(nameof(HeaderTitle)), NotifyPropertyChangedFor(nameof(HasTeam))] private Hardwood.Core.Model.Team? _team;
    public string HeaderTitle => Team?.FullName ?? Session.Coach.Name;
    public bool HasTeam => Team != null;
    public Avalonia.Media.IBrush TeamBrush => new Avalonia.Media.LinearGradientBrush
    {
        StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative), EndPoint = new Avalonia.RelativePoint(1, 0, Avalonia.RelativeUnit.Relative),
        GradientStops =
        {
            new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse(Team?.PrimaryColor ?? "#3A4452"), 0),
            new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse("#161B22"), 1),
        },
    };

    public InboxViewModel(MainViewModel shell) : base(shell) { }

    /// <summary>Unread first, your club's business, or everything (critic review: action items were buried under news).</summary>
    /// <summary>Run 343 (as drawn): All, Needs reply, Squad, Medical, Results, Board, Scouting, League, World.</summary>
    public List<string> Filters { get; } = InboxRules.Chips.ToList();
    [ObservableProperty] private string _filter = "All";
    partial void OnFilterChanged(string value) => Refresh();
    public ObservableCollection<InboxChip> Chips { get; } = new();
    /// <summary>"2 messages need your answer before the game moves on." / "Nothing to answer. Read the rest whenever you like."</summary>
    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private Avalonia.Media.IBrush _headlineBrush = Avalonia.Media.Brushes.Gray;
    /// <summary>The gear's settings flyout.</summary>
    [ObservableProperty] private bool _settingsOpen;
    [RelayCommand] private void ToggleSettings() => SettingsOpen = !SettingsOpen;

    private bool _newVisit, _opened;
    /// <summary>K77 (run 501): the shell opened the Inbox from another page; the next refresh picks its first message afresh.
    /// Run 603: not on the first visit. The page has just picked its message as it was made, and picking again went on to the second: in a new
    /// career the welcome letter was marked read, and its step done, without ever being shown.</summary>
    public void NewVisit() { _newVisit = _opened; _opened = true; _openOne = true; }

    /// <summary>Run 343: open the Inbox on one message (Home's "Answer", the held Continue).</summary>
    public void ShowMessage(int messageId)
    {
        if (Items.All(i => i.Message.Id != messageId) && Filter != "All") Filter = "All";
        var target = Items.FirstOrDefault(i => i.Message.Id == messageId);
        // Run 614: it may be picked already, behind a choice: no change is told then, so it is opened by hand.
        if (target != null && ReferenceEquals(target, Selected)) OpenLetter(target); else Selected = target ?? Selected;
    }

    /// <summary>Mark all read is greyed out with nothing unread, and says so (bug hunt H6).</summary>
    [ObservableProperty] private bool _canMarkAllRead;
    [ObservableProperty] private string _markAllReadTip = "Mark every message as read";
    /// <summary>What the empty list says instead of showing a blank panel (bug hunt #11).</summary>
    [ObservableProperty] private string _emptyText = "";

    [RelayCommand]
    private void MarkAllRead()
    {
        if (!Session.Inbox.Any(m => !m.Read)) { CleanupNote = "Nothing unread."; return; }
        Session.MarkAllRead();
        Shell.RefreshHeader();
        Refresh();
    }

    // ---- The inbox clean-up (Danny, #243, D4) ----

    /// <summary>What the last clean-up did ("Deleted 34 messages."), shown beside the buttons.</summary>
    [ObservableProperty] private string _cleanupNote = "";
    [ObservableProperty] private string _deleteReadLabel = "Delete read";
    [ObservableProperty] private string _deleteShownLabel = "Delete these";
    [ObservableProperty] private bool _canDeleteSelected;
    [ObservableProperty] private bool _canDeleteRead;
    [ObservableProperty] private bool _canDeleteShown;
    /// <summary>"Delete these" asks once: the first click arms it, the second deletes.</summary>
    private bool _deleteShownArmed;

    [RelayCommand]
    private void DeleteSelected()
    {
        if (Selected == null) return;
        int index = Items.IndexOf(Selected);
        if (!Session.DeleteMessage(Selected.Message.Id)) { CleanupNote = "Answer the question in this message first."; return; }
        CleanupNote = "Message deleted.";
        AfterDelete(index);
    }

    [RelayCommand]
    private void DeleteRead()
    {
        int n = Session.DeleteAllRead();
        CleanupNote = n == 0 ? "No read messages to delete." : $"Deleted {Plural(n, "read message")}.";
        AfterDelete(0);
    }

    [RelayCommand]
    private void DeleteShown()
    {
        if (!_deleteShownArmed)
        {
            _deleteShownArmed = true;
            DeleteShownLabel = $"Click again to delete {Items.Count(i => Session.CanDelete(i.Message))}";
            return;
        }
        var ids = Items.Select(i => i.Message.Id).ToHashSet();
        int n = Session.DeleteWhere(m => ids.Contains(m.Id));
        CleanupNote = $"Deleted {Plural(n, "message")}" + (n < ids.Count ? $"; {Plural(ids.Count - n, "message")} with a question to answer stayed." : ".");
        AfterDelete(0);
    }

    private void AfterDelete(int index)
    {
        Session.SaveNow();
        Shell.RefreshHeader();
        Selected = null;
        Refresh();
        _refreshing = true;   // run 614: the next row is read, not opened as a choice in the middle of a clean-up
        if (Items.Count > 0) Selected = Items[Math.Clamp(index, 0, Items.Count - 1)];
        _refreshing = false;
    }

    public List<string> AutoClearOptions { get; } = InboxSettings.AutoClearChoices
        .Select(w => w == 0 ? "Auto-clear: off" : $"Auto-clear read after {w} weeks").ToList();
    public string AutoClear
    {
        get => AutoClearOptions[Math.Max(0, Array.IndexOf(InboxSettings.AutoClearChoices, Session.InboxSettings.AutoClearWeeks))];
        set
        {
            int i = AutoClearOptions.IndexOf(value);
            if (i < 0 || InboxSettings.AutoClearChoices[i] == Session.InboxSettings.AutoClearWeeks) return;
            Session.InboxSettings.AutoClearWeeks = InboxSettings.AutoClearChoices[i];
            Session.SaveNow();
            OnPropertyChanged();
            CleanupNote = i == 0 ? "Auto-clear is off." : $"Every Monday, read messages older than {InboxSettings.AutoClearChoices[i]} weeks are cleared. Unread ones stay.";
        }
    }

    public List<string> ResultsOptions { get; } = new() { "Results every week", "Results every other week" };
    public string ResultsCadence
    {
        get => ResultsOptions[Session.InboxSettings.ResultsEveryOtherWeek ? 1 : 0];
        set
        {
            bool other = value == ResultsOptions[1];
            if (other == Session.InboxSettings.ResultsEveryOtherWeek) return;
            Session.InboxSettings.ResultsEveryOtherWeek = other;
            Session.SaveNow();
            OnPropertyChanged();
            CleanupNote = other ? "Your results arrive every other Monday." : "Your results arrive every Monday.";
        }
    }

    private static string Plural(int n, string word) => $"{n} {word}{(n == 1 ? "" : "s")}";

    private bool Shows(InboxMessage m) => Filter switch
    {
        "All" => true,
        "Needs reply" => InboxRules.IsQuestion(Session, m),
        _ => InboxRules.Group(m) == Filter,
    };

    partial void OnSelectedChanged(InboxItem? value)
    {
        CanDeleteSelected = value != null && Session.CanDelete(value.Message);
        OpenLetter(value);   // run 614
        if (value == null || value.IsRead) return;
        value.Message.Read = true;
        value.IsRead = true;
        int unread = Session.Inbox.Count(m => !m.Read);
        CanMarkAllRead = unread > 0;
        MarkAllReadTip = unread > 0 ? $"Mark {Plural(unread, "unread message")} as read" : "Nothing unread";
        Shell.RefreshHeader();
    }

    public override void Refresh()
    {
        var selectedId = Selected?.Message.Id;
        _refreshing = true;
        Team = Session.Employed ? Session.HumanTeam : null;
        Items.Clear();
        foreach (var m in Session.Inbox.Where(Shows)) { var it = MakeItem(m); it.DeleteCommand = DeleteSelectedCommand; Items.Add(it); }
        // K77 (run 501): a new visit opens on a question, else the newest message worth reading, else the newest message;
        // within a visit the message you're reading stays picked.
        if (_newVisit) { selectedId = null; _newVisit = false; Story = null; }   // run 614: a choice left open doesn't hide the question you came for
        var worth = Hardwood.Core.Guide.Assistant.WorthReading(Session).Select(m => m.Id).ToList();
        Selected = Items.FirstOrDefault(i => i.Message.Id == selectedId) ?? Items.FirstOrDefault(i => i.IsQuestion)   // run 343: a question first
            ?? worth.Select(id => Items.FirstOrDefault(i => i.Message.Id == id)).FirstOrDefault(i => i != null)
            ?? Items.OrderByDescending(i => i.Message.Date).ThenByDescending(i => i.Message.Id).FirstOrDefault();
        _refreshing = false;
        KeepStory();   // run 614
        CanDeleteSelected = Selected != null && Session.CanDelete(Selected.Message);
        int read = Session.Inbox.Count(m => m.Read && Session.CanDelete(m));
        DeleteReadLabel = read > 0 ? $"Delete read ({read})" : "Delete read";
        CanDeleteRead = read > 0;
        _deleteShownArmed = false;
        int shown = Items.Count(i => Session.CanDelete(i.Message));
        DeleteShownLabel = Filter == "All" ? $"Delete all ({shown})" : $"Delete these ({shown})";
        CanDeleteShown = shown > 0;
        int unread = Session.Inbox.Count(m => !m.Read);
        CanMarkAllRead = unread > 0;
        MarkAllReadTip = unread > 0 ? $"Mark {Plural(unread, "unread message")} as read" : "Nothing unread";
        EmptyText = Items.Count > 0 ? ""
            : Session.Inbox.Count == 0 ? "No messages. News, results and questions from your staff and board arrive here as the days go by."
            : $"No messages in \"{Filter}\". Pick \"All\" to see the other {Plural(Session.Inbox.Count, "message")}.";
        // Run 343: the chips and the one-line headline (as drawn).
        int waiting = InboxRules.Waiting(Session);
        bool urgent = InboxRules.Questions(Session).Any(d => InboxRules.DueToday(Session, d));
        // K77 (run 501): with nothing to answer, the header still names the mail Home and the assistant call worth reading.
        int unreadWorth = Hardwood.Core.Guide.Assistant.WorthReading(Session).Count(m => !m.Read);
        Headline = waiting > 0 ? $"{Plural(waiting, "message")} need{(waiting == 1 ? "s" : "")} your answer before the game moves on."
            : unreadWorth > 0 ? $"Nothing to answer. {Plural(unreadWorth, "unread message")} worth reading; results and world news can wait."
            : "Nothing to answer. Read the rest whenever you like.";
        HeadlineBrush = waiting == 0 ? InboxBrushes.Good : urgent ? InboxBrushes.Bad : InboxBrushes.Mixed;
        Chips.Clear();
        foreach (var c in InboxRules.Chips)
        {
            bool on = Filter == c, reply = c == "Needs reply" && waiting > 0;
            Chips.Add(new InboxChip(c, reply ? $"{c} · {waiting}" : c, on ? InboxBrushes.ChipOn : reply ? InboxBrushes.ReplyBg : InboxBrushes.ChipOff,
                on ? InboxBrushes.ChipOnInk : reply ? InboxBrushes.ReplyInk : InboxBrushes.ChipOffInk, on ? InboxBrushes.ChipOn : reply ? InboxBrushes.AmberBorder : InboxBrushes.ChoiceLine,
                new RelayCommand(() => Filter = c)));
        }
        var s = Session;
        var rec = s.MyRecord;
        int rank = s.MyRank;
        var hurt = s.HumanTeam.Roster.Where(p => p.IsHurt(s.Today)).ToList();
        // H15b (run 81): out of work, the summary isn't your old club's.
        if (!s.Employed) { Summary = "You are out of work · open jobs are on the Board page"; return; }
        // H325 (run 316): the header's title already names the club; the line starts with the record.
        Summary = $"{rec.Wins}-{rec.Losses}" + (rec.Games > 0 ? $" · {Ordinal(rank)} in the {s.MyTableName}" : "")
                  // College programs pay no wages (#307): the line read "wages $0.0M of a $0.0M budget".
                  + (s.InCollege || !s.Employed ? "" : $" · {s.MyBudgetLine}")
                  + (hurt.Count > 0 ? $" · Injured: {string.Join(", ", hurt.Select(p => $"{p.LastName} ({p.Injury!.DaysOut(s.Today)}d)"))}" : "");
    }

    /// <summary>The last reply in each message's talk panel (by message id), so it survives the refresh a talk causes.</summary>
    private readonly Dictionary<int, string> _talkReplies = new();

    private InboxItem MakeItem(InboxMessage m)
    {
        var d = Session.Media.ForMessage(m.Id);
        if (d == null || d.TeamId != Session.HumanTeam.Id)
            return Session.MessageSubject(m) is { } who ? TalkItem(m, who) : GameSession.IsMarketLetter(m) ? Market(m) : Plain(m);
        InboxItem? item = null;
        void Pick(int i)
        {
            if (!d.Open) return;
            item!.Outcome = Session.Answer(d.Id, i);
            Session.SaveNow();
            Shell.RefreshHeader();
            Refresh();
            Shell.Guide?.Refresh();
        }
        var answers = d.Options.Select((o, i) => new DecisionButton { Label = o.Label, Hint = o.Hint, Command = new RelayCommand(() => Pick(i), () => d.Open) }).ToList();
        var choices = d.Options.Select((o, i) =>
        {
            bool picked = d.Chosen == i;
            string tone = InboxRules.Tone(o.Hint);
            return new ChoiceButton
            {
                Label = picked ? "✓ " + o.Label : o.Label, Effect = o.Hint,
                EffectBrush = tone == "good" ? InboxBrushes.Good : tone == "bad" ? InboxBrushes.Bad : InboxBrushes.Mixed,
                Bg = picked ? InboxBrushes.PickedBg : InboxBrushes.ChoiceBg,
                Border = picked ? InboxBrushes.GreenBorder : d.Open ? InboxBrushes.ChoiceLine : InboxBrushes.Faded,
                Command = new RelayCommand(() => Pick(i), () => d.Open),
            };
        }).ToList();
        var (tag, bg, fg) = InboxRules.Tag(m);
        var (link, page) = InboxRules.Link(Session, m);
        item = new InboxItem
        {
            Message = m, IsRead = m.Read, Decision = d, Answers = answers,
            AssistantCommand = new RelayCommand(() =>
            {
                if (!d.Open) return;
                item!.Outcome = Session.LetAssistantAnswer(d.Id);
                Session.SaveNow(); Shell.RefreshHeader(); Refresh(); Shell.Guide?.Refresh();
            }, () => d.Open),
            Outcome = d.Outcome ?? "", Choices = choices,
            Tag = tag, TagBg = bg, TagFg = fg, IsQuestion = InboxRules.IsQuestion(Session, m), Urgent = InboxRules.IsQuestion(Session, m) && InboxRules.DueToday(Session, d),
            From = d.Kind == "press" ? "the press room" : "the locker room", CanDelete = Session.CanDelete(m),
            LinkText = link, LinkCommand = page != null ? new RelayCommand(() => Shell.Navigate(page)) : null,
            Week = GameSession.IsResultsTitle(m.Title) ? WeekOf(m) : null,
        };
        return item;
    }

    /// <summary>Run 343: a message with no question (results, news, reports): tag, link and delete, as drawn.</summary>
    private InboxItem Plain(InboxMessage m)
    {
        var (tag, bg, fg) = InboxRules.Tag(m);
        var (link, page) = InboxRules.Link(Session, m);
        return new InboxItem
        {
            Message = m, IsRead = m.Read, Tag = tag, TagBg = bg, TagFg = fg, CanDelete = Session.CanDelete(m),
            From = FromOf(m), LinkText = link, LinkCommand = page != null ? new RelayCommand(() => Shell.Navigate(page)) : null,
            Week = GameSession.IsResultsTitle(m.Title) ? WeekOf(m) : null,
        };
    }

    private string FromOf(InboxMessage m) => m.Category switch
    {
        "Game" or "Results" => "your assistant",
        "Board" => Session.InCollege ? "the athletic director" : "the owner",
        "Medical" or "Injury" => "the medical staff",
        "Staff" => "your staff",
        "World" or "International" => "around the world",
        "League" or "Awards" or "News" => "the league",
        "Recruiting" or "College" or "Scouting" or "Draft" => "your scouts",
        _ => "",
    };

    /// <summary>
    /// Run 343 (as drawn): the weekly results message as tiles (this week, the season, the top scorer), a row a game with
    /// its box score, and the knocks as amber chips; what else the message carries (recruiting, the world) stays as text.
    /// </summary>
    private WeekView? WeekOf(InboxMessage m)
    {
        var s = Session;
        int days = m.Title.StartsWith("Last two weeks") ? 14 : 7;
        // H434 (run 371): the games the message itself lists ("Mon Dec 28  W 101-99 …"), so the tile agrees with the title.
        var listed = m.Body.Split("\n\n")[0].Split('\n').Where(x => x.Contains("  W ") || x.Contains("  L ")).Select(x => x[..x.IndexOf("  ", StringComparison.Ordinal)]).ToHashSet();
        var games = s.MyGames().Where(g => g.Played && (listed.Count > 0
            ? g.Date <= m.Date && g.Date > m.Date.AddDays(-28) && listed.Contains($"{g.Date:ddd MMM d}")
            : g.Date < m.Date && g.Date >= m.Date.AddDays(-days))).ToList();
        if (games.Count == 0) return null;
        int w = games.Count(g => g.Won), l = games.Count - w;
        // "This week: 1-3 (10-7 in the league)": the season's record as the title gives it.
        string season = "", seasonLabel = "SEASON";
        int open = m.Title.IndexOf('('), close = m.Title.LastIndexOf(')');
        if (open > 0 && close > open)
        {
            var inside = m.Title[(open + 1)..close].Split(", ")[0];   // run 562: the league's own; the EuroLeague record may follow it
            int sp = inside.IndexOf(' ');
            season = sp > 0 ? inside[..sp] : inside;
            if (sp > 0) seasonLabel = inside[(sp + 1)..].ToUpperInvariant().Replace("IN THE ", "");
            if (seasonLabel.Length > 18) seasonLabel = "SEASON";
        }
        var lines = games.Select(g => g.Result).OfType<Hardwood.Core.Engine.GameResult>()
            .SelectMany(r => (r.Home.Team == s.HumanTeam ? r.Home : r.Away).Lines).GroupBy(x => x.Player)
            .Select(x => (p: x.Key, pts: x.Sum(y => y.Points))).OrderByDescending(x => x.pts).FirstOrDefault();
        var rows = games.Select(g =>
        {
            Hardwood.Core.Engine.PlayerLine? best = g.Result is { } r ? (r.Home.Team == s.HumanTeam ? r.Home : r.Away).Lines.OrderByDescending(x => x.Points).FirstOrDefault() : null;
            var res = g.Result;
            return new WeekGame
            {
                R = g.Won ? "W" : "L", RBg = g.Won ? InboxBrushes.Win : InboxBrushes.Loss, RFg = g.Won ? InboxBrushes.WinInk : InboxBrushes.White,
                Date = g.Date.ToString("ddd MMM d"), Opp = $"{g.At} {g.Opponent.City}", Score = $"{g.Us}-{g.Them}",
                Star = best != null ? $"{best.Player.Name} {best.Points} pts, {(best.Rebounds >= best.Assists ? $"{best.Rebounds} reb" : $"{best.Assists} ast")}" : "",
                Box = res != null ? new RelayCommand(() => Shell.ShowBoxScore(res)) : null,
            };
        }).ToList();
        // The message's own text after the game lines: knocks become chips, the rest (recruiting, the world) stays as text.
        var knocks = new List<string>();
        var rest = new List<string>();
        foreach (var block in m.Body.Split("\n\n"))
        {
            if (block.StartsWith("Knocks")) knocks.AddRange(block.Split('\n').Skip(1).Select(x => x.TrimStart('•', ' ')).Where(x => x.Length > 0));
            else if (block.StartsWith("Box scores are on")) continue;
            else if (block.Split('\n').All(x => x.Contains("  W ") || x.Contains("  L ") || x.Trim().Length == 0)) continue;
            else rest.Add(block);
        }
        return new WeekView
        {
            WeekRecord = $"{w}-{l}", WeekBrush = w > l ? InboxBrushes.Good : w < l ? InboxBrushes.Bad : InboxBrushes.White,
            SeasonRecord = season, SeasonLabel = seasonLabel, TopScorer = lines.p != null ? $"{lines.p.Name} · {lines.pts}" : "-",
            Games = rows, Knocks = knocks, Rest = string.Join("\n\n", rest),
        };
    }

    /// <summary>
    /// Danny, Dec 1: "'marcus cross would like a word' ok? so... what now?" The message is where you talk to him (the same
    /// topics as the Squad page) or ask a team leader to have a word, and the reply shows right under the buttons.
    /// </summary>
    private InboxItem TalkItem(InboxMessage m, Hardwood.Core.Model.Player p)
    {
        var s = Session;
        var blocked = Hardwood.Core.People.Talks.Unavailable(p, s.Today);
        string last = p.LastName;
        var topics = Hardwood.Core.People.Talks.Available(p, s.InCollege).Select(t => new TalkAction
        {
            Label = Hardwood.Core.People.Talks.Label(t),
            Tip = Hardwood.Core.People.Talks.Unavailable(p, t, s.Today) ?? (t == Hardwood.Core.People.TalkTopic.PromiseMinutes && s.AssistantRunsGames ? Hardwood.Core.Guide.RoomTalk.MinutesTip : $"Talk to {last}: {Hardwood.Core.People.Talks.Label(t).ToLowerInvariant()}"),
            Command = new RelayCommand(() =>
            {
                _talkReplies[m.Id] = s.Talk(p, t).Reply;
                Shell.RefreshHeader();
                Refresh();
                Shell.Guide.Refresh();   // run 601: the assistant's card about him is done
            }, () => Hardwood.Core.People.Talks.Unavailable(p, t, s.Today) == null),
        }).ToList();
        var leaderBlocked = s.LeaderTalkBlocked(p);
        var leader = leaderBlocked == null ? s.TeamLeader(p) : null;
        var leaderButton = new DecisionButton
        {
            Label = leader != null ? $"Ask {leader.LastName} to talk to him" : "Ask a team leader",
            Hint = s.LeaderTalkHint(p),
            Command = new RelayCommand(() =>
            {
                _talkReplies[m.Id] = s.AskLeaderToTalk(p).Reply;
                Shell.RefreshHeader();
                Refresh();
                Shell.Guide.Refresh();
            }, () => leaderBlocked == null),
        };
        var worst = Hardwood.Core.People.PeopleEngine.Factors(p, s.HumanTeam, s.MyRecord.Games > 0 ? s.MyRecord.WinPct : 0.5, s.MoodStats(p),
                s.League.Finance, s.Today, s.HumanLeague?.Profile.SalaryScale ?? 1, s.InCollege)
            .Where(x => x.effect < 0).OrderBy(x => x.effect).FirstOrDefault();
        string mood = $"Now: {Hardwood.Core.People.PeopleEngine.Mood(p.Morale).ToLower()} ({Hardwood.Core.People.PeopleEngine.MoraleShown(p.Morale)}/100)"
                      + (worst.reason != null ? $" · biggest worry: {worst.reason.ToLower()}" : "")
                      + (p.TradeRequested && !s.InCollege ? " · wants to leave" : "");
        var (tag, bg, fg) = InboxRules.Tag(m);
        return new InboxItem
        {
            Message = m, IsRead = m.Read, Subject = p, Tag = tag, TagBg = bg, TagFg = fg, From = p.Name, CanDelete = s.CanDelete(m),
            TalkHeading = $"Talk to {p.Name}",
            TalkMood = mood,
            TalkNote = blocked ?? (Hardwood.Core.Guide.RoomTalk.TopicFor(s, p) is { } say ? $"Your assistant says: \"I'd {Hardwood.Core.Guide.RoomTalk.Say(say)}.\" " : "") + "One talk a week. Personality matters: professionals take criticism well, hot-heads don't, and a broken promise costs his trust.",
            TalkButtons = topics,
            LeaderButton = leaderButton,
            OpenSquadCommand = new RelayCommand(() =>
            {
                Shell.OpenTalk(p);
            }),
            TalkReply = _talkReplies.TryGetValue(m.Id, out var said) ? said : "",
        };
    }

    private static string Ordinal(int n) => n % 100 is 11 or 12 or 13 ? $"{n}th" : (n % 10) switch { 1 => $"{n}st", 2 => $"{n}nd", 3 => $"{n}rd", _ => $"{n}th" };
}
