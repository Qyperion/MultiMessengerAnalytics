using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Serilog;
using Serilog.Events;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.Logging.LogConfiguration;

public class LoggerConfigurationBuilderTests
{
    [Fact]
    public void Configure_FileLog_RendersNumbersInvariantlyWhateverTheCurrentCulture()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        var logFilePath = directory.GetFilePath("test.log");
        var settings = new LoggerOptions { IsEnabledFileLog = true, LogFilePath = logFilePath };
        // Act
        using (CultureScope.Use("uk-UA"))
        {
            using var logger = LoggerConfigurationBuilder.Configure(new LoggerConfiguration(), settings).CreateLogger();
            logger.Information("responded in {Elapsed:0.0000} ms", 1.5);
        }

        // Assert
        File.ReadAllText(logFilePath).Should().Contain("responded in 1.5000 ms");
    }

    [Theory]
    [InlineData("information")]
    [InlineData("NotALevel")]
    [InlineData("999")]
    [InlineData("6")]
    [InlineData("-1")]
    [InlineData("Error,Warning")]
    [InlineData(" ")]
    public void IsLogLevel_WithAnUndefinedLevel_IsFalse_AndToLogLevelThrows(string value)
    {
        // Act
        var isLevel = LoggerConfigurationBuilder.IsLogLevel(value);
        var reading = () => LoggerConfigurationBuilder.ToLogLevel(value);

        // Assert
        isLevel.Should().BeFalse();
        reading.Should().Throw<FormatException>();
    }

    [Theory]
    [InlineData("Verbose", LogEventLevel.Verbose)]
    [InlineData("Debug", LogEventLevel.Debug)]
    [InlineData("Information", LogEventLevel.Information)]
    [InlineData("Warning", LogEventLevel.Warning)]
    [InlineData("Error", LogEventLevel.Error)]
    [InlineData("Fatal", LogEventLevel.Fatal)]
    [InlineData("3", LogEventLevel.Warning)]
    [InlineData("", LogEventLevel.Information)]
    [InlineData(null, LogEventLevel.Information)]
    public void IsLogLevel_WithADefinedLevelOrNone_IsTrue_AndToLogLevelReadsIt(string? value, LogEventLevel expected)
    {
        // Act & Assert
        LoggerConfigurationBuilder.IsLogLevel(value).Should().BeTrue();
        LoggerConfigurationBuilder.ToLogLevel(value).Should().Be(expected);
    }

    [Theory]
    [InlineData("Information", "Debug", LogEventLevel.Information)]
    [InlineData("Information", "Error", LogEventLevel.Error)]
    public void SinkLevel_IsTheHigherOfTheGlobalLevelAndTheSinksOwn(string global, string sink, LogEventLevel expected)
    {
        // Act & Assert
        LoggerConfigurationBuilder.SinkLevel(new LoggerOptions { GlobalLogMinimumLevel = global }, sink).Should().Be(expected);
    }
}
