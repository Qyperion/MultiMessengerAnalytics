using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

public sealed record CallRecord(
    string MessageId, DateTime Date, string CallerId, CallType Type, CallOutcome Outcome, int DurationSeconds);
