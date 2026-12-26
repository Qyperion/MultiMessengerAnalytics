namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

public enum SummaryStaleness
{
    Fresh,
    NeedsRecompute,

    /// <summary>Wins when both apply: re-summarizing after the download picks up current settings.</summary>
    NeedsDownload,
}
