using System.Globalization;
using Hardwood.Core.International;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V21 (`claude/danny-pixel-100-ideas-dec28.md`, I1): the real flag of every nation the game knows, drawn in code at any size: stripes, crosses, stars and simple shapes, with a coat of arms as a few blocks of its own
/// colours. A nation without one here (Chinese Taipei plays under its federation's flag, as in <see cref="Flags"/>) keeps its letters.
/// </summary>
public static class PixelNation
{
    // A flag is a list of shapes, each over the one before; it is 1.5 across and 1 deep. Colours are three or six hex digits.
    //   H, V  stripes down or across, "colour*weight"          T  colour x               a triangle at the hoist, its point at x
    //   N     colour x half: a cross, upright at x             X  colour half             a cross from corner to corner
    //   O     colour x y r: a disc                             A  colour x y r half       a ring
    //   S     colour x y r [turn] [points]: a star             M  colour x y r dx r2      a crescent: a disc less one beside it
    //   R     colour x y w h                                   P  colour x,y x,y ...      any shape
    //   Z     colour x deep teeth: a toothed hoist             D  colour x y w h          a field of stars, one pixel each
    // After "|": the same flag for the smallest sizes, where thin stripes and arms would only be noise.
    private const string Flag = @"
USA H b22234*1 fff*1 b22234*1 fff*1 b22234*1 fff*1 b22234*1 fff*1 b22234*1 fff*1 b22234*1 fff*1 b22234*1;R 3c3b6e 0 0 .62 .54;D fff 0 0 .62 .54|H b22234 fff b22234 fff b22234;R 3c3b6e 0 0 .62 .6
CAN V d52b1e*1 fff*2 d52b1e*1;P d52b1e .75,.14 .82,.28 .9,.25 .87,.44 .97,.36 1,.44 1.09,.42 1.05,.54 1.1,.58 .92,.72 .93,.78 .77,.76 .77,.9 .73,.9 .73,.76 .57,.78 .58,.72 .4,.58 .45,.54 .41,.42 .5,.44 .53,.36 .63,.44 .6,.25 .68,.28|V d52b1e*1 fff*2 d52b1e*1;P d52b1e .75,.2 1.02,.5 .75,.8 .48,.5
ARG H 74acdf fff 74acdf;O f6b40e .75 .5 .12;O 85340a .75 .5 .04
BRA H 009b3a;P fedf00 .75,.08 1.4,.5 .75,.92 .1,.5;O 002776 .75 .5 .24;P fff .53,.42 .75,.43 .98,.56 .97,.63 .75,.5 .52,.48|H 009b3a;P fedf00 .75,.08 1.4,.5 .75,.92 .1,.5;O 002776 .75 .5 .26
URU H fff 0038a8 fff 0038a8 fff 0038a8 fff 0038a8 fff;R fff 0 0 .55 .55;S fcd116 .27 .28 .23 0 8;O fcd116 .27 .28 .14;O 7b3f00 .27 .28 .05|H fff 0038a8 fff 0038a8 fff;R fff 0 0 .6 .6;O fcd116 .28 .3 .2
DOM H 002d62 ce1126;R ce1126 .75 0 .75 .5;R 002d62 .75 .5 .75 .5;N fff .75 .1;O 006a4e .75 .5 .09;R ce1126 .71 .46 .08 .08
PUR H ed0000 fff ed0000 fff ed0000;T 0050f0 .86;S fff .29 .5 .19
MEX V 006847 fff ce1126;O 8c6a3a .75 .48 .12;R 3f8a4a .66 .6 .18 .06;R 5a3f20 .72 .4 .07 .13
BAH H 00abc9 fae042 00abc9;T 111 .8
JAM H 009b3a;P 111 0,0 .75,.5 0,1;P 111 1.5,0 .75,.5 1.5,1;X fed100 .09
HAI H 00209f d21034;R fff .55 .33 .4 .34;R 016a16 .62 .52 .26 .1;R 016a16 .72 .38 .06 .16;R f1b517 .66 .48 .06 .06;R d21034 .8 .46 .06 .07
VEN H ffcc00 00247d cf142b;S fff .47 .58 .05;S fff .53 .49 .05;S fff .61 .43 .05;S fff .7 .4 .05;S fff .8 .4 .05;S fff .89 .43 .05;S fff .97 .49 .05;S fff 1.03 .58 .05|H ffcc00 00247d cf142b;R fff .6 .46 .3 .08
COL H fcd116*2 003893*1 ce1126*1
CHI H fff d52b1e;R 0039a6 0 0 .5 .5;S fff .25 .26 .17
PAN H fff fff;R da121a .75 0 .75 .5;R 072357 0 .5 .75 .5;S 072357 .37 .26 .17;S da121a 1.12 .76 .17
CUB H 002a8f fff 002a8f fff 002a8f;T cb1515 .86;S fff .29 .5 .19
PAR H d52b1e fff 0038a8;A 3f8a4a .75 .5 .12 .035;O fedf00 .75 .5 .05
PER V d91023 fff d91023
ECU H ffdd00*2 034ea2*1 ed1c24*1;O 7a5a30 .75 .24 .1;R 5a3f20 .54 .16 .42 .07;O 6fb6e0 .75 .5 .18;R 3f8a4a .62 .5 .26 .12;A c99a2e .75 .5 .19 .03
TTO H ce1126;P fff .08,0 .6,0 1.42,1 .9,1;P 111 .18,0 .5,0 1.32,1 1,1
ISV H fff;O f4c53a .75 .32 .09;P f4c53a .3,.24 .7,.42 .7,.62 .45,.5;P f4c53a 1.2,.24 .8,.42 .8,.62 1.05,.5;R a60032 .64 .42 .22 .3;R fff .69 .5 .03 .22;R fff .78 .5 .03 .22;R 0050f0 .64 .4 .22 .1;P 0050f0 .1,.4 .16,.4 .2,.56 .24,.4 .3,.4 .22,.7 .18,.7;R 0050f0 1.27 .4 .06 .3
NCA H 0067c6 fff 0067c6;P c8a96a .75,.38 .88,.61 .62,.61;P 3f8a4a .75,.46 .83,.59 .67,.59
CRC H 002b7f*1 fff*1 ce1126*2 fff*1 002b7f*1
HON H 18c3df fff 18c3df;S 18c3df .75 .5 .08;S 18c3df .52 .42 .08;S 18c3df .98 .42 .08;S 18c3df .52 .6 .08;S 18c3df .98 .6 .08|H 18c3df fff 18c3df;O 18c3df .75 .5 .09;O 18c3df .45 .5 .09;O 18c3df 1.05 .5 .09
SRB H c6363c 0c4076 fff;P c6363c .39,.3 .7,.3 .7,.62 .545,.78 .39,.62;P fff .45,.38 .5,.42 .545,.34 .59,.42 .64,.38 .64,.56 .545,.72 .45,.56;R c6363c .51 .48 .07 .1;R edb92e .45 .17 .19 .11
CRO H ff0000 fff 171796;P fff .55,.22 .95,.22 .95,.62 .75,.8 .55,.62;R ff0000 .55 .22 .1 .13;R ff0000 .75 .22 .1 .13;R ff0000 .65 .35 .1 .13;R ff0000 .85 .35 .1 .13;R ff0000 .55 .48 .1 .13;R ff0000 .75 .48 .1 .13;R ff0000 .67 .61 .08 .11;R 0093dd .55 .12 .4 .1|H ff0000 fff 171796;R ff0000 .55 .25 .4 .45;R fff .65 .4 .2 .16
SLO H fff 005da4 ed1c24;P 005da4 .24,.18 .56,.18 .56,.42 .4,.56 .24,.42;P fff .4,.24 .52,.42 .4,.5 .28,.42;A ed1c24 .4 .34 .22 .0
BIH H 002395;P fecb00 .42,0 1.4,0 1.4,1;S fff .3 .02 .07;S fff .42 .15 .07;S fff .54 .28 .07;S fff .66 .41 .07;S fff .78 .54 .07;S fff .9 .67 .07;S fff 1.02 .8 .07;S fff 1.14 .93 .07|H 002395;P fecb00 .42,0 1.4,0 1.4,1;P fff .26,0 .36,0 1.26,1 1.16,1
MNE H d3ae3b;R c40308 .08 .08 1.34 .84;O d3ae3b .75 .5 .2;P d3ae3b .42,.3 .7,.44 .7,.66 .5,.62;P d3ae3b 1.08,.3 .8,.44 .8,.66 1,.62;R d3ae3b .7 .2 .1 .1;R 1d5e91 .7 .46 .1 .14
MKD H d20000;P ffe600 0,0 .2,0 .75,.5;P ffe600 1.5,0 1.3,0 .75,.5;P ffe600 0,1 .2,1 .75,.5;P ffe600 1.5,1 1.3,1 .75,.5;P ffe600 .66,0 .84,0 .75,.5;P ffe600 .66,1 .84,1 .75,.5;P ffe600 0,.38 0,.62 .75,.5;P ffe600 1.5,.38 1.5,.62 .75,.5;O d20000 .75 .5 .24;O ffe600 .75 .5 .18
FRA V 002395 fff ed2939
GER H 111 dd0000 ffce00
AUT H c8102e fff c8102e
ESP H aa151b*1 f1bf00*2 aa151b*1;R aa151b .38 .38 .22 .26;R f1bf00 .43 .44 .06 .08;R fff .5 .44 .06 .08;R c9a24a .42 .3 .14 .08;R e8e2d0 .32 .4 .04 .24;R e8e2d0 .62 .4 .04 .24
ITA V 009246 fff ce2b37
GRE H 0d5eaf fff 0d5eaf fff 0d5eaf fff 0d5eaf fff 0d5eaf;R 0d5eaf 0 0 .56 .556;R fff .225 0 .11 .556;R fff 0 .222 .56 .112|H 0d5eaf fff 0d5eaf fff 0d5eaf;R 0d5eaf 0 0 .62 .6;R fff .22 0 .18 .6;R fff 0 .2 .62 .2
TUR H e30a17;M fff .55 .5 .26 .07 .2;S fff .92 .5 .13 -90
ISR H fff;R 0038b8 0 .1 1.5 .14;R 0038b8 0 .76 1.5 .14;P 0038b8 .75,.28 .95,.62 .55,.62;P 0038b8 .75,.72 .95,.38 .55,.38;P fff .75,.4 .84,.55 .66,.55;P fff .75,.6 .84,.45 .66,.45
FIN H fff;N 003580 .5 .14
SWE H 006aa7;N fecc00 .52 .1
NOR H ef2b2d;N fff .5 .14;N 002868 .5 .07
DEN H c60c30;N fff .5 .08
LTU H fdb913 006a44 c1272d
LAT H 9e3039*2 fff*1 9e3039*2
EST H 0072ce 111 fff
UKR H 0057b7 ffd700
GEO H fff;N ff0000 .75 .1;R ff0000 .3 .13 .07 .22;R ff0000 .225 .205 .22 .07;R ff0000 1.13 .13 .07 .22;R ff0000 1.055 .205 .22 .07;R ff0000 .3 .65 .07 .22;R ff0000 .225 .725 .22 .07;R ff0000 1.13 .65 .07 .22;R ff0000 1.055 .725 .22 .07
BEL V 111 fae042 ed2939
NED H ae1c28 fff 21468b
POL H fff dc143c
CZE H fff d7141a;T 11457e .75
POR V 006600*2 ff0000*3;O ffcc00 .6 .5 .22;P ff0000 .47,.34 .73,.34 .73,.58 .6,.7 .47,.58;P fff .52,.39 .68,.39 .68,.56 .6,.63 .52,.56;R 003399 .57 .43 .06 .12
SUI H ff0000;R fff .65 .2 .2 .6;R fff .45 .4 .6 .2
GBR H 012169;X fff .11;X c8102e .04;N fff .75 .17;N c8102e .75 .1
IRL V 169b62 fff ff883e
HUN H cd2a3e fff 436f4d
SVK H fff 0b4ea2 ee1c25;P fff .3,.22 .74,.22 .74,.6 .52,.86 .3,.6;P ee1c25 .33,.25 .71,.25 .71,.59 .52,.81 .33,.59;R fff .49 .3 .06 .34;R fff .42 .36 .2 .05;R fff .39 .46 .26 .05;P 0b4ea2 .37,.66 .45,.6 .52,.66 .59,.6 .67,.66 .52,.8
BUL H fff 00966e d62612
ROU V 002b7f fcd116 ce1126
ISL H 02529c;N fff .5 .13;N dc1e35 .5 .065
CYP H fff;P d57800 .45,.42 .62,.38 .75,.36 .9,.28 1.08,.16 1,.32 .98,.42 .86,.5 .7,.58 .56,.56;P 4e5b31 .5,.68 .75,.8 .73,.84 .48,.74;P 4e5b31 1,.68 .75,.8 .77,.84 1.02,.74
RUS H fff 0039a6 d52b1e
BLR H ce1720*2 007c30*1;R fff 0 0 .2 1;P ce1720 .1,.02 .18,.12 .1,.22 .02,.12;P ce1720 .1,.27 .18,.37 .1,.47 .02,.37;P ce1720 .1,.52 .18,.62 .1,.72 .02,.62;P ce1720 .1,.77 .18,.87 .1,.97 .02,.87
SEN V 00853f fdef42 e31b23;S 00853f .75 .5 .2
CMR V 007a5e ce1126 fcd116;S fcd116 .75 .5 .18
NGR V 008751 fff 008751
MLI V 14b53a fcd116 ce1126
COD H 007fff;P f7d618 0,.72 0,1 .28,1 1.5,.28 1.5,0 1.22,0;P ce1021 0,.8 0,1 .18,1 1.5,.2 1.5,0 1.32,0;S f7d618 .27 .27 .2
EGY H ce1126 fff 111;P c09300 .75,.36 .79,.4 .78,.44 .88,.4 .87,.6 .8,.56 .79,.62 .84,.66 .66,.66 .71,.62 .7,.56 .63,.6 .62,.4 .72,.44 .71,.4
TUN H e70013;O fff .75 .5 .27;M e70013 .74 .5 .19 .06 .15;S e70013 .81 .5 .1 -90
MAR H c1272d;S 006233 .75 .51 .24;S c1272d .75 .51 .1
ANG H cc092f 111;A ffcb00 .74 .46 .22 .055;P cc092f .3,.1 .7,.1 .7,.5 .3,.5;P 111 .3,.5 .66,.5 .66,.6 .3,.7;P ffcb00 .5,.62 .55,.57 1,.78 .95,.85;S ffcb00 .72 .4 .1
RWA H 00a1de*2 fad201*1 20603d*1;S fad201 1.2 .25 .17 0 12;O fad201 1.2 .25 .1
RSA H de3831 002395;P fff 0,0 .2,0 .82,.34 1.5,.34 1.5,.66 .82,.66 .2,1 0,1;P 007a4d 0,0 .1,0 .78,.4 1.5,.4 1.5,.6 .78,.6 .1,1 0,1;P ffb612 0,.1 .6,.5 0,.9;P 111 0,.2 .46,.5 0,.8
CIV V f77f00 fff 009e60
SSD H 111*6 fff*1 da121a*6 fff*1 078930*6;T 0f47af .85;S fcdd09 .3 .5 .2 -18
SUD H d21034 fff 111;T 007229 .55
GUI V ce1126 fcd116 009460
CPV H 003893*6 fff*1 cf2027*1 fff*1 003893*3;S f7d116 .56 .42 .05;S f7d116 .4 .47 .05;S f7d116 .3 .6 .05;S f7d116 .3 .76 .05;S f7d116 .4 .88 .05;S f7d116 .56 .93 .05;S f7d116 .72 .88 .05;S f7d116 .82 .76 .05;S f7d116 .82 .6 .05;S f7d116 .72 .47 .05|H 003893*3 fff*1 cf2027*1 fff*1 003893*2;A f7d116 .56 .66 .24 .05
GAB H 3a9f04 fcd116 3a75c4
GHA H ce1126 fcd116 006b3f;S 111 .75 .5 .18
KEN H 111*6 fff*1 bb0000*6 fff*1 006600*6;P fff .75,.14 .87,.34 .87,.66 .75,.86 .63,.66 .63,.34;P bb0000 .75,.18 .84,.36 .84,.64 .75,.82 .66,.64 .66,.36;R fff .72 .42 .06 .16;P 111 .63,.34 .68,.42 .68,.58 .63,.66;P 111 .87,.34 .82,.42 .82,.58 .87,.66
UGA H 111 fcdc04 d90000 111 fcdc04 d90000;O fff .75 .5 .17;P 555 .7,.62 .7,.46 .74,.36 .8,.4 .77,.46 .82,.54 .78,.64;R d90000 .72 .35 .05 .04
CGO H fbde4a;P 009543 0,0 1,0 0,1;P dc241f 1.5,1 .5,1 1.5,0
CAF H 003082 fff 289728 ffce00;R d21034 .65 0 .2 1;S ffce00 .24 .13 .11
AUS H 00008b;R 012169 0 0 .75 .5;P fff 0,0 .08,0 .75,.44 .75,.5 .67,.5 0,.06;P fff .75,0 .67,0 0,.44 0,.5 .08,.5 .75,.06;R fff .29 0 .17 .5;R fff 0 .165 .75 .17;R e4002b .33 0 .09 .5;R e4002b 0 .2 .75 .1;S fff .375 .76 .15 0 7;S fff 1.12 .83 .08 0 7;S fff .92 .45 .08 0 7;S fff 1.12 .16 .08 0 7;S fff 1.32 .38 .08 0 7;S fff 1.21 .55 .045
NZL H 00247d;P fff 0,0 .08,0 .75,.44 .75,.5 .67,.5 0,.06;P fff .75,0 .67,0 0,.44 0,.5 .08,.5 .75,.06;R fff .29 0 .17 .5;R fff 0 .165 .75 .17;R cc142b .33 0 .09 .5;R cc142b 0 .2 .75 .1;S fff 1.12 .78 .1;S cc142b 1.12 .78 .06;S fff .93 .43 .1;S cc142b .93 .43 .06;S fff 1.12 .2 .1;S cc142b 1.12 .2 .06;S fff 1.31 .38 .1;S cc142b 1.31 .38 .06
JPN H fff;O bc002d .75 .5 .3
CHN H de2910;S ffde00 .27 .27 .2;S ffde00 .52 .11 .07;S ffde00 .62 .21 .07;S ffde00 .62 .35 .07;S ffde00 .52 .45 .07
PHI H 0038a8 ce1126;T fff .86;S fcd116 .28 .5 .19 0 8;O fcd116 .28 .5 .11;S fcd116 .07 .12 .06;S fcd116 .07 .88 .06;S fcd116 .72 .5 .06
KOR H fff;O cd2e3a .75 .5 .25;P 0047a0 .5,.5 .62,.6 .75,.5 .88,.4 1,.5 .97,.63 .87,.73 .75,.75 .63,.73 .53,.63;P 111 .2,.32 .38,.1 .47,.17 .29,.39;P 111 1.3,.32 1.12,.1 1.03,.17 1.21,.39;P 111 .2,.68 .38,.9 .47,.83 .29,.61;P 111 1.3,.68 1.12,.9 1.03,.83 1.21,.61;P fff .23,.35 .41,.13 .43,.15 .26,.37;P fff 1.27,.35 1.09,.13 1.07,.15 1.24,.37;P fff .23,.65 .41,.87 .43,.85 .26,.63;P fff 1.27,.65 1.09,.87 1.07,.85 1.24,.63
LBN H ed1c24*1 fff*2 ed1c24*1;P 00a651 .75,.27 .88,.4 .82,.41 .94,.52 .87,.53 1,.65 .79,.65 .79,.73 .71,.73 .71,.65 .5,.65 .63,.53 .56,.52 .68,.41 .62,.4
IND H ff9933 fff 138808;A 000080 .75 .5 .14 .03;O 000080 .75 .5 .04
PAK H 01411c;R fff 0 0 .38 1;M fff .9 .52 .26 .1 .21;S fff 1.1 .36 .1 20
KAZ H 00afca;R fec50c .06 .06 .05 .88;S fec50c .78 .42 .22 0 12;O fec50c .78 .42 .13;P fec50c .44,.6 .62,.7 .78,.72 .94,.7 1.12,.6 1,.76 .78,.84 .56,.76
IRI H 239f40 fff da0000;R da0000 .72 .37 .06 .27;A da0000 .75 .5 .11 .035
JOR H 111 fff 007a3d;T ce1126 .95;S fff .3 .5 .09 0 7
QAT H 8a1538;Z fff .4 .14 9|H 8a1538;Z fff .4 .2 5
KSA H 006c35;R fff .44 .42 .3 .035;R fff .8 .42 .26 .035;R fff .44 .3 .035 .14;R fff .53 .34 .035 .1;R fff .6 .26 .035 .18;R fff .7 .34 .035 .1;R fff .78 .28 .035 .1;R fff .86 .34 .08 .035;R fff .86 .34 .035 .1;R fff .97 .26 .035 .18;R fff 1.04 .32 .035 .12;R fff .66 .5 .04 .04;R fff .9 .5 .04 .04;R fff .48 .66 .56 .045;R fff .5 .62 .035 .12|H 006c35;R fff .42 .3 .66 .18;R fff .45 .64 .6 .1
INA H ce1126 fff
SYR H 007a3d fff 111;S ce1126 .38 .5 .14;S ce1126 .75 .5 .14;S ce1126 1.12 .5 .14
BRN H ce1126;Z fff .36 .2 5
GUM H c62139;R 00297b .06 .06 1.38 .88;P c62139 .75,.12 .95,.5 .75,.88 .55,.5;P 9fd3ea .75,.18 .9,.5 .75,.82 .6,.5;P f1d9a0 .64,.58 .86,.58 .75,.8;R 7a4a20 .73 .4 .04 .24;O 2f8a3a .75 .38 .08";

