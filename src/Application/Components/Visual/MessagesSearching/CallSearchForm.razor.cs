using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

public class CallSearchFormComponent : SearchFormComponent<CallSearchOptions>
{
    /// <summary>The types of calls the searched analysis has.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<CallType> CallTypes { get; set; } = [];

    /// <summary>False with calls of one type, and where audio and video calls are not told apart.</summary>
    protected bool OffersCallTypes => CallTypes.Count > 1 && KnownData.HasFlag(SourceData.CallKinds);

    /// <summary>A group call has no outcome to search by.</summary>
    protected bool OffersOutcomes => CallTypes.Any(type => type != CallType.GroupCall);

    /// <summary>False where the source keeps no length of a call, so there is no length to search by.</summary>
    protected bool TellsCallDurations => KnownData.HasFlag(SourceData.CallDurations);

    /// <summary>Where a declined call is not told apart, it is a missed one and there is no such outcome to pick.</summary>
    protected IEnumerable<string> Outcomes => KnownData.HasFlag(SourceData.DeclinedCalls)
        ? CallSearchOptions.Outcomes
        : CallSearchOptions.Outcomes.Where(outcome => outcome != nameof(CallOutcome.Declined));

    protected string OutcomeLabel => $"Outcome ({string.Join(" / ", Outcomes.Select(outcome => outcome.ToLowerInvariant()))})";
}
