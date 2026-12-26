using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Settings;

public class MinWordLengthInputComponent : ComponentBase
{
    protected static IReadOnlyDictionary<string, object> LengthAttributes { get; } =
        new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["min"] = "1",
            ["max"] = "10",
        };

    [Parameter] public int Value { get; set; }

    [Parameter] public EventCallback<int> ValueChanged { get; set; }

    [Parameter] public bool Disabled { get; set; }

    protected Task OnValueChanged(int value) => ValueChanged.InvokeAsync(value);
}
