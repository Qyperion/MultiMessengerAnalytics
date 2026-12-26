using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual.MessagesSearching;

public class MessageContextDrawerTests
{
    private static readonly ConversationTarget Record = new("m-1", "A record");

    [Fact]
    public async Task OpenPanel_ListensForEscapeOnce_AcrossItsRenders()
    {
        var js = new RecordingJsInvoker();
        var drawer = new TestDrawer(js);

        await drawer.RenderedWith(Record);
        await drawer.RenderedWith(Record);
        await drawer.RenderedWith(Record with { MessageId = "m-2" });

        js.EscapeListeners.Should().ContainSingle().Which.IsStopped.Should().BeFalse();
    }

    [Fact]
    public async Task ClosedPanel_StopsListening_AndListensAgainWhenReopened()
    {
        var js = new RecordingJsInvoker();
        var drawer = new TestDrawer(js);
        await drawer.RenderedWith(Record);

        await drawer.RenderedWith(null);
        js.EscapeListeners.Should().ContainSingle().Which.IsStopped.Should().BeTrue();

        await drawer.RenderedWith(Record);
        js.EscapeListeners.Should().HaveCount(2);
        js.EscapeListeners[1].IsStopped.Should().BeFalse();
    }

    [Fact]
    public async Task NeverOpenedPanel_DoesNotListen()
    {
        var js = new RecordingJsInvoker();
        var drawer = new TestDrawer(js);

        await drawer.RenderedWith(null);
        await drawer.DisposeAsync();

        js.EscapeListeners.Should().BeEmpty();
    }

    [Fact]
    public async Task Dispose_StopsTheListenerOfAnOpenPanel()
    {
        var js = new RecordingJsInvoker();
        var drawer = new TestDrawer(js);
        await drawer.RenderedWith(Record);

        await drawer.DisposeAsync();

        js.EscapeListeners.Should().ContainSingle().Which.IsStopped.Should().BeTrue();
    }

    [Fact]
    public async Task Escape_ClosesOnlyAnOpenPanel()
    {
        var drawer = new TestDrawer(new RecordingJsInvoker());

        await drawer.RenderedWith(null);
        await drawer.Escape();
        drawer.Closes.Should().Be(0);

        await drawer.RenderedWith(Record);
        await drawer.Escape();
        drawer.Closes.Should().Be(1);
    }

    private sealed class TestDrawer : MessageContextDrawerComponent
    {
        public TestDrawer(RecordingJsInvoker js)
        {
            JsInvoker = js;
            OnClose = new EventCallback(null, (Action)(() => Closes++));
        }

        public int Closes { get; private set; }

        public Task RenderedWith(ConversationTarget? target)
        {
            Target = target;
            return OnAfterRenderAsync(firstRender: false);
        }

        public Task Escape() => CloseIfOpen();
    }
}
