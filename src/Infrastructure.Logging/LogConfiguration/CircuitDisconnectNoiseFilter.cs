using Microsoft.JSInterop;

using Serilog.Events;

namespace MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

/// <summary>JS interop in a component's DisposeAsync throws <see cref="JSDisconnectedException"/> after the circuit
/// drops, logged at WRN/ERR on every navigation away from a chart page; it carries no signal.</summary>
public static class CircuitDisconnectNoiseFilter
{
    public static bool IsCircuitDisconnectNoise(LogEvent logEvent)
        => logEvent.Exception is { } exception && IsJsDisconnectOnly(exception);

    private static bool IsJsDisconnectOnly(Exception exception) => exception switch
    {
        JSDisconnectedException => true,
        AggregateException aggregate => aggregate.InnerExceptions.Count > 0
            && aggregate.InnerExceptions.All(IsJsDisconnectOnly),
        { InnerException: { } inner } => IsJsDisconnectOnly(inner),
        _ => false,
    };
}
