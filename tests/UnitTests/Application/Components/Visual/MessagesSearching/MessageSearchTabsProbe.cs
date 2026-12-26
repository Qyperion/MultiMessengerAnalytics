using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual.MessagesSearching;

/// <summary>Drives the search tabs' own handlers the way the forms and the tab strip call them.</summary>
internal sealed class MessageSearchTabsProbe : MessageSearchTabsComponent
{
    public static MessageSearchTabsProbe Over(
        MessageSearchState search,
        IReadOnlyCollection<Message> messages,
        StatisticsConfiguration configuration,
        Func<MessageWithHighlightings, MessageViewModel> toView,
        ConversationSource contextSource) => new()
        {
            Search = search,
            Messages = messages,
            Configuration = configuration,
            ToView = toView,
            ContextSource = contextSource,
        };

    public void FinishTextSearch() => OnFinishTextSearch();

    public void SwitchInnerTab() => OnSearchTabChanged("With Media");
}
