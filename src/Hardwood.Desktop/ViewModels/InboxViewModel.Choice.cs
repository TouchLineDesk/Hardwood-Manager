using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 614 (`danny-inbox-decisions-jan2`, step 1, a trial): opening a bid for your player, or a request to borrow him, shows it as one
/// full-page choice. Every other message reads as before.</summary>
public sealed partial class InboxViewModel
{
    /// <summary>The choice on screen; null shows the list and the reader.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasStory)), NotifyPropertyChangedFor(nameof(ShowList))] private ChoiceStory? _story;
    public bool HasStory => Story != null;
    public bool ShowList => Story == null;

    /// <summary>The letters he has gone back to the list from: they don't open again by themselves, only when he picks them.</summary>
    private readonly HashSet<int> _putAside = new();
    private bool _refreshing;
    /// <summary>The page has just been opened: its first message may open as a choice. Not after a delete, a filter or a day.</summary>
    private bool _openOne;

    private List<(IncomingBid? Bid, LoanOffer? Loan, int? Letter)> Open() =>
        Session.BidsToAnswer().Select(b => ((IncomingBid?)b, (LoanOffer?)null, Session.LetterOf(b)?.Id)).Concat(Session.RequestsToAnswer().Select(o => ((IncomingBid?)null, (LoanOffer?)o, Session.LetterOf(o)?.Id))).ToList();

    private static object Key(IncomingBid? b, LoanOffer? o) => (object?)b ?? o!;
    private static object Key(ChoiceStory s) => Key(s.Bid, s.Loan);

    private void Show(IncomingBid? bid, LoanOffer? loan, string side = "")
    {
        var story = bid != null ? new ChoiceStory(Session, bid) : new ChoiceStory(Session, loan!);
        story.Side = side;
        story.OnNext = NextStory;
        story.OnAnswered = AfterAnswer;
        story.OnBack = CloseStory;
        Story = story;
        FillChips();
    }

    private void FillChips()
    {
        if (Story is not { } st) return;
        var rest = Open().Where(x => !ReferenceEquals(Key(x.Bid, x.Loan), Key(st))).ToList();
        st.More = rest.Count > 0;
        st.Chips = rest.Select(x =>
        {
            var (bid, loan, _) = x;
            var p = Session.HumanTeam.Roster.First(q => q.Id == (bid?.PlayerId ?? loan!.PlayerId));
            var club = Session.FindTeam(bid?.FromTeamId ?? loan!.BorrowerId)!;
            return new ChoiceChip($"{p.LastName} · {ChoiceStory.ShortName(Session, club)}{(loan != null ? " loan" : "")}", new RelayCommand(() => Turn(bid, loan)));
        }).ToList();
    }

    /// <summary>Shows one of the open choices, with its letter picked in the list behind it.</summary>
    private void Turn(IncomingBid? bid, LoanOffer? loan)
    {
        var letter = bid != null ? Session.LetterOf(bid) : Session.LetterOf(loan!);
        _refreshing = true;
        if (letter != null)
        {
            _putAside.Remove(letter.Id);
            if (Items.All(i => i.Message.Id != letter.Id)) Filter = "All";
            Selected = Items.FirstOrDefault(i => i.Message.Id == letter.Id) ?? Selected;
        }
        _refreshing = false;
        Show(bid, loan);
    }

    /// <summary>The way in from Home and the assistant: the first bid (or loan request) that waits.</summary>
    public void OpenChoice(bool loanFirst = false)
    {
        var open = Open();
        if (open.Count == 0) return;
        var (bid, loan, _) = loanFirst ? open.FirstOrDefault(x => x.Loan != null) is { Loan: not null } l ? l : open[0] : open[0];
        Turn(bid, loan);
    }

    private void NextStory()
    {
        if (Open() is { Count: > 0 } open) { Turn(open[0].Bid, open[0].Loan); return; }
        Story = null;
        Refresh();
    }

    private void CloseStory()
    {
        if (Story is { MessageId: { } id }) _putAside.Add(id);
        Story = null;
    }

    private void AfterAnswer()
    {
        Shell.RefreshHeader();
        Refresh();
        Shell.Guide?.Refresh();
    }

    /// <summary>He picked a message in the list: a letter with an open bid or request opens as its choice.</summary>
    private void OpenLetter(InboxItem? item)
    {
        if (_refreshing) return;
        if (item == null) { Story = null; return; }
        _putAside.Remove(item.Message.Id);
        TryOpen(item);
    }

    private void TryOpen(InboxItem item)
    {
        var at = Open().Where(x => x.Letter == item.Message.Id).OrderByDescending(x => x.Bid?.Fee ?? 0).FirstOrDefault();
        if (at.Bid == null && at.Loan == null) Story = null; else Show(at.Bid, at.Loan);
    }

    /// <summary>After the list is filled again: an answered choice stays until he moves on or the day does, an open one is drawn from today's
    /// numbers, and one that has lapsed is put away.</summary>
    private void KeepStory()
    {
        if (Story is { } st)
        {
            _openOne = false;
            if (st.Answered && st.Day == Session.Today && Session.Employed) { FillChips(); return; }
            if (!st.Answered && Open().Any(x => ReferenceEquals(Key(x.Bid, x.Loan), Key(st)))) { Show(st.Bid, st.Loan, st.Side); return; }
            Story = null;
        }
        bool open = _openOne; _openOne = false;
        if (open && Selected is { } item && !_putAside.Contains(item.Message.Id)) TryOpen(item);
    }

    /// <summary>A bid's or a loan request's line in the list, its state over the reader, and the way back into the choice.</summary>
    private InboxItem Market(InboxMessage m)
    {
        var item = Plain(m);
        item.DecideCommand = new RelayCommand(() => { _putAside.Remove(m.Id); TryOpen(item); });
        if (Session.WhatBecameOf(m) is { } end) { item.MarketState = end.Short; item.Settled = end.Says; }
        else { item.CanDecide = true; item.MarketState = GameSession.AnswerBy(m) is { } by ? $"answer by {by.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}" : ""; }
        return item;
    }
}
