using AwesomeAssertions;

using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Media;

public class VoiceMessageAnalysisTests
{
    [Fact]
    public void EmptyMessages_ReturnsZeroMetrics()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = new VoiceMessageAnalysis(new MessagesCache(messages));

        // Assert
        statistics.VoiceMessagesCount.Should().Be(0);
        statistics.VideoMessagesCount.Should().Be(0);
        statistics.TotalVoiceAndVideoMessagesCount.Should().Be(0);
        statistics.VoiceMessagesTotalSize.Should().Be(ByteSize.Zero);
        statistics.VideoMessagesTotalSize.Should().Be(ByteSize.Zero);
        statistics.VoiceAndVideoPercentage.Should().Be(0);
        statistics.AverageVoiceMessageSize.Should().BeNull();
        statistics.AverageVideoMessageSize.Should().BeNull();
        statistics.DurationCoveragePercentage.Should().BeNull();
    }

    [Fact]
    public void NonVoiceVideoMedia_AreIgnored()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithMedia(MediaType.Photo, size: 100),
            MessageWithMedia(MediaType.Video, size: 200),
            MessageWithMedia(MediaType.Audio, size: 300),
            TextMessage()
        };

        // Act
        var statistics = new VoiceMessageAnalysis(new MessagesCache(messages));

        // Assert
        statistics.TotalVoiceAndVideoMessagesCount.Should().Be(0);
        statistics.VoiceMessagesTotalSize.Should().Be(ByteSize.Zero);
        statistics.VideoMessagesTotalSize.Should().Be(ByteSize.Zero);
        statistics.VoiceAndVideoPercentage.Should().Be(0);
    }

    [Fact]
    public void MixedMedia_CountsOnlyVoiceAndVideoMessages()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithMedia(MediaType.VoiceMsg, size: 100),
            MessageWithMedia(MediaType.VideoMsg, size: 300),
            MessageWithMedia(MediaType.Photo, size: 500),
            TextMessage()
        };

        // Act
        var statistics = new VoiceMessageAnalysis(new MessagesCache(messages));

        // Assert
        statistics.VoiceMessagesCount.Should().Be(1);
        statistics.VideoMessagesCount.Should().Be(1);
        statistics.TotalVoiceAndVideoMessagesCount.Should().Be(2);
        statistics.VoiceAndVideoPercentage.Should().Be(50);
    }

    [Fact]
    public void VoiceAndVideoMessages_CalculateTotalsAndAveragesSeparately()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithMedia(MediaType.VoiceMsg, size: 100),
            MessageWithMedia(MediaType.VoiceMsg, size: 300),
            MessageWithMedia(MediaType.VideoMsg, size: 1_000),
            MessageWithMedia(MediaType.VideoMsg, size: 500)
        };

        // Act
        var statistics = new VoiceMessageAnalysis(new MessagesCache(messages));

        // Assert
        statistics.VoiceMessagesTotalSize.Bytes.Should().Be(400);
        statistics.VideoMessagesTotalSize.Bytes.Should().Be(1_500);
        statistics.AverageVoiceMessageSize.Should().Be(new ByteSize(200));
        statistics.AverageVideoMessageSize.Should().Be(new ByteSize(750));
    }

    [Fact]
    public void NoVideoMessages_LeavesTheVideoWithoutAnAverage()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithMedia(MediaType.VoiceMsg, size: 100),
            MessageWithMedia(MediaType.VoiceMsg, size: 200),
            MessageWithMedia(MediaType.VoiceMsg, size: 300)
        };

        // Act
        var statistics = new VoiceMessageAnalysis(new MessagesCache(messages));

        // Assert
        statistics.VideoMessagesCount.Should().Be(0);
        statistics.AverageVideoMessageSize.Should().BeNull();
        statistics.AverageVoiceMessageSize.Should().Be(new ByteSize(200));
    }

    [Fact]
    public void ZeroSizeVoiceAndVideoMessages_DoNotBreakTotalsOrAverages()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithMedia(MediaType.VoiceMsg, size: 0),
            MessageWithMedia(MediaType.VideoMsg, size: 0)
        };

        // Act
        var statistics = new VoiceMessageAnalysis(new MessagesCache(messages));

        // Assert
        statistics.TotalVoiceAndVideoMessagesCount.Should().Be(2);
        statistics.VoiceMessagesTotalSize.Should().Be(ByteSize.Zero);
        statistics.VideoMessagesTotalSize.Should().Be(ByteSize.Zero);
        statistics.AverageVoiceMessageSize.Should().Be(ByteSize.Zero);
        statistics.AverageVideoMessageSize.Should().Be(ByteSize.Zero);
    }

    [Fact]
    public void AMessageWithoutMedia_IsIgnored()
    {
        // Arrange
        var messages = new[]
        {
            new Message { MessageId = "1", Date = new DateTime(2024, 1, 1, 10, 0, 0), Text = "no media" },
            MessageWithMedia(MediaType.VoiceMsg, size: 500),
        };

        // Act
        var statistics = new VoiceMessageAnalysis(new MessagesCache(messages));

        // Assert
        statistics.VoiceMessagesCount.Should().Be(1);
        statistics.VideoMessagesCount.Should().Be(0);
        statistics.VoiceMessagesTotalSize.Bytes.Should().Be(500);
        statistics.VoiceAndVideoPercentage.Should().Be(50);
    }

    [Fact]
    public void FullDurationCoverage_SumsAndAveragesPerType()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithMedia(MediaType.VoiceMsg, size: 100, durationSeconds: 10),
            MessageWithMedia(MediaType.VoiceMsg, size: 100, durationSeconds: 30),
            MessageWithMedia(MediaType.VideoMsg, size: 100, durationSeconds: 60),
        };

        // Act
        var statistics = new VoiceMessageAnalysis(new MessagesCache(messages));

        // Assert
        statistics.VoiceMessagesTotalDuration.Should().Be(TimeSpan.FromSeconds(40));
        statistics.VideoMessagesTotalDuration.Should().Be(TimeSpan.FromSeconds(60));
        statistics.TotalDuration.Should().Be(TimeSpan.FromSeconds(100));
        statistics.AverageVoiceMessageDuration.Should().Be(TimeSpan.FromSeconds(20));
        statistics.AverageVideoMessageDuration.Should().Be(TimeSpan.FromSeconds(60));
        statistics.DurationCoveragePercentage.Should().Be(100);
    }

    [Fact]
    public void ZeroDurationMessages_StayInCountsButLeaveDurationAggregates()
    {
        // Arrange — one timed and one duration-less voice message.
        var messages = new[]
        {
            MessageWithMedia(MediaType.VoiceMsg, size: 100, durationSeconds: 30),
            MessageWithMedia(MediaType.VoiceMsg, size: 200, durationSeconds: 0),
        };

        // Act
        var statistics = new VoiceMessageAnalysis(new MessagesCache(messages));

        // Assert — counts and sizes cover both messages; durations (incl. the average denominator) only the timed one.
        statistics.VoiceMessagesCount.Should().Be(2);
        statistics.VoiceMessagesTotalSize.Bytes.Should().Be(300);
        statistics.VoiceMessagesTotalDuration.Should().Be(TimeSpan.FromSeconds(30));
        statistics.AverageVoiceMessageDuration.Should().Be(TimeSpan.FromSeconds(30));
        statistics.DurationCoveragePercentage.Should().Be(50);
    }

    [Fact]
    public void NoDurationsAtAll_DegradesToZeroDurationAggregatesAndZeroCoverage()
    {
        // Arrange
        var messages = new[]
        {
            MessageWithMedia(MediaType.VoiceMsg, size: 100),
            MessageWithMedia(MediaType.VideoMsg, size: 200),
        };

        // Act
        var statistics = new VoiceMessageAnalysis(new MessagesCache(messages));

        // Assert
        statistics.TotalDuration.Should().Be(TimeSpan.Zero);
        statistics.AverageVoiceMessageDuration.Should().Be(TimeSpan.Zero);
        statistics.AverageVideoMessageDuration.Should().Be(TimeSpan.Zero);
        statistics.DurationCoveragePercentage.Should().Be(0);
    }

    private static Message MessageWithMedia(MediaType type, long size, double durationSeconds = 0)
    {
        return new Message
        {
            MessageId = Guid.NewGuid().ToString(),
            Date = new DateTime(2024, 1, 1, 10, 0, 0),
            Text = "media",
            Media = new() { Type = type, Size = size, DurationSeconds = durationSeconds }
        };
    }

    private static Message TextMessage()
    {
        return new Message
        {
            MessageId = Guid.NewGuid().ToString(),
            Date = new DateTime(2024, 1, 1, 10, 0, 0),
            Text = "plain text"
        };
    }
}
