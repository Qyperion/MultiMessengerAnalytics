using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class MeVsPartnersCardComponent : ComponentBase
{
    // The Overview always builds the view from its own result.
    [Parameter, EditorRequired] public GlobalMeVsPartnersView View { get; set; } = default!;

    protected const string MeColor = UserColorsPalette.Primary;
    protected const string OthersColor = UserColorsPalette.Secondary;

    // The other side pools many people, so its bars take the color of a whole, not of a second person.
    protected const string ProfileOthersColor = UserColorsPalette.Aggregate;

    // Wider than a private chat's: the card's row titles name their unit, like "per 1 000 messages".
    protected const int ProfileNamesWidthPx = 330;

    // Fixed, so on a wide monitor the values stay beside their row's title; the last column takes the rest.
    protected const string TitleColumnWidth = "360px";
    protected const string ValueColumnWidth = "200px";

    protected AsymmetryProfile Profile { get; private set; } = new(string.Empty, string.Empty, []);

    private GlobalMeVsPartnersView? _profiled;

    // The chart rebuilds only for a new profile object.
    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_profiled, View))
            return;

        _profiled = View;
        Profile = View.Profile;
    }

    protected string ProfileNote =>
        $"The rows of the table above that have a “×”. Each bar starts at 1×, where me and {View.OthersTitle.ToLowerInvariant()} "
        + "are level, and reaches toward the side that does more: twice as long is twice as much, and the number at its end "
        + "says how many times more.";
}
