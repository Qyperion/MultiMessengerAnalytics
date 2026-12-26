using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Workflows.Middlewares;

/// <summary>Reads only scalar fields of the workflow Data, never credentials: the session id is masked.</summary>
public static class WorkflowParameterSummarizer
{
    public static string? Summarize(object data)
    {
        try
        {
            IEnumerable<string?> parts = data switch
            {
                DialogLoadingRun run => [SessionOf(run), DialogOf(run.Conversation), DialogsOf(run), MessagesOf(run.Conversation)],
                GlobalLoadingRun run =>
                [
                    SessionOf(run),
                    string.Create(CultureInfo.InvariantCulture, $"chats={run.Selections.Count}"),
                    run.RecomputeOnly ? "recompute-only" : null,
                ],
                IAppStateData other => [SessionOf(other), DialogsOf(other)],
                _ => [],
            };

            var summary = string.Join(", ", parts.OfType<string>());
            return summary.Length == 0 ? null : summary;
        }
        catch
        {
            // Diagnostics must never break a workflow start.
            return null;
        }
    }

    private static string? SessionOf(IAppStateData data) =>
        DiagnosticsMasking.Session(data.AppState.SessionId) is { } session ? $"session={session}" : null;

    private static string? DialogsOf(IAppStateData data) =>
        data.AppState.Dialogs.Length > 0 ? $"dialogs={data.AppState.Dialogs.Length}" : null;

    private static string? DialogOf(ConversationDescriptor? conversation)
    {
        if (conversation?.Id?.Id is not { Length: > 0 } dialogId)
            return null;

        var name = DescribeRecipient(conversation.Recipient) ?? conversation.Title;
        return string.IsNullOrEmpty(name) ? $"dialog={dialogId}" : $"dialog={name} ({dialogId})";
    }

    private static string? MessagesOf(ConversationDescriptor? conversation) => conversation?.MessagesCount is > 0 and var count
        ? string.Create(CultureInfo.InvariantCulture, $"messages={count}")
        : null;

    private static string? DescribeRecipient(DtoUser? recipient)
    {
        if (recipient is null)
            return null;

        return !string.IsNullOrWhiteSpace(recipient.FullName)
            ? recipient.FullName
            : recipient.UserName;
    }
}
