using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 376 (Danny, Dec 8): the G League's teams in tier 2, and a logo, kits and a court for every club.</summary>
[Collection(SharedUiState.Name)]
public class Run376ClubArtTests
{
    private readonly ITestOutputHelper _out;
    public Run376ClubArtTests(ITestOutputHelper o) => _out = o;

    [Theory]
    [InlineData(2026UL)]
    [InlineData(31UL)]
    public void Tier_two_is_the_G_League(ulong seed)
    {
        var (league, world) = RealWorldData.NewWorld(seed, players: false);
        var t2 = world.Competitions.First(c => c.Key == UsaPyramid.Tier2).Clubs;
        Assert.Equal(32, t2.Count);
        Assert.All(t2, t => Assert.NotNull(GLeagueClubs.Of(t)));
        Assert.Equal(32, t2.Select(t => t.FullName).Distinct().Count());
        foreach (var t in t2.OrderBy(t => t.Conference).ThenBy(t => t.Division)) _out.WriteLine($"{t.Conference} {t.Division,-14} {t.Abbreviation,-4} {t.FullName}");
        // Danny's example: the Cruise take Detroit's place (the Foxes), and so on in every area with a team of its own.
        void Took(int id, string name) { if (t2.FirstOrDefault(t => t.Id == id) is { } c) Assert.Equal(name, c.FullName); }
        Took(5017, "Motor City Cruise"); Took(5019, "Cleveland Charge"); Took(5011, "Oklahoma City Blue"); Took(5002, "College Park Skyhawks"); Took(5005, "Osceola Magic");
        Took(5022, "Windy City Bulls"); Took(5008, "Rip City Remix"); Took(5024, "Noblesville Boom"); Took(5026, "Valley Suns"); Took(5029, "Spokane Sailors"); Took(5009, "Texas Legends"); Took(5001, "South Bay Lakers");
        _out.WriteLine(string.Join(" ", t2.OrderBy(t => t.Id).Select(t => $"{t.Id}={t.FullName};")));
        // No two clubs in the US share a code, and nobody else took one of theirs.
        var usa = league.Teams.Concat(world.Competitions.Where(c => UsaPyramid.IsNational(c.Key)).SelectMany(c => c.Clubs)).ToList();
        Assert.Equal(usa.Count, usa.Select(t => t.Abbreviation).Distinct().Count());
        Assert.Contains(t2, t => t.FullName == "Motor City Cruise");
        Assert.Empty(GLeagueClubs.Place(world, league));   // once only
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Every_emblem_draws()
    {
        var dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
        Assert.All(UsaPyramid.AllNicknames, n => Assert.True(Hardwood.Core.Graphics.ClubIdentity.Named(n), n));
        Save(dir, "run376-emblems.png", 1400, 900, ctx =>
        {
            var cols = new[] { ("#12305C", "#7CC4E8"), ("#1B1C20", "#F0742B"), ("#1D4B38", "#F4F4F4"), ("#4A2350", "#F2BC4B"), ("#B4452C", "#F4F4F4"), ("#E8B530", "#12305C"), ("#0F6A6A", "#E8B530") };
            int i = 0;
            foreach (var n in UsaPyramid.AllNicknames.Concat(new[] { "Murcia", "Baskonia", "Zaragoza", "United", "City", "Athletic", "Joventut", "Manresa" }))
            {
                var (p, s) = cols[i % cols.Length];
                var t = new Team { Id = 1, City = "C" + i, Name = n, Abbreviation = n[..3].ToUpperInvariant(), Division = "", PrimaryColor = p, SecondaryColor = s };
                Hardwood.Desktop.Controls.ClubCrest.Draw(ctx, t, new Avalonia.Rect(i % 12 * 115 + 8, i / 12 * 125 + 8, 100, 100));
                Hardwood.Desktop.Controls.ClubCrest.Draw(ctx, t, new Avalonia.Rect(i % 12 * 115 + 92, i / 12 * 125 + 100, 24, 24));
                i++;
            }
        });
    }

    /// <summary>Every pro club in the world has a floor, a kit and a crest of its own; few share all three.</summary>
    [Fact]
    public void Every_club_has_a_look()
    {
        var (league, world) = RealWorldData.NewWorld(2026, players: false);
        var pros = league.Teams.Concat(world.Clubs).DistinctBy(t => t.Id).ToList();
        var all = pros.Concat(world.College!.Programs).ToList();
        foreach (var t in all)
        {
            Assert.NotEmpty(Hardwood.Core.Graphics.ClubIdentity.Parts(Hardwood.Core.Graphics.ClubIdentity.ArtOf(t)));
            Assert.NotEmpty(Hardwood.Core.Graphics.ClubIdentity.Frame(t));
        }
        Assert.All(pros, t => Assert.NotNull(Hardwood.Core.College.ArenaDress.ForPro(t, t, "NBA").Look));
        var looks = pros.Select(t => (Hardwood.Core.Graphics.ClubIdentity.Kit(t), Hardwood.Core.Graphics.ClubIdentity.Floor(t).Pattern, Hardwood.Core.Graphics.ClubIdentity.ArtOf(t), Hardwood.Core.Graphics.ClubIdentity.Frame(t))).ToList();
        _out.WriteLine($"{all.Count} clubs ({pros.Count} pro), {looks.Distinct().Count()} different pro looks before colours");
        Assert.True(looks.Distinct().Count() > pros.Count * 0.95);
        foreach (var g in pros.GroupBy(t => Hardwood.Core.Graphics.ClubIdentity.Kit(t))) Assert.InRange(g.Count(), pros.Count / 16, pros.Count / 4);
    }

    /// <summary>The HW graphics folder: names, the two Los Angeles clubs, kits, courts, colleges and the competitions' marks.</summary>
    [Fact]
    public void The_graphics_folder_is_read()
    {
        string root = Directory.CreateTempSubdirectory("hw376").FullName;
        try
        {
            void F(string path) { var f = Path.Combine(root, "app", "disk", "graphics", path.Replace('/', Path.DirectorySeparatorChar)); Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, "x"); }
            foreach (var f in new[] { "logos/RW_NBA_G_League_Motor_City_Cruise.png", "logos/RW_NBA_G_League_Capital_City_Go-Go.png", "logos/RW_NBA_G_League_Raptors_905.png", "logos/RW_NBA_Los_Angeles_(C)_Clippers.png", "logos/RW_NBA_Los_Angeles_(L)_Lakers.png",
                "logos/DDSPB.png", "logos/DDSPBD.png", "logos/conf1logo.png", "logos/collegelogos/RW_College_Yale_Bulldogs.png", "jerseys/RW_NBA_Boston_Celtics_Home.png", "jerseys/RW_NBA_Boston_Celtics_Alternate_2.png", "courts/gamecast/RW_NBA_Boston_Celtics.jpg" }) F(f);
            var pack = Hardwood.Core.Graphics.RwPack.Find(null, Path.Combine(root, "nothing"), root);
            Assert.False(pack.IsEmpty);
            var (league, world) = RealWorldData.NewWorld(2026, players: false);
            Team T(string name) => league.Teams.Concat(world.Clubs).Concat(world.College!.Programs).First(t => t.FullName == name);
            Assert.EndsWith("Motor_City_Cruise.png", pack.LogoFor(T("Motor City Cruise")));
            Assert.EndsWith("Go-Go.png", pack.LogoFor(T("Capital City Go-Go")));
            Assert.EndsWith("905.png", pack.LogoFor(T("Raptors 905")));
            Assert.EndsWith("(C)_Clippers.png", pack.LogoFor(T("Los Angeles Clippers")));
            Assert.EndsWith("(L)_Lakers.png", pack.LogoFor(T("Los Angeles Lakers")));
            Assert.EndsWith("Yale_Bulldogs.png", pack.LogoFor(T("Yale Bulldogs")));
            var bos = T("Boston Celtics");
            Assert.EndsWith("_Home.png", pack.JerseyFor(bos, 0)); Assert.Null(pack.JerseyFor(bos, 1)); Assert.EndsWith("_2.png", pack.JerseyFor(bos, 3));
            Assert.EndsWith("Celtics.jpg", pack.CourtFor(bos));
            Assert.Null(pack.CourtFor(T("Maine Celtics")));   // the G League club never plays on the NBA club's floor
            Assert.EndsWith("DDSPB.png", pack.FindName("NBA")); Assert.EndsWith("DDSPBD.png", pack.FindName("NBA G League")); Assert.EndsWith("conf1logo.png", pack.FindName("Eastern Conference"));
            Assert.Null(pack.FindName("Western Conference"));
        }
        finally { Directory.Delete(root, true); }
    }

