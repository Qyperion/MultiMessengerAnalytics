using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>The members a group chart draws, in words: of a group no larger than the top-K setting it draws everyone, and
/// the setting would promise more members than there are.</summary>
public readonly record struct ChartedMembers(int Shown, int Total)
{
    public static ChartedMembers Of(int topK, int total) => new(Math.Min(topK, total), total);

    public bool AreEveryone => Shown == Total;

    public string InSentence => AreEveryone ? Everyone : $"the {NumberFormat.Integer(Shown)} most active members";

    private string Everyone => Total switch
    {
        1 => "the only member",
        2 => "both members",
        _ => $"all {NumberFormat.Integer(Total)} members",
    };
}
