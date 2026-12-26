using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>K89 (run 532): Home's gold card for one of your proud moments (<see cref="GameSession.ProudMoments"/>): the message's
/// words without its lead, its first line, and a button that opens it.</summary>
public sealed record ProudCard(string Icon, string Title, string Sub, IRelayCommand Open)
{
    public static IReadOnlyList<ProudCard> Of(GameSession s, Action<int> open) => s.ProudMoments().Select(m =>
    {
        string? won = s.TitleWon(m);   // K82 (run 536): a league, continental or national title
        bool title = won != null || m.Title.StartsWith(GameSession.ChampionsLead, StringComparison.Ordinal);
        string words = won ?? m.Title[(title ? GameSession.ChampionsLead : GameSession.HonoursLead).Length..];
        // The body's first line; where that only repeats the title, the date is enough.
        string first = won != null && m.Category == "Game" && !m.Title.StartsWith(GameSession.PromotedLead, StringComparison.Ordinal) ? m.Title : m.Body.Split('\n')[0].Trim();
        return new ProudCard(title ? "Trophy" : "Award", char.ToUpperInvariant(words[0]) + words[1..], first.TrimEnd('.') == words ? $"{m.Date:MMM d}" : first,
            new RelayCommand(() => open(m.Id)));
    }).ToList();
}
