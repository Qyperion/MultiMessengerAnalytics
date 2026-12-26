using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class YearlyShareTallyTests
{
    [Fact]
    public void Years_GivesEachCalendarYearItsShare_OldestFirst_AndBlanksAYearUnderTheFloor()
    {
        // Arrange
        var tally = new YearlyShareTally(minMessages: 4);
        Add(tally, 2024, carrying: 1, messages: 4);
        Add(tally, 2022, carrying: 3, messages: 4);
        Add(tally, 2023, carrying: 2, messages: 3);

        // Act
        var years = tally.Years();

        // Assert
        years.Should().Equal(new YearShare(2022, 0.75), new YearShare(2023, null), new YearShare(2024, 0.25));
    }

    [Fact]
    public void ShareOf_IsNullUnderTheFloor_AndAFractionFromIt()
    {
        // Arrange
        var tally = new YearlyShareTally(minMessages: 10);

        // Act & Assert
        tally.ShareOf(3, 9).Should().BeNull();
        tally.ShareOf(3, 10).Should().Be(0.3);
    }

    [Fact]
    public void Years_NoMessages_HasNoYears()
    {
        // Act
        var years = new YearlyShareTally(minMessages: 1).Years();

        // Assert
        years.Should().BeEmpty();
    }

    private static void Add(YearlyShareTally tally, int year, int carrying, int messages)
    {
        for (int i = 0; i < messages; i++)
            tally.Add(new DateTime(year, 6, 1).AddHours(i), carries: i < carrying);
    }
}
