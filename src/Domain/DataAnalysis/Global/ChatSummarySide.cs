using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

public sealed record ChatSummarySide : ChatSummaryTotals
{
    /// <summary>The largest <see cref="StatisticsConstants.Global.TopLanguagesPerSide"/>, with their shares of all the detected text.</summary>
    public IReadOnlyList<DetectedLang> Languages { get; init; } = [];
}
