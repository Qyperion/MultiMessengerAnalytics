using MultiMessengerAnalytics.Application.Components.Charts;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

/// <summary>The "Reading:" note under a member network and a chord: the tabs differ only in what a link stands for.</summary>
public static class NetworkReading
{
    private const string OthersCircles = "Grey circles are members folded into Others — their names show on hover.";

    private const string OthersArcs =
        "Grey arcs are members folded into Others — their names show on hover, as does a name left out because it would " +
        "cover its neighbor.";

    /// <param name="links">What joins two circles, as whole sentences.</param>
    public static string Graph(string links) =>
        $"Reading: a circle is a member, larger for more messages written; {links} {OthersCircles}";

    /// <param name="arcsAndRibbons">What sets an arc's length and what a ribbon carries, as whole sentences.</param>
    public static string Chord(string arcsAndRibbons) => $"Reading: an arc is a member, {arcsAndRibbons} {OthersArcs}";

    /// <param name="from">The member an arrow leaves, e.g. "the member who replied".</param>
    /// <param name="color">Whose color the arrow takes, possessive: "replier's".</param>
    public static string Arrows(string from, string to, string color, string units) =>
        $"an arrow runs from {from} to {to}, in the {color} color, thicker for more {units}.";

    /// <param name="counted">What an arc's length counts, e.g. "replies sent and received".</param>
    /// <param name="doer">The member whose color a ribbon takes, after "the one who": "replied".</param>
    /// <param name="note">A sentence on what is left out, before the hover hint.</param>
    public static string DirectedChord(string counted, bool leavesMembersOut, string doer, string units, string? note = null) =>
        Chord($"longer for more {counted}{InteractionChordComponent.AmongShown(leavesMembersOut)}; a ribbon joins two " +
              $"members in the color of the one who {doer}, as wide at each end as the {units} it carries. " +
              (note is null ? "" : note + " ") +
              $"Hover a member to keep only their ribbons. A member with no {units} among the members shown has no arc.");
}
