using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Services.Wrapped;

public interface IWrappedBuilder
{
    /// <param name="yearSlice">Null for a year without messages.</param>
    WrappedYearData Build(
        DialogAnalysisResult history, DialogAnalysisResult? yearSlice, string ownerUserId, string recipientName, int year,
        bool showCommonWords = false);
}
