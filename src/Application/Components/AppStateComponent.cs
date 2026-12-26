using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;

namespace MultiMessengerAnalytics.Application.Components;

public abstract class AppStateComponent : BasicComponent, IDisposable
{
    [Inject]
    protected ScopedAppState AppState { get; set; } = default!;

    private EventHandler<CircuitNotifier, StateTopic>? _stateChangedHandler;

    protected virtual StateTopic SubscribedTopics => StateTopic.All;

    protected override void OnInitialized()
    {
        _stateChangedHandler = OnAppStateChanged;
        AppState.Notifier.StateChanged += _stateChangedHandler;
    }

    private void OnAppStateChanged(CircuitNotifier sender, StateTopic topic)
    {
        if ((SubscribedTopics & topic) == StateTopic.None)
            return;

        OnSubscribedStateChanged();
    }

    /// <summary>Raised on the announcing thread, never the circuit dispatcher: an override that mutates state a render
    /// reads must route through <see cref="DispatchSubscribedStateChange"/>.</summary>
    protected virtual void OnSubscribedStateChanged() => _ = StateHasChangedSafeAsync();

    protected void DispatchSubscribedStateChange(Func<Task> handler) =>
        _ = SafeStateUpdaterHelper.RunSafe(InvokeAsync, handler, GetType());

    public virtual void Dispose()
    {
        if (_stateChangedHandler is not null)
            AppState.Notifier.StateChanged -= _stateChangedHandler;
    }
}
