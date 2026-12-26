using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Models.Circuit;

/// <summary>
/// Telegram chat and channel ids are separate namespaces, so channels get a kind-qualified key to never collide with
/// an equal-id group; private dialogs and groups keep the raw id.
/// </summary>
public static class ResidencyKeys
{
    private const string ChannelPrefix = "channel/";

    public static DialogId ForChannel(DialogId channelId) => ChannelPrefix + channelId.Id;

    extension(ConversationDescriptor conversation)
    {
        public DialogId ResidencyKey => conversation.Kind == ConversationKind.Channel
            ? ForChannel(conversation.Id)
            : conversation.Id;
    }
}
