namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>Service messages inside a run are transparent: <see cref="Length"/> counts only authored messages, so it
/// can be smaller than <c>EndIndex - StartIndex + 1</c>.</summary>
public readonly record struct MessageRun(int StartIndex, int EndIndex, int Length, string UserId);
