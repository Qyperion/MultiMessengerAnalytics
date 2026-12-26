using MultiMessengerAnalytics.Application.Charting;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary><see cref="Colors"/> align with <see cref="Series"/>, a group's folded "Others" last.</summary>
public sealed record MemberShareChart(IReadOnlyList<MemberShareSeries> Series, IReadOnlyList<string> Colors)
{
    public PartialPeriodMarks PartialPeriods { get; init; } = PartialPeriodMarks.None;
}

public sealed record MemberShareSeries(string Name, IReadOnlyList<MemberSharePoint> Points);

/// <param name="Share">0..100; null in a month without any share, so the line breaks instead of diving to 0 %.</param>
public sealed record MemberSharePoint(string Month, double? Share);
