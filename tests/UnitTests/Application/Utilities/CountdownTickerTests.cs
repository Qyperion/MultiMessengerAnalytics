using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class CountdownTickerTests
{
    [Fact]
    public void Keep_WhileCounting_DrawsOnceASecond_AndStopsOnceTheCountdownEnds()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var renders = 0;
        using var ticker = new CountdownTicker(clock, () =>
        {
            renders++;
            return Task.CompletedTask;
        });

        // Act
        ticker.Keep(counting: true);
        ticker.Keep(counting: true);
        clock.Advance(TimeSpan.FromSeconds(3));
        var whileCounting = renders;
        ticker.Keep(counting: false);
        clock.Advance(TimeSpan.FromSeconds(3));

        // Assert
        whileCounting.Should().Be(3);
        renders.Should().Be(3);
    }

    [Fact]
    public void Keep_WithoutACountdown_NeverDraws()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var renders = 0;
        using var ticker = new CountdownTicker(clock, () =>
        {
            renders++;
            return Task.CompletedTask;
        });

        // Act
        ticker.Keep(counting: false);
        clock.Advance(TimeSpan.FromSeconds(3));

        // Assert
        renders.Should().Be(0);
    }

    [Fact]
    public void Dispose_StopsTheCountdown()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var renders = 0;
        var ticker = new CountdownTicker(clock, () =>
        {
            renders++;
            return Task.CompletedTask;
        });
        ticker.Keep(counting: true);

        // Act
        ticker.Dispose();
        clock.Advance(TimeSpan.FromSeconds(3));

        // Assert
        renders.Should().Be(0);
    }
}
