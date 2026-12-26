using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public enum WrappedFrameLayout
{
    Stack,
    Split,
}

public enum WrappedHeadlineSize
{
    Regular,
    Large,
    Compact,
    Small,
}

public class WrappedSlideFrameComponent : WrappedSlideWithLinksComponentBase
{
    [Parameter] public WrappedFrameLayout Layout { get; set; } = WrappedFrameLayout.Stack;
    [Parameter] public WrappedHeadlineSize HeadlineSize { get; set; } = WrappedHeadlineSize.Regular;

    [Parameter] public RenderFragment? Hero { get; set; }

    [Parameter] public RenderFragment? Badge { get; set; }

    /// <summary>Replaces the headline with a hero that counts up to this number.</summary>
    [Parameter] public long? CountUp { get; set; }

    [Parameter] public RenderFragment? Extra { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The visual is a flex column no taller than the text leaves it: for one whose parts can give way.</summary>
    [Parameter] public bool FitsVisual { get; set; }

    [Parameter] public EventCallback OnRead { get; set; }
    [Parameter] public string ReadLabel { get; set; } = MessageContextLinkComponent.ShowInChatText;

    protected WrappedLink? Details => Links?.DetailsOf(Slide.Kind);

    protected string? CountUpValue => CountUp?.ToString(CultureInfo.InvariantCulture);

    protected string OrderStyle(int order) => WrappedCss.Order(order + (Hero is null ? 0 : 1));
}
