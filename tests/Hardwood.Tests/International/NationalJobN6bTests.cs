using System.Globalization;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.International;

/// <summary>N6b (run 433, `danny-queue-428-437-dec14`): applying for an open national job; your nation's games on the Schedule
/// page (its own chip, never in the club's record); the almanac's "Your national team"; the last group game's horn says through
/// or home.</summary>
public class NationalJobN6bTests
{
    private readonly ITestOutputHelper _out;
    public NationalJobN6bTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Six_jobs_open_a_year_the_same_every_time_and_none_while_you_coach_a_nation()
    {
        var s = FederationTests.NewCareer();
        var ranked = NationalTeams.Ranked(s);
        var a = s.NationalVacancies(ranked);
        var b = s.NationalVacancies();
        Assert.Equal(NationalJob.OpenJobs, a.Count);
        Assert.Equal(a.Select(v => v.Code), b.Select(v => v.Code));
        Assert.Equal(a.Count, a.Select(v => v.Code).Distinct().Count());
        Assert.True(a.Count(v => v.Rank <= 24) >= 1, "a top nation's job opens too");
        Assert.All(a, v => Assert.Equal(v.Chance != "No chance", v.CanApply));   // H589 (run 444): out of reach is greyed
        // Another national year opens other jobs (most of them).
        var next = NationalJob.Vacancies(ranked, s.Seed, GameSession.NationalYearOf(s.Today) + 1);
        Assert.True(next.Select(t => t.Nation.Code).Except(a.Select(v => v.Code)).Count() >= 3);
        FederationTests.Hire(s);
        Assert.Empty(s.NationalVacancies());
    }

    [Fact]
    public void An_application_is_answered_in_a_week_a_yes_is_an_offer_and_three_a_year_is_the_limit()
    {
        var s = FederationTests.NewCareer();
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay(); // into the national year (October's calls are in)
        var open = s.NationalVacancies();
        // H589 (run 444): a job out of reach is greyed with the reason.
        Assert.All(open.Where(v => v.Chance == "No chance"), v => { Assert.False(v.CanApply); Assert.StartsWith("Out of reach: ", v.Status); });
        Assert.All(open.Where(v => s.NationalJobState.Offers.Any(o => o.Code == v.Code)), v => Assert.False(v.CanApply));
        open = open.Where(v => v.CanApply).ToList();
        var good = open.FirstOrDefault(v => v.Chance == "Good") ?? open[^1];
        var none = open.FirstOrDefault(v => v.Chance == "No chance");
        _out.WriteLine(string.Join("\n", open.Select(v => $"{v.Code} No. {v.Rank} {v.Chance}")));
        Assert.True(s.ApplyForNationalJob(good.Code));
        Assert.False(s.ApplyForNationalJob(good.Code)); // once a year a nation
        Assert.StartsWith("Applied ", s.NationalVacancies().First(v => v.Code == good.Code).Status);
        if (none != null) Assert.True(s.ApplyForNationalJob(none.Code));
        var third = s.NationalVacancies().First(v => v.CanApply);
        Assert.True(s.ApplyForNationalJob(third.Code));
        if (none == null) Assert.True(s.ApplyForNationalJob(s.NationalVacancies().First(v => v.CanApply).Code));
        Assert.All(s.NationalVacancies(), v => Assert.False(v.CanApply)); // three sent
        Assert.False(s.ApplyForNationalJob(s.NationalVacancies().First(v => v.Status.Contains("sent them all")).Code));

        var sent = s.Today;
        while (s.Today <= sent.AddDays(NationalJob.ReplyDays)) s.AdvanceDay(); // the reply day itself is played
        var job = s.NationalJobState;
        _out.WriteLine($"sent {sent}, today {s.Today}; apps: " + string.Join("; ", job.Applications ?? new()) + "\n" + string.Join("\n", s.Inbox.TakeLast(6).Select(m => $"{m.Date} {m.Title}")));
        Assert.Contains(job.Offers, o => o.Code == good.Code || NationalJob.ApplyChance(good.Rank, NationalJob.BestRankFor(s.Coach.Reputation)) < 1);
        if (job.Offers.Any(o => o.Code == good.Code))
            Assert.Contains(s.Inbox, m => m.Title == $"{good.Name} want you as head coach" && m.Body.Contains("answered your application"));
        if (none != null)
        {
            Assert.DoesNotContain(job.Offers, o => o.Code == none.Code);
            Assert.Contains(s.Inbox, m => m.Title == $"{none.Name} went another way" && m.Body.Contains("more of a name"));
            Assert.Equal("Turned you down", s.NationalVacancies().First(v => v.Code == none.Code).Status);
        }
        var offer = job.Offers.First(o => o.Code == good.Code || job.Offers.All(x => x.Code != good.Code));
        Assert.True(s.AcceptNationalOffer(offer.Code));
        Assert.All(job.Applications!, a => Assert.NotNull(a.Answer)); // the rest are withdrawn, and still count for the year
        Assert.Equal(3, job.Applications!.Count);
        // The year's jobs were fixed on its first day: the list doesn't move with the ranking.
        Assert.Equal(GameSession.NationalYearOf(s.Today), job.OpenYear);
        Assert.Equal(NationalJob.OpenJobs, job.OpenJobs!.Count);
        Assert.Empty(s.NationalVacancies());
    }

    [Fact]
    public void Applications_survive_a_save_and_an_older_save_has_none()
    {
        var s = FederationTests.NewCareer();
        Assert.Null(s.NationalJobState.Applications);
        var json = Hardwood.Core.Persistence.SaveFile.ToJson(s.NationalJobState);
        Assert.DoesNotContain("Applications", json); // nothing new written until you apply
        Assert.True(s.ApplyForNationalJob(s.NationalVacancies().First(v => v.CanApply).Code));
        json = Hardwood.Core.Persistence.SaveFile.ToJson(s.NationalJobState);
        var back = System.Text.Json.JsonSerializer.Deserialize<NationalCoaching>(json)!;
        Assert.Single(back.Applications!);
        Assert.Equal(s.NationalJobState.Applications![0], back.Applications![0]);
    }

