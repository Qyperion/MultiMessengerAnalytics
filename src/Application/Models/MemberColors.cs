using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Applies only to that same analysis: a slice nested inside a tab keeps colors of its own.</summary>
public sealed record MemberColors(DialogAnalysisResult Statistics, IReadOnlyDictionary<string, string> ColorMap)
{
    public IReadOnlyDictionary<string, string>? For(DialogAnalysisResult statistics) =>
        ReferenceEquals(Statistics, statistics) ? ColorMap : null;
}
