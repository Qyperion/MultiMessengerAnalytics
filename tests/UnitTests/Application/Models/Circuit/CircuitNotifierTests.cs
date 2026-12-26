using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Circuit;

public class CircuitNotifierTests
{
    [Fact]
    public void StateHasChangedSafe_WhenFirstSubscriberThrows_StillNotifiesTheRest()
    {
        // Arrange
        var notifier = new CircuitNotifier();
        StateTopic? received = null;
        notifier.StateChanged += (_, _) => throw new InvalidOperationException("boom");
        notifier.StateChanged += (sender, topic) =>
        {
            sender.Should().BeSameAs(notifier);
            received = topic;
        };

        // Act
        var act = () => notifier.StateHasChangedSafe(StateTopic.Statistics);

        // Assert
        act.Should().NotThrow();
        received.Should().Be(StateTopic.Statistics);
    }

    [Fact]
    public void StateHasChangedSafe_WithNoSubscribers_DoesNotThrow()
    {
        // Arrange
        var notifier = new CircuitNotifier();

        // Act
        var act = () => notifier.StateHasChangedSafe(StateTopic.Scouting);

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void StateHasChangedSafe_AfterUnsubscribe_StopsNotifyingHandler()
    {
        // Arrange
        var notifier = new CircuitNotifier();
        var callCount = 0;
        EventHandler<CircuitNotifier, StateTopic> handler = (_, _) => callCount++;
        notifier.StateChanged += handler;
        notifier.StateChanged -= handler;

        // Act
        notifier.StateHasChangedSafe(StateTopic.Statistics);

        // Assert
        callCount.Should().Be(0);
    }

    [Fact]
    public void StateHasChangedSafe_FromAThreadOfAnotherCulture_NotifiesInTheCircuitsCulture_AndLeavesTheThreadItsOwn()
    {
        // Arrange
        var notifier = NotifierOfACircuitIn("en-US");
        string? seen = null;
        notifier.StateChanged += (_, _) => seen = CultureInfo.CurrentCulture.Name;
        using var workflowThread = CultureScope.Use("uk-UA");

        // Act
        notifier.StateHasChangedSafe(StateTopic.Scouting);

        // Assert
        seen.Should().Be("en-US");
        CultureInfo.CurrentCulture.Name.Should().Be("uk-UA");
    }

    [Fact]
    public async Task StateHasChangedSafe_WhileTheDispatcherIsBusy_LetsTheQueuedRenderRunInTheCircuitsCulture()
    {
        // Arrange
        var notifier = NotifierOfACircuitIn("en-US");
        var dispatcher = Dispatcher.CreateDefault();
        var busy = new TaskCompletionSource();
        var render = Task.FromResult(string.Empty);
        notifier.StateChanged += (_, _) => render = dispatcher.InvokeAsync(() => CultureInfo.CurrentCulture.Name);
        using var workflowThread = CultureScope.Use("uk-UA");
        var occupied = dispatcher.InvokeAsync(() => busy.Task);

        // Act
        notifier.StateHasChangedSafe(StateTopic.Scouting);
        busy.SetResult();
        await occupied;

        // Assert
        (await render).Should().Be("en-US");
    }

    private static CircuitNotifier NotifierOfACircuitIn(string culture)
    {
        using var circuit = CultureScope.Use(culture);
        return new CircuitNotifier();
    }
}
