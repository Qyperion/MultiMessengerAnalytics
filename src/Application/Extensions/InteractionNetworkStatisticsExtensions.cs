using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

namespace MultiMessengerAnalytics.Application.Extensions;

public static class InteractionNetworkStatisticsExtensions
{
    extension(InteractionNetworkStatistics network)
    {
        public int RepliesSentBy(UserMessagesStatistics member) =>
            network.RepliesSentByUserId.GetValueOrDefault(member.MemberId);

        public int RepliesReceivedBy(UserMessagesStatistics member) =>
            network.RepliesReceivedByUserId.GetValueOrDefault(member.MemberId);

        public int MentionsSentBy(UserMessagesStatistics member) =>
            network.MentionsSentByUserId.GetValueOrDefault(member.MemberId);

        public int MentionsReceivedBy(UserMessagesStatistics member) =>
            network.MentionsReceivedByUserId.GetValueOrDefault(member.MemberId);

        public int ReactionsGivenBy(UserMessagesStatistics member) =>
            network.ReactionsGivenByUserId.GetValueOrDefault(member.MemberId);

        public int ReactionsReceivedBy(UserMessagesStatistics member) =>
            network.ReactionsReceivedAttributedByUserId.GetValueOrDefault(member.MemberId);
    }
}