    private static readonly Dictionary<string, (string Full, string Small)> Specs = Flag.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .ToDictionary(l => l[..3], l => l[4..].Split('|') is var p && p.Length > 1 ? (p[0], p[1]) : (p[0], p[0]), StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<(string, int, int), PixelCanvas> Done = new();

    /// <summary>Whether a nation has its flag here, by its FIBA code.</summary>
    public static bool Has(string? code) => code != null && Specs.ContainsKey(code);
    public static IEnumerable<string> Codes => Specs.Keys;
    /// <summary>A flag this small is drawn in its plain form.</summary>
    public const int PlainUnder = 20;

    /// <summary>The nation's flag, this many pixels across and down (shared: nobody draws on it); null for a nation without one.</summary>
    public static PixelCanvas? Draw(string? code, int w, int h)
    {
        if (code == null || !Specs.TryGetValue(code, out var spec)) return null; var key = (code.ToUpperInvariant(), w, h);
        lock (Done) { if (Done.TryGetValue(key, out var c)) return c; return Done[key] = Make(h < PlainUnder ? spec.Small : spec.Full, w, h); }
    }

    /// <summary>The flag, or the nation's letters on its two colours where it has none.</summary>
    public static PixelCanvas Cloth(string code, uint colour, uint trim, int w, int h)
    {
        if (Draw(code, w, h) is { } real) return real; var key = ($"{code}|{colour:X}|{trim:X}", w, h); lock (Done) return Done.TryGetValue(key, out var made) ? made : Done[key] = Letters(code, colour, trim, w, h);
    }
    private static PixelCanvas Letters(string code, uint colour, uint trim, int w, int h)
    {
        var c = new PixelCanvas(w, h); int edge = Math.Max(1, h / 7), k = h >= 26 && PixelFont.Width(code, true, 2) <= w - 6 ? 2 : 1; bool big = k == 2 || PixelFont.Width(code, true) <= w - 4 && h - 2 * edge >= 9;
        c.Rect(0, 0, w, h, colour); c.Rect(0, 0, w, edge, trim); c.Rect(0, h - edge, w, edge, trim); if (PixelFont.Width(code, big, k) <= w) PixelFont.Draw(c, code, (w - PixelFont.Width(code, big, k)) / 2, (h - PixelFont.Height(big, k)) / 2, PixelKit.InkOn(colour), big, k); return c;
    }

    private static double Num(string s) => double.Parse(s, CultureInfo.InvariantCulture);
    private static uint Ink(string s) => s.Length == 3 ? Hex($"#{s[0]}{s[0]}{s[1]}{s[1]}{s[2]}{s[2]}") : Hex("#" + s);

    /// <summary>Each pixel is the colour most of it has (nine points in each), so every edge stays hard.</summary>
    private static PixelCanvas Make(string spec, int w, int h)
    {
        var layers = new List<Func<double, double, uint>>(); (uint Ink, double X, double Y, double W, double H)? field = null;
        foreach (string part in spec.Split(';'))
        {
            var a = part.Split(' ', StringSplitOptions.RemoveEmptyEntries); double N(int i, double or = 0) => a.Length > i ? Num(a[i]) : or;
            if (a[0] is "H" or "V")
            {
                bool down = a[0] == "H"; var bands = a.Skip(1).Select(x => x.Split('*')).Select(x => (Ink: Ink(x[0]), Of: x.Length > 1 ? Num(x[1]) : 1)).ToArray(); double all = bands.Sum(b => b.Of), side = down ? h : w;
                // (A stripe ends on a whole pixel, and two of one weight are never more than a pixel apart.)
                var ends = new double[bands.Length]; double at = 0; for (int i = 0; i < bands.Length; i++) { at += bands[i].Of; ends[i] = Math.Round(at / all * side) / side; }
                layers.Add((x, y) => { double u = down ? y : x / 1.5; for (int i = 0; i < ends.Length; i++) if (u < ends[i]) return bands[i].Ink; return bands[^1].Ink; }); continue;
            }
            uint c = Ink(a[1]); double p2 = a[0] == "P" ? 0 : N(2), p3 = a[0] == "P" ? 0 : N(3), p4 = a[0] == "P" ? 0 : N(4), p5 = a[0] == "P" ? 0 : N(5);
            switch (a[0])
            {
                case "T": layers.Add((x, y) => x < p2 * (1 - Math.Abs(y - 0.5) * 2) ? c : 0); break;
                case "N": layers.Add((x, y) => Math.Abs(x - p2) < p3 || Math.Abs(y - 0.5) < p3 ? c : 0); break;
                case "X": layers.Add((x, y) => Math.Min(Math.Abs(y - x / 1.5), Math.Abs(1 - y - x / 1.5)) < p2 * 1.2 ? c : 0); break;
                case "O": layers.Add((x, y) => (x - p2) * (x - p2) + (y - p3) * (y - p3) < p4 * p4 ? c : 0); break;
                case "A": layers.Add((x, y) => Math.Abs(Math.Sqrt((x - p2) * (x - p2) + (y - p3) * (y - p3)) - p4) < p5 ? c : 0); break;
                case "M": { double r2 = N(6); layers.Add((x, y) => (x - p2) * (x - p2) + (y - p3) * (y - p3) < p4 * p4 && (x - p2 - p5) * (x - p2 - p5) + (y - p3) * (y - p3) >= r2 * r2 ? c : 0); break; }
                case "R": layers.Add((x, y) => x >= p2 && x < p2 + p4 && y >= p3 && y < p3 + p5 ? c : 0); break;
                case "Z": { int teeth = (int)p4; layers.Add((x, y) => { double u = y * teeth % 1; return x < p2 + p3 * (1 - Math.Abs(u - 0.5) * 2) ? c : 0; }); break; }
                case "S":
                {
                    // (A star of a few pixels has no points left: it is a dot.)
                    if (p4 * h < 3.2) { double dot = Math.Max(p4 * 0.68, 0.7 / h); layers.Add((x, y) => (x - p2) * (x - p2) + (y - p3) * (y - p3) < dot * dot ? c : 0); break; }
                    int n = (int)N(6, 5); double turn = p5 * Math.PI / 180, inner = n > 6 ? 0.62 : 0.42; var pts = Enumerable.Range(0, n * 2).Select(i => { double q = turn - Math.PI / 2 + i * Math.PI / n, r = i % 2 == 0 ? p4 : p4 * inner; return (p2 + Math.Cos(q) * r, p3 + Math.Sin(q) * r); }).ToArray();
                    layers.Add((x, y) => Inside(pts, x, y) ? c : 0); break;
                }
                case "P": { var pts = a.Skip(2).Select(q => q.Split(',')).Select(q => (Num(q[0]), Num(q[1]))).ToArray(); layers.Add((x, y) => Inside(pts, x, y) ? c : 0); break; }
                case "D": field = (c, p2, p3, p4, p5); break;
                default: throw new FormatException(part);
            }
        }
        var to = new PixelCanvas(w, h); var votes = new Dictionary<uint, int>();
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
        {
            votes.Clear(); foreach (double v in Thirds) foreach (double u in Thirds) { double x = (i + u) / w * 1.5, y = (j + v) / h; uint c = 0; for (int k = layers.Count - 1; k >= 0 && c == 0; k--) c = layers[k](x, y); votes[c] = votes.GetValueOrDefault(c) + 1; }
            uint best = 0; int most = 0; foreach (var (c, n) in votes) if (n > most) (best, most) = (c, n); to.Set(i, j, best);
        }
        if (field is { } f) { int x0 = R(f.X / 1.5 * w), x1 = R((f.X + f.W) / 1.5 * w), y0 = R(f.Y * h), y1 = R((f.Y + f.H) * h); for (int j = y0 + 2, row = 0; j < y1 - 1; j += 2, row++) for (int i = x0 + 2 + row % 2 * 2; i < x1 - 1; i += 4) to.Set(i, j, f.Ink); }
        return to;
    }
    private static readonly double[] Thirds = { 1 / 6.0, 0.5, 5 / 6.0 };
    private static bool Inside((double X, double Y)[] p, double x, double y)
    {
        bool inside = false; for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) if (p[i].Y > y != p[j].Y > y && x < (p[j].X - p[i].X) * (y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X) inside = !inside; return inside;
    }
}
