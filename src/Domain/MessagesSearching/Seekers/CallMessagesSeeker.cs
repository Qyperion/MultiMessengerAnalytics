using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.MessagesSearching.Seekers;

public sealed class CallMessagesSeeker(CallMessagesSearchOptions searchOptions)
    : MessagesSeeker<CallMessagesSearchOptions>(searchOptions)
{
    public override IReadOnlyList<MessageWithHighlightings> FilterMessages(IReadOnlyCollection<Message> allMessages)
    {
        IEnumerable<Message> filteredMessages = Prefilter(CallsAmong(allMessages));

        filteredMessages = ApplyRangeFilter(
            filteredMessages,
            SearchOptions.MinCallDuration,
            SearchOptions.MaxCallDuration,
            message => message.Call.TalkSeconds > 0 ? message.Call.TalkSeconds : null);

        if (SearchOptions.ContainCallTypes is { Count: > 0 } callTypes)
            filteredMessages = filteredMessages.Where(message => callTypes.Contains(message.Call.Type));

        if (SearchOptions.ContainOutcomes is { Count: > 0 } outcomes)
            filteredMessages = filteredMessages.Where(message => message.Call.Outcome is { } outcome && outcomes.Contains(outcome));

        return filteredMessages.Select(Unhighlighted).ToList();
    }

    /// <summary>A message per call, as the Calls tab counts them: a group call of a start and an end (Telegram) is its
    /// start's, with the length the end gives.</summary>
    private static IEnumerable<Message> CallsAmong(IEnumerable<Message> allMessages)
    {
        var calls = allMessages.Where(message => message.Call.Type != CallType.None).InSentOrder().ToList();
        var groupCalls = GroupCallRecord.Of(calls).Select(call =>
            call.Opening.WithCall(new Call { Type = CallType.GroupCall, Duration = call.DurationSeconds ?? 0 }));
        return calls.Where(message => message.Call.Outcome is not null).Concat(groupCalls).InSentOrder();
    }
}
