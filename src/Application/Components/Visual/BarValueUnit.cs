namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>What a bar's value counts; a duration's labels, ticks and tooltip read it the way the table beside the bars
/// writes it.</summary>
public enum BarValueUnit
{
    Number,

    Seconds,

    /// <summary>Whole minutes, for times known only to the minute: zero reads "&lt;1m".</summary>
    Minutes,
}
