using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Controls;

/// <summary>A team's name that opens its team page when clicked (anywhere a team is listed).</summary>
public sealed class TeamLink : Button
{
    protected override Type StyleKeyOverride => typeof(Button);

    public static readonly StyledProperty<Team?> TeamProperty = AvaloniaProperty.Register<TeamLink, Team?>(nameof(Team));
    /// <summary>Text to show instead of the full name (e.g. the abbreviation).</summary>
    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<TeamLink, string?>(nameof(Text));
    /// <summary>Put a college program's Top 25 rank before its name ("#5 Duke", #528). Off where the rank has its own column.</summary>
    public static readonly StyledProperty<bool> ShowRankProperty = AvaloniaProperty.Register<TeamLink, bool>(nameof(ShowRank), true);

    public Team? Team { get => GetValue(TeamProperty); set => SetValue(TeamProperty, value); }
    public string? Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public bool ShowRank { get => GetValue(ShowRankProperty); set => SetValue(ShowRankProperty, value); }

    /// <summary>H868 (run 556): a long name takes a second line instead of being cut, as <see cref="PlayerLink.Wrap"/>. Set it before the team.</summary>
    public bool Wrap { get; set; }
    /// <summary>H663 (run B4): in a table row, which has one line, a name too long for its column ends in "…" (the tooltip has it whole). Set it
    /// before the team.</summary>
    public bool Trim { get; set; }

    public TeamLink()
    {
        Classes.Add("link");
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TeamProperty || change.Property == TextProperty || change.Property == ShowRankProperty)
        {
            var name = Text ?? Team?.FullName ?? "";
            string text = ShowRank && Team != null ? CollegeRank.Prefix(Team, name) : name;
            Content = Wrap ? new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap } : Trim ? new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis } : text;
            ToolTip.SetTip(this, Team == null ? null : $"Open {Team.FullName}");
        }
    }

    protected override void OnClick()
    {
        base.OnClick();
        if (Team != null && TopLevel.GetTopLevel(this)?.DataContext is MainViewModel shell) shell.ShowTeam(Team);
    }
}

/// <summary>
/// A player's name that opens his profile card when clicked. Run 342 (queue item 1, Danny's
/// `danny-player-names-open-profile-dec5`): every player name is a link, gold with a dotted underline, and opens the profile
/// card over the page without losing your place (<see cref="MainViewModel.ShowPlayerCard"/>); the card's "Open his full
/// profile" goes on to the Player page.
/// </summary>
public sealed class PlayerLink : Button
{
    protected override Type StyleKeyOverride => typeof(Button);

    public static readonly StyledProperty<Player?> PlayerProperty = AvaloniaProperty.Register<PlayerLink, Player?>(nameof(Player));
    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<PlayerLink, string?>(nameof(Text));

    public Player? Player { get => GetValue(PlayerProperty); set => SetValue(PlayerProperty, value); }
    public string? Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    /// <summary>Run 361: a long name takes a second line instead of being cut (cards).</summary>
    public bool Wrap { get => _label.TextWrapping == TextWrapping.Wrap; set => _label.TextWrapping = value ? TextWrapping.Wrap : TextWrapping.NoWrap; }

    /// <summary>The link's gold (the mock-up's #F3D892) and its dotted underline.</summary>
    public static readonly IBrush Gold = new ImmutableSolidColorBrush(Color.Parse("#F3D892"));
    private static readonly IBrush Underline = new ImmutableSolidColorBrush(Color.Parse("#6B7383"));

    private readonly TextBlock _label = new()
    {
        TextTrimming = TextTrimming.CharacterEllipsis,
        // Run 581: a name that measures a whole pixel and a rounding error (91.00000000000001) gets a 91-pixel box, and a wrapping label then
        // loses its last word ("Amari Caldwell" read "Amari"). A hair of spacing keeps text off that edge.
        LetterSpacing = 0.0001,
    };

    public PlayerLink()
    {
        Classes.Add("link");
        Classes.Add("playerLink");
        Cursor = new Cursor(StandardCursorType.Hand);
        _label.TextDecorations = new TextDecorationCollection
        {
            new TextDecoration { Location = TextDecorationLocation.Underline, Stroke = Underline, StrokeThickness = 1, StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 1, 2 }, StrokeOffset = 2, StrokeOffsetUnit = TextDecorationUnit.Pixel },
        };
        Content = _label;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PlayerProperty || change.Property == TextProperty)
        {
            _label.Text = Text ?? Player?.Name ?? "";
            // Bug list H3: a name with no player behind it (a leader who has left the game) is greyed out with the
            // reason instead of a link that does nothing.
            IsEnabled = Player != null;
            ToolTip.SetShowOnDisabled(this, true);
            ToolTip.SetTip(this, Player == null
                ? (string.IsNullOrEmpty(Text) ? null : "He has left the game world, so there's no page to open.")
                : $"Open {Player.Name}'s profile");
        }
    }

    protected override void OnClick()
    {
        base.OnClick();
        // Review (run 342): a name in a table also picks its row, as a click on the row did before the name became a link,
        // so a page's "Release selected", "Draft" or talks panel still follows the player you clicked.
        if (this.FindAncestorOfType<DataGridRow>() is { } row && row.FindAncestorOfType<DataGrid>() is { } grid && row.DataContext != null)
            grid.SelectedItem = row.DataContext;
        if (Player != null && TopLevel.GetTopLevel(this)?.DataContext is MainViewModel shell) shell.ShowPlayerCard(Player);
    }
}
