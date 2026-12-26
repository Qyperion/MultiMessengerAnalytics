using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>A <see cref="ChatSummary"/> carries no such flag, so this reads the current conversation list: a chat that
/// has left it counts as a person.</summary>
public static class NonHumanChats
{
    /// <summary>All of them, for a note of what leaves them out.</summary>
    public const string InWords = "Bots, service chats and my own chat";

    /// <param name="serviceAccountIds">The messenger's own accounts, as its profile lists them.</param>
    public static bool IsNonHuman(DtoDialog dialog, string? ownerUserId, IReadOnlySet<string> serviceAccountIds)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        return dialog.Recipient?.IsBot == true
            || IsWithServiceAccount(dialog, serviceAccountIds)
            || SavedMessages.Is(dialog, ownerUserId);
    }

    public static bool IsWithServiceAccount(DtoDialog dialog, IReadOnlySet<string> serviceAccountIds)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(serviceAccountIds);

        return dialog.Id?.Id is { } dialogId && serviceAccountIds.Contains(dialogId);
    }

    /// <summary>Kind-qualified, so a group that shares a raw id with a bot never matches.</summary>
    public static IReadOnlySet<string> ChatKeys(IEnumerable<DtoDialog> dialogs, string? ownerUserId, IReadOnlySet<string> serviceAccountIds)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var dialog in dialogs)
        {
            if (dialog.Id?.Id is { Length: > 0 } dialogId && IsNonHuman(dialog, ownerUserId, serviceAccountIds))
                keys.Add(GlobalPresentationContext.ChatKey(DialogKind.Private, dialogId));
        }

        return keys;
    }
}
