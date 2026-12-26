using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class LongSilenceTests
{
    private static readonly DateOnly Today = new(2026, 10, 15);

    [Theory]
    [InlineData("2025-10-15", true)]
    [InlineData("2025-10-16", false)]
    [InlineData("2026-10-14", false)]
    public void Follows_ALastMessageBeforeTheDaysTheLastTwelveMonthsReach(string lastMessageDay, bool follows) =>
        LongSilence.Follows(DateOnly.Parse(lastMessageDay, System.Globalization.CultureInfo.InvariantCulture), Today).Should().Be(follows);

    [Fact]
    public void AxisEnd_AfterALongSilence_LeavesATenthOfTheShownWidthPastTheLastMessage()
    {
        // Arrange
        var axisStart = new DateTime(2018, 11, 12);
        var lastMessageDay = new DateOnly(2019, 9, 28);

        // Act
        var end = LongSilence.AxisEnd(axisStart, new DateTime(2026, 10, 12), lastMessageDay, Today);

        // Assert
        var lastDayEnd = new DateTime(2019, 9, 29);
        (lastDayEnd - axisStart).TotalDays.Should().BeApproximately(0.9 * (end - axisStart).TotalDays, 1e-6);
    }

    [Fact]
    public void AxisEnd_WithoutALongSilence_IsTheOneAskedFor()
    {
        // Arrange
        var axisEnd = new DateTime(2026, 10, 12);

        // Act & Assert
        LongSilence.AxisEnd(new DateTime(2018, 11, 12), axisEnd, new DateOnly(2026, 3, 1), Today).Should().Be(axisEnd);
    }

    [Fact]
    public void AxisEnd_NeverRunsPastTheOneAskedFor()
    {
        // Arrange — fifteen years of messages and a silence of a year and a half: a ninth of the fifteen years is longer.
        var axisEnd = new DateTime(2026, 10, 12);

        // Act & Assert
        LongSilence.AxisEnd(new DateTime(2010, 1, 4), axisEnd, new DateOnly(2025, 4, 1), Today).Should().Be(axisEnd);
    }

    [Theory]
    [InlineData("2022-03-14", "4 years")]
    [InlineData("2025-10-15", "1 year")]
    public void HeaderFact_NamesTheDayAndTheWholeYearsSince(string lastMessageDay, string years)
    {
        // Arrange
        var day = DateOnly.Parse(lastMessageDay, System.Globalization.CultureInfo.InvariantCulture);

        // Act & Assert
        LongSilence.HeaderFact(day, Today).Should().Be($"Last message {day.ToString("d", System.Globalization.CultureInfo.CurrentCulture)} · {years} ago");
    }

    [Fact]
    public void HeaderFact_IsNone_WithinTheLastTwelveMonths() =>
        LongSilence.HeaderFact(new DateOnly(2026, 1, 3), Today).Should().BeNull();
}
