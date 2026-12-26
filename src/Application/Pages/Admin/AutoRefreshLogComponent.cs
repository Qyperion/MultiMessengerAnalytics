using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models.Circuit;

namespace MultiMessengerAnalytics.Application.Pages.Admin;

public abstract class AutoRefreshLogComponent : BasicComponent, IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(2);

    [Inject]
    protected ScopedAppState AppState { get; set; } = default!;

    private Timer? _timer;
    private bool _disposed;

    protected bool AutoRefresh { get; set; } = true;

    /// <summary>The timer calls it off the renderer's thread: only swap the shown records here.</summary>
    protected abstract void LoadData();

    protected abstract void ClearEntries();

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        LoadData();
        _timer = new Timer(OnTimerTick, null, RefreshInterval, RefreshInterval);
        await InvokeAsync(StateHasChanged);
    }

    protected Task Refresh()
    {
        LoadData();
        return InvokeAsync(StateHasChanged);
    }

    protected Task ClearLog()
    {
        ClearEntries();
        return Refresh();
    }

    private void OnTimerTick(object? state)
    {
        if (_disposed || !AutoRefresh)
            return;

        LoadData();
        _ = InvokeAsync(StateHasChanged);
    }

    public void Dispose()
    {
        _disposed = true;
        _timer?.Dispose();
    }
}
