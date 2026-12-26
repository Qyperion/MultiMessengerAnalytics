using Microsoft.AspNetCore.Components;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;
using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Components.Settings;

/// <summary>The two views as cards that say how much each shows, for the first sign-in, where the names alone say little.</summary>
public class ViewModeChoiceComponent : ComponentBase
{
    [Parameter] public bool IsSimpleView { get; set; }

    [Parameter] public EventCallback<bool> IsSimpleViewChanged { get; set; }

    protected sealed record ViewCard(bool IsSimple, string Name, Icon Icon, string Scale, string Text);

    protected static IReadOnlyList<ViewCard> Views { get; } =
    [
        new(true, "Simple", Fas.List, StatisticsViewScale.SimpleScale,
            "The essentials on one row of tabs: overview, highlights, words, media, time and a few more. Easy to read through in one sitting."),
        new(false, "Full", Fas.LayerGroup, StatisticsViewScale.FullScale,
            "Everything the app computes, in groups of tabs: replies, sessions, eras, style, vocabulary, influence and much more to dig into."),
    ];
}
