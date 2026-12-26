using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.MessagesSearching.Models;

public sealed class CallMessagesSearchOptions : MessagesSearchOptions
{
    public int? MinCallDuration { get; set; }
    public int? MaxCallDuration { get; set; }
    public IReadOnlyList<CallType>? ContainCallTypes { get; set; }
    public IReadOnlyList<CallOutcome>? ContainOutcomes { get; set; }
}
