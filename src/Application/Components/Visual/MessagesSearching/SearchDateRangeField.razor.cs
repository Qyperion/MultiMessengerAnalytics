using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.MessagesSearching;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

public class SearchDateRangeFieldComponent : ComponentBase
{
    // AntDesign 1.6.3 with ChangeOnClose clears the half in focus when its calendar closes with nothing chosen in it, and focus
    // reaches a half that way by a click or by the jump after Enter in the other half: a date nobody typed over goes back in.
    private DateTime?[]? untypedDates;
    private bool typedSinceFocus;

    [Parameter, EditorRequired]
    public BaseSearchOptions SearchOptions { get; set; } = default!;

    protected EventCallback HalfFocused => new(SilentEventReceiver.Instance, RememberUntypedDates);

    protected EventCallback HalfTyped => new(SilentEventReceiver.Instance, (Action)(() => typedSinceFocus = true));

    protected EventCallback HalfCleared => new(SilentEventReceiver.Instance, PutBackUntypedDates);

    // After a reset the picker starts its own value array without raising ValueChanged; only OnChange hands it over.
    protected void OnDateRangeChanged(DateRangeChangedEventArgs<DateTime?[]> change)
    {
        SearchOptions.DateRange = change.Dates;
        RememberUntypedDates();
    }

    private void RememberUntypedDates()
    {
        untypedDates = SearchOptions.DateRange?.ToArray();
        typedSinceFocus = false;
    }

    private void PutBackUntypedDates()
    {
        if (SearchOptions.DateRange is not { } range)
            return;

        if (typedSinceFocus)
        {
            RememberUntypedDates();
            return;
        }

        for (var half = 0; half < range.Length; half++)
            range[half] ??= untypedDates?.ElementAtOrDefault(half);
    }
}
