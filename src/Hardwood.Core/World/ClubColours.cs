using Hardwood.Core.Model;

namespace Hardwood.Core.World;

/// <summary>
/// Run 376: clubs outside the NBA drew random colours, so Real Madrid played in brown. A real club abroad wears its own colours
/// where they are well known (as remembered; a wrong one is a one-letter fix), and every other club a pair picked by hand.
/// Colours only: no crest or kit is copied. Reads names and draws no random number.
/// </summary>
public static class ClubColours
{
    private static readonly Dictionary<char, string> Ink = new()
    {
        ['R'] = "#C8102E", ['N'] = "#0C2340", ['B'] = "#1450A0", ['L'] = "#5AAEE0", ['G'] = "#007A3D", ['D'] = "#0B4A2F", ['Y'] = "#FFD100", ['O'] = "#F26A21",
        ['K'] = "#14161A", ['W'] = "#F4F4F4", ['M'] = "#7A1F2E", ['P'] = "#5A2D82", ['S'] = "#A7ADB4", ['T'] = "#008C95", ['X'] = "#C9A24A", ['F'] = "#D6408B",
    };

    /// <summary>Code → main and second colour, by the club's own code in <see cref="RealClubs"/>.</summary>
    private static readonly Dictionary<string, string> Known = (
        "RMA:PW BCN:BR VLC:OK BAS:RN MLG:GP UCM:RN TFE:YK GCA:YB JOV:GK ZAR:RW MNR:RW BIO:KW GRX:RK AND:BY GRO:RW BUR:BX LUG:LW LLE:BW "
        + "FEN:NY EFS:BW GSY:RY BJK:KW TTK:BW KSK:GR TOF:BW BKO:NR PET:BR BSP:GW TZS:ML MKE:GK "
        + "PAN:GW OLY:RW AEK:YK PKS:KW ARI:YK PRS:BY PAT:OK IRA:BW PNI:BR MAR:YK RHO:BW "
        + "MLN:RW BOL:KW VEN:MX DSS:BW BSA:BW DER:KW TRE:KW VAR:RW REG:RW UDI:KW TRV:BW NAP:LW CRE:BW TRI:RW TPS:MW CNT:BW "
        + "PBK:NW ASV:KW MCO:RW SIG:RW LMS:OB NAN:GW JDA:FK JLB:RW CHO:RW CSP:GY BCM:OB LPO:GW ELC:RW NCY:RW SQB:NR "
        + "ABB:YB FCB:RW BAM:RW RUL:OK LUD:YK OLD:BY BON:FW HAM:NW FRA:BO WUR:RW CHE:OK BRA:YB JEN:BW ROS:TN MBC:NW VEC:OK HEI:BW "
        + "ZAL:GW RYT:RK NEP:BW LKB:RK SIA:YK UTE:BW WLV:KX JON:BW KED:GW "
        + "MTA:YB HTA:RW JER:RK HOL:PY HBS:RW NET:YB HER:BW GIL:RG RIS:OB "
        + "CZV:RW PTZ:KW BOR:RW CIB:BR KKS:YK CDO:GO KRK:GW BUD:BW IGO:RB MZT:RW ZAD:BW MEG:FK DXB:KX "
        + "CSK:RB ZEN:LB KZN:GW LOK:RG NNV:BW SMR:BW URM:KO AST:LY ENI:BW AVT:RB "
        + "WAR:GR WRO:GW GDY:YB SZC:BY ZIE:GW WLO:BW OST:YB SOP:YK LBN:RK CZS:KR "
        + "RIG:RW TLL:BW TAT:BW NYM:BW OPA:YB BRN:BW USK:BW OSN:RY ANT:RW SPI:GW LEU:RW GRN:BW LEI:YB "
        + "BBQ:BY SLO:BR ATE:GW MDP:BW BUE:GW QUI:BW OBR:NW RSR:RW CMD:GW CRR:BW LAN:MW OLA:RW PRA:RW "
        + "SPF:RK RIO:RK FRN:BW MTC:BW CTH:KW BOT:KW VAS:KR FBC:BR PIN:BW PAO:RW BAU:OK "
        + "CGS:OK BYM:BY PON:RK MAY:GR ARE:YK GUA:OB QBR:RW CAR:KX MTY:KY DOR:KX "
        + "SYD:PY MEL:BW SEM:KG PER:RK ADL:NR BNE:BY CNS:OK TAS:DY ILW:RW NZB:KL "
        + "LIA:BW ZJL:OK BJD:BW SHA:OB TKY:RK CHB:RK UTS:NY OKI:KX OSA:PK KAW:RK SEN:YK HOK:DY HIR:OK AKI:FK "
        + "SEO:RK SST:BW CWN:RY DAE:BY SMB:RY BGS:RW TNT:BY MRL:OK BLW:KW "
        + "CAI:RW ALX:GW TUN:RW MNT:BW LUA:YB STM:GR").Split(' ').ToDictionary(x => x[..^3], x => x[^2..]);

    private static readonly string[] Pairs =
        "NL KO DW PY MW NY TW RN BO GX KR NR DO PX MX TK BW KY LN GW OK NW RW KT DY MS PS BY".Split(' ');

    /// <summary>A real club's own colours, or null when they aren't listed.</summary>
    public static (string Primary, string Secondary)? Real(Team t) =>
        RealClubs.Of(t) is { } seed && Known.TryGetValue(seed.Abbr, out var k) ? (Ink[k[0]], Ink[k[1]]) : null;

    /// <summary>Dress the clubs outside the NBA: real clubs in their colours; in a new world the others in a hand-picked pair.</summary>
    public static void Dress(GameWorld world, bool others)
    {
        foreach (var t in world.Clubs.Where(t => GLeagueClubs.Of(t) == null))
        {
            if (Real(t) is { } c) (t.PrimaryColor, t.SecondaryColor) = c;
            else if (others) { var p = Pairs[Graphics.ClubIdentity.Pick(t, "colours", Pairs.Length)]; (t.PrimaryColor, t.SecondaryColor) = (Ink[p[0]], Ink[p[1]]); }
        }
    }
}
