using BlazorECharts.Options;
using BlazorECharts.WordCloud;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Charting;

public static class WordCloudChart
{
    /// <summary>Of the saved picture: the cloud is drawn by a tab, whose own name says nothing about the chart.</summary>
    public const string FileName = "word-cloud";

    public static WordCloudDataItem Word(string word, int count) => new()
    {
        Name = word,
        Value = count,
        TextStyle = new WordCloudItemTextStyle { Color = $"#{Random.Shared.Next(0x1000000):X6}" },
    };

    /// <summary>A new instance on every call: the chart does not see a change made to the same object.</summary>
    public static ChartOptions Options(WordCloudDataItem[] words, CloudShape shape) =>
        new()
        {
            Tooltip = new TooltipOption
            {
                Show = true,
                ValueFormatter = ChartCallbacks.RegionalValue,
            },
            Series = new WordCloudSeriesOption
            {
                GridSize = 6,
                Shape = KeywordOf(shape),
                SizeRange = [12, 72],
                Width = 1200,
                Height = 600,
                Emphasis = new WordCloudState
                {
                    TextStyle = new WordCloudItemTextStyle { TextShadowBlur = 10, TextShadowColor = ChartNeutrals.HoverShadow },
                },
                Data = words,
            },
        };

    public static string KeywordOf(CloudShape shape) => shape switch
    {
        CloudShape.Diamond => "diamond",
        CloudShape.Pentagon => "pentagon",
        CloudShape.Circle => "circle",
        CloudShape.Triangle => "triangle",
        CloudShape.Star => "star",
        _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null),
    };
}
