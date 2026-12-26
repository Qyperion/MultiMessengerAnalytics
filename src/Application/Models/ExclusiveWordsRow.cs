using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Models;

public sealed record ExclusiveWordsRow(IReadOnlyDictionary<string, WordElement> WordsByUser);
