using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components;

/// <summary>Skips the re-render a component-bound <see cref="EventCallback"/> forces on its owner.</summary>
public sealed class SilentEventReceiver : IHandleEvent
{
    public static readonly SilentEventReceiver Instance = new();

    public Task HandleEventAsync(EventCallbackWorkItem callback, object? arg) => callback.InvokeAsync(arg);
}
