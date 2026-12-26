namespace MultiMessengerAnalytics.E2ETests.Invariants;

/// <summary>A click the page never answered: its circuit is gone or stuck. Ends the walk as a
/// <see cref="Invariant.Circuit"/> violation.</summary>
public sealed class PageStoppedAnsweringException(string message) : Exception(message);
