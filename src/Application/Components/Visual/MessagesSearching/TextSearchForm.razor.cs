using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.MessagesSearching;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

public class TextSearchFormComponent : MediaTypesSearchFormComponent<TextSearchOptions>
{
    /// <summary>A new value builds the date picker anew, to show a date range set from outside the form.</summary>
    [Parameter]
    public int DateRangeRevision { get; set; }
}
