using MultiMessengerAnalytics.Application.Models.Circuit;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>A workflow's Data: each carries the circuit's state, which its steps get through <c>WithAppState()</c> and the
/// step caching middleware reads the session's cache from.</summary>
public interface IAppStateData
{
    ScopedAppState AppState { get; }
}
