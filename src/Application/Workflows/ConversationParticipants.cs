using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>Shared by the dialog load and the Global run, so a summary sees exactly what the chat page does.</summary>
public static class ConversationParticipants
{
    /// <param name="zones">Those the messages were assembled in.</param>
    public static DialogAnalysisResult Analyze(
        ScopedAppState appState, ConversationDescriptor conversation, GroupPeople people, IReadOnlyCollection<Message> messages,
        StatisticsConfiguration configuration, ZoneTimeline zones, CancellationToken cancellationToken) =>
        new(conversation.Id, conversation.Title ?? string.Empty, messages, Users(appState, conversation, people),
            configuration, conversation.Kind.ToDialogKind(),
            Roster(people, zones), Order(appState, conversation), cancellationToken: cancellationToken);

    /// <inheritdoc cref="Analyze"/>
    public static ChatSummary Summarize(
        ScopedAppState appState, ConversationDescriptor conversation, GroupPeople people, IReadOnlyCollection<Message> messages,
        StatisticsConfiguration configuration, ZoneTimeline zones, CancellationToken cancellationToken) =>
        ChatSummaryBuilder.Summarize(
            conversation.Id, conversation.Title ?? string.Empty, messages, Users(appState, conversation, people),
            configuration, conversation.Kind.ToDialogKind(), appState.User.Id,
            Roster(people, zones), Order(appState, conversation), cancellationToken);

    // An author neither the roster nor the provider's answer by message names becomes "Deleted Account".
    private static IReadOnlyCollection<User> Users(ScopedAppState appState, ConversationDescriptor conversation, GroupPeople people)
    {
        var me = appState.User.ToDomain();
        // Non-group is the private N=2 case, which always carries a recipient.
        if (conversation.Kind != ConversationKind.Group)
            return [me, conversation.Recipient!.ToDomain()];

        return people.Roster.Users
            .Concat(people.OutsideRoster)
            .Select(user => user.ToDomain())
            .Prepend(me)
            .DistinctBy(user => user.Id)
            .ToList();
    }

    // Join dates convert through the zones the messages were assembled in, so the two compare cleanly.
    private static IReadOnlyCollection<ChatMember> Roster(GroupPeople people, ZoneTimeline zones) =>
        people.Roster.Participants
            .Select(participant => participant.ToDomain(zones))
            .ToList();

    // Owner first in every private chat, so columns, colors and "×" read the same way; null keeps first-message order.
    private static IReadOnlyList<string>? Order(ScopedAppState appState, ConversationDescriptor conversation) =>
        conversation.Kind == ConversationKind.Group ? null : [appState.User.Id];
}
