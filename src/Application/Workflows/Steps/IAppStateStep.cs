using MultiMessengerAnalytics.Application.Models.Circuit;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>Bound to the workflow Data by the <c>WithAppState()</c> builder extension.</summary>
public interface IAppStateStep
{
    ScopedAppState AppState { get; set; }
}
