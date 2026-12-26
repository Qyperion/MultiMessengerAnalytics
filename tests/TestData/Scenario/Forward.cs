namespace MultiMessengerAnalytics.TestData.Scenario;

/// <param name="FromName">The person's or the channel's name the message came from.</param>
/// <param name="From">Null for a channel, or for someone who hides their account.</param>
public sealed record Forward(string FromName, Person? From, DateTime OriginalAtUtc);
