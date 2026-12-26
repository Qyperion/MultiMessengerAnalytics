using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Takeaways;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Hint">The Settings thresholds the numbers rest on; null when none matter.</param>
public sealed record TakeawaySentence(Takeaway Takeaway, IReadOnlyList<SentenceFragment> Fragments, string? Hint = null)
    : Sentence(Fragments);
