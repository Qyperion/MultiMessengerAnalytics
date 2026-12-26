using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

using MultiMessengerAnalytics.Application.Models.MessagesSearching;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

/// <summary>What every search form has: the card, the authors and the date range, the buttons and the submit.</summary>
public class SearchFormShellComponent : ComponentBase
{
    // Enter in the date range field submits the form, while AntDesign's RangePicker waits 5 ms before it takes the
    // date typed there — longer on a server whose timer ticks every 15.6 ms. The form is read after a pause past that.
    private static readonly TimeSpan TypedDatePause = TimeSpan.FromMilliseconds(50);

    // Set by the form on every render.
    [Parameter, EditorRequired] public BaseSearchOptions SearchOptions { get; set; } = default!;

    [Parameter, EditorRequired] public IReadOnlyList<SearchAuthor> Authors { get; set; } = default!;

    [Parameter, EditorRequired] public EventCallback OnFinish { get; set; }

    [Parameter, EditorRequired] public EventCallback OnReset { get; set; }

    [Parameter] public SearchNoun Noun { get; set; } = SearchNoun.Message;

    /// <summary>A new value builds the date picker anew, to show a date range set from outside the form.</summary>
    [Parameter] public int DateRangeRevision { get; set; }

    /// <summary>The form's own fields, between the authors and dates row and the buttons.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected bool ShowAuthors => Authors.Count > 0;

    // Bound to the form's failure as well: its own check also ran before the picker took the typed date.
    protected async Task OnSubmittedAsync(EditContext form)
    {
        await Task.Delay(TypedDatePause);

        if (await form.ValidateAsync())
            await OnFinish.InvokeAsync();
    }
}
