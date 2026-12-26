using AntDesign;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.Dashboards;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dashboards;

public class ChannelsDashboardComponentTests
{
    [Fact]
    public void PageNumber_AfterTheListShrinksPastIt_IsClampedToTheLastPage()
    {
        // Arrange
        var component = CreateComponent(CreateChannels(30));
        component.ChangePage(3);

        // Act
        component.AppStateRef.Channels = CreateChannels(12);

        // Assert
        component.GetPageNumber().Should().Be(2);
        component.GetCurrentPageChannels().Should().HaveCount(2);
    }

    [Theory]
    [InlineData("daily_news")]
    [InlineData("@daily")]
    public void Search_FindsAChannelByItsUsername_WrittenWithTheMarkOrWithout(string searchText)
    {
        // Arrange
        var component = CreateComponent(
        [
            new DtoChannel { Id = "channel-1", Title = "Morning paper", Username = "daily_news" },
            new DtoChannel { Id = "channel-2", Title = "Recipes", Username = "good_food" },
        ]);

        // Act
        component.Search(searchText);

        // Assert
        component.GetCurrentPageChannels().Should().ContainSingle().Which.ConversationId.Should().Be("channel-1");
    }

    [Theory]
    [InlineData(950, 950)]
    [InlineData(0, null)]
    public void ARow_ReportsNoSubscriberCount_ForTheZeroOfAChannelTheMessengerTellsNoneFor(int subscribersCount, int? expected) =>
        new ChannelTableRowViewModel(new DtoChannel { Id = "c", SubscribersCount = subscribersCount }).ReportedSubscribersCount.Should().Be(expected);

    private static TestChannelsDashboardComponent CreateComponent(DtoChannel[] channels)
    {
        var component = new TestChannelsDashboardComponent();
        component.SetAppState(new ScopedAppState { Channels = channels });
        return component;
    }

    private static DtoChannel[] CreateChannels(int count) =>
        [.. Enumerable.Range(1, count).Select(i => new DtoChannel { Id = $"channel-{i}", Title = $"Channel {i}" })];

    private sealed class TestChannelsDashboardComponent : ChannelsDashboardComponent
    {
        public ScopedAppState AppStateRef => AppState;

        public void SetAppState(ScopedAppState appState)
        {
            AppState = appState;
        }

        public void ChangePage(int page) => HandlePageChange(new PaginationEventArgs(page, PageSize));

        public void Search(string text) => SearchText = text;

        public int GetPageNumber() => PageNumber;

        public IEnumerable<ChannelTableRowViewModel> GetCurrentPageChannels() => CurrentPageRows();
    }
}
