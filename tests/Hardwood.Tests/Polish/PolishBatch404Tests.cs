using Hardwood.Core.College;
using Hardwood.Desktop.ViewModels;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 404's polish batch: H547 (the Board's confidence tile), H541 (the hosted event's books), H531 (the Schedule tile's top scorer).</summary>
public class PolishBatch404Tests
{
    [Fact]
    public void H547_a_stable_confidence_heading_for_the_sack_zone_is_not_drawn_green()
    {
        Assert.Equal(2, BoardViewModel.ConfidenceBand(67, null));
        Assert.Equal(2, BoardViewModel.ConfidenceBand(67, 80));   // heading up: today's tone
        Assert.Equal(0, BoardViewModel.ConfidenceBand(67, 0));    // the Aces' mid-season hire at 7-46
        Assert.Equal(1, BoardViewModel.ConfidenceBand(67, 40));
        Assert.Equal(1, BoardViewModel.ConfidenceBand(45, 44));
        Assert.Equal(0, BoardViewModel.ConfidenceBand(20, 30));
    }

    [Fact]
    public void H541_the_books_name_only_the_cause_that_moved_the_standing()
    {
        // George Mason in Las Vegas: +0.5 at 4,900 of 12,000 (the field carried it; the crowd pulled the other way).
        var gm = CollegeWorld.StandingWhy(0.5, 3.4, -2.9);
        Assert.StartsWith("A strong field, despite empty seats:", gm);
        Assert.DoesNotContain("good crowd", gm);
        // Wake Forest's −0.5 with a strong field and 56% of the seats.
        var wf = CollegeWorld.StandingWhy(-0.5, 1.2, -1.7);
        Assert.StartsWith("Empty seats, despite a strong field:", wf);
        Assert.StartsWith("A strong field and a good crowd: the event's standing rose 2", CollegeWorld.StandingWhy(2, 1, 1));
        Assert.StartsWith("A thin field and empty seats: the event's standing fell 3", CollegeWorld.StandingWhy(-3, -1, -2));
        Assert.Equal("The event's standing held.", CollegeWorld.StandingWhy(0, 1, -1));
    }

    [Fact]
    public void H531_the_tile_line_fits_where_the_table_line_was_cut()
    {
        var line = ScheduleViewModel.ShortLine("Antetokounmpo", 32, 12, 8);
        Assert.Equal("Antetokounmpo 32p 12r 8a", line);
        Assert.True(line.Length <= 26);
    }
}
