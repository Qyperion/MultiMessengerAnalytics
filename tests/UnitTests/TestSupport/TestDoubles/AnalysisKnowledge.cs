using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

/// <summary>The analysis a session computes when its provider tells only some kinds of data.</summary>
internal static class AnalysisKnowledge
{
    extension(DialogAnalysisResult statistics)
    {
        public DialogAnalysisResult ToldOnly(ProviderData data) => new(
            statistics.TargetDialogId, statistics.TargetDialogName, statistics.Messages, statistics.Users,
            statistics.Configuration with { KnownData = data.ToDomain() }, statistics.DialogKind, statistics.Roster);

        public DialogAnalysisResult WithMediaTypes(params MediaType[] types) => new(
            statistics.TargetDialogId, statistics.TargetDialogName, statistics.Messages, statistics.Users,
            statistics.Configuration with { MediaTypes = MediaTypeSet.Of(types) }, statistics.DialogKind, statistics.Roster);

        /// <summary>For an analysis told about member events, as one under the default configuration is.</summary>
        public MembershipStatistics MemberEvents =>
            statistics.Membership ?? throw new InvalidOperationException("This analysis was not told about member events.");
    }

    extension(UserMessagesStatistics statistics)
    {
        /// <summary>For an analysis told about edits, as one under the default configuration is.</summary>
        public EditStatistics Edits =>
            statistics.EditStatistics ?? throw new InvalidOperationException("This analysis was not told about edits.");

        /// <summary>For an analysis told about reply links, as one under the default configuration is.</summary>
        public ReplyStatistics Replies =>
            statistics.ReplyStatistics ?? throw new InvalidOperationException("This analysis was not told about reply links.");

        /// <summary>For an analysis told about reactions, as one under the default configuration is.</summary>
        public ReactionStatistics Reactions =>
            statistics.ReactionStatistics ?? throw new InvalidOperationException("This analysis was not told about reactions.");
    }

    extension(ChannelAnalysisResult statistics)
    {
        public ChannelAnalysisResult ToldOnly(ProviderData data) => new(
            statistics.TargetChannelId, statistics.TargetChannelName, statistics.Messages,
            statistics.Configuration with { KnownData = data.ToDomain() }, statistics.SubscribersCount,
            statistics.CountersFetchedAt);
    }
}
