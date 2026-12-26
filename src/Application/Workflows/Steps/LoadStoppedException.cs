namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>The user stopped the load: its step ends without an answer, and nothing failed.</summary>
public sealed class LoadStoppedException() : Exception("The load was stopped.");
