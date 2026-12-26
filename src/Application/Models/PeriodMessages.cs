namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Messages">A member's or a chat's messages in each period of the chart's axis.</param>
public sealed record PeriodMessages(string Name, string Color, IReadOnlyList<decimal> Messages);
