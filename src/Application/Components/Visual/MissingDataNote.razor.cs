using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class MissingDataNoteComponent : ComponentBase
{
    /// <summary>Null when nothing is missing, so the note takes no room.</summary>
    [Parameter] public string? Text { get; set; }
}
