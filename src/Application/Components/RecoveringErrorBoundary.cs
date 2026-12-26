using Microsoft.AspNetCore.Components.Web;

using Serilog;

namespace MultiMessengerAnalytics.Application.Components;

public sealed class RecoveringErrorBoundary : ErrorBoundary
{
    protected override Task OnErrorAsync(Exception exception)
    {
        Log.Warning(exception, "Recovered from a render exception inside AntContainer (likely the AntDesign notification list race)");

        Recover();

        return Task.CompletedTask;
    }
}
