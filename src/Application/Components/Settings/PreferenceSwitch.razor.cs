using AntDesign;

using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Settings;

/// <summary>A switch whose position is the saved value: it turns once the save lands, so a save that fails leaves it
/// where it was. A bare <c>Switch</c> turns on the click and stays turned, because the value it is given back after a
/// failed save is the one it was given before, and an unchanged parameter never reaches it.</summary>
public class PreferenceSwitchComponent : ComponentBase
{
    [Parameter] public bool Value { get; set; }

    [Parameter] public EventCallback<bool> ValueChanged { get; set; }

    [Parameter] public InputSize Size { get; set; }

    [Parameter] public bool Disabled { get; set; }

    protected Task Flip() => ValueChanged.InvokeAsync(!Value);
}
