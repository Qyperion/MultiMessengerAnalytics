using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class ExportInstructionsComponent : ComponentBase
{
    // Framework-set: the file step renders the instructions only with its provider's guide.
    [Parameter, EditorRequired]
    public FileImportGuide Guide { get; set; } = default!;
}
