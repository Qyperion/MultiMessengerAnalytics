using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

internal static class ExportRosters
{
    /// <summary>Everyone the rosters of one group name, each once and as the first roster that names them does.</summary>
    public static DtoChatRoster Joined(params IReadOnlyList<DtoChatRoster> rosters) => new()
    {
        Users = [.. rosters.SelectMany(roster => roster.Users).DistinctBy(user => user.Id.Id, StringComparer.Ordinal)],
        Participants = [.. rosters.SelectMany(roster => roster.Participants).DistinctBy(participant => participant.UserId, StringComparer.Ordinal)],
    };
}
