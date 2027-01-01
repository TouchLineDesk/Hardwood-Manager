using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 563 (D99, Danny: "unique unicorn players like a center that can playmake should be in the game"): <see cref="Unicorns"/>.</summary>
[Collection(SharedUiState.Name)]
public class Run563UnicornTests
{
    private readonly ITestOutputHelper _out;
    public Run563UnicornTests(ITestOutputHelper output) => _out = output;
    private static readonly DateOnly Day = new(2026, 10, 1);

    private static Player Plain(Position pos, int ca, int id = 1) => new PlayerGenerator(new Rng(5), id) { Gifts = false }.Generate(pos, ca, 25, Day);

    /// <summary>A centre who passes like a point guard of his level plays through his passing, in the NBA and at a small college; one who
    /// only passes well for a centre doesn't.</summary>
    [Theory]
    [InlineData(170)]
    [InlineData(110)]
    [InlineData(60)]
    public void A_centre_who_passes_like_a_guard_plays_his_own_way(int ca)
    {
        var p = Plain(Position.C, ca);
        var usual = Roles.Best(p);
        Assert.Null(Unicorns.Of(p));
        Assert.True(Roles.Natural(Position.C, usual));
        double mean = PlayerGenerator.MeanAttributeFor(ca);
        p.Attributes[Attr.Passing] = p.Attributes[Attr.CourtVision] = (int)Math.Round(mean * 1.05);   // good for a centre: a small forward's
        Assert.Null(Unicorns.Of(p));
        p.Attributes[Attr.Passing] = p.Attributes[Attr.CourtVision] = (int)Math.Ceiling(Math.Min(19, mean * 1.3));
        foreach (var a in new[] { Attr.BallHandling, Attr.Decisions }) p.Attributes[a] = (int)Math.Round(mean);
        Assert.Equal(UnicornGift.Passer, Unicorns.Of(p));
        Assert.Equal(Role.PointForward, Roles.Best(p));
        Assert.True(Roles.Natural(p, Role.PointForward) && !Roles.Natural(Position.C, Role.PointForward));
        Assert.Equal(1, Roles.Suitability(p, Role.PointForward, college: true));   // he likes it
        Assert.Equal(usual, Roles.BestUsual(p));
        Assert.True(Roles.Suitability(p, Role.PointForward, college: false) >= 0);
    }

    /// <summary>About one made-up player in 200 is born with a gift; he is as good a player as he would have been, and nobody after him changes.</summary>
    [Fact]
    public void A_few_made_up_players_are_born_with_a_gift()
    {
        const int n = 12000;
        List<Player> Make(bool gifts)
        {
            var g = new PlayerGenerator(new Rng(99)) { Gifts = gifts };
            return Enumerable.Range(0, n).Select(i => g.Generate((Position)(i % 5), 25 + i % 170, 24, Day)).ToList();
        }
        var (with, without) = (Make(true), Make(false));
        int given = 0;
        for (int i = 0; i < n; i++)
        {
            Assert.Equal(without[i].Name, with[i].Name);
            if (AttrInfo.All.All(a => with[i].Attributes[a] == without[i].Attributes[a])) continue;
            Assert.Equal(AttrInfo.All.Sum(a => without[i].Attributes[a]), AttrInfo.All.Sum(a => with[i].Attributes[a]));
            if (Unicorns.Of(with[i]) != null) given++;
        }
        int all = with.Count(p => Unicorns.Of(p) != null);
        _out.WriteLine($"{given} given a gift, {all} have one ({string.Join(", ", with.Where(p => Unicorns.Of(p) != null).GroupBy(p => Unicorns.Of(p)).Select(x => $"{x.Key} {x.Count()}"))}); without the gifts {without.Count(p => Unicorns.Of(p) != null)}");
        Assert.InRange(all, n / 200 * 0.6, n / 200 * 1.5);   // rare, from the smallest college to the top of the NBA
    }

    /// <summary>Born, not made: over ten summers a gifted prospect keeps his own gift, and nobody grows into one, so they are as rare in ten years as today.</summary>
    [Fact]
    public void A_gift_lasts_and_nobody_grows_into_one()
    {
        var gen = new PlayerGenerator(new Rng(4)); var dev = new DevelopmentEngine(new Rng(8));
        var men = Enumerable.Range(0, 8000).Select(i => gen.Generate((Position)(i % 5), 60, 18, Day)).ToList();
        var born = men.ToDictionary(p => p, Unicorns.Of);
        foreach (var p in men) p.PotentialAbility = 80 + p.Id % 110;
        for (int year = 1; year <= 14; year++) foreach (var p in men) dev.Develop(p, Day.AddYears(year), 20);
        _out.WriteLine($"{born.Count(x => x.Value != null)} of {men.Count} born with one; at 32 {men.Count(p => Unicorns.Of(p) != null)}; the best {men.Max(p => p.CurrentAbility)}");
        Assert.InRange(born.Count(x => x.Value != null), 15, 80);
        Assert.All(men, p => Assert.Equal(born[p], Unicorns.Of(p)));
    }

