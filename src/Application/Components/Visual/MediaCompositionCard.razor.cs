using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class MediaCompositionCardComponent : ComponentBase
{
    [Parameter, EditorRequired] public MediaStatistics Media { get; set; } = default!;
    [Parameter, EditorRequired] public string Title { get; set; } = "";
    [Parameter, EditorRequired] public int DonutHeight { get; set; }
    [Parameter, EditorRequired] public string EmptyText { get; set; } = "";

    protected IReadOnlyList<MediaTypesViewModel> Slices { get; private set; } = [];

    protected ApexChartOptions<MediaTypesViewModel> DonutOptions { get; private set; } = new();

    private MediaStatistics? _slicedMedia;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_slicedMedia, Media))
            return;

        _slicedMedia = Media;
        Slices = MediaTypeCounters.Files
            .Select(type => new MediaTypesViewModel
            {
                Type = type,
                Name = MediaTypeLabels.Plural(type),
                Value = Media.CountOf(type),
            })
            .Where(slice => slice.Value > 0)
            .OrderByDescending(slice => slice.Value)
            .ToList();
        DonutOptions = CreateCircularChartOptions<MediaTypesViewModel>(
            [.. Slices.Select(slice => MediaTypeColors.Of(slice.Type))], donutTotalLabel: "Media files");
    }
}
