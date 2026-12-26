using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class QuotedMessageSlideComponent : WrappedSlideWithLinksComponentBase
{
    [Parameter, EditorRequired] public string ReadHeading { get; set; } = default!;

    /// <summary>Reads on from the message instead of showing it among its neighbours.</summary>
    [Parameter] public bool ReadsFromStart { get; set; }

    // The planner gives these slides only to a year with their message.
    protected WrappedMessage Message => Slide.Message!;

    protected string Byline =>
        $"{(Message.UserId == Slide.Data.Owner.UserId ? WrappedPerson.OwnerLabel : Message.Name)} · {DateFormat.Time(Message.Date)}";

    protected string AuthorColor => WrappedColors.Of(Slide.Data, Message.UserId);

    protected EventCallback ShowInChat =>
        (ReadsFromStart ? Links?.ReadFrom(Message.MessageId, ReadHeading) : Links?.ShowAt(Message.MessageId, ReadHeading)) ?? default;
}
