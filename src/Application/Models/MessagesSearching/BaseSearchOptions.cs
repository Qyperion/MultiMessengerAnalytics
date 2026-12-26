using MultiMessengerAnalytics.Domain.MessagesSearching.Models;

namespace MultiMessengerAnalytics.Application.Models.MessagesSearching;

public class BaseSearchOptions
{
    public IEnumerable<string>? FromUsersIds { get; set; }

    /// <summary>The picker edits this array in place without a change event: read it only at search start.</summary>
    [DateRange(ErrorMessage = "Date range should have start date and end date")]
    public DateTime?[]? DateRange { get; set; }

    protected TDomain ToDomainOptions<TDomain>()
        where TDomain : MessagesSearchOptions, new()
    {
        return new TDomain
        {
            FirstDay = DayAt(0),
            LastDay = DayAt(1),
            FromUsersIds = FromUsersIds,
        };
    }

    /// <summary>What a form's select holds, by name; a name of no value is skipped.</summary>
    internal static List<TEnum> ParseAll<TEnum>(IEnumerable<string>? names)
        where TEnum : struct, Enum
    {
        List<TEnum> values = [];
        foreach (var name in names ?? [])
        {
            if (Enum.TryParse(name, out TEnum value))
                values.Add(value);
        }

        return values;
    }

    private DateOnly? DayAt(int end) =>
        DateRange is { Length: 2 } range && range[end] is { } date ? DateOnly.FromDateTime(date) : null;
}
