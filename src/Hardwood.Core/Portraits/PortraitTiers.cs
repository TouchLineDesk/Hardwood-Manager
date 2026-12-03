namespace Hardwood.Core.Portraits;

/// <summary>One colour band of the portrait card: name, CA/PA range and the four palette colours.</summary>
public sealed record PortraitTier(string Name, int Lo, int Hi, string Dark, string Base, string Light, string Ink);

/// <summary>
/// The card tiers, NBA 2K MyTeam's ladder on current ability (Danny, Dec 3: "the tiers should match nba2ks way of doing the
/// player cards based on ca"). Replaces decision #31's six bands (Pearl … Ruby, Diamond for potential only) and the
/// roster's separate ten-tier list: one ladder for the card body, the CA and PA numbers and the roster's tier chip. Cut so
/// the real NBA spreads as 2K's does on day one (seed 2026: 1 Dark Matter, 2 Galaxy Opal, ~6 Pink Diamond, ~12 Diamond,
/// then ~15–25 a step down to Emerald; the rotation players Gold and Silver; college and the lower tiers mostly Bronze–Gold).
/// </summary>
public static class PortraitTiers
{
    public static readonly IReadOnlyList<PortraitTier> Bands = new[]
    {
        new PortraitTier("Bronze", 1, 94, "#240F03", "#8A4B22", "#E0A57A", "#FFF1E6"),
        new PortraitTier("Silver", 95, 109, "#2C3746", "#8C9DB1", "#F4F8FC", "#0F1724"),
        new PortraitTier("Gold", 110, 124, "#7A5200", "#E0AE12", "#FFF3A6", "#2A1C00"),
        new PortraitTier("Emerald", 125, 133, "#053D2E", "#0E8F62", "#7DF0C2", "#FFFFFF"),
        new PortraitTier("Sapphire", 134, 141, "#0B1F5C", "#1F4FC2", "#8FB4FF", "#FFFFFF"),
        new PortraitTier("Ruby", 142, 149, "#420606", "#A5161A", "#FF7A6B", "#FFFFFF"),
        new PortraitTier("Amethyst", 150, 157, "#2A0F52", "#6D34B3", "#C9A2FF", "#FFFFFF"),
        new PortraitTier("Diamond", 158, 164, "#20364F", "#A9DDF2", "#FFFFFF", "#0A1E30"),
        new PortraitTier("Pink Diamond", 165, 171, "#5A0F3A", "#E0559F", "#FFC2E2", "#FFFFFF"),
        new PortraitTier("Galaxy Opal", 172, 179, "#10123A", "#3E3A9E", "#8FF0E0", "#FFFFFF"),
        new PortraitTier("Dark Matter", 180, 200, "#07060D", "#2A1F45", "#E9DDFF", "#FFFFFF"),
    };

    /// <summary>The Diamond tier (the potential badge's holographic look starts here).</summary>
    public static PortraitTier Diamond => Bands.First(t => t.Name == "Diamond");

    /// <summary>Band for a rating; values outside every band fall into the top one (as the kit does).</summary>
    public static PortraitTier For(int value)
    {
        foreach (var t in Bands)
            if (value >= t.Lo && value <= t.Hi) return t;
        return Bands[^1];
    }

    public static PortraitTier Body(int currentAbility) => For(currentAbility);

    /// <summary>The potential's tier: the same ladder as the body.</summary>
    public static PortraitTier Badge(int potentialAbility) => For(potentialAbility);

    /// <summary>
    /// Run 302 (Danny's note `danny-playtest-dec3-v0287` E: "the ca number should be colored the current tier the player is
    /// followed by a divider / and the pa number should be colored the tier the player could achieve"): the colour a CA or PA
    /// number takes on the game's dark panels. Each is the tier's own hue, lifted where its card colour is too dark to read
    /// (Bronze's base is #8A4B22). Every ink is at least 4.5:1
    /// on the panel colour #161B22 (<c>Run302AbilityBadgeTests</c>).
    /// </summary>
    public static string NumberInk(PortraitTier t) => t.Name switch
    {
        "Bronze" => "#D08850",
        "Silver" => "#9DB0C6",
        "Gold" => "#F2BC00",
        "Emerald" => "#34D399",
        "Sapphire" => "#6EA8FF",
        "Ruby" => "#FF6B5E",
        "Amethyst" => "#BF94FA",
        "Diamond" => "#8FE6FF",
        "Pink Diamond" => "#FF8AC8",
        "Galaxy Opal" => "#5EEAD4",
        "Dark Matter" => "#F2ECFF",
        _ => "#E6EAF0",
    };

    /// <summary>The ink of a current-ability number: his body tier's (<see cref="Body"/>).</summary>
    public static string CaInk(int currentAbility) => NumberInk(Body(currentAbility));

    /// <summary>The ink of a potential number: the tier his potential reaches, Diamond at 180+ (<see cref="Badge"/>).</summary>
    public static string PaInk(int potentialAbility) => NumberInk(Badge(potentialAbility));
}
