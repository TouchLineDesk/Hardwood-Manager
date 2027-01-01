using Hardwood.Core.Generation;
using Hardwood.Core.Graphics;
using Hardwood.Core.Names;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Bug run B14: names abroad with their own letters (H275).</summary>
public class BugRun14Tests
{
    /// <summary>The written form differs from the drawn one by its marks alone, so no clash check and no draw can tell them apart.</summary>
    [Fact]
    public void A_written_name_is_the_same_name()
    {
        int marked = 0;
        foreach (var nation in CountryNames.Countries.Concat(Heritages.All.SelectMany(h => h.Nationalities)).Distinct())
        {
            var (firsts, lasts) = Core.Jobs.Board.OwnerPool(nation);
            foreach (var f in firsts) Same(f, Written.First(nation, f));
            foreach (var l in lasts) Same(l, Written.Last(nation, l));
            Assert.Equal(lasts.Distinct().Count(), lasts.Select(l => Written.Last(nation, l)).Distinct().Count());
        }
        Assert.True(marked > 200, $"{marked}");

        void Same(string plain, string written)
        {
            Assert.Equal(plain, Written.Plain(written));
            Assert.Equal(RealNames.Key(plain), RealNames.Key(written));
            Assert.DoesNotContain('ı', written);   // the game's capitals leave it small
            Assert.Equal(written, written.Normalize());
            if (written != plain) marked++;
        }
    }

    [Fact]
    public void Men_abroad_are_written_as_their_country_writes_them()
    {
        Assert.Equal("Kozłowski", Written.Last("Poland", "Kozlowski"));
        Assert.Equal("Balčiūnas", Written.Last("Lithuania", "Balciunas"));
        Assert.Equal("Perić", Written.Last("Croatia", "Peric"));
        Assert.Equal("Kovačič", Written.Last("Slovenia", "Kovacic"));
        Assert.Equal("Yilmaz", Written.Last("Turkey", "Yilmaz"));
        Assert.Equal("Garcia", Written.Last("USA", "Garcia"));
        Assert.True(Written.Holds("Śląsk Wrocław", "wroclaw"));   // the start page's and the call-up's search
        Assert.True(Written.Holds("Nikola Jokić", "JOKI"));
        Assert.False(Written.Holds("Śląsk Wrocław", "krakow"));
        // Review: half an emoji used to throw, in a search, a save's name, a logo folder and a name pack.
        Assert.False(Written.Holds("Fenerbahçe", "🏀"));
        Assert.Equal("🏀 Kozlowski", Written.Plain("🏀 Kozłowski"));
        Assert.Equal("slask", LogoPack.Key("Śląsk 🏀"));
        Assert.Contains("Darío Torres", new HashSet<string>(Written.Same) { "Dario Torres" });

        var world = RealWorldData.NewWorld(31, 2026).World;
        var poles = world.Players.Where(p => p.Nationality == "Poland").ToList();
        Assert.Contains(poles, p => p.LastName.Contains('ł') || p.LastName.Contains('ń'));
        Assert.DoesNotContain(world.Players, p => p.LastName is "Kozlowski" or "Wisniewski" or "Balciunas" or "Lukosevicius");
        Assert.DoesNotContain(world.Clubs, t => t.Owner.Name.EndsWith("Kozlowski", StringComparison.Ordinal) || t.CoachName.EndsWith("Balciunas", StringComparison.Ordinal));
        // Nobody shares a name with another man, marks or no marks.
        var (_, sharing) = NameBook.Census(world.Players);
        Assert.Equal(0, sharing);
    }

    /// <summary>Whatever is picked by a club's name (crest, shops, beat writer) still gets the name it had until v0.625.0.</summary>
    [Fact]
    public void The_clubs_plain_names_are_the_ones_they_had()
    {
        var rows = RealClubs.Seeds().Select(s => $"{RealClubs.PlainName(s.City)}|{RealClubs.PlainName(s.Name)}|{RealClubs.PlainName(s.Full ?? "")}").Distinct().OrderBy(r => r, StringComparer.Ordinal).ToList();
        ulong h = 14695981039346656037UL;
        foreach (var r in rows) foreach (char c in r + "\n") h = unchecked((h ^ c) * 1099511628211UL);
        Assert.Equal("370 AFC1980A33661888", $"{rows.Count} {h:X}");
    }

    [Fact]
    public void An_older_careers_clubs_get_their_letters()
    {
        var (league, world) = RealWorldData.NewWorld(31, 2026);
        var club = world.Clubs.Single(t => t.Abbreviation == "ZAL");
        Assert.Equal("Žalgiris Kaunas", club.FullName);
        string Crest() => Core.Graphics.ClubIdentity.Frame(club) + Core.Graphics.ClubIdentity.Field(club) + Core.Graphics.ClubIdentity.ArtOf(club) + Core.Graphics.ClubIdentity.Kit(club); string crest = Crest();
        club.Name = "Zalgiris";                                   // as a save from before has it
        Assert.Equal("Žalgiris Kaunas", club.FullName);
        Assert.Equal(crest, Crest());
        Assert.Equal(0, RealClubs.Rename(world, league.Teams));   // not a made-up club's new name
        Assert.Equal("Žalgiris", club.Name);
        Assert.Equal("Kaunas", club.City);
        Assert.True(GameSession.IsDerby(club, world.Clubs.Single(t => t.Abbreviation == "RYT")));
        Assert.Equal(LogoPack.Key("Slask Wroclaw"), LogoPack.Key("Śląsk Wrocław"));
        Assert.Equal(LogoPack.Key("Dabrowa Gornicza"), LogoPack.Key("Dąbrowa Górnicza"));

        var pack = NamePack.Parse("""{ "clubs": { "Zalgiris Kaunas": { "city": "Kaunas", "name": "Greens" } } }""");
        try { pack.ApplyToClubs(league, world); Assert.Equal("Greens", club.Name); }
        finally { NamePack.ResetStatic(); }
    }
}

/// <summary>How big a board's print really is on screen, in pixels (H1076).</summary>
internal static class SmallPrint
{
    /// <summary>The words drawn smaller than <paramref name="least"/> px, with their size.</summary>
    public static List<string> Under(double least, Avalonia.Visual board, Avalonia.Visual window) =>
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(board).OfType<Avalonia.Controls.TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(t.Text))
            .Select(t => (Px: t.FontSize * (Avalonia.VisualExtensions.TransformToVisual(t, window)?.M22 ?? 1), t.Text)).Where(x => x.Px < least).Select(x => $"{x.Px:0.0} {x.Text}").ToList();
}
