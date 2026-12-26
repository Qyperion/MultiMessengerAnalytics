using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

public class SearchMediaTypesFieldComponent : ComponentBase
{
    [Parameter, EditorRequired]
    public IEnumerable<string> SelectedMediaTypes { get; set; } = [];

    [Parameter, EditorRequired]
    public EventCallback<IEnumerable<string>> SelectedMediaTypesChanged { get; set; }

    [Parameter, EditorRequired]
    public MediaTypeSet MediaTypes { get; set; }

    // Bound by Values alone, AntDesign's Select has no form field expression and re-subscribes to the form's validation
    // on every render; a bound Value gives it that field.
    protected string? FieldAnchor { get; set; }
}
