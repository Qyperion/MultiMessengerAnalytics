using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class ExportImportedComponent : SignInStepComponent
{
    // Framework-set: the step is rendered only for a finished import.
    [Parameter, EditorRequired]
    public FileImportedAuthProvider Step { get; set; } = default!;

    /// <summary>Of the provider the file came to; it names the files of an export of several.</summary>
    [Parameter]
    public FileImportGuide? Guide { get; set; }

    [Parameter]
    public EventCallback<FileImportWay> OnAddPart { get; set; }

    protected FileImportParts? Parts => FileImportText.Parts(Step.Summary, Guide);

    private TimeZoneInfo _timeZone = TimeZoneInfo.Local;

    protected string Taken => FileImportText.Taken(Step.Summary);

    protected string Messages => Step.Summary.LatestMessageDate is { } latest
        ? $"{NumberFormat.Integer(Step.Summary.Messages)}, the latest of {DateFormat.Day(latest.ToZone(_timeZone))}"
        : NumberFormat.Integer(Step.Summary.Messages);

    protected string? GroupEvents => FileImportText.GroupEvents(Step.Summary);

    protected string? Skipped => FileImportText.Skipped(Step.Summary);

    protected string SkippedReason => FileImportText.SkippedReason(Step.Summary);

    protected string? CutShort => FileImportText.CutShort(Step.Summary);

    protected string CutShortReason => FileImportText.CutShortReason(Step.Summary);

    protected IReadOnlyList<FileImportLeftOutLine> LeftOut => FileImportText.LeftOut(Step.Summary, Guide);

    protected override async Task OnInitializedAsync() => _timeZone = await BrowserTimeZoneAsync();

    protected Task AddPart(FileImportWay way) => OnAddPart.InvokeAsync(way);

    protected Task Continue() => ProceedWith(Step);
}
