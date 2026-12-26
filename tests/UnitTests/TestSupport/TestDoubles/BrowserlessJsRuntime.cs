using Microsoft.JSInterop;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class BrowserlessJsRuntime : IJSRuntime
{
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        => ValueTask.FromException<TValue>(new JSDisconnectedException("A static render has no browser."));

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        => ValueTask.FromException<TValue>(new JSDisconnectedException("A static render has no browser."));
}
