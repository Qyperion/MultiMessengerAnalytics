using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class WhenGroupTalksSlideComponent : WrappedSlideComponentBase
{
    protected IReadOnlyList<WrappedSeries> Series => Slide.Data.Owner.Messages >= StatisticsDisplayConstants.Wrapped.MinClockMessagesEach
        ?
        [
            new WrappedSeries("the group", WrappedColors.Group, Slide.Data.HourlyMessages),
            new WrappedSeries("you", WrappedColors.Owner, Slide.Data.Owner.HourlyMessages),
        ]
        : [new WrappedSeries("the group", WrappedColors.Group, Slide.Data.HourlyMessages)];

    protected RenderFragment? Note => Series.Count > 1
        ? builder => builder.AddContent(0, "Each by its share of its own messages.")
        : null;
}
