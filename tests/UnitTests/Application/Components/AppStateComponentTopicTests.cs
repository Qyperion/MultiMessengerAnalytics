using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models.Circuit;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components;

public class AppStateComponentTopicTests
{
    [Fact]
    public void StateChanged_ForUnsubscribedTopic_DoesNotRequestRender()
    {
        // Arrange
        var appState = new ScopedAppState();
        var component = ProbeComponent.Subscribed(StateTopic.Statistics, appState);

        // Act
        appState.Notifier.StateHasChangedSafe(StateTopic.Scouting);

        // Assert
        component.RenderRequests.Should().Be(0);
    }

    [Fact]
    public void StateChanged_ForSubscribedTopic_RequestsRender()
    {
        // Arrange
        var appState = new ScopedAppState();
        var component = ProbeComponent.Subscribed(StateTopic.Statistics, appState);

        // Act
        appState.Notifier.StateHasChangedSafe(StateTopic.Statistics);

        // Assert
        component.RenderRequests.Should().Be(1);
    }

    [Fact]
    public void StateChanged_ForOneOfSeveralSubscribedTopics_RequestsRender()
    {
        // Arrange
        var appState = new ScopedAppState();
        var component = ProbeComponent.Subscribed(StateTopic.DialogsList | StateTopic.Scouting, appState);

        // Act
        appState.Notifier.StateHasChangedSafe(StateTopic.DialogsList);

        // Assert
        component.RenderRequests.Should().Be(1);
    }

    [Fact]
    public void Dispose_StopsHandlingFurtherEvents()
    {
        // Arrange
        var appState = new ScopedAppState();
        var component = ProbeComponent.Subscribed(StateTopic.Statistics, appState);

        component.Dispose();

        // Act
        appState.Notifier.StateHasChangedSafe(StateTopic.Statistics);

        // Assert
        component.RenderRequests.Should().Be(0);
    }

    private sealed class ProbeComponent : AppStateComponent
    {
        private StateTopic _subscribedTopics;

        public int RenderRequests { get; private set; }

        protected override StateTopic SubscribedTopics => _subscribedTopics;

        public static ProbeComponent Subscribed(StateTopic topics, ScopedAppState appState)
        {
            var component = new ProbeComponent { _subscribedTopics = topics, AppState = appState };
            component.Initialize();
            return component;
        }

        private void Initialize() => OnInitialized();

        protected override void OnSubscribedStateChanged() => RenderRequests++;
    }
}
