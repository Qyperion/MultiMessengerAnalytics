using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Settings;

/// <summary>Saves after a pause: every save rewrites the sign-in claims and may drop the statistics, and the field
/// blurs on every arrow click, so leaving it cannot mark the end of an edit.</summary>
public class StatisticsSettingInputComponent : ComponentBase, IDisposable
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(500);

    [Parameter]
    public string? Label { get; set; }

    [Parameter]
    public string? Tooltip { get; set; }

    /// <summary>Written in the field after the number, so the label goes without it.</summary>
    [Parameter]
    public string? Unit { get; set; }

    /// <summary>The unit's width in characters, which the number's text keeps clear of.</summary>
    protected string? UnitStyle => Unit is null
        ? null
        : string.Create(CultureInfo.InvariantCulture, $"--setting-unit-chars: {Unit.Length}");

    [Parameter]
    public int Min { get; set; } = 1;

    [Parameter, EditorRequired]
    public int Max { get; set; } = int.MaxValue;

    [Parameter]
    public int Value { get; set; }

    [Parameter]
    public EventCallback<int> ValueChanged { get; set; }

    private readonly SettingEdit _edit = new();
    private CancellationTokenSource? _pendingSave;

    protected int ShownValue => _edit.Shown;

    protected override void OnParametersSet() => _edit.Receive(WithinBounds(Value));

    // A number saved before its setting had these bounds shows as the statistics read it.
    private int WithinBounds(int value) => Math.Clamp(value, Min, Max);

    protected void OnEdited(int value)
    {
        _edit.Edit(WithinBounds(value));
        CancelPendingSave();
        _pendingSave = new CancellationTokenSource();
        _ = SaveAfterPause(_pendingSave.Token);
    }

    protected async Task SaveEdit()
    {
        CancelPendingSave();
        if (_edit.TakeChange() is not { } value)
            return;

        await ValueChanged.InvokeAsync(value);

        // A saved value comes back as the new Value; one whose save failed never does, so the field shows the saved one.
        _edit.Receive(WithinBounds(Value));
    }

    private async Task SaveAfterPause(CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(SaveDelay, cancellation);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            await InvokeAsync(async () =>
            {
                await SaveEdit();
                StateHasChanged();
            });
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }
    }

    private async Task SaveOnLeaving(int value)
    {
        try
        {
            await ValueChanged.InvokeAsync(value);
        }
        catch (JSDisconnectedException)
        {
        }
    }

    private void CancelPendingSave()
    {
        _pendingSave?.Cancel();
        _pendingSave?.Dispose();
        _pendingSave = null;
    }

    public void Dispose()
    {
        CancelPendingSave();

        // Leaving the page within the pause still saves what the field shows.
        if (_edit.TakeChange() is { } value)
            _ = SaveOnLeaving(value);
    }
}
