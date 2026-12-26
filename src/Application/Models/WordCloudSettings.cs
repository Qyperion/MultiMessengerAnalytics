using MultiMessengerAnalytics.Domain.DataAnalysis;

namespace MultiMessengerAnalytics.Application.Models;

public sealed class WordCloudSettings
{
    public bool Shown { get; set; } = true;
    public int MinWordLength { get; set; } = StatisticsConstants.Words.DefaultMinWordLength;
    public int DisplayedWordsCount { get; set; } = StatisticsDisplayConstants.Words.DefaultDisplayedWordsCount;
    public CloudShape Shape { get; set; } = CloudShape.Diamond;
}

/// <summary>Declaration order is the Shape picker's order.</summary>
public enum CloudShape
{
    Diamond,
    Pentagon,
    Circle,
    Triangle,
    Star,
}
