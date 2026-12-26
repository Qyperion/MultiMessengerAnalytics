namespace MultiMessengerAnalytics.TestData.Scenario;

/// <param name="Author">Who called, or who started a group's call.</param>
/// <param name="Length">Zero for a call nobody answered.</param>
public sealed record Call(Person Author, DateTime AtUtc, CallKind Kind, CallOutcome Outcome, TimeSpan Length) : Entry(Author, AtUtc);

public enum CallKind
{
    Voice,
    Video,

    /// <summary>A call of a whole group, which anyone of it may join.</summary>
    Group,
}

public enum CallOutcome
{
    Answered,
    Missed,

    /// <summary>The callee turned it down.</summary>
    Declined,

    /// <summary>The line broke off.</summary>
    Dropped,
}
