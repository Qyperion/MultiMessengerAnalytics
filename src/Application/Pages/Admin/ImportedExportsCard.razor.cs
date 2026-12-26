using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Pages.Admin;

public class ImportedExportsCardComponent : ComponentBase
{
    /// <summary>Null while the imports are counted.</summary>
    [Parameter]
    public IReadOnlyList<ImportedExportViewModel>? Exports { get; set; }
}
