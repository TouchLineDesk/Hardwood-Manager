namespace Hardwood.Core.Model;

/// <summary>2K-style card tiers mapped onto Current Ability bands. Colours are gradient stops as #RRGGBB.</summary>
public sealed record Tier(string Name, int MinCa, string Dark, string Light, string Accent)
{
    /// <summary>Danny, Dec 3: the same ladder as the cards (<see cref="Portraits.PortraitTiers"/>), so the roster's tier chip
    /// and the card never disagree.</summary>
    public static readonly Tier[] All = Portraits.PortraitTiers.Bands
        .Select(t => new Tier(t.Name, t.Lo == 1 ? 0 : t.Lo, t.Dark, t.Light, t.Light)).ToArray();   // review: Light is the chip under dark #111 text

    public static Tier ForCa(int ca)
    {
        var t = All[0];
        foreach (var x in All) if (ca >= x.MinCa) t = x;
        return t;
    }

    public Tier? Next => Array.IndexOf(All, this) is var i && i < All.Length - 1 ? All[i + 1] : null;
}
