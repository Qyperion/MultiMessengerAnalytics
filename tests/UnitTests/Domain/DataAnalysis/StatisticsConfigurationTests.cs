using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis;

public class StatisticsConfigurationTests
{
    private static readonly StatisticsConfiguration Configuration = new() { MicroMessageMaxLength = 10, LongMessageMinLength = 100 };

    [Theory]
    [InlineData(9, true)]
    [InlineData(10, false)]
    public void IsMicro_StopsBelowItsMaximumLength(int textLength, bool expected)
    {
        // Act & Assert
        Configuration.IsMicro(textLength).Should().Be(expected);
    }

    [Theory]
    [InlineData(99, false)]
    [InlineData(100, true)]
    public void IsLong_StartsAtItsMinimumLength(int textLength, bool expected)
    {
        // Act & Assert
        Configuration.IsLong(textLength).Should().Be(expected);
    }

    [Fact]
    public void WithSourceOf_TakesWhatTheSourceHasAndTells_AndKeepsTheSettings()
    {
        // Arrange
        var voiceOnly = MediaTypeSet.Of([MediaType.VoiceMsg]);
        var source = new StatisticsConfiguration { KnownData = SourceData.Seconds, MediaTypes = voiceOnly, MicroMessageMaxLength = 3 };

        // Act
        var slice = Configuration.WithSourceOf(source);

        // Assert
        slice.Should().Be(new StatisticsConfiguration
        {
            MicroMessageMaxLength = 10,
            LongMessageMinLength = 100,
            KnownData = SourceData.Seconds,
            MediaTypes = voiceOnly,
        });
    }
}
