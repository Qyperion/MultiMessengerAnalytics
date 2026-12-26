using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Pages.Channels;

public class ChannelLoadingComponent : ConversationLoadingPageBase
{
    // Route-bound: every @page template declares the segment.
    [Parameter]
    public string ChannelId { get; set; } = default!;

    protected override string ConversationId => ChannelId;

    protected override ConversationDescriptor? FindConversation()
    {
        var channel = AppState.Channels.FirstOrDefault(c => c.Id == ChannelId);
        return channel is null ? null : ConversationDescriptor.FromChannel(channel);
    }

    // The descriptor's kind-qualified key, not the raw id, which stays the cache/API key.
    protected override DialogId? ResidencyKey => Conversation?.ResidencyKey;

    protected override string ItemsNoun => "posts";

    protected override string LoadingNoun => "channel";

    protected override bool HasStatistics(DialogId residencyKey) => AppState.Residency.HasChannelStatistics(residencyKey);

    protected override Task StartLoadingAsync() => Orchestrator.StartChannelLoadingAsync(AppState, ChannelId);

    protected override string StatisticsUrl => AppRoutes.WithQueryOf(AppRoutes.ChannelStatistics(ChannelId), Navigation.Uri);

    protected override IReadOnlyList<DialogListLink> ListsToLookIn { get; } = [ConversationLists.Channels];

    protected string? Title => Conversation?.Title;
    protected string? PhotoSrc => Conversation?.Photo?.PhotoSrc;
}