    [Fact]
    public void Your_nations_games_have_their_own_list_and_stay_out_of_the_clubs_record()
    {
        var s = FederationTests.NewCareer();
        int clubGames = s.MyGames().Count;
        var rec = s.MyRecord;
        Assert.Empty(s.MyNationalGames());
        string code = FederationTests.Hire(s);
        // A window of three games on three days, against three nations (won, won, lost).
        var others = NationalTeams.Ranked(s).Where(t => t.Nation.Code != code && t.Rank > 0).Take(3).Select(t => t.Nation.Code).ToList();
        var inv = CultureInfo.InvariantCulture;
        var w = new WindowRecord { Key = s.Today.ToString("yyyy-MM", inv), Target = $"{s.Today.Year + 1} World Cup", Dates = "test" };
        for (int i = 0; i < 3; i++)
            w.Games.Add(new CupGame("Test A", i == 1 ? others[i] : code, i == 1 ? code : others[i], i == 2 ? 70 : 80, i == 2 ? 80 : 70 - 10 * (i == 1 ? -2 : 0), s.Today.AddDays(i).ToString("MMM d", inv)));
        s.World.International.Windows.Add(w);
        var nat = s.MyNationalGames();
        foreach (var g in nat) _out.WriteLine($"{g.Date} {g.At} {g.Opponent.FullName} {g.Competition}: {g.Stage} {g.Us}-{g.Them}");
        var played = nat.Where(g => g.Played).ToList();
        Assert.Equal(3, played.Count);
        Assert.Equal(2, played.Count(g => g.Won));
        Assert.Contains(played, g => !g.Home && g.At == "at"); // the away game reads "at"
        Assert.All(played, g => Assert.Equal($"{s.Today.Year + 1} World Cup qualifiers", g.Competition));
        Assert.All(nat, g => Assert.Equal(s.NationalJobState.Name, g.Group));
        Assert.All(nat, g => Assert.Equal("FIBA", g.Opponent.Division));
        Assert.Equal(clubGames, s.MyGames().Count);
        Assert.Equal(rec.Wins, s.MyRecord.Wins);
        // The next window's games, drawn, are listed to come.
        Assert.Equal(s.MyNationalWindowGames.Count, nat.Count(g => !g.Played));
    }

    [Fact]
    public void The_almanac_has_a_national_team_section_for_the_season_of_your_spell()
    {
        var s = FederationTests.NewCareer();
        Assert.Empty(s.NationalAlmanacLines(s.Today.Year));
        string code = FederationTests.Hire(s);
        FederationTests.AddWindow(s, code, 2, 0);
        int season = s.Today.Month >= 9 ? s.Today.Year : s.Today.Year - 1;
        var lines = s.NationalAlmanacLines(season);
        _out.WriteLine(string.Join("\n", lines));
        Assert.Single(lines);
        Assert.Contains($"{s.NationalJobState.Name}, ", lines[0]);
        Assert.Contains("2-0 · ", lines[0]);
        Assert.Empty(s.NationalAlmanacLines(season + 2));
    }

    [Fact]
    public void The_last_group_games_horn_says_through_or_home_as_the_tournament_will_have_it()
    {
        var (s, nation) = Run327TournamentLiveTests.HeldAtTheOpener(null);
        int guard = 0, group = 0;
        while (guard++ < 12 && s.BeginTournamentGame() is { } live)
        {
            var f = s.LiveNational!;
            live.Finish();
            int hp = live.Result.Home.Points, ap = live.Result.Away.Points;
            bool homeWon = hp > ap;
            string home = f.Home == nation.Code ? nation.Name : "THEM", away = f.Away == nation.Code ? nation.Name : "THEM";
            if (!f.Group.StartsWith("Group ", StringComparison.Ordinal)) { s.FinishLiveDay(live, new()); break; }
            group++;
            var (line, _) = s.LiveNationalResult(homeWon, home, away, hp, ap);
            _out.WriteLine($"{f.Group} game {group}: {hp}-{ap}: {line}");
            if (group < 3)
            {
                Assert.Matches($"^{nation.Name} are [0-2]-[0-2] in {f.Group}$", line!);
                s.FinishLiveDay(live, new());
                continue;
            }
            // The two scores a last game could end with: a rout either way. The horn's verdict for each matches a replay.
            bool usHome = f.Home == nation.Code;
            var before = s.MyTournamentNext?.Next;
            var (win, _) = s.LiveNationalResult(usHome, home, away, usHome ? 130 : 40, usHome ? 40 : 130);
            var (loss, _) = s.LiveNationalResult(!usHome, home, away, usHome ? 40 : 130, usHome ? 130 : 40);
            _out.WriteLine($"  rout won: {win}\n  rout lost: {loss}");
            Assert.Equal(before, s.MyTournamentNext?.Next); // nothing kept from the what-ifs
            Assert.Matches($"^{nation.Name} finish [0-3]-[0-3] in {f.Group} and go (through to the second round|home)$", line!);
            Assert.Matches("and go (through to the second round|home)$", win!);
            Assert.Matches("and go (through to the second round|home)$", loss!);
            s.FinishLiveDay(live, new());
            bool through = s.MyTournamentNext?.Next is { } n && n.Group == WorldCup.SecondRound;
            Assert.Equal(through, line!.EndsWith("go through to the second round"));
            break;
        }
        Assert.Equal(3, group);
    }
}