    /// <summary>A career from before this run: its made-up tier 2 clubs take the names, and a relegated NBA team keeps its own.</summary>
    [Fact]
    public void An_older_career_is_renamed_once()
    {
        var (league, world) = RealWorldData.NewWorld(31, players: false);
        var t2 = world.Competitions.First(c => c.Key == UsaPyramid.Tier2); var t3 = world.Competitions.First(c => c.Key == UsaPyramid.Tier3);
        // Back to made-up names, with the Wizards relegated in place of one club.
        var seeds = UsaPyramid.Profiles.First(p => p.Key == UsaPyramid.Tier2).Clubs;
        for (int i = 0; i < 32; i++) { t2.Clubs[i].City = seeds[i].City; t2.Clubs[i].Name = seeds[i].Name; }
        var wiz = league.Teams.First(t => t.Name == "Wizards"); var up = t2.Clubs[0];
        league.Teams[league.Teams.IndexOf(wiz)] = up; t2.Clubs[0] = wiz;
        var ids = t2.Clubs.Select(t => (t.Id, t.Division)).ToList();
        var done = GLeagueClubs.Place(world, league);
        Assert.Equal(32, done.Count);
        Assert.Equal("Washington Wizards", wiz.FullName);
        Assert.Equal(31, t2.Clubs.Count(t => GLeagueClubs.Of(t) != null));
        Assert.Single(t3.Clubs, t => GLeagueClubs.Of(t) != null);
        Assert.Equal(ids, t2.Clubs.Select(t => (t.Id, t.Division)).ToList());
        Assert.Empty(GLeagueClubs.Place(world, league));
    }

