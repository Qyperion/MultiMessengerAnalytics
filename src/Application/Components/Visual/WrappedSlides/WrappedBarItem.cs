using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public sealed record WrappedBarItem(string Label, int Count, string? Color = null)
{
    public static IReadOnlyList<WrappedBarItem> Of(IReadOnlyList<WordElement> words) =>
        words.Select(word => new WrappedBarItem(word.Word, word.Count)).ToList();
}