    /// <summary>Jokić is one, on every seed; there are a handful in the NBA; and he makes more assists used for it than as a post scorer.</summary>
    [Theory]
    [InlineData(31UL)]
    [InlineData(77UL)]
    [InlineData(2026UL)]
    public void Jokic_runs_the_offence_and_few_others_do(ulong seed)
    {
        var (league, _) = RealWorldData.NewWorld(seed, 2026);
        var gifted = league.Teams.SelectMany(t => t.Roster).Where(p => Unicorns.Of(p) != null).ToList();
        _out.WriteLine(string.Join(", ", gifted.Select(p => $"{p.Name} {Unicorns.Of(p)}")));
        var jokic = gifted.Single(p => p.LastName == "Jokić");
        Assert.Equal(Role.PointForward, Roles.Best(jokic));
        Assert.InRange(gifted.Count, 1, 7);
        var den = league.Teams.First(t => t.Roster.Contains(jokic));
        double Assists(Role? role)
        {
            den.Tactic.Auto = false; den.Tactic.Roles.Clear(); if (role is { } r) den.Tactic.Roles[jokic.Id] = r;
            return Enumerable.Range(0, 60).Average(i => (double)(new GameSimulator().Simulate(den, league.Teams.Where(t => t != den).ElementAt(i % 25), league.Rules, (ulong)i + 1, false).Home.Lines.FirstOrDefault(l => l.Player == jokic)?.Assists ?? 0));
        }
        var (his, post) = (Assists(null), Assists(Role.PostScorer));
        _out.WriteLine($"assists {his:0.0} v {post:0.0}");
        Assert.True(his > post + 0.5, $"{his} v {post}");
    }

    /// <summary>What he is worth: his team-mates' shots, only while he plays that role; and a play run through him isn't broken when they take it away.</summary>
    [Fact]
    public void It_pays_only_when_he_is_used_for_it()
    {
        var (league, _) = RealWorldData.NewWorld(31, 2026);
        var cfg = EngineConfig.Default;
        var den = league.Teams.First(t => t.Roster.Any(p => p.LastName == "Jokić")); var jokic = den.Roster.First(p => p.LastName == "Jokić");
        var opp = league.Teams.First(t => t != den);
        List<Player> Five(Team t) => Enum.GetValues<Position>().Select(pos => t.Roster.Where(p => p.PrimaryPosition == pos).DefaultIfEmpty(t.Roster[^1]).MaxBy(p => p.CurrentAbility)!).ToList();
        var (five, theirs) = (Five(den), Five(opp));
        Assert.Contains(jokic, five);
        den.Tactic.Roles.Clear();
        var mate = five.First(p => p != jokic);
        Assert.Equal(cfg.UnicornPassEdge, Unicorns.Edge(five, den.Tactic, mate, cfg));
        Assert.Equal(0, Unicorns.Edge(five, den.Tactic, jokic, cfg));
        Assert.Equal(0, Unicorns.Edge(five.Where(p => p != jokic).ToList(), den.Tactic, mate, cfg));
        FloorSide Side(Team t, List<Player> men) => FloorSide.Of(t, t == den ? opp : den, men, _ => 1.0, false);
        double Finds(Player p) => new LiveAdvice.PlayBench(Side(den, five), Side(opp, theirs), cfg, false).Gain(CalledPlay.PostUp, p, 0).Finds;
        Assert.True(Finds(jokic) > 0); Assert.Equal(0, Finds(mate));
        Assert.Contains("passes like a point guard", CoachAi.ScoutingReport(opp, den, null));
        den.Tactic.Roles[jokic.Id] = Role.PostScorer;
        Assert.Equal(0, Unicorns.Edge(five, den.Tactic, mate, cfg)); Assert.Equal(0, Finds(jokic));
    }