    /// <summary>Review: a name pack's own tier 2 stays, and the G League doesn't spill into tier 3.</summary>
    [Fact]
    public void A_name_packs_tier_two_is_left_alone()
    {
        var (league, world) = RealWorldData.NewWorld(31, players: false);
        var t2 = world.Competitions.First(c => c.Key == UsaPyramid.Tier2).Clubs;
        for (int i = 0; i < 32; i++) { t2[i].City = "Pack"; t2[i].Name = $"Club {i}"; }
        Assert.Empty(GLeagueClubs.Place(world, league));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Kits_and_floors_draw()
    {
        var dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
        var (league, world) = RealWorldData.NewWorld(2026, players: false);
        var all = league.Teams.Concat(world.Clubs).ToList();
        var clubs = new[] { "Boston Celtics", "Utah Jazz", "Motor City Cruise", "Raptors 905", "Real Madrid", "Fenerbahçe", "Panathinaikos" }.Select(n => all.First(t => t.FullName == n))
            .Concat(world.Competitions.First(c => c.Key == UsaPyramid.Tier3).Clubs.Take(5)).ToList();
        var page = new Avalonia.Controls.WrapPanel { Width = 1560, Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#171B23")) };
        var courts = new List<Hardwood.Desktop.Controls.MatchCourt>();
        foreach (var t in clubs)
        {
            var row = new Avalonia.Controls.StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Width = 780, Height = 215 };
            var court = new Hardwood.Desktop.Controls.MatchCourt { Dress = Hardwood.Core.College.ArenaDress.ForPro(t, t, "NBA"), Reserve = new Avalonia.Thickness(0), Width = 380, Height = 210 };
            courts.Add(court); row.Children.Add(court);
            row.Children.Add(new Hardwood.Desktop.Controls.TeamLogo { Team = t, Width = 90, Height = 90 });
            for (int i = 0; i < 4; i++)
            {
                string body = i switch { 0 => "#F4F1EA", 1 => t.PrimaryColor, 2 => t.SecondaryColor, _ => "#16191F" }, trim = i switch { 1 => t.SecondaryColor, _ => t.PrimaryColor };
                row.Children.Add(new Hardwood.Desktop.Controls.JerseyMark { Body = Avalonia.Media.Color.Parse(body), Trim = Avalonia.Media.Color.Parse(trim), Word = t.Name.Length <= 9 ? t.Name : t.Abbreviation, Number = "1", Shorts = true,
                    Cut = Hardwood.Core.Graphics.ClubIdentity.Kit(t), Photo = Hardwood.Desktop.Graphics.GraphicsPackService.KitFor(t, i), Width = 74, Height = 170 });
            }
            page.Children.Add(row);
        }
        var w = new Avalonia.Controls.Window { Width = 1560, Height = 1300, Content = page };
        w.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var frame = Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(w);
        Assert.Null(Hardwood.Desktop.Controls.MatchCourt.LastRenderError);
        Assert.All(courts, c => Assert.True(c.StaticBuilds > 0));
        if (dir != null) { Directory.CreateDirectory(dir); frame!.Save(Path.Combine(dir, "run376-looks.png")); }
        w.Close();
    }

    private static void Save(string? dir, string name, int w, int h, Action<Avalonia.Media.DrawingContext> draw)
    {
        using var rt = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(w, h));
        using (var ctx = rt.CreateDrawingContext()) { ctx.FillRectangle(new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#171B23")), new Avalonia.Rect(0, 0, w, h)); draw(ctx); }
        if (dir != null) { Directory.CreateDirectory(dir); rt.Save(Path.Combine(dir, name)); }
    }
}
