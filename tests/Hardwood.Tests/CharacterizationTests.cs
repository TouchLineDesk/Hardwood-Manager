using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;
using static Hardwood.Tests.Characterization;

namespace Hardwood.Tests;

/// <summary>
/// Phase 1, part 1 of Danny's roadmap (#596, run 57): characterization tests. They pin what the game does today
/// (a seeded game's box score and play-by-play, the bench's game and season fingerprints from `claude/baseline.md`,
/// a managed career's days) and check the save: a career saved and loaded is the same career, and two loads of
/// one save play the same future. A refactor or a speed-up must leave every one of these unchanged; a change that
/// is meant to move results updates the pins in the same PR and says why.
/// </summary>
public class CharacterizationTests
{
    private readonly ITestOutputHelper _out;
    public CharacterizationTests(ITestOutputHelper output) => _out = output;

    private static readonly DateOnly GameDay = new(2026, 11, 3);

    private static GameResult OneGame(bool keepLog, ulong worldSeed = 2026, ulong gameSeed = 12345)
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(worldSeed, 2026);
        var t = league.Teams.OrderBy(x => x.Id).ToList();
        return new GameSimulator().Simulate(t[0], t[1], league.Rules, gameSeed, keepLog, GameDay);
    }

    private void Pin(string what, string expected, IReadOnlyList<string> lines)
    {
        string actual = Hash(lines);
        _out.WriteLine($"{what}: {actual} ({lines.Count} lines)");
        if (actual != expected)
            _out.WriteLine(string.Join("\n", lines.Take(40)));
        Assert.True(actual == expected, $"{what} moved: expected {expected}, got {actual}. First lines:\n{string.Join("\n", lines.Take(6))}");
    }

    // ---------------------------------------------------------------------------------------------------------------
    // One game

    [Fact]
    public void A_seeded_game_gives_the_pinned_box_score()
    {
        var r = OneGame(keepLog: false);
        // Run 168: re-pinned (with the play-by-play and the career pins) for timeouts (#1064): benches call them and the
        // five on the floor rest, so results move. The audit rows stayed in range.
        // Run 380 (D83 A): re-pinned (was 0BD0A48B3B08FEDE). A half-court trip after a defensive rebound is quicker and the
        // other half-court trips take up the time, so every game moves; the 600-game A/B (Run380ReboundPaceTests) keeps the box
        // within its noise.
        // Run 389 (H394): re-pinned (was 0C8529D7A7155E06): more turnovers and offensive rebounds in the pros.
        // Run 391 (H357): re-pinned (was 6000038F72A56F31): the game is dated in the season, so a computer coach may rest a
        // man and the injury roll after it is the pros' new one.
        Pin("box score, seed 12345", "E78076FE0725DAEB", Box(r));   // run 588 (H998 + K113: the ablest man at a position starts and plays the most, and a third-string man makes way for a much better one): was 5A554C1C8FD5ECAE; run 565 (D100: real players shoot at their own rate, and a shooting role leans less on a man's threes): was 09ED669DA05887F3; run 561 (D98): was 3BA72EBCE4E9A623; run 551 (real players' passing, vision, rebounding, blocks and free throws from their own rates): was 7E73ADCFD015B338; run 482 (H666 + the shooter's long rebound): was D5F41AB347316311; run 481 (U3, H666): a stretch big keeps his threes in a big role (was 6E4562A91BBBED7D); run 465 (H609 + H599): who steals (was C99CAF36D1C4F162); run 443 (H271 + H581): the shooting knee, bases and three rate (was C5FB3A7119D975CD); run 427 (D90): knocks and Severe injuries last longer, the injury's return date (was 17C66455C4DF7EA5); run 423 (H508): real players' defence ratings (was B6FD6A4E387073F3); run 412 (D91 C): the clock runs through the live ball (was 63DB28AB2C28B5A9); run 409 (D84 B): the pros' pace rises (was EEB5C423C954D5C5); run 406 (H537): rebounds spread and the pros' usage 1.3 (was 3C1EECD93F0358E4); run 403 (D82 B): fit and the matchup count twice (was AA90C11D1FE526DE); run 402 (H453): shot creation leads a player's shots, the role leans them (was C9164C5CCC5D06D0)
    }

    [Fact]
    public void The_play_log_changes_nothing_in_the_result()
    {
        var off = Box(OneGame(keepLog: false));
        var on = Box(OneGame(keepLog: true));
        Assert.True(FirstDifference(off, on) == null, FirstDifference(off, on));
    }

    [Fact]
    public void A_seeded_game_gives_the_pinned_play_by_play()
    {
        var r = OneGame(keepLog: true);
        Assert.NotEmpty(r.PlayLog);
        // Run 316 (H345): re-pinned for the wording only ("to stop an 8-0 run"); undoing the article gives the old pin 6E157BF757A41AF1.
        // Run 371 (H459): re-pinned for the period recaps only (the scorer named is from the side that won the period); the box pins stand.
        // Run 380 (D83 A): re-pinned with the box (was F6D03B0160A19F8A).
        Pin("play-by-play, seed 12345", "8FF28B3BE5364735", r.PlayLog);   // run 588 (H998 + K113): was 4EA888CA87443F15; run 565 (D100): was 047BE8F8817E0E1F; run 561 (D98): was F1F6D6286D8A8CED; run 551: was 16B4DC05C4B991A6; run 482: was 3D30BAF6E83D90A9; run 481 (U3, H666): was 16314AEF62E27414; run 465 (H609 + H599): was 0794891B1411DD29; run 443 (H271 + H581): was FFA573C7EAB57BD8; run 423 (H508): was 8530287EED803DDB; run 412 (D91 C): was D8BA767772FAB3C7; run 409 (D84 B): the pros' pace rises (was FCD643AB734E8D05); run 406 (H537): was 8E5250331C5B2272; run 403 (D82 B): was 114CE9AE55949283; run 402 (H453): who shoots (was E379467D0195A9BA); run 391 (H357): was CAAF13659905AF47 (rest nights)
        // The game flow (the chart's points) is part of what the live screen shows.
        Pin("game flow, seed 12345", "ED2963D619F0396E" /* run 588 (H998 + K113): was 4EE17A8202C9A4FC; run 565 (D100): was 348478FB943C0719; run 551: was 1C6BF4CCC0E90396; run 482: was 217F653D3FB368A1; run 481 (U3, H666): was ACA939CB98CAD5C5; run 465 (H609 + H599): was 7165B9F74A964556; run 443 (H271 + H581): was CDC0FAE2461777DC; run 423 (H508): was 04CEF20D4A103B37; run 412 (D91 C): was 21FEA7E996B7505E; run 409 (D84 B): was B159D4D7E54C39D6; run 403 (D82 B): was FED59E884270BEF8; run 402 (H453): was 8820E3B99A43BCB7; run 391 (H357): was 58777DD8BE63CE3F */, r.Flow.Select(f => $"{f.Elapsed:F1} {f.Period} {f.Home}-{f.Away} {f.Scorer?.Id}").ToList());
    }

    [Fact]
    public void The_same_game_on_a_fresh_world_is_the_same_game()
    {
        var a = OneGame(keepLog: true); var b = OneGame(keepLog: true);
        Assert.True(FirstDifference(Box(a), Box(b)) == null, FirstDifference(Box(a), Box(b)));
        Assert.Equal(a.PlayLog, b.PlayLog);
    }

    [Fact]
    public void A_live_game_stepped_to_the_end_matches_the_quick_game()
    {
        // The live screen steps a game possession by possession (`StartLive`); with nobody changing anything it plays
        // the same game as `Simulate` with the play log on (computer clubs, whose tactics are on auto).
        var quick = OneGame(keepLog: true);
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        var t = league.Teams.OrderBy(x => x.Id).ToList();
        var live = new GameSimulator().StartLive(t[0], t[1], league.Rules, 12345, GameDay);
        int steps = 0;
        while (live.Step()) steps++;
        Assert.True(steps > 150, $"a game is about 200 possessions ({steps})");
        Assert.True(FirstDifference(Box(quick), Box(live.Result)) == null, FirstDifference(Box(quick), Box(live.Result)));
        Assert.Equal(quick.PlayLog, live.Result.PlayLog);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The baseline's fingerprints (claude/baseline.md, run 56): `hardwood bench` must keep printing these.

    [Theory]
    // Runs 112-113 (H105): stars take more shots (role ties go to the shooting role; a star bonus above CA 155; sharpness 1.65 → 1.4),
    // so every engine pin moved (was 22839796 / 22262109; seasons 296382 / 296763; game 74122B34…, log DE8EF515…, career FA6B5666…).
    // Run 118 (H110): the SuperSonics and Aces are stocked by an expansion draft of real players (every real club loses one
    // bench player), so the league's teams changed (was 22605263 / 22482269; seasons 294868 / 295503; game 5AB24971…,
    // log 24A8AB7F…, career 23333733…).
    [InlineData(2026UL, 22510285L)]   // run 588 (H998 + K113: who starts and for how long): was 22697471; run 565 (D100): was 22799404; run 563 (D99: Jokić and the few like him play their own way, a passer frees his team-mates; a few made-up players are born with a gift): was 22750340; run 561 (D98: guards and wings block shots; a blocked ball is in the air for less time than a miss, so clocks and then games move): was 22837373; run 551 (real players' passing, vision, rebounding, blocks and free throws from their own rates): was 22647340; run 482 (U3 part 2, H666): stretch bigs keep their threes, a three-point shooter is out of the pack on his own miss (was 22600317); run 481 (U3, H666): stretch bigs keep their threes (was 22635214); run 465 (H609 + H599): who steals (was 22586435); run 464 (H615 + H616): the star term tops out at 0.7, the rim knee 0.2 (was 22758419); run 463 (K52): tactical familiarity (was 22792445); run 443 (H271 + H581): the shooting knee (was 22845564); run 423 (H508): real players' defence ratings (was 22338274); run 412 (D91 C): the clock runs through the live ball (was 24603153); run 409 (D84 B): the pros' pace rises (was 22685308); run 406 (H537): rebounds spread, usage 1.3 (was 22833500); run 403 (D82 B): fit and the matchup count twice (was 22772647); run 402 (H453): who shoots (was 22598498); run 389 (H394): turnovers and offensive rebounds (was 22825459); run 387 (H432): the fourth quarter (was 22967584); run 380 (D83 A): the rebound trip (was 22904708); run 168: re-pinned for timeouts (#1064), which rest the five on the floor
    [InlineData(77UL, 22986275L)]   // run 588 (H998 + K113): was 22728163; run 565 (D100): was 22689289; run 563 (D99): was 22722286; run 561 (D98): was 22742245; run 551: was 22262068; run 482 (H666 + the shooter's long rebound): was 22404169; run 481 (U3, H666): was 22282106; run 465 (H609 + H599): was 22451148; run 464 (H615 + H616): was 22857164; run 463 (K52): was 22907277; run 443 (H271 + H581): was 22876282; run 423 (H508): was 22134982; run 412 (D91 C): was 24139275; run 409 (D84 B): was 22339282; run 406 (H537): was 22393378; run 403 (D82 B): was 22474205; run 402 (H453): was 22337993; run 389 (H394): was 22819524; run 387 (H432): was 22946584; run 380 (D83 A): was 22686573
    public void The_bench_games_match_the_baseline(ulong seed, long expected)
    {
        // The same loop as `Bench.Run`'s game table: a warm-up game, then 200 pairs rotating through the league.
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026);
        var sim = new GameSimulator();
        var t = league.Teams;
        sim.Simulate(t[0], t[1], league.Rules, seed ^ 0xBEEF, keepLog: false);
        long points = 0;
        for (int i = 0; i < 200; i++)
        {
            var home = t[(i * 7 + 2) % t.Count]; var away = t[(i * 11 + 5) % t.Count];
            if (home == away) away = t[(i * 11 + 6) % t.Count];
            var res = sim.Simulate(home, away, league.Rules, seed + (ulong)i, keepLog: false);
            points += res.Home.Points * 1000 + res.Away.Points;
        }
        Assert.Equal(expected, points);
    }

    [Theory]
    // Run 101 (H78): the schedule's dates changed (was 296945 / 296650, OKC both); scoring moved under 0.2%, and seed 77's
    // title now goes to Detroit (a different playoff draw, not a strength change).
    // run 113 (H105): stars take more shots (scoring -0.3%); the title goes to Philadelphia (was 295611 / 295512).
    // Run 116: the AI doubles and shadows the go-to man the engine feeds (not simply the best-rated player): points -0.25% / -0.003%; seed 2026's title goes to Detroit (a different playoff draw).
    // Run 118 (H110): the expansion draft (see above): points +0.15% / -0.4%; the titles go to OKC / Golden State (different playoff draws).
    [InlineData(2026UL, "DET", 290773L)]   // run L7 (H775: a man out for weeks has no minutes line in his mood): was 289860, OKC (DET: another playoff draw); run 588 (H998 + K113: who starts and for how long): was 290331, DET (OKC: another playoff draw); run 572 (OKC before, another playoff draw; H940): short of eight fit men, only men with a knock make up the numbers, for a few minutes (the hurt used to play in full): was 290486; run 565 (D100): was 291809, DET (OKC: another playoff draw); run 563 (D99): was 288924, LAL (DET: another playoff draw); run 561 (D98): was 290403, DET (LAL: another playoff draw); run 551 (real players' passing, vision, rebounding, blocks and free throws from their own rates): was 290371; run 524 (H707): a rookie-scale deal or one begun this season isn't "feeling underpaid", so morale moves every game (was 288968, OKC; DET: another playoff draw); run 504 (S3): tiredness carries between games and rest nights follow it (was 289574, DET; OKC: another playoff draw); run 482 (H666 + the shooter's long rebound): was 290375, OKC (DET: another playoff draw); run 481 (U3, H666): stretch bigs keep their threes (was 291583, PHI); run 465 (H609 + H599): who steals (was 290431, MIN); run 464 (H615 + H616): the star ceiling and coasting top seeds (was 291244, SAS); run 463 (K52): tactical familiarity (was 291291, OKC); run 443 (H271 + H581): the shooting knee (was 291991, MIN); run 427 (D90): injuries last longer (was 293539, DET); run 423 (H508): real players' defence ratings (was 291876, OKC); run 412 (D91 C): the clock runs through the live ball (was 318027, DET); run 409 (D84 B): the pros' pace rises (was 295063, OKC); run 406 (H537): rebounds spread, usage 1.3 (was 293848, OKC); run 403 (D82 B): the plan counts twice (was 292123, PHI); run 402 (H453): who shoots (was 292691, OKC); run 391 (H357): injuries and rest nights (was 294139, PHI); run 389 (H394): was 295664, SAS (PHI: another playoff draw); run 387 (H432): the fourth quarter (was 296863, OKC); run 380 (D83 A): the rebound trip (was 296754, SAS; OKC, a different playoff draw); run 253 (W7b): a loyal player waits longer to ask out (was 296829, run 252; 297074, run 168); SAS, was DET (a different playoff draw)
    [InlineData(77UL, "DET", 291493L)]   // run L7 (H775): was 291005, GSW (DET: another playoff draw); run 588 (H998 + K113): was 291149, DET (GSW: another playoff draw); run 572 (OKC before, another playoff draw; H940): short of eight fit men, only men with a knock make up the numbers, for a few minutes (the hurt used to play in full): was 292133; run 565 (D100): was 289401, DET (OKC: another playoff draw); run 563 (D99): was 290367, PHI (DET: another playoff draw); run 561 (D98): was 289634, DET (PHI: another playoff draw); run 551: was 289654, LAL (DET: another playoff draw); run 524 (H707): was 288213, DET (LAL: another playoff draw); run 504 (S3): tiredness carries (was 290420, CLE; DET: another playoff draw); run 482 (H666 + the shooter's long rebound): was 290609, SAS (CLE: another playoff draw); run 481 (U3, H666): was 291232, DET (another playoff draw); run 469 (S1): the playoff calendar (was SAS: rested legs, another playoff draw); run 465 (H609 + H599): was 291446, HOU; run 464 (H615 + H616): was 290595, DET; run 463 (K52): was 291763, OKC; run 443 (H271 + H581): was 293876, SAS; run 427 (D90): was 294088, DET; run 423 (H508): was 292403; run 412 (D91 C): was 318707; run 409 (D84 B): was 294573; run 406 (H537): was 296120, SAS (DET: another playoff draw); run 403 (D82 B): was 293749, LAL; run 402 (H453): who shoots (was 293910, SAS); run 391 (H357): injuries and rest nights (was 293133; SAS again after a different playoff draw); run 389 (H394): was 295617, DET (SAS: another playoff draw); run 387 (H432): was 296159, PHI; run 380 (D83 A): the rebound trip (was 296357, DET; PHI); run 338: the world's made-up pros rated below CA 125 move the generator's later draws (the NBA's made-up depth); was 296866, SAS (run 253, W7b); DET (a different playoff draw)
    public void The_bench_season_matches_the_baseline(ulong seed, string champion, long expected)
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026);
        var rng = new Rng(seed ^ 0xABCDEF);
        var schedule = ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), rng);
        var outcome = new SeasonSimulator(rng).Run(league, schedule);
        Assert.Equal(expected, outcome.RegularSeason.Sum(g => (long)g.Home.Points + g.Away.Points));
        Assert.Equal(champion, outcome.Champion!.Abbreviation);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // A managed career

    private static int BenchClub(ulong seed)
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026);
        return probe.Teams.OrderBy(t => QuickSim.Strength(t)).ElementAt(14).Id; // the bench's club: the 15th strongest
    }

    private static void Days(GameSession s, int n) { for (int i = 0; i < n; i++) s.AdvanceDay(); }

    private static string TempSave() => Path.Combine(Path.GetTempPath(), $"hw-char-{Guid.NewGuid():N}.hwsave");

    private static string CopyOf(string path)
    {
        var copy = TempSave();
        File.Copy(path, copy);
        return copy;
    }

    private static void Clean(params string[] paths)
    {
        foreach (var p in paths)
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(p) + "*"))
                try { File.Delete(f); } catch (IOException) { }
    }

    [Fact]
    public void A_career_without_saves_plays_the_pinned_first_month()
    {
        var s = GameSession.NewGame(2026, BenchClub(2026), savePath: null);
        Days(s, 30);
        Assert.True(s.Results.Count > 100, $"a month of NBA games ({s.Results.Count})");
        // Run 95 (C5 part 2, #848): re-pinned (was CF89DF441AA947D3 since run 57). The college world plays on the session's
        // random stream, and scheduled rivals and arena home courts change college scores, so a few quick-sim tie-breaks
        // draw differently and the NBA's days after them move. The NBA's own odds are unchanged (audit on both seeds).
        // Run 101 (H78): re-pinned (was F5CA4EEE5084B908 since run 95). The schedule's dates changed (no third straight day,
        // ~14 back-to-backs a team, the season runs to Apr 12), so games fall on different days; no random draw changed.
        // Run 121 (H123): re-pinned (was 4AA117BC5C5D7490 since run 101). The made-up pros abroad are generated against a
        // per-league ceiling, so the world's clubs and their quick-sim games differ, and the session's stream moves with them.
        // The NBA's rosters on day one are unchanged; the audit's NBA metrics stay in band on both seeds.
        // Run 128 (D80 A, four college years): re-pinned (was 73DBDEB0B8B1D8C0 since run 121). College rosters are four age
        // groups with bigger classes, so the world is generated from a different number of draws and the session's stream moves.
        // Run 130 (CP1, the top band of each class): re-pinned (was EF04EA9CAF3C66EE since run 128). Every college and
        // high-school class draws its franchise and five-star prospects first, so the world uses different draws. The NBA
        // bench seasons stay on their pins.
        // Run 147 (K15b, decommitments): re-pinned (was 1FC57B04229F63BB since run 134). A verbal commit's flip changes
        // which programs have scholarships open, so the world's recruiting draws (shared with the season) move.
        // Run 156 (H159, a full college schedule): re-pinned (was 03E88F9310A12021 since run 147). Every program plays about
        // 30 regular-season games from November 3 and the invitationals are drawn first, so the college world uses different
        // draws on the shared stream. The NBA's schedule and odds are unchanged.
        // Run 163 (H171, on purpose with K21): re-pinned (was 2F5E2E304E34C26C since run 156). An invited program books one
        // fewer non-conference game (7 for a 20-game conference), so November's college schedule and its quick-sim draws on the
        // shared stream move. March's shooting night isn't reached in a month. The NBA's schedule and odds are unchanged.
        // Run 176 (H159 again): re-pinned (was 249C3CAD0011DCF3 since run 163). An invited program books one more
        // non-conference game (8 for a 20-game conference; a first-round invitational loser played 28), so November's college
        // schedule and its quick-sim draws on the shared stream move. The NBA's schedule and odds are unchanged.
        // Run 214 (I6a, the national-team job): re-pinned (was 96C84F8D7D7572A6 since run 176). Only the inbox line moved: the
        // federations' offers arrive on Oct 15 (one more message). With that message taken out, the old pin holds exactly.
        // Run 217 (K5, real clubs abroad): re-pinned (was 16F28036D92D2B1E). The real clubs' standing and arena sizes shape the
        // rosters and budgets abroad. With both taken out (names and abbreviations alone), the old pin held exactly.
        // Run 218 (K5 slice 2: eight more leagues' real clubs): re-pinned (was D88ED375B3F43A1F) for the same reason; with the
        // standing and capacities taken out, the old pin held exactly again.
        // Run 219 (K5 slice 3: nine more leagues) re-pinned (was F7D0EC335FFA5A5E), the same way: names alone keep the old pin.
        // Run 221 (W1, the media cast): re-pinned (was CAB48C3C9C4B0D58). Only the inbox line moved: the columnists' preseason
        // picks arrive on day one (one more message). With that message taken out, the old pin holds exactly; picks draw nothing.
        // Run 222 (the real formats): re-pinned (was 42A3A240E402A93E). The EuroLeague's field is 20 clubs from Sep 29 and the
        // EuroCup's 20, so the world plays more (and different) games in the first month on the shared stream.
        // Run 223 (the NBA Cup): re-pinned (was A6EDA6525EB313C1). The cup's group games are set on their November nights and
        // the knockout nights are kept free, so the NBA schedule's dates (and the order games draw from the stream) differ.
        // Run 224 (K45, the short pro Welcome): re-pinned (was 9BC1E92A6C0C6A16). Only the inbox line moved: the Welcome's
        // data notes are their own "About this world" message (one more). With that message taken out, the old pin holds exactly.
        // Run 227 (the EuroCup's two groups): re-pinned (was A753321B2903C9C9). Its 20 clubs play 18 group rounds (180 games, not
        // 190), so the first month's quick results draw differently on the shared stream. With the old profile the old pin holds.
        // Run 233 (the domestic real club counts): re-pinned (was 14656BECA739BE78). Ten leagues abroad reach their real sizes
        // (29 more clubs, 50 rounds in the B.League), so the first month's quick results draw differently on the shared stream.
        // With the added clubs taken out (and Argentina on its old weekends), the old pin holds exactly.
        // Run 236 (H236): re-pinned (was 98630E4249F29206). The world's round robins alternate home and away, so every league
        // abroad plays its first month with different home sides.
        // Run 245 (the ABA League's 18, VTB's 2026-27 clubs, Stade Malien): re-pinned (was E630DFC0CB9898B4). Eight more clubs
        // and the ABA's Saturday-and-Monday rounds move the first month's quick results on the shared stream.
        // Run 252 (H254): pairings split home and away (was B4CE642EA546E2D3, run 245).
        // Run 266 (H151): re-pinned (was 134BD393ADAFF939). Each league abroad and below the NBA is given money its players cost, so
        // the day-one banks abroad (a share of revenue) are smaller. With the banks taken out the first month is line for line the same.
        // Run 324 (H374): re-pinned (was F598FA36DAA6B610). Only the inbox line moved: the weekly title's record says
        // "in the league", not "overall". With "overall" put back, the old pin holds exactly.
        // Run 338 (danny-nba-top-league-dec5): re-pinned (was CAC2569D71A67221). Made-up pros abroad and in the pyramid are
        // rated below CA 125 (GameWorld.OutsideTop), so the world's clubs, its quick results and the generator's later draws move.
        // Run 373 (H455): re-pinned (was 81520DB9C1CDA71D). Domestic games beside a EuroLeague or EuroCup game move to another day,
        // so the world's games are played in a different order on the shared stream. No random draw was added.
        // Run 380 (D83 A, the rebound trip): re-pinned (was 4D6199D25CDF2208); every game moves.
        // Run 387 (H432, the fourth-quarter catch-up only on leads of 6-10): re-pinned (was 81C411F6D637A395); every pro
        // game with a fourth-quarter lead moves. College games are unchanged.
        // Run 581 (K110 B, Danny, Dec 29): re-pinned (was 29F2128B4CBA83EF since run 577). Players grow on the first of each month from November, so
        // the days from Nov 1 are played by slightly better young men. With that step switched off the old pin still held.
        // Logic run L5 (H1077): re-pinned (was 3BEDCAB03B1CA778 since run 588). The EuroLeague, played in the full engine, reads both clubs on one
        // scale, so its games move and later draws on the shared stream with them. With the EuroLeague on quick results (fullSim: none), 60 days
        // of this seed are the same game for game before and after, in every league and in college.
        Pin("career seed 2026, 30 days, no saves", "D89A82AEC978049D" /* run 588 (H998 + K113): every full-engine game moves with who starts and for how long (was 22C7534B6242B6AE); run 577 (N1): a side learns its plan in 40-minute pro games too, so the EuroLeague (played in the full engine) moves; with that one line off the old pin holds exactly (was F5E773A5C4644873); run 565 (D100): was 46F2B5A871F6237E; run 563 (D99): was 7F6AD46AFF9834AC; run 561 (D98): was 29E49EB0AAF1219C; run 551: real players' ratings from their own rates, so every NBA game moves (was 23719E6DCEE760F7); run 524 (H707): a rookie-scale deal or one begun this season isn't "feeling underpaid", so morale moves every NBA game; no random number is read (was 1FB142133AA2C908); run 520 (H683): a new career's first day counts last season's men a season together and starts each man at his own mood, so chemistry and morale move every NBA game; no random number is read (was E1DC9AF976CE629E); run 516 (H677): a borrower pays at least 10% of the wage, so the computer clubs' Oct 18 loans that asked less no longer start and the pyramid's rosters move; no random number is read (was 670580BDF6EBDEFD); run 508 (H571): your assistant rests your men by the computer coaches' rule while the rotation is his, so Phoenix's nights move (was A2963A622BE44A21); run 504 (S3): tiredness carries between games (was 84459CB298786830); run 497 (L11 part 2): the NBA's schedule keeps seven days free for the National Cup (the Round of 64's Wednesday to Friday and four Thursdays), so the builder spreads the 82 games over fewer days from opening night; no random number is read (was 5852C38CB10753C6); run 489 (L6 part 2): computer clubs make loans of their own on Oct 18, so rosters in the pyramid and a few NBA benches move; hashed, no random number is read (was 3B525D3491A5F192); run 488 (L6 loans): a lower club asks Phoenix to borrow a young player on Oct 18, so only the inbox line moves; nothing is accepted and no random number is read (was 2F28DB25D015D764); run 485 (L5): tight lower-division budgets move the pyramid's and the world's signings (was DD7C0DA62BE86733); run 482 (H666): was BC132A8D66F314F2; run 481 (U3): was 3A975F7CBE4E53E7 */, Session(s));   // run 470 (S2 + S4): 50-game lower tiers from mid-October, playoff games after a day off, games moved around the cup knockout nights (was F09D9C36619247E1); run 465 (H609 + H599): who steals, real hands and made-up players' gamble (was 2E9AF181104525DB); run 464 (H615 + H616): stars take fewer shots (was C93907712320146F); run 463 (K52): a pro side learns the plan it runs, so every pro game from the second moves (was 643E0CA6B802240A); run 445 (K53): real clubs abroad open by their real standing, so the rosters and quick results abroad move (was 848654E8807AD5B7); run 443 (H271 + H581): the shooting knee moves every result (was 30685451242E54D5); run 432 (H579): a pro coach is not sent a digest of only high-school recruiting, so the inbox count moves; no game moves (was FE64EC43C43ED5CC); run 428 (#1830 full weight): real clubs' money reads the whole fan base (was A4A42E3664E798C4); run 427 (D90): injuries last longer (was A4EF1053B09FC06D); run 426 (H362): home-minded recruits weigh home more, so the college commits move (was 38EFD1A984FF5C3B); run 425 (H476): real clubs' fan bases from market and history, so revenue and the facilities seeded from it move (was AF6CEAA13B6A2AEB); run 423 (H508): real players' defence ratings, every pro game moves (was C2530E2FEF4987A0); run 415 (D91 C part 3): college and FIBA run the live-ball clock, so the college season and the leagues abroad move (was 1477198162C08370); run 412 (D91 C): the pros' clock runs through the live ball (was 0F5F7C4BB65DC167); run 410 (H517): clubs abroad measure fits against their own league, so the EuroLeague moves (was BCEFBBD2DF7A2085); run 409 (D84 B): the pros' pace rises (was E14333499B217CD0); run 408 (H542): the college bids and booked games follow the seed, so the college season moves (was 77F27DE32D9C14C8); run 406 (H537): every pro game moves (was B25C7741C3F16D3C); run 404 (H539): the LKL plays 36, so the world abroad moves (was F8740E3D49E151AD); run 403 (D82 B): the plan counts twice (was F700045420D7FECC); run 402 (H453): who shoots, every game moves (was DC8C00F14786CE1E); run 393 (I2): the season draw reads no random numbers for the invitationals; was 43F11E1E78FCA682
    }

    [Fact]
    public void Watching_your_game_live_plays_the_same_day_as_Continue()
    {
        // The live screen (`BeginLiveDay` / `FinishLiveDay`) draws your game's seed where Continue would, so watching
        // a game without touching anything gives the same day as pressing Continue, game for game. K65 (run 354):
        // the halftime read (#268) included; it was left out of watched games before.
        var id = BenchClub(2026);
        var quick = GameSession.NewGame(2026, id, savePath: null);
        var watched = GameSession.NewGame(2026, id, savePath: null);
        int games = 0;
        for (int d = 0; d < 35; d++)
        {
            bool mine = watched.HumanPlaysToday;
            quick.AdvanceDay();
            if (mine)
            {
                var (live, played) = watched.BeginLiveDay();
                Assert.NotNull(live);
                while (live!.Step()) { }
                watched.FinishLiveDay(live, played);
                games++;
            }
            else watched.AdvanceDay();
        }
        Assert.True(games >= 6, $"some games watched ({games})");
        var a = Session(quick).Where(l => !l.StartsWith("inbox")).ToList();
        var b = Session(watched).Where(l => !l.StartsWith("inbox")).ToList();
        Assert.True(FirstDifference(a, b) == null, FirstDifference(a, b));
        Assert.Equal(quick.Inbox.Count, watched.Inbox.Count);
    }

    [Fact]
    public void A_saved_career_loads_as_the_same_career_and_two_loads_play_the_same_future()
    {
        var path = TempSave(); string? a = null, b = null, c = null;
        try
        {
            var s = GameSession.NewGame(2026, BenchClub(2026), path);
            Days(s, 6); // the day loop saves as in play (every 7 days and at phase changes since D74 B)
            s.SaveNow();
            var before = Session(s);
            a = CopyOf(path); b = CopyOf(path);
            var la = GameSession.Load(a); var lb = GameSession.Load(b);
            Assert.True(FirstDifference(before, Session(la)) == null, "load A: " + FirstDifference(before, Session(la)));
            Assert.True(FirstDifference(before, Session(lb)) == null, "load B: " + FirstDifference(before, Session(lb)));

            // Two loads of one save play the same future (a bug report's save replays).
            Days(la, 8); Days(lb, 8);
            Assert.True(FirstDifference(Session(la), Session(lb)) == null, "two loads' futures: " + FirstDifference(Session(la), Session(lb)));

            // A save of a loaded career loads back the same again.
            la.SaveNow();
            c = CopyOf(a);
            Assert.True(FirstDifference(Session(la), Session(GameSession.Load(c))) == null, "save of a load: " + FirstDifference(Session(la), Session(GameSession.Load(c))));
        }
        finally { Clean(path, a ?? "x-none", b ?? "x-none", c ?? "x-none"); }
    }

    [Fact]
    public void Saving_draws_from_the_random_streams_and_a_reload_plays_on_the_same()
    {
        // An invariant for Phase 2 (D74): each save takes one number from the session's and the world's random streams
        // (the seeds a reload starts from), so a career that saves plays a different future from one that doesn't. A faster
        // save must keep drawing them, or results move. Since K30 (run 178) the save also restarts both streams from the
        // seeds it wrote, and a load restarts them after its own steps, so carrying on after a save and loading that save
        // play the same future (it was a different one before v0.166.0).
        var id = BenchClub(77);
        var path = TempSave();
        try
        {
            var plain = GameSession.NewGame(77, id, savePath: null);
            var saving = GameSession.NewGame(77, id, path);
            var first = Session(plain);
            Assert.True(FirstDifference(first.Skip(1).ToList(), Session(saving).Skip(1).ToList()) == null, "the same career on day one");
            Days(plain, 10); Days(saving, 10);
            Assert.NotEqual(Hash(Session(plain)), Hash(Session(saving)));

            // Loading a save and carrying on in memory: the same future from the same day (K30). (The day loop saves every
            // 7 days since D74 B, #635, so save today first.)
            saving.SaveNow();
            var copy = CopyOf(path);
            try
            {
                var loaded = GameSession.Load(copy);
                Assert.True(FirstDifference(Session(saving), Session(loaded)) == null, FirstDifference(Session(saving), Session(loaded)));
                Days(saving, 5); Days(loaded, 5);
                Assert.True(FirstDifference(Session(saving), Session(loaded)) == null, FirstDifference(Session(saving), Session(loaded)));
            }
            finally { Clean(copy); }
        }
        finally { Clean(path); }
    }

    [Fact]
    public void A_career_saved_in_the_playoffs_and_the_summer_loads_the_same()
    {
        // Played without daily saves (quick), then saved at the two points where the most state lives outside the
        // tables: mid-playoffs (series and their games) and the summer (the offseason's phase, draft and contracts).
        var path = TempSave(); var copies = new List<string>();
        try
        {
            var s = GameSession.NewGame(2026, BenchClub(2026), savePath: null);
            int guard = 0;
            while (s.Phase != SessionPhase.Postseason && guard++ < 400) s.AdvanceDay();
            Assert.Equal(SessionPhase.Postseason, s.Phase);
            Days(s, 6);
            Check("mid-playoffs", 4);

            while (s.Phase != SessionPhase.Offseason && guard++ < 600) s.AdvanceDay();
            Assert.Equal(SessionPhase.Offseason, s.Phase);
            Check("the summer", 0);
            for (int i = 0; i < 3 && s.Phase == SessionPhase.Offseason; i++) s.AdvanceOffseason();
            Check($"the summer, {s.Offseason?.Phase}", 0);

            void Check(string when, int days)
            {
                s.Save = new Hardwood.Core.Persistence.SaveFile(path);
                s.SaveNow();
                var before = Session(s);
                var a = CopyOf(path); var b = CopyOf(path); copies.Add(a); copies.Add(b);
                var la = GameSession.Load(a); var lb = GameSession.Load(b);
                Assert.True(FirstDifference(before, Session(la)) == null, $"{when}: " + FirstDifference(before, Session(la)));
                Assert.Equal(s.Offseason?.Phase, la.Offseason?.Phase);
                if (days > 0) { Days(la, days); Days(lb, days); }
                else if (la.Phase == SessionPhase.Offseason) { la.AdvanceOffseason(); lb.AdvanceOffseason(); }
                Assert.True(FirstDifference(Session(la), Session(lb)) == null, $"{when}, two loads' futures: " + FirstDifference(Session(la), Session(lb)));
                s.Save = null;
                _out.WriteLine($"{when}: {before.Count} lines, {Hash(before)}");
            }
        }
        finally { Clean(copies.Prepend(path).ToArray()); }
    }
}
