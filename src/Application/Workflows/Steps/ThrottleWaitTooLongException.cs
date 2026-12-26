using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>Retrying into a wait this long only deepens the messenger's penalty. The message is user-facing: it is the
/// page's sentence about the failed load (<see cref="LoadFailureReason"/>).</summary>
public sealed class ThrottleWaitTooLongException(string messengerName, TimeSpan requestedWait)
    : Exception($"{messengerName} asked to wait {ThresholdFormat.Duration(TimeSpan.FromMinutes(Math.Ceiling(requestedWait.TotalMinutes)))} before continuing — please try again later.");
