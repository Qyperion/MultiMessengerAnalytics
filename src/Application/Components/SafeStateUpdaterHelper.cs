using Serilog;

namespace MultiMessengerAnalytics.Application.Components;

internal static class SafeStateUpdaterHelper
{
    public static async Task RunSafe(Func<Action, Task> invokeAsync, Action stateHasChanged, Type componentType)
    {
        try
        {
            await invokeAsync(stateHasChanged).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "StateHasChanged failed in {ComponentType}", componentType.Name);
        }
    }

    public static async Task RunSafe(Func<Func<Task>, Task> invokeAsync, Func<Task> work, Type componentType)
    {
        try
        {
            await invokeAsync(work).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "State-change handling failed in {ComponentType}", componentType.Name);
        }
    }
}
