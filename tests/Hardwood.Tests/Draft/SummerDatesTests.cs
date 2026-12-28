using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 458 (`danny-choices-dec16`): K79, the summer's steps on their own days and your pick as draft night's story; K78's
/// smallest part, the January window's veteran bids and the window-eve story.
/// </summary>
public class SummerDatesTests
{
    private readonly ITestOutputHelper _out;
    public SummerDatesTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_summer_calendar_and_the_studio_grade()
    {
        foreach (int y in new[] { 2027, 2028, 2031 })
        {
            var d = SummerCalendar.DraftNight(y);
            Assert.Equal(DayOfWeek.Thursday, d.DayOfWeek);
            Assert.InRange(d, new DateOnly(y, 6, 21), new DateOnly(y, 6, 27));
            Assert.True(d < SummerCalendar.FreeAgencyOpens(y) && SummerCalendar.FreeAgencyOpens(y) < SummerCalendar.SummerCloses(y));
        }
        // H641 (run 462): the grade reads who was still there, not only the board's order.
        Assert.Equal("A", DraftNight.Grade(1, 7, 0));
        Assert.Equal("A-", DraftNight.Grade(5, 9, 0));
        Assert.Equal("B+", DraftNight.Grade(3, 3, 0));
        Assert.Equal("B+", DraftNight.Grade(16, 25, 0));   // OKC's 25th, the board's 16th: the best man left, not a steal
        Assert.Equal("B", DraftNight.Grade(6, 3, 1));
        Assert.Equal("B-", DraftNight.Grade(6, 3, 3));
        Assert.Equal("C", DraftNight.Grade(12, 3, 9));
        Assert.Contains("a steal", DraftNight.GradeLine(1, 7, 0));
        Assert.Contains("the best man left", DraftNight.GradeLine(16, 25, 0));
        Assert.Contains("a reach", DraftNight.GradeLine(12, 3, 9));
        // The veterans' bids: a stable draw, a fee within 80-110% of value, and a framing by the record.
        Assert.Equal(VeteranBids.Unit(31, 2026, 7, 1), VeteranBids.Unit(31, 2026, 7, 1));
        Assert.NotEqual(VeteranBids.Unit(31, 2026, 7, 1), VeteranBids.Unit(31, 2026, 7, 2));
        Assert.InRange(VeteranBids.Fee(10_000_000, 0), 8_000_000, 8_000_000);
        Assert.InRange(VeteranBids.Fee(10_000_000, 0.999), 10_900_000, 11_000_000);
        Assert.Contains("playoff push", VeteranBids.Framing(30, 20));
        Assert.Contains("for nothing", VeteranBids.Framing(20, 30));
    }

    [Fact]
    public void A_season_has_a_window_eve_and_the_summer_happens_on_its_own_days()
    {
        string dir = Path.Combine(Path.GetTempPath(), "hw-summer-dates-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var probe = GameSession.NewGame(31, 1, null);
            // Run 504 (S3): tiredness moved seed 31's results; the strongest club that ends the season with a pick (of the top three).
            GameSession s = null!;
            foreach (var id in probe.League.Teams.OrderByDescending(t => Hardwood.Core.World.QuickSim.Strength(t)).Take(3).Select(t => t.Id))
            {
                s = GameSession.NewGame(31, id, path);
                int guard = 0;
                while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
                if (s.Offseason?.PickOwners.Contains(s.HumanTeam) == true) break;
            }
            Assert.Equal(SessionPhase.Offseason, s.Phase);
            int year = s.League.Season + 1;

            // K78: the window's eve is one story, and the shut line doesn't repeat it.
            var eve = Assert.Single(s.Inbox, m => m.Title == "The window closes on January 31");
            Assert.Equal(new DateOnly(year, 1, 30), eve.Date);
            Assert.DoesNotContain(s.Inbox, m => m.Title == "The January window has shut");
            var vetBids = s.Inbox.Where(m => m.Title.StartsWith("Bid for") && m.Body.Contains("ends this summer")).ToList();
            _out.WriteLine($"eve: {eve.Body}\nveteran bids: {vetBids.Count}");
            foreach (var m in vetBids) { Assert.Equal(1, m.Date.Month); Assert.Contains(m.Date.Day, new[] { VeteranBids.FirstDay, VeteranBids.SecondDay }); _out.WriteLine($"{m.Date}: {m.Body}"); }

            // K79: the summer's first day holds the review, the awards and the lottery.
            var began = s.Today;
            Assert.Equal(began, s.SummerBegan);
            Assert.True(s.Offseason!.PickOwners.Contains(s.HumanTeam), "the strongest club should have a pick");

            s.AdvanceOffseason(); // contracts done: draft night, the computer picks until you're on the clock
            Assert.Equal(SummerCalendar.DraftNight(year), s.Today);
            s.SaveNow();
            var back = GameSession.Load(path);
            Assert.Equal(began, back.SummerBegan);   // the summer's first day survives a reload mid-draft
            Assert.Equal(s.Today, back.Today);

            var choice = back.Offseason!.Prospects.OrderByDescending(p => p.PotentialAbility).First();
            back.MakePick(choice);   // the draft ends: free agency opens on its own day
            Assert.Equal(SummerCalendar.FreeAgencyOpens(year), back.Today);
            var story = Assert.Single(back.Inbox, m => m.Title.StartsWith("Draft night: "));
            Assert.Equal(SummerCalendar.DraftNight(year), story.Date);
            Assert.Contains(choice.Name, story.Title);
            Assert.Contains("the studio's grade", story.Body);
            Assert.Contains(back.Inbox, m => m.Title == "Free agency is open" && m.Date == SummerCalendar.FreeAgencyOpens(year));
            _out.WriteLine(story.Title + "\n" + story.Body);

            int guard2 = 0;
            while (back.Phase == SessionPhase.Offseason && guard2++ < 40)
            {
                back.Delegated.Signings = true;   // the director makes up the numbers, as a coach who hands the summer over
                back.AdvanceOffseason();
            }
            Assert.NotEqual(SessionPhase.Offseason, back.Phase);
            Assert.Null(back.SummerBegan);
            var summer = back.Inbox.Where(m => m.Date >= began && m.Date < back.Today.AddDays(-1)).Select(m => m.Date).Distinct().OrderBy(d => d).ToList();
            _out.WriteLine("summer dates: " + string.Join(", ", summer.Select(d => d.ToString("MMM d"))));
            foreach (var m in back.Inbox.Where(m => m.Date >= began).OrderBy(m => m.Date)) _out.WriteLine($"  {m.Date:MMM d}: {m.Title}");
            Assert.True(summer.Count >= 3, string.Join(", ", summer));
            Assert.Contains(SummerCalendar.DraftNight(year), summer);
            Assert.Contains(SummerCalendar.FreeAgencyOpens(year), summer);
            // An end-of-summer fill, when there is one, is dated the summer's close.
            foreach (var m in back.Inbox.Where(m => m.Title.StartsWith("Summer signings")))
                Assert.Equal(SummerCalendar.SummerCloses(year), m.Date);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}
