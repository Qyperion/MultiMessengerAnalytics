using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>A summarized chat the conversation lists hold no more, as its summary tells it.</summary>
internal static class UnlistedConversation
{
    /// <param name="keptMessages">How many of its messages this computer keeps; null when they are not read.</param>
    public static ConversationDescriptor Of(ChatSummary summary, int? keptMessages) => summary.DialogKind == DialogKind.Group
        ? ConversationDescriptor.FromChat(new DtoChat { Id = summary.DialogId, Title = summary.Name, MessagesCount = keptMessages })
        : ConversationDescriptor.FromDialog(new DtoDialog
        {
            Id = summary.DialogId,
            // A private chat goes by its partner's id.
            Recipient = new DtoUser { Id = summary.DialogId, FirstName = summary.Name },
            MessagesCount = keptMessages,
        });

    /// <summary>The authors past the summary's cut stay "Deleted Account".</summary>
    public static GroupPeople PeopleOf(ChatSummary summary) => GroupPeople.None with
    {
        OutsideRoster = [.. summary.Authors.Select(author => new DtoUser { Id = author.Id, FirstName = author.Name, IsBot = author.IsBot })],
    };
}
