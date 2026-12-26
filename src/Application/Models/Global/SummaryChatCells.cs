using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>The chats of a set of summaries as a table names and links them.</summary>
public sealed class SummaryChatCells
{
    private readonly Dictionary<ContentChat, string> _names = [];

    public SummaryChatCells(IReadOnlyList<ChatSummary> summaries)
    {
        var chatNames = new GlobalChatNames(summaries);
        foreach (var summary in summaries)
            _names[new ContentChat(summary.DialogKind, summary.DialogId)] = chatNames.Of(summary);
    }

    public RouteChatCell Of(ContentChat chat) => new(
        GlobalPresentationContext.ChatKey(chat.Kind, chat.DialogId),
        _names.GetValueOrDefault(chat) ?? chat.DialogId,
        chat.Kind == DialogKind.Group);
}
