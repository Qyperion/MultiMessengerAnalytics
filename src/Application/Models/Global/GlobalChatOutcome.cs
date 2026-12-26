using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Models.Global;

public sealed record GlobalChatOutcome
{
    public ConversationKind Kind { get; init; }
    public required DialogId Id { get; init; }
    public required string Name { get; init; }
    public GlobalChatResult Result { get; init; }

    public string? Reason { get; init; }

    /// <param name="reason">One of <see cref="GlobalChatOutcomeReasons"/>, or what a load's page says of an exception
    /// (<see cref="Workflows.LoadFailureReason"/>).</param>
    public static GlobalChatOutcome For(
        GlobalChatSelection selection, ConversationDescriptor? conversation, GlobalChatResult result, string? reason = null) =>
        new()
        {
            Kind = selection.Kind,
            Id = selection.Id,
            Name = conversation?.Title ?? string.Empty,
            Result = result,
            Reason = reason,
        };

    public static GlobalChatOutcome Failed(GlobalChatSelection selection, ConversationDescriptor? conversation, string reason) =>
        For(selection, conversation, GlobalChatResult.Failed, reason);
}
