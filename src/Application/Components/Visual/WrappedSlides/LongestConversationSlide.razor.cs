using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class LongestConversationSlideComponent : WrappedSlideWithLinksComponentBase
{
    // The planner gives this slide only to a year whose longest conversation fell outside its biggest day.
    protected WrappedSession Session => Slide.Session!;

    protected string Times =>
        $"{DateFormat.Time(Session.Start)} – {DateFormat.Time(Session.End)}";

    protected EventCallback ReadTheConversation => Links?.ReadFrom(Session.FirstMessageId, "Longest conversation") ?? default;
}
