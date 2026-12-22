using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 515: the lottery reveal board's rows say how far the equal-odds draw moved a club from its record.</summary>
public class Run515LotteryRevealTests
{
    private static readonly Team Club = new() { Id = 7, City = "Test", Name = "Club", Abbreviation = "TST", Division = "Test" };

    [Fact]
    public void A_row_reads_its_move_with_an_arrow_and_a_number_never_colour_alone()
    {
        Assert.Equal("▲ 5", new LotteryRevealRow(3, Club, "3.6%", 8, "40-42", false, false, true).MoveText);
        Assert.Equal(5, new LotteryRevealRow(3, Club, "3.6%", 8, "40-42", false, false, true).Move);
        Assert.Equal("▼ 2", new LotteryRevealRow(10, Club, "3.6%", 8, "40-42", false, false, false).MoveText);
        Assert.Equal("=", new LotteryRevealRow(8, Club, "3.6%", 8, "40-42", false, false, false).MoveText);
        // A sealed envelope shows nothing; the extra pick and a club coming up from tier 2 have no move.
        Assert.Equal("", new LotteryRevealRow(8, null, "3.6%", null, "", false, false, false).MoveText);
        Assert.Null(new LotteryRevealRow(29, Club, "EXTRA", 4, "50-32", true, false, false).Move);
        Assert.Null(new LotteryRevealRow(4, Club, "3.6%", null, "", false, false, false).Move);
    }
}
