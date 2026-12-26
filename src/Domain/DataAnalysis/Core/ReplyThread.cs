using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <param name="Root">The topmost resolvable original, or in a reply cycle the message whose original the walk
/// had already passed.</param>
/// <param name="MessageIds">Includes the root and indirect replies.</param>
internal sealed record ReplyThread(Message Root, IReadOnlyCollection<string> MessageIds);
