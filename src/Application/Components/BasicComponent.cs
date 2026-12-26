using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;

using Serilog;

namespace MultiMessengerAnalytics.Application.Components;

public abstract class BasicComponent : ComponentBase
{
    [Inject]
    protected IJSInvoker JsInvoker { get; set; } = default!;

    [Inject]
    protected NavigationManager Navigation { get; set; } = default!;

    [Inject]
    protected NotificationService NotificationService { get; set; } = default!;

    /// <summary>The prerender pass runs in its own scope with its own ScopedAppState: work meant for the circuit waits
    /// for the interactive render.</summary>
    protected virtual bool IsPrerendering => !RendererInfo.IsInteractive;

    protected async Task<TimeZoneInfo> BrowserTimeZoneAsync() => BrowserTimeZone.Resolve(await JsInvoker.GetTimeZoneId());

    private const double ToastSeconds = 5;

    /// <param name="key">Toasts sharing a key do not stack: a repeat while one is still shown refreshes it in place.</param>
    protected virtual Task NotifyAsync(
        string message, NotificationType type = NotificationType.Info, string? description = null, string? key = null)
    {
        OpenNotification(new NotificationConfig
        {
            Key = key,
            Message = message,
            Description = description,
            NotificationType = type,
            Duration = ToastSeconds,
        });

        return Task.CompletedTask;
    }

    protected void OpenNotification(NotificationConfig config)
    {
        config.Placement = NotificationPlacement.BottomRight;

        try
        {
            // AntDesign completes the task when the toast closes; do not block UI flow on that lifecycle.
            _ = InvokeAsync(() => NotificationService.Open(config))
                .ContinueWith(
                    task => Log.Warning(task.Exception, "Notification failed in {ComponentType}", GetType().Name),
                    TaskContinuationOptions.OnlyOnFaulted);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Notification failed in {ComponentType}", GetType().Name);
        }
    }

    /// <summary>A preference the browser did not store says so, in a toast and the log. Thrown on, it would look saved:
    /// some controls drop what their handler throws, and others end the circuit with it.</summary>
    /// <param name="what">The preference as the toast names it: "the setting", "the time zone".</param>
    /// <returns>Whether it was saved.</returns>
    protected async Task<bool> SavePreferenceAsync(Func<Task> save, string what)
    {
        try
        {
            await save();
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Saving {What} failed in {ComponentType}", what, GetType().Name);
            await NotifyAsync($"Failed to save {what}. Please try again.", NotificationType.Error);
            return false;
        }
    }

    protected Task StateHasChangedSafeAsync() => SafeStateUpdaterHelper.RunSafe(InvokeAsync, StateHasChanged, GetType());
}
