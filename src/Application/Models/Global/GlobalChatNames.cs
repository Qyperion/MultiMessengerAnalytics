using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>The name each summarized chat goes by in Global. Chats that share a name are numbered from the busiest down,
/// once for the whole scope, so a chat reads the same in every card whatever else the card shows.</summary>
public sealed class GlobalChatNames
{
    private readonly Dictionary<string, string> _nameByChatKey = new(StringComparer.Ordinal);

    public GlobalChatNames(GlobalAnalysisResult result)
        : this(result.ChatRows.Select(row => row.Summary))
    {
    }

    /// <param name="summaries">All of a scope, or of both for a card that reads both: each scope numbers its own, so a
    /// chat keeps the name it has on the page of its scope.</param>
    public GlobalChatNames(IEnumerable<ChatSummary> summaries)
    {
        foreach (var scope in summaries.GroupBy(summary => summary.DialogKind))
            NameChatsOf(scope);
    }

    private void NameChatsOf(IEnumerable<ChatSummary> scope)
    {
        var rankedChats = scope
            .OrderByDescending(summary => summary.All.MessagesCount)
            .ThenBy(summary => summary.DialogId, StringComparer.Ordinal)
            .ToList();

        // Every name a chat really has is taken first, so a number never lands on another chat's own name.
        var names = new UniqueDisplayNames();
        foreach (var name in rankedChats.Select(GlobalPresentationContext.ResolveChatName).Distinct(StringComparer.Ordinal))
            names.Claim(name);

        var held = new HashSet<string>(StringComparer.Ordinal);
        foreach (var summary in rankedChats)
        {
            var name = GlobalPresentationContext.ResolveChatName(summary);
            _nameByChatKey[GlobalPresentationContext.ChatKey(summary)] = held.Add(name) ? name : names.Claim(name);
        }
    }

    public string Of(ChatComparisonRow row) => Of(row.Summary);

    public string Of(ChatSummary summary) =>
        _nameByChatKey.GetValueOrDefault(GlobalPresentationContext.ChatKey(summary)) ?? GlobalPresentationContext.ResolveChatName(summary);

    /// <summary>A chat the result no longer ranks keeps the name it was stored under.</summary>
    public string Of(GlobalChatRef chat) =>
        _nameByChatKey.GetValueOrDefault(GlobalPresentationContext.ChatKey(chat.DialogKind, chat.DialogId))
        ?? GlobalPresentationContext.ResolveChatName(chat);
}
