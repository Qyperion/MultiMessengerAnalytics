using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class ChartTimeTests
{
    [Fact]
    public void AxisMs_CountsFromTheUnixEpoch_WhateverTheDateKind()
    {
        // Act & Assert
        ChartTime.AxisMs(DateTime.UnixEpoch).Should().Be(0);
        ChartTime.AxisMs(new DateTime(1970, 1, 2, 0, 0, 0, DateTimeKind.Utc)).Should().Be(86_400_000);
        ChartTime.AxisMs(new DateTime(1970, 1, 2, 0, 0, 0, DateTimeKind.Local)).Should().Be(86_400_000);
    }

    [Fact]
    public void ExactAxisMs_KeepsTheTicks_TheDoubleWouldRound()
    {
        // Arrange
        var moment = new DateTime(2024, 3, 1, 12, 0, 0).AddTicks(1);

        // Act & Assert
        ChartTime.ExactAxisMs(moment).Should().Be((decimal)ChartTime.AxisMs(moment.AddTicks(-1)) + 0.0001m);
    }
}
