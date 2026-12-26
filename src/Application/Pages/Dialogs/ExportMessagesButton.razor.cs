using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services.Export;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using Serilog;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Pages.Dialogs;

public class ExportMessagesButtonComponent : AppStateComponent
{
    [Inject]
    protected IExportService ExportService { get; set; } = default!;

    [Parameter, EditorRequired]
    public string DialogId { get; set; } = string.Empty;

    [Parameter, EditorRequired]
    public string DialogName { get; set; } = string.Empty;

    /// <summary>The whole history: the export is of the conversation, never of a period of it.</summary>
    [Parameter, EditorRequired]
    public DialogAnalysisResult History { get; set; } = default!;

    protected override StateTopic SubscribedTopics => StateTopic.None;

    protected bool IsExporting { get; private set; }

    protected const string ExportHint =
        "Saves every message of this chat — the whole history — as a JSON file in your Downloads folder, not encrypted.";

    protected async Task ExportMessagesAsync()
    {
        if (IsExporting)
            return;

        IsExporting = true;
        await StateHasChangedSafeAsync();

        try
        {
            using var stream = new MemoryStream();
            await ExportService.WriteMessagesJsonAsync(
                stream, DialogId, DialogName, History.Messages, History.Users, AppState.ZoneTimeline);
            stream.Position = 0;

            var fileName = string.Create(CultureInfo.InvariantCulture, $"dialog_{DialogId}_{DateTime.Now:yyyyMMdd_HHmmss}.json");
            await JsInvoker.DownloadFileStream(fileName, "application/json", stream);

            await NotifyAsync($"Exported {fileName}.", AntDesign.NotificationType.Success);
        }
        // The page sits outside the error boundary, so an exception escaping a click handler would end the circuit.
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warning(ex, "Exporting the messages of {DialogId} failed", DialogId);
            await NotifyAsync("The export failed and nothing was saved. Try again.", AntDesign.NotificationType.Error);
        }
        finally
        {
            IsExporting = false;
            await StateHasChangedSafeAsync();
        }
    }
}
