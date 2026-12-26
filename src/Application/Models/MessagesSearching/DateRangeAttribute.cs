using System.ComponentModel.DataAnnotations;

namespace MultiMessengerAnalytics.Application.Models.MessagesSearching;

[AttributeUsage(AttributeTargets.Property)]
public class DateRangeAttribute : ValidationAttribute
{
    // The picker's cleared range is two empty ends, which means no date filter.
    public override bool IsValid(object? value) => value switch
    {
        null => true,
        DateTime?[] { Length: 2 } dateRange => dateRange.Count(date => date is not null) is 0 or 2,
        _ => false,
    };
}
