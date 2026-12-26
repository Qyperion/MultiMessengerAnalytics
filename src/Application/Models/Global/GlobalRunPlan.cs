namespace MultiMessengerAnalytics.Application.Models.Global;

public readonly record struct GlobalRunPlan
{
    public int DownloadCount { get; init; }
    public int RefreshCount { get; init; }
    public int SkipCount { get; init; }

    public bool HasWork => DownloadCount > 0 || RefreshCount > 0;

    public static GlobalRunPlan For(IReadOnlyCollection<GlobalChatPickerRow> selectedRows)
    {
        int downloadCount = 0, refreshCount = 0, skipCount = 0;

        foreach (var row in selectedRows)
        {
            switch (row.SummaryState)
            {
                case GlobalSummaryState.Fresh or GlobalSummaryState.Empty:
                    skipCount++;
                    break;
                case GlobalSummaryState.Stale:
                    refreshCount++;
                    break;
                default:
                    downloadCount++;
                    break;
            }
        }

        return new GlobalRunPlan
        {
            DownloadCount = downloadCount,
            RefreshCount = refreshCount,
            SkipCount = skipCount,
        };
    }
}
