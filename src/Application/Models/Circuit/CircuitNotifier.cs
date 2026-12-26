using Serilog;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Models.Circuit;

public class CircuitNotifier
{
    // A circuit fixes its culture when it connects. A free dispatcher renders on the thread that announces, and a
    // workflow's thread has the system's culture, not the format the user chose.
    private readonly CultureInfo _circuitCulture = CultureInfo.CurrentCulture;

    public event EventHandler<CircuitNotifier, StateTopic>? StateChanged;

    public void StateHasChangedSafe(StateTopic topic)
    {
        // A plain multicast invoke stops at the first throwing target and skips every subscriber after it.
        var handlers = StateChanged;
        if (handlers is null)
            return;

        var announcersCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = _circuitCulture;
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            try
            {
                handler(this, topic);
            }
            catch (Exception e)
            {
                Log.Warning(e, "StateChanged subscriber {Subscriber} threw while handling a {Topic} UI refresh.",
                    handler.Method.DeclaringType?.Name, topic);
            }
        }

        CultureInfo.CurrentCulture = announcersCulture;
    }
}
