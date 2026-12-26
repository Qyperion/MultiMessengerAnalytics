using AwesomeAssertions;

using Microsoft.JSInterop;

using MultiMessengerAnalytics.Application.Services;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class JSInvokerTests
{
    [Fact]
    public async Task AttachPageContents_WhenCircuitDisconnects_ReturnsFalse()
    {
        var invoker = new JSInvoker(new DisconnectedJsRuntime());

        var attached = await invoker.AttachPageContents(default);

        attached.Should().BeFalse();
    }

    [Fact]
    public async Task ListenForEscape_WhenCircuitDisconnects_ReturnsNoListener()
    {
        var invoker = new JSInvoker(new DisconnectedJsRuntime());
        using var panel = DotNetObjectReference.Create(new object());

        var listener = await invoker.ListenForEscape(panel);

        listener.Should().BeNull();
    }

    [Fact]
    public async Task SetCookie_WhenCircuitDisconnects_PropagatesTheFailure()
    {
        var invoker = new JSInvoker(new DisconnectedJsRuntime());
        var writeCookie = () => invoker.SetCookie("test", "value");

        await writeCookie.Should().ThrowAsync<JSDisconnectedException>();
    }

    private sealed class DisconnectedJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => ValueTask.FromException<TValue>(new JSDisconnectedException("The circuit is disconnected."));

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => ValueTask.FromException<TValue>(new JSDisconnectedException("The circuit is disconnected."));
    }
}
