using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class MemberPickerComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    [Parameter, EditorRequired] public IReadOnlyList<MemberOption> Options { get; set; } = [];

    [Parameter] public string? Value { get; set; }

    [Parameter] public EventCallback<string> ValueChanged { get; set; }

    [Parameter] public string? DisabledId { get; set; }

    [Parameter] public string? Placeholder { get; set; }

    [Parameter] public int WidthPx { get; set; } = 360;

    protected string SelectStyle => string.Create(CultureInfo.InvariantCulture, $"width: {WidthPx}px;");

    /// <summary>AntDesign Select answers a stale Value by raising ValueChanged with it, undoing the pick, so the
    /// parent's Value is adopted only when the parent itself changes it.</summary>
    protected string? SelectedId { get; private set; }

    private string? _adoptedValue;

    protected override void OnParametersSet()
    {
        if (Value == _adoptedValue)
            return;

        _adoptedValue = Value;
        SelectedId = Value;
    }

    protected Task OnPicked(string memberId)
    {
        SelectedId = memberId;
        return ValueChanged.InvokeAsync(memberId);
    }
}
