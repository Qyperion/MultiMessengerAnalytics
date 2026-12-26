using AwesomeAssertions;

using Microsoft.JSInterop;

using MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

using Serilog.Events;
using Serilog.Parsing;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.Logging.LogConfiguration;

public class CircuitDisconnectNoiseFilterTests
{
    [Fact]
    public void IsCircuitDisconnectNoise_WithDirectJSDisconnectedException_ReturnsTrue()
    {
        // Arrange & Act
        var logEvent = CreateLogEvent(new JSDisconnectedException("circuit gone"));

        // Assert
        CircuitDisconnectNoiseFilter.IsCircuitDisconnectNoise(logEvent).Should().BeTrue();
    }

    [Fact]
    public void IsCircuitDisconnectNoise_WithJSDisconnectedInsideAggregate_ReturnsTrue()
    {
        // Arrange
        var aggregate = new AggregateException(
            new JSDisconnectedException("circuit gone"),
            new JSDisconnectedException("still gone"));

        // Act
        var logEvent = CreateLogEvent(aggregate);

        // Assert
        CircuitDisconnectNoiseFilter.IsCircuitDisconnectNoise(logEvent).Should().BeTrue();
    }

    [Fact]
    public void IsCircuitDisconnectNoise_WithJSDisconnectedNestedAsInnerException_ReturnsTrue()
    {
        // Arrange
        var wrapped = new InvalidOperationException("outer", new JSDisconnectedException("circuit gone"));

        // Act
        var logEvent = CreateLogEvent(wrapped);

        // Assert
        CircuitDisconnectNoiseFilter.IsCircuitDisconnectNoise(logEvent).Should().BeTrue();
    }

    [Fact]
    public void IsCircuitDisconnectNoise_WithUnrelatedException_ReturnsFalse()
    {
        // Arrange & Act
        var logEvent = CreateLogEvent(new InvalidOperationException("a real bug"));

        // Assert
        CircuitDisconnectNoiseFilter.IsCircuitDisconnectNoise(logEvent).Should().BeFalse();
    }

    [Fact]
    public void IsCircuitDisconnectNoise_WithUnrelatedAggregate_ReturnsFalse()
    {
        // Arrange
        var aggregate = new AggregateException(
            new InvalidOperationException("a real bug"),
            new TimeoutException("another real bug"));

        // Act
        var logEvent = CreateLogEvent(aggregate);

        // Assert
        CircuitDisconnectNoiseFilter.IsCircuitDisconnectNoise(logEvent).Should().BeFalse();
    }

    [Fact]
    public void IsCircuitDisconnectNoise_WithJSDisconnectedAndUnrelatedInAggregate_ReturnsFalse()
    {
        // Arrange
        var aggregate = new AggregateException(
            new JSDisconnectedException("circuit gone"),
            new InvalidOperationException("a real bug"));

        // Act
        var logEvent = CreateLogEvent(aggregate);

        // Assert
        CircuitDisconnectNoiseFilter.IsCircuitDisconnectNoise(logEvent).Should().BeFalse();
    }

    [Fact]
    public void IsCircuitDisconnectNoise_WithUnrelatedInNestedAggregate_ReturnsFalse()
    {
        // Arrange
        var aggregate = new AggregateException(
            new JSDisconnectedException("circuit gone"),
            new AggregateException(
                new JSDisconnectedException("still gone"),
                new IOException("a real bug")));

        // Act
        var logEvent = CreateLogEvent(aggregate);

        // Assert
        CircuitDisconnectNoiseFilter.IsCircuitDisconnectNoise(logEvent).Should().BeFalse();
    }

    [Fact]
    public void IsCircuitDisconnectNoise_WithEmptyAggregate_ReturnsFalse()
    {
        // Arrange & Act
        var logEvent = CreateLogEvent(new AggregateException());

        // Assert
        CircuitDisconnectNoiseFilter.IsCircuitDisconnectNoise(logEvent).Should().BeFalse();
    }

    [Fact]
    public void IsCircuitDisconnectNoise_WithNoException_ReturnsFalse()
    {
        // Arrange & Act
        var logEvent = CreateLogEvent(exception: null!);

        // Assert
        CircuitDisconnectNoiseFilter.IsCircuitDisconnectNoise(logEvent).Should().BeFalse();
    }

    private static LogEvent CreateLogEvent(Exception exception)
        => new(
            DateTimeOffset.UnixEpoch,
            LogEventLevel.Error,
            exception,
            new MessageTemplateParser().Parse("test"),
            []);
}
