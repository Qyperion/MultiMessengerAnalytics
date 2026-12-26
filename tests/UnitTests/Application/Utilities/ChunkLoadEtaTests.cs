using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class ChunkLoadEtaTests
{
    [Fact]
    public void TimeLeft_ExtrapolatesThePaceSeenSinceTheFirstLook()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var eta = new ChunkLoadEta(isRationed: false, clock);
        eta.TimeLeft(loadedChunks: 10, expectedChunks: 200);

        // Act
        clock.Advance(TimeSpan.FromSeconds(20));
        var timeLeft = eta.TimeLeft(loadedChunks: 50, expectedChunks: 200);

        // Assert — 40 chunks in 20 s, 150 to go.
        timeLeft.Should().Be(TimeSpan.FromSeconds(75));
    }

    [Fact]
    public void TimeLeft_StaysNull_BeforeTheDownloadHasRunTenSeconds()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var eta = new ChunkLoadEta(isRationed: false, clock);
        eta.TimeLeft(loadedChunks: 0, expectedChunks: 200);

        // Act
        clock.Advance(TimeSpan.FromSeconds(9));
        var timeLeft = eta.TimeLeft(loadedChunks: 60, expectedChunks: 200);

        // Assert
        timeLeft.Should().BeNull();
    }

    [Fact]
    public void TimeLeft_StaysNull_UntilAVisibleShareOfTheChunksArrived()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var eta = new ChunkLoadEta(isRationed: false, clock);
        eta.TimeLeft(loadedChunks: 0, expectedChunks: 1000);

        // Act
        clock.Advance(TimeSpan.FromSeconds(30));
        var timeLeft = eta.TimeLeft(loadedChunks: 19, expectedChunks: 1000);

        // Assert — 19 of 1000 is under the 2 % gate.
        timeLeft.Should().BeNull();
    }

    [Fact]
    public void TimeLeft_OfARationedLoad_CountsThePausesBeforeTheFirstOfThem()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var eta = new ChunkLoadEta(isRationed: true, clock);
        eta.TimeLeft(loadedChunks: 0, expectedChunks: 91);

        // Act
        clock.Advance(TimeSpan.FromSeconds(14.5));
        var timeLeft = eta.TimeLeft(loadedChunks: 29, expectedChunks: 91);

        // Assert — the 91st chunk is alone in the fourth ration, which begins 90 s after the first.
        timeLeft.Should().Be(TimeSpan.FromSeconds(90 - 14.5 + 0.5));
    }

    [Fact]
    public void TimeLeft_OfARationedLoad_CountsFromTheEndOfTheLastPause()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var eta = new ChunkLoadEta(isRationed: true, clock);
        eta.TimeLeft(loadedChunks: 0, expectedChunks: 91);
        clock.Advance(TimeSpan.FromSeconds(10));
        eta.PauseUntil(clock.GetUtcNow() + TimeSpan.FromSeconds(26), loadedChunks: 20);

        // Act
        clock.Advance(TimeSpan.FromSeconds(36));
        var timeLeft = eta.TimeLeft(loadedChunks: 40, expectedChunks: 91);

        // Assert — 71 chunks since the pause: two more rations to wait for, 10 s into this one, and 11 chunks in the last at
        // the half a second each took outside the pause.
        timeLeft.Should().Be(TimeSpan.FromSeconds(60 - 10 + 11 * 0.5));
    }

    [Fact]
    public void TimeLeft_DuringAPause_CountsWhatIsLeftOfIt_HoweverOftenItIsTold()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var eta = new ChunkLoadEta(isRationed: true, clock);
        eta.TimeLeft(loadedChunks: 0, expectedChunks: 91);
        clock.Advance(TimeSpan.FromSeconds(10));
        var until = clock.GetUtcNow() + TimeSpan.FromSeconds(26);
        eta.PauseUntil(until, loadedChunks: 20);

        // Act
        clock.Advance(TimeSpan.FromSeconds(6));
        eta.PauseUntil(until, loadedChunks: 20);
        var timeLeft = eta.TimeLeft(loadedChunks: 20, expectedChunks: 91);

        // Assert
        timeLeft.Should().Be(TimeSpan.FromSeconds(20 + 60 + 11 * 0.5));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(25)]
    public void TimeLeft_AfterAPauseToldBeforeTheFirstLook_CountsThePaceOutsideThePause(int firstLookSeconds)
    {
        // Arrange
        const int pauseSeconds = 25;
        var clock = new FakeTimeProvider();
        var eta = new ChunkLoadEta(isRationed: true, clock);
        eta.PauseUntil(clock.GetUtcNow() + TimeSpan.FromSeconds(pauseSeconds), loadedChunks: 0);
        clock.Advance(TimeSpan.FromSeconds(firstLookSeconds));
        eta.TimeLeft(loadedChunks: 0, expectedChunks: ProviderLimits.MessagePagesPerWindow);

        // Act
        clock.Advance(TimeSpan.FromSeconds(pauseSeconds - firstLookSeconds + 10));
        var timeLeft = eta.TimeLeft(loadedChunks: 20, expectedChunks: ProviderLimits.MessagePagesPerWindow);

        // Assert
        timeLeft.Should().Be(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void TimeLeft_DuringTheLastPause_IsNeverShorterThanThePause()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var eta = new ChunkLoadEta(isRationed: true, clock);
        eta.TimeLeft(loadedChunks: 0, expectedChunks: 40);
        clock.Advance(TimeSpan.FromSeconds(10));

        // Act
        eta.PauseUntil(clock.GetUtcNow() + TimeSpan.FromMinutes(4), loadedChunks: 20);
        var timeLeft = eta.TimeLeft(loadedChunks: 20, expectedChunks: 40);

        // Assert
        timeLeft.Should().Be(TimeSpan.FromMinutes(4) + TimeSpan.FromSeconds(20 * 0.5));
    }

    [Fact]
    public void TimeLeft_OfARationedLoad_FollowsThePace_WhenItIsTheSlowerOfTheTwo()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var eta = new ChunkLoadEta(isRationed: true, clock);
        eta.TimeLeft(loadedChunks: 0, expectedChunks: 100);

        // Act
        clock.Advance(TimeSpan.FromSeconds(60));
        var timeLeft = eta.TimeLeft(loadedChunks: 20, expectedChunks: 100);

        // Assert
        timeLeft.Should().Be(TimeSpan.FromSeconds(240));
    }

    [Fact]
    public void TimeLeft_OfALoadWithinOneRation_WaitsForNoPause()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var eta = new ChunkLoadEta(isRationed: true, clock);
        eta.TimeLeft(loadedChunks: 0, expectedChunks: ProviderLimits.MessagePagesPerWindow);

        // Act
        clock.Advance(TimeSpan.FromSeconds(10));
        var timeLeft = eta.TimeLeft(loadedChunks: 20, expectedChunks: ProviderLimits.MessagePagesPerWindow);

        // Assert
        timeLeft.Should().Be(TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(200, 200)]
    public void TimeLeft_IsNull_WithNothingToLoad(int loadedChunks, int expectedChunks)
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var eta = new ChunkLoadEta(isRationed: false, clock);
        eta.TimeLeft(loadedChunks: 0, expectedChunks: 200);
        clock.Advance(TimeSpan.FromMinutes(1));

        // Act
        var timeLeft = eta.TimeLeft(loadedChunks, expectedChunks);

        // Assert
        timeLeft.Should().BeNull();
    }
}
