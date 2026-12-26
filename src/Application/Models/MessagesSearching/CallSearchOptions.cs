using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Models.MessagesSearching;

public class CallSearchOptions : BaseSearchOptions
{
    private const double SecondsPerMinute = 60;

    public double? MinCallDuration { get; set; }
    public double? MaxCallDuration { get; set; }
    public IReadOnlyList<CallType> ContainCallTypes { get; set; } = [];
    public IReadOnlyList<CallOutcome> ContainOutcomes { get; set; } = [];

    public IEnumerable<string> SelectedCallTypes
    {
        get;
        set
        {
            field = value;
            ContainCallTypes = ParseAll<CallType>(value);
        }
    } = [];

    public IEnumerable<string> SelectedOutcomes
    {
        get;
        set
        {
            field = value;
            ContainOutcomes = ParseAll<CallOutcome>(value);
        }
    } = [];

    public static IEnumerable<string> Outcomes =>
        Enum.GetValues<CallOutcome>()
            .Select(outcome => outcome.ToString())
            .ToList();

    public CallMessagesSearchOptions ToCallMessagesSearchOptions()
    {
        var callMessagesSearchOptions = ToDomainOptions<CallMessagesSearchOptions>();
        callMessagesSearchOptions.MinCallDuration = MinutesToSeconds(MinCallDuration);
        callMessagesSearchOptions.MaxCallDuration = MinutesToSeconds(MaxCallDuration);
        callMessagesSearchOptions.ContainCallTypes = ContainCallTypes;
        callMessagesSearchOptions.ContainOutcomes = ContainOutcomes;

        return callMessagesSearchOptions;
    }

    private static int? MinutesToSeconds(double? minutes) =>
        minutes is { } value ? (int)Math.Round(value * SecondsPerMinute, MidpointRounding.ToEven) : null;
}
