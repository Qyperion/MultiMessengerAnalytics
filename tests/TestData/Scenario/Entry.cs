namespace MultiMessengerAnalytics.TestData.Scenario;

/// <summary>A line of a chat's history: a message, a call, a change of a group, a pin or another event of the chat.</summary>
/// <param name="Author">Who wrote, called or made the change.</param>
public abstract record Entry(Person Author, DateTime AtUtc);
