using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.International;

/// <summary>
/// Run 538, broadcast package item (6), the group tables and the medal podium (notebook note <c>danny-broadcast-graphics-dec22</c>):
/// read from the kept record, on the International page's ceremony view.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run538MedalBoardTests
{
    private readonly ITestOutputHelper _out;
    public Run538MedalBoardTests(ITestOutputHelper o) => _out = o;

    private static void Play(GameSession s, int year)
    {
        s.PlayInternationalOverSummer(new DateOnly(year, 5, 8), new DateOnly(year, 10, 14));
        DrawAndCeremonyTests.SetToday(s, new DateOnly(year, 10, 14));
    }

    private void Dump(MedalShow show)
    {
        _out.WriteLine($"== {show.Rec.Short} (you: {show.Mine ?? "-"})");
        foreach (var t in show.Tables)
            _out.WriteLine($"{t.Tab} [{t.Title}] line {t.Line}: {t.Note}\n   " + string.Join("\n   ", t.Rows.Select(r => $"{r.Place} {r.Code} {r.Won}-{r.Lost} {r.Diff:+0;-0;0} {r.Points} {r.Tag}")));
    }

    [Fact]
    public void Every_tournaments_tables_agree_with_its_bracket()
    {
        var s = FederationTests.NewCareer();
        string mine = FederationTests.Hire(s);
        foreach (int y in new[] { 2027, 2028, 2029 }) Play(s, y);
        var recs = s.CeremonyRecords();
        foreach (var kind in new[] { "", "Olympics", "Continental", YouthCups.U19Kind, YouthCups.U18Kind }) Assert.Contains(recs, r => r.Kind == kind);
        Assert.True(recs.Count >= 8, $"{recs.Count} tournaments");
        foreach (var rec in recs)
        {
            var show = MedalShow.Build(s, rec);
            Dump(show);
            bool cup = rec.Kind == "";
            Assert.Equal(rec.Groups.Count + (cup ? rec.Groups.Count / 2 : 0), show.Tables.Count);
            Assert.Equal(rec.Teams.Any(t => t.Code == mine) ? mine : null, show.Mine);
            var firstRound = show.Tables.Take(rec.Groups.Count).ToList();
            Assert.Equal(rec.Teams.Select(t => t.Code).Order(), firstRound.SelectMany(t => t.Rows).Select(r => r.Code).Order());
            foreach (var t in show.Tables)
            {
                int n = t.Rows.Count;
                Assert.Equal(n * (n - 1) / 2, t.Games.Count);                       // a full round robin, the carried games included
                Assert.All(t.Rows, r => Assert.Equal(n - 1, r.Won + r.Lost));
                Assert.All(t.Rows, r => Assert.Equal(2 * r.Won + r.Lost, r.Points));
                Assert.Equal(0, t.Rows.Sum(r => r.Diff));
                Assert.Equal(t.Rows.OrderByDescending(r => r.Won).Select(r => r.Won), t.Rows.Select(r => r.Won));
                Assert.All(t.Rows.Take(t.Line), r => Assert.True(r.Through));
                Assert.EndsWith(".", t.Note);
                Assert.Equal(t.Rows.Zip(t.Rows.Skip(1)).Any(p => p.First.Won == p.Second.Won && p.First.Diff < p.Second.Diff), t.Note.Contains("level on wins"));
                Assert.All(t.Rows, r => Assert.Equal(r.Through, !r.Tag.StartsWith("OUT") && r.Tag != "ELIMINATED"));
            }
            // The nations sent through are the knockouts' own field.
            var through = firstRound.SelectMany(t => t.Rows).Where(r => r.Through).Select(r => r.Code).ToHashSet();
            var later = rec.Games.Where(g => !g.Round.StartsWith("Group ")).SelectMany(g => new[] { g.Home, g.Away }).ToHashSet();
            Assert.Equal(later.Order(), through.Order());
        }

        // The Olympics: two from each of three groups and the two best thirds, in the quarter-finals.
        var olympics = MedalShow.Build(s, s.World.International.Olympics.Single());
        Assert.Equal(3, olympics.Tables.Count);
        Assert.All(olympics.Tables, t => Assert.StartsWith("The top two go to the quarter-finals; the two best third-placed teams across the groups join them.", t.Note));
        var thirds = olympics.Tables.Select(t => t.Rows[2]).ToList();
        Assert.Equal(2, thirds.Count(r => r.Tag == "BEST THIRD: IN"));
        var unlucky = thirds.Single(r => !r.Through);
        var kept = thirds.Where(r => r.Through).ToList();
        Assert.All(kept, k => Assert.True(k.Won > unlucky.Won || k.Won == unlucky.Won && k.Diff >= unlucky.Diff));
        Assert.Equal(kept.Any(k => k.Won == unlucky.Won) ? kept.Where(k => k.Won == unlucky.Won).Min(k => k.Diff) > unlucky.Diff ? "OUT ON POINT DIFF" : "OUT ON RANKING" : "ELIMINATED", unlucky.Tag);
        Assert.All(olympics.Tables, t => Assert.Equal("ELIMINATED", t.Rows[3].Tag));

        // The World Cup: a second round whose tables carry the game two teams from one group had played.
        var world = MedalShow.Build(s, s.World.International.WorldCups.Single());
        Assert.Equal(new[] { "A", "B", "C", "D", "E", "F", "G", "H", "A+B", "C+D", "E+F", "G+H" }, world.Tables.Select(t => t.Tab));
        Assert.All(world.Tables.Skip(8), t => { Assert.Equal(2, t.Line); Assert.Equal(2, t.Games.Count(g => g.Round != WorldCup.SecondRound)); });

        // Each summer message opens its own tournament.
        var told = new HashSet<string>();
        foreach (var m in s.Inbox.Where(m => m.Category == "World"))
            if (MedalShow.Story(s, m) is { } r) { told.Add($"{r.Kind} {r.Year}"); Assert.Contains(r.Year.ToString(), m.Title); Assert.Contains(r.NameOf(r.Gold), m.Title); }
        Assert.Equal(recs.Select(r => $"{r.Kind} {r.Year}").Distinct().Order(), told.Order());
        _out.WriteLine($"{told.Count} messages: " + string.Join(" | ", s.Inbox.Where(m => m.Category == "World").Select(m => m.Title)));
        var post = new InboxMessage { Id = 1, Date = s.Today, Title = $"Olympics 2028: {olympics.Rec.NameOf(olympics.Rec.Gold)} win gold", Body = "", Category = "World" };
        Assert.Same(olympics.Rec, MedalShow.Story(s, post));
        Assert.Equal("medals:" + olympics.Rec.Title, InboxRules.Link(s, post).page);
        Assert.Null(MedalShow.Story(s, new InboxMessage { Id = 1, Date = s.Today, Title = "Olympics 2032: Narnia win gold", Body = "", Category = "World" }));
        var conts = new InboxMessage { Id = 1, Date = s.Today, Title = "Continental championships 2029: a, b", Body = "", Category = "World" };
        var opened = MedalShow.Story(s, conts)!;
        Assert.Equal((2029, "Continental"), (opened.Year, opened.Kind));
        if (s.World.International.Continentals.Any(c => c.Teams.Any(t => t.Code == mine))) Assert.Contains(opened.Teams, t => t.Code == mine);
    }

    [Fact]
    public void A_youth_twelve_is_yours_only_if_you_held_the_job_at_the_jump()
    {
        var s = FederationTests.NewCareer();
        Play(s, 2027);
        var cup = s.World.International.YouthCups.Single();
        string code = cup.Groups[0][0];
        var final = GameSession.FinalDay(cup);
        var senior = s.World.International.WorldCups.Single();
        var job = s.NationalJobState;
        job.Past.Add(new NationalSpell(code, code, final.AddDays(-90), new DateOnly(2027, 8, 20)));   // gone in August
        Assert.Null(MedalShow.Build(s, cup).Mine);
        job.Past[^1] = new NationalSpell(code, code, final.AddDays(-90), new DateOnly(2027, 10, 1));
        Assert.Equal(code, MedalShow.Build(s, cup).Mine);
        Assert.Equal(senior.Teams.Any(t => t.Code == code) ? code : null, MedalShow.Build(s, senior).Mine);
    }

    /// <summary>Groups of any size, each won in draw order; the best <paramref name="ko"/> by place then share of games won go through.</summary>
    [Theory]
    [InlineData(new[] { 4, 4, 3 }, 8, 2, "The top two go to the quarter-finals; the two best third-placed teams across the groups join them.")]
    [InlineData(new[] { 5, 4 }, 8, 4, "The top four go to the quarter-finals.")]
    [InlineData(new[] { 6, 5 }, 8, 4, "The top four go to the quarter-finals.")]
    [InlineData(new[] { 5, 5, 4 }, 8, 2, "The top two go to the quarter-finals; the two best third-placed teams across the groups join them.")]
    [InlineData(new[] { 5 }, 4, 4, "The top four go to the semi-finals.")]
    [InlineData(new[] { 4, 4 }, 8, 0, "Everyone goes on to the quarter-finals.")]
    [InlineData(new[] { 4, 4, 4, 4, 4 }, 8, 1, "The winners go to the quarter-finals; the three best second-placed teams across the groups join them.")]
    public void Any_field_has_its_line_and_its_rule(int[] sizes, int ko, int line, string note)
    {
        var rec = new WorldCupRecord { Year = 2028, Name = "Test", Kind = "Continental" };
        var order = new List<(int Place, double Pct, string Code)>();
        for (int g = 0; g < sizes.Length; g++)
        {
            var codes = Enumerable.Range(0, sizes[g]).Select(i => $"{(char)('A' + g)}{i}").ToList();
            rec.Groups.Add(codes);
            for (int i = 0; i < codes.Count; i++)
            {
                rec.Teams.Add(new CupTeam(codes[i], codes[i], "", 1, 1, new()));
                order.Add((i, (codes.Count - 1.0 - i) / (codes.Count - 1), codes[i]));
                for (int j = i + 1; j < codes.Count; j++) rec.Games.Add(new CupGame(WorldCup.GroupName(g), codes[i], codes[j], 80, 70, "Aug 1"));
            }
        }
        var on = order.OrderBy(x => x.Place).ThenByDescending(x => x.Pct).ThenBy(x => x.Code).Take(ko).Select(x => x.Code).ToList();
        for (int i = 0; i < ko; i += 2) rec.Games.Add(new CupGame(ko == 8 ? WorldCup.QuarterRound : WorldCup.SemiRound, on[i], on[i + 1], 80, 70, "Aug 5"));
        rec.Games.Add(new CupGame(WorldCup.FinalRound, on[0], on[1], 80, 70, "Aug 9"));
        rec.Gold = on[0]; rec.Silver = on[1];
        var show = MedalShow.Build(GameSession.NewGame(538, 1, null), rec);
        Assert.All(show.Tables, t => { Assert.Equal(line, t.Line); Assert.Equal(note, t.Note); });
        Assert.Equal(on.Order(), show.Tables.SelectMany(t => t.Rows).Where(r => r.Through).Select(r => r.Code).Order());
    }

    private static WorldCupRecord Made(int[][] margins, int through)
    {
        // Two groups of four; group g's i-th team beats every later one by margins[g][i], and the first knockout round has the first `through`.
        var rec = new WorldCupRecord { Year = 2028, Name = "Test", Kind = "Olympics" };
        for (int g = 0; g < 2; g++)
        {
            var codes = Enumerable.Range(0, 4).Select(i => $"{(char)('A' + g)}{i}").ToList();
            rec.Groups.Add(codes);
            foreach (var c in codes) rec.Teams.Add(new CupTeam(c, c, "", 1, 1, new()));
            for (int i = 0; i < 4; i++) for (int j = i + 1; j < 4; j++) rec.Games.Add(new CupGame(WorldCup.GroupName(g), codes[i], codes[j], 70 + margins[g][i], 70, "Aug 1"));
        }
        var on = through == 4 ? new[] { "A0", "B1", "B0", "A1" } : new[] { "A0", "A2", "B0", "B1", "A1", "XX", "YY", "ZZ" };
        for (int i = 0; i < on.Length; i += 2) rec.Games.Add(new CupGame(through == 4 ? WorldCup.SemiRound : WorldCup.QuarterRound, on[i], on[i + 1], 80, 70, "Aug 5"));
        rec.Games.Add(new CupGame(WorldCup.FinalRound, "A0", "B0", 80, 70, "Aug 9"));
        rec.Gold = "A0"; rec.Silver = "B0";
        return rec;
    }

    [Fact]
    public void A_third_left_out_is_told_the_true_reason()
    {
        var s = GameSession.NewGame(538, 1, null);
        string Third(int[][] m) => MedalShow.Build(s, Made(m, 8)).Tables[1].Rows[2].Tag;
        Assert.Equal("OUT ON POINT DIFF", Third(new[] { new[] { 5, 5, 9, 0 }, new[] { 5, 5, 3, 0 } }));
        Assert.Equal("OUT ON RANKING", Third(new[] { new[] { 5, 5, 9, 0 }, new[] { 5, 5, 9, 0 } }));
        var young = Made(new[] { new[] { 5, 5, 9, 0 }, new[] { 5, 5, 9, 0 } }, 8);
        young.Kind = U23Cup.Kind;
        Assert.Equal("OUT ON TIE-BREAK", MedalShow.Build(s, young).Tables[1].Rows[2].Tag);
        var semi = MedalShow.Build(s, Made(new[] { new[] { 5, 5, 9, 0 }, new[] { 5, 5, 3, 0 } }, 4));
        Assert.All(semi.Tables, t => { Assert.Equal("The top two go to the semi-finals.", t.Note); Assert.Equal(new[] { "SEMI-FINALS", "SEMI-FINALS", "ELIMINATED", "ELIMINATED" }, t.Rows.Select(r => r.Tag)); });
        // A record with no groups kept still has its podium, and no bronze game means two steps.
        var bare = Made(new[] { new[] { 1, 1, 1, 0 }, new[] { 1, 1, 1, 0 } }, 4);
        bare.Groups.Clear();
        var b = new MedalBoardModel();
        b.Show(s, bare, groups: true);
        Assert.True(b.IsPodium);
        Assert.Equal(new[] { "B0", "A0" }, b.Podium.Select(p => p.Code));
        Assert.Equal("Gold-medal game: A0 80, B0 70", b.FinalLine);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task The_board_opens_from_the_message_and_the_page_and_fits()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run538-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = MedalBoard.Motion;
        MedalBoard.Motion = false;
        var problems = new List<string>();
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var sink = new BugFinder.BindingSink();
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            Avalonia.Logging.Logger.Sink = sink;
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "OKC");
            start.NewGame();
            var s = vm.Session!;
            string mine = FederationTests.Hire(s);
            Play(s, 2027); Play(s, 2028);
            var cup = s.World.International.WorldCups.Single();
            var olympics = s.World.International.Olympics.Single();
            // The longest names the game has, on a table and on the podium.
            void Rename(WorldCupRecord r, string code, string name) { int i = r.Teams.FindIndex(t => t.Code == code); r.Teams[i] = r.Teams[i] with { Name = name }; }
            Rename(olympics, olympics.Silver, "Bosnia and Herzegovina"); Rename(olympics, olympics.Bronze, "Central African Republic");
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            if (dir != null) Directory.CreateDirectory(dir);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            MedalBoard Board() => window!.GetVisualDescendants().OfType<MedalBoard>().Single();
            string Seen() => string.Join(" | ", Board().GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text));
            void Shoot(string when)
            {
                foreach (var (w, h, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.0), (1366, 768, 1.0), (1920, 800, 1.3), (1280, 800, 1.3) })
                {
                    window!.Width = w; window.Height = h; UiScale.Set(scale); Settle();
                    if (w != 1366 && !when.StartsWith("six")) Assert.Empty(SmallPrint.Under(9.5, Board(), window));   // H1076 (run B14)
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{when} {w} {scale} | {p}");
                    if (dir != null && w is 1480 or 1280) { window.CaptureRenderedFrame()?.Dispose(); Settle(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir!, $"run538-{when}-{w}-{scale * 100:0}.png")); }
                }
                Assert.True(Board().Narrow);
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
                Assert.False(Board().Narrow);
            }

            // Another tournament's message first: the Olympics' own ceremony, not seen, still opens by itself at the next visit.
            Assert.Same(olympics, s.UnseenCeremony());
            vm.Navigate(MainViewModel.MedalLink(cup)); Settle();
            var early = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.StartsWith("FIBA Basketball World Cup 2027", early.CeremonyTitle);
            early.Refresh(); Settle();
            Assert.StartsWith("FIBA Basketball World Cup 2027", early.CeremonyTitle);
            Assert.Same(olympics, s.UnseenCeremony());
            early.BackToMainCommand.Execute(null);
            vm.Navigate("Home"); vm.Navigate("International"); Settle();
            Assert.StartsWith("Olympic", early.CeremonyTitle);
            Assert.True(early.ShowCeremony);

            // The message opens its tournament on the podium.
            string link = InboxRules.Link(s, s.Inbox.First(m => m.Title.StartsWith("Olympics 2028: "))).page!;
            vm.Navigate(link); Settle();
            var page = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.True(page.ShowCeremony);
            var b = page.Board;
            Assert.True(b.IsPodium);
            Assert.Same(olympics, s.UnseenCeremony() ?? olympics);
            Assert.StartsWith("HSN · OLYMPICS 2028", b.Kicker);
            Assert.Contains("THE PODIUM", Seen());
            Assert.Contains("BOSNIA AND HERZEGOVINA", Seen());
            Assert.True(window.GetVisualDescendants().OfType<Grid>().Single(x => x.Name == "CeremonyAwards").IsEffectivelyVisible);
            Shoot("podium");

            // The groups by their tabs; a refresh keeps the tab and doesn't play it again.
            Assert.Equal(new[] { "GROUP A", "GROUP B", "GROUP C", "MEDALS" }, b.Tabs.Select(t => t.Label));
            for (int i = 0; i < 3; i++)
            {
                b.Tabs[i].Go.Execute(null); Settle();
                Assert.Equal(olympics.Groups[i].Order(), b.Rows.Select(r => r.Code).Order());
                Assert.Contains($"GROUP {(char)('A' + i)} · FINAL TABLE", Seen());
                Assert.DoesNotContain("Gold-medal game", Seen());
                Assert.False(window.GetVisualDescendants().OfType<Grid>().Single(x => x.Name == "CeremonyAwards").IsEffectivelyVisible);
                _out.WriteLine(Seen());
                Shoot($"group{i}");
            }
            int stamp = b.Stamp;
            page.Refresh(); Settle();
            Assert.Equal(("GROUP C · FINAL TABLE", stamp), (b.Title, b.Stamp));

            // An earlier tournament starts on its own medals; the World Cup has a tab for every group of both rounds.
            while (!page.CeremonyTitle.Contains("World Cup 2027") || page.CeremonyTitle.Contains("U19")) page.NextCeremonyCommand.Execute(null);
            Settle();
            Assert.True(b.IsPodium);
            Assert.Equal(13, b.Tabs.Count);
            b.Tabs[8].Go.Execute(null); Settle();
            Assert.Contains("SECOND ROUND, GROUPS A AND B · FINAL TABLE", Seen());
            Shoot("second");
            Assert.Equal(cup.Teams.Any(t => t.Code == mine), MedalShow.Build(s, cup).Mine == mine);

            // A table of six, with the longest status there is.
            var six = new WorldCupRecord { Year = 2028, Name = "Test", Kind = "Continental" };
            foreach (var nations in new[] { new[] { "FRA", "GER", "ESP", "ITA", "GRE", "TUR" }, new[] { "SRB", "CRO", "SLO", "LAT", "LTU", "BIH" } })
            {
                string g = WorldCup.GroupName(six.Groups.Count);
                six.Groups.Add(nations.ToList());
                foreach (var c in nations) six.Teams.Add(new CupTeam(c, "Bosnia and Herzegovina", "", 1, 1, new()));
                for (int i = 0; i < 6; i++) for (int j = i + 1; j < 6; j++) six.Games.Add(new CupGame(g, nations[i], nations[j], i == 3 && g == "Group B" ? 171 : 180, 170, "Aug 30"));
            }
            var on = new[] { "FRA", "GER", "ESP", "ITA", "SRB", "CRO", "SLO", "XXX" };
            for (int i = 0; i < 8; i += 2) six.Games.Add(new CupGame(WorldCup.QuarterRound, on[i], on[i + 1], 80, 70, "Aug 31"));
            six.Games.Add(new CupGame(WorldCup.FinalRound, "FRA", "SRB", 80, 70, "Aug 31"));
            six.Gold = "FRA"; six.Silver = "SRB";
            b.Show(s, six, groups: true);
            b.Tabs[1].Go.Execute(null); Settle();
            Assert.Equal(6, b.Rows.Count);
            Assert.Equal("OUT ON POINT DIFF", b.Rows[3].Tag);
            Shoot("six");

            // From the page's card: the group tables, on your nation's when it was there.
            page.BackToMainCommand.Execute(null); Settle();
            Assert.True(page.ShowMain);
            page.OpenGroupTablesCommand.Execute(null); Settle();
            Assert.True(b.IsTable);
            Assert.StartsWith("Olympic", page.CeremonyTitle);
            if (olympics.Teams.Any(t => t.Code == mine)) Assert.Contains(b.Rows, r => r.Mine);
            else Assert.Equal("GROUP A · FINAL TABLE", b.Title);

            // The entrance plays once when the board is on screen, and ends at rest.
            page.BackToMainCommand.Execute(null); Settle();
            MedalBoard.Motion = true;
            foreach (bool podium in new[] { true, false })
            {
                using var moved = new Moved();
                if (podium) page.OpenCeremonyCommand.Execute(null); else b.Tabs[0].Go.Execute(null);
                Settle();
                Assert.False(b.EntranceDue);
                var list = Board().FindControl<ItemsControl>(podium ? "MbSteps" : "MbRows")!;
                var part = podium ? list.GetVisualDescendants().OfType<Border>().Last(x => Equals(x.Tag, "rise"))
                    : (Control)list.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().Last(x => x.DataContext is MedalRow && x.TemplatedParent == null);
                Assert.True(moved.Did(part));
                var until = DateTime.UtcNow.AddSeconds(20);
                while (part.RenderTransform != null && DateTime.UtcNow < until) { await Task.Delay(40); Settle(); }
                Assert.Null(part.RenderTransform);
                Assert.All(list.GetVisualDescendants().OfType<Control>(), x => Assert.Equal(1, x.Opacity));
            }
        }
        finally
        {
            UiScale.Set(1.0);
            MedalBoard.Motion = oldMotion;
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); File.Delete(path);
            foreach (var p in problems) _out.WriteLine(p);
        }
        Assert.Empty(problems);
        Assert.Empty(sink.Errors);
    }
}
