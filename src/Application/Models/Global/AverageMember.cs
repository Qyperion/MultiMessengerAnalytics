using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>In a group the owner is one member among many, so a count of theirs against all the other members together
/// reads only how many the others are. Here it goes against the average other member: my count over the chats Global
/// compares sides in, against each chat's other members' count divided among them.</summary>
public static class AverageMember
{
    private const int PrivateChatMembers = 2;

    /// <summary>At the ranking floor, where both sides wrote.</summary>
    public static IReadOnlyList<ChatComparisonRow> ComparedChats(GlobalAnalysisResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return
        [
            .. result.ChatRows.Where(row => !row.IsBelowRankingFloor
                                            && row.Summary.Owner.MessagesCount > 0
                                            && row.Summary.Others.MessagesCount > 0),
        ];
    }

    /// <summary>0 for a group whose member count is unknown.</summary>
    public static int MembersOf(ChatComparisonRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        return row.Summary.DialogKind == DialogKind.Group ? row.Summary.ParticipantsCount ?? 0 : PrivateChatMembers;
    }

    /// <summary>Over the chats with more than one member known; a chat whose count either side does not know is left
    /// out on both.</summary>
    public static (double Mine, double OtherMember) Sums(
        IEnumerable<ChatComparisonRow> chats, Func<ChatSummaryTotals, double?> count)
    {
        ArgumentNullException.ThrowIfNull(chats);
        ArgumentNullException.ThrowIfNull(count);

        double mine = 0;
        double otherMember = 0;
        foreach (var row in chats)
        {
            int members = MembersOf(row);
            if (members > 1 && count(row.Summary.Owner) is { } own && count(row.Summary.Others) is { } others)
            {
                mine += own;
                otherMember += others / (members - 1);
            }
        }
        return (mine, otherMember);
    }
}
