using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.Application.Pages.Dashboards;

public class ChannelsDashboardComponent : ScoutingListDashboardComponent<ChannelTableRowViewModel>
{
    protected override ConversationKinds ListedKind => ConversationKinds.Channels;

    protected override DialogListLink List => ConversationLists.Channels;

    // Channels have no scouting queue: BatchChannelScoutingStep drains them in one pass.
    protected override bool IsScoutingInProgress => AppState.IsChannelScouting;

    protected override ConversationKind Kind => ConversationKind.Channel;

    protected bool ShowsSubscribers => AppState.Services.Tells(ProviderData.PostCounters);

    protected override bool ShowsColumn(string field) => field != nameof(ChannelTableRowViewModel.SubscribersCount) || ShowsSubscribers;

    protected override void Open(string conversationId) => Navigation.NavigateTo(AppRoutes.ChannelLoading(conversationId));

    protected override string ListNoun => "channel";

    protected override string PhotosLabel => "Channel photos";

    protected override string MessagesTitle => "Posts";

    protected override string MessagesHint =>
        "As the messenger counts them, service records such as pins and title changes included; the channel's page counts posts alone.";

    protected override string LastMessageTitle => "Last post";

    protected override IEnumerable<ChannelTableRowViewModel> SourceRows => AppState.Channels
        .Select(channel => new ChannelTableRowViewModel(channel));

    protected override IEnumerable<string> SearchableValues(ChannelTableRowViewModel row) => [row.ConversationId, row.Name];

    protected override string? SearchableUsername(ChannelTableRowViewModel row) => row.Username;

    protected override Task StartScoutingAsync() => Orchestrator.StartChannelScoutingAsync(AppState);
}
