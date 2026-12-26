namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

/// <summary>Time is measured from the strip's start, not the clock.</summary>
public sealed record WrappedDot(TimeSpan Time, string Color);