    /// <summary>The picture: when he makes the pass, the ball has gone in to him at the elbow or the block, and nobody moves worse for it.</summary>
    [Fact]
    public void The_court_shows_the_offence_run_through_him()
    {
        (int Passes, int Through, double Held, DriveKickProbe.Stats St) Watch(Role role)
        {
            // A new world each time (run 565): he was hurt in the first set of games on this seed and missed all of the second.
            var (league, _) = RealWorldData.NewWorld(31, 2026);
            var den = league.Teams.First(t => t.Roster.Any(p => p.LastName == "Jokić")); var jokic = den.Roster.First(p => p.LastName == "Jokić");
            den.Tactic.Auto = false;
            den.Tactic.Roles[jokic.Id] = role;
            int passes = 0, through = 0; double held = 0, all = 0; var st = new DriveKickProbe.Stats();
            for (ulong seed = 1; seed <= 6; seed++)
                DriveKickProbe.Play(den, league.Teams.Where(t => t != den).ElementAt((int)seed), league.Rules, seed, c =>
                {
                    int s = Array.IndexOf(c.Players, jokic);
                    if (s < 0 || !c.HomeOffense || DriveKickProbe.SetWindow(c) is not { } w) return;
                    DriveKickProbe.Measure(c, st, w);
                    foreach (var b in c.Ball.Where(b => b.Mode == BallMode.Held && b.T1 > w.From && b.T0 < w.To)) { all += b.T1 - b.T0; if (b.Holder == s) held += b.T1 - b.T0; }
                    if (!c.Input.Events.Any(e => e.Kind == PlayKind.Shot && e.Other == jokic)) return;
                    passes++;
                    if (c.SetAction is "post-entry" or "high-low" or "post-split" or "handoff" or "pnr-high" or "pnr-side" or "pnr-horns" or "drive-kick") through++;
                });
            return (passes, through, held / all, st);
        }
        var (his, post) = (Watch(Role.PointForward), Watch(Role.PostScorer));
        _out.WriteLine($"his way: {his.Passes} assists, {his.Through} from a play through him, has it {his.Held:P0} of the time | {his.St}");
        _out.WriteLine($"post:    {post.Passes} assists, {post.Through}, {post.Held:P0} | {post.St}");
        Assert.True(his.Held > post.Held, $"{his.Held:P1} v {post.Held:P1}");
        Assert.True(his.St.JoltsAMinute < 7, $"{his.St.JoltsAMinute} v {post.St.JoltsAMinute}");   // (4.5 to 5.1 over twelve games for any club, he or no he)
        Assert.True(his.St.Moving >= post.St.Moving - 0.25);
    }

    private static readonly (double W, double H, double Scale)[] Sizes = { (1480, 900, 1), (1280, 800, 1), (1280, 800, 1.3) };

    /// <summary>His page says it, and so does his row on the Tactics page, in both roles.</summary>
    [AvaloniaFact]
    public void The_pages_say_what_is_different_about_him()
    {
        var probe = GameSession.NewGame(31, 1, null);
        int id = probe.League.Teams.First(t => t.Roster.Any(p => p.LastName == "Jokić")).Id;
        var s = GameSession.NewGame(31, id, null); var jokic = s.HumanTeam.Roster.First(p => p.LastName == "Jokić");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        try
        {
            foreach (var (width, height, scale) in Sizes)
            {
                s.HumanTeam.Tactic.Roles.Clear();
                var vm = new MainViewModel();
                var window = new MainWindow { DataContext = vm, Width = width, Height = height };
                try
                {
                    void Settle() { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
                    void Shot(string name)
                    {
                        if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is not { Length: > 0 } dir) return;
                        Directory.CreateDirectory(dir); window.CaptureRenderedFrame()?.Dispose();
                        using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run563-{name}-{width}-{scale * 100}.png"));
                    }
                    bool Shows(string text) => window.GetVisualDescendants().OfType<TextBlock>().Any(b => b.IsEffectivelyVisible && (b.Text ?? "").Contains(text));
                    window.Show(); vm.AttachSession(s); window.ApplyScale(scale); window.Width = width; window.Height = height; Settle();
                    vm.CurrentPage = new PlayerViewModel(vm, jokic); Settle();
                    Assert.True(Shows("Passes like a guard")); Shot("player");
                    vm.Navigate("Tactics"); Settle();
                    var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                    t.SelectedTab = TacticsViewModel.RolesTab; Settle();
                    Assert.True(Shows("He passes like a point guard. The offence runs through him")); Shot("roles");
                    var row = t.StepRows.First(r => r.Player == jokic);
                    Assert.Equal("Point Forward", row.Chosen?.Label);
                    row.Choices.First(c => c.Label == "Post Scorer").Pick(); Settle();
                    Assert.True(Shows("this role doesn't use it. Point Forward does."));
                }
                finally { window.Close(); }
            }
        }
        finally { try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
