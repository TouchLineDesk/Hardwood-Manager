using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 525 (broadcast package item 6, Danny's canvas board "The Finals", `danny-broadcast-graphics-dec22`): the top league's
/// Finals as three HSN boards. <b>Intro</b>: the two conference champions in their colours, each with its season record and
/// its playoff record on the way. <b>Series</b>: the seven games with where and when, the scores as they come in and who
/// leads. <b>Champions</b>: the winner, the series score, the Finals MVP (the man the history book names) and which title
/// this is for the club and for you. Read from the season's series (<see cref="GameSession.PlayoffSeries"/>); nothing is
/// saved and nothing random is drawn.
/// </summary>
public sealed record FinalsShow(int Year, FinalsShow.Side East, FinalsShow.Side West, IReadOnlyList<FinalsShow.Game> Games, int Need, FinalsShow.Crown? Champion)
{
    /// <summary>The Finals' round name in <see cref="Postseason"/>.</summary>
    public const string Round = "Finals";

    /// <summary>A conference champion: its regular season, its playoff record before the Finals (the play-in isn't counted,
    /// as in the NBA's own books), its Finals wins so far and its colour deep enough for white type.</summary>
    public sealed record Side(Team Team, int Wins, int Losses, int PlayoffWins, int PlayoffLosses, int FinalsWins, string Back, bool Mine);

    /// <summary>One of the series' games. <see cref="On"/> is the day it was or will be played (null in a save without a
    /// playoff calendar). <see cref="IfNeeded"/>: the series could end before it. <see cref="NotNeeded"/>: it did.</summary>
    public sealed record Game(int Number, Team Host, DateOnly? On, GameResult? Result, int EastPts, int WestPts, bool IfNeeded, bool NotNeeded, bool Latest, bool Clinched)
    {
        /// <summary>Played, but the save has no record of it (an older save).</summary>
        public bool NoRecord { get; init; }
        public bool Played => Result != null || NoRecord;
        public bool EastWon => Result != null && EastPts > WestPts;
    }

    /// <summary>The champions: the series score, the Finals MVP and his Finals scoring average (null when the save has no box
    /// scores for the series), the club's title count and the year of the one before (null: the first), how many in a row,
    /// and yours with any club (0 when they aren't your team).</summary>
    public sealed record Crown(Team Team, Team RunnerUp, int Wins, int Losses, string Mvp, double? MvpPpg, int Titles, int? Before, int InARow,
                               int Yours, IReadOnlyList<string> Confetti)
    {
        public bool Mine => Yours > 0;

        /// <summary>"the club's first title", "the club's 18th title, its first since 2008", "the club's 19th title, its second in a row".</summary>
        public string ClubLine
        {
            get
            {
                string nth = FinalFourShow.Nth(Titles).ToLowerInvariant();
                return Before is not { } b ? "the club's first title"
                    : InARow > 1 ? $"the club's {nth} title, its {FinalFourShow.Nth(InARow).ToLowerInvariant()} in a row"
                    : $"the club's {nth} title, its first since {b}";
            }
        }

        /// <summary>The canvas's last line: "Your first NBA title · the club's …" for your team, else the club's alone.</summary>
        public string TitleLine(string league) => Mine ? $"Your {FinalFourShow.Nth(Yours).ToLowerInvariant()} {league} title · {ClubLine}" : char.ToUpperInvariant(ClubLine[0]) + ClubLine[1..];
    }

    public int Played => Games.Count(g => g.Played);
    /// <summary>The board to land on: the champions once crowned, the series once Game 1 is in, else the intro.</summary>
    public int Latest => Champion != null ? 2 : Played > 0 ? 1 : 0;
    public Game? Next => Games.FirstOrDefault(g => !g.Played && !g.NotNeeded);

    private static Series? SeriesOf(GameSession s) => s.PlayoffSeries.LastOrDefault(x => x.Round == Round);
    /// <summary>The Finals are set (or played) this season.</summary>
    public static bool Drawn(GameSession s) => SeriesOf(s) != null;

    /// <summary>This season's messages about the Finals (they begin with your club in them; the champions), whose link opens the board.</summary>
    public static bool IsStory(GameSession s, InboxMessage m) =>
        m.Category == "League" && (m.Title is "Finals begin" or "Finals begins" || m.Title.EndsWith(" are champions", StringComparison.Ordinal) && m.Body.Contains(" in the Finals."))
        && SeriesOf(s) is { } se && m.Date >= new DateOnly(YearOf(s, se), 1, 1);

    private static int YearOf(GameSession s, Series se) => se.Games.Select(g => g.Date).LastOrDefault(d => d != null)?.Year ?? se.NextOn?.Year ?? s.League.Season + 1;

    /// <summary>The Finals as far as they have gone, or null before both conference finals are over.</summary>
    public static FinalsShow? Build(GameSession s)
    {
        if (SeriesOf(s) is not { } se) return null;
        // By the conference finals they won: the clubs' own conferences can be redrawn in the summer.
        var east = s.PlayoffSeries.LastOrDefault(x => x.Round == "East Finals")?.Winner;
        if (east != se.Higher && east != se.Lower) east = se.Higher.Conference == Conference.East ? se.Higher : se.Lower;
        var west = east == se.Higher ? se.Lower : se.Higher;
        int year = YearOf(s, se);
        // Yours by the Profile page's rule: there to the end (a coach sacked in January isn't credited with June), whoever you coach now.
        var coached = s.CoachedSeasons(toTheEnd: true);

        Side Make(Team t)
        {
            var (w, l) = s.Standings.Has(t) ? (s.Standings[t].Wins, s.Standings[t].Losses) : (0, 0);
            int pw = 0, pl = 0;
            foreach (var x in s.PlayoffSeries.Where(x => x != se && (x.Higher == t || x.Lower == t) && !Postseason.IsThirdPlace(x.Round) && !x.Round.Contains("Play-In")))
            {
                pw += x.Higher == t ? x.HigherWins : x.LowerWins;
                pl += x.Higher == t ? x.LowerWins : x.HigherWins;
            }
            return new Side(t, w, l, pw, pl, t == se.Higher ? se.HigherWins : se.LowerWins, FinalFourShow.Colours(t).Back, coached.Contains((t.Id, year - 1)));
        }

        int need = se.WinsNeeded, total = need * 2 - 1, played = se.HigherWins + se.LowerWins, ahead = Math.Max(se.HigherWins, se.LowerWins);
        // A save from before v0.79.2 kept the wins without the games: those (the first ones) are played, with no score to show.
        int lost = Math.Max(0, played - se.Games.Count);
        var games = new List<Game>();
        DateOnly? on = se.NextOn;
        for (int n = 1; n <= total; n++)
        {
            if (n <= played)
            {
                if (n <= lost)
                {
                    games.Add(new Game(n, se.HigherHosts(n) ? se.Higher : se.Lower, null, null, 0, 0, false, false, n == played, se.Complete && n == played) { NoRecord = true });
                    continue;
                }
                var g = se.Games[n - 1 - lost];
                int Pts(Team t) => g.Home.Team == t ? g.Home.Points : g.Away.Points;
                games.Add(new Game(n, g.Home.Team, g.Date, g, Pts(east), Pts(west), false, false, n == played, se.Complete && n == played));
                continue;
            }
            // The days to come follow the calendar from the next game's (a day in between can't move them).
            games.Add(new Game(n, se.HigherHosts(n) ? se.Higher : se.Lower, se.Complete ? null : on, null, 0, 0, n > played + need - ahead, se.Complete, false, false));
            on = on?.AddDays(PlayoffCalendar.DaysAfter(n, need, finals: true));
        }
        return new FinalsShow(year, Make(east), Make(west), games, need, se.Winner is { } champ ? CrownOf(s, se, champ, se.Loser!, year, coached) : null);
    }

    private static Crown CrownOf(GameSession s, Series se, Team champ, Team loser, int year, HashSet<(int TeamId, int Season)> coached)
    {
        var book = s.League.History.LastOrDefault(h => h.Season == year - 1 && h.ChampionTeamId == champ.Id);
        int? id = book?.FinalsMvpPlayerId ?? Offseason.FinalsMvpOf(se.Games, champ);
        string mvp = ""; double? ppg = null;
        if (id is { } i)
        {
            var lines = se.Games.SelectMany(g => new[] { g.Home, g.Away }).Where(b => b.Team == champ).SelectMany(b => b.Lines).Where(l => l.Player.Id == i && l.Seconds > 0).ToList();
            mvp = lines.FirstOrDefault()?.Player.Name ?? s.AnyPlayer(i)?.Name ?? "";
            if (lines.Count > 0) ppg = lines.Average(l => (double)l.Points);
        }
        var years = Eras.ProTitleYears(s, champ).Where(y => y < year).OrderBy(y => y).ToList();
        int row = 1;
        while (years.Contains(year - row)) row++;
        int yours = !coached.Contains((champ.Id, year - 1)) ? 0 : 1 + s.League.History.Count(h => h.Season < year - 1 && coached.Contains((h.ChampionTeamId, h.Season)));
        string first = BroadcastPackage.Clean(champ.PrimaryColor), second = BroadcastPackage.Clean(champ.SecondaryColor);
        return new Crown(champ, loser, Math.Max(se.HigherWins, se.LowerWins), Math.Min(se.HigherWins, se.LowerWins), mvp, ppg, years.Count + 1,
            years.Count > 0 ? years[^1] : null, row, yours, new[] { "#F2C94C", "#FFFFFF", second, BroadcastPackage.Mix(first, "#FFFFFF", 0.45) });
    }

    /// <summary>"Boston lead 3–2", "Series tied 2–2", "Boston win it 4–2", or "First to four" before Game 1.</summary>
    public string Lead(Func<Team, string> name)
    {
        int e = East.FinalsWins, w = West.FinalsWins;
        if (e + w == 0) return $"First to {(Need == 4 ? "four" : Need.ToString())}";
        if (e == w) return $"Series tied {e}–{w}";
        var (up, hi, lo) = e > w ? (East.Team, e, w) : (West.Team, w, e);
        return hi >= Need ? $"{name(up)} win it {hi}–{lo}" : $"{name(up)} lead {hi}–{lo}";
    }
}
