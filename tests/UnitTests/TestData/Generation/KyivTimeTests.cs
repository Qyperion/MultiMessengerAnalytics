using AwesomeAssertions;

using MultiMessengerAnalytics.TestData.Generation;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestData.Generation;

public class KyivTimeTests
{
    public static TheoryData<DateTime> Moments { get; } = new(
        new DateTime(2024, 3, 31, 0, 59, 59, DateTimeKind.Utc),
        new DateTime(2024, 3, 31, 1, 0, 0, DateTimeKind.Utc),
        new DateTime(2024, 10, 27, 0, 30, 0, DateTimeKind.Utc),
        new DateTime(2024, 10, 27, 1, 30, 0, DateTimeKind.Utc),
        new DateTime(2025, 1, 15, 22, 0, 0, DateTimeKind.Utc),
        new DateTime(2025, 7, 1, 1, 0, 0, DateTimeKind.Utc));

    [Theory]
    [MemberData(nameof(Moments))]
    public void ToLocal_ReadsTheClockAsTheMachinesZoneOfKyivDoes(DateTime utc)
    {
        // Arrange
        var zone = TimeZoneInfo.FindSystemTimeZoneById(KyivTime.ZoneId);

        // Act
        var local = KyivTime.ToLocal(utc);

        // Assert
        local.Should().Be(TimeZoneInfo.ConvertTimeFromUtc(utc, zone));
    }

    [Theory]
    [InlineData("2025-01-15T23:59:00", "2025-01-15T21:59:00")]
    [InlineData("2025-07-01T04:00:00", "2025-07-01T01:00:00")]
    [InlineData("2024-03-31T03:30:00", "2024-03-31T01:30:00")]
    [InlineData("2024-10-27T03:30:00", "2024-10-27T00:30:00")]
    public void ToUtc_ReadsATimeTheClockSkipsAsTheHourAfter_AndOneItShowsTwiceAsTheEarlier(string local, string utc)
    {
        // Act
        var read = KyivTime.ToUtc(DateTime.Parse(local, CultureInfo.InvariantCulture));

        // Assert
        read.Should().Be(DateTime.SpecifyKind(DateTime.Parse(utc, CultureInfo.InvariantCulture), DateTimeKind.Utc));
    }
}
