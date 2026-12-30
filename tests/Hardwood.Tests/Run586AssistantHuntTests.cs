using Avalonia.Headless.XUnit;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Guide;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 586, what hunts 127 and 128 found, the assistant first: H989 (he recruits by need), H1005 (a loan's minutes named in time), H999 (each club
/// its own staff), H1000 ("vs FC"), H1001 (a drawn World Cup is the nation's next game), H1002 (the player of the game goes by the rating shown), H1003 (the
/// invited four) and H1004 (one name for an arena). H965 and H966 are colours.</summary>
[Collection(SharedUiState.Name)]
public class Run586AssistantHuntTests
{
    private readonly ITestOutputHelper _out;
    public Run586AssistantHuntTests(ITestOutputHelper o) => _out = o;

    private static readonly Position[] Spots = Enum.GetValues<Position>();

    [Theory]
    [InlineData(31UL, 0)]
    [InlineData(31UL, 8)]
    [InlineData(31UL, 49)]
    [InlineData(127UL, 3)]
    [InlineData(127UL, 20)]
    [InlineData(127UL, 150)]
    [InlineData(2026UL, 1)]
    [InlineData(2026UL, 90)]
    [InlineData(9UL, 5)]
    [InlineData(9UL, 40)]
    [InlineData(77UL, 12)]
    [InlineData(77UL, 100)]
    [InlineData(77UL, 220)]
    [InlineData(128UL, 0)]
    [InlineData(128UL, 30)]
    [InlineData(128UL, 70)]
    public void H989_the_assistant_recruits_by_need(ulong seed, int rank)
    {
        var rng = new Rng(seed);
        var c = CollegeWorld.Generate(new PlayerGenerator(new Rng(seed ^ 0x51), 2_000_000), rng, new DateOnly(2026, 10, 1), real: true);
        var t = c.Programs.OrderByDescending(p => QuickSim.Strength(p)).ElementAt(rank);
        c.ManagedProgramId = t.Id;
        var first = new DateOnly(2026, 10, 1);
        int cls = c.RecruitingClass(first);
        c.HandBackCommitments(t, first);
        int At(Position x) => c.BoardFor(cls).AtPosition.GetValueOrDefault((t.Id, x));
        var before = Spots.ToDictionary(x => x, At);
        int open = c.OpenScholarships(t, cls);
        var sim = new GameSimulator(); var notes = new List<string>();
        for (var day = CollegeWorld.MondayOf(new DateOnly(2026, 10, 5)); day <= CollegeWorld.SigningDay(cls).AddDays(1); day = day.AddDays(7))
        {
            c.PlayThrough(day, sim, rng);
            if (c.NewTrailWeek(t, day, delegated: true) is { } did) notes.Add(did);
        }
        var class_ = c.ClassOf(cls).Where(p => c.Recruits[p.Id].CommittedTo == t.Id).ToList();
        _out.WriteLine($"MEASURE {seed} #{rank} {t.FullName}: stay {string.Join("/", Spots.Select(x => before[x]))} -> {string.Join("/", Spots.Select(At))}; signed {class_.Count} of {open}, "
            + $"average rank {(class_.Count == 0 ? 0 : class_.Average(p => c.Recruits[p.Id].Rank)):0}, average ability {(class_.Count == 0 ? 0 : class_.Average(p => p.CurrentAbility)):0.0}");
        _out.WriteLine(notes.FirstOrDefault() ?? "nothing"); _out.WriteLine(notes.LastOrDefault() ?? "nothing");
        foreach (var x in Spots) Assert.True(At(x) <= Math.Max(CollegeWorld.FullPosition, before[x]), $"{x}: {before[x]} -> {At(x)}");
        Assert.True(c.OpenScholarships(t, cls) <= 2, $"{c.OpenScholarships(t, cls)} places left");
        if (Spots.Any(x => before[x] < CollegeWorld.ThinPosition)) Assert.Contains(notes, n => n.Contains("He looks first for "));
    }

    [Fact]
    public void H989_men_you_took_off_the_board_fill_no_need()
    {
        var rng = new Rng(2026UL);
        var c = CollegeWorld.Generate(new PlayerGenerator(new Rng(2026UL ^ 0x51), 2_000_000), rng, new DateOnly(2026, 10, 1), real: true);
        var t = c.Programs.OrderByDescending(p => QuickSim.Strength(p)).ElementAt(90);   // Iona: no centre next season
        c.ManagedProgramId = t.Id;
        int cls = c.RecruitingClass(new DateOnly(2026, 10, 1));
        c.HandBackCommitments(t, new DateOnly(2026, 10, 1));
        var board = c.BoardFor(cls);
        Assert.Equal(0, board.AtPosition.GetValueOrDefault((t.Id, Position.C)));
        List<Player> Centres() => c.FitsByNeed(t, cls, board, 8, -4, true, out _).Select(x => x.p).Where(p => p.PrimaryPosition == Position.C).ToList();
        var first = Centres();
        Assert.NotEmpty(first);
        foreach (var p in first) { var r = CollegeWorld.Courting(c.Recruits[p.Id], t); r.OfferPulled = true; r.OnBoard = false; }
        var then = Centres();
        Assert.NotEmpty(then);
        Assert.Empty(then.Intersect(first));
    }

    [Fact]
    public void H999_every_club_has_its_own_staff_as_good_as_its_standing()
    {
        var probe = GameSession.NewGame(128, 1, null);
        Team Club(string name) => probe.World.Clubs.Concat(probe.World.College!.Programs).First(t => t.FullName.StartsWith(name));
        var staffs = new Dictionary<string, (string Names, double Key)>();
        foreach (var name in new[] { "Real Madrid", "Olympiacos", "Duke", "Maine", "Tucson" })
        {
            var s = GameSession.NewGame(128, Club(name).Id, null);
            var staff = s.HumanTeam.Staff;
            staffs[name] = (string.Join(", ", staff.Select(x => x.Name)), staff.Average(x => x.KeyAttribute));
            _out.WriteLine($"{name}: prestige {s.JobPrestige(s.HumanTeam):0}, standard {GameSession.StaffStandard(s.JobPrestige(s.HumanTeam)):0.0}: {string.Join(", ", staff.Select(x => $"{x.Name} {x.KeyAttribute}"))}, wages {Budgets.Money(staff.Sum(x => x.Salary))}");
            Assert.Equal(5, staff.Count);
            if (!s.InCollege) Assert.True(staff.Sum(x => x.Salary) <= s.HumanTeam.Money.Revenue * 0.15, $"{name}: {staff.Sum(x => x.Salary)} of {s.HumanTeam.Money.Revenue}");
            var again = GameSession.NewGame(128, Club(name).Id, null);
            Assert.Equal(staff.Select(x => (x.Name, x.KeyAttribute)), again.HumanTeam.Staff.Select(x => (x.Name, x.KeyAttribute)));
        }
        Assert.Equal(5, staffs.Values.Select(x => x.Names).Distinct().Count());
        // One club's five can be lucky: six top programs' staff against six fifth-tier clubs'.
        double Average(IEnumerable<Team> clubs) => clubs.Average(t => { var made = GameSession.NewGame(128, t.Id, null); _out.WriteLine($"  {t.FullName}: {made.HumanTeam.Staff.Average(x => x.KeyAttribute):0.0}, staff {Budgets.Money(made.HumanTeam.Staff.Sum(x => x.Salary))} of {Budgets.Money(made.HumanTeam.Money.Revenue)}"); return made.HumanTeam.Staff.Average(x => x.KeyAttribute); });
        var tier5 = probe.World.Clubs.Where(t => probe.UsTier(t) == 5).OrderBy(t => t.Id).Take(6);
        var top = probe.World.College!.Programs.OrderByDescending(probe.JobPrestige).ThenBy(t => t.Id).Take(6);
        double big = Average(top), small = Average(tier5);
        _out.WriteLine($"six top programs {big:0.0}, six fifth-tier clubs {small:0.0}");
        Assert.True(big > small + 1.5);
        Assert.True(GameSession.StaffStandard(65) > GameSession.StaffStandard(20) + 3);
    }

    [Fact]
    public void H1001_from_the_draw_the_World_Cup_opener_is_your_nations_next_game()
    {
        var (_, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var s = GameSession.NewGame(31, world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech")).Id, null);
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
        int guard = 0;
        while (s.UpcomingDraws().Count == 0 && guard++ < 260) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay(); }
        var draw = Assert.Single(s.UpcomingDraws());
        var played = WorldCup.Play(s, 2027)!;
        foreach (var code in new[] { draw.Groups[0][0], draw.Groups[2][1], draw.Groups[5][3] })
        {
            s.NationalJobState.Code = code; s.NationalJobState.Name = draw.NameOf(code);
            var next = s.MyNationalNextGame!;
            var opener = played.Games.First(g => g.Home == code || g.Away == code);
            _out.WriteLine($"{s.Today}: {code} next {next.Versus(next.Opponent.FullName)} {next.Date} {next.Competition} {next.Stage}; the record: {opener}");
            Assert.Equal(opener.Home == code ? opener.Away : opener.Home, next.Opponent.Abbreviation);
            Assert.Equal(opener.Day, next.Date.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture));
            // Schedule & Results has the same game first among those to come.
            Assert.Equal(next.Date, s.MyNationalGames().Where(g => !g.Played).Min(g => g.Date));
            Assert.Equal((opener.Round, "World Cup 2027", true), (next.Stage, next.Competition, next.Neutral));
        }
    }

    [Fact]
    public void H1002_the_player_of_the_game_is_the_best_rated_winner()
    {
        var s = GameSession.NewGame(31, 1, null);
        var sim = new GameSimulator(); var teams = s.League.Teams.ToList(); int moved = 0, losers = 0;
        for (int i = 0; i < 200; i++)
        {
            var r = sim.Simulate(teams[i % 30], teams[(i * 7 + 11) % 30 == i % 30 ? (i + 1) % 30 : (i * 7 + 11) % 30], Rules.Nba, (ulong)(9000 + i));
            var (box, line) = PostgameDesk.PlayerOfTheGame(r)!.Value;
            Assert.DoesNotContain(box.Lines, l => GameHighlights.MatchRating(l) > GameHighlights.MatchRating(line));
            Assert.Equal(line.Player, GameHighlights.For(r).First(h => h.Kind == "star").Player);
            Assert.Equal(BoxScoreViewModel.MatchRating(line), GameHighlights.MatchRating(line));
            if (box == r.Loser) losers++;
            if (r.Winner.Lines.OrderByDescending(GameHighlights.GameScore).First() != line) moved++;
        }
        _out.WriteLine($"of 200 games, {moved} name another man than the best game score on the winning side; {losers} go to the losing side");
        Assert.InRange(losers, 0, 20);
    }

    [Fact]
    public void H1003_the_invited_four_are_told_they_are_in()
    {
        var (_, world) = RealWorldData.NewWorld(128, 2026, GameSession.DefaultFullSim);
        var c = world.College!;
        var kansas = c.Programs.First(p => p.City == "Kansas");
        var s = GameSession.NewGame(128, kansas.Id, null);
        int guard = 0;
        while (!s.Inbox.Any(m => m.Title == "The holiday fields are set" && m.Date.Year == 2027) && guard++ < 1500)
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay();
        }
        var letter = s.Inbox.First(m => m.Title == "The holiday fields are set" && m.Date.Year == 2027);
        _out.WriteLine(letter.Body);
        bool invited = s.World.College!.InvitedFour().Contains(kansas.Id);
        Assert.True(invited, "Kansas isn't one of the four on this seed");
        Assert.Contains("You're in: ", letter.Body); Assert.Contains("Crown Jewel Classic", letter.Body);
        Assert.DoesNotContain("no invitational", letter.Body);
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(letter.Body, "Crown Jewel Classic").Count);
    }

    [Fact]
    public void H1004_one_name_for_an_arena()
    {
        foreach (var (school, name) in new[] { ("Syracuse", "JMA Wireless Dome"), ("NC State", "Lenovo Center"), ("West Virginia", "Hope Coliseum"), ("Notre Dame", "Purcell Pavilion"), ("Eastern Michigan", "George Gervin GameAbove Center") })
        {
            Assert.Equal(name, RealColleges.ArenaOf(school));
            Assert.Equal(name.ToUpperInvariant(), CourtRecords.Records.First(r => r.School == school).Arena);
        }
    }

    [AvaloniaFact]
    public void H1000_the_next_opponent_has_a_name()
    {
        var probe = GameSession.NewGame(128, 1, null);
        var s = GameSession.NewGame(128, probe.World.Clubs.First(t => t.FullName.StartsWith("Tucson")).Id, null);
        var vm = new MainViewModel(); vm.AttachSession(s);
        // Run B3: and not "NEXT: VS ATHLETIC" or "VS UNITED" either, the heading a played season at Tucson still showed.
        int blank = 0, shared = 0;
        for (int i = 0; i < 120 && (blank == 0 || shared == 0); i++)
        {
            if (s.NextClubGame is { } g && g.Opponent.Name is "FC" or "BC" or "Basketball Club" or "United" or "City" or "Athletic")
            {
                var opp = s.NextClubGame!.Opponent;
                var page = new TacticsViewModel(vm); page.Refresh();
                _out.WriteLine($"{s.Today}: {page.ExpectedTitle}; {string.Join(" | ", TacticSetups.Suggest(s.HumanTeam, opp, s.Today).Select(x => x.Title))}");
                Assert.Contains($" {opp.City.ToUpperInvariant()}", page.ExpectedTitle);
                Assert.Contains(TacticSetups.Suggest(s.HumanTeam, opp, s.Today), x => x.Title == $"Game plan: {opp.City}");
                if (opp.Name is "United" or "City" or "Athletic") shared++; else blank++;
            }
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            s.AdvanceDay();
        }
        Assert.True(blank > 0 && shared > 0, $"{blank} and {shared}");
    }

    /// <summary>Run B3: a club named by itself is its city when its last name says nothing, but not when the city is yours too.</summary>
    [Fact]
    public void A_club_named_alone_says_which_club()
    {
        static Team T(string city, string name) => new() { City = city, Name = name, Abbreviation = "XXX", Division = "" };
        var us = T("Milwaukee", "BC");
        foreach (var n in new[] { "United", "City", "Athletic", "FC" }) Assert.Equal("Austin", ClubNames.Alone(T("Austin", n), us));
        Assert.Equal("Bucks", ClubNames.Alone(T("Milwaukee", "Bucks"), us));
        Assert.Equal("United", ClubNames.Alone(T("Milwaukee", "United"), us));
        Assert.Equal("Milwaukee BC", ClubNames.Alone(us, T("Milwaukee", "United")));
        Assert.Equal("Hawks", ClubNames.Alone(T("Atlanta", "Hawks"), us));
    }
}
