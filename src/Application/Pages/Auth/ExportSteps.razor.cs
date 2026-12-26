using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

/// <summary>The steps that make one file, with a switch when they differ by the place it is made in.</summary>
public class ExportStepsComponent : ComponentBase
{
    [Parameter]
    public IReadOnlyList<string> Steps { get; set; } = [];

    [Parameter]
    public IReadOnlyList<FileImportPlace> Places { get; set; } = [];

    private string? _chosenPlace;

    protected FileImportPlace? ShownPlace => Places.FirstOrDefault(place => place.Title == _chosenPlace) ?? Places.FirstOrDefault();

    protected IReadOnlyList<string> ShownSteps => ShownPlace?.Steps ?? Steps;

    protected void ShowPlace(string title) => _chosenPlace = title;
}
