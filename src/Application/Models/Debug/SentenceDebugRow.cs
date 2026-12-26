namespace MultiMessengerAnalytics.Application.Models.Debug;

/// <param name="Index">The row's place among the listed sentences: a message may say the same sentence twice.</param>
public sealed record SentenceDebugRow(int Index, DateTime Date, string FromId, string Sentence, string ParentText);
