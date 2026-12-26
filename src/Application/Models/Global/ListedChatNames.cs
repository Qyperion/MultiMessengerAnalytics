using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>A summary keeps the name its chat had when it was written, and a rename alone summarizes no chat again: a
/// summarized chat goes by its name in the session's conversation list, by the stored one only while the list does not
/// hold it, and the chat with oneself by the messenger's name for it.</summary>
public sealed class ListedChatNames
{
    private readonly Dictionary<string, string> _titleByChatKey = new(StringComparer.Ordinal);
    private readonly string? _ownerUserId;
    private readonly string _ownChatName;

    public ListedChatNames(
        IEnumerable<ConversationDescriptor> conversations, string? ownerUserId, string ownChatName = ProviderProfile.DefaultOwnChatName)
    {
        _ownerUserId = ownerUserId;
        _ownChatName = ownChatName;
        foreach (var conversation in conversations)
        {
            if (conversation.Title is { Length: > 0 } title && conversation.Id?.Id is { Length: > 0 } id)
                _titleByChatKey[GlobalPresentationContext.ChatKey(conversation.Kind.ToDialogKind(), id)] = title;
        }
    }

    public static ListedChatNames Of(ScopedAppState appState) =>
        new(appState.AllConversations, appState.OwnerUserId, appState.Services.OwnChatName);

    /// <summary>The same summary while its name holds.</summary>
    public ChatSummary Renamed(ChatSummary summary) =>
        NameOf(summary) is var name && name != summary.Name ? summary with { Name = name } : summary;

    private string NameOf(ChatSummary summary)
    {
        if (summary.DialogKind == DialogKind.Private && SavedMessages.Is(summary.DialogId, _ownerUserId))
            return _ownChatName;

        return _titleByChatKey.GetValueOrDefault(GlobalPresentationContext.ChatKey(summary)) ?? summary.Name;
    }
}
