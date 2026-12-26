namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

/// <summary>People, not joins: a newcomer counts once, by their earliest join inside the loaded history.</summary>
/// <param name="JoinedBeforeHistory">Newcomers whose every join predates the loaded history, left out of the other
/// counts: their first days are not in it.</param>
public sealed record NewcomerCounts(int People, int Posted, int GotReply, int JoinedBeforeHistory)
{
    public static readonly NewcomerCounts None = new(0, 0, 0, 0);
}
