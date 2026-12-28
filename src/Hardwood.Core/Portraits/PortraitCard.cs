using Hardwood.Core.Model;

namespace Hardwood.Core.Portraits;

/// <summary>Team crest drawn bottom-left on a card (the game's own TeamLogo design).</summary>
/// <remarks><see cref="LogoFile"/> is an image from the logo pack that replaces the drawn crest.</remarks>
public sealed record CrestSpec(string Abbreviation, string PrimaryColor, string SecondaryColor, int LogoStyle, string? LogoFile = null, string Art = "", string Frame = "", string Field = "")
{
    public static CrestSpec Of(Team t, Func<Team, string?>? logoOf = null) => new(t.Abbreviation, t.PrimaryColor, t.SecondaryColor, t.LogoStyle, logoOf?.Invoke(t),
        Graphics.ClubIdentity.ArtOf(t), Graphics.ClubIdentity.Frame(t), Graphics.ClubIdentity.Field(t));
}

/// <summary>The club jersey a player wears on his card (decision #351): colours from the club, a number that stays his.</summary>
public sealed record JerseySpec(string PrimaryColor, string SecondaryColor, int Number)
{
    /// <summary>Common basketball numbers; each player keeps the same one (picked from his id).</summary>
    private static readonly int[] Numbers = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 20, 21, 22, 23, 24, 25, 30, 31, 32, 33, 34, 35, 40, 41, 42, 44, 45, 50, 55 };

    public static int NumberFor(int playerId) => Numbers[First(playerId)];

    private static int First(int playerId) => (int)((uint)(playerId * 2654435761u) % (uint)Numbers.Length);

    /// <summary>Every number, his own first and then the ones after it (for a club where his is taken).</summary>
    public static IEnumerable<int> From(int playerId) => Enumerable.Range(0, Numbers.Length).Select(i => Numbers[(First(playerId) + i) % Numbers.Length]);

    public static JerseySpec Of(Team t, int playerId) => new(t.PrimaryColor, t.SecondaryColor, NumberFor(playerId));
}

/// <summary>Visual run V4: what a pixel card's man is worked out from (<see cref="PlayerLook"/>), copied on the game's thread so the card can be drawn on another.</summary>
public sealed record LookSeed(Ethnicity Group, int Age, int HeightCm, int WeightKg)
{
    public static LookSeed Of(Player p, DateOnly on) => new(p.Ethnicity, p.Age(on), p.HeightCm, p.WeightKg);
}

/// <summary>Everything that decides how one player's portrait card looks.</summary>
/// <param name="Seed">Visual run V4: set on a pixel card, which needs no face; null on a card with a face or a photo.</param>
/// <param name="Photo">A real photo (Danny's graphics pack) used instead of the generated face; it already shows the jersey.</param>
/// <param name="FirstName">The name plate's small line (#1036); with <paramref name="LastName"/> and <paramref name="Position"/>.</param>
public sealed record PortraitCard(int PlayerId, int CurrentAbility, int PotentialAbility, CrestSpec? Crest, DraftRecord? Draft, string FaceFile,
    JerseySpec? Jersey = null, string? Photo = null, string? FirstName = null, string? LastName = null, string? Position = null, LookSeed? Seed = null)
{
    /// <summary>
    /// Changes whenever the rendered image would change: body/badge tier, the POT number, crest,
    /// draft stamp, face, or the renderer's design version. A card is re-rendered when its key differs.
    /// </summary>
    public string Key(int rendererVersion)
    {
        var body = PortraitTiers.Body(CurrentAbility).Name;
        var badge = PortraitTiers.Badge(PotentialAbility).Name;
        var crest = Crest is { } c ? $"{c.Abbreviation}/{c.PrimaryColor}/{c.SecondaryColor}/{c.LogoStyle}{LogoStamp(c.LogoFile)}{(c.LogoFile == null && c.Art.Length > 0 ? $"/{c.Art}/{c.Frame}/{c.Field}" : "")}" : "-";
        var draft = Draft is { } d ? $"{d.Year}/{d.Round}/{d.Pick}" : "-";
        var kit = Jersey is { } j ? $"{j.PrimaryColor}/{j.SecondaryColor}/{j.Number}" : "-";
        var photo = Photo != null ? LogoStamp(Photo) : "-";
        var plate = LastName != null ? $"{FirstName}/{LastName}/{Position}" : "-";
        return $"v{rendererVersion}|{body}|{badge}|{PotentialAbility}|{crest}|{draft}|{FaceFile}|{kit}|{photo}|{plate}";
    }

    /// <summary>A logo file's name and last write time, so replacing a logo redraws the cards.</summary>
    private static string LogoStamp(string? file)
    {
        if (file == null) return "";
        try { return $"/{Path.GetFileName(file)}@{File.GetLastWriteTimeUtc(file).Ticks}"; }
        catch (Exception) { return "/" + Path.GetFileName(file); }
    }

    /// <summary>
    /// Cards for every player who shows a portrait: rostered players (with their team's crest),
    /// free agents and draft prospects (no crest), and players of clubs outside the NABL (with their club's crest). Retired players keep their last card.
    /// Players without a face are skipped (they keep the procedural avatar).
    /// </summary>
    /// <param name="jerseys">Dress rostered players in their club's jersey (#351).</param>
    /// <param name="photoOf">A real photo for a player, if any (#350).</param>
    /// <param name="pixelsOn">Visual run V4: draw them in pixels, as old as they are that day. Everyone gets a card then, with a face or without.</param>
    public static List<PortraitCard> For(League league, IEnumerable<Player>? prospects, IEnumerable<Team>? worldClubs = null, Func<Team, string?>? logoOf = null,
        bool jerseys = false, Func<Player, string?>? photoOf = null, DateOnly? pixelsOn = null)
    {
        var cards = new List<PortraitCard>();
        PortraitCard Card(Player p, CrestSpec? crest, Team? t) => One(p, crest, t, jerseys, photoOf, pixelsOn);
        foreach (var t in league.Teams)
        {
            var crest = CrestSpec.Of(t, logoOf);
            foreach (var p in t.Roster)
                if (p.FaceFile != null || pixelsOn != null) cards.Add(Card(p, crest, t));
        }
        foreach (var p in league.FreeAgents.Concat(prospects ?? Enumerable.Empty<Player>()))
            if (p.FaceFile != null || pixelsOn != null) cards.Add(Card(p, null, null));
        // Clubs outside the NABL come last, so your own league's cards are drawn first.
        foreach (var t in worldClubs ?? Enumerable.Empty<Team>())
        {
            var crest = CrestSpec.Of(t, logoOf);
            foreach (var p in t.Roster)
                if (p.FaceFile != null || pixelsOn != null) cards.Add(Card(p, crest, t));
        }
        return cards;
    }

    /// <summary>One man's card: in his club's jersey, or (no club) a plain one.</summary>
    public static PortraitCard One(Player p, CrestSpec? crest, Team? t, bool jerseys, Func<Player, string?>? photoOf, DateOnly? pixelsOn) =>
        new(p.Id, p.CurrentAbility, p.PotentialAbility, crest, p.Draft, p.FaceFile ?? "", jerseys && t != null ? JerseySpec.Of(t, p.Id) : null, photoOf?.Invoke(p),
          p.FirstName, p.LastName, p.PrimaryPosition.ToString(), pixelsOn is { } on ? LookSeed.Of(p, on) : null);
}
