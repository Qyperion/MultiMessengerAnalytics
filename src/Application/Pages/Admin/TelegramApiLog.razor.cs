using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Diagnostics;

namespace MultiMessengerAnalytics.Application.Pages.Admin;

public class TelegramApiLogComponent : AutoRefreshLogComponent
{
    protected const string AllFilterKey = "All";
    protected const int PageSize = 20;
    protected const int MaxRows = 500;

    [Inject]
    protected IApiCallLog ApiCallLog { get; set; } = default!;

    protected IReadOnlyList<ApiCallRecord> Records { get; private set; } = [];
    protected int TotalCount { get; private set; }
    protected string StatusFilterKey { get; set; } = AllFilterKey;
    protected string? OperationSearch { get; set; }

    private string Messenger => AppState.Services.MessengerName;

    protected string ApiName => $"{Messenger} API";

    protected string PageName => $"{Messenger} API requests";

    protected string Facts => $"Every {Messenger} API call with timing and status, persisted to diagnostics.db.";

    protected string CountLabel => CountLabelOf(Records.Count, TotalCount, IsFiltered);

    private bool IsFiltered => StatusFilterKey != AllFilterKey || !string.IsNullOrWhiteSpace(OperationSearch);

    /// <param name="total">Every call in the log, whatever the filters.</param>
    protected static string CountLabelOf(int shown, int total, bool filtered) => (shown >= MaxRows, filtered) switch
    {
        (true, false) when total > shown => $"Showing the latest {NumberFormat.Integer(shown)} of {NumberFormat.Integer(total)}",
        (true, true) => $"Showing the latest {NumberFormat.Integer(shown)} matches · {NumberFormat.Integer(total)} total",
        _ => $"{NumberFormat.Integer(total)} total",
    };

    protected string NoRecordsText => StatusFilterKey == AllFilterKey && string.IsNullOrWhiteSpace(OperationSearch)
        ? $"No {Messenger} API calls recorded."
        : $"No {Messenger} API calls match the filters.";

    // The provider is set after the page may first render; the log's own refresh brings this back round.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!AppState.Services.Has(ProviderCapabilities.RemoteHistory))
        {
            Navigation.NavigateTo(AppRoutes.Dashboard, replace: true);
            return;
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    protected override void LoadData()
    {
        var query = new ApiCallLogQuery
        {
            Status = ParseStatus(StatusFilterKey),
            OperationContains = string.IsNullOrWhiteSpace(OperationSearch) ? null : OperationSearch.Trim(),
            Take = MaxRows,
        };

        Records = ApiCallLog.Query(query);
        TotalCount = ApiCallLog.Count();
    }

    protected override void ClearEntries() => ApiCallLog.Clear();

    private static ApiCallStatus? ParseStatus(string key)
    {
        if (key == AllFilterKey || string.IsNullOrEmpty(key))
            return null;

        return Enum.TryParse<ApiCallStatus>(key, out var status) ? status : null;
    }

    protected static readonly IReadOnlyList<ApiCallStatus> Statuses = Enum.GetValues<ApiCallStatus>();

    protected static string StatusLabel(ApiCallStatus status) => status switch
    {
        ApiCallStatus.FloodWait => "Flood wait",
        _ => status.ToString(),
    };

    protected static TagColor StatusColor(ApiCallStatus status) => status switch
    {
        ApiCallStatus.Success => TagColor.Green,
        ApiCallStatus.FloodWait => TagColor.Orange,
        ApiCallStatus.Error => TagColor.Red,
        _ => TagColor.Default,
    };

    protected string FormatTimestamp(DateTime timestampUtc)
        => IsoTimestamp.ToMillisecond(AppState.ToDisplayTime(timestampUtc));
}
